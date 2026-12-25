using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.Core.Persistence;

public sealed class BuildBarcodeEncodeResult
{
    public bool Fits { get; init; }
    public bool IncludesActionLog { get; init; }
    public int UsedBytes { get; init; }
    public int CapacityBytes { get; init; } = BuildBarcodeCodec.MaxPayloadBytes;
    public bool[] Cells { get; init; } = Array.Empty<bool>();
    public string BuildCode { get; init; } = string.Empty;
}

public sealed class BuildBarcodeDecodeResult
{
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
    public string? BuildCode { get; init; }
    public CharacterBuildState? Player { get; init; }
    public List<string>? ActionLogs { get; init; }
    public bool IncludesActionLog { get; init; }
    public int CorrectedBytes { get; init; }
}

/// <summary>
/// Pure-managed 2D narrow-strip barcode codec (860 x 16 px, 3x3 px grayscale cells, 4 rows,
/// 282 total columns incl. asymmetric 7-col left/right finders) with XOR whitening,
/// CRC-16/CCITT integrity check, and systematic Reed-Solomon RS(134, 118) over GF(2^8)
/// (corrects up to 8 corrupted bytes anywhere in the barcode).
///
/// Designed to survive JPEG quality 50-75% (4:2:0), GIF/BMP/PNG, and imperfect PrintScreen crops.
/// If build + compressed ActionLogs exceed the strip width, ActionLogs are automatically trimmed/omitted.
/// </summary>
public static class BuildBarcodeCodec
{
    public const int StripWidth = 860;
    public const int StripHeight = 16;
    public const int CellWidth = 3;
    public const int CellHeight = 3;
    public const int Rows = 4;
    public const int QuietX = 7;
    public const int QuietY = 2;
    public const int FinderCols = 7;
    public const int DataCols = 268;
    public const int TotalCols = FinderCols + DataCols + FinderCols; // 282 -> 282*3 = 846, + 2*7 = 860 px

    public const int CodewordBytes = (DataCols * Rows) / 8; // 134 bytes (1072 bits)
    public const int EccBytes = 16;                         // RS(134, 118) -> corrects up to 8 wrong bytes
    public const int MessageBytes = CodewordBytes - EccBytes; // 118 bytes
    public const int HeaderBytes = 7;
    public const int MaxPayloadBytes = MessageBytes - HeaderBytes; // 111 bytes

    private const byte Magic0 = 0xF0;
    private const byte Magic1 = 0xCA;
    private const byte FormatVersion = 1;
    private const byte FlagHasLog = 0x08;
    private const byte FlagBuildCompressed = 0x10;
    private const int MaxDecompressedBytes = 64 * 1024;
    private const int MaxActionLogLinesToTry = 50;

    // 7x4 asymmetric finder patterns; outer edges are solid 1x4 black bars for crisp span detection.
    private static readonly byte[] LeftFinder =
    {
        1, 1, 0, 1, 0, 0, 0,
        1, 0, 0, 1, 1, 0, 0,
        1, 1, 0, 1, 0, 0, 0,
        1, 0, 0, 1, 1, 0, 0
    };

    private static readonly byte[] RightFinder =
    {
        0, 0, 1, 0, 1, 1, 1,
        0, 1, 1, 0, 0, 1, 1,
        0, 0, 1, 0, 1, 1, 1,
        0, 1, 1, 0, 0, 1, 1
    };

    private static readonly byte[] WhiteningMask = BuildWhiteningMask(CodewordBytes);

    // GF(2^8) tables for primitive polynomial x^8 + x^4 + x^3 + x^2 + 1 (0x11D)
    private static readonly byte[] GfExp = new byte[512];
    private static readonly byte[] GfLog = new byte[256];
    private static readonly byte[] RsGenerator;

    static BuildBarcodeCodec()
    {
        int x = 1;
        for (int i = 0; i < 255; i++)
        {
            GfExp[i] = (byte)x;
            GfLog[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0)
                x ^= 0x11D;
        }
        for (int i = 255; i < 512; i++)
            GfExp[i] = GfExp[i - 255];

        RsGenerator = BuildGeneratorPoly(EccBytes);
    }

    public static BuildBarcodeEncodeResult Encode(BuildSession session)
    {
        if (session == null)
            throw new ArgumentNullException(nameof(session));

        return Encode(session.Player, session.ActionLogs);
    }

    public static BuildBarcodeEncodeResult Encode(CharacterBuildState state, IReadOnlyList<string>? actionLogs = null)
    {
        if (state == null)
            throw new ArgumentNullException(nameof(state));

        string buildCode = BuildCodeCodec.Encode(state);
        byte[] rawBuild = PackBuildCode(buildCode);
        byte[] compressedBuild = DeflateBytes(rawBuild);
        bool buildCompressed = compressedBuild.Length < rawBuild.Length;
        byte[] buildPayload = buildCompressed ? compressedBuild : rawBuild;

        if (buildPayload.Length > MaxPayloadBytes)
        {
            return new BuildBarcodeEncodeResult
            {
                Fits = false,
                IncludesActionLog = false,
                UsedBytes = buildPayload.Length,
                CapacityBytes = MaxPayloadBytes,
                BuildCode = buildCode
            };
        }

        int logBudget = MaxPayloadBytes - buildPayload.Length;
        byte[] logPayload = Array.Empty<byte>();
        bool includesLog = false;

        if (actionLogs != null && actionLogs.Count > 0 && logBudget > 0)
        {
            // Keep the newest entries that fit after Deflate compression; automatically drop log if it doesn't fit.
            var cleaned = new List<string>(Math.Min(actionLogs.Count, MaxActionLogLinesToTry));
            int startIdx = Math.Max(0, actionLogs.Count - MaxActionLogLinesToTry);
            for (int i = startIdx; i < actionLogs.Count; i++)
            {
                string line = actionLogs[i]?.Trim() ?? string.Empty;
                if (line.Length > 0)
                    cleaned.Add(line);
            }

            for (int skip = 0; skip < cleaned.Count; skip++)
            {
                string joined = string.Join("\n", cleaned.Skip(skip));
                byte[] utf8 = Encoding.UTF8.GetBytes(joined);
                byte[] packed = DeflateBytes(utf8);
                if (packed.Length > 0 && packed.Length <= logBudget)
                {
                    logPayload = packed;
                    includesLog = true;
                    break;
                }
            }
        }

        byte[] message = new byte[MessageBytes];
        message[0] = Magic0;
        message[1] = Magic1;
        message[2] = (byte)(FormatVersion
            | (includesLog ? FlagHasLog : 0)
            | (buildCompressed ? FlagBuildCompressed : 0));
        message[3] = (byte)buildPayload.Length;
        message[4] = (byte)logPayload.Length;

        Buffer.BlockCopy(buildPayload, 0, message, HeaderBytes, buildPayload.Length);
        if (logPayload.Length > 0)
            Buffer.BlockCopy(logPayload, 0, message, HeaderBytes + buildPayload.Length, logPayload.Length);

        ushort crc = ComputePayloadCrc16(message, buildPayload.Length, logPayload.Length);
        BinaryPrimitives.WriteUInt16BigEndian(message.AsSpan(5, 2), crc);

        byte[] codeword = RsEncode(message);
        for (int i = 0; i < codeword.Length; i++)
            codeword[i] ^= WhiteningMask[i];

        bool[] cells = BuildCellGrid(codeword);
        return new BuildBarcodeEncodeResult
        {
            Fits = true,
            IncludesActionLog = includesLog,
            UsedBytes = buildPayload.Length + logPayload.Length,
            CapacityBytes = MaxPayloadBytes,
            Cells = cells,
            BuildCode = buildCode
        };
    }

    /// <summary>
    /// Renders the 860x16 barcode strip into a tightly packed 32bpp RGB/BGRA buffer (4 bytes per pixel).
    /// Pure black (#000000) and pure white (#FFFFFF) maximize SNR under JPEG 4:2:0 compression.
    /// </summary>
    public static byte[] RenderToBgra32(bool[]? cells)
    {
        byte[] bgra = new byte[StripWidth * StripHeight * 4];
        // Fill entire strip (incl. quiet zones) with pure white (#FFFFFF)
        for (int i = 0; i < bgra.Length; i += 4)
        {
            bgra[i] = 255;
            bgra[i + 1] = 255;
            bgra[i + 2] = 255;
            bgra[i + 3] = 255;
        }

        if (cells == null || cells.Length != TotalCols * Rows)
            return bgra;

        for (int r = 0; r < Rows; r++)
        {
            int y0 = QuietY + r * CellHeight;
            for (int c = 0; c < TotalCols; c++)
            {
                if (!cells[r * TotalCols + c])
                    continue;

                int x0 = QuietX + c * CellWidth;
                for (int yy = y0; yy < y0 + CellHeight; yy++)
                {
                    int rowOffset = yy * StripWidth * 4;
                    for (int xx = x0; xx < x0 + CellWidth; xx++)
                    {
                        int idx = rowOffset + xx * 4;
                        bgra[idx] = 0;
                        bgra[idx + 1] = 0;
                        bgra[idx + 2] = 0;
                        bgra[idx + 3] = 255;
                    }
                }
            }
        }

        return bgra;
    }

    /// <summary>
    /// Attempts to locate and decode the barcode from an arbitrary BGRA32/BGRx32 pixel buffer
    /// (full calculator screenshot, imperfect PrintScreen crop with extra borders, JPEG/GIF/BMP/PNG).
    /// </summary>
    public static BuildBarcodeDecodeResult TryDecodeFromBgra32(byte[] bgra, int width, int height, int stride)
    {
        if (bgra == null || width < TotalCols || height < Rows * 2 || stride < width * 4)
            return Failure("Изображение слишком маленькое для поиска бар-кода.");

        byte[] luma = new byte[width * height];
        for (int y = 0; y < height; y++)
        {
            int rowStart = y * stride;
            int outStart = y * width;
            for (int x = 0; x < width; x++)
            {
                int idx = rowStart + x * 4;
                int b = bgra[idx];
                int g = bgra[idx + 1];
                int r = bgra[idx + 2];
                luma[outStart + x] = (byte)((77 * r + 150 * g + 29 * b) >> 8);
            }
        }

        // Collect candidate horizontal bands (scan bottom-to-top first since barcode sits at the bottom).
        var bands = FindCandidateBands(luma, width, height);

        // Pass 1: exact 1:1 scale (3x3 px cells, 846x12 active grid)
        int minGridW = TotalCols * CellWidth;
        int minGridH = Rows * CellHeight;
        if (width >= minGridW && height >= minGridH)
        {
            for (int b = 0; b < bands.Count; b++)
            {
                var (bandTop, bandBottom) = bands[b];
                int yMin = Math.Max(0, bandTop - 3);
                int yMax = Math.Min(height - minGridH, bandBottom - minGridH + 4);
                for (int y0 = yMax; y0 >= yMin; y0--)
                {
                    var hit = TryDecodeExactAtRow(luma, width, height, y0);
                    if (hit != null)
                        return hit;
                }
            }

            // Fallback full-strip scan at bottom margin in case a very small crop lacks strong edge count threshold.
            int quickStart = Math.Max(0, height - 64);
            for (int y0 = height - minGridH; y0 >= quickStart; y0--)
            {
                var hit = TryDecodeExactAtRow(luma, width, height, y0);
                if (hit != null)
                    return hit;
            }
        }

        // Pass 2: auto-scaled fallback for DPI-scaled (125%/150%) or slightly resized screenshots.
        for (int b = 0; b < bands.Count; b++)
        {
            var hit = TryDecodeScaledBand(luma, width, height, bands[b].Top, bands[b].Bottom);
            if (hit != null)
                return hit;
        }

        return Failure("На изображении не найден читаемый бар-код билда.");
    }

    private static List<(int Top, int Bottom)> FindCandidateBands(byte[] luma, int width, int height)
    {
        var bands = new List<(int Top, int Bottom)>();
        bool inBand = false;
        int bandBottom = -1;

        for (int y = height - 1; y >= 0; y--)
        {
            int rowOff = y * width;
            int transitions = 0;
            for (int x = 3; x < width; x += 2)
            {
                int diff = Math.Abs(luma[rowOff + x] - luma[rowOff + x - 3]);
                if (diff >= 55)
                    transitions++;
            }

            bool isCandidate = transitions >= 36;
            if (isCandidate && !inBand)
            {
                inBand = true;
                bandBottom = y;
            }
            else if (!isCandidate && inBand)
            {
                inBand = false;
                int bandTop = y + 1;
                if (bandBottom - bandTop + 1 >= 6)
                    bands.Add((bandTop, bandBottom));
            }
        }

        if (inBand && bandBottom >= 5)
            bands.Add((0, bandBottom));

        return bands;
    }

    private static BuildBarcodeDecodeResult? TryDecodeExactAtRow(byte[] luma, int width, int height, int y0)
    {
        int gridW = TotalCols * CellWidth; // 846
        int maxX0 = width - gridW;
        if (maxX0 < 0 || y0 < 0 || y0 + Rows * CellHeight > height)
            return null;

        int rightSpan = (TotalCols - FinderCols) * CellWidth; // 275 * 3 = 825
        int bestX = -1;
        int bestY = y0;
        int bestScore = 0;
        int bestThreshold = 128;

        for (int x0 = 0; x0 <= maxX0; x0++)
        {
            int minL = 255;
            int maxL = 0;
            for (int r = 0; r < Rows; r++)
            {
                int cy = y0 + r * CellHeight + 1;
                int rowOff = cy * width;
                for (int c = 0; c < FinderCols; c++)
                {
                    int v = luma[rowOff + x0 + c * CellWidth + 1];
                    if (v < minL) minL = v;
                    if (v > maxL) maxL = v;
                }
            }
            if (maxL - minL < 55)
                continue;

            int mid = (minL + maxL) / 2;
            int leftScore = ScoreFinderExact(luma, width, x0, y0, LeftFinder, mid);
            if (leftScore < 24)
                continue;

            int rx0 = x0 + rightSpan;
            int rightMin = 255;
            int rightMax = 0;
            for (int r = 0; r < Rows; r++)
            {
                int cy = y0 + r * CellHeight + 1;
                int rowOff = cy * width;
                for (int c = 0; c < FinderCols; c++)
                {
                    int v = luma[rowOff + rx0 + c * CellWidth + 1];
                    if (v < rightMin) rightMin = v;
                    if (v > rightMax) rightMax = v;
                }
            }
            if (rightMax - rightMin < 55)
                continue;

            int rMid = (rightMin + rightMax) / 2;
            int rightScore = ScoreFinderExact(luma, width, rx0, y0, RightFinder, rMid);
            if (rightScore < 24)
                continue;

            int combinedMid = (mid + rMid) / 2;
            int totalScore = leftScore + rightScore;
            if (totalScore > bestScore)
            {
                bestScore = totalScore;
                bestX = x0;
                bestY = y0;
                bestThreshold = combinedMid;

                // Try decoding immediately on perfect/near-perfect finder matches
                if (totalScore >= 52)
                {
                    var attempt = SampleAndDecodeExact(luma, width, height, x0, y0, combinedMid);
                    if (attempt != null)
                        return attempt;
                }
            }
        }

        if (bestX >= 0)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                int ty = bestY + dy;
                if (ty < 0 || ty + Rows * CellHeight > height)
                    continue;
                for (int dx = -1; dx <= 1; dx++)
                {
                    int tx = bestX + dx;
                    if (tx < 0 || tx + gridW > width)
                        continue;
                    var attempt = SampleAndDecodeExact(luma, width, height, tx, ty, bestThreshold);
                    if (attempt != null)
                        return attempt;
                }
            }
        }

        return null;
    }

    private static int ScoreFinderExact(byte[] luma, int width, int x0, int y0, byte[] template, int threshold)
    {
        int score = 0;
        for (int r = 0; r < Rows; r++)
        {
            int cy = y0 + r * CellHeight + 1;
            int rowOff = cy * width;
            for (int c = 0; c < FinderCols; c++)
            {
                int cx = x0 + c * CellWidth + 1;
                int v = luma[rowOff + cx];
                byte bit = v < threshold ? (byte)1 : (byte)0;
                if (bit == template[r * FinderCols + c])
                    score++;
            }
        }
        return score;
    }

    private static BuildBarcodeDecodeResult? SampleAndDecodeExact(byte[] luma, int width, int height, int x0, int y0, int baseThreshold)
    {
        // Precompute interior center-weighted luminance for each data cell (center * 4 + 4-neighbors * 1) / 8.
        int[] samples = new int[DataCols * Rows];
        int minS = 255;
        int maxS = 0;

        for (int r = 0; r < Rows; r++)
        {
            int cy = y0 + r * CellHeight + 1;
            int up = Math.Max(0, cy - 1) * width;
            int mid = cy * width;
            int dn = Math.Min(height - 1, cy + 1) * width;
            for (int c = 0; c < DataCols; c++)
            {
                int cx = x0 + (FinderCols + c) * CellWidth + 1;
                int weighted = (luma[mid + cx] * 4 + luma[mid + cx - 1] + luma[mid + cx + 1] + luma[up + cx] + luma[dn + cx] + 4) >> 3;
                samples[r * DataCols + c] = weighted;
                if (weighted < minS) minS = weighted;
                if (weighted > maxS) maxS = weighted;
            }
        }

        if (maxS - minS < 45)
            return null;

        int adaptiveMid = (minS + maxS) / 2;
        int[] thresholds = { baseThreshold, adaptiveMid, adaptiveMid - 18, adaptiveMid + 18, adaptiveMid - 32, adaptiveMid + 32 };
        for (int t = 0; t < thresholds.Length; t++)
        {
            byte[] codeword = ExtractCodewordFromSamples(samples, thresholds[t]);
            var decoded = TryDecodeCodeword(codeword);
            if (decoded != null)
                return decoded;
        }

        return null;
    }

    private static BuildBarcodeDecodeResult? TryDecodeScaledBand(byte[] luma, int width, int height, int bandTop, int bandBottom)
    {
        int bandH = bandBottom - bandTop + 1;
        if (bandH < 8 || bandH > 40)
            return null;

        // Measure strip dynamic range and find leftmost/rightmost dark edges spanning the band.
        int minL = 255;
        int maxL = 0;
        for (int y = bandTop; y <= bandBottom; y++)
        {
            int off = y * width;
            for (int x = 0; x < width; x++)
            {
                byte v = luma[off + x];
                if (v < minL) minL = v;
                if (v > maxL) maxL = v;
            }
        }
        if (maxL - minL < 60)
            return null;

        int mid = (minL + maxL) / 2;

        // Find horizontal runs of columns that contain mostly dark pixels matching the outer solid anchor bars.
        int firstX = -1;
        int lastX = -1;
        int minDark = Math.Max(4, (bandH * 2) / 3);
        for (int x = 0; x < width; x++)
        {
            int dark = 0;
            for (int y = bandTop; y <= bandBottom; y++)
            {
                if (luma[y * width + x] < mid)
                    dark++;
            }
            if (dark >= minDark)
            {
                if (firstX < 0) firstX = x;
                lastX = x;
            }
        }

        if (firstX < 0 || lastX <= firstX)
            return null;

        double spanW = (lastX - firstX + 1);
        double cellW = spanW / TotalCols;
        double cellH = bandH / (double)Rows;
        if (cellW < 1.8 || cellW > 8.0 || cellH < 1.8 || cellH > 8.0)
            return null;

        double ratio = cellW / cellH;
        if (ratio < 0.6 || ratio > 1.6)
            return null;

        // Refine using finder score with tiny edge adjustments
        for (int yShift = -1; yShift <= 1; yShift++)
        {
            double yStart = bandTop + yShift;
            if (yStart < 0 || yStart + bandH > height)
                continue;

            int lScore = ScoreFinderScaled(luma, width, height, firstX, yStart, cellW, cellH, LeftFinder, mid);
            int rScore = ScoreFinderScaled(luma, width, height, firstX + (TotalCols - FinderCols) * cellW, yStart, cellW, cellH, RightFinder, mid);
            if (lScore < 20 || rScore < 20)
                continue;

            int[] samples = new int[DataCols * Rows];
            int minS = 255;
            int maxS = 0;
            for (int r = 0; r < Rows; r++)
            {
                int sy = Math.Clamp((int)Math.Round(yStart + (r + 0.5) * cellH - 0.5), 0, height - 1);
                int rowOff = sy * width;
                for (int c = 0; c < DataCols; c++)
                {
                    int sx = Math.Clamp((int)Math.Round(firstX + (FinderCols + c + 0.5) * cellW - 0.5), 0, width - 1);
                    int v = luma[rowOff + sx];
                    samples[r * DataCols + c] = v;
                    if (v < minS) minS = v;
                    if (v > maxS) maxS = v;
                }
            }

            if (maxS - minS < 45)
                continue;

            int aMid = (minS + maxS) / 2;
            int[] thresholds = { mid, aMid, aMid - 20, aMid + 20 };
            for (int t = 0; t < thresholds.Length; t++)
            {
                byte[] codeword = ExtractCodewordFromSamples(samples, thresholds[t]);
                var decoded = TryDecodeCodeword(codeword);
                if (decoded != null)
                    return decoded;
            }
        }

        return null;
    }

    private static int ScoreFinderScaled(byte[] luma, int width, int height, double xStart, double yStart, double cellW, double cellH, byte[] template, int threshold)
    {
        int score = 0;
        for (int r = 0; r < Rows; r++)
        {
            int sy = Math.Clamp((int)Math.Round(yStart + (r + 0.5) * cellH - 0.5), 0, height - 1);
            int rowOff = sy * width;
            for (int c = 0; c < FinderCols; c++)
            {
                int sx = Math.Clamp((int)Math.Round(xStart + (c + 0.5) * cellW - 0.5), 0, width - 1);
                byte bit = luma[rowOff + sx] < threshold ? (byte)1 : (byte)0;
                if (bit == template[r * FinderCols + c])
                    score++;
            }
        }
        return score;
    }

    private static bool[] BuildCellGrid(byte[] codeword)
    {
        bool[] cells = new bool[TotalCols * Rows];
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < FinderCols; c++)
            {
                cells[r * TotalCols + c] = LeftFinder[r * FinderCols + c] != 0;
                cells[r * TotalCols + (FinderCols + DataCols + c)] = RightFinder[r * FinderCols + c] != 0;
            }
        }

        for (int bitIdx = 0; bitIdx < codeword.Length * 8; bitIdx++)
        {
            int col = bitIdx / Rows;
            int row = bitIdx % Rows;
            byte val = codeword[bitIdx >> 3];
            bool bit = ((val >> (7 - (bitIdx & 7))) & 1) != 0;
            cells[row * TotalCols + (FinderCols + col)] = bit;
        }

        return cells;
    }

    private static byte[] ExtractCodewordFromSamples(int[] samples, int threshold)
    {
        byte[] codeword = new byte[CodewordBytes];
        for (int bitIdx = 0; bitIdx < CodewordBytes * 8; bitIdx++)
        {
            int col = bitIdx / Rows;
            int row = bitIdx % Rows;
            if (samples[row * DataCols + col] < threshold)
                codeword[bitIdx >> 3] |= (byte)(1 << (7 - (bitIdx & 7)));
        }

        for (int i = 0; i < codeword.Length; i++)
            codeword[i] ^= WhiteningMask[i];

        return codeword;
    }

    private static BuildBarcodeDecodeResult? TryDecodeCodeword(byte[] codeword)
    {
        if (!RsDecode(codeword, out int correctedBytes))
            return null;

        if (codeword[0] != Magic0 || codeword[1] != Magic1)
            return null;

        byte flags = codeword[2];
        int version = flags & 0x07;
        if (version != FormatVersion)
            return null;

        bool hasLog = (flags & FlagHasLog) != 0;
        bool buildCompressed = (flags & FlagBuildCompressed) != 0;
        int buildLen = codeword[3];
        int logLen = codeword[4];

        if (buildLen <= 0 || HeaderBytes + buildLen + logLen > MessageBytes)
            return null;
        if (!hasLog && logLen != 0)
            return null;

        ushort storedCrc = BinaryPrimitives.ReadUInt16BigEndian(codeword.AsSpan(5, 2));
        ushort calcCrc = ComputePayloadCrc16(codeword, buildLen, logLen);
        if (storedCrc != calcCrc)
            return null;

        try
        {
            byte[] buildPayload = new byte[buildLen];
            Buffer.BlockCopy(codeword, HeaderBytes, buildPayload, 0, buildLen);
            byte[] rawBuild = buildCompressed ? InflateBytes(buildPayload) : buildPayload;
            string buildCode = UnpackBuildCode(rawBuild);

            if (!BuildCodeCodec.TryDecode(buildCode, out var state, out var err) || state == null)
                return Failure(err ?? "Бар-код распознан, но данные билда повреждены.");

            List<string>? logs = null;
            if (hasLog && logLen > 0)
            {
                try
                {
                    byte[] logCompressed = new byte[logLen];
                    Buffer.BlockCopy(codeword, HeaderBytes + buildLen, logCompressed, 0, logLen);
                    byte[] utf8 = InflateBytes(logCompressed);
                    string joined = Encoding.UTF8.GetString(utf8);
                    logs = joined
                        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .ToList();
                }
                catch
                {
                    logs = null;
                }
            }

            return new BuildBarcodeDecodeResult
            {
                Success = true,
                BuildCode = buildCode,
                Player = state,
                ActionLogs = logs,
                IncludesActionLog = logs != null && logs.Count > 0,
                CorrectedBytes = correctedBytes
            };
        }
        catch
        {
            return null;
        }
    }

    private static byte[] PackBuildCode(string formattedCode)
    {
        var symbols = new List<int>(formattedCode.Length);
        for (int i = 0; i < formattedCode.Length; i++)
        {
            char ch = char.ToUpperInvariant(formattedCode[i]);
            if (ch == '-' || char.IsWhiteSpace(ch))
                continue;
            int idx = BuildCodeCodec.Alphabet.IndexOf(ch);
            if (idx < 0)
                throw new InvalidDataException($"Unexpected build code symbol: '{ch}'.");
            symbols.Add(idx);
        }

        if (symbols.Count > 255)
            throw new InvalidDataException("Build code exceeds 255 symbols.");

        int packedBytes = (symbols.Count * 5 + 7) / 8;
        byte[] result = new byte[1 + packedBytes];
        result[0] = (byte)symbols.Count;
        int bitPos = 0;
        for (int s = 0; s < symbols.Count; s++)
        {
            int sym = symbols[s];
            for (int b = 4; b >= 0; b--)
            {
                if (((sym >> b) & 1) != 0)
                {
                    int outByte = 1 + (bitPos >> 3);
                    result[outByte] |= (byte)(1 << (7 - (bitPos & 7)));
                }
                bitPos++;
            }
        }
        return result;
    }

    private static string UnpackBuildCode(byte[] packed)
    {
        if (packed.Length < 2)
            throw new InvalidDataException("Packed build code is too short.");

        int symbolCount = packed[0];
        int requiredBytes = 1 + (symbolCount * 5 + 7) / 8;
        if (packed.Length < requiredBytes)
            throw new InvalidDataException("Packed build code is truncated.");

        var sb = new StringBuilder(symbolCount + symbolCount / BuildCodeCodec.BlockSize + 2);
        int bitPos = 0;
        for (int s = 0; s < symbolCount; s++)
        {
            int sym = 0;
            for (int b = 0; b < 5; b++)
            {
                sym <<= 1;
                int inByte = 1 + (bitPos >> 3);
                if (((packed[inByte] >> (7 - (bitPos & 7))) & 1) != 0)
                    sym |= 1;
                bitPos++;
            }

            bool isCheck = s == symbolCount - 1;
            if (isCheck)
            {
                if (s > 0 && (s % BuildCodeCodec.BlockSize) == 0)
                    sb.Append('-');
            }
            else if (s > 0 && (s % BuildCodeCodec.BlockSize) == 0)
            {
                sb.Append('-');
            }

            sb.Append(BuildCodeCodec.Alphabet[sym]);
        }
        return sb.ToString();
    }

    private static byte[] DeflateBytes(byte[] raw)
    {
        using var ms = new MemoryStream();
        using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            deflate.Write(raw, 0, raw.Length);
        return ms.ToArray();
    }

    private static byte[] InflateBytes(byte[] compressed)
    {
        using var input = new MemoryStream(compressed);
        using var deflate = new DeflateStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        byte[] buffer = new byte[1024];
        int total = 0;
        int read;
        while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > MaxDecompressedBytes)
                throw new InvalidDataException("Decompressed barcode payload exceeds safety limit.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }

    private static ushort ComputePayloadCrc16(byte[] message, int buildLen, int logLen)
    {
        ushort crc = 0xFFFF;
        void Feed(byte b)
        {
            crc ^= (ushort)(b << 8);
            for (int i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }

        for (int i = 0; i < 5; i++)
            Feed(message[i]);
        int payloadEnd = HeaderBytes + buildLen + logLen;
        for (int i = HeaderBytes; i < payloadEnd; i++)
            Feed(message[i]);
        return crc;
    }

    private static byte[] BuildWhiteningMask(int length)
    {
        byte[] mask = new byte[length];
        uint state = 0xA5C39F17u;
        for (int i = 0; i < length; i++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            mask[i] = (byte)(state & 0xFF);
        }
        return mask;
    }

    private static byte GfMul(byte a, byte b)
    {
        if (a == 0 || b == 0)
            return 0;
        return GfExp[GfLog[a] + GfLog[b]];
    }

    private static byte GfDiv(byte a, byte b)
    {
        if (a == 0)
            return 0;
        if (b == 0)
            throw new DivideByZeroException();
        return GfExp[(GfLog[a] + 255 - GfLog[b]) % 255];
    }

    private static byte[] PolyMul(byte[] p, byte[] q)
    {
        byte[] r = new byte[p.Length + q.Length - 1];
        for (int j = 0; j < q.Length; j++)
        {
            for (int i = 0; i < p.Length; i++)
                r[i + j] ^= GfMul(p[i], q[j]);
        }
        return r;
    }

    private static byte[] BuildGeneratorPoly(int eccLen)
    {
        byte[] g = { 1 };
        for (int i = 0; i < eccLen; i++)
            g = PolyMul(g, new byte[] { 1, GfExp[i] });
        return g;
    }

    /// <summary>
    /// Systematic RS(134, 118) encoder: message[0] is highest degree term, followed by 16 ECC bytes.
    /// </summary>
    private static byte[] RsEncode(byte[] message)
    {
        byte[] codeword = new byte[message.Length + EccBytes];
        Buffer.BlockCopy(message, 0, codeword, 0, message.Length);

        byte[] rem = new byte[EccBytes];
        for (int i = 0; i < message.Length; i++)
        {
            byte factor = (byte)(message[i] ^ rem[0]);
            Array.Copy(rem, 1, rem, 0, EccBytes - 1);
            rem[EccBytes - 1] = 0;
            if (factor != 0)
            {
                for (int j = 0; j < EccBytes; j++)
                    rem[j] ^= GfMul(RsGenerator[j + 1], factor);
            }
        }

        Buffer.BlockCopy(rem, 0, codeword, message.Length, EccBytes);
        return codeword;
    }

    /// <summary>
    /// Berlekamp-Massey + Chien search + Forney RS(134, 118) decoder (FCR = 0).
    /// Modifies codeword in place if errors are corrected.
    /// </summary>
    private static bool RsDecode(byte[] codeword, out int correctedCount)
    {
        correctedCount = 0;
        byte[] syndromes = new byte[EccBytes];
        bool hasError = false;
        for (int i = 0; i < EccBytes; i++)
        {
            byte root = GfExp[i];
            byte s = 0;
            for (int k = 0; k < codeword.Length; k++)
                s = (byte)(GfMul(s, root) ^ codeword[k]);
            syndromes[i] = s;
            if (s != 0)
                hasError = true;
        }

        if (!hasError)
            return true;

        // Berlekamp-Massey: C(x) = 1 + C[1] x + ... + C[L] x^L
        byte[] errLoc = new byte[EccBytes + 1];
        byte[] oldLoc = new byte[EccBytes + 1];
        errLoc[0] = 1;
        oldLoc[0] = 1;
        int l = 0;
        int m = 1;
        byte b = 1;

        for (int n = 0; n < EccBytes; n++)
        {
            byte d = syndromes[n];
            for (int i = 1; i <= l; i++)
                d ^= GfMul(errLoc[i], syndromes[n - i]);

            if (d == 0)
            {
                m++;
            }
            else
            {
                byte[] temp = (byte[])errLoc.Clone();
                byte coef = GfDiv(d, b);
                for (int i = 0; i <= EccBytes - m; i++)
                {
                    if (oldLoc[i] != 0)
                        errLoc[i + m] ^= GfMul(coef, oldLoc[i]);
                }

                if (2 * l <= n)
                {
                    l = n + 1 - l;
                    oldLoc = temp;
                    b = d;
                    m = 1;
                }
                else
                {
                    m++;
                }
            }
        }

        if (l == 0 || l > EccBytes / 2)
            return false;

        // Chien search for roots X_k^-1 = alpha^(-pos_k), where codeword index = N - 1 - pos_k.
        var errPositions = new List<int>(l);
        for (int pos = 0; pos < codeword.Length; pos++)
        {
            byte xInv = GfExp[(255 - pos) % 255];
            byte val = 0;
            byte xPow = 1;
            for (int i = 0; i <= l; i++)
            {
                val ^= GfMul(errLoc[i], xPow);
                xPow = GfMul(xPow, xInv);
            }
            if (val == 0)
                errPositions.Add(pos);
        }

        if (errPositions.Count != l)
            return false;

        // Error evaluator polynomial: Omega(x) = S(x) * Lambda(x) mod x^EccBytes
        byte[] omega = new byte[EccBytes];
        for (int i = 0; i < EccBytes; i++)
        {
            for (int j = 0; j <= l && i + j < EccBytes; j++)
                omega[i + j] ^= GfMul(syndromes[i], errLoc[j]);
        }

        // Forney algorithm (FCR = 0): e_k = X_k * Omega(X_k^-1) / Lambda'(X_k^-1)
        for (int idx = 0; idx < errPositions.Count; idx++)
        {
            int pos = errPositions[idx];
            byte x = GfExp[pos];
            byte xInv = GfExp[(255 - pos) % 255];

            byte num = 0;
            byte p = 1;
            for (int i = 0; i < EccBytes; i++)
            {
                num ^= GfMul(omega[i], p);
                p = GfMul(p, xInv);
            }

            byte den = 0;
            byte xInvSq = GfMul(xInv, xInv);
            byte pOdd = 1;
            for (int i = 1; i <= l; i += 2)
            {
                den ^= GfMul(errLoc[i], pOdd);
                pOdd = GfMul(pOdd, xInvSq);
            }

            if (den == 0)
                return false;

            byte magnitude = GfMul(x, GfDiv(num, den));
            int cwIdx = codeword.Length - 1 - pos;
            codeword[cwIdx] ^= magnitude;
        }

        // Verify all syndromes are zero after correction.
        for (int i = 0; i < EccBytes; i++)
        {
            byte root = GfExp[i];
            byte s = 0;
            for (int k = 0; k < codeword.Length; k++)
                s = (byte)(GfMul(s, root) ^ codeword[k]);
            if (s != 0)
                return false;
        }

        correctedCount = errPositions.Count;
        return true;
    }

    private static BuildBarcodeDecodeResult Failure(string message) =>
        new() { Success = false, ErrorMessage = message };
}
