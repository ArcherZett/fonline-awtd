using System.Text;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;

namespace FOCalcNext.Core.Engine;

/// <summary>
/// All validated state transitions on CharacterBuildState.
/// Never relies on UI controls or WinForms ordering; always recalculates deterministically via BuildCalculator.
/// </summary>
public static class BuildOperations
{
    public static int GetTraitStatBonus(CharacterBuildState state, StatId statId)
    {
        int total = 0;
        for (int i = 0; i < state.SelectedTraits.Count; i++)
            total += GameCatalog.GetTrait(state.SelectedTraits[i]).StatBonuses[(int)statId];
        return total;
    }

    public static bool ChangeBaseStat(CharacterBuildState state, StatId statId, bool isIncrease)
    {
        int idx = (int)statId;
        int traitBonus = GetTraitStatBonus(state, statId);

        if (isIncrease)
        {
            if (state.FreeStatPoints <= 0)
                return false;
            if (state.BaseStats[idx] + traitBonus >= GameConstants.MaxCreationStat)
                return false;
            if (state.BaseStats[idx] >= GameConstants.MaxCreationStat)
                return false;

            state.BaseStats[idx]++;
            state.FreeStatPoints--;
            return true;
        }
        else
        {
            if (state.BaseStats[idx] <= GameConstants.MinCreationStat)
                return false;

            state.BaseStats[idx]--;
            state.FreeStatPoints++;
            return true;
        }
    }

    public static bool SetTraits(CharacterBuildState state, IReadOnlyList<TraitId> newTraits)
    {
        if (newTraits.Count > GameConstants.MaxTraits)
            return false;

        var unique = newTraits.Distinct().ToList();
        if (unique.Count != newTraits.Count)
            return false;

        state.SelectedTraits = unique;

        // If a newly selected trait gives a stat bonus (e.g. Bruiser +3 STR, SmallFrame +2 AGI),
        // clamp base stat so effective creation stat stays <= 10 and refund any excess spent points.
        for (int s = 0; s < GameConstants.StatCount; s++)
        {
            int bonus = GetTraitStatBonus(state, (StatId)s);
            if (bonus > 0 && state.BaseStats[s] + bonus > GameConstants.MaxCreationStat)
            {
                int maxBase = Math.Max(GameConstants.MinCreationStat, GameConstants.MaxCreationStat - bonus);
                int excess = state.BaseStats[s] - maxBase;
                if (excess > 0)
                {
                    state.BaseStats[s] = maxBase;
                    state.FreeStatPoints += excess;
                }
            }
        }

        return true;
    }

    public static bool ToggleTrait(CharacterBuildState state, TraitId traitId, out string? error)
    {
        error = null;
        var next = new List<TraitId>(state.SelectedTraits);
        if (next.Contains(traitId))
        {
            next.Remove(traitId);
            SetTraits(state, next);
            return true;
        }

        if (next.Count >= GameConstants.MaxTraits)
        {
            error = $"Можно выбрать не более {GameConstants.MaxTraits} трейтов.";
            return false;
        }

        next.Add(traitId);
        SetTraits(state, next);
        return true;
    }

    public static bool SetInitialTaggedSkills(CharacterBuildState state, IReadOnlyList<SkillId> skills, out string? error)
    {
        error = null;
        var unique = skills.Distinct().ToList();
        if (unique.Count > GameConstants.InitialTagCount)
        {
            error = $"На этапе создания можно выбрать не более {GameConstants.InitialTagCount} навыков.";
            return false;
        }

        state.InitialTaggedSkills = unique;
        if (state.ExtraTaggedSkill.HasValue && unique.Contains(state.ExtraTaggedSkill.Value))
            state.ExtraTaggedSkill = null;
        return true;
    }

    public static bool ApplyExtraTagSkill(CharacterBuildState state, SkillId skillId, out string? error)
    {
        error = null;
        if (state.InitialTaggedSkills.Contains(skillId))
        {
            error = "Этот навык уже отмечен как основной (тегнутый).";
            return false;
        }

        if (state.ExtraTaggedSkill.HasValue)
        {
            error = "Дополнительный навык уже выбран.";
            return false;
        }

        state.ExtraTaggedSkill = skillId;
        return true;
    }

    public static ValidationResult ValidateCreation(CharacterBuildState state)
    {
        var errors = new List<string>();
        var computed = BuildCalculator.Calculate(state);

        if (state.FreeStatPoints != 0)
            errors.Add($"Не все очки характеристик распределены (осталось: {state.FreeStatPoints}).");

        for (int i = 0; i < GameConstants.StatCount; i++)
        {
            int val = computed.CreationStatsWithTraits[i];
            if (val < GameConstants.MinCreationStat || val > GameConstants.MaxCreationStat)
                errors.Add($"Характеристика {(StatId)i} вне допустимого диапазона 1..10 (значение: {val}).");
        }

        for (int i = 0; i < GameConstants.ParamCount; i++)
        {
            if (i != (int)ParamId.AntiCrit && computed.EffectiveParams[i] < 0)
                errors.Add($"Базовый параметр {(ParamId)i} стал отрицательным ({computed.EffectiveParams[i]}).");
        }

        if (state.SelectedTraits.Count > GameConstants.MaxTraits)
            errors.Add($"Выбрано больше {GameConstants.MaxTraits} трейтов.");

        if (state.InitialTaggedSkills.Count != GameConstants.InitialTagCount)
            errors.Add($"Необходимо выбрать ровно {GameConstants.InitialTagCount} стартовых навыка (выбрано: {state.InitialTaggedSkills.Count}).");

        for (int i = 0; i < GameConstants.SkillCount; i++)
        {
            int val = computed.EffectiveSkills[i];
            if (val < GameConstants.MinSkillValue || val > GameConstants.MaxSkillValue)
                errors.Add($"Навык «{GameCatalog.Skills[i].Name}» вне диапазона {GameConstants.MinSkillValue}..{GameConstants.MaxSkillValue} ({val}).");
        }

        return errors.Count == 0 ? ValidationResult.Ok() : new ValidationResult(false, errors);
    }

    public static ValidationResult ValidateCompletedBuild(CharacterBuildState state)
    {
        var errors = new List<string>();
        var computed = BuildCalculator.Calculate(state);

        if (state.FreeStatPoints < 0)
            errors.Add("Отрицательный остаток стартовых очков характеристик.");

        if (state.Level < GameConstants.MinLevel || state.Level > GameConstants.MaxLevel)
            errors.Add($"Уровень вне допустимого диапазона {GameConstants.MinLevel}..{GameConstants.MaxLevel} ({state.Level}).");

        if (state.SelectedPerks.Count > GameConstants.MaxSelectedPerks)
            errors.Add($"Выбрано больше {GameConstants.MaxSelectedPerks} перков.");

        if (state.SelectedTraits.Count > GameConstants.MaxTraits)
            errors.Add($"Выбрано больше {GameConstants.MaxTraits} трейтов.");

        int expectedMaxTags = state.HasPerk(GameConstants.PerkIdTag)
            ? GameConstants.MaxTagCountWithPerk
            : GameConstants.InitialTagCount;

        if (state.InitialTaggedSkills.Count != GameConstants.InitialTagCount)
            errors.Add($"Должно быть выбрано {GameConstants.InitialTagCount} стартовых навыка.");

        if (state.GetTotalTaggedCount() > expectedMaxTags)
            errors.Add($"Слишком много отмеченных навыков ({state.GetTotalTaggedCount()} > {expectedMaxTags}).");

        for (int i = 0; i < GameConstants.StatCount; i++)
        {
            int val = computed.EffectiveStats[i];
            if (val < GameConstants.MinCreationStat || val > GameConstants.MaxTotalStat)
                errors.Add($"Итоговая характеристика {(StatId)i} вне диапазона 1..{GameConstants.MaxTotalStat} ({val}).");
        }

        for (int i = 0; i < GameConstants.ParamCount; i++)
        {
            if (i != (int)ParamId.AntiCrit && computed.EffectiveParams[i] < 0)
                errors.Add($"Итоговый параметр {(ParamId)i} отрицателен ({computed.EffectiveParams[i]}).");
        }

        for (int i = 0; i < GameConstants.SkillCount; i++)
        {
            int val = computed.EffectiveSkills[i];
            if (val < GameConstants.MinSkillValue || val > GameConstants.MaxSkillValue)
                errors.Add($"Навык «{GameCatalog.Skills[i].Name}» вне диапазона {GameConstants.MinSkillValue}..{GameConstants.MaxSkillValue} ({val}).");
        }

        // Check mutual exclusions in already selected perks
        for (int i = 0; i < state.SelectedPerks.Count; i++)
        {
            var perk = PerkCatalog.GetById(state.SelectedPerks[i].PerkId);
            foreach (int excl in perk.MutuallyExclusivePerkIds)
            {
                if (state.HasPerk(excl))
                    errors.Add($"Несовместимые перки: «{perk.Name}» и «{PerkCatalog.GetById(excl).Name}».");
            }
        }

        // Check mutual exclusions in applied quests (e.g. NCR +1 ВС vs +1 ВН)
        for (int i = 0; i < state.AppliedQuestIds.Count; i++)
        {
            var quest = GameCatalog.GetQuest(state.AppliedQuestIds[i]);
            if (quest.MutuallyExclusiveQuestIds == null)
                continue;
            foreach (var excl in quest.MutuallyExclusiveQuestIds)
            {
                if (state.AppliedQuestIds.Contains(excl))
                    errors.Add($"Несовместимые задания: «{quest.Name}» и «{GameCatalog.GetQuest(excl).Name}».");
            }
        }

        // Validate radio quest IDs and mutual exclusion groups
        var seenRadioGroups = new Dictionary<string, RadioQuestDefinition>(StringComparer.Ordinal);
        for (int i = 0; i < state.AppliedRadioQuestIds.Count; i++)
        {
            if (!GameCatalog.TryGetRadioQuest(state.AppliedRadioQuestIds[i], out var rq) || rq == null)
            {
                errors.Add($"Неизвестный радиоквест: «{state.AppliedRadioQuestIds[i]}».");
                continue;
            }
            if (!string.IsNullOrEmpty(rq.ExclusionGroup))
            {
                if (seenRadioGroups.TryGetValue(rq.ExclusionGroup, out var existing))
                    errors.Add($"Несовместимые радиоквесты: «{existing.Name}» и «{rq.Name}».");
                else
                    seenRadioGroups[rq.ExclusionGroup] = rq;
            }
        }

        // Validate purchased bonus IDs, exclusion groups, and cross-blocks with radio quests
        var seenPurchasedGroups = new Dictionary<string, PurchasedBonusDefinition>(StringComparer.Ordinal);
        if (state.PurchasedBonusIds != null)
        {
            for (int i = 0; i < state.PurchasedBonusIds.Count; i++)
            {
                if (!GameCatalog.TryGetPurchasedBonus(state.PurchasedBonusIds[i], out var pb) || pb == null || pb.Repeatable)
                {
                    errors.Add($"Неизвестный покупной бонус: «{state.PurchasedBonusIds[i]}».");
                    continue;
                }
                if (!string.IsNullOrEmpty(pb.ExclusionGroup))
                {
                    if (seenPurchasedGroups.TryGetValue(pb.ExclusionGroup, out var existing))
                        errors.Add($"Несовместимые покупные бонусы: «{existing.Name}» и «{pb.Name}».");
                    else
                        seenPurchasedGroups[pb.ExclusionGroup] = pb;
                }
                var rqBlocker = GetPurchasedBonusBlockerByRadioQuest(state, pb.Id);
                if (rqBlocker != null)
                    errors.Add($"Покупной бонус «{pb.Name}» конфликтует с радиоквестом «{rqBlocker}».");
            }
        }

        if (state.RadioRepairSteps < 0 || state.RadioRepairSteps > GameConstants.MaxRadioRepeatableSteps)
            errors.Add($"Недопустимое количество шагов РК «Ремонт» ({state.RadioRepairSteps}).");
        if (state.RadioLockpickSteps < 0 || state.RadioLockpickSteps > GameConstants.MaxRadioRepeatableSteps)
            errors.Add($"Недопустимое количество шагов РК «Взлом» ({state.RadioLockpickSteps}).");
        if (state.RadioOutdoorsmanSteps < 0 || state.RadioOutdoorsmanSteps > GameConstants.MaxRadioRepeatableSteps)
            errors.Add($"Недопустимое количество шагов РК «Скиталец» ({state.RadioOutdoorsmanSteps}).");

        if (state.PurchasedRepairSteps > 0)
        {
            var rqBlocker = GetPurchasedBonusBlockerByRadioQuest(state, "pb_repair");
            if (rqBlocker != null)
                errors.Add($"Покупной бонус «Ремонт (+50)» конфликтует с радиоквестом «{rqBlocker}».");
        }

        if (state.PurchasedLockpickSteps > 0)
        {
            var rqBlocker = GetPurchasedBonusBlockerByRadioQuest(state, "pb_lockpick");
            if (rqBlocker != null)
                errors.Add($"Покупной бонус «Взлом (+50)» конфликтует с радиоквестом «{rqBlocker}».");
        }

        if (!Enum.IsDefined(typeof(MutationType), state.SelectedMutation))
        {
            errors.Add($"Неизвестный тип мутации: {state.SelectedMutation}.");
        }
        else if (state.RobotPurchasedCombatSkill.HasValue)
        {
            var mutDef = MutationCatalog.Get(state.SelectedMutation);
            if (mutDef == null || !MutationCatalog.CanPurchaseCombatSkill(state.SelectedMutation))
            {
                errors.Add("Покупной боевой навык робота допустим только для «Робот — Страж» или «Гуманоид-штурмовик».");
            }
            else if (mutDef.CanPurchaseEnergyOnly && state.RobotPurchasedCombatSkill.Value != SkillId.EnergyWeapons)
            {
                errors.Add("«Робот — Страж» может докупить только навык «Энергетическое оружие».");
            }
            else if (mutDef.CanPurchaseAnyCombatSkill && !MutationCatalog.RobotPurchasableCombatSkills.Contains(state.RobotPurchasedCombatSkill.Value))
            {
                errors.Add($"Недопустимый покупной боевой навык робота: {state.RobotPurchasedCombatSkill.Value}.");
            }
        }

        return errors.Count == 0 ? ValidationResult.Ok() : new ValidationResult(false, errors);
    }

    public static PerkAvailability CheckPerkAvailability(CharacterBuildState state, int perkId)
    {
        if (!PerkCatalog.TryGetById(perkId, out var perk) || perk == null)
            return new PerkAvailability(false, new[] { $"Неизвестный перк ID={perkId}." });

        var computed = BuildCalculator.Calculate(state);
        var reasons = new List<string>();

        if (state.PendingPerkPoints <= 0)
            reasons.Add("Нет доступных очков выбора перка.");

        if (state.SelectedPerks.Count >= GameConstants.MaxSelectedPerks)
            reasons.Add($"Достигнут лимит выбранных перков ({GameConstants.MaxSelectedPerks}).");

        if (perk.MinLevel > state.Level)
            reasons.Add($"Требуется уровень {perk.MinLevel} (текущий: {state.Level}).");

        if (perk.MaxRanks <= 0)
            reasons.Add("Перк недоступен для выбора (0 доступных рангов в каталоге AWTD).");
        else if (state.GetPerkRankCount(perkId) >= perk.MaxRanks)
            reasons.Add($"Достигнут максимум рангов перка ({perk.MaxRanks}).");

        if (perk.IsHereAndNow && state.Level >= GameConstants.MaxLevel)
            reasons.Add($"Нельзя взять на максимальном уровне ({GameConstants.MaxLevel}).");

        if (perk.IsExtraTag && state.ExtraTaggedSkill.HasValue)
            reasons.Add("Дополнительный тег уже выбран.");

        // Gain SPECIAL perks (54..60) blocked if target stat >= 15
        for (int s = 0; s < GameConstants.StatCount; s++)
        {
            if (perk.StatBonuses[s] > 0 && computed.EffectiveStats[s] >= GameConstants.MaxTotalStat)
                reasons.Add($"Характеристика {(StatId)s} уже достигла максимума ({GameConstants.MaxTotalStat}).");
        }

        // Required SPECIAL (fixed: no > 0 bypass!)
        for (int s = 0; s < GameConstants.StatCount; s++)
        {
            int req = perk.RequiredStats[s];
            if (req > 0 && computed.EffectiveStats[s] < req)
                reasons.Add($"Требуется {(StatId)s} ≥ {req} (текущее: {computed.EffectiveStats[s]}).");
        }

        // Required derived params (bounded by PerkCatalog array length to keep 14 legacy slots verbatim)
        int paramReqLimit = Math.Min(GameConstants.ParamCount, perk.RequiredParams.Length);
        for (int p = 0; p < paramReqLimit; p++)
        {
            int req = perk.RequiredParams[p];
            if (req > 0 && computed.EffectiveParams[p] < req)
                reasons.Add($"Требуется параметр {(ParamId)p} ≥ {req} (текущее: {computed.EffectiveParams[p]}).");
        }

        // Required skills (FIXED critical bug: checks even when current skill <= 0, e.g. with Добродушие!)
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            int req = perk.RequiredSkills[sk];
            if (req > 0 && computed.EffectiveSkills[sk] < req)
                reasons.Add($"Требуется навык «{GameCatalog.Skills[sk].Name}» ≥ {req}% (текущее: {computed.EffectiveSkills[sk]}%).");
        }

        // Mutual exclusions (e.g. 42 Увертливость <-> 61 Уклонение в бою)
        foreach (int exclId in perk.MutuallyExclusivePerkIds)
        {
            if (state.HasPerk(exclId))
                reasons.Add($"Несовместим с уже взятым перком «{PerkCatalog.GetById(exclId).Name}».");
        }

        // Karma is no longer edited in the UI; karma-gated perks (e.g. 29 Безвредность +50)
        // remain selectable and show their karma requirement in bold in the perk description.
        return new PerkAvailability(reasons.Count == 0, reasons);
    }

    /// <summary>
    /// Validates and applies a perk atomically. Does NOT mutate state if any requirement fails.
    /// For "Прямо сейчас" (44), performs the immediate level-up via LevelUp() after consuming the perk point.
    /// </summary>
    public static bool TrySelectPerk(CharacterBuildState state, int perkId, SkillId? extraTagSkill, out string? error)
    {
        error = null;
        var avail = CheckPerkAvailability(state, perkId);
        if (!avail.IsAvailable)
        {
            error = string.Join(" ", avail.Reasons);
            return false;
        }

        var perk = PerkCatalog.GetById(perkId);
        if (perk.IsExtraTag)
        {
            if (!extraTagSkill.HasValue)
            {
                error = "Для перка «Новый навык» необходимо выбрать дополнительный навык.";
                return false;
            }
            if (!ApplyExtraTagSkill(state, extraTagSkill.Value, out error))
                return false;
        }

        int takenAtLevel = state.Level;
        state.SelectedPerks.Add(new SelectedPerkEntry(perkId, takenAtLevel, extraTagSkill));
        state.PendingPerkPoints--;

        if (perk.IsHereAndNow)
        {
            // Immediately grant one level up while keeping any remaining unspent perk points intact
            LevelUp(state);
        }

        return true;
    }

    public static bool LevelUp(CharacterBuildState state)
    {
        if (state.Level >= GameConstants.MaxLevel)
            return false;

        var computedBefore = BuildCalculator.Calculate(state);
        int spGain = computedBefore.GetParam(ParamId.SkillPointsPerLevel);
        int hpGain = computedBefore.GetParam(ParamId.HpPerLevel);

        int newLevel = state.Level + 1;
        bool grantsPerk = (newLevel % computedBefore.PerkInterval) == 0;

        state.FreeSkillPoints += spGain;
        state.Level = newLevel;
        if (grantsPerk)
            state.PendingPerkPoints++;

        state.LevelHistory.Add(new LevelUpRecord(newLevel, spGain, hpGain, grantsPerk));
        return true;
    }

    public static bool RaiseSkill(CharacterBuildState state, SkillId skillId)
    {
        int idx = (int)skillId;
        var computed = BuildCalculator.Calculate(state);
        int current = computed.EffectiveSkills[idx];
        bool isTagged = computed.IsSkillTagged[idx];

        int maxCap = SkillMath.GetHardCap(skillId) ?? GameConstants.MaxSkillValue;
        if (current >= maxCap)
            return false;

        bool hasPerkSkillBonus = state.AppliedQuestIds.Contains(QuestId.FalloutHintbook);
        if (!hasPerkSkillBonus)
        {
            for (int p = 0; p < state.SelectedPerks.Count; p++)
            {
                if (PerkCatalog.GetById(state.SelectedPerks[p].PerkId).SkillPointBonuses[idx] != 0)
                {
                    hasPerkSkillBonus = true;
                    break;
                }
            }
        }

        int pricingCurrent = computed.PreFlatSkills[idx];
        if (pricingCurrent >= maxCap)
            return false;

        var (newValue, cost) = SkillMath.ComputeManualRaise(pricingCurrent, isTagged, maxCap);
        int bankedSp = idx < computed.SkillManualRemainderSp.Length ? computed.SkillManualRemainderSp[idx] : 0;
        int charge = Math.Max(0, cost - bankedSp);
        if (newValue <= pricingCurrent || state.FreeSkillPoints < charge)
            return false;

        state.ManualSkillSteps[idx].Add(new SkillManualStep(pricingCurrent, newValue, charge, isTagged, hasPerkSkillBonus));
        state.FreeSkillPoints -= charge;
        return true;
    }

    /// <summary>
    /// Lowers a skill by popping its last manual step, refunding the EXACT cost paid.
    /// Guarantees zero SP creation or loss across all thresholds and 299->300 tagged steps.
    /// Respects optional floor (e.g. previous-level snapshot value).
    /// </summary>
    public static bool LowerSkill(CharacterBuildState state, SkillId skillId, int? floorValue = null)
    {
        int idx = (int)skillId;
        var steps = state.ManualSkillSteps[idx];
        if (steps.Count == 0)
            return false;

        var computed = BuildCalculator.Calculate(state);
        int minAllowed = Math.Max(computed.SkillMinValues[idx], floorValue ?? int.MinValue);

        var lastStep = steps[^1];
        steps.RemoveAt(steps.Count - 1);
        var afterCalc = BuildCalculator.Calculate(state);
        if (afterCalc.EffectiveSkills[idx] < minAllowed)
        {
            steps.Add(lastStep);
            return false;
        }

        state.FreeSkillPoints += lastStep.CostPaid;
        return true;
    }

    public static int ReadBookBySlot(CharacterBuildState state, int bookSlot)
    {
        if (bookSlot < 0 || bookSlot >= GameCatalog.BookSkillOrder.Count)
            return 0;

        var skillId = GameCatalog.BookSkillOrder[bookSlot];
        return ReadBookForSkill(state, skillId);
    }

    public static int ReadBookForSkill(CharacterBuildState state, SkillId skillId)
    {
        int idx = (int)skillId;
        var computed = BuildCalculator.Calculate(state);

        if (state.BooksReadBySkill[idx] >= computed.MaxBooksPerSkill)
            return 0;

        int effectiveCurrent = computed.EffectiveSkills[idx];
        if (effectiveCurrent >= GameConstants.MaxSkillValue)
            return 0;

        // Determine the book tier strictly from pre-manual skill level (base + trait + tag + books),
        // so resetting books after spending manual SP and re-reading restores the full book bonus!
        int preManualCurrent = computed.PreManualSkills[idx];
        int tierGain = SkillMath.ComputeBookGain(preManualCurrent, computed.IsSkillTagged[idx]);
        if (tierGain <= 0)
            return 0;

        state.BookBonusBySkill[idx] += tierGain;
        state.BooksReadBySkill[idx]++;
        state.TotalBooksRead++;
        return tierGain;
    }

    public static int ReadAllBooks(CharacterBuildState state)
    {
        var computed = BuildCalculator.Calculate(state);
        int maxPerSkill = computed.MaxBooksPerSkill;
        int totalGained = 0;

        for (int round = 0; round < maxPerSkill; round++)
        {
            for (int slot = 0; slot < GameCatalog.BookSkillOrder.Count; slot++)
                totalGained += ReadBookBySlot(state, slot);
        }

        return totalGained;
    }

    public static int ReadMaxBooksForSkill(CharacterBuildState state, SkillId skillId)
    {
        int totalGained = 0;
        int gain;
        while ((gain = ReadBookForSkill(state, skillId)) > 0)
            totalGained += gain;
        return totalGained;
    }

    public static int ReadMaxBooksForSkills(CharacterBuildState state, IEnumerable<SkillId> skillIds)
    {
        int totalGained = 0;
        foreach (var skillId in skillIds.Distinct())
            totalGained += ReadMaxBooksForSkill(state, skillId);
        return totalGained;
    }

    public static int ResetBooksForSkill(CharacterBuildState state, SkillId skillId)
    {
        int idx = (int)skillId;
        int read = state.BooksReadBySkill[idx];
        int bonus = state.BookBonusBySkill[idx];
        if (read <= 0 && bonus == 0)
            return 0;

        state.TotalBooksRead = Math.Max(0, state.TotalBooksRead - read);
        state.BooksReadBySkill[idx] = 0;
        state.BookBonusBySkill[idx] = 0;
        return read;
    }

    public static void ResetBooks(CharacterBuildState state)
    {
        Array.Clear(state.BookBonusBySkill, 0, state.BookBonusBySkill.Length);
        Array.Clear(state.BooksReadBySkill, 0, state.BooksReadBySkill.Length);
        state.TotalBooksRead = 0;
    }

    public static bool ApplyChip(CharacterBuildState state, ChipId chipId)
    {
        if (state.SelectedMutation != MutationType.None)
            return false;
        if (state.AppliedChipIds.Contains(chipId))
            return false;
        state.AppliedChipIds.Add(chipId);
        return true;
    }

    public static bool RemoveChip(CharacterBuildState state, ChipId chipId)
    {
        return state.AppliedChipIds.Remove(chipId);
    }

    public static int ApplyAllChips(CharacterBuildState state)
    {
        if (state.SelectedMutation != MutationType.None)
            return 0;
        int added = 0;
        for (int i = 0; i < GameCatalog.Chips.Count; i++)
        {
            if (ApplyChip(state, GameCatalog.Chips[i].Id))
                added++;
        }
        return added;
    }

    public static QuestId? GetBlockingQuest(CharacterBuildState state, QuestId questId)
    {
        var def = GameCatalog.GetQuest(questId);
        if (def.MutuallyExclusiveQuestIds == null)
            return null;
        foreach (var excl in def.MutuallyExclusiveQuestIds)
        {
            if (state.AppliedQuestIds.Contains(excl))
                return excl;
        }
        return null;
    }

    public static bool IsQuestPurchasable(QuestId questId) =>
        questId is QuestId.Perception or QuestId.Endurance or QuestId.ActionPoints;

    public static bool IsQuestPurchasedMode(CharacterBuildState state, QuestId questId) =>
        IsQuestPurchasable(questId) && state.PurchasedQuestIds != null && state.PurchasedQuestIds.Contains(questId);

    public static bool SetQuestPurchaseMode(CharacterBuildState state, QuestId questId, bool purchaseMode)
    {
        if (!IsQuestPurchasable(questId))
            return false;

        state.PurchasedQuestIds ??= new List<QuestId>();
        if (purchaseMode)
        {
            if (state.PurchasedQuestIds.Contains(questId))
                return false;
            state.PurchasedQuestIds.Add(questId);
            return true;
        }
        return state.PurchasedQuestIds.Remove(questId);
    }

    public static bool IsQuestRequirementsBypassed(CharacterBuildState state, QuestId questId)
    {
        if (IsQuestPurchasedMode(state, questId))
            return true;
        var def = GameCatalog.GetQuest(questId);
        return def.BypassAllRequirementsAtLevel > 0 && state.Level == def.BypassAllRequirementsAtLevel;
    }

    public static IReadOnlyList<QuestRequirementStatus> GetQuestRequirements(CharacterBuildState state, QuestId questId)
    {
        var def = GameCatalog.GetQuest(questId);
        var computed = BuildCalculator.Calculate(state);
        var reqs = new List<QuestRequirementStatus>();

        if (!string.IsNullOrWhiteSpace(def.BypassLevelNote))
            reqs.Add(new QuestRequirementStatus(def.BypassLevelNote, false, true));

        if (def.DisplayOnlyRequirementsBeforeChecks != null)
        {
            foreach (var text in def.DisplayOnlyRequirementsBeforeChecks)
                reqs.Add(new QuestRequirementStatus(text, false, true));
        }

        if (def.MinLevel > 0 && def.MaxLevel > 0)
        {
            if (def.LevelRangeDisplayOnly)
            {
                reqs.Add(new QuestRequirementStatus($"от {def.MinLevel} до {def.MaxLevel} уровень персонажа", false, true));
            }
            else
            {
                bool met = state.Level >= def.MinLevel && state.Level <= def.MaxLevel;
                reqs.Add(new QuestRequirementStatus($"от {def.MinLevel} до {def.MaxLevel} уровень персонажа", true, met));
            }
        }
        else if (def.MinLevel > 0)
        {
            if (def.MinLevelExclusive)
                reqs.Add(new QuestRequirementStatus($"уровень выше {def.MinLevel}", true, state.Level > def.MinLevel));
            else
                reqs.Add(new QuestRequirementStatus($"{def.MinLevel} уровень", true, state.Level >= def.MinLevel));
        }

        if (def.RequireNoBooksRead)
        {
            string warnText = string.IsNullOrWhiteSpace(def.BoldWarningRequirement)
                ? "НЕ читайте книги до 9 уровня для доступности этого квеста"
                : def.BoldWarningRequirement;
            reqs.Add(new QuestRequirementStatus(warnText, true, state.TotalBooksRead == 0, IsBoldWarning: true));
        }

        if (def.MinStrength > 0)
            reqs.Add(new QuestRequirementStatus($"Сила {def.MinStrength} и выше", true, computed.GetStat(StatId.Strength) >= def.MinStrength));

        if (def.MinIntellect > 0)
        {
            bool met = def.MinIntellectExclusive
                ? computed.GetStat(StatId.Intellect) > def.MinIntellect
                : computed.GetStat(StatId.Intellect) >= def.MinIntellect;
            string label = def.MinIntellectExclusive
                ? $"Интеллект выше {def.MinIntellect}"
                : $"Интеллект не меньше {def.MinIntellect}";
            reqs.Add(new QuestRequirementStatus(label, true, met));
        }

        if (def.RequiredQuestIds != null)
        {
            foreach (var reqId in def.RequiredQuestIds)
            {
                bool met = state.AppliedQuestIds.Contains(reqId);
                reqs.Add(new QuestRequirementStatus($"Выполнен квест «{GameCatalog.GetQuest(reqId).Name}»", true, met));
            }
        }

        if (def.DisplayOnlyRequirements != null)
        {
            foreach (var text in def.DisplayOnlyRequirements)
                reqs.Add(new QuestRequirementStatus(text, false, true));
        }

        if (def.BoldDisplayOnlyRequirements != null)
        {
            foreach (var text in def.BoldDisplayOnlyRequirements)
                reqs.Add(new QuestRequirementStatus(text, false, true, IsBoldDisplayOnly: true));
        }

        if (def.MinOutdoorsman > 0)
        {
            bool met = def.MinOutdoorsmanExclusive
                ? computed.GetSkill(SkillId.Outdoorsman) > def.MinOutdoorsman
                : computed.GetSkill(SkillId.Outdoorsman) >= def.MinOutdoorsman;
            string label = def.MinOutdoorsmanExclusive
                ? $"больше {def.MinOutdoorsman} Скитальца"
                : $"минимум {def.MinOutdoorsman} Скиталец";
            reqs.Add(new QuestRequirementStatus(label, true, met));
        }

        if (def.MinSpeech > 0)
        {
            bool met = def.MinSpeechExclusive
                ? computed.GetSkill(SkillId.Speech) > def.MinSpeech
                : computed.GetSkill(SkillId.Speech) >= def.MinSpeech;
            string label = def.MinSpeechExclusive
                ? $"Красноречие выше {def.MinSpeech}"
                : (!string.IsNullOrWhiteSpace(def.MinSpeechLabel)
                    ? def.MinSpeechLabel
                    : $"минимум {def.MinSpeech}% - Красноречие");
            reqs.Add(new QuestRequirementStatus(label, true, met));
        }

        if (def.MinRepair > 0)
            reqs.Add(new QuestRequirementStatus($"минимум {def.MinRepair}% ремонта", true, computed.GetSkill(SkillId.Repair) >= def.MinRepair));

        if (def.MaxLockpick > 0)
        {
            int lockpickVal = computed.GetSkill(SkillId.Lockpick);
            if (state.AppliedQuestIds.Contains(questId) && def.SkillBonuses != null)
            {
                foreach (var sb in def.SkillBonuses)
                {
                    if (sb.Skill == SkillId.Lockpick)
                        lockpickVal = Math.Max(0, lockpickVal - sb.Amount);
                }
            }
            reqs.Add(new QuestRequirementStatus($"не больше {def.MaxLockpick}% взлома (включительно)", true, lockpickVal <= def.MaxLockpick));
        }

        return reqs;
    }

    public static IReadOnlyList<string> GetUnmetQuestRequirements(CharacterBuildState state, QuestId questId, bool ignoreRequirements = false)
    {
        if (ignoreRequirements || IsQuestRequirementsBypassed(state, questId))
            return Array.Empty<string>();

        return GetQuestRequirements(state, questId)
            .Where(r => r.IsChecked && !r.IsMet)
            .Select(r => r.Text)
            .ToList();
    }

    public static bool ApplyQuest(CharacterBuildState state, QuestId questId, bool ignoreRequirements = false)
    {
        if (state.AppliedQuestIds.Contains(questId))
            return false;
        if (GetBlockingQuest(state, questId).HasValue)
            return false;
        if (GetUnmetQuestRequirements(state, questId, ignoreRequirements).Count > 0)
            return false;
        state.AppliedQuestIds.Add(questId);
        state.QuestAppliedLevels ??= new Dictionary<QuestId, int>();
        state.QuestAppliedLevels[questId] = state.Level;
        return true;
    }

    public static bool RemoveQuest(CharacterBuildState state, QuestId questId)
    {
        var def = GameCatalog.GetQuest(questId);
        if (!def.IsRemovable)
            return false;
        state.QuestAppliedLevels?.Remove(questId);
        return state.AppliedQuestIds.Remove(questId);
    }

    public static bool StepHolodisk(CharacterBuildState state, int delta, out string? error)
    {
        error = null;
        if (delta == 0)
            return false;

        if (delta > 0)
        {
            if (state.HolodiskSteps >= GameConstants.MaxHolodiskSteps)
            {
                error = $"Достигнут лимит использования голодисков ({GameConstants.MaxHolodiskSteps}).";
                return false;
            }
            state.HolodiskSteps++;
            state.FreeSkillPoints += GameConstants.HolodiskSkillPointsPerStep;
            return true;
        }

        if (state.HolodiskSteps <= 0)
            return false;

        if (state.FreeSkillPoints < GameConstants.HolodiskSkillPointsPerStep)
        {
            error = $"Невозможно отменить голодиск: требуется {GameConstants.HolodiskSkillPointsPerStep} свободных очков навыков (сейчас: {state.FreeSkillPoints}).";
            return false;
        }

        state.HolodiskSteps--;
        state.FreeSkillPoints -= GameConstants.HolodiskSkillPointsPerStep;
        return true;
    }

    public static string? GetBlockingRadioQuest(CharacterBuildState state, string radioQuestId)
    {
        if (!GameCatalog.TryGetRadioQuest(radioQuestId, out var def) || def == null || string.IsNullOrEmpty(def.ExclusionGroup))
            return null;

        foreach (var activeId in state.AppliedRadioQuestIds)
        {
            if (string.Equals(activeId, radioQuestId, StringComparison.Ordinal))
                continue;
            if (GameCatalog.TryGetRadioQuest(activeId, out var activeDef)
                && activeDef != null
                && string.Equals(activeDef.ExclusionGroup, def.ExclusionGroup, StringComparison.Ordinal))
            {
                return activeId;
            }
        }
        return null;
    }

    public static string? GetRadioQuestBlockerByPurchasedBonus(CharacterBuildState state, string radioQuestId)
    {
        if (!GameCatalog.TryGetRadioQuest(radioQuestId, out var rqDef) || rqDef == null)
            return null;

        bool MatchesPurchased(PurchasedBonusDefinition pb)
        {
            if (pb.BlockedRadioQuestIds != null && pb.BlockedRadioQuestIds.Contains(radioQuestId, StringComparer.Ordinal))
                return true;
            if (!string.IsNullOrEmpty(rqDef.ExclusionGroup)
                && pb.BlockedRadioExclusionGroups != null
                && pb.BlockedRadioExclusionGroups.Contains(rqDef.ExclusionGroup, StringComparer.Ordinal))
                return true;
            return false;
        }

        if (state.PurchasedBonusIds != null)
        {
            foreach (var pbId in state.PurchasedBonusIds)
            {
                if (GameCatalog.TryGetPurchasedBonus(pbId, out var pb) && pb != null && MatchesPurchased(pb))
                    return pb.Name;
            }
        }

        if (state.PurchasedRepairSteps > 0
            && GameCatalog.TryGetPurchasedBonus("pb_repair", out var repPb)
            && repPb != null
            && MatchesPurchased(repPb))
            return repPb.Name;

        if (state.PurchasedLockpickSteps > 0
            && GameCatalog.TryGetPurchasedBonus("pb_lockpick", out var lockPb)
            && lockPb != null
            && MatchesPurchased(lockPb))
            return lockPb.Name;

        return null;
    }

    public static string? GetPurchasedBonusBlockerByRadioQuest(CharacterBuildState state, string purchasedBonusId)
    {
        if (!GameCatalog.TryGetPurchasedBonus(purchasedBonusId, out var pb) || pb == null)
            return null;

        foreach (var rqId in state.AppliedRadioQuestIds)
        {
            if (pb.BlockedRadioQuestIds != null && pb.BlockedRadioQuestIds.Contains(rqId, StringComparer.Ordinal))
                return GameCatalog.TryGetRadioQuest(rqId, out var rq) && rq != null ? rq.Name : rqId;

            if (pb.BlockedRadioExclusionGroups != null
                && GameCatalog.TryGetRadioQuest(rqId, out var rqDef)
                && rqDef != null
                && !string.IsNullOrEmpty(rqDef.ExclusionGroup)
                && pb.BlockedRadioExclusionGroups.Contains(rqDef.ExclusionGroup, StringComparer.Ordinal))
                return rqDef.Name;
        }
        return null;
    }

    public static string? GetBlockingPurchasedBonus(CharacterBuildState state, string purchasedBonusId)
    {
        if (!GameCatalog.TryGetPurchasedBonus(purchasedBonusId, out var def) || def == null || string.IsNullOrEmpty(def.ExclusionGroup))
            return null;

        if (state.PurchasedBonusIds == null)
            return null;

        foreach (var activeId in state.PurchasedBonusIds)
        {
            if (string.Equals(activeId, purchasedBonusId, StringComparison.Ordinal))
                continue;
            if (GameCatalog.TryGetPurchasedBonus(activeId, out var activeDef)
                && activeDef != null
                && string.Equals(activeDef.ExclusionGroup, def.ExclusionGroup, StringComparison.Ordinal))
            {
                return activeId;
            }
        }
        return null;
    }

    public static int GetPurchasedSkillSteps(CharacterBuildState state, SkillId skillId) => skillId switch
    {
        SkillId.Repair => state.PurchasedRepairSteps,
        SkillId.Lockpick => state.PurchasedLockpickSteps,
        _ => 0
    };

    public static int GetRadioSkillSteps(CharacterBuildState state, SkillId skillId) => skillId switch
    {
        SkillId.Repair => state.RadioRepairSteps,
        SkillId.Lockpick => state.RadioLockpickSteps,
        SkillId.Outdoorsman => state.RadioOutdoorsmanSteps,
        _ => 0
    };

    public static string? GetRadioRepeatableSkillBlocker(CharacterBuildState state, SkillId skillId) => null;

    public static bool StepRadioSkillBonus(CharacterBuildState state, SkillId skillId, int delta, out string? error)
    {
        error = null;
        if (skillId is not (SkillId.Repair or SkillId.Lockpick or SkillId.Outdoorsman) || delta == 0)
            return false;

        int currentSteps = GetRadioSkillSteps(state, skillId);

        if (delta > 0)
        {
            if (state.SelectedMutation != MutationType.None)
            {
                error = "После мутации нельзя брать новые радиоквесты.";
                return false;
            }

            if (currentSteps >= GameConstants.MaxRadioRepeatableSteps)
            {
                error = $"Достигнут лимит шагов радиоквеста ({GameConstants.MaxRadioRepeatableSteps}).";
                return false;
            }

            var computed = BuildCalculator.Calculate(state);
            int curSkill = computed.GetSkill(skillId);
            if (curSkill >= GameConstants.MaxSkillValue)
            {
                error = $"Навык «{GameCatalog.GetSkill(skillId).Name}» уже достиг максимума ({GameConstants.MaxSkillValue}%).";
                return false;
            }

            switch (skillId)
            {
                case SkillId.Repair:
                    state.RadioRepairSteps++;
                    break;
                case SkillId.Lockpick:
                    state.RadioLockpickSteps++;
                    break;
                case SkillId.Outdoorsman:
                    state.RadioOutdoorsmanSteps++;
                    break;
            }
            return true;
        }

        if (currentSteps <= 0)
            return false;

        switch (skillId)
        {
            case SkillId.Repair:
                state.RadioRepairSteps--;
                break;
            case SkillId.Lockpick:
                state.RadioLockpickSteps--;
                break;
            case SkillId.Outdoorsman:
                state.RadioOutdoorsmanSteps--;
                break;
        }
        return true;
    }

    public static bool ApplyPurchasedBonus(CharacterBuildState state, string purchasedBonusId, out string? error)
    {
        error = null;
        if (state.SelectedMutation != MutationType.None)
        {
            error = "После мутации нельзя приобретать новые покупные бонусы в СФ (уже взятые остаются активными).";
            return false;
        }

        if (!GameCatalog.TryGetPurchasedBonus(purchasedBonusId, out var def) || def == null || def.Repeatable)
        {
            error = $"Неизвестный покупной бонус: «{purchasedBonusId}».";
            return false;
        }

        state.PurchasedBonusIds ??= new List<string>();
        if (state.PurchasedBonusIds.Contains(purchasedBonusId))
            return false;

        var blockerId = GetBlockingPurchasedBonus(state, purchasedBonusId);
        if (blockerId != null)
        {
            error = $"Несовместимо с активным покупным бонусом «{GameCatalog.GetPurchasedBonus(blockerId).Name}».";
            return false;
        }

        var rqBlocker = GetPurchasedBonusBlockerByRadioQuest(state, purchasedBonusId);
        if (rqBlocker != null)
        {
            error = $"Заблокировано активным радиоквестом «{rqBlocker}».";
            return false;
        }

        state.PurchasedBonusIds.Add(purchasedBonusId);
        if (def.Category == PurchasedBonusCategory.SkillPoints)
            state.FreeSkillPoints += def.AppliedAmount;

        return true;
    }

    public static bool RemovePurchasedBonus(CharacterBuildState state, string purchasedBonusId, out string? error)
    {
        error = null;
        if (!GameCatalog.TryGetPurchasedBonus(purchasedBonusId, out var def) || def == null || def.Repeatable)
            return false;

        if (state.PurchasedBonusIds == null || !state.PurchasedBonusIds.Contains(purchasedBonusId))
            return false;

        if (def.Category == PurchasedBonusCategory.SkillPoints && state.FreeSkillPoints < def.AppliedAmount)
        {
            error = $"Невозможно снять бонус «{def.Name}»: требуется {def.AppliedAmount} свободных очков навыков (сейчас: {state.FreeSkillPoints}).";
            return false;
        }

        if (def.Category == PurchasedBonusCategory.SkillPoints)
            state.FreeSkillPoints -= def.AppliedAmount;

        return state.PurchasedBonusIds.Remove(purchasedBonusId);
    }

    public static bool StepPurchasedSkillBonus(CharacterBuildState state, SkillId skillId, int delta, out string? error)
    {
        error = null;
        if (skillId is not (SkillId.Repair or SkillId.Lockpick) || delta == 0)
            return false;

        string pbId = skillId == SkillId.Repair ? "pb_repair" : "pb_lockpick";
        int currentSteps = GetPurchasedSkillSteps(state, skillId);

        if (delta > 0)
        {
            if (state.SelectedMutation != MutationType.None)
            {
                error = "После мутации нельзя докупать новые уровни покупных навыков в СФ.";
                return false;
            }

            var rqBlocker = GetPurchasedBonusBlockerByRadioQuest(state, pbId);
            if (rqBlocker != null)
            {
                error = $"Заблокировано активным радиоквестом «{rqBlocker}».";
                return false;
            }

            var computed = BuildCalculator.Calculate(state);
            int curSkill = computed.GetSkill(skillId);
            if (curSkill >= GameConstants.MaxSkillValue)
            {
                error = $"Навык «{GameCatalog.GetSkill(skillId).Name}» уже достиг максимума ({GameConstants.MaxSkillValue}%).";
                return false;
            }

            if (skillId == SkillId.Repair)
                state.PurchasedRepairSteps++;
            else
                state.PurchasedLockpickSteps++;
            return true;
        }

        if (currentSteps <= 0)
            return false;

        if (skillId == SkillId.Repair)
            state.PurchasedRepairSteps--;
        else
            state.PurchasedLockpickSteps--;
        return true;
    }

    public static bool ApplyRadioQuest(CharacterBuildState state, string radioQuestId, out string? error)
    {
        error = null;
        if (state.SelectedMutation != MutationType.None)
        {
            error = "После мутации нельзя брать новые радиоквесты (уже активированные остаются допустимыми).";
            return false;
        }

        if (!GameCatalog.TryGetRadioQuest(radioQuestId, out var def) || def == null)
        {
            error = $"Неизвестный радиоквест: «{radioQuestId}».";
            return false;
        }

        if (state.AppliedRadioQuestIds.Contains(radioQuestId))
            return false;

        var blockerId = GetBlockingRadioQuest(state, radioQuestId);
        if (blockerId != null)
        {
            var blocker = GameCatalog.GetRadioQuest(blockerId);
            error = $"Несовместимо с активным радиоквестом «{blocker.Name}».";
            return false;
        }

        var pbBlocker = GetRadioQuestBlockerByPurchasedBonus(state, radioQuestId);
        if (pbBlocker != null)
        {
            error = $"Заблокировано покупным бонусом «{pbBlocker}».";
            return false;
        }

        state.AppliedRadioQuestIds.Add(radioQuestId);
        if (def.Category == RadioQuestCategory.SkillPoints)
            state.FreeSkillPoints += def.AppliedAmount;

        return true;
    }

    public static bool RemoveRadioQuest(CharacterBuildState state, string radioQuestId, out string? error)
    {
        error = null;
        if (!GameCatalog.TryGetRadioQuest(radioQuestId, out var def) || def == null)
            return false;

        if (!state.AppliedRadioQuestIds.Contains(radioQuestId))
            return false;

        if (def.Category == RadioQuestCategory.SkillPoints && state.FreeSkillPoints < def.AppliedAmount)
        {
            error = $"Невозможно снять бонус «{def.Name}»: требуется {def.AppliedAmount} свободных очков навыков (сейчас: {state.FreeSkillPoints}).";
            return false;
        }

        if (def.Category == RadioQuestCategory.SkillPoints)
            state.FreeSkillPoints -= def.AppliedAmount;

        return state.AppliedRadioQuestIds.Remove(radioQuestId);
    }

    public static IReadOnlyList<string> GetUnmetMutationRequirements(CharacterBuildState state, MutationType targetType)
    {
        var def = MutationCatalog.Get(targetType);
        if (def == null)
            return Array.Empty<string>();

        // Evaluate strictly against the pre-mutation character state (so switching between mutations works cleanly)
        var preMut = state.DeepClone();
        preMut.SelectedMutation = MutationType.None;
        preMut.GhoulOnJet = false;
        preMut.RobotPurchasedCombatSkill = null;
        var computed = BuildCalculator.Calculate(preMut);

        var unmet = new List<string>();

        if (preMut.Level < GameConstants.MaxLevel)
            unmet.Add($"• Требуется {GameConstants.MaxLevel} уровень (сейчас: {preMut.Level}).");

        if (preMut.PendingPerkPoints > 0)
            unmet.Add($"• Все перки должны быть распределены (не распределено: {preMut.PendingPerkPoints}).");

        if (def.MinStrength > 0)
        {
            int str = computed.GetStat(StatId.Strength);
            if (str < def.MinStrength)
                unmet.Add($"• Сила не ниже {def.MinStrength} с учётом импланта (сейчас: {str}).");
        }

        int sneak = computed.GetSkill(SkillId.Sneak);
        if (def.MinSneak.HasValue && sneak < def.MinSneak.Value)
            unmet.Add($"• Скрытность не ниже {def.MinSneak.Value}% (сейчас: {sneak}%).");
        if (def.MaxSneak.HasValue)
        {
            bool fail = def.MaxSneakExclusive ? sneak >= def.MaxSneak.Value : sneak > def.MaxSneak.Value;
            if (fail)
            {
                string cmp = def.MaxSneakExclusive ? "меньше" : "не больше";
                unmet.Add($"• Скрытность {cmp} {def.MaxSneak.Value}% (сейчас: {sneak}%).");
            }
        }

        int dodge = computed.GetSkill(SkillId.Dodge);
        if (def.MinDodge.HasValue && dodge < def.MinDodge.Value)
            unmet.Add($"• Уклонение не ниже {def.MinDodge.Value}% (сейчас: {dodge}%).");
        if (def.MaxDodge.HasValue)
        {
            bool fail = def.MaxDodgeExclusive ? dodge >= def.MaxDodge.Value : dodge > def.MaxDodge.Value;
            if (fail)
            {
                string cmp = def.MaxDodgeExclusive ? "меньше" : "не больше";
                unmet.Add($"• Уклонение {cmp} {def.MaxDodge.Value}% (сейчас: {dodge}%).");
            }
        }

        if (def.MinBigGuns > 0)
        {
            int big = computed.GetSkill(SkillId.BigGuns);
            if (big < def.MinBigGuns)
                unmet.Add($"• Тяжёлое оружие не ниже {def.MinBigGuns}% (сейчас: {big}%).");
        }

        if (def.RequiredTrait.HasValue && !preMut.SelectedTraits.Contains(def.RequiredTrait.Value))
        {
            string traitName = GameCatalog.GetTrait(def.RequiredTrait.Value).Name;
            unmet.Add($"• Требуется трейт «{traitName}».");
        }

        if (def.ForbiddenPerkIds != null)
        {
            foreach (int forbiddenId in def.ForbiddenPerkIds)
            {
                if (preMut.HasPerk(forbiddenId))
                {
                    string perkName = PerkCatalog.GetById(forbiddenId).Name;
                    unmet.Add($"• Запрещён перк «{perkName}».");
                }
            }
        }

        return unmet;
    }

    public static bool TrySetMutation(CharacterBuildState state, MutationType type, out IReadOnlyList<string> unmetReasons)
    {
        if (type == MutationType.None)
        {
            state.SelectedMutation = MutationType.None;
            state.GhoulOnJet = false;
            state.RobotPurchasedCombatSkill = null;
            unmetReasons = Array.Empty<string>();
            return true;
        }

        var unmet = GetUnmetMutationRequirements(state, type);
        if (unmet.Count > 0)
        {
            unmetReasons = unmet;
            return false;
        }

        state.SelectedMutation = type;
        if (type != MutationType.Ghoul)
            state.GhoulOnJet = false;

        if (!MutationCatalog.CanPurchaseCombatSkill(type))
        {
            state.RobotPurchasedCombatSkill = null;
        }
        else if (type == MutationType.RobotSentry && state.RobotPurchasedCombatSkill.HasValue && state.RobotPurchasedCombatSkill.Value != SkillId.EnergyWeapons)
        {
            state.RobotPurchasedCombatSkill = null;
        }

        unmetReasons = Array.Empty<string>();
        return true;
    }

    public static int GetPrePurchaseSkillValue(CharacterBuildState state, SkillId skillId)
    {
        var clone = state.DeepClone();
        clone.RobotPurchasedCombatSkill = null;
        return BuildCalculator.Calculate(clone).GetSkill(skillId);
    }

    public static bool TrySetRobotCombatSkill(CharacterBuildState state, SkillId? skillId, out string? error)
    {
        error = null;
        var def = MutationCatalog.Get(state.SelectedMutation);
        if (def == null || !MutationCatalog.CanPurchaseCombatSkill(state.SelectedMutation))
        {
            error = "Покупка боевого навыка доступна только для «Робот — Страж» или «Гуманоид-штурмовик».";
            return false;
        }

        if (!skillId.HasValue)
        {
            state.RobotPurchasedCombatSkill = null;
            return true;
        }

        var chosen = skillId.Value;
        if (def.CanPurchaseEnergyOnly && chosen != SkillId.EnergyWeapons)
        {
            error = "«Робот — Страж» может докупить только «Энергетическое оружие».";
            return false;
        }

        if (!MutationCatalog.RobotPurchasableCombatSkills.Contains(chosen))
        {
            error = "Недопустимый боевой навык для покупки роботом.";
            return false;
        }

        int preVal = GetPrePurchaseSkillValue(state, chosen);
        if (preVal >= 200)
        {
            error = $"Навык «{GameCatalog.GetSkill(chosen).Name}» уже составляет {preVal}% (покупка доступна только при значении ниже 200%).";
            return false;
        }

        state.RobotPurchasedCombatSkill = chosen;
        return true;
    }

    /// <summary>
    /// Builds compact diff event lines comparing previousState and currentState.
    /// Book reading bonuses are grouped into a single line; purchased bonuses and implants remain separate.
    /// </summary>
    public static IReadOnlyList<string> BuildLevelDiffEvents(CharacterBuildState? previousState, CharacterBuildState currentState)
    {
        var events = new List<string>();
        var curCalc = BuildCalculator.Calculate(currentState);
        var prevCalc = previousState != null ? BuildCalculator.Calculate(previousState) : null;

        if (prevCalc != null && previousState != null)
        {
            int booksDiff = currentState.TotalBooksRead - previousState.TotalBooksRead;

            if (currentState.SelectedPerks.Count > previousState.SelectedPerks.Count)
            {
                for (int p = previousState.SelectedPerks.Count; p < currentState.SelectedPerks.Count; p++)
                {
                    var entry = currentState.SelectedPerks[p];
                    var perk = PerkCatalog.GetById(entry.PerkId);
                    string extra = entry.ChosenTagSkill.HasValue
                        ? $" ({GameCatalog.GetSkill(entry.ChosenTagSkill.Value).Name})"
                        : "";
                    events.Add($"< Взят перк > {perk.Name}{extra}");
                }
            }

            if (booksDiff > 0)
                events.Add("Повышение навыков от чтения книг");

            for (int sk = 0; sk < GameConstants.SkillCount; sk++)
            {
                int oldVal = prevCalc.EffectiveSkills[sk];
                int newVal = curCalc.EffectiveSkills[sk];
                int bookDelta = 0;
                if (sk < currentState.BookBonusBySkill.Length && sk < previousState.BookBonusBySkill.Length)
                    bookDelta = currentState.BookBonusBySkill[sk] - previousState.BookBonusBySkill[sk];

                int nonBookDelta = (newVal - oldVal) - bookDelta;
                if (nonBookDelta != 0)
                {
                    int displayFrom = bookDelta > 0 ? oldVal + bookDelta : oldVal;
                    if (displayFrom != newVal)
                        events.Add($"{GameCatalog.Skills[sk].Name}: {displayFrom}% -> {newVal}%");
                }
            }

            foreach (var chipId in currentState.AppliedChipIds)
            {
                if (!previousState.AppliedChipIds.Contains(chipId))
                    events.Add($"Имплант: {GameCatalog.GetChip(chipId).Name}");
            }

            foreach (var questId in currentState.AppliedQuestIds)
            {
                if (!previousState.AppliedQuestIds.Contains(questId))
                    events.Add($"Задание: {GameCatalog.GetQuest(questId).Name}");
            }

            foreach (var rqId in currentState.AppliedRadioQuestIds)
            {
                if (!previousState.AppliedRadioQuestIds.Contains(rqId)
                    && GameCatalog.TryGetRadioQuest(rqId, out var rq) && rq != null)
                {
                    events.Add($"Радиоквест: {rq.Name}");
                }
            }

            if (currentState.PurchasedBonusIds != null)
            {
                foreach (var pbId in currentState.PurchasedBonusIds)
                {
                    if ((previousState.PurchasedBonusIds == null || !previousState.PurchasedBonusIds.Contains(pbId))
                        && GameCatalog.TryGetPurchasedBonus(pbId, out var pb) && pb != null)
                    {
                        events.Add($"Покупной бонус: {pb.Name}");
                    }
                }
            }

            if (currentState.RadioRepairSteps != previousState.RadioRepairSteps)
                events.Add($"РК Ремонт: {previousState.RadioRepairSteps * GameConstants.RadioRepeatableSkillStep} -> {currentState.RadioRepairSteps * GameConstants.RadioRepeatableSkillStep}");

            if (currentState.RadioLockpickSteps != previousState.RadioLockpickSteps)
                events.Add($"РК Взлом: {previousState.RadioLockpickSteps * GameConstants.RadioRepeatableSkillStep} -> {currentState.RadioLockpickSteps * GameConstants.RadioRepeatableSkillStep}");

            if (currentState.RadioOutdoorsmanSteps != previousState.RadioOutdoorsmanSteps)
                events.Add($"РК Скиталец: {previousState.RadioOutdoorsmanSteps * GameConstants.RadioRepeatableSkillStep} -> {currentState.RadioOutdoorsmanSteps * GameConstants.RadioRepeatableSkillStep}");

            if (currentState.PurchasedRepairSteps != previousState.PurchasedRepairSteps)
                events.Add($"Покупка Ремонт: {previousState.PurchasedRepairSteps * 50} -> {currentState.PurchasedRepairSteps * 50}");

            if (currentState.PurchasedLockpickSteps != previousState.PurchasedLockpickSteps)
                events.Add($"Покупка Взлом: {previousState.PurchasedLockpickSteps * 50} -> {currentState.PurchasedLockpickSteps * 50}");

            if (currentState.HolodiskSteps != previousState.HolodiskSteps)
                events.Add($"Голодиск (+6 SP): {previousState.HolodiskSteps} -> {currentState.HolodiskSteps}");
        }

        return events;
    }

    /// <summary>
    /// Builds a compact single-line or multi-event diff log entry without dashed separators.
    /// Empty levels return an empty string so BuildSession can compress them into ranges.
    /// </summary>
    public static string BuildLevelDiffLog(CharacterBuildState? previousState, CharacterBuildState currentState)
    {
        var events = BuildLevelDiffEvents(previousState, currentState);
        if (events.Count == 0)
            return string.Empty;

        if (events.Count == 1)
            return $"Уровень: {currentState.Level}: {events[0]}\n";

        var sb = new StringBuilder();
        sb.AppendLine($"Уровень: {currentState.Level}:");
        for (int i = 0; i < events.Count; i++)
            sb.AppendLine($"  {events[i]}");
        return sb.ToString();
    }
}
