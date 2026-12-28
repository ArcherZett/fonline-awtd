namespace FOCalcNext.Core.Domain;

public sealed record SkillDefinition(SkillId Id, string Name, bool HasUiBookShortcut);

public sealed record TraitDefinition(
    TraitId Id,
    string Name,
    string Description,
    bool HasConfirmedNumericEffect,
    string UnconfirmedNote,
    int[] StatBonuses,
    int[] MinEffectiveStatWithTrait,
    int[] SkillBonuses,
    int ActionPointsBonus = 0,
    double CarryWeightMultiplier = 1.0,
    int MeleeDamageBonus = 0,
    int PoisonResistanceMultiplier = 1,
    int RadiationResistanceMultiplier = 1,
    int SequenceBonus = 0,
    int HealingRateBonus = 0,
    int CriticalChanceBonus = 0,
    int SkillPointsRawBonus = 0,
    int PerkIntervalOverride = 0,
    bool SetsLegacyArmorClassZero = false,
    int AntiCritBonus = 0,
    bool ForbidsCriticalHits = false,
    string NonModeledEffectSummary = "");

public sealed record PerkDefinition(
    int Id,
    string Name,
    string Description,
    int MinLevel,
    int MaxRanks,
    int[] RequiredStats,
    int[] RequiredParams,
    int[] RequiredSkills,
    int[] StatBonuses,
    int[] ParamBonuses,
    int[] SkillPointBonuses,
    int[] MutuallyExclusivePerkIds,
    int RequiredKarma = 0,
    bool IsHereAndNow = false,
    bool IsExtraTag = false,
    bool IsBookworm = false,
    bool IsNotWorking = false,
    string? WarningNote = null);

public sealed record ChipDefinition(
    ChipId Id,
    string Name,
    string Description,
    StatId? TargetStat,
    ParamId? TargetParam,
    int Amount);

public sealed record SkillBonusEntry(SkillId Skill, int Amount);

public sealed record QuestRequirementStatus(
    string Text,
    bool IsChecked,
    bool IsMet,
    bool IsBoldWarning = false,
    bool IsBoldDisplayOnly = false);

public sealed record QuestDefinition(
    QuestId Id,
    string Name,
    string Description,
    StatId? TargetStat,
    ParamId? TargetParam,
    int Amount,
    bool IsRemovable = true,
    QuestId[]? MutuallyExclusiveQuestIds = null,
    int MinLevel = 0,
    int MaxLevel = 0,
    bool MinLevelExclusive = false,
    int BypassAllRequirementsAtLevel = 0,
    string? BypassLevelNote = null,
    int MinStrength = 0,
    int MinIntellect = 0,
    bool MinIntellectExclusive = false,
    int MinOutdoorsman = 0,
    bool MinOutdoorsmanExclusive = false,
    int MinSpeech = 0,
    bool MinSpeechExclusive = false,
    string? MinSpeechLabel = null,
    int MinRepair = 0,
    int MaxLockpick = 0,
    bool RequireNoBooksRead = false,
    string? BoldWarningRequirement = null,
    QuestId[]? RequiredQuestIds = null,
    string[]? DisplayOnlyRequirementsBeforeChecks = null,
    string[]? DisplayOnlyRequirements = null,
    string[]? BoldDisplayOnlyRequirements = null,
    SkillBonusEntry[]? SkillBonuses = null,
    string? BoldHint = null,
    int AllSkillsSkillPointBonus = 0,
    bool LevelRangeDisplayOnly = false);

public enum RadioQuestCategory
{
    Parameter = 0,
    SkillPoints = 1,
    Skill = 2
}

public sealed record RadioQuestDefinition(
    string Id,
    string Name,
    string Description,
    RadioQuestCategory Category,
    ParamId? TargetParam = null,
    SkillId? TargetSkill = null,
    int AppliedAmount = 0,
    bool IsPercent = false,
    string? ExclusionGroup = null,
    string? BoldRedWarning = null,
    string? RequiredItems = null);

public enum PurchasedBonusCategory
{
    Parameter = 0,
    SkillPoints = 1,
    Skill = 2
}

public sealed record PurchasedBonusDefinition(
    string Id,
    string Name,
    string Description,
    long Cost,
    PurchasedBonusCategory Category,
    ParamId? TargetParam = null,
    SkillId? TargetSkill = null,
    int AppliedAmount = 0,
    bool IsPercent = false,
    string? ExclusionGroup = null,
    string[]? BlockedRadioQuestIds = null,
    string[]? BlockedRadioExclusionGroups = null,
    bool Repeatable = false);

public sealed record SelectedPerkEntry(
    int PerkId,
    int TakenAtLevel,
    SkillId? ChosenTagSkill = null);

public sealed record SkillManualStep(
    int FromValue,
    int ToValue,
    int CostPaid,
    bool WasTagged,
    bool AfterPerks = false);

public sealed record LevelUpRecord(
    int LevelReached,
    int SkillPointsGained,
    int HpGained,
    bool GrantedPerkPoint);

public sealed record ValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static ValidationResult Ok() => new(true, Array.Empty<string>());
    public static ValidationResult Fail(params string[] errors) => new(false, errors);
}

public sealed record PerkAvailability(bool IsAvailable, IReadOnlyList<string> Reasons);
