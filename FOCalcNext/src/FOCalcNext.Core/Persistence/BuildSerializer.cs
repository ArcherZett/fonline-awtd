using System.Text.Json;
using System.Text.Json.Serialization;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.Core.Persistence;

public sealed class BuildFileEnvelope
{
    public string Format { get; set; } = "FOCalcNext.Build";
    public int SchemaVersion { get; set; } = GameConstants.BuildSchemaVersion;
    public string CatalogVersion { get; set; } = GameConstants.CatalogVersion;
    public int PerkCount { get; set; } = GameConstants.ExpectedPerkCount;
    public DateTime SavedAtUtc { get; set; } = DateTime.UtcNow;
    public CharacterBuildState Player { get; set; } = new();
    public CharacterBuildState?[] Progress { get; set; } = new CharacterBuildState?[BuildSession.SnapshotArrayLength];
    public List<string> ActionLogs { get; set; } = new();
}

public sealed record BuildLoadResult(
    bool Success,
    string? ErrorMessage,
    CharacterBuildState? Player = null,
    CharacterBuildState?[]? Progress = null,
    IReadOnlyList<string>? ActionLogs = null);

/// <summary>
/// Safe, versioned JSON serializer for .build files. Replaces insecure BinaryFormatter completely.
/// Validates schemaVersion, catalogVersion, perk count, array bounds, and character invariants
/// before allowing the caller to replace the active BuildSession.
/// </summary>
public static class BuildSerializer
{
    public const string InvalidBuildImageMessage = "Выбранный файл не является сохраненным билдом";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string SerializeToJson(BuildSession session)
    {
        if (session == null)
            throw new ArgumentNullException(nameof(session));

        var envelope = new BuildFileEnvelope
        {
            SchemaVersion = GameConstants.BuildSchemaVersion,
            CatalogVersion = GameConstants.CatalogVersion,
            PerkCount = PerkCatalog.All.Count,
            SavedAtUtc = DateTime.UtcNow,
            Player = session.Player.DeepClone(),
            Progress = session.Progress.Select(p => p?.DeepClone()).ToArray(),
            ActionLogs = new List<string>(session.ActionLogs)
        };

        return JsonSerializer.Serialize(envelope, JsonOptions);
    }

    public static void SaveToFile(string filePath, BuildSession session)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Не указан путь для сохранения файла билда.", nameof(filePath));

        string json = SerializeToJson(session);
        string tempPath = filePath + ".tmp";
        File.WriteAllText(tempPath, json);
        MoveTempOverTarget(tempPath, filePath);
    }

    public static void SaveToPngFile(string filePath, byte[] rawPngBytes, BuildSession session)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Не указан путь для сохранения PNG-файла билда.", nameof(filePath));
        if (rawPngBytes == null || rawPngBytes.Length == 0)
            throw new ArgumentException("Отсутствуют данные PNG-скриншота.", nameof(rawPngBytes));

        string json = SerializeToJson(session);
        byte[] embeddedPng = PngBuildCodec.EmbedJson(rawPngBytes, json);
        string tempPath = filePath + ".tmp";
        File.WriteAllBytes(tempPath, embeddedPng);
        MoveTempOverTarget(tempPath, filePath);
    }

    public static void SaveRawImageFile(string filePath, byte[] rawPngBytes)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Не указан путь для сохранения изображения билда.", nameof(filePath));
        if (rawPngBytes == null || rawPngBytes.Length == 0)
            throw new ArgumentException("Отсутствуют данные PNG-скриншота.", nameof(rawPngBytes));

        string tempPath = filePath + ".tmp";
        File.WriteAllBytes(tempPath, rawPngBytes);
        MoveTempOverTarget(tempPath, filePath);
    }

    private static void MoveTempOverTarget(string tempPath, string filePath)
    {
        try
        {
            // Avoid File.Replace (ReplaceFileW), which can leave files with empty/stripped ACLs on Windows.
            File.Move(tempPath, filePath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch
            {
                // Preserve the original save exception.
            }
            throw;
        }
    }

    public static BuildLoadResult LoadFromPngFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return new BuildLoadResult(false, InvalidBuildImageMessage);

        try
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            if (!PngBuildCodec.TryExtractJson(bytes, out string? json) || string.IsNullOrWhiteSpace(json))
                return new BuildLoadResult(false, InvalidBuildImageMessage);

            var result = LoadFromJson(json);
            if (!result.Success)
                return new BuildLoadResult(false, InvalidBuildImageMessage);

            return result;
        }
        catch (IOException)
        {
            return new BuildLoadResult(false, InvalidBuildImageMessage);
        }
        catch (UnauthorizedAccessException)
        {
            return new BuildLoadResult(false, InvalidBuildImageMessage);
        }
    }

    public static BuildLoadResult LoadFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new BuildLoadResult(false, "Файл билда пуст.");

        BuildFileEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<BuildFileEnvelope>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            return new BuildLoadResult(false, $"Повреждённый или несовместимый формат файла билда (ожидался JSON FOCalcNext): {ex.Message}");
        }

        if (envelope == null)
            return new BuildLoadResult(false, "Не удалось прочитать структуру билда.");

        if (!string.Equals(envelope.Format, "FOCalcNext.Build", StringComparison.Ordinal))
            return new BuildLoadResult(false, $"Неподдерживаемый формат файла: «{envelope.Format}».");

        bool isCurrentSchema = envelope.SchemaVersion == GameConstants.BuildSchemaVersion
            && (string.Equals(envelope.CatalogVersion, GameConstants.CatalogVersion, StringComparison.Ordinal)
                || string.Equals(envelope.CatalogVersion, GameConstants.LegacyCatalogVersionV11, StringComparison.Ordinal));
        bool isLegacyV6Schema = envelope.SchemaVersion == GameConstants.LegacyBuildSchemaVersionV6
            && string.Equals(envelope.CatalogVersion, GameConstants.LegacyCatalogVersionV10, StringComparison.Ordinal);
        bool isLegacyV5Schema = envelope.SchemaVersion == GameConstants.LegacyBuildSchemaVersionV5
            && string.Equals(envelope.CatalogVersion, GameConstants.LegacyCatalogVersionV9, StringComparison.Ordinal);
        bool isLegacyV4Schema = envelope.SchemaVersion == GameConstants.LegacyBuildSchemaVersionV4
            && string.Equals(envelope.CatalogVersion, GameConstants.LegacyCatalogVersionV8, StringComparison.Ordinal);
        bool isLegacyV3Schema = envelope.SchemaVersion == GameConstants.LegacyBuildSchemaVersionV3
            && string.Equals(envelope.CatalogVersion, GameConstants.LegacyCatalogVersionV7, StringComparison.Ordinal);
        bool isLegacyV2Schema = envelope.SchemaVersion == GameConstants.LegacyBuildSchemaVersionV2
            && string.Equals(envelope.CatalogVersion, GameConstants.LegacyCatalogVersionV6, StringComparison.Ordinal);

        if (!isCurrentSchema && !isLegacyV6Schema && !isLegacyV5Schema && !isLegacyV4Schema && !isLegacyV3Schema && !isLegacyV2Schema)
        {
            if (envelope.SchemaVersion != GameConstants.BuildSchemaVersion)
                return new BuildLoadResult(false, $"Несовместимая версия схемы билда: {envelope.SchemaVersion} (ожидалась {GameConstants.BuildSchemaVersion}).");
            return new BuildLoadResult(false, $"Несовместимая версия каталога перков/данных: «{envelope.CatalogVersion}» (ожидалась «{GameConstants.CatalogVersion}»).");
        }

        if (envelope.PerkCount != GameConstants.ExpectedPerkCount)
            return new BuildLoadResult(false, $"Неверное количество перков в файле: {envelope.PerkCount} (ожидалось {GameConstants.ExpectedPerkCount}).");

        if (envelope.Player == null)
            return new BuildLoadResult(false, "В файле отсутствует состояние персонажа (Player).");

        if (!ValidateStateShape(envelope.Player, out var shapeError))
            return new BuildLoadResult(false, $"Повреждённое состояние Player: {shapeError}");

        var normalizedProgress = new CharacterBuildState?[BuildSession.SnapshotArrayLength];
        if (envelope.Progress != null)
        {
            int copyLen = Math.Min(normalizedProgress.Length, envelope.Progress.Length);
            for (int i = 0; i < copyLen; i++)
            {
                var snap = envelope.Progress[i];
                if (snap == null)
                    continue;
                if (!ValidateStateShape(snap, out var snapError))
                    return new BuildLoadResult(false, $"Повреждённый снимок уровня [{i}]: {snapError}");
                normalizedProgress[i] = snap;
            }
        }

        if (envelope.Player.ProgressionStarted)
        {
            var buildValidation = BuildOperations.ValidateCompletedBuild(envelope.Player);
            if (!buildValidation.IsValid)
                return new BuildLoadResult(false, "Билд не прошёл проверку целостности: " + string.Join(" ", buildValidation.Errors));
        }
        else if (envelope.Player.FreeStatPoints < 0 || envelope.Player.SelectedTraits.Count > GameConstants.MaxTraits || envelope.Player.InitialTaggedSkills.Count > GameConstants.InitialTagCount)
        {
            return new BuildLoadResult(false, "Стартовое состояние персонажа содержит недопустимые значения.");
        }

        return new BuildLoadResult(true, null, envelope.Player, normalizedProgress, envelope.ActionLogs ?? new List<string>());
    }

    public static BuildLoadResult LoadFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return new BuildLoadResult(false, "Файл билда не найден.");

        try
        {
            string json = File.ReadAllText(filePath);
            return LoadFromJson(json);
        }
        catch (IOException ex)
        {
            return new BuildLoadResult(false, $"Ошибка чтения файла билда: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return new BuildLoadResult(false, $"Нет доступа к файлу билда: {ex.Message}");
        }
    }

    private static bool ValidateStateShape(CharacterBuildState state, out string? error)
    {
        error = null;

        if (state.BaseStats == null || state.BaseStats.Length != GameConstants.StatCount)
        {
            error = "неверная длина массива BaseStats.";
            return false;
        }

        if (state.BookBonusBySkill == null || state.BookBonusBySkill.Length != GameConstants.SkillCount)
        {
            error = "неверная длина массива BookBonusBySkill.";
            return false;
        }

        if (state.BooksReadBySkill == null || state.BooksReadBySkill.Length != GameConstants.SkillCount)
        {
            error = "неверная длина массива BooksReadBySkill.";
            return false;
        }

        if (state.ManualSkillSteps == null || state.ManualSkillSteps.Count != GameConstants.SkillCount)
        {
            error = "неверная длина списка ManualSkillSteps.";
            return false;
        }

        if (state.ManualSkillSteps.Any(steps => steps == null || steps.Any(step => step == null)))
        {
            error = "обнаружен пустой элемент в истории распределения навыков ManualSkillSteps.";
            return false;
        }

        state.SelectedTraits ??= new List<TraitId>();
        state.InitialTaggedSkills ??= new List<SkillId>();
        state.SelectedPerks ??= new List<SelectedPerkEntry>();
        state.LevelHistory ??= new List<LevelUpRecord>();
        state.AppliedChipIds ??= new List<ChipId>();
        state.AppliedQuestIds ??= new List<QuestId>();
        state.AppliedRadioQuestIds ??= new List<string>();
        state.PurchasedBonusIds ??= new List<string>();
        state.PurchasedQuestIds ??= new List<QuestId>();
        state.QuestAppliedLevels ??= new Dictionary<QuestId, int>();
        state.LevelLogs ??= new Dictionary<int, string>();

        if (state.SelectedTraits.Any(t => !Enum.IsDefined(typeof(TraitId), t)))
        {
            error = "найден неизвестный идентификатор трейта.";
            return false;
        }

        if (state.InitialTaggedSkills.Any(s => !Enum.IsDefined(typeof(SkillId), s)))
        {
            error = "найден неизвестный идентификатор навыка.";
            return false;
        }

        if (state.ExtraTaggedSkill.HasValue && !Enum.IsDefined(typeof(SkillId), state.ExtraTaggedSkill.Value))
        {
            error = "найден неизвестный идентификатор дополнительного навыка.";
            return false;
        }

        if (state.SelectedPerks.Any(p =>
            p == null
            || !PerkCatalog.TryGetById(p.PerkId, out _)
            || (p.ChosenTagSkill.HasValue && !Enum.IsDefined(typeof(SkillId), p.ChosenTagSkill.Value))))
        {
            error = "найден неизвестный или повреждённый перк.";
            return false;
        }

        if (state.LevelHistory.Any(l => l == null))
        {
            error = "обнаружен пустой элемент в истории уровней LevelHistory.";
            return false;
        }

        if (state.AppliedChipIds.Any(c => !Enum.IsDefined(typeof(ChipId), c)))
        {
            error = "найден неизвестный идентификатор чипа/импланта.";
            return false;
        }

        if (state.AppliedQuestIds.Any(q => !Enum.IsDefined(typeof(QuestId), q)))
        {
            error = "найден неизвестный идентификатор задания.";
            return false;
        }

        MigrateLegacyRadioQuests(state);

        if (state.AppliedRadioQuestIds.Any(id => string.IsNullOrWhiteSpace(id) || !GameCatalog.TryGetRadioQuest(id, out _)))
        {
            error = "найден неизвестный идентификатор радиоквеста.";
            return false;
        }

        if (state.RadioRepairSteps < 0 || state.RadioRepairSteps > GameConstants.MaxRadioRepeatableSteps
            || state.RadioLockpickSteps < 0 || state.RadioLockpickSteps > GameConstants.MaxRadioRepeatableSteps
            || state.RadioOutdoorsmanSteps < 0 || state.RadioOutdoorsmanSteps > GameConstants.MaxRadioRepeatableSteps)
        {
            error = "недопустимое количество шагов повторяемого радиоквеста.";
            return false;
        }

        if (state.PurchasedBonusIds.Any(id => string.IsNullOrWhiteSpace(id) || !GameCatalog.TryGetPurchasedBonus(id, out var pb) || pb == null || pb.Repeatable))
        {
            error = "найден неизвестный идентификатор покупного бонуса.";
            return false;
        }

        if (state.PurchasedRepairSteps < 0 || state.PurchasedRepairSteps > 6
            || state.PurchasedLockpickSteps < 0 || state.PurchasedLockpickSteps > 6)
        {
            error = "недопустимое количество шагов покупки навыка.";
            return false;
        }

        if (state.HolodiskSteps < 0 || state.HolodiskSteps > GameConstants.MaxHolodiskSteps)
        {
            error = $"недопустимое количество голодисков ({state.HolodiskSteps}).";
            return false;
        }

        if (state.PurchasedQuestIds.Any(q => !Enum.IsDefined(typeof(QuestId), q)))
        {
            error = "найден неизвестный идентификатор покупного задания.";
            return false;
        }

        if (!Enum.IsDefined(typeof(MutationType), state.SelectedMutation))
        {
            error = $"неизвестный идентификатор мутации ({state.SelectedMutation}).";
            return false;
        }

        if (state.RobotPurchasedCombatSkill.HasValue && !Enum.IsDefined(typeof(SkillId), state.RobotPurchasedCombatSkill.Value))
        {
            error = "найден неизвестный идентификатор покупного боевого навыка робота.";
            return false;
        }

        if (state.Level < GameConstants.MinLevel || state.Level > GameConstants.MaxLevel)
        {
            error = $"недопустимый уровень ({state.Level}).";
            return false;
        }

        if (state.PendingPerkPoints < 0)
        {
            error = "отрицательное количество доступных перков.";
            return false;
        }

        return true;
    }

    private static void MigrateLegacyRadioQuests(CharacterBuildState state)
    {
        if (state.AppliedRadioQuestIds.Remove("rq_repair"))
            state.RadioRepairSteps = Math.Max(state.RadioRepairSteps, 6);
        if (state.AppliedRadioQuestIds.Remove("rq_lockpick"))
            state.RadioLockpickSteps = Math.Max(state.RadioLockpickSteps, 6);
        if (state.AppliedRadioQuestIds.Remove("rq_outdoorsman"))
            state.RadioOutdoorsmanSteps = Math.Max(state.RadioOutdoorsmanSteps, 6);
    }
}
