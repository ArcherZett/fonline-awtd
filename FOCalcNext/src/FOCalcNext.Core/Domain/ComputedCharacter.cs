namespace FOCalcNext.Core.Domain;

public sealed record ParamModifierInfo(
    int BaselineValue,
    int FinalValue,
    int NetDelta,
    int PositiveFactorCount,
    int NegativeFactorCount,
    bool WasClampedOrZeroed,
    string Summary)
{
    /// <summary>
    /// 7-step net factor scale:
    /// -3 = bold bright red, -2 = bright red, -1 = orange, 0 = normal,
    /// +1 = light blue, +2 = green, +3 = bold green.
    /// Opposite factors cancel one step each (e.g. 2 positive + 1 negative = +1).
    /// </summary>
    public int ColorStage => Math.Clamp(PositiveFactorCount - NegativeFactorCount, -3, 3);
}

/// <summary>
/// Immutable deterministic output produced by BuildCalculator.Calculate().
/// Calling Calculate() repeatedly on the same CharacterBuildState always produces identical results.
/// </summary>
public sealed class ComputedCharacter
{
    public required int[] BaseStats { get; init; }
    public required int[] CreationStatsWithTraits { get; init; }
    public required int[] EffectiveStats { get; init; }
    public required int[] EffectiveParams { get; init; }
    public required ParamModifierInfo[] ParamModifiers { get; init; }
    public required int[] PreManualSkills { get; init; }
    public required int[] PreFlatSkills { get; init; }
    public required int[] EffectiveSkills { get; init; }
    public required int[] SkillMinValues { get; init; }
    public int[] SkillManualRemainderSp { get; init; } = new int[GameConstants.SkillCount];
    public int[] SkillPerkRemainderPoints { get; init; } = new int[GameConstants.SkillCount];
    public required bool[] IsSkillTagged { get; init; }
    public required int PerkInterval { get; init; }
    public required int MaxBooksPerSkill { get; init; }
    public required int TotalBookBonusPercent { get; init; }
    public required int TotalLevelHpGained { get; init; }
    public required int TotalLevelSkillPointsGained { get; init; }
    public required bool WillLosePerkIfMissedNextLevel { get; init; }
    public bool ForbidsCriticalHits { get; init; }
    public IReadOnlyList<int> MutationBonusPerkIds { get; init; } = Array.Empty<int>();
    public IReadOnlyList<string> MutationNonModeledEffects { get; init; } = Array.Empty<string>();
    public bool[] DrugModifiedStats { get; init; } = new bool[GameConstants.StatCount];
    public bool[] DrugModifiedParams { get; init; } = new bool[GameConstants.ParamCount];
    public IReadOnlyList<string> DrugNonModeledEffects { get; init; } = Array.Empty<string>();
    public required IReadOnlyList<string> NonModeledEffects { get; init; }
    public required IReadOnlyList<string> DiagnosticNotes { get; init; }

    public int GetStat(StatId id) => EffectiveStats[(int)id];
    public int GetCreationStat(StatId id) => CreationStatsWithTraits[(int)id];
    public int GetParam(ParamId id) => EffectiveParams[(int)id];
    public ParamModifierInfo GetParamModifier(ParamId id) => ParamModifiers[(int)id];
    public int GetSkill(SkillId id) => EffectiveSkills[(int)id];
    public int GetSkillMin(SkillId id) => SkillMinValues[(int)id];
}
