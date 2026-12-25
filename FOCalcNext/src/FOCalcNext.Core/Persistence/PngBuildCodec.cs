using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace FOCalcNext.Core.Persistence;

/// <summary>
/// Pure-managed PNG metadata codec storing build JSON in a standard PNG tEXt chunk
/// (ASCII keyword + NUL + Base64(GZip(UTF-8 JSON))) before IEND, protected with IEEE CRC32.
/// Works without System.Drawing / WinForms dependencies so it is fully unit-testable in Core.
/// </summary>
public static class PngBuildCodec
{
    public const string ChunkKeyword = "FOCalcNextBuild";
    private const int MaxCompressedBytes = 4 * 1024 * 1024;
    private const int MaxDecompressedBytes = 8 * 1024 * 1024;

    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly byte[] TextChunkType = { (byte)'t', (byte)'E', (byte)'X', (byte)'t' };
    private static readonly byte[] IendChunkType = { (byte)'I', (byte)'E', (byte)'N', (byte)'D' };
    private static readonly byte[] KeywordBytes = Encoding.ASCII.GetBytes(ChunkKeyword);
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static bool HasPngSignature(ReadOnlySpan<byte> data)
    {
        return data.Length >= PngSignature.Length && data[..PngSignature.Length].SequenceEqual(PngSignature);
    }

    public static byte[] EmbedJson(byte[] pngBytes, string json)
    {
        if (pngBytes == null)
            throw new ArgumentNullException(nameof(pngBytes));
        if (string.IsNullOrEmpty(json))
            throw new ArgumentException("JSON payload must not be empty.", nameof(json));
        if (!HasPngSignature(pngBytes))
            throw new InvalidDataException("Input bytes are not a valid PNG image.");

        byte[] payloadChunk = BuildTextChunk(CompressToAsciiBase64(json));

        using var output = new MemoryStream(pngBytes.Length + payloadChunk.Length);
        output.Write(PngSignature, 0, PngSignature.Length);

        int pos = PngSignature.Length;
        bool wrotePayload = false;
        while (pos + 12 <= pngBytes.Length)
        {
            uint lenU = BinaryPrimitives.ReadUInt32BigEndian(pngBytes.AsSpan(pos, 4));
            if (lenU > int.MaxValue || pos + 12 + (long)lenU > pngBytes.Length)
                throw new InvalidDataException("Corrupted PNG chunk length.");

            int len = (int)lenU;
            ReadOnlySpan<byte> type = pngBytes.AsSpan(pos + 4, 4);
            ReadOnlySpan<byte> data = pngBytes.AsSpan(pos + 8, len);
            int totalChunkLen = 12 + len;

            // Replace any previous build chunk cleanly
            if (IsBuildTextChunk(type, data))
            {
                pos += totalChunkLen;
                continue;
            }

            if (type.SequenceEqual(IendChunkType))
            {
                output.Write(payloadChunk, 0, payloadChunk.Length);
                wrotePayload = true;
            }

            output.Write(pngBytes, pos, totalChunkLen);
            pos += totalChunkLen;

            if (type.SequenceEqual(IendChunkType))
                break;
        }

        if (!wrotePayload)
            throw new InvalidDataException("PNG image is missing an IEND chunk.");

        return output.ToArray();
    }

    public static bool TryExtractJson(byte[] pngBytes, out string? json)
    {
        json = null;
        if (pngBytes == null || !HasPngSignature(pngBytes))
            return false;

        int pos = PngSignature.Length;
        while (pos + 12 <= pngBytes.Length)
        {
            uint lenU = BinaryPrimitives.ReadUInt32BigEndian(pngBytes.AsSpan(pos, 4));
            if (lenU > int.MaxValue || pos + 12 + (long)lenU > pngBytes.Length)
                return false;

            int len = (int)lenU;
            ReadOnlySpan<byte> type = pngBytes.AsSpan(pos + 4, 4);
            ReadOnlySpan<byte> data = pngBytes.AsSpan(pos + 8, len);
            uint storedCrc = BinaryPrimitives.ReadUInt32BigEndian(pngBytes.AsSpan(pos + 8 + len, 4));

            if (IsBuildTextChunk(type, data))
            {
                uint computedCrc = ComputeCrc32(type, data);
                if (computedCrc != storedCrc)
                    return false;

                ReadOnlySpan<byte> asciiPayload = data[(KeywordBytes.Length + 1)..];
                if (asciiPayload.Length == 0 || asciiPayload.Length > MaxCompressedBytes * 2)
                    return false;

                try
                {
                    string base64 = Encoding.ASCII.GetString(asciiPayload);
                    byte[] compressed = Convert.FromBase64String(base64);
                    if (compressed.Length > MaxCompressedBytes)
                        return false;

                    json = DecompressFromGzip(compressed);
                    return !string.IsNullOrWhiteSpace(json);
                }
                catch
                {
                    return false;
                }
            }

            if (type.SequenceEqual(IendChunkType))
                break;

            pos += 12 + len;
        }

        return false;
    }

    private static bool IsBuildTextChunk(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        if (!type.SequenceEqual(TextChunkType))
            return false;
        if (data.Length <= KeywordBytes.Length)
            return false;
        return data[..KeywordBytes.Length].SequenceEqual(KeywordBytes)
            && data[KeywordBytes.Length] == 0;
    }

    private static byte[] CompressToAsciiBase64(string json)
    {
        byte[] raw = Encoding.UTF8.GetBytes(json);
        using var ms = new MemoryStream();
        using (var gzip = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(raw, 0, raw.Length);
        return Encoding.ASCII.GetBytes(Convert.ToBase64String(ms.ToArray()));
    }

    private static string DecompressFromGzip(byte[] compressed)
    {
        using var input = new MemoryStream(compressed);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        byte[] buffer = new byte[8192];
        int totalRead = 0;
        int read;
        while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
        {
            totalRead += read;
            if (totalRead > MaxDecompressedBytes)
                throw new InvalidDataException("Decompressed build payload exceeds maximum allowed size.");
            output.Write(buffer, 0, read);
        }
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static byte[] BuildTextChunk(byte[] asciiValue)
    {
        int dataLen = KeywordBytes.Length + 1 + asciiValue.Length;
        byte[] chunk = new byte[12 + dataLen];
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(0, 4), (uint)dataLen);
        TextChunkType.CopyTo(chunk, 4);
        KeywordBytes.CopyTo(chunk, 8);
        chunk[8 + KeywordBytes.Length] = 0;
        asciiValue.CopyTo(chunk, 9 + KeywordBytes.Length);

        uint crc = ComputeCrc32(chunk.AsSpan(4, 4), chunk.AsSpan(8, dataLen));
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + dataLen, 4), crc);
        return chunk;
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < type.Length; i++)
            crc = CrcTable[(crc ^ type[i]) & 0xFF] ^ (crc >> 8);
        for (int i = 0; i < data.Length; i++)
            crc = CrcTable[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
            table[n] = c;
        }
        return table;
    }
}
