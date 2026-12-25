using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;

namespace FOCalcNext.Core.Engine;

/// <summary>
/// Manages the active character build and independent deep-cloned level snapshots (Progress[1..36] + baseline [0]).
/// Zero shared mutable collections ever exist between Player and Progress snapshots.
/// </summary>
public sealed class BuildSession
{
    public const int SnapshotArrayLength = GameConstants.MaxLevel + 1; // index 0 = creation baseline, 1..36 = level snapshots

    public CharacterBuildState Player { get; private set; }
    public CharacterBuildState?[] Progress { get; private set; }
    public List<string> ActionLogs { get; } = new();
    public DrugOverlayState Drugs { get; } = new();

    public BuildSession()
    {
        Player = new CharacterBuildState();
        Progress = new CharacterBuildState?[SnapshotArrayLength];
        Progress[0] = Player.DeepClone();
    }

    public void AppendActionLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        ActionLogs.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
        if (ActionLogs.Count > 50)
            ActionLogs.RemoveAt(0);
    }

    public ComputedCharacter Computed => BuildCalculator.Calculate(Player, Drugs);

    public void SaveCreationBaseline()
    {
        Progress[0] = Player.DeepClone();
    }

    public bool EnterProgressionFromCreation(out IReadOnlyList<string> errors)
    {
        if (!Player.ProgressionStarted)
        {
            var validation = BuildOperations.ValidateCreation(Player);
            if (!validation.IsValid)
            {
                errors = validation.Errors;
                return false;
            }

            Progress = new CharacterBuildState?[SnapshotArrayLength];
            Player.Level = GameConstants.MinLevel;
            Player.FreeSkillPoints = 0;
            Player.PendingPerkPoints = 0;
            Player.SelectedPerks.Clear();
            Player.LevelHistory.Clear();
            Player.ManualSkillSteps = CharacterBuildState.CreateEmptyManualSteps();
            BuildOperations.ResetBooks(Player);
            Player.AppliedChipIds.Clear();
            Player.AppliedQuestIds.Clear();
            Player.AppliedRadioQuestIds.Clear();
            Player.PurchasedBonusIds.Clear();
            Player.PurchasedRepairSteps = 0;
            Player.PurchasedLockpickSteps = 0;
            Player.PurchasedQuestIds.Clear();
            Player.QuestAppliedLevels.Clear();
            Player.ExtraTaggedSkill = null;
            Player.LevelLogs.Clear();
            Player.ProgressionStarted = true;

            Progress[0] = Player.DeepClone();
            Progress[1] = Player.DeepClone();
        }

        errors = Array.Empty<string>();
        return true;
    }

    public void ResetToCreationBaseline()
    {
        var baseline = Progress[0]?.DeepClone() ?? new CharacterBuildState();
        baseline.ProgressionStarted = false;
        baseline.Level = GameConstants.MinLevel;
        baseline.FreeSkillPoints = 0;
        baseline.PendingPerkPoints = 0;
        baseline.SelectedPerks.Clear();
        baseline.LevelHistory.Clear();
        baseline.ManualSkillSteps = CharacterBuildState.CreateEmptyManualSteps();
        BuildOperations.ResetBooks(baseline);
        baseline.AppliedChipIds.Clear();
        baseline.AppliedQuestIds.Clear();
        baseline.AppliedRadioQuestIds.Clear();
        baseline.PurchasedBonusIds.Clear();
        baseline.PurchasedRepairSteps = 0;
        baseline.PurchasedLockpickSteps = 0;
        baseline.PurchasedQuestIds.Clear();
        baseline.QuestAppliedLevels.Clear();
        baseline.ExtraTaggedSkill = null;
        baseline.LevelLogs.Clear();

        Drugs.Clear();
        Drugs.Active = false;
        Player = baseline;
        Progress = new CharacterBuildState?[SnapshotArrayLength];
        Progress[0] = Player.DeepClone();
    }

    public void ResetProgressionKeepCreation()
    {
        var baseline = Progress[0]?.DeepClone() ?? new CharacterBuildState();
        baseline.ProgressionStarted = true;
        baseline.Level = GameConstants.MinLevel;
        baseline.FreeSkillPoints = 0;
        baseline.PendingPerkPoints = 0;
        baseline.SelectedPerks.Clear();
        baseline.LevelHistory.Clear();
        baseline.ManualSkillSteps = CharacterBuildState.CreateEmptyManualSteps();
        BuildOperations.ResetBooks(baseline);
        baseline.AppliedChipIds.Clear();
        baseline.AppliedQuestIds.Clear();
        baseline.AppliedRadioQuestIds.Clear();
        baseline.PurchasedBonusIds.Clear();
        baseline.PurchasedRepairSteps = 0;
        baseline.PurchasedLockpickSteps = 0;
        baseline.PurchasedQuestIds.Clear();
        baseline.QuestAppliedLevels.Clear();
        baseline.ExtraTaggedSkill = null;
        baseline.LevelLogs.Clear();

        Drugs.Clear();
        Drugs.Active = false;
        Player = baseline;
        Progress = new CharacterBuildState?[SnapshotArrayLength];
        Progress[0] = Player.DeepClone();
        Progress[1] = Player.DeepClone();
    }

    public void ResetAll()
    {
        Drugs.Clear();
        Drugs.Active = false;
        Player = new CharacterBuildState();
        Progress = new CharacterBuildState?[SnapshotArrayLength];
        Progress[0] = Player.DeepClone();
    }

    public void UpdateCurrentLevelLog()
    {
        var prev = GetPreviousLevelSnapshot(Player.Level);
        Player.LevelLogs[Player.Level] = BuildOperations.BuildLevelDiffLog(prev, Player);
    }

    public CharacterBuildState? GetPreviousLevelSnapshot(int level)
    {
        if (level <= 1)
            return Progress[0];
        return (level - 1) >= 0 && (level - 1) < Progress.Length ? Progress[level - 1] : null;
    }

    public string BuildFullLogText()
    {
        UpdateCurrentLevelLog();
        var sb = new System.Text.StringBuilder();
        for (int lvl = GameConstants.MinLevel; lvl < Player.Level; lvl++)
        {
            var snap = Progress[lvl];
            if (snap != null && snap.LevelLogs.TryGetValue(lvl, out var text) && !string.IsNullOrEmpty(text))
                sb.Append(text);
        }
        if (Player.LevelLogs.TryGetValue(Player.Level, out var curText) && !string.IsNullOrEmpty(curText))
            sb.Append(curText);
        return sb.ToString();
    }

    public bool LevelUp()
    {
        if (Player.Level >= GameConstants.MaxLevel)
            return false;

        UpdateCurrentLevelLog();
        Progress[Player.Level] = Player.DeepClone();

        if (!BuildOperations.LevelUp(Player))
            return false;

        Progress[Player.Level] = Player.DeepClone();
        UpdateCurrentLevelLog();
        return true;
    }

    public bool LevelDown()
    {
        if (Player.Level <= GameConstants.MinLevel)
            return false;

        int targetLevel = Player.Level - 1;
        var targetSnap = Progress[targetLevel];
        if (targetSnap == null)
            return false;

        Player = targetSnap.DeepClone();
        for (int lvl = targetLevel + 1; lvl < Progress.Length; lvl++)
            Progress[lvl] = null;

        UpdateCurrentLevelLog();
        return true;
    }

    public bool TrySelectPerk(int perkId, SkillId? extraTagSkill, out string? error)
    {
        int levelBefore = Player.Level;
        UpdateCurrentLevelLog();
        Progress[levelBefore] = Player.DeepClone();

        if (!BuildOperations.TrySelectPerk(Player, perkId, extraTagSkill, out error))
            return false;

        // Preserve Progress[levelBefore] as the pre-perk snapshot when "Прямо сейчас" (44) levels up,
        // so rolling back from levelBefore + 1 cleanly restores the unspent perk point.
        Progress[Player.Level] = Player.DeepClone();

        UpdateCurrentLevelLog();
        return true;
    }

    public int GetSkillFloorForCurrentLevel(SkillId skillId)
    {
        var prev = GetPreviousLevelSnapshot(Player.Level);
        if (prev == null)
            return BuildCalculator.Calculate(Player).GetSkillMin(skillId);
        return BuildCalculator.Calculate(prev).GetSkill(skillId);
    }

    /// <summary>
    /// Atomically replaces the session state only after validation passes.
    /// </summary>
    public void ReplaceValidatedState(
        CharacterBuildState loadedPlayer,
        CharacterBuildState?[] loadedProgress,
        IReadOnlyList<string>? loadedActionLogs = null)
    {
        var clonedProgress = new CharacterBuildState?[SnapshotArrayLength];
        for (int i = 0; i < Math.Min(clonedProgress.Length, loadedProgress.Length); i++)
            clonedProgress[i] = loadedProgress[i]?.DeepClone();

        if (clonedProgress[0] == null)
            clonedProgress[0] = loadedPlayer.DeepClone();

        Drugs.Clear();
        Drugs.Active = false;
        Player = loadedPlayer.DeepClone();
        Progress = clonedProgress;
        if (loadedActionLogs != null)
        {
            ActionLogs.Clear();
            foreach (var entry in loadedActionLogs)
            {
                if (!string.IsNullOrWhiteSpace(entry))
                    ActionLogs.Add(entry);
            }
            if (ActionLogs.Count > 50)
                ActionLogs.RemoveRange(0, ActionLogs.Count - 50);
        }
        UpdateCurrentLevelLog();
    }
}
