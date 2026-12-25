namespace FOCalcNext.Core.Domain;

/// <summary>
/// Serializable, mutable-free-by-contract character state. Always clone via DeepClone()
/// when storing level snapshots so snapshots can never mutate one another.
/// </summary>
public sealed class CharacterBuildState
{
    /// <summary>Base SPECIAL values allocated manually by the user (without traits/perks/chips/quests).</summary>
    public int[] BaseStats { get; set; } = CreateDefaultBaseStats();

    /// <summary>Unspent SPECIAL points during character creation.</summary>
    public int FreeStatPoints { get; set; } = GameConstants.StartingFreeStatPoints;

    /// <summary>Selected traits (max 2, stored by stable TraitId).</summary>
    public List<TraitId> SelectedTraits { get; set; } = new();

    /// <summary>Initial 3 tagged skills chosen during character creation (max 3).</summary>
    public List<SkillId> InitialTaggedSkills { get; set; } = new();

    /// <summary>Optional 4th tagged skill granted by perk 77 "Новый навык".</summary>
    public SkillId? ExtraTaggedSkill { get; set; }

    /// <summary>Character karma used to validate karma-gated perks (e.g. perk 29 "Безвредность" requires +50).</summary>
    public int Karma { get; set; }

    /// <summary>Current character level (1..36).</summary>
    public int Level { get; set; } = GameConstants.MinLevel;

    /// <summary>Number of unspent perk selections (replaces fragile bool PerkIsAvailable).</summary>
    public int PendingPerkPoints { get; set; }

    /// <summary>Ordered history of picked perks (max 12).</summary>
    public List<SelectedPerkEntry> SelectedPerks { get; set; } = new();

    /// <summary>History of level-up transitions from level 1 to current Level.</summary>
    public List<LevelUpRecord> LevelHistory { get; set; } = new();

    /// <summary>Skill points currently available to spend.</summary>
    public int FreeSkillPoints { get; set; }

    /// <summary>
    /// Exact stack of manual skill raises per skill index (0..17).
    /// Guarantees lossless raise/lower across every threshold and capped 299->300 tagged step.
    /// </summary>
    public List<List<SkillManualStep>> ManualSkillSteps { get; set; } = CreateEmptyManualSteps();

    /// <summary>Total skill percentage gained from books per skill index (0..17).</summary>
    public int[] BookBonusBySkill { get; set; } = new int[GameConstants.SkillCount];

    /// <summary>Number of books read per skill index (0..17).</summary>
    public int[] BooksReadBySkill { get; set; } = new int[GameConstants.SkillCount];

    /// <summary>Total count of books successfully read (only incremented when skill actually increased).</summary>
    public int TotalBooksRead { get; set; }

    /// <summary>Applied implants/chips by stable ChipId (unique set semantics).</summary>
    public List<ChipId> AppliedChipIds { get; set; } = new();

    /// <summary>Applied quests by stable QuestId (unique set semantics — prevents re-applying one-time quests).</summary>
    public List<QuestId> AppliedQuestIds { get; set; } = new();

    /// <summary>Applied radio quests by stable string ID (e.g. "rq_hp", "rq_small_guns").</summary>
    public List<string> AppliedRadioQuestIds { get; set; } = new();

    /// <summary>Number of repeatable +6 flat Repair regular radio quest steps.</summary>
    public int RadioRepairSteps { get; set; }

    /// <summary>Number of repeatable +6 flat Lockpick regular radio quest steps.</summary>
    public int RadioLockpickSteps { get; set; }

    /// <summary>Number of repeatable +6 flat Outdoorsman regular radio quest steps.</summary>
    public int RadioOutdoorsmanSteps { get; set; }

    /// <summary>Applied single-pick purchased bonuses ("Покупные бонусы") by stable string ID.</summary>
    public List<string> PurchasedBonusIds { get; set; } = new();

    /// <summary>Number of repeatable +50 Repair purchased bonus steps (each costs 500 000).</summary>
    public int PurchasedRepairSteps { get; set; }

    /// <summary>Number of repeatable +50 Lockpick purchased bonus steps (each costs 500 000).</summary>
    public int PurchasedLockpickSteps { get; set; }

    /// <summary>Quests switched to "Покупка" mode (bypasses quest requirements for that quest, adds cost).</summary>
    public List<QuestId> PurchasedQuestIds { get; set; } = new();

    /// <summary>Character level at which each quest was applied (tracks level-2 Endurance cost).</summary>
    public Dictionary<QuestId, int> QuestAppliedLevels { get; set; } = new();

    /// <summary>Number of repeatable Holodisk bonuses applied (+6 free SP each, up to 10).</summary>
    public int HolodiskSteps { get; set; }

    /// <summary>Active post-build mutation (irreversible in game; blocks new implants/radio quests/SF purchases).</summary>
    public MutationType SelectedMutation { get; set; } = MutationType.None;

    /// <summary>Ghoul Jet toggle (only applies Ghoul crit/combat-skill bonuses vs penalties).</summary>
    public bool GhoulOnJet { get; set; }

    /// <summary>Optional combat skill purchased in SF bunker for RobotSentry (EnergyWeapons) or RobotHumanoid (any of 3) set strictly to 300%.</summary>
    public SkillId? RobotPurchasedCombatSkill { get; set; }

    /// <summary>Cached creation baseline flag indicating whether progression has started.</summary>
    public bool ProgressionStarted { get; set; }

    /// <summary>Log lines generated for each level transition (indexed by level number).</summary>
    public Dictionary<int, string> LevelLogs { get; set; } = new();

    public static int[] CreateDefaultBaseStats()
    {
        var stats = new int[GameConstants.StatCount];
        for (int i = 0; i < stats.Length; i++)
            stats[i] = GameConstants.StartingStatValue;
        return stats;
    }

    public static List<List<SkillManualStep>> CreateEmptyManualSteps()
    {
        var list = new List<List<SkillManualStep>>(GameConstants.SkillCount);
        for (int i = 0; i < GameConstants.SkillCount; i++)
            list.Add(new List<SkillManualStep>());
        return list;
    }

    public bool HasPerk(int perkId)
    {
        for (int i = 0; i < SelectedPerks.Count; i++)
        {
            if (SelectedPerks[i].PerkId == perkId)
                return true;
        }
        return false;
    }

    public int GetPerkRankCount(int perkId)
    {
        int count = 0;
        for (int i = 0; i < SelectedPerks.Count; i++)
        {
            if (SelectedPerks[i].PerkId == perkId)
                count++;
        }
        return count;
    }

    public bool IsSkillTagged(SkillId skillId)
    {
        return InitialTaggedSkills.Contains(skillId) || ExtraTaggedSkill == skillId;
    }

    public int GetTotalTaggedCount()
    {
        int count = InitialTaggedSkills.Count;
        if (ExtraTaggedSkill.HasValue && !InitialTaggedSkills.Contains(ExtraTaggedSkill.Value))
            count++;
        return count;
    }

    public CharacterBuildState DeepClone()
    {
        var clone = new CharacterBuildState
        {
            BaseStats = (int[])BaseStats.Clone(),
            FreeStatPoints = FreeStatPoints,
            SelectedTraits = new List<TraitId>(SelectedTraits),
            InitialTaggedSkills = new List<SkillId>(InitialTaggedSkills),
            ExtraTaggedSkill = ExtraTaggedSkill,
            Karma = Karma,
            Level = Level,
            PendingPerkPoints = PendingPerkPoints,
            SelectedPerks = SelectedPerks.Select(p => p with { }).ToList(),
            LevelHistory = LevelHistory.Select(l => l with { }).ToList(),
            FreeSkillPoints = FreeSkillPoints,
            ManualSkillSteps = ManualSkillSteps
                .Select(steps => steps.Select(s => s with { }).ToList())
                .ToList(),
            BookBonusBySkill = (int[])BookBonusBySkill.Clone(),
            BooksReadBySkill = (int[])BooksReadBySkill.Clone(),
            TotalBooksRead = TotalBooksRead,
            AppliedChipIds = new List<ChipId>(AppliedChipIds),
            AppliedQuestIds = new List<QuestId>(AppliedQuestIds),
            AppliedRadioQuestIds = new List<string>(AppliedRadioQuestIds),
            RadioRepairSteps = RadioRepairSteps,
            RadioLockpickSteps = RadioLockpickSteps,
            RadioOutdoorsmanSteps = RadioOutdoorsmanSteps,
            PurchasedBonusIds = new List<string>(PurchasedBonusIds),
            PurchasedRepairSteps = PurchasedRepairSteps,
            PurchasedLockpickSteps = PurchasedLockpickSteps,
            PurchasedQuestIds = new List<QuestId>(PurchasedQuestIds),
            QuestAppliedLevels = new Dictionary<QuestId, int>(QuestAppliedLevels),
            HolodiskSteps = HolodiskSteps,
            SelectedMutation = SelectedMutation,
            GhoulOnJet = GhoulOnJet,
            RobotPurchasedCombatSkill = RobotPurchasedCombatSkill,
            ProgressionStarted = ProgressionStarted,
            LevelLogs = new Dictionary<int, string>(LevelLogs)
        };

        while (clone.ManualSkillSteps.Count < GameConstants.SkillCount)
            clone.ManualSkillSteps.Add(new List<SkillManualStep>());

        return clone;
    }
}
