using System.Globalization;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;

namespace FOCalcNext.Core.Engine;

public sealed record BuildCostLine(string Label, long Cost);

public sealed record BuildCostBreakdown(
    IReadOnlyList<BuildCostLine> Lines,
    IReadOnlyList<BuildCostLine> ImplantLines,
    long ImplantsTotalCost,
    IReadOnlyList<BuildCostLine> OtherLines,
    long TotalCost,
    IReadOnlyList<string> SpecialRequirements);

/// <summary>
/// Pure calculator for total build cost ("Стоимость" tab).
/// Regular radio quests cost 0. Level-2 Endurance NCR quest and "Покупка" quest modes cost 1 000 000 each
/// (never double-charging Endurance if taken at level 2 AND switched to "Покупка").
/// </summary>
public static class BuildCostCalculator
{
    public const long ImplantCost = 125_000;
    public const long QuestPurchaseCost = 1_000_000;
    public const long EnduranceLevel2Cost = 1_000_000;
    public const long NcrQuestOperationCost = GameConstants.NcrQuestOperationCost;
    public const long RepeatableSkillStepCost = 500_000;
    public const string BrotherhoodEnclaveTokensNote = "100 жетонов Анклава";

    private static readonly NumberFormatInfo SpaceGroupedFormat = new()
    {
        NumberGroupSeparator = " ",
        NumberGroupSizes = new[] { 3 },
        NumberDecimalDigits = 0
    };

    public static string FormatAmount(long amount) => amount.ToString("N0", SpaceGroupedFormat);

    public static BuildCostBreakdown Calculate(CharacterBuildState state)
    {
        if (state == null)
            throw new ArgumentNullException(nameof(state));

        var lines = new List<BuildCostLine>();
        var implantLines = new List<BuildCostLine>();
        var otherLines = new List<BuildCostLine>();
        var special = new List<string>();
        long total = 0;
        long implantsTotal = 0;

        void AddLine(string label, long cost, bool isImplant = false)
        {
            var line = new BuildCostLine(label, cost);
            lines.Add(line);
            if (isImplant)
            {
                implantLines.Add(line);
                implantsTotal += cost;
            }
            else
            {
                otherLines.Add(line);
            }
            total += cost;
        }

        // 1. Implants (+125 000 each)
        if (state.AppliedChipIds != null)
        {
            for (int i = 0; i < state.AppliedChipIds.Count; i++)
            {
                var chip = GameCatalog.GetChip(state.AppliedChipIds[i]);
                AddLine($"Имплант: {chip.Name}", ImplantCost, isImplant: true);
            }
        }

        // 2. Quests (paid modes + Endurance taken at level 2 + 50 000 for NCR quest operation)
        if (state.AppliedQuestIds != null)
        {
            for (int i = 0; i < state.AppliedQuestIds.Count; i++)
            {
                var questId = state.AppliedQuestIds[i];
                var quest = GameCatalog.GetQuest(questId);
                bool isPurchased = state.PurchasedQuestIds != null && state.PurchasedQuestIds.Contains(questId);

                if (questId == QuestId.Endurance)
                {
                    bool takenAtLevel2 = state.QuestAppliedLevels != null
                        && state.QuestAppliedLevels.TryGetValue(QuestId.Endurance, out int lvl)
                        && lvl == 2;

                    if (isPurchased)
                        AddLine($"Задание «{quest.Name}» (покупка)", QuestPurchaseCost);
                    else if (takenAtLevel2)
                        AddLine($"Задание «{quest.Name}» (взято на 2 ур.)", EnduranceLevel2Cost);
                    else
                        AddLine($"Задание «{quest.Name}» (операция у Клауса)", NcrQuestOperationCost);
                }
                else if (questId == QuestId.Perception)
                {
                    if (isPurchased)
                        AddLine($"Задание «{quest.Name}» (покупка)", QuestPurchaseCost);
                    else
                        AddLine($"Задание «{quest.Name}» (операция у Клауса)", NcrQuestOperationCost);
                }
                else if (questId == QuestId.ActionPoints && isPurchased)
                {
                    AddLine($"Задание «{quest.Name}» (покупка)", QuestPurchaseCost);
                }
                else if (questId == QuestId.NewRenoLockpick)
                {
                    AddLine($"Задание «{quest.Name}» (Ти-Рей, Нью-Рено)", GameConstants.TeyRayLockpickCost);
                }

                if (questId == QuestId.BrotherhoodMaxHp)
                    special.Add(BrotherhoodEnclaveTokensNote);
            }
        }

        // 3. Single-pick purchased bonuses ("Покупные бонусы")
        if (state.PurchasedBonusIds != null)
        {
            for (int i = 0; i < state.PurchasedBonusIds.Count; i++)
            {
                if (GameCatalog.TryGetPurchasedBonus(state.PurchasedBonusIds[i], out var pb) && pb != null && !pb.Repeatable)
                    AddLine($"Покупка: {pb.Name}", pb.Cost);
            }
        }

        // 4. Repeatable purchased skill bonuses (+50 per step, 500 000 each)
        if (state.PurchasedRepairSteps > 0)
        {
            int bonus = state.PurchasedRepairSteps * 50;
            string suffix = state.PurchasedRepairSteps > 1 ? $" ({state.PurchasedRepairSteps}×50)" : string.Empty;
            AddLine($"Покупка: +{bonus} к Ремонту{suffix}", state.PurchasedRepairSteps * RepeatableSkillStepCost);
        }

        if (state.PurchasedLockpickSteps > 0)
        {
            int bonus = state.PurchasedLockpickSteps * 50;
            string suffix = state.PurchasedLockpickSteps > 1 ? $" ({state.PurchasedLockpickSteps}×50)" : string.Empty;
            AddLine($"Покупка: +{bonus} к Взлому{suffix}", state.PurchasedLockpickSteps * RepeatableSkillStepCost);
        }

        // 5. Mutation (+2 500 000) & Robot combat skill purchase (+2 000 000)
        if (state.SelectedMutation != MutationType.None)
        {
            var mutDef = MutationCatalog.Get(state.SelectedMutation);
            if (mutDef != null)
            {
                AddLine($"Мутация: {mutDef.DisplayName}", mutDef.Cost);
                if (state.RobotPurchasedCombatSkill.HasValue && MutationCatalog.CanPurchaseCombatSkill(state.SelectedMutation))
                {
                    var skillName = GameCatalog.GetSkill(state.RobotPurchasedCombatSkill.Value).Name;
                    AddLine($"Боевой скилл робота: {skillName} → 300%", GameConstants.RobotCombatSkillCost);
                }
            }
        }

        return new BuildCostBreakdown(lines, implantLines, implantsTotal, otherLines, total, special);
    }
}
