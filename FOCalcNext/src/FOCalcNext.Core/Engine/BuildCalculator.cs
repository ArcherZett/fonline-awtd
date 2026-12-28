using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;

namespace FOCalcNext.Core.Engine;

/// <summary>
/// Pure deterministic 8-layer recalculator.
/// Layers:
/// 1. Base SPECIAL
/// 2. Trait modifiers
/// 3. Perk bonuses (stats, params, skill points, extra tag, bookworm)
/// 4. Chip &amp; Quest modifiers
/// 5. Book bonuses
/// 6. Manually allocated skill steps
/// 7. Level-up gains (HP and SP recorded per transition)
/// 8. Derived parameters computed from all preceding layers
/// </summary>
public static class BuildCalculator
{
    public static ComputedCharacter Calculate(CharacterBuildState state, DrugOverlayState? drugs = null)
    {
        if (state == null)
            throw new ArgumentNullException(nameof(state));

        var notes = new List<string>();
        var nonModeledEffects = new List<string>();

        // Layer 1: Base SPECIAL
        int[] baseStats = new int[GameConstants.StatCount];
        int[] creationStats = new int[GameConstants.StatCount];
        int[] effectiveStats = new int[GameConstants.StatCount];
        int[] baselineNoTiqStats = new int[GameConstants.StatCount];
        for (int i = 0; i < GameConstants.StatCount; i++)
        {
            int val = state.BaseStats[i];
            baseStats[i] = val;
            creationStats[i] = val;
            effectiveStats[i] = val;
            baselineNoTiqStats[i] = val;
        }

        // Factor counters for traits, unique perks (shared per PerkId), implants, and quests (NOT level-ups)
        int[] posFactors = new int[GameConstants.ParamCount];
        int[] negFactors = new int[GameConstants.ParamCount];
        bool[] clampedNegative = new bool[GameConstants.ParamCount];
        var factorSources = new List<string>[GameConstants.ParamCount];
        for (int p = 0; p < GameConstants.ParamCount; p++)
            factorSources[p] = new List<string>();

        void AddStatFactorEffects(int[] statDelta, string sourceName)
        {
            // Compare how changing SPECIAL alone affects derived params
            int dStr = statDelta[(int)StatId.Strength];
            int dPer = statDelta[(int)StatId.Perception];
            int dEnd = statDelta[(int)StatId.Endurance];
            int dInt = statDelta[(int)StatId.Intellect];
            int dAgi = statDelta[(int)StatId.Agility];
            int dLck = statDelta[(int)StatId.Luck];

            void Record(ParamId id, int sign, string detail)
            {
                int pi = (int)id;
                if (sign > 0) posFactors[pi]++;
                else if (sign < 0) negFactors[pi]++;
                if (sign != 0)
                    factorSources[pi].Add($"{sourceName}: {detail}");
            }

            if (dStr != 0 || dEnd != 0)
                Record(ParamId.MaxHp, dStr + dEnd * 2, $"{(dStr + dEnd * 2 > 0 ? "+" : "")}{dStr + dEnd * 2}");
            if (dAgi != 0)
                Record(ParamId.ActionPoints, dAgi > 0 ? 1 : -1, dAgi > 0 ? $"+ЛВК({dAgi})" : $"ЛВК({dAgi})");
            if (dStr != 0)
            {
                Record(ParamId.CarryWeight, dStr > 0 ? 1 : -1, dStr > 0 ? $"+СИЛ({dStr})" : $"СИЛ({dStr})");
                Record(ParamId.MeleeDamage, dStr > 0 ? 1 : -1, dStr > 0 ? $"+СИЛ({dStr})" : $"СИЛ({dStr})");
            }
            if (dEnd != 0)
            {
                Record(ParamId.PoisonResistance, dEnd > 0 ? 1 : -1, $"{(dEnd * 5 > 0 ? "+" : "")}{dEnd * 5}%");
                Record(ParamId.RadiationResistance, dEnd > 0 ? 1 : -1, $"{(dEnd * 2 > 0 ? "+" : "")}{dEnd * 2}%");
            }
            if (dPer != 0)
            {
                Record(ParamId.Sequence, dPer > 0 ? 1 : -1, $"{(dPer * 2 > 0 ? "+" : "")}{dPer * 2}");
                Record(ParamId.SightRange, dPer > 0 ? 1 : -1, $"{(dPer * 3 > 0 ? "+" : "")}{dPer * 3}");
            }
            if (dStr != 0 || dEnd != 0)
                Record(ParamId.HealingRate, (dStr + dEnd) > 0 ? 1 : -1, (dStr + dEnd) > 0 ? "+СИЛ/ВН" : "−СИЛ/ВН");
            if (dLck != 0)
                Record(ParamId.CriticalChance, dLck > 0 ? 1 : -1, $"{(dLck > 0 ? "+" : "")}{dLck}%");
            if (dInt != 0)
                Record(ParamId.SkillPointsPerLevel, dInt > 0 ? 1 : -1, $"{(dInt * 2 > 0 ? "+" : "")}{dInt * 2}");
            if (dStr != 0 || dEnd != 0)
                Record(ParamId.HpPerLevel, (dStr + dEnd) > 0 ? 1 : -1, (dStr + dEnd) > 0 ? "+СИЛ/ВН" : "−СИЛ/ВН");
        }

        void RecordDirectFactor(ParamId id, int delta, string sourceName, string label)
        {
            int pi = (int)id;
            if (delta > 0) posFactors[pi]++;
            else if (delta < 0) negFactors[pi]++;
            if (delta != 0)
                factorSources[pi].Add($"{sourceName}: {label}");
        }

        // Layer 2: Traits
        int traitApBonus = 0;
        double traitCarryMult = 1.0;
        int traitMeleeBonus = 0;
        int traitPoisonMult = 1;
        int traitRadMult = 1;
        int traitSeqBonus = 0;
        int traitHealBonus = 0;
        int traitCritBonus = 0;
        int traitAntiCritBonus = 0;
        int traitSpRawBonus = 0;
        bool traitForbidsCrits = false;
        bool traitKamikazeAcZero = false;
        int perkInterval = GameConstants.DefaultPerkInterval;
        int[] traitSkillBonus = new int[GameConstants.SkillCount];

        for (int t = 0; t < state.SelectedTraits.Count; t++)
        {
            var trait = GameCatalog.GetTrait(state.SelectedTraits[t]);
            bool anyStat = false;
            for (int s = 0; s < GameConstants.StatCount; s++)
            {
                int bonus = trait.StatBonuses[s];
                if (bonus != 0)
                {
                    creationStats[s] = Math.Min(GameConstants.MaxCreationStat, creationStats[s] + bonus);
                    effectiveStats[s] += bonus;
                    anyStat = true;
                }
            }

            if (anyStat)
                AddStatFactorEffects(trait.StatBonuses, trait.Name);

            for (int sk = 0; sk < GameConstants.SkillCount; sk++)
                traitSkillBonus[sk] += trait.SkillBonuses[sk];

            traitApBonus += trait.ActionPointsBonus;
            if (trait.ActionPointsBonus != 0)
                RecordDirectFactor(ParamId.ActionPoints, trait.ActionPointsBonus, trait.Name, $"{trait.ActionPointsBonus:+0;−0}");

            traitCarryMult *= trait.CarryWeightMultiplier;
            if (Math.Abs(trait.CarryWeightMultiplier - 1.0) > 0.0001)
                RecordDirectFactor(ParamId.CarryWeight, trait.CarryWeightMultiplier < 1.0 ? -1 : 1, trait.Name, $"×{trait.CarryWeightMultiplier:0.##}");

            traitMeleeBonus += trait.MeleeDamageBonus;
            if (trait.MeleeDamageBonus != 0)
                RecordDirectFactor(ParamId.MeleeDamage, trait.MeleeDamageBonus, trait.Name, $"{trait.MeleeDamageBonus:+0;−0}");

            traitPoisonMult *= trait.PoisonResistanceMultiplier;
            if (trait.PoisonResistanceMultiplier == 0)
                RecordDirectFactor(ParamId.PoisonResistance, -1, trait.Name, "= 0%");

            traitRadMult *= trait.RadiationResistanceMultiplier;
            if (trait.RadiationResistanceMultiplier == 0)
                RecordDirectFactor(ParamId.RadiationResistance, -1, trait.Name, "= 0%");

            traitSeqBonus += trait.SequenceBonus;
            if (trait.SequenceBonus != 0)
                RecordDirectFactor(ParamId.Sequence, trait.SequenceBonus, trait.Name, $"{trait.SequenceBonus:+0;−0}");

            traitHealBonus += trait.HealingRateBonus;
            if (trait.HealingRateBonus != 0)
                RecordDirectFactor(ParamId.HealingRate, trait.HealingRateBonus, trait.Name, $"{trait.HealingRateBonus:+0;−0}");

            traitCritBonus += trait.CriticalChanceBonus;
            if (trait.CriticalChanceBonus != 0)
                RecordDirectFactor(ParamId.CriticalChance, trait.CriticalChanceBonus, trait.Name, $"{trait.CriticalChanceBonus:+0;−0}%");

            traitAntiCritBonus += trait.AntiCritBonus;
            if (trait.AntiCritBonus != 0)
                RecordDirectFactor(ParamId.AntiCrit, trait.AntiCritBonus, trait.Name, $"{trait.AntiCritBonus:+0;−0}%");

            traitSpRawBonus += trait.SkillPointsRawBonus;
            if (trait.SkillPointsRawBonus != 0)
                RecordDirectFactor(ParamId.SkillPointsPerLevel, trait.SkillPointsRawBonus * 2, trait.Name, $"{trait.SkillPointsRawBonus * 2:+0;−0}");

            if (trait.ForbidsCriticalHits)
            {
                traitForbidsCrits = true;
                RecordDirectFactor(ParamId.CriticalChance, -1, trait.Name, "криты отключены (0%)");
                clampedNegative[(int)ParamId.CriticalChance] = true;
            }

            if (trait.SetsLegacyArmorClassZero)
                traitKamikazeAcZero = true;

            if (trait.PerkIntervalOverride > 0)
                perkInterval = trait.PerkIntervalOverride;

            if (!string.IsNullOrWhiteSpace(trait.NonModeledEffectSummary))
                nonModeledEffects.Add($"• {trait.Name}: {trait.NonModeledEffectSummary}");

            if (!string.IsNullOrEmpty(trait.UnconfirmedNote))
                notes.Add($"Трейт «{trait.Name}»: {trait.UnconfirmedNote}");
        }

        // Layer 3: Perks (totals summed for every rank, but color factor counted ONCE per unique PerkId!)
        int[] paramBonuses = new int[GameConstants.ParamCount];
        bool hasBookworm = false;
        var perkRankCounts = new Dictionary<int, int>();

        for (int i = 0; i < state.SelectedPerks.Count; i++)
        {
            int perkId = state.SelectedPerks[i].PerkId;
            var perk = PerkCatalog.GetById(perkId);
            for (int s = 0; s < GameConstants.StatCount; s++)
                effectiveStats[s] += perk.StatBonuses[s];

            int limit = Math.Min(GameConstants.ParamCount, perk.ParamBonuses.Length);
            for (int p = 0; p < limit; p++)
                paramBonuses[p] += perk.ParamBonuses[p];

            if (perk.IsBookworm)
                hasBookworm = true;

            perkRankCounts[perkId] = perkRankCounts.TryGetValue(perkId, out int rc) ? rc + 1 : 1;
        }

        // Record shared color factor once per unique PerkId (multiple ranks of the same perk share 1 factor)
        foreach (var (perkId, rankCount) in perkRankCounts)
        {
            var perk = PerkCatalog.GetById(perkId);
            string displaySource = rankCount > 1 ? $"{perk.Name} ×{rankCount}" : perk.Name;

            bool anyStat = false;
            var totalStatDelta = new int[GameConstants.StatCount];
            for (int s = 0; s < GameConstants.StatCount; s++)
            {
                if (perk.StatBonuses[s] != 0)
                {
                    totalStatDelta[s] = perk.StatBonuses[s] * rankCount;
                    anyStat = true;
                }
            }
            if (anyStat)
                AddStatFactorEffects(totalStatDelta, displaySource);

            int limit = Math.Min(GameConstants.ParamCount, perk.ParamBonuses.Length);
            for (int p = 0; p < limit; p++)
            {
                int singleBonus = perk.ParamBonuses[p];
                if (singleBonus != 0)
                {
                    int totalBonus = singleBonus * rankCount;
                    var pid = (ParamId)p;
                    bool isPct = pid is ParamId.DamageResistance or ParamId.PoisonResistance
                        or ParamId.RadiationResistance or ParamId.CriticalChance or ParamId.AntiCrit;
                    string label = isPct ? $"{totalBonus:+0;−0}%" : $"{totalBonus:+0;−0}";
                    RecordDirectFactor(pid, totalBonus, displaySource, label);
                }
            }

            if (perkId == GameConstants.PerkIdToughness && rankCount > 0)
                nonModeledEffects.Add($"-{rankCount * 5} критролла по персонажу (Крутизна)");
            if (perkId == GameConstants.PerkIdSniper && rankCount > 0)
                nonModeledEffects.Add("+5 критролла при прицельной атаке (Снайпер)");
        }

        // Layer 4: Chips & Quests (each ID applied once, tracked in coloring factors)
        for (int i = 0; i < state.AppliedChipIds.Count; i++)
        {
            var chip = GameCatalog.GetChip(state.AppliedChipIds[i]);
            if (chip.TargetStat.HasValue)
            {
                int si = (int)chip.TargetStat.Value;
                effectiveStats[si] += chip.Amount;
                var delta = new int[GameConstants.StatCount];
                delta[si] = chip.Amount;
                AddStatFactorEffects(delta, $"Имплант {chip.Name}");
            }
            if (chip.TargetParam.HasValue)
            {
                var pid = chip.TargetParam.Value;
                paramBonuses[(int)pid] += chip.Amount;
                RecordDirectFactor(pid, chip.Amount, $"Имплант {chip.Name}", $"{chip.Amount:+0;−0}");
            }
        }

        int[] questSkillBonus = new int[GameConstants.SkillCount];
        int questAllSkillPointsBonus = 0;
        for (int i = 0; i < state.AppliedQuestIds.Count; i++)
        {
            var quest = GameCatalog.GetQuest(state.AppliedQuestIds[i]);
            if (quest.TargetStat.HasValue)
            {
                int si = (int)quest.TargetStat.Value;
                effectiveStats[si] += quest.Amount;
                var delta = new int[GameConstants.StatCount];
                delta[si] = quest.Amount;
                AddStatFactorEffects(delta, $"Задание {quest.Name}");
            }
            if (quest.TargetParam.HasValue)
            {
                var pid = quest.TargetParam.Value;
                paramBonuses[(int)pid] += quest.Amount;
                RecordDirectFactor(pid, quest.Amount, $"Задание {quest.Name}", $"{quest.Amount:+0;−0}");
            }
            if (quest.SkillBonuses != null)
            {
                for (int b = 0; b < quest.SkillBonuses.Length; b++)
                    questSkillBonus[(int)quest.SkillBonuses[b].Skill] += quest.SkillBonuses[b].Amount;
            }
            if (quest.AllSkillsSkillPointBonus != 0)
                questAllSkillPointsBonus += quest.AllSkillsSkillPointBonus;
        }

        // Enforce hard stat limit [1, 15] unconditionally (traits + perks + chips + quests)
        for (int s = 0; s < GameConstants.StatCount; s++)
            effectiveStats[s] = Math.Clamp(effectiveStats[s], GameConstants.MinCreationStat, GameConstants.MaxTotalStat);

        // Layer 4b: Radio Quests (grouped per ParamId as 1 shared factor; flat skill bonuses added after manual+perks)
        int[] radioQuestSkillBonus = new int[GameConstants.SkillCount];
        var radioParamTotals = new int[GameConstants.ParamCount];
        var radioParamItems = new List<string>[GameConstants.ParamCount];
        for (int p = 0; p < GameConstants.ParamCount; p++)
            radioParamItems[p] = new List<string>();

        for (int i = 0; i < state.AppliedRadioQuestIds.Count; i++)
        {
            if (!GameCatalog.TryGetRadioQuest(state.AppliedRadioQuestIds[i], out var rq) || rq == null)
                continue;

            if (rq.Category == RadioQuestCategory.Parameter && rq.TargetParam.HasValue)
            {
                int pi = (int)rq.TargetParam.Value;
                paramBonuses[pi] += rq.AppliedAmount;
                radioParamTotals[pi] += rq.AppliedAmount;
                radioParamItems[pi].Add(rq.Name);
            }
            else if (rq.Category == RadioQuestCategory.Skill && rq.TargetSkill.HasValue)
            {
                radioQuestSkillBonus[(int)rq.TargetSkill.Value] += rq.AppliedAmount;
            }
        }

        if (state.RadioRepairSteps > 0)
            radioQuestSkillBonus[(int)SkillId.Repair] += state.RadioRepairSteps * GameConstants.RadioRepeatableSkillStep;
        if (state.RadioLockpickSteps > 0)
            radioQuestSkillBonus[(int)SkillId.Lockpick] += state.RadioLockpickSteps * GameConstants.RadioRepeatableSkillStep;
        if (state.RadioOutdoorsmanSteps > 0)
            radioQuestSkillBonus[(int)SkillId.Outdoorsman] += state.RadioOutdoorsmanSteps * GameConstants.RadioRepeatableSkillStep;

        for (int p = 0; p < GameConstants.ParamCount; p++)
        {
            if (radioParamTotals[p] != 0)
            {
                var pid = (ParamId)p;
                bool isPct = pid is ParamId.DamageResistance or ParamId.PoisonResistance
                    or ParamId.RadiationResistance or ParamId.CriticalChance or ParamId.AntiCrit;
                string unit = isPct ? "%" : (pid == ParamId.CarryWeight ? " кг" : "");
                string items = string.Join(", ", radioParamItems[p]);
                RecordDirectFactor(pid, radioParamTotals[p], "Радиоквесты", $"+{radioParamTotals[p]}{unit} ({items})");
            }
        }

        // Layer 4c: Purchased bonuses ("Покупные бонусы") — flat skill bonuses + direct parameter bonuses
        int[] purchasedSkillBonus = new int[GameConstants.SkillCount];
        var purchasedParamTotals = new int[GameConstants.ParamCount];
        var purchasedParamItems = new List<string>[GameConstants.ParamCount];
        for (int p = 0; p < GameConstants.ParamCount; p++)
            purchasedParamItems[p] = new List<string>();

        if (state.PurchasedBonusIds != null)
        {
            for (int i = 0; i < state.PurchasedBonusIds.Count; i++)
            {
                if (!GameCatalog.TryGetPurchasedBonus(state.PurchasedBonusIds[i], out var pb) || pb == null || pb.Repeatable)
                    continue;

                if (pb.Category == PurchasedBonusCategory.Parameter && pb.TargetParam.HasValue)
                {
                    int pi = (int)pb.TargetParam.Value;
                    paramBonuses[pi] += pb.AppliedAmount;
                    purchasedParamTotals[pi] += pb.AppliedAmount;
                    purchasedParamItems[pi].Add(pb.Name);
                }
                else if (pb.Category == PurchasedBonusCategory.Skill && pb.TargetSkill.HasValue)
                {
                    purchasedSkillBonus[(int)pb.TargetSkill.Value] += pb.AppliedAmount;
                }
            }
        }

        if (state.PurchasedRepairSteps > 0)
            purchasedSkillBonus[(int)SkillId.Repair] += state.PurchasedRepairSteps * 50;
        if (state.PurchasedLockpickSteps > 0)
            purchasedSkillBonus[(int)SkillId.Lockpick] += state.PurchasedLockpickSteps * 50;

        for (int p = 0; p < GameConstants.ParamCount; p++)
        {
            if (purchasedParamTotals[p] != 0)
            {
                var pid = (ParamId)p;
                bool isPct = pid is ParamId.DamageResistance or ParamId.PoisonResistance
                    or ParamId.RadiationResistance or ParamId.CriticalChance or ParamId.AntiCrit;
                string unit = isPct ? "%" : (pid == ParamId.CarryWeight ? " кг" : "");
                string items = string.Join(", ", purchasedParamItems[p]);
                RecordDirectFactor(pid, purchasedParamTotals[p], "Покупные бонусы", $"+{purchasedParamTotals[p]}{unit} ({items})");
            }
        }

        // Tagged skills (initial 3 + optional 4th from perk 77 "Новый навык")
        bool[] isTagged = new bool[GameConstants.SkillCount];
        for (int i = 0; i < state.InitialTaggedSkills.Count; i++)
            isTagged[(int)state.InitialTaggedSkills[i]] = true;
        if (state.ExtraTaggedSkill.HasValue)
            isTagged[(int)state.ExtraTaggedSkill.Value] = true;

        // Layer 5 & 6: Skills
        // Book tier progression is anchored to creationStats (base + traits, excluding 36-lvl implants/quests/SPECIAL perks)
        // so resetting and re-reading books is deterministic even after implants are installed.
        // Manual skill points are replayed from exact CostPaid along the AWTD bracket curve on top of books,
        // preventing both reset/re-read drift and spending SP at low brackets before reading books.
        int[] preManualSkills = new int[GameConstants.SkillCount];
        int[] preFlatSkills = new int[GameConstants.SkillCount];
        int[] effectiveSkills = new int[GameConstants.SkillCount];
        int[] minSkills = new int[GameConstants.SkillCount];
        int[] skillManualRemainderSp = new int[GameConstants.SkillCount];
        int[] skillPerkRemainderPoints = new int[GameConstants.SkillCount];
        int[] creationBaseSkills = ComputeBaseSkills(creationStats);
        int[] baseSkills = ComputeBaseSkills(effectiveStats);

        static (int Value, int UnspentSp) ReplayManualSteps(
            int startVal,
            int initialBankedSp,
            IReadOnlyList<SkillManualStep> steps,
            bool afterPerks,
            int maxSkillCap)
        {
            int cur = Math.Min(startVal, GameConstants.MaxSkillValue);
            int bankedSp = Math.Max(0, initialBankedSp);
            int i = 0;
            while (i < steps.Count)
            {
                if (steps[i].AfterPerks != afterPerks)
                {
                    i++;
                    continue;
                }

                bool runTagged = steps[i].WasTagged;
                int runSp = 0;
                while (i < steps.Count && steps[i].AfterPerks == afterPerks && steps[i].WasTagged == runTagged)
                {
                    runSp += steps[i].CostPaid;
                    i++;
                }

                bankedSp += runSp;
                while (bankedSp > 0 && cur < maxSkillCap)
                {
                    var (nextVal, cost) = SkillMath.ComputeManualRaise(cur, runTagged, maxSkillCap);
                    if (cost <= 0 || nextVal <= cur || bankedSp < cost)
                        break;
                    cur = nextVal;
                    bankedSp -= cost;
                }
            }
            return (cur, bankedSp);
        }

        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            int maxCap = SkillMath.GetHardCap((SkillId)sk) ?? GameConstants.MaxSkillValue;
            int tagBonus = isTagged[sk] ? GameConstants.TagSkillBonus : 0;
            int creationStartVal = creationBaseSkills[sk] + traitSkillBonus[sk] + tagBonus;
            int startVal = baseSkills[sk] + traitSkillBonus[sk] + tagBonus;
            if (state.ProgressionStarted)
            {
                creationStartVal = Math.Max(0, creationStartVal);
                startVal = Math.Max(0, startVal);
            }
            int bookBonus = sk < state.BookBonusBySkill.Length ? state.BookBonusBySkill[sk] : 0;

            preManualSkills[sk] = Math.Min(creationStartVal + bookBonus, GameConstants.MaxSkillValue);

            var steps = sk < state.ManualSkillSteps.Count ? state.ManualSkillSteps[sk] : (IReadOnlyList<SkillManualStep>)Array.Empty<SkillManualStep>();

            // Permanent minimum starts at base + trait + tag + books
            int minVal = startVal + bookBonus;
            var (valAfterPrePerk, unspentBeforePerks) = ReplayManualSteps(startVal + bookBonus, 0, steps, afterPerks: false, maxCap);
            int val = valAfterPrePerk;

            // Pool all permanent perk SP bonuses + Hintbook SP bonus to avoid truncating integer remainder on each perk individually
            int pooledPerkPts = questAllSkillPointsBonus;
            for (int p = 0; p < state.SelectedPerks.Count; p++)
            {
                var perk = PerkCatalog.GetById(state.SelectedPerks[p].PerkId);
                pooledPerkPts += perk.SkillPointBonuses[sk];
            }

            if (pooledPerkPts != 0)
            {
                int before = val;
                int basePoints = SkillMath.ComputeSkillPoints(before);
                int effectiveBonus = pooledPerkPts * (isTagged[sk] ? 2 : 1);
                int totalPoints = basePoints + effectiveBonus;
                int after = Math.Clamp(SkillMath.ComputeSkillPercent(totalPoints), GameConstants.MinSkillValue, GameConstants.MaxSkillValue);
                if (after < GameConstants.MaxSkillValue && totalPoints > 0)
                    skillPerkRemainderPoints[sk] = Math.Max(0, totalPoints - SkillMath.ComputeSkillPoints(after));
                int gain = after - before;
                val = after;
                minVal = Math.Min(GameConstants.MaxSkillValue, minVal + gain);
            }

            // Replay any manual SP spent after taking skill-point perks / hintbook on this skill, carrying forward unspent banked SP
            var (valAfterPostPerk, unspentFinal) = ReplayManualSteps(val, unspentBeforePerks, steps, afterPerks: true, maxCap);
            val = valAfterPostPerk;
            skillManualRemainderSp[sk] = unspentFinal;
            preFlatSkills[sk] = Math.Min(val, GameConstants.MaxSkillValue);

            int flatQuestBonus = radioQuestSkillBonus[sk] + questSkillBonus[sk] + purchasedSkillBonus[sk];
            if (flatQuestBonus != 0)
            {
                val += flatQuestBonus;
                minVal = Math.Min(GameConstants.MaxSkillValue, minVal + flatQuestBonus);
            }

            val = Math.Min(val, GameConstants.MaxSkillValue);
            minVal = Math.Min(Math.Min(minVal, val), GameConstants.MaxSkillValue);
            if (state.ProgressionStarted)
            {
                val = Math.Max(0, val);
                minVal = Math.Max(0, minVal);
            }

            effectiveSkills[sk] = val;
            minSkills[sk] = minVal;
        }

        // Layer 7: Level-up history totals
        int totalLevelHp = 0;
        int totalLevelSp = 0;
        for (int i = 0; i < state.LevelHistory.Count; i++)
        {
            totalLevelHp += state.LevelHistory[i].HpGained;
            totalLevelSp += state.LevelHistory[i].SkillPointsGained;
        }

        // Layer 8a: Baseline derived params WITHOUT traits, perks, implants, or quests (keeps level-ups identical!)
        int bStr = baselineNoTiqStats[(int)StatId.Strength];
        int bPer = baselineNoTiqStats[(int)StatId.Perception];
        int bEnd = baselineNoTiqStats[(int)StatId.Endurance];
        int bInt = baselineNoTiqStats[(int)StatId.Intellect];
        int bAgi = baselineNoTiqStats[(int)StatId.Agility];
        int bLck = baselineNoTiqStats[(int)StatId.Luck];

        int baselineUnarmed = 30 + 2 * (bAgi + bStr);
        int baselineUnarmedMeleeBonus = ComputeUnarmedMeleeBonus(baselineUnarmed);

        int[] baselineParams = new int[GameConstants.ParamCount];
        baselineParams[(int)ParamId.MaxHp] = (15 + bStr + bEnd * 2) + totalLevelHp;
        baselineParams[(int)ParamId.ArmorClass] = 0;
        baselineParams[(int)ParamId.ActionPoints] = 5 + bAgi / 2;
        baselineParams[(int)ParamId.CarryWeight] = (int)((141.0 + Convert.ToDouble(bStr) * 13.0) / 2.21);
        baselineParams[(int)ParamId.MeleeDamage] = (bStr > 6 ? (bStr - 5) * 2 : 1) + baselineUnarmedMeleeBonus;
        baselineParams[(int)ParamId.DamageResistance] = 0;
        baselineParams[(int)ParamId.PoisonResistance] = bEnd * 5;
        baselineParams[(int)ParamId.RadiationResistance] = bEnd * 2;
        baselineParams[(int)ParamId.Sequence] = bPer * 2;
        baselineParams[(int)ParamId.HealingRate] = Math.Max(1, bEnd / 2 + bStr / 3);
        baselineParams[(int)ParamId.CriticalChance] = Math.Max(0, bLck);
        baselineParams[(int)ParamId.SightRange] = bPer * 3 + 20;
        baselineParams[(int)ParamId.SkillPointsPerLevel] = 5 + bInt * 2;
        baselineParams[(int)ParamId.HpPerLevel] = bStr / 2 + bEnd + ((bStr % 2 != 0 && state.Level % 2 != 0) ? 1 : 0);
        baselineParams[(int)ParamId.AntiCrit] = 0;

        // Layer 8b: Effective derived parameters
        int str = effectiveStats[(int)StatId.Strength];
        int per = effectiveStats[(int)StatId.Perception];
        int end = effectiveStats[(int)StatId.Endurance];
        int intel = effectiveStats[(int)StatId.Intellect];
        int agi = effectiveStats[(int)StatId.Agility];
        int lck = effectiveStats[(int)StatId.Luck];

        int effectiveUnarmed = effectiveSkills[(int)SkillId.Unarmed];
        int effectiveUnarmedMeleeBonus = ComputeUnarmedMeleeBonus(effectiveUnarmed);
        int unarmedMeleeDelta = effectiveUnarmedMeleeBonus - baselineUnarmedMeleeBonus;
        if (unarmedMeleeDelta != 0)
            RecordDirectFactor(ParamId.MeleeDamage, unarmedMeleeDelta, "Ближний бой", $"{unarmedMeleeDelta:+0;−0} ({effectiveUnarmed}%)");

        int[] effectiveParams = new int[GameConstants.ParamCount];
        effectiveParams[(int)ParamId.MaxHp] = (15 + str + end * 2) + totalLevelHp + paramBonuses[(int)ParamId.MaxHp];

        int acBeforeKamikaze = Math.Max(0, paramBonuses[(int)ParamId.ArmorClass]);
        if (traitKamikazeAcZero && acBeforeKamikaze > 0)
        {
            effectiveParams[(int)ParamId.ArmorClass] = 0;
            RecordDirectFactor(ParamId.ArmorClass, -acBeforeKamikaze, "Камикадзе", $"КБ {acBeforeKamikaze} → 0");
            clampedNegative[(int)ParamId.ArmorClass] = true;
        }
        else
        {
            effectiveParams[(int)ParamId.ArmorClass] = acBeforeKamikaze;
        }

        effectiveParams[(int)ParamId.ActionPoints] = (5 + agi / 2 + traitApBonus) + paramBonuses[(int)ParamId.ActionPoints];
        effectiveParams[(int)ParamId.CarryWeight] = (int)((141.0 + Convert.ToDouble(str) * 13.0 * traitCarryMult) / 2.21) + paramBonuses[(int)ParamId.CarryWeight];
        effectiveParams[(int)ParamId.MeleeDamage] = (str > 6 ? (str - 5) * 2 + traitMeleeBonus : 1 + traitMeleeBonus) + effectiveUnarmedMeleeBonus + paramBonuses[(int)ParamId.MeleeDamage];
        effectiveParams[(int)ParamId.DamageResistance] = 0 + paramBonuses[(int)ParamId.DamageResistance];
        effectiveParams[(int)ParamId.PoisonResistance] = (end * 5 * traitPoisonMult) + paramBonuses[(int)ParamId.PoisonResistance];
        effectiveParams[(int)ParamId.RadiationResistance] = (end * 2 * traitRadMult) + paramBonuses[(int)ParamId.RadiationResistance];
        effectiveParams[(int)ParamId.Sequence] = (per * 2 + traitSeqBonus) + paramBonuses[(int)ParamId.Sequence];
        effectiveParams[(int)ParamId.HealingRate] = (Math.Max(1, end / 2 + str / 3) + traitHealBonus) + paramBonuses[(int)ParamId.HealingRate];

        int rawCrit = (lck + traitCritBonus) + paramBonuses[(int)ParamId.CriticalChance];
        effectiveParams[(int)ParamId.CriticalChance] = traitForbidsCrits ? 0 : Math.Max(0, rawCrit);

        effectiveParams[(int)ParamId.SightRange] = (per * 3 + 20) + paramBonuses[(int)ParamId.SightRange];
        effectiveParams[(int)ParamId.SkillPointsPerLevel] = (5 + intel * 2 + traitSpRawBonus * 2) + paramBonuses[(int)ParamId.SkillPointsPerLevel];
        effectiveParams[(int)ParamId.HpPerLevel] = (str / 2 + end + ((str % 2 != 0 && state.Level % 2 != 0) ? 1 : 0)) + paramBonuses[(int)ParamId.HpPerLevel];

        // AntiCrit is NOT clamped to 0: traits can produce negative values (e.g. -30%, -60%)
        effectiveParams[(int)ParamId.AntiCrit] = traitAntiCritBonus + paramBonuses[(int)ParamId.AntiCrit];

        // Layer 8c: Post-build Mutation effects (never recurses into Calculate)
        var mutationBonusPerkIds = new List<int>();
        var mutationNonModeledEffects = new List<string>();
        var mutationDef = MutationCatalog.Get(state.SelectedMutation);
        if (mutationDef != null)
        {
            if (mutationDef.NonModeledEffects != null)
                mutationNonModeledEffects.AddRange(mutationDef.NonModeledEffects);

            int unarmedBeforeMutation = effectiveSkills[(int)SkillId.Unarmed];
            int unarmedMeleeBeforeMutation = ComputeUnarmedMeleeBonus(unarmedBeforeMutation);

            // Bonus perks granted by mutation:
            //  - Perk 66 (Зубрежка), 3 (Доп. рукопашн. повр.), 5 (Бонус точности): always +1 extra rank
            //  - All other perks (e.g. 48 Меткость, 63 Анатомия жизни): granted only if not already taken (= 1)
            for (int i = 0; i < mutationDef.BonusPerkIds.Length; i++)
            {
                int bonusPerkId = mutationDef.BonusPerkIds[i];
                bool alwaysExtraRank = bonusPerkId is 66 or 3 or 5;
                if (!alwaysExtraRank && state.HasPerk(bonusPerkId))
                    continue;

                if (!PerkCatalog.TryGetById(bonusPerkId, out var mutPerk) || mutPerk == null)
                    continue;

                mutationBonusPerkIds.Add(bonusPerkId);

                int pLimit = Math.Min(GameConstants.ParamCount, mutPerk.ParamBonuses.Length);
                for (int p = 0; p < pLimit; p++)
                {
                    int bonus = mutPerk.ParamBonuses[p];
                    if (bonus != 0)
                    {
                        effectiveParams[p] += bonus;
                        var pid = (ParamId)p;
                        bool isPct = pid is ParamId.DamageResistance or ParamId.PoisonResistance
                            or ParamId.RadiationResistance or ParamId.CriticalChance or ParamId.AntiCrit;
                        string label = isPct ? $"{bonus:+0;−0}%" : $"{bonus:+0;−0}";
                        RecordDirectFactor(pid, bonus, $"Мутация: {mutPerk.Name}", label);
                    }
                }

                for (int sk = 0; sk < GameConstants.SkillCount; sk++)
                {
                    int perkPts = mutPerk.SkillPointBonuses[sk];
                    if (perkPts != 0)
                    {
                        int before = effectiveSkills[sk];
                        int after = SkillMath.ComputeSkillAfterPerkPoints(before, perkPts, isTagged[sk]);
                        int gain = after - before;
                        effectiveSkills[sk] = after;
                        minSkills[sk] = Math.Min(GameConstants.MaxSkillValue, minSkills[sk] + gain);
                    }
                }
            }

            // Direct mutation parameter bonuses
            if (mutationDef.MaxHpBonus != 0)
            {
                effectiveParams[(int)ParamId.MaxHp] += mutationDef.MaxHpBonus;
                RecordDirectFactor(ParamId.MaxHp, mutationDef.MaxHpBonus, mutationDef.DisplayName, $"{mutationDef.MaxHpBonus:+0;−0}");
            }

            if (mutationDef.ArmorClassBonus != 0)
            {
                if (traitKamikazeAcZero)
                {
                    RecordDirectFactor(ParamId.ArmorClass, -mutationDef.ArmorClassBonus, "Камикадзе", $"КБ мутации +{mutationDef.ArmorClassBonus} → 0");
                    clampedNegative[(int)ParamId.ArmorClass] = true;
                }
                else
                {
                    effectiveParams[(int)ParamId.ArmorClass] += mutationDef.ArmorClassBonus;
                    RecordDirectFactor(ParamId.ArmorClass, mutationDef.ArmorClassBonus, mutationDef.DisplayName, $"{mutationDef.ArmorClassBonus:+0;−0}");
                }
            }

            if (mutationDef.CarryWeightBonus != 0)
            {
                effectiveParams[(int)ParamId.CarryWeight] += mutationDef.CarryWeightBonus;
                RecordDirectFactor(ParamId.CarryWeight, mutationDef.CarryWeightBonus, mutationDef.DisplayName, $"{mutationDef.CarryWeightBonus:+0;−0} кг");
            }

            if (mutationDef.HealingRateBonus != 0)
            {
                effectiveParams[(int)ParamId.HealingRate] += mutationDef.HealingRateBonus;
                RecordDirectFactor(ParamId.HealingRate, mutationDef.HealingRateBonus, mutationDef.DisplayName, $"{mutationDef.HealingRateBonus:+0;−0}");
            }

            if (mutationDef.DamageResistanceBonus != 0)
            {
                effectiveParams[(int)ParamId.DamageResistance] += mutationDef.DamageResistanceBonus;
                RecordDirectFactor(ParamId.DamageResistance, mutationDef.DamageResistanceBonus, mutationDef.DisplayName, $"{mutationDef.DamageResistanceBonus:+0;−0}%");
            }

            if (mutationDef.RadiationResistanceBonus != 0)
            {
                effectiveParams[(int)ParamId.RadiationResistance] += mutationDef.RadiationResistanceBonus;
                RecordDirectFactor(ParamId.RadiationResistance, mutationDef.RadiationResistanceBonus, mutationDef.DisplayName, $"{mutationDef.RadiationResistanceBonus:+0;−0}%");
            }

            if (mutationDef.AntiCritBonus != 0)
            {
                effectiveParams[(int)ParamId.AntiCrit] += mutationDef.AntiCritBonus;
                RecordDirectFactor(ParamId.AntiCrit, mutationDef.AntiCritBonus, mutationDef.DisplayName, $"{mutationDef.AntiCritBonus:+0;−0}%");
            }

            if (mutationDef.FullRadiationImmunity && effectiveParams[(int)ParamId.RadiationResistance] < 100)
            {
                int diff = 100 - effectiveParams[(int)ParamId.RadiationResistance];
                effectiveParams[(int)ParamId.RadiationResistance] = 100;
                RecordDirectFactor(ParamId.RadiationResistance, diff, mutationDef.DisplayName, "иммунитет (100%)");
            }

            if (mutationDef.FullPoisonImmunity && effectiveParams[(int)ParamId.PoisonResistance] < 100)
            {
                int diff = 100 - effectiveParams[(int)ParamId.PoisonResistance];
                effectiveParams[(int)ParamId.PoisonResistance] = 100;
                RecordDirectFactor(ParamId.PoisonResistance, diff, mutationDef.DisplayName, "иммунитет (100%)");
            }

            // Ghoul Jet dependency: driven directly by active Jet in the Drugs overlay (replaces removed checkbox)
            if (state.SelectedMutation == MutationType.Ghoul)
            {
                bool ghoulOnJet = drugs != null && drugs.Active && drugs.GetCount(DrugCatalog.JetId) > 0;
                if (ghoulOnJet)
                {
                    if (!traitForbidsCrits)
                    {
                        effectiveParams[(int)ParamId.CriticalChance] = Math.Max(0, effectiveParams[(int)ParamId.CriticalChance] + 10);
                        RecordDirectFactor(ParamId.CriticalChance, 10, "Гуль (под джетом)", "+10%");
                    }
                    for (int i = 0; i < MutationCatalog.GhoulCombatSkills.Length; i++)
                    {
                        int skIdx = (int)MutationCatalog.GhoulCombatSkills[i];
                        effectiveSkills[skIdx] = Math.Min(GameConstants.MaxSkillValue, effectiveSkills[skIdx] + 50);
                    }
                }
                else
                {
                    if (!traitForbidsCrits)
                    {
                        int beforeCrit = effectiveParams[(int)ParamId.CriticalChance];
                        effectiveParams[(int)ParamId.CriticalChance] = Math.Max(0, beforeCrit - 50);
                        RecordDirectFactor(ParamId.CriticalChance, -50, "Гуль (без джета)", "−50%");
                        if (effectiveParams[(int)ParamId.CriticalChance] == 0 && beforeCrit > 0)
                            clampedNegative[(int)ParamId.CriticalChance] = true;
                    }
                    for (int i = 0; i < MutationCatalog.GhoulCombatSkills.Length; i++)
                    {
                        int skIdx = (int)MutationCatalog.GhoulCombatSkills[i];
                        effectiveSkills[skIdx] = Math.Max(0, effectiveSkills[skIdx] - 100);
                        minSkills[skIdx] = Math.Min(minSkills[skIdx], effectiveSkills[skIdx]);
                    }
                }

                // Keep MeleeDamage aligned if Ghoul's Jet status altered Unarmed skill
                int unarmedAfterMutation = effectiveSkills[(int)SkillId.Unarmed];
                int unarmedMeleeAfterMutation = ComputeUnarmedMeleeBonus(unarmedAfterMutation);
                int unarmedMeleeMutDelta = unarmedMeleeAfterMutation - unarmedMeleeBeforeMutation;
                if (unarmedMeleeMutDelta != 0)
                {
                    effectiveParams[(int)ParamId.MeleeDamage] = Math.Max(0, effectiveParams[(int)ParamId.MeleeDamage] + unarmedMeleeMutDelta);
                    string jetState = ghoulOnJet ? "под джетом" : "без джета";
                    RecordDirectFactor(ParamId.MeleeDamage, unarmedMeleeMutDelta, $"Рукопашный ({jetState})", $"{unarmedMeleeMutDelta:+0;−0}");
                }
            }

            // Robot Eyebot: +150 flat Energy Weapons (capped at 300%)
            if (mutationDef.FlatEnergyWeaponsBonus != 0)
            {
                int ewIdx = (int)SkillId.EnergyWeapons;
                effectiveSkills[ewIdx] = Math.Min(GameConstants.MaxSkillValue, effectiveSkills[ewIdx] + mutationDef.FlatEnergyWeaponsBonus);
                minSkills[ewIdx] = Math.Min(GameConstants.MaxSkillValue, minSkills[ewIdx] + mutationDef.FlatEnergyWeaponsBonus);
            }

            // Robot Sentry / Humanoid purchased combat skill set strictly to 300%
            if (MutationCatalog.CanPurchaseCombatSkill(state.SelectedMutation) && state.RobotPurchasedCombatSkill.HasValue)
            {
                var purchasedSkill = state.RobotPurchasedCombatSkill.Value;
                bool allowed = mutationDef.CanPurchaseEnergyOnly
                    ? purchasedSkill == SkillId.EnergyWeapons
                    : mutationDef.CanPurchaseAnyCombatSkill && MutationCatalog.RobotPurchasableCombatSkills.Contains(purchasedSkill);

                if (allowed)
                {
                    int skIdx = (int)purchasedSkill;
                    effectiveSkills[skIdx] = GameConstants.MaxSkillValue;
                    minSkills[skIdx] = GameConstants.MaxSkillValue;
                }
            }

            // Zero out Sneak / Dodge last so nothing re-raises them
            if (mutationDef.ZeroesSneak)
            {
                effectiveSkills[(int)SkillId.Sneak] = 0;
                minSkills[(int)SkillId.Sneak] = 0;
            }
            if (mutationDef.ZeroesDodge)
            {
                effectiveSkills[(int)SkillId.Dodge] = 0;
                minSkills[(int)SkillId.Dodge] = 0;
            }
        }

        // Layer 8d: Live temporary drug & Phoenix overlay (never persisted in saved builds or build codes)
        var drugModifiedStats = new bool[GameConstants.StatCount];
        var drugModifiedParams = new bool[GameConstants.ParamCount];
        var drugNonModeledEffects = new List<string>();
        if (drugs != null && drugs.HasAnyEffect)
        {
            var preDrugStats = (int[])effectiveStats.Clone();
            var preDrugParams = (int[])effectiveParams.Clone();
            var drugStatDelta = new int[GameConstants.StatCount];
            var drugParamDelta = new int[GameConstants.ParamCount];
            var drugSources = new List<string>();

            void ApplyDrugDef(DrugDefinition def, int count)
            {
                if (count <= 0) return;
                drugStatDelta[(int)StatId.Strength] += def.StrDelta * count;
                drugStatDelta[(int)StatId.Perception] += def.PerDelta * count;
                drugStatDelta[(int)StatId.Endurance] += def.EndDelta * count;
                drugStatDelta[(int)StatId.Charisma] += def.ChaDelta * count;
                drugStatDelta[(int)StatId.Intellect] += def.IntDelta * count;
                drugStatDelta[(int)StatId.Agility] += def.AgiDelta * count;
                drugStatDelta[(int)StatId.Luck] += def.LckDelta * count;

                drugParamDelta[(int)ParamId.MaxHp] += def.MaxHpDelta * count;
                drugParamDelta[(int)ParamId.ArmorClass] += def.ArmorClassDelta * count;
                drugParamDelta[(int)ParamId.ActionPoints] += def.ActionPointsDelta * count;
                drugParamDelta[(int)ParamId.DamageResistance] += def.DamageResistanceDelta * count;
                drugParamDelta[(int)ParamId.HealingRate] += def.HealingRateDelta * count;

                string label = count > 1 ? $"{def.Name} ×{count}" : def.Name;
                drugSources.Add(label);

                if (!string.IsNullOrWhiteSpace(def.NonModeledEffect))
                    drugNonModeledEffects.Add($"• {label}: {def.NonModeledEffect}");
            }

            if (drugs.PhoenixActive && DrugCatalog.TryGet(DrugCatalog.PhoenixId, out var phoenixDef) && phoenixDef != null)
                ApplyDrugDef(phoenixDef, 1);

            for (int i = 0; i < DrugCatalog.All.Count; i++)
            {
                var def = DrugCatalog.All[i];
                if (def.IsPhoenixToggle) continue;
                int cnt = drugs.GetCount(def.Id);
                if (cnt > 0)
                    ApplyDrugDef(def, cnt);
            }

            for (int s = 0; s < GameConstants.StatCount; s++)
            {
                int raw = effectiveStats[s] + drugStatDelta[s];
                effectiveStats[s] = Math.Clamp(raw, GameConstants.MinCreationStat, GameConstants.MaxTotalStat);
                if (effectiveStats[s] != preDrugStats[s])
                    drugModifiedStats[s] = true;
            }

            string drugsLabel = drugSources.Count > 0 ? string.Join(", ", drugSources) : "Наркота";

            int pStr = preDrugStats[(int)StatId.Strength];
            int pPer = preDrugStats[(int)StatId.Perception];
            int pEnd = preDrugStats[(int)StatId.Endurance];
            int pInt = preDrugStats[(int)StatId.Intellect];
            int pAgi = preDrugStats[(int)StatId.Agility];
            int pLck = preDrugStats[(int)StatId.Luck];

            int nStr = effectiveStats[(int)StatId.Strength];
            int nPer = effectiveStats[(int)StatId.Perception];
            int nEnd = effectiveStats[(int)StatId.Endurance];
            int nInt = effectiveStats[(int)StatId.Intellect];
            int nAgi = effectiveStats[(int)StatId.Agility];
            int nLck = effectiveStats[(int)StatId.Luck];

            // Derived stat deltas (temporary drugs/Phoenix do NOT alter MaxHp from STR/END; only explicit MaxHpDelta like Psycho applies)
            effectiveParams[(int)ParamId.MaxHp] += drugParamDelta[(int)ParamId.MaxHp];
            effectiveParams[(int)ParamId.ActionPoints] += (nAgi / 2 - pAgi / 2) + drugParamDelta[(int)ParamId.ActionPoints];

            int oldCarryBase = (int)((141.0 + Convert.ToDouble(pStr) * 13.0 * traitCarryMult) / 2.21);
            int newCarryBase = (int)((141.0 + Convert.ToDouble(nStr) * 13.0 * traitCarryMult) / 2.21);
            effectiveParams[(int)ParamId.CarryWeight] += (newCarryBase - oldCarryBase);

            int oldMeleeBase = pStr > 6 ? (pStr - 5) * 2 : 1;
            int newMeleeBase = nStr > 6 ? (nStr - 5) * 2 : 1;
            effectiveParams[(int)ParamId.MeleeDamage] += (newMeleeBase - oldMeleeBase);

            effectiveParams[(int)ParamId.DamageResistance] += drugParamDelta[(int)ParamId.DamageResistance];

            if (!(mutationDef?.FullPoisonImmunity ?? false))
                effectiveParams[(int)ParamId.PoisonResistance] += (nEnd - pEnd) * 5 * traitPoisonMult;
            if (!(mutationDef?.FullRadiationImmunity ?? false))
                effectiveParams[(int)ParamId.RadiationResistance] += (nEnd - pEnd) * 2 * traitRadMult;

            effectiveParams[(int)ParamId.Sequence] += (nPer - pPer) * 2;
            effectiveParams[(int)ParamId.SightRange] += (nPer - pPer) * 3;

            int oldHealBase = Math.Max(1, pEnd / 2 + pStr / 3);
            int newHealBase = Math.Max(1, nEnd / 2 + nStr / 3);
            effectiveParams[(int)ParamId.HealingRate] += (newHealBase - oldHealBase) + drugParamDelta[(int)ParamId.HealingRate];

            if (!traitForbidsCrits)
                effectiveParams[(int)ParamId.CriticalChance] = Math.Max(0, effectiveParams[(int)ParamId.CriticalChance] + (nLck - pLck));

            effectiveParams[(int)ParamId.SkillPointsPerLevel] += (nInt - pInt) * 2;

            int oldHpLvl = pStr / 2 + pEnd + ((pStr % 2 != 0 && state.Level % 2 != 0) ? 1 : 0);
            int newHpLvl = nStr / 2 + nEnd + ((nStr % 2 != 0 && state.Level % 2 != 0) ? 1 : 0);
            effectiveParams[(int)ParamId.HpPerLevel] += (newHpLvl - oldHpLvl);

            if (!traitKamikazeAcZero)
                effectiveParams[(int)ParamId.ArmorClass] = Math.Max(0, effectiveParams[(int)ParamId.ArmorClass] + drugParamDelta[(int)ParamId.ArmorClass]);

            for (int p = 0; p < GameConstants.ParamCount; p++)
            {
                int diff = effectiveParams[p] - preDrugParams[p];
                if (diff != 0)
                {
                    drugModifiedParams[p] = true;
                    var pid = (ParamId)p;
                    bool isPct = pid is ParamId.DamageResistance or ParamId.PoisonResistance
                        or ParamId.RadiationResistance or ParamId.CriticalChance or ParamId.AntiCrit;
                    string unit = isPct ? "%" : (pid == ParamId.CarryWeight ? " кг" : "");
                    factorSources[p].Add($"Химия ({drugsLabel}): {diff:+0;−0}{unit}");
                }
            }
        }

        // Build per-parameter modifier metadata for color coding & tooltips
        var paramModifiers = new ParamModifierInfo[GameConstants.ParamCount];
        for (int p = 0; p < GameConstants.ParamCount; p++)
        {
            int netDelta = effectiveParams[p] - baselineParams[p];
            int posCount = posFactors[p];
            int negCount = negFactors[p];
            bool forcedNeg = clampedNegative[p];

            string summary = factorSources[p].Count > 0
                ? string.Join("\n", factorSources[p])
                : string.Empty;

            paramModifiers[p] = new ParamModifierInfo(
                BaselineValue: baselineParams[p],
                FinalValue: effectiveParams[p],
                NetDelta: netDelta,
                PositiveFactorCount: posCount,
                NegativeFactorCount: negCount,
                WasClampedOrZeroed: forcedNeg,
                Summary: summary);
        }

        bool willLosePerkWarning = state.PendingPerkPoints > 0
            && (state.Level + 1) % perkInterval == 0
            && state.Level > perkInterval;

        int totalBookBonusPercent = 0;
        for (int sk = 0; sk < state.BookBonusBySkill.Length; sk++)
            totalBookBonusPercent += state.BookBonusBySkill[sk];

        return new ComputedCharacter
        {
            BaseStats = baseStats,
            CreationStatsWithTraits = creationStats,
            EffectiveStats = effectiveStats,
            EffectiveParams = effectiveParams,
            ParamModifiers = paramModifiers,
            PreManualSkills = preManualSkills,
            PreFlatSkills = preFlatSkills,
            EffectiveSkills = effectiveSkills,
            SkillMinValues = minSkills,
            SkillManualRemainderSp = skillManualRemainderSp,
            SkillPerkRemainderPoints = skillPerkRemainderPoints,
            IsSkillTagged = isTagged,
            PerkInterval = perkInterval,
            MaxBooksPerSkill = hasBookworm ? GameConstants.BookwormBooksPerSkill : GameConstants.DefaultBooksPerSkill,
            TotalBookBonusPercent = totalBookBonusPercent,
            TotalLevelHpGained = totalLevelHp,
            TotalLevelSkillPointsGained = totalLevelSp,
            WillLosePerkIfMissedNextLevel = willLosePerkWarning,
            ForbidsCriticalHits = traitForbidsCrits,
            MutationBonusPerkIds = mutationBonusPerkIds,
            MutationNonModeledEffects = mutationNonModeledEffects,
            DrugModifiedStats = drugModifiedStats,
            DrugModifiedParams = drugModifiedParams,
            DrugNonModeledEffects = drugNonModeledEffects,
            NonModeledEffects = nonModeledEffects,
            DiagnosticNotes = notes
        };
    }

    internal static int[] ComputeBaseSkills(int[] stats)
    {
        int str = stats[(int)StatId.Strength];
        int per = stats[(int)StatId.Perception];
        int end = stats[(int)StatId.Endurance];
        int cha = stats[(int)StatId.Charisma];
        int intel = stats[(int)StatId.Intellect];
        int agi = stats[(int)StatId.Agility];
        int lck = stats[(int)StatId.Luck];

        var s = new int[GameConstants.SkillCount];
        s[(int)SkillId.SmallGuns] = 5 + 4 * agi;
        s[(int)SkillId.BigGuns] = 2 * agi;
        s[(int)SkillId.EnergyWeapons] = 2 * agi;
        s[(int)SkillId.Unarmed] = 30 + 2 * (agi + str);
        s[(int)SkillId.Dodge] = agi * 6;
        s[(int)SkillId.Throwing] = 4 * agi;
        s[(int)SkillId.FirstAid] = 2 * (per + intel);
        s[(int)SkillId.Doctor] = 5 + (per + intel);
        s[(int)SkillId.Sneak] = 5 + 3 * agi;
        s[(int)SkillId.Lockpick] = 10 + per + agi;
        s[(int)SkillId.Steal] = 3 * agi;
        s[(int)SkillId.Traps] = 10 + per + agi;
        s[(int)SkillId.Science] = 4 * intel;
        s[(int)SkillId.Repair] = 3 * intel;
        s[(int)SkillId.Speech] = 5 * cha;
        s[(int)SkillId.Barter] = 4 * cha;
        s[(int)SkillId.Gambling] = 5 * lck;
        s[(int)SkillId.Outdoorsman] = 2 * (end + intel);
        return s;
    }

    public static int ComputeUnarmedMeleeBonus(int unarmedSkill)
    {
        int clamped = Math.Clamp(unarmedSkill, 0, GameConstants.MaxSkillValue);
        return clamped / 10 + (clamped >= GameConstants.MaxSkillValue ? 1 : 0);
    }
}
