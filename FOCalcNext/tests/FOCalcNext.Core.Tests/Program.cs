using System.Text.Json;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;
using FOCalcNext.Core.Persistence;

namespace FOCalcNext.Core.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static int Main()
    {
        Console.WriteLine("=== FOCalcNext.Core Regression Tests ===");

        // Scenario A: Character Creation & Traits
        Run("A1_Creation_Default_And_Validation", TestCreationDefaultAndValidation);
        Run("A2_Creation_Bruiser_SmallFrame_Toggle_Conserves_Points", TestBruiserSmallFrameConservesPoints);
        Run("A3_Creation_Traits_Max2_And_Tags_Max3", TestCreationTraitAndTagLimits);
        Run("A4_Creation_Stat_Boundaries_With_Trait", TestCreationStatBoundariesWithTrait);
        Run("A5_Trait_AntiCrit_Kamikaze_CritLock_And_SmallFrameNote", TestTraitAntiCritKamikazeCritLock);
        Run("A6_ParamModifiers_7Step_NetScale_And_SharedPerkFactors", TestParamModifiersColorStages);
        Run("A7_Perk78_Toughness_PoisonRad_With_FastMetabolism", TestToughnessPoisonRadWithFastMetabolism);

        // Scenario B: Skill Math & Raise/Lower Round-Trips
        Run("B1_Skill_Thresholds_Untagged_Cost_And_RoundTrip", TestUntaggedThresholdsRoundTrip);
        Run("B2_Skill_Thresholds_Tagged_Cost_And_RoundTrip", TestTaggedThresholdsRoundTrip);
        Run("B3_Skill_Tagged_Capped_299_To_300_Costs_3", TestTaggedCapped299To300);
        Run("B4_Skill_Perk_Bonus_Locked_In_MinValue", TestPerkSkillBonusLockedInMinValue);
        Run("B5_Screenshot2_AWTD_FirstAid_200_FreeSP_2_And_HP_441", TestScreenshot2ParityAndHp);

        // Scenario C: Extra Tag Perk (77 "Новый навык")
        Run("C1_ExtraTag_Perk77_Grants_4th_Tag_And_Bonus", TestExtraTagPerk77);
        Run("C2_ExtraTag_Prevents_Duplicate_And_Initial_Overlap", TestExtraTagValidation);

        // Scenario D: Books
        Run("D1_Books_Thresholds_Cap10_And_Bookworm15", TestBooksCapAndBookworm);
        Run("D2_Books_NoOp_At_Cap_Does_Not_Increment_Total", TestBooksNoOpAtCap);
        Run("D3_Books_Reset_Restores_PreBook_State", TestBooksReset);
        Run("D4_Books_Reset_And_ReRead_After_Manual_SP_Preserves_Full_Gain", TestBooksResetAndReReadAfterManualSp);

        // Scenario E: Perks
        Run("E1_Catalog_Integrity_86_Perks_And_16_Traits", TestCatalogIntegrity);
        Run("E2_Perk_Skill_Req_Not_Bypassed_At_Zero_Or_Negative", TestPerkSkillReqNotBypassed);
        Run("E3_Perk_Mutual_Exclusion_42_And_61", TestPerkMutualExclusion42And61);
        Run("E4_Perk_Karma_Requirement_29_Harmless", TestPerkKarmaRequirement29);
        Run("E5_Perk_MultiRank_Limit", TestPerkMultiRankLimit);
        Run("E6_Perk_44_HereAndNow_And_Rollback", TestPerk44HereAndNowAndRollback);
        Run("E7_Perk_62_Lifegiver_No_Double_Application", TestPerk62LifegiverNoDoubleApplication);
        Run("E8_Perk_Zero_MaxRanks_And_MaxTotalStat_Blocked", TestPerkZeroMaxRanksAndStatCap);

        // Scenario F: Chips & Quests
        Run("F1_All_18_Chips_Apply_Once_And_Remove_Symmetrically", TestAll18ChipsSymmetric);
        Run("F2_All_4_Quests_Apply_Once_And_Remove_Symmetrically", TestAll4QuestsSymmetric);
        Run("F3_Chip_And_Quest_SPECIAL_Update_Dependents", TestChipAndQuestSpecialUpdateDependents);
        Run("F4_ApplyAllChips_Idempotent", TestApplyAllChipsIdempotent);
        Run("F5_NCR_Quests_Mutual_Exclusion", TestNcrQuestsMutualExclusion);
        Run("F6_MultiChip_And_MultiQuest_Bulk_Operations", TestMultiChipAndMultiQuestBulk);
        Run("F7_RadioQuests_18_Limits_MutualExclusion_And_Recalc", TestRadioQuestsAndRecalculation);
        Run("F8_Quest_Requirements_Enforced_And_LivingAnatomy_Doctor140", TestQuestRequirementsAndLivingAnatomy);

        // Scenario G: Levels, Snapshots & Pending Perks
        Run("G1_Level_1_To_36_And_Rollback_Independence", TestLevel1To36AndRollbackIndependence);
        Run("G2_Pending_Perk_Points_Accumulate_Standard_And_Skilled", TestPendingPerkPointsAccumulation);
        Run("G3_Snapshots_DeepCloned_No_Shared_Mutation", TestSnapshotsDeepClonedNoSharedMutation);
        Run("G4_Level_Diff_Log_Reflects_Real_Changes", TestLevelDiffLogReflectsChanges);
        Run("G5_ResetProgression_And_LevelDown_Cleanly_Restore_All_State", TestResetProgressionAndLevelDown);

        // Scenario H: Serialization
        Run("H1_Json_RoundTrip_Full_Build_With_4_Tags", TestJsonRoundTripFullBuild);
        Run("H2_Json_Rejects_Corrupted_And_Incompatible_Payloads", TestJsonRejectsInvalidPayloads);
        Run("H3_Json_Rejects_Null_Elements_Without_Mutating_Session", TestJsonRejectsNullElements);
        Run("H4_Png_Codec_RoundTrip_And_Invalid_Image_Rejection", TestPngBuildCodecRoundTripAndRejection);
        Run("H5_BuildCode_RoundTrip_Bounds_Checksum_And_LegacyV0", TestBuildCodeCodec);
        Run("H6_UnarmedMeleeDamageBonus", TestUnarmedMeleeDamageBonus);
        Run("H7_GoodNatured_NegativeSkills_Zeroed_In_Progression", TestGoodNaturedNegativeSkillClamping);

        Console.WriteLine();
        Console.WriteLine($"Summary: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{message} (expected: {expected}, actual: {actual})");
    }

    private static BuildSession CreateValidSession(
        int[]? statAdjustments = null,
        TraitId[]? traits = null,
        SkillId[]? tags = null,
        int karma = 0)
    {
        var session = new BuildSession();
        var s = session.Player;

        if (traits != null)
            Assert(BuildOperations.SetTraits(s, traits), "Failed to set traits");

        if (statAdjustments != null)
        {
            // First apply decreases so we have plenty of free stat points.
            for (int i = 0; i < GameConstants.StatCount; i++)
            {
                for (int d = 0; d < -statAdjustments[i]; d++)
                    Assert(BuildOperations.ChangeBaseStat(s, (StatId)i, false), $"Failed to decrease {(StatId)i}");
            }
            for (int i = 0; i < GameConstants.StatCount; i++)
            {
                for (int u = 0; u < statAdjustments[i]; u++)
                    Assert(BuildOperations.ChangeBaseStat(s, (StatId)i, true), $"Failed to increase {(StatId)i}");
            }
        }
        else
        {
            // Spend the default 5 free points into Agility (+5 -> 10)
            for (int i = 0; i < 5; i++)
                Assert(BuildOperations.ChangeBaseStat(s, StatId.Agility, true), "Failed to spend default free stat point");
        }

        var chosenTags = tags ?? new[] { SkillId.SmallGuns, SkillId.EnergyWeapons, SkillId.Doctor };
        Assert(BuildOperations.SetInitialTaggedSkills(s, chosenTags, out var tagErr), tagErr ?? "Failed to set initial tags");
        s.Karma = karma;

        session.SaveCreationBaseline();
        Assert(session.EnterProgressionFromCreation(out var errors), $"Failed to enter progression: {string.Join("; ", errors)}");
        return session;
    }

    private static void ForceSkillTo(CharacterBuildState state, SkillId skillId, int targetValue)
    {
        state.FreeSkillPoints = 100000;
        var calc = BuildCalculator.Calculate(state);
        while (calc.EffectiveSkills[(int)skillId] < targetValue)
        {
            Assert(BuildOperations.RaiseSkill(state, skillId), $"Unable to raise {skillId} toward {targetValue}");
            calc = BuildCalculator.Calculate(state);
        }
        state.FreeSkillPoints = 0;
    }

    private static void MakeEligibleForAllQuests(CharacterBuildState state)
    {
        state.Level = Math.Max(state.Level, 30);
        state.BaseStats[(int)StatId.Strength] = Math.Max(state.BaseStats[(int)StatId.Strength], 6);
        state.BaseStats[(int)StatId.Intellect] = Math.Max(state.BaseStats[(int)StatId.Intellect], 6);
        if (BuildCalculator.Calculate(state).GetSkill(SkillId.Outdoorsman) < 100)
            ForceSkillTo(state, SkillId.Outdoorsman, 100);
        if (BuildCalculator.Calculate(state).GetSkill(SkillId.Speech) < 110)
            ForceSkillTo(state, SkillId.Speech, 110);
    }

    // --- Scenario A ---

    private static void TestCreationDefaultAndValidation()
    {
        var state = new CharacterBuildState();
        var invalid = BuildOperations.ValidateCreation(state);
        Assert(!invalid.IsValid, "Default state with unspent points and 0 tags must fail ValidateCreation");

        // Complete valid creation
        for (int i = 0; i < 5; i++)
            Assert(BuildOperations.ChangeBaseStat(state, StatId.Intellect, true), "Should increase INT");

        Assert(BuildOperations.SetInitialTaggedSkills(state, new[] { SkillId.SmallGuns, SkillId.Science, SkillId.Speech }, out _), "Set 3 tags");
        var valid = BuildOperations.ValidateCreation(state);
        Assert(valid.IsValid, $"Expected valid creation: {string.Join("; ", valid.Errors)}");

        // Separation between ValidateCreation (strictly 3 tags) and ValidateCompletedBuild (allows 4 with perk 77)
        state.ProgressionStarted = true;
        state.PendingPerkPoints = 1;
        state.Level = 12;
        Assert(BuildOperations.TrySelectPerk(state, GameConstants.PerkIdTag, SkillId.Doctor, out var err), err ?? "Apply tag perk");
        AssertEqual(3, state.InitialTaggedSkills.Count, "Initial 3 tags stay untouched");
        AssertEqual(4, state.GetTotalTaggedCount(), "Total tags become 4 with perk 77");
        Assert(BuildOperations.ValidateCompletedBuild(state).IsValid, "Completed build with perk 77 and 4 tags must be valid");
    }

    private static void TestBruiserSmallFrameConservesPoints()
    {
        var state = new CharacterBuildState();
        // Spend 3 points in STR (base 8, free 2) and 2 points in AGI (base 7, free 3 -> 0)
        for (int i = 0; i < 3; i++)
            Assert(BuildOperations.ChangeBaseStat(state, StatId.Strength, true), "Raise STR to 8");
        for (int i = 0; i < 2; i++)
            Assert(BuildOperations.ChangeBaseStat(state, StatId.Agility, true), "Raise AGI to 7");
        AssertEqual(0, state.FreeStatPoints, "All points spent before traits");

        // Add Bruiser (+3 STR) -> base STR clamps 8->7, refund 1 point
        Assert(BuildOperations.ToggleTrait(state, TraitId.Bruiser, out _), "Add Bruiser");
        AssertEqual(7, state.BaseStats[(int)StatId.Strength], "Bruiser should clamp base STR to 7");
        AssertEqual(1, state.FreeStatPoints, "Bruiser should refund 1 excess point");
        AssertEqual(10, BuildCalculator.Calculate(state).GetCreationStat(StatId.Strength), "Effective creation STR should be 10");

        // Add SmallFrame (+2 AGI): base 7 + 2 = 9 <= 10 (no clamp)
        Assert(BuildOperations.ToggleTrait(state, TraitId.SmallFrame, out _), "Add SmallFrame");
        AssertEqual(7, state.BaseStats[(int)StatId.Agility], "SmallFrame base AGI stays 7");
        AssertEqual(9, BuildCalculator.Calculate(state).GetCreationStat(StatId.Agility), "Effective creation AGI should be 9");
        AssertEqual(1, state.FreeStatPoints, "Free points unchanged");

        // Remove Bruiser -> base STR stays 7, free points stays 1, total conservation = (7-5)+(7-5)+1 = 5
        Assert(BuildOperations.ToggleTrait(state, TraitId.Bruiser, out _), "Remove Bruiser");
        AssertEqual(7, state.BaseStats[(int)StatId.Strength], "STR base preserved after removing Bruiser");
        AssertEqual(1, state.FreeStatPoints, "Free points preserved after removing Bruiser");

        // Swap to Skilled
        Assert(BuildOperations.ToggleTrait(state, TraitId.Skilled, out _), "Add Skilled");
        AssertEqual(2, state.SelectedTraits.Count, "Should have SmallFrame + Skilled");
        int spent = state.BaseStats.Sum(v => v - GameConstants.StartingStatValue);
        AssertEqual(GameConstants.StartingFreeStatPoints, spent + state.FreeStatPoints, "Total stat points must always be conserved");
    }

    private static void TestCreationTraitAndTagLimits()
    {
        var state = new CharacterBuildState();
        Assert(BuildOperations.ToggleTrait(state, TraitId.Finesse, out _), "Trait 1");
        Assert(BuildOperations.ToggleTrait(state, TraitId.Kamikaze, out _), "Trait 2");
        Assert(!BuildOperations.ToggleTrait(state, TraitId.HeavyHanded, out _), "Trait 3 must be rejected");
        AssertEqual(2, state.SelectedTraits.Count, "Still 2 traits");

        Assert(!BuildOperations.SetInitialTaggedSkills(state, new[] { SkillId.SmallGuns, SkillId.BigGuns, SkillId.EnergyWeapons, SkillId.Unarmed }, out _), "4 initial tags must be rejected");
        AssertEqual(0, state.InitialTaggedSkills.Count, "Initial tags unchanged after rejection");
    }

    private static void TestCreationStatBoundariesWithTrait()
    {
        var state = new CharacterBuildState();
        Assert(BuildOperations.SetTraits(state, new[] { TraitId.Bruiser, TraitId.SmallFrame }), "Set Bruiser + SmallFrame");
        while (BuildOperations.ChangeBaseStat(state, StatId.Strength, false)) { }
        while (BuildOperations.ChangeBaseStat(state, StatId.Agility, false)) { }

        AssertEqual(1, state.BaseStats[(int)StatId.Strength], "Base STR min is 1");
        AssertEqual(4, BuildCalculator.Calculate(state).GetCreationStat(StatId.Strength), "Bruiser min effective STR is 4");
        AssertEqual(1, state.BaseStats[(int)StatId.Agility], "Base AGI min is 1");
        AssertEqual(3, BuildCalculator.Calculate(state).GetCreationStat(StatId.Agility), "SmallFrame min effective AGI is 3");
    }

    // --- Scenario B ---

    private static void TestUntaggedThresholdsRoundTrip()
    {
        var state = new CharacterBuildState();
        var skill = SkillId.Lockpick; // untagged
        int[] expectedStepCosts =
        {
            // (from, expectedCostToFromPlus1)
        };
        _ = expectedStepCosts;

        ForceSkillTo(state, skill, 99);
        var thresholds = new (int From, int Cost)[]
        {
            (99, 1),
            (100, 1),
            (101, 2),
            (124, 2),
            (125, 2),
            (126, 3),
            (149, 3),
            (150, 3),
            (151, 4),
            (174, 4),
            (175, 4),
            (176, 5),
            (199, 5),
            (200, 5),
            (201, 6),
            (298, 6),
            (299, 6)
        };

        foreach (var (fromVal, expectedCost) in thresholds)
        {
            var actual = SkillMath.ComputeManualRaise(fromVal, isTagged: false);
            AssertEqual(fromVal + 1, actual.NewValue, $"Untagged raise target from {fromVal}");
            AssertEqual(expectedCost, actual.Cost, $"Untagged raise cost from {fromVal}");
        }

        // Exact round-trip from 99 -> 300 -> 99
        state.FreeSkillPoints = 10000;
        int startSp = state.FreeSkillPoints;
        int startVal = BuildCalculator.Calculate(state).GetSkill(skill);
        AssertEqual(99, startVal, "Start at 99");
        while (BuildOperations.RaiseSkill(state, skill)) { }
        AssertEqual(300, BuildCalculator.Calculate(state).GetSkill(skill), "Reached cap 300");

        int spent = startSp - state.FreeSkillPoints;
        int expectedSpent = 0;
        for (int v = 99; v < 300; v++)
            expectedSpent += SkillMath.GetBracketClickCost(v);
        AssertEqual(expectedSpent, spent, "Exact AWTD bracket curve cost 99->300");

        while (BuildOperations.LowerSkill(state, skill, 99)) { }
        AssertEqual(99, BuildCalculator.Calculate(state).GetSkill(skill), "Returned to 99");
        AssertEqual(startSp, state.FreeSkillPoints, "Zero SP lost or duplicated on untagged round-trip");
    }

    private static void TestTaggedThresholdsRoundTrip()
    {
        var state = new CharacterBuildState();
        var skill = SkillId.SmallGuns;
        BuildOperations.SetInitialTaggedSkills(state, new[] { skill, SkillId.EnergyWeapons, SkillId.Doctor }, out _);

        int startVal = BuildCalculator.Calculate(state).GetSkill(skill);
        state.FreeSkillPoints = 10000;
        int startSp = state.FreeSkillPoints;

        while (BuildOperations.RaiseSkill(state, skill)) { }
        AssertEqual(300, BuildCalculator.Calculate(state).GetSkill(skill), "Tagged skill reached 300");
        Assert(state.FreeSkillPoints < startSp, "SP decreased");

        while (BuildOperations.LowerSkill(state, skill, startVal)) { }
        AssertEqual(startVal, BuildCalculator.Calculate(state).GetSkill(skill), "Tagged skill returned to start");
        AssertEqual(startSp, state.FreeSkillPoints, "Zero SP lost or duplicated on tagged round-trip");
    }

    private static void TestTaggedCapped299To300()
    {
        var (newVal, cost) = SkillMath.ComputeManualRaise(299, isTagged: true);
        AssertEqual(300, newVal, "Capped tagged 299->300 target must be 300");
        AssertEqual(3, cost, "Capped tagged 299->300 cost must be 3 (not 6)");

        var state = new CharacterBuildState();
        BuildOperations.SetInitialTaggedSkills(state, new[] { SkillId.Barter, SkillId.Science, SkillId.Speech }, out _);
        // Force to even value 298 using manual SP (tagged Barter starts at 40)
        ForceSkillTo(state, SkillId.Barter, 298);
        AssertEqual(298, BuildCalculator.Calculate(state).GetSkill(SkillId.Barter), "At 298");
        int gain = BuildOperations.ReadBookForSkill(state, SkillId.Barter);
        Assert(gain > 0, "Book gain at 298 should be positive");

        // Now test 299 -> 300 using an explicit tagged step check with FreeSkillPoints = 3
        var state2 = new CharacterBuildState();
        BuildOperations.SetInitialTaggedSkills(state2, new[] { SkillId.Barter, SkillId.Science, SkillId.Speech }, out _);
        // Base Barter with CHA=5 is 20 + tag 20 = 40 (even). Read a book at 298? For tagged Barter we just adjust base CHA to 4 -> 16+20=36 (even); need odd base: SmallGuns with AGI=5 is 5+20+20 = 45 (odd!)
        var stateOdd = new CharacterBuildState();
        BuildOperations.SetInitialTaggedSkills(stateOdd, new[] { SkillId.SmallGuns, SkillId.Science, SkillId.Speech }, out _);
        ForceSkillTo(stateOdd, SkillId.SmallGuns, 299);
        AssertEqual(299, BuildCalculator.Calculate(stateOdd).GetSkill(SkillId.SmallGuns), "Odd tagged skill reaches 299");
        stateOdd.FreeSkillPoints = 3;
        Assert(BuildOperations.RaiseSkill(stateOdd, SkillId.SmallGuns), "Raising tagged 299->300 with 3 SP must succeed");
        AssertEqual(300, BuildCalculator.Calculate(stateOdd).GetSkill(SkillId.SmallGuns), "Skill is now 300");
        AssertEqual(0, stateOdd.FreeSkillPoints, "Cost was exactly 3 SP");
        Assert(BuildOperations.LowerSkill(stateOdd, SkillId.SmallGuns), "Lower back from 300->299");
        AssertEqual(299, BuildCalculator.Calculate(stateOdd).GetSkill(SkillId.SmallGuns), "Back at 299");
        AssertEqual(3, stateOdd.FreeSkillPoints, "Refunded exactly 3 SP");
    }

    private static void TestPerkSkillBonusLockedInMinValue()
    {
        // Find a perk with non-zero SkillPointBonuses
        var perk = PerkCatalog.All.First(p => p.SkillPointBonuses.Any(b => b > 0) && p.MaxRanks > 0 && p.MinLevel <= 36);
        int skIdx = Array.FindIndex(perk.SkillPointBonuses, b => b > 0);
        var skillId = (SkillId)skIdx;

        var session = CreateValidSession();
        // Level up to meet MinLevel
        while (session.Player.Level < perk.MinLevel)
            session.LevelUp();
        // Satisfy any required stats/skills for test via direct state setup
        session.Player.PendingPerkPoints = 1;
        session.Player.Karma = Math.Max(session.Player.Karma, perk.RequiredKarma);
        for (int s = 0; s < GameConstants.StatCount; s++)
            session.Player.BaseStats[s] = Math.Max(session.Player.BaseStats[s], perk.RequiredStats[s]);
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            if (perk.RequiredSkills[sk] > 0)
                ForceSkillTo(session.Player, (SkillId)sk, perk.RequiredSkills[sk]);
        }

        int beforeVal = session.Computed.GetSkill(skillId);
        int beforeMin = session.Computed.GetSkillMin(skillId);
        Assert(BuildOperations.TrySelectPerk(session.Player, perk.Id, null, out var err), err ?? $"Select perk {perk.Id}");

        int afterVal = session.Computed.GetSkill(skillId);
        int afterMin = session.Computed.GetSkillMin(skillId);
        Assert(afterVal > beforeVal, "Perk should raise skill value");
        AssertEqual(beforeMin + (afterVal - beforeVal), afterMin, "Perk skill bonus must be locked into SkillMinValues");
    }

    private static void TestScreenshot2ParityAndHp()
    {
        // Exact Screenshot #2 build: STR=3, PER=7, END=10, CHA=1, INT=6, AGI=7, LCK=6
        // Traits: FastShot + BloodyMess; Tags: BigGuns, FirstAid, Doctor; Level 36; 180 books
        var session = CreateValidSession(
            statAdjustments: new[] { -2, +2, +5, -4, +1, +2, +1 },
            traits: new[] { TraitId.FastShot, TraitId.BloodyMess },
            tags: new[] { SkillId.BigGuns, SkillId.FirstAid, SkillId.Doctor });

        for (int lvl = 1; lvl < GameConstants.MaxLevel; lvl++)
            Assert(session.LevelUp(), $"LevelUp from {lvl}");

        AssertEqual(36, session.Player.Level, "At level 36");
        AssertEqual(595, session.Player.FreeSkillPoints, "35 level-ups * 17 SP = 595 SP");
        AssertEqual(441, session.Computed.GetParam(ParamId.MaxHp), "Correct alternating HP sum = 441 (автд froze 12 -> 458)");
        AssertEqual(11, session.Computed.GetParam(ParamId.HpPerLevel), "At even level 36 with odd STR=3, HpPerLevel=11");

        BuildOperations.ReadAllBooks(session.Player);
        AssertEqual(180, session.Player.TotalBooksRead, "18 skills * 10 books = 180");
        AssertEqual(126, session.Computed.GetSkill(SkillId.BigGuns), "BigGuns after 10 books");
        AssertEqual(130, session.Computed.GetSkill(SkillId.FirstAid), "FirstAid after 10 books");
        AssertEqual(128, session.Computed.GetSkill(SkillId.Doctor), "Doctor after 10 books");

        // Doctor 128 -> 140 (6 tagged clicks = 18 SP), then Perk 63 (Анатомия жизни, +60 raw -> 172%)
        for (int i = 0; i < 6; i++)
            Assert(BuildOperations.RaiseSkill(session.Player, SkillId.Doctor), $"Raise Doctor click {i + 1}");
        AssertEqual(140, session.Computed.GetSkill(SkillId.Doctor), "Doctor raised to 140");

        session.Player.PendingPerkPoints = 1;
        Assert(BuildOperations.TrySelectPerk(session.Player, 63, null, out var perkErr), perkErr ?? "Select Perk 63");
        AssertEqual(172, session.Computed.GetSkill(SkillId.Doctor), "Doctor boosted to 172% by Perk 63");

        // BigGuns 126 -> 296 (85 tagged clicks = 434 SP)
        while (session.Computed.GetSkill(SkillId.BigGuns) < 296)
            Assert(BuildOperations.RaiseSkill(session.Player, SkillId.BigGuns), "Raise BigGuns toward 296");
        AssertEqual(296, session.Computed.GetSkill(SkillId.BigGuns), "BigGuns at 296%");

        // FirstAid 130 -> 200 (35 tagged clicks = 141 SP)
        while (session.Computed.GetSkill(SkillId.FirstAid) < 200)
            Assert(BuildOperations.RaiseSkill(session.Player, SkillId.FirstAid), "Raise FirstAid toward 200");
        AssertEqual(200, session.Computed.GetSkill(SkillId.FirstAid), "Санитар MUST reach 200% (matching автд)");
        AssertEqual(2, session.Player.FreeSkillPoints, "Exact remaining SP = 595 - 593 = 2");
    }

    // --- Scenario C ---

    private static void TestExtraTagPerk77()
    {
        var session = CreateValidSession(tags: new[] { SkillId.SmallGuns, SkillId.EnergyWeapons, SkillId.Doctor });
        // Reach level 12 (typical Tag perk level)
        while (session.Player.Level < 12)
            session.LevelUp();

        int scienceBefore = session.Computed.GetSkill(SkillId.Science);
        int scienceMinBefore = session.Computed.GetSkillMin(SkillId.Science);
        Assert(!session.Computed.IsSkillTagged[(int)SkillId.Science], "Science initially untagged");

        var tagPerk = PerkCatalog.GetById(GameConstants.PerkIdTag);
        session.Player.PendingPerkPoints = 1;
        if (session.Player.Level < tagPerk.MinLevel)
        {
            while (session.Player.Level < tagPerk.MinLevel)
                session.LevelUp();
        }

        Assert(session.TrySelectPerk(GameConstants.PerkIdTag, SkillId.Science, out var err), err ?? "Select perk 77");
        AssertEqual(3, session.Player.InitialTaggedSkills.Count, "Initial 3 tags unchanged");
        AssertEqual(SkillId.Science, session.Player.ExtraTaggedSkill, "4th tag stored in ExtraTaggedSkill");
        Assert(session.Computed.IsSkillTagged[(int)SkillId.Science], "Science is now tagged");
        AssertEqual(scienceBefore + GameConstants.TagSkillBonus, session.Computed.GetSkill(SkillId.Science), "Science got +20 bonus");
        AssertEqual(scienceMinBefore + GameConstants.TagSkillBonus, session.Computed.GetSkillMin(SkillId.Science), "Science MinValue got +20 bonus");

        // Verify further raises use tagged math (+2 per click)
        int valBeforeRaise = session.Computed.GetSkill(SkillId.Science);
        session.Player.FreeSkillPoints = 100;
        Assert(BuildOperations.RaiseSkill(session.Player, SkillId.Science), "Raise newly tagged Science");
        AssertEqual(valBeforeRaise + 2, session.Computed.GetSkill(SkillId.Science), "Newly tagged skill rises by +2");

        Assert(BuildOperations.ValidateCompletedBuild(session.Player).IsValid, "Build with 4 tags via perk 77 must validate");
    }

    private static void TestExtraTagValidation()
    {
        var session = CreateValidSession(tags: new[] { SkillId.SmallGuns, SkillId.EnergyWeapons, SkillId.Doctor });
        var tagPerk = PerkCatalog.GetById(GameConstants.PerkIdTag);
        while (session.Player.Level < tagPerk.MinLevel)
            session.LevelUp();
        session.Player.PendingPerkPoints = 2;

        // Overlap with initial tag must fail without consuming perk point
        Assert(!BuildOperations.TrySelectPerk(session.Player, GameConstants.PerkIdTag, SkillId.SmallGuns, out _), "Cannot tag already-tagged skill");
        AssertEqual(2, session.Player.PendingPerkPoints, "Perk point not consumed on failure");

        // Succeed with valid 4th skill
        Assert(BuildOperations.TrySelectPerk(session.Player, GameConstants.PerkIdTag, SkillId.Repair, out var err), err ?? "Apply Repair as 4th tag");
        // Second time must fail
        Assert(!BuildOperations.TrySelectPerk(session.Player, GameConstants.PerkIdTag, SkillId.Science, out _), "Cannot select extra tag twice");
    }

    // --- Scenario D ---

    private static void TestBooksCapAndBookworm()
    {
        var state = new CharacterBuildState();
        // Untagged SmallGuns starts at 25 -> read 10 books max
        int readCount = 0;
        while (BuildOperations.ReadBookForSkill(state, SkillId.SmallGuns) > 0)
            readCount++;

        AssertEqual(GameConstants.DefaultBooksPerSkill, readCount, "Default cap is 10 books per skill");
        AssertEqual(GameConstants.DefaultBooksPerSkill, state.BooksReadBySkill[(int)SkillId.SmallGuns], "BooksReadBySkill == 10");
        AssertEqual(GameConstants.DefaultBooksPerSkill, state.TotalBooksRead, "TotalBooksRead == 10");

        // Add Bookworm (82) -> requires INT >= 6, cap increases to 15
        state.BaseStats[(int)StatId.Intellect] = Math.Max(state.BaseStats[(int)StatId.Intellect], 6);
        state.Level = PerkCatalog.GetById(GameConstants.PerkIdBookworm).MinLevel;
        state.PendingPerkPoints = 1;
        Assert(BuildOperations.TrySelectPerk(state, GameConstants.PerkIdBookworm, null, out var err), err ?? "Take Bookworm");

        int extraReads = 0;
        while (BuildOperations.ReadBookForSkill(state, SkillId.SmallGuns) > 0)
            extraReads++;

        AssertEqual(GameConstants.BookwormBooksPerSkill - GameConstants.DefaultBooksPerSkill, extraReads, "Bookworm allows 5 more books");
        AssertEqual(GameConstants.BookwormBooksPerSkill, state.BooksReadBySkill[(int)SkillId.SmallGuns], "BooksReadBySkill == 15");
    }

    private static void TestBooksNoOpAtCap()
    {
        var state = new CharacterBuildState();
        ForceSkillTo(state, SkillId.Science, 300);
        int gain = BuildOperations.ReadBookForSkill(state, SkillId.Science);
        AssertEqual(0, gain, "No gain at skill cap 300");
        AssertEqual(0, state.BooksReadBySkill[(int)SkillId.Science], "BooksReadBySkill unchanged on no-op");
        AssertEqual(0, state.TotalBooksRead, "TotalBooksRead unchanged on no-op");
    }

    private static void TestBooksReset()
    {
        var state = new CharacterBuildState();
        int before = BuildCalculator.Calculate(state).GetSkill(SkillId.FirstAid);
        Assert(BuildOperations.ReadBookForSkill(state, SkillId.FirstAid) > 0, "Read FirstAid book");
        Assert(BuildOperations.ReadBookForSkill(state, SkillId.Repair) > 0, "Read Repair book");
        Assert(state.TotalBooksRead == 2, "TotalBooksRead == 2");

        BuildOperations.ResetBooks(state);
        AssertEqual(0, state.TotalBooksRead, "TotalBooksRead reset to 0");
        AssertEqual(before, BuildCalculator.Calculate(state).GetSkill(SkillId.FirstAid), "FirstAid restored to pre-book value");
    }

    // --- Scenario E ---

    private static void TestCatalogIntegrity()
    {
        PerkCatalog.ValidateCatalog();
        AssertEqual(86, PerkCatalog.All.Count, "Must preserve all 86 perks");
        AssertEqual(16, GameCatalog.Traits.Count, "Must preserve all 16 traits");
        AssertEqual(18, GameCatalog.Skills.Count, "Must preserve all 18 skills");
        AssertEqual(18, GameCatalog.Chips.Count, "Must preserve all 18 chips");
        AssertEqual(15, GameCatalog.Quests.Count, "Must include all 15 quests");
        AssertEqual(18, GameCatalog.RadioQuests.Count, "Must include 18 radio quest limit options");
        var groups = GameCatalog.RadioQuests.Where(r => !string.IsNullOrEmpty(r.ExclusionGroup)).Select(r => r.ExclusionGroup!).Distinct().Count();
        int independent = GameCatalog.RadioQuests.Count(r => string.IsNullOrEmpty(r.ExclusionGroup));
        AssertEqual(11, independent + groups, "Must have 11 total radio quest bonus slots");
        AssertEqual(18, GameCatalog.BookSkillOrder.Count, "BookSkillOrder must have 18 slots");

        // Ensure renamed Speech skill and Russian chip/quest names
        AssertEqual("Красноречие", GameCatalog.GetSkill(SkillId.Speech).Name, "Speech must be named Красноречие");
        AssertEqual("+1 Обаяние", GameCatalog.GetChip(ChipId.Charisma).Name, "Charisma chip must be translated to Russian");
        AssertEqual("+1 ВС Квест НКР", GameCatalog.GetQuest(QuestId.Perception).Name, "Perception quest name");
        AssertEqual("+1 ВН Квест НКР", GameCatalog.GetQuest(QuestId.Endurance).Name, "Endurance quest name");
        AssertEqual("+1 ОД", GameCatalog.GetQuest(QuestId.ActionPoints).Name, "AP quest name");
        AssertEqual("+50 ХП", GameCatalog.GetQuest(QuestId.BrotherhoodMaxHp).Name, "HP quest name");
    }

    private static void TestPerkSkillReqNotBypassed()
    {
        // GoodNatured lowers combat skills by -20. With AGI=1, Throwing = 4 * 1 - 20 = -16 (negative!).
        var state = new CharacterBuildState();
        BuildOperations.SetTraits(state, new[] { TraitId.GoodNatured });
        while (BuildOperations.ChangeBaseStat(state, StatId.Agility, false)) { }
        int throwing = BuildCalculator.Calculate(state).GetSkill(SkillId.Throwing);
        Assert(throwing < 0, $"Expected negative Throwing with GoodNatured + AGI=1, got {throwing}");

        var skillPerk = PerkCatalog.All.First(p => p.RequiredSkills[(int)SkillId.Throwing] > 0 && p.MaxRanks > 0 && p.MinLevel <= 36);
        state.Level = skillPerk.MinLevel;
        state.PendingPerkPoints = 1;
        var avail = BuildOperations.CheckPerkAvailability(state, skillPerk.Id);
        Assert(!avail.IsAvailable, $"Perk {skillPerk.Id} requiring Throwing must NOT be available when Throwing={throwing}");
        Assert(avail.Reasons.Any(r => r.Contains("Метательное")), "Availability reasons must mention Throwing skill requirement");
    }

    private static void TestPerkMutualExclusion42And61()
    {
        var p42 = PerkCatalog.GetById(GameConstants.PerkIdDodger);
        var p61 = PerkCatalog.GetById(GameConstants.PerkIdCombatDodger);

        var state = new CharacterBuildState();
        state.Level = Math.Max(p42.MinLevel, p61.MinLevel);
        state.PendingPerkPoints = 2;
        for (int s = 0; s < GameConstants.StatCount; s++)
            state.BaseStats[s] = 10;
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            int req = Math.Max(p42.RequiredSkills[sk], p61.RequiredSkills[sk]);
            if (req > 0)
                ForceSkillTo(state, (SkillId)sk, req);
        }

        Assert(BuildOperations.TrySelectPerk(state, GameConstants.PerkIdDodger, null, out var err), err ?? "Take Dodger (42)");
        var avail61 = BuildOperations.CheckPerkAvailability(state, GameConstants.PerkIdCombatDodger);
        Assert(!avail61.IsAvailable, "Combat Dodger (61) must be blocked when Dodger (42) is taken");

        // Reverse direction
        var state2 = new CharacterBuildState();
        state2.Level = Math.Max(p42.MinLevel, p61.MinLevel);
        state2.PendingPerkPoints = 2;
        for (int s = 0; s < GameConstants.StatCount; s++)
            state2.BaseStats[s] = 10;
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            int req = Math.Max(p42.RequiredSkills[sk], p61.RequiredSkills[sk]);
            if (req > 0)
                ForceSkillTo(state2, (SkillId)sk, req);
        }

        Assert(BuildOperations.TrySelectPerk(state2, GameConstants.PerkIdCombatDodger, null, out err), err ?? "Take Combat Dodger (61)");
        var avail42 = BuildOperations.CheckPerkAvailability(state2, GameConstants.PerkIdDodger);
        Assert(!avail42.IsAvailable, "Dodger (42) must be blocked when Combat Dodger (61) is taken");
    }

    private static void TestPerkKarmaRequirement29()
    {
        var p29 = PerkCatalog.GetById(GameConstants.PerkIdHarmless);
        var state = new CharacterBuildState { Level = Math.Max(p29.MinLevel, 3), PendingPerkPoints = 1, Karma = 49 };
        for (int s = 0; s < GameConstants.StatCount; s++)
            state.BaseStats[s] = Math.Max(state.BaseStats[s], p29.RequiredStats[s]);
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            if (p29.RequiredSkills[sk] > 0)
                ForceSkillTo(state, (SkillId)sk, p29.RequiredSkills[sk]);
        }

        // Karma is no longer edited or used to block perks in UI; perk 29 stays selectable
        // and carries RequiredKarma == 50 so the dialog displays it in bold in the description.
        AssertEqual(50, p29.RequiredKarma, "Harmless (29) keeps RequiredKarma == 50 metadata");
        Assert(BuildOperations.CheckPerkAvailability(state, GameConstants.PerkIdHarmless).IsAvailable, "Harmless (29) must remain selectable without karma input");
    }

    private static void TestPerkMultiRankLimit()
    {
        var multi = PerkCatalog.All.First(p => p.MaxRanks >= 2 && p.MinLevel <= 36 && !p.IsHereAndNow && !p.IsExtraTag && p.StatBonuses.All(b => b == 0));
        var state = new CharacterBuildState { Level = 36, PendingPerkPoints = multi.MaxRanks + 1, Karma = Math.Max(0, multi.RequiredKarma) };
        for (int s = 0; s < GameConstants.StatCount; s++)
            state.BaseStats[s] = Math.Max(state.BaseStats[s], multi.RequiredStats[s]);
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            if (multi.RequiredSkills[sk] > 0)
                ForceSkillTo(state, (SkillId)sk, multi.RequiredSkills[sk]);
        }

        for (int r = 0; r < multi.MaxRanks; r++)
            Assert(BuildOperations.TrySelectPerk(state, multi.Id, null, out var err), err ?? $"Rank {r + 1} failed");

        Assert(!BuildOperations.CheckPerkAvailability(state, multi.Id).IsAvailable, "Must block rank beyond MaxRanks");
    }

    private static void TestPerk44HereAndNowAndRollback()
    {
        var session = CreateValidSession();
        while (session.Player.Level < 9)
            session.LevelUp();
        AssertEqual(9, session.Player.Level, "At level 9");
        int pendingBefore = session.Player.PendingPerkPoints;
        Assert(pendingBefore >= 1, "Should have perk point at level 9");

        Assert(session.TrySelectPerk(GameConstants.PerkIdHereAndNow, null, out var err), err ?? "Take Here and Now (44)");
        AssertEqual(10, session.Player.Level, "Here and Now immediately levels to 10");
        AssertEqual(pendingBefore - 1, session.Player.PendingPerkPoints, "Consumed 1 perk point");
        Assert(session.Player.HasPerk(GameConstants.PerkIdHereAndNow), "Perk 44 recorded");

        // Rollback from level 10 -> must restore level 9 WITHOUT perk 44 and WITH original pending perk points!
        Assert(session.LevelDown(), "Rollback from 10 to 9");
        AssertEqual(9, session.Player.Level, "Back at level 9");
        AssertEqual(pendingBefore, session.Player.PendingPerkPoints, "Unspent perk point restored on rollback");
        Assert(!session.Player.HasPerk(GameConstants.PerkIdHereAndNow), "Perk 44 cleanly removed on rollback");
    }

    private static void TestPerk62LifegiverNoDoubleApplication()
    {
        var session = CreateValidSession();
        var lifegiver = PerkCatalog.GetById(GameConstants.PerkIdLifegiver);
        var gainEnd = PerkCatalog.All.First(p => p.StatBonuses[(int)StatId.Endurance] > 0 && p.MaxRanks > 0);

        while (session.Player.Level < Math.Max(lifegiver.MinLevel, gainEnd.MinLevel))
            session.LevelUp();

        int hpBeforeLifegiver = session.Computed.GetParam(ParamId.MaxHp);
        session.Player.PendingPerkPoints = 2;
        Assert(session.TrySelectPerk(GameConstants.PerkIdLifegiver, null, out var err), err ?? "Take Lifegiver (62)");
        int hpAfterLifegiver = session.Computed.GetParam(ParamId.MaxHp);
        AssertEqual(hpBeforeLifegiver + lifegiver.ParamBonuses[(int)ParamId.MaxHp], hpAfterLifegiver, "Lifegiver adds exact ParamBonus once");

        // Now take +1 END perk: MaxHp should increase by exactly +2 (END * 2), NOT re-apply Lifegiver's +48!
        int endGain = gainEnd.StatBonuses[(int)StatId.Endurance];
        Assert(session.TrySelectPerk(gainEnd.Id, null, out err), err ?? "Take +END perk");
        int hpAfterGainEnd = session.Computed.GetParam(ParamId.MaxHp);
        AssertEqual(hpAfterLifegiver + endGain * 2, hpAfterGainEnd, "Lifegiver must NOT be double-applied after SPECIAL perk");
    }

    private static void TestPerkZeroMaxRanksAndStatCap()
    {
        var zeroPerk = PerkCatalog.All.First(p => p.MaxRanks == 0);
        var state = new CharacterBuildState { Level = 36, PendingPerkPoints = 1 };
        Assert(!BuildOperations.CheckPerkAvailability(state, zeroPerk.Id).IsAvailable, "0-rank perk must be unavailable");

        // Stat cap 15 blocks Gain Strength (54) with explicit max-stat reason
        state.BaseStats[(int)StatId.Strength] = 10;
        BuildOperations.ApplyChip(state, ChipId.Strength);
        // Push effective STR to 15 via existing stat bonuses so CheckPerkAvailability exercises the cap check
        for (int i = 0; i < 4; i++)
            state.SelectedPerks.Add(new SelectedPerkEntry(GameConstants.PerkIdGainStrength, 12));
        AssertEqual(15, BuildCalculator.Calculate(state).GetStat(StatId.Strength), "STR at cap 15");
        var gainStrAvail = BuildOperations.CheckPerkAvailability(state, GameConstants.PerkIdGainStrength);
        Assert(!gainStrAvail.IsAvailable, "Gain STR must be blocked at STR 15");
        Assert(gainStrAvail.Reasons.Any(r => r.Contains("максимума (15)")), "Expected explicit stat cap 15 reason");
    }

    // --- Scenario F ---

    private static void TestAll18ChipsSymmetric()
    {
        foreach (var chip in GameCatalog.Chips)
        {
            var state = new CharacterBuildState();
            var before = BuildCalculator.Calculate(state);
            Assert(BuildOperations.ApplyChip(state, chip.Id), $"Apply chip {chip.Id}");
            Assert(!BuildOperations.ApplyChip(state, chip.Id), $"Duplicate chip {chip.Id} must be rejected");

            var afterApply = BuildCalculator.Calculate(state);
            if (chip.TargetStat.HasValue)
                AssertEqual(before.GetStat(chip.TargetStat.Value) + chip.Amount, afterApply.GetStat(chip.TargetStat.Value), $"Chip {chip.Id} stat delta");
            if (chip.TargetParam.HasValue)
                AssertEqual(before.GetParam(chip.TargetParam.Value) + chip.Amount, afterApply.GetParam(chip.TargetParam.Value), $"Chip {chip.Id} param delta");

            Assert(BuildOperations.RemoveChip(state, chip.Id), $"Remove chip {chip.Id}");
            var afterRemove = BuildCalculator.Calculate(state);
            if (chip.TargetStat.HasValue)
                AssertEqual(before.GetStat(chip.TargetStat.Value), afterRemove.GetStat(chip.TargetStat.Value), $"Chip {chip.Id} stat reverted");
            if (chip.TargetParam.HasValue)
                AssertEqual(before.GetParam(chip.TargetParam.Value), afterRemove.GetParam(chip.TargetParam.Value), $"Chip {chip.Id} param reverted");
        }
    }

    private static void TestAll4QuestsSymmetric()
    {
        foreach (var quest in GameCatalog.Quests)
        {
            var state = new CharacterBuildState();
            if (quest.Id == QuestId.LambadaMedicine)
            {
                state.Level = 2;
                state.BaseStats[(int)StatId.Strength] = 6;
                state.BaseStats[(int)StatId.Intellect] = 3;
            }
            else if (quest.Id is QuestId.NoobFruitHp or QuestId.NoobFarmerRepair or QuestId.NoobBenderRepair)
            {
                state.Level = 2;
                if (quest.Id == QuestId.NoobFarmerRepair)
                    ForceSkillTo(state, SkillId.Repair, 40);
                if (quest.Id == QuestId.NoobBenderRepair)
                    ForceSkillTo(state, SkillId.Speech, 30);
            }
            else
            {
                MakeEligibleForAllQuests(state);
                if (quest.RequiredQuestIds != null)
                {
                    foreach (var reqId in quest.RequiredQuestIds)
                        Assert(BuildOperations.ApplyQuest(state, reqId), $"Apply prerequisite {reqId} for {quest.Id}");
                }
            }

            var before = BuildCalculator.Calculate(state);
            Assert(BuildOperations.ApplyQuest(state, quest.Id), $"Apply quest {quest.Id}");
            Assert(!BuildOperations.ApplyQuest(state, quest.Id), $"Duplicate quest {quest.Id} must be rejected");

            var afterApply = BuildCalculator.Calculate(state);
            if (quest.TargetStat.HasValue)
                AssertEqual(before.GetStat(quest.TargetStat.Value) + quest.Amount, afterApply.GetStat(quest.TargetStat.Value), $"Quest {quest.Id} stat delta");
            if (quest.TargetParam.HasValue)
                AssertEqual(before.GetParam(quest.TargetParam.Value) + quest.Amount, afterApply.GetParam(quest.TargetParam.Value), $"Quest {quest.Id} param delta");
            if (quest.SkillBonuses != null)
            {
                foreach (var bonus in quest.SkillBonuses)
                    AssertEqual(before.GetSkill(bonus.Skill) + bonus.Amount, afterApply.GetSkill(bonus.Skill), $"Quest {quest.Id} skill {bonus.Skill} delta");
            }

            Assert(BuildOperations.RemoveQuest(state, quest.Id), $"Remove quest {quest.Id}");
            var afterRemove = BuildCalculator.Calculate(state);
            if (quest.TargetStat.HasValue)
                AssertEqual(before.GetStat(quest.TargetStat.Value), afterRemove.GetStat(quest.TargetStat.Value), $"Quest {quest.Id} stat reverted");
            if (quest.TargetParam.HasValue)
                AssertEqual(before.GetParam(quest.TargetParam.Value), afterRemove.GetParam(quest.TargetParam.Value), $"Quest {quest.Id} param reverted");
            if (quest.SkillBonuses != null)
            {
                foreach (var bonus in quest.SkillBonuses)
                    AssertEqual(before.GetSkill(bonus.Skill), afterRemove.GetSkill(bonus.Skill), $"Quest {quest.Id} skill {bonus.Skill} reverted");
            }
        }
    }

    private static void TestChipAndQuestSpecialUpdateDependents()
    {
        var state = new CharacterBuildState();
        MakeEligibleForAllQuests(state);
        var before = BuildCalculator.Calculate(state);
        Assert(BuildOperations.ApplyChip(state, ChipId.Intellect), "Apply +1 INT chip");
        Assert(BuildOperations.ApplyQuest(state, QuestId.Endurance), "Apply +1 END quest");
        Assert(BuildOperations.ApplyChip(state, ChipId.MaxHp), "Apply +48 HP chip");

        var after = BuildCalculator.Calculate(state);
        AssertEqual(before.GetParam(ParamId.SkillPointsPerLevel) + 2, after.GetParam(ParamId.SkillPointsPerLevel), "INT chip updates SP/lvl");
        AssertEqual(before.GetSkill(SkillId.Science) + 4, after.GetSkill(SkillId.Science), "INT chip updates Science");
        AssertEqual(before.GetParam(ParamId.MaxHp) + 2 + 48, after.GetParam(ParamId.MaxHp), "END quest (+2) and HP chip (+48) both apply");
    }

    private static void TestApplyAllChipsIdempotent()
    {
        var state = new CharacterBuildState();
        AssertEqual(18, BuildOperations.ApplyAllChips(state), "First ApplyAllChips adds 18");
        AssertEqual(0, BuildOperations.ApplyAllChips(state), "Second ApplyAllChips adds 0");
        AssertEqual(18, state.AppliedChipIds.Count, "Count stays 18");
    }

    private static void TestNcrQuestsMutualExclusion()
    {
        var state = new CharacterBuildState();
        MakeEligibleForAllQuests(state);

        // Take Perception NCR quest -> blocks Endurance NCR quest
        Assert(BuildOperations.ApplyQuest(state, QuestId.Perception), "Apply +1 ВС Квест НКР");
        AssertEqual(QuestId.Perception, BuildOperations.GetBlockingQuest(state, QuestId.Endurance), "Perception blocks Endurance");
        Assert(!BuildOperations.ApplyQuest(state, QuestId.Endurance), "Endurance must be blocked while Perception is active");

        // Remove Perception -> Endurance unlocks
        Assert(BuildOperations.RemoveQuest(state, QuestId.Perception), "Remove +1 ВС Квест НКР");
        Assert(BuildOperations.GetBlockingQuest(state, QuestId.Endurance) == null, "Endurance unlocked");

        // Reverse direction: take Endurance -> blocks Perception
        Assert(BuildOperations.ApplyQuest(state, QuestId.Endurance), "Apply +1 ВН Квест НКР");
        AssertEqual(QuestId.Endurance, BuildOperations.GetBlockingQuest(state, QuestId.Perception), "Endurance blocks Perception");
        Assert(!BuildOperations.ApplyQuest(state, QuestId.Perception), "Perception must be blocked while Endurance is active");

        // ValidateCompletedBuild must reject forged state containing both NCR quests
        var forged = CreateValidSession();
        forged.Player.AppliedQuestIds.Add(QuestId.Perception);
        forged.Player.AppliedQuestIds.Add(QuestId.Endurance);
        Assert(!BuildOperations.ValidateCompletedBuild(forged.Player).IsValid, "ValidateCompletedBuild must reject both NCR quests together");
    }

    private static void TestMultiChipAndMultiQuestBulk()
    {
        var state = new CharacterBuildState();
        MakeEligibleForAllQuests(state);
        var before = BuildCalculator.Calculate(state);

        // Apply multiple chips together
        Assert(BuildOperations.ApplyChip(state, ChipId.Strength), "Apply STR chip");
        Assert(BuildOperations.ApplyChip(state, ChipId.ActionPoints), "Apply AP chip");
        Assert(BuildOperations.ApplyChip(state, ChipId.MaxHp), "Apply HP chip");

        // Apply multiple compatible quests together
        Assert(BuildOperations.ApplyQuest(state, QuestId.Perception), "Apply NCR PER quest");
        Assert(BuildOperations.ApplyQuest(state, QuestId.ActionPoints), "Apply AP quest");
        Assert(BuildOperations.ApplyQuest(state, QuestId.BrotherhoodMaxHp), "Apply HP quest");

        var after = BuildCalculator.Calculate(state);
        AssertEqual(before.GetStat(StatId.Strength) + 1, after.GetStat(StatId.Strength), "STR chip applied");
        AssertEqual(before.GetStat(StatId.Perception) + 1, after.GetStat(StatId.Perception), "PER quest applied");
        AssertEqual(before.GetParam(ParamId.ActionPoints) + 2, after.GetParam(ParamId.ActionPoints), "AP chip + AP quest applied");
        AssertEqual(before.GetParam(ParamId.MaxHp) + 1 + 48 + 50, after.GetParam(ParamId.MaxHp), "STR chip + HP chip + HP quest applied");

        // Remove subset
        Assert(BuildOperations.RemoveChip(state, ChipId.ActionPoints), "Remove AP chip");
        Assert(BuildOperations.RemoveQuest(state, QuestId.BrotherhoodMaxHp), "Remove HP quest");
        var afterRemove = BuildCalculator.Calculate(state);
        AssertEqual(before.GetParam(ParamId.ActionPoints) + 1, afterRemove.GetParam(ParamId.ActionPoints), "Only AP quest remains");
        AssertEqual(before.GetParam(ParamId.MaxHp) + 1 + 48, afterRemove.GetParam(ParamId.MaxHp), "STR chip + HP chip remain");
    }

    // --- Scenario G ---

    private static void TestLevel1To36AndRollbackIndependence()
    {
        var session = CreateValidSession();
        for (int lvl = 1; lvl < GameConstants.MaxLevel; lvl++)
        {
            Assert(session.LevelUp(), $"LevelUp from {lvl}");
            AssertEqual(lvl + 1, session.Player.Level, "Level matches");
        }
        Assert(!session.LevelUp(), "Cannot level past 36");

        int hpAt36 = session.Computed.GetParam(ParamId.MaxHp);
        int spAt36 = session.Player.FreeSkillPoints;

        while (session.Player.Level > 1)
            Assert(session.LevelDown(), "Rollback step");

        AssertEqual(1, session.Player.Level, "Rolled back to level 1");
        AssertEqual(0, session.Player.FreeSkillPoints, "SP back to 0 at level 1");
        AssertEqual(0, session.Player.PendingPerkPoints, "Pending perks back to 0 at level 1");
        Assert(session.Computed.GetParam(ParamId.MaxHp) < hpAt36, "HP restored below level 36 value");
        Assert(spAt36 > 0, "Level 36 had positive SP");
    }

    private static void TestPendingPerkPointsAccumulation()
    {
        // Standard: perk every 3 levels -> 36 / 3 = 12 perks
        var standard = CreateValidSession(traits: Array.Empty<TraitId>());
        for (int i = 1; i < 36; i++)
            standard.LevelUp();
        AssertEqual(12, standard.Player.PendingPerkPoints, "Standard 3-level interval accumulates 12 pending perks");

        // Skilled: perk every 4 levels -> 36 / 4 = 9 perks, +10 SP/lvl
        var skilled = CreateValidSession(traits: new[] { TraitId.Skilled });
        AssertEqual(standard.Computed.GetParam(ParamId.SkillPointsPerLevel) + 10, skilled.Computed.GetParam(ParamId.SkillPointsPerLevel), "Skilled grants +10 SP/lvl");
        for (int i = 1; i < 36; i++)
            skilled.LevelUp();
        AssertEqual(9, skilled.Player.PendingPerkPoints, "Skilled 4-level interval accumulates 9 pending perks");
    }

    private static void TestSnapshotsDeepClonedNoSharedMutation()
    {
        var session = CreateValidSession();
        session.LevelUp(); // lvl 2
        session.LevelUp(); // lvl 3
        var snap2 = session.Progress[2]!;
        int snap2BooksBefore = snap2.TotalBooksRead;
        int snap2ChipsBefore = snap2.AppliedChipIds.Count;

        BuildOperations.ReadBookForSkill(session.Player, SkillId.SmallGuns);
        BuildOperations.ApplyChip(session.Player, ChipId.Strength);
        BuildOperations.RaiseSkill(session.Player, SkillId.Science);

        AssertEqual(snap2BooksBefore, snap2.TotalBooksRead, "Snapshot [2] books must not mutate");
        AssertEqual(snap2ChipsBefore, snap2.AppliedChipIds.Count, "Snapshot [2] chips must not mutate");
        AssertEqual(0, snap2.ManualSkillSteps[(int)SkillId.Science].Count, "Snapshot [2] manual skill steps must not mutate");
    }

    private static void TestLevelDiffLogReflectsChanges()
    {
        var session = CreateValidSession();
        session.LevelUp();
        Assert(BuildOperations.RaiseSkill(session.Player, SkillId.SmallGuns), "Raise SmallGuns in diff log test");
        BuildOperations.ReadBookForSkill(session.Player, SkillId.FirstAid);
        Assert(BuildOperations.ApplyQuest(session.Player, QuestId.Perception, ignoreRequirements: true), "Apply Perception quest in diff log test");

        string log = session.BuildFullLogText();
        Assert(log.Contains("Легкое оружие"), "Diff log must show raised skill");
        Assert(log.Contains("Прочитано книг: +1"), "Diff log must show read book");
        Assert(log.Contains("+1 ВС Квест НКР"), "Diff log must show applied Russian quest name");
    }

    // --- Scenario H ---

    private static void TestJsonRoundTripFullBuild()
    {
        var session = CreateValidSession(
            traits: new[] { TraitId.Bruiser, TraitId.Skilled },
            tags: new[] { SkillId.SmallGuns, SkillId.EnergyWeapons, SkillId.Doctor },
            karma: 75);

        while (session.Player.Level < 16)
            session.LevelUp();

        BuildOperations.RaiseSkill(session.Player, SkillId.SmallGuns);
        BuildOperations.ReadBookForSkill(session.Player, SkillId.Science);
        Assert(session.TrySelectPerk(GameConstants.PerkIdTag, SkillId.Repair, out var err), err ?? "Take 4th tag perk");
        BuildOperations.ApplyChip(session.Player, ChipId.Agility);
        BuildOperations.ApplyQuest(session.Player, QuestId.BrotherhoodMaxHp);

        string json = BuildSerializer.SerializeToJson(session);
        var loaded = BuildSerializer.LoadFromJson(json);
        Assert(loaded.Success && loaded.Player != null && loaded.Progress != null, loaded.ErrorMessage ?? "Load failed");

        var restored = new BuildSession();
        restored.ReplaceValidatedState(loaded.Player!, loaded.Progress!);

        AssertEqual(session.Player.Level, restored.Player.Level, "Level preserved");
        AssertEqual(session.Player.Karma, restored.Player.Karma, "Karma preserved");
        AssertEqual(2, restored.Player.SelectedTraits.Count, "2 traits preserved");
        AssertEqual(4, restored.Player.GetTotalTaggedCount(), "4 tags preserved");
        AssertEqual(session.Player.ExtraTaggedSkill, restored.Player.ExtraTaggedSkill, "ExtraTaggedSkill preserved");
        AssertEqual(session.Player.TotalBooksRead, restored.Player.TotalBooksRead, "Books preserved");
        AssertEqual(session.Player.AppliedChipIds.Count, restored.Player.AppliedChipIds.Count, "Chips preserved");
        AssertEqual(session.Player.AppliedQuestIds.Count, restored.Player.AppliedQuestIds.Count, "Quests preserved");
        AssertEqual(session.Computed.GetParam(ParamId.MaxHp), restored.Computed.GetParam(ParamId.MaxHp), "MaxHp identical after round-trip");
        AssertEqual(session.Computed.GetSkill(SkillId.Repair), restored.Computed.GetSkill(SkillId.Repair), "4th tagged skill identical after round-trip");
    }

    private static void TestJsonRejectsInvalidPayloads()
    {
        var session = CreateValidSession();
        string validJson = BuildSerializer.SerializeToJson(session);

        // Corrupted JSON
        Assert(!BuildSerializer.LoadFromJson("{broken json").Success, "Must reject corrupted JSON");

        // Empty
        Assert(!BuildSerializer.LoadFromJson("").Success, "Must reject empty JSON");

        // Wrong schemaVersion
        string wrongSchema = validJson.Replace($"\"schemaVersion\": {GameConstants.BuildSchemaVersion}", "\"schemaVersion\": 999");
        Assert(!BuildSerializer.LoadFromJson(wrongSchema).Success, "Must reject wrong schemaVersion");

        // Wrong catalogVersion
        string wrongCatalog = validJson.Replace(GameConstants.CatalogVersion, "wrong-catalog-v0");
        Assert(!BuildSerializer.LoadFromJson(wrongCatalog).Success, "Must reject wrong catalogVersion");

        // Wrong perkCount
        string wrongPerks = validJson.Replace($"\"perkCount\": {GameConstants.ExpectedPerkCount}", "\"perkCount\": 42");
        Assert(!BuildSerializer.LoadFromJson(wrongPerks).Success, "Must reject wrong perkCount");

        // Invalid enum value
        string badTrait = validJson.Replace("\"selectedTraits\": []", "\"selectedTraits\": [\"NonExistentTrait\"]");
        Assert(!BuildSerializer.LoadFromJson(badTrait).Success, "Must reject unknown TraitId");

        // Wrong BaseStats length (line-ending agnostic via System.Text.Json.Nodes)
        var node = System.Text.Json.Nodes.JsonNode.Parse(validJson)!.AsObject();
        node["player"]!["baseStats"] = new System.Text.Json.Nodes.JsonArray(5, 5);
        Assert(!BuildSerializer.LoadFromJson(node.ToJsonString()).Success, "Must reject truncated BaseStats");
    }

    private static void TestJsonRejectsNullElements()
    {
        var session = CreateValidSession();
        session.LevelUp();
        string validJson = BuildSerializer.SerializeToJson(session);

        var nodePerk = System.Text.Json.Nodes.JsonNode.Parse(validJson)!.AsObject();
        nodePerk["player"]!["selectedPerks"] = new System.Text.Json.Nodes.JsonArray((System.Text.Json.Nodes.JsonNode?)null);
        var res = BuildSerializer.LoadFromJson(nodePerk.ToJsonString());
        Assert(!res.Success, "Must reject null entry inside selectedPerks");
        AssertEqual(2, session.Player.Level, "Existing session must stay intact after failed load");

        var nodeManual = System.Text.Json.Nodes.JsonNode.Parse(validJson)!.AsObject();
        nodeManual["player"]!["manualSkillSteps"]!.AsArray()[0] = null;
        Assert(!BuildSerializer.LoadFromJson(nodeManual.ToJsonString()).Success, "Must reject null inner list inside manualSkillSteps");
    }

    // --- New Regression Tests (A5, A6, D4, G5) ---

    private static void TestTraitAntiCritKamikazeCritLock()
    {
        // SmallFrame: keeps carry weight multiplier 0.6 AND emits concise shooting STR penalty note
        var sfState = new CharacterBuildState();
        Assert(BuildOperations.SetTraits(sfState, new[] { TraitId.SmallFrame }), "Set SmallFrame");
        var sfCalc = BuildCalculator.Calculate(sfState);
        Assert(sfCalc.NonModeledEffects.Any(e => e.Contains("−3 силы при стрельбе")), "SmallFrame must list -3 shooting STR in NonModeledEffects");

        // Kamikaze without AC implant: AC stays 0 and is NOT flagged negative
        var kamNoAc = new CharacterBuildState();
        BuildOperations.SetTraits(kamNoAc, new[] { TraitId.Kamikaze });
        var kamNoAcCalc = BuildCalculator.Calculate(kamNoAc);
        AssertEqual(0, kamNoAcCalc.GetParam(ParamId.ArmorClass), "Kamikaze AC stays 0 without implant");
        AssertEqual(0, kamNoAcCalc.GetParamModifier(ParamId.ArmorClass).ColorStage, "Kamikaze without AC implant must not color AC negative");

        // Kamikaze WITH +4 AC implant: reduces AC from 4 -> 0 (never negative), sets WasClampedOrZeroed, and cancels +1/+1 to stage 0
        var kamWithAc = new CharacterBuildState();
        BuildOperations.SetTraits(kamWithAc, new[] { TraitId.Kamikaze });
        BuildOperations.ApplyChip(kamWithAc, ChipId.ArmorClass);
        var kamWithAcCalc = BuildCalculator.Calculate(kamWithAc);
        AssertEqual(0, kamWithAcCalc.GetParam(ParamId.ArmorClass), "Kamikaze zeroes positive AC from implant");
        Assert(kamWithAcCalc.GetParamModifier(ParamId.ArmorClass).WasClampedOrZeroed, "Kamikaze reducing positive AC flags WasClampedOrZeroed");
        AssertEqual(0, kamWithAcCalc.GetParamModifier(ParamId.ArmorClass).ColorStage, "Kamikaze (-1) + AC chip (+1) net stage is 0");

        // ChemReliant: +30% AntiCrit and locks CriticalChance = 0% (even with BloodyMess + Crit implant!)
        var crState = new CharacterBuildState();
        BuildOperations.SetTraits(crState, new[] { TraitId.ChemReliant, TraitId.BloodyMess });
        BuildOperations.ApplyChip(crState, ChipId.CriticalChance);
        var crCalc = BuildCalculator.Calculate(crState);
        AssertEqual(0, crCalc.GetParam(ParamId.CriticalChance), "ChemReliant locks CriticalChance to 0% even with BloodyMess and implant");
        AssertEqual(0, crCalc.GetParam(ParamId.AntiCrit), "ChemReliant (+30) + BloodyMess (-30) = 0% AntiCrit");

        // ChemReliant alone gives +30% AntiCrit
        var crOnly = new CharacterBuildState();
        BuildOperations.SetTraits(crOnly, new[] { TraitId.ChemReliant });
        AssertEqual(30, BuildCalculator.Calculate(crOnly).GetParam(ParamId.AntiCrit), "ChemReliant alone gives +30% AntiCrit");

        // OneHander locks CriticalChance = 0%
        var ohState = new CharacterBuildState();
        BuildOperations.SetTraits(ohState, new[] { TraitId.OneHander });
        AssertEqual(0, BuildCalculator.Calculate(ohState).GetParam(ParamId.CriticalChance), "OneHander locks CriticalChance to 0%");

        // Jinxed (-30% AntiCrit) is NOT clamped to 0% and flags negative stage -1
        var jxState = new CharacterBuildState();
        BuildOperations.SetTraits(jxState, new[] { TraitId.Jinxed });
        var jxCalc = BuildCalculator.Calculate(jxState);
        AssertEqual(-30, jxCalc.GetParam(ParamId.AntiCrit), "Jinxed AntiCrit can be negative (-30%)");
        AssertEqual(-1, jxCalc.GetParamModifier(ParamId.AntiCrit).ColorStage, "Jinxed AntiCrit shows stage -1 (orange)");

        // BloodyMess + Jinxed = -60% AntiCrit, 2 negative factors -> stage -2 (bright red)
        var bmJx = new CharacterBuildState();
        BuildOperations.SetTraits(bmJx, new[] { TraitId.BloodyMess, TraitId.Jinxed });
        var bmJxCalc = BuildCalculator.Calculate(bmJx);
        AssertEqual(-60, bmJxCalc.GetParam(ParamId.AntiCrit), "BloodyMess + Jinxed AntiCrit is -60%");
        AssertEqual(-2, bmJxCalc.GetParamModifier(ParamId.AntiCrit).ColorStage, "BloodyMess + Jinxed AntiCrit shows stage -2 (bright red)");

        // ValidateCompletedBuild must allow negative AntiCrit
        var negAcBuild = CreateValidSession(traits: new[] { TraitId.BloodyMess, TraitId.Jinxed });
        Assert(BuildOperations.ValidateCompletedBuild(negAcBuild.Player).IsValid, "ValidateCompletedBuild must allow negative AntiCrit");
    }

    private static void TestParamModifiersColorStages()
    {
        var session = CreateValidSession();

        // Level-ups alone must NOT trigger any color stage
        for (int i = 1; i < 12; i++)
            session.LevelUp();
        var afterLevels = session.Computed;
        for (int p = 0; p < GameConstants.ParamCount; p++)
            AssertEqual(0, afterLevels.GetParamModifier((ParamId)p).ColorStage, $"Level-ups must not color param {(ParamId)p}");

        // Multiple ranks of the same perk ("Больше крит. атак" ID 9 ×3) share 1 factor!
        session.Player.SelectedPerks.Add(new SelectedPerkEntry(9, 12));
        session.Player.SelectedPerks.Add(new SelectedPerkEntry(9, 15));
        session.Player.SelectedPerks.Add(new SelectedPerkEntry(9, 18));
        var critMod = session.Computed.GetParamModifier(ParamId.CriticalChance);
        AssertEqual(1, critMod.PositiveFactorCount, "3 ranks of More Criticals (ID 9) share 1 positive factor");
        AssertEqual(1, critMod.ColorStage, "Shared perk factor yields stage +1 (light blue), not +3");

        // Lifegiver (ID 62 ×2) shares 1 positive factor on MaxHp
        session.Player.SelectedPerks.Add(new SelectedPerkEntry(GameConstants.PerkIdLifegiver, 12));
        session.Player.SelectedPerks.Add(new SelectedPerkEntry(GameConstants.PerkIdLifegiver, 15));
        AssertEqual(1, session.Computed.GetParamModifier(ParamId.MaxHp).ColorStage, "Lifegiver ×2 shares 1 factor -> stage +1");

        // + MaxHp implant -> 2 positive factors -> stage +2 (green)
        BuildOperations.ApplyChip(session.Player, ChipId.MaxHp);
        AssertEqual(2, session.Computed.GetParamModifier(ParamId.MaxHp).ColorStage, "2 factors -> stage +2 (green)");

        // + Brotherhood MaxHp quest -> 3 positive factors -> stage +3 (bold green)
        Assert(BuildOperations.ApplyQuest(session.Player, QuestId.BrotherhoodMaxHp, ignoreRequirements: true), "Apply BrotherhoodMaxHp quest");
        AssertEqual(3, session.Computed.GetParamModifier(ParamId.MaxHp).ColorStage, "3 factors -> stage +3 (bold green)");

        // + Endurance chip -> 4 positive factors -> clamped to stage +3 (bold green)
        BuildOperations.ApplyChip(session.Player, ChipId.Endurance);
        AssertEqual(3, session.Computed.GetParamModifier(ParamId.MaxHp).ColorStage, "4+ factors clamp to stage +3 (bold green)");

        // Net cancellation: 2 positive + 1 negative = +1 (drops 1 step to light blue!)
        var cancelState = new CharacterBuildState();
        // FastMetabolism zeroes PoisonResistance (1 negative factor)
        BuildOperations.SetTraits(cancelState, new[] { TraitId.FastMetabolism });
        AssertEqual(-1, BuildCalculator.Calculate(cancelState).GetParamModifier(ParamId.PoisonResistance).ColorStage, "FastMetabolism alone -> -1 (orange)");
        // Add Toughness ×3 (+1 shared factor -> -1 + 1 = 0 normal)
        cancelState.SelectedPerks.Add(new SelectedPerkEntry(78, 3));
        cancelState.SelectedPerks.Add(new SelectedPerkEntry(78, 6));
        cancelState.SelectedPerks.Add(new SelectedPerkEntry(78, 9));
        AssertEqual(0, BuildCalculator.Calculate(cancelState).GetParamModifier(ParamId.PoisonResistance).ColorStage, "1 neg + 1 shared pos = 0 (normal)");
        // Add PoisonResistance implant (+1 factor -> 2 pos - 1 neg = +1 light blue!)
        BuildOperations.ApplyChip(cancelState, ChipId.PoisonResistance);
        AssertEqual(1, BuildCalculator.Calculate(cancelState).GetParamModifier(ParamId.PoisonResistance).ColorStage, "2 pos - 1 neg = +1 (light blue)");
    }

    private static void TestToughnessPoisonRadWithFastMetabolism()
    {
        // Without FastMetabolism: END=12 -> Poison=60%, Rad=24%, DR=0%
        // With Toughness ×3 (+4% each to DR, Poison, Rad): DR=12%, Poison=72%, Rad=36%
        var normal = new CharacterBuildState();
        normal.BaseStats[(int)StatId.Endurance] = 10;
        MakeEligibleForAllQuests(normal);
        BuildOperations.ApplyChip(normal, ChipId.Endurance);
        Assert(BuildOperations.ApplyQuest(normal, QuestId.Endurance), "Apply Endurance quest"); // END = 12
        normal.SelectedPerks.Add(new SelectedPerkEntry(78, 3));
        normal.SelectedPerks.Add(new SelectedPerkEntry(78, 6));
        normal.SelectedPerks.Add(new SelectedPerkEntry(78, 9));
        var normalCalc = BuildCalculator.Calculate(normal);
        AssertEqual(12, normalCalc.GetStat(StatId.Endurance), "END=12");
        AssertEqual(12, normalCalc.GetParam(ParamId.DamageResistance), "Toughness ×3 gives +12% DR");
        AssertEqual(72, normalCalc.GetParam(ParamId.PoisonResistance), "END=12 (60%) + Toughness ×3 (12%) = 72% Poison");
        AssertEqual(36, normalCalc.GetParam(ParamId.RadiationResistance), "END=12 (24%) + Toughness ×3 (12%) = 36% Rad");
        AssertEqual(12, normalCalc.GetParam(ParamId.AntiCrit), "Toughness ×3 gives +12% AntiCrit");
        AssertEqual(1, normalCalc.GetParamModifier(ParamId.DamageResistance).ColorStage, "Toughness ×3 DR shares 1 factor -> +1");
        AssertEqual(1, normalCalc.GetParamModifier(ParamId.AntiCrit).ColorStage, "Toughness ×3 AntiCrit shares 1 factor -> +1");

        // With FastMetabolism: END-derived base is 0, flat bonuses from Toughness ×3 and implants add on top!
        var fm = new CharacterBuildState();
        fm.BaseStats[(int)StatId.Endurance] = 10;
        MakeEligibleForAllQuests(fm);
        BuildOperations.SetTraits(fm, new[] { TraitId.FastMetabolism });
        BuildOperations.ApplyChip(fm, ChipId.Endurance);
        Assert(BuildOperations.ApplyQuest(fm, QuestId.Endurance), "Apply Endurance quest (FM)"); // END = 12
        fm.SelectedPerks.Add(new SelectedPerkEntry(78, 3));
        fm.SelectedPerks.Add(new SelectedPerkEntry(78, 6));
        fm.SelectedPerks.Add(new SelectedPerkEntry(78, 9));
        var fmCalc = BuildCalculator.Calculate(fm);
        AssertEqual(12, fmCalc.GetParam(ParamId.DamageResistance), "FM + Toughness ×3 DR = 12%");
        AssertEqual(12, fmCalc.GetParam(ParamId.PoisonResistance), "FM zeroes END base; Toughness ×3 adds +12% Poison");
        AssertEqual(12, fmCalc.GetParam(ParamId.RadiationResistance), "FM zeroes END base; Toughness ×3 adds +12% Rad");
        AssertEqual(12, fmCalc.GetParam(ParamId.AntiCrit), "FM + Toughness ×3 AntiCrit = +12%");

        // With Jinxed (-30% AntiCrit) + Toughness ×3 (+12% AntiCrit) => -18% AntiCrit, net color 0
        var jx = new CharacterBuildState();
        BuildOperations.SetTraits(jx, new[] { TraitId.Jinxed });
        jx.SelectedPerks.Add(new SelectedPerkEntry(78, 3));
        jx.SelectedPerks.Add(new SelectedPerkEntry(78, 6));
        jx.SelectedPerks.Add(new SelectedPerkEntry(78, 9));
        var jxCalc = BuildCalculator.Calculate(jx);
        AssertEqual(-18, jxCalc.GetParam(ParamId.AntiCrit), "Jinxed (-30%) + Toughness ×3 (+12%) = -18% AntiCrit");
        AssertEqual(0, jxCalc.GetParamModifier(ParamId.AntiCrit).ColorStage, "1 neg (Jinxed) + 1 shared pos (Toughness ×3) = 0");

        // Add Poison/Rad implants (+8% each)
        BuildOperations.ApplyChip(fm, ChipId.PoisonResistance);
        BuildOperations.ApplyChip(fm, ChipId.RadiationResistance);
        var fmImplantCalc = BuildCalculator.Calculate(fm);
        AssertEqual(20, fmImplantCalc.GetParam(ParamId.PoisonResistance), "FM + Toughness ×3 (12%) + Poison implant (8%) = 20%");
        AssertEqual(20, fmImplantCalc.GetParam(ParamId.RadiationResistance), "FM + Toughness ×3 (12%) + Rad implant (8%) = 20%");
    }

    private static void TestBooksResetAndReReadAfterManualSp()
    {
        // Read all books -> spend manual SP -> apply lvl-36 implants -> ResetBooks -> ReadAllBooks
        var session = CreateValidSession(
            statAdjustments: new[] { 0, 0, +5, -4, +1, +2, +1 },
            traits: new[] { TraitId.SmallFrame },
            tags: new[] { SkillId.EnergyWeapons, SkillId.FirstAid, SkillId.Doctor });

        while (session.Player.Level < GameConstants.MaxLevel)
            session.LevelUp();

        int booksFirst = BuildOperations.ReadAllBooks(session.Player);
        Assert(booksFirst > 0, "Initial ReadAllBooks gave positive gain");

        // Raise tagged skills with manual SP well above book-tier thresholds (>150%)
        for (int i = 0; i < 40; i++)
        {
            BuildOperations.RaiseSkill(session.Player, SkillId.EnergyWeapons);
            BuildOperations.RaiseSkill(session.Player, SkillId.FirstAid);
            BuildOperations.RaiseSkill(session.Player, SkillId.Doctor);
        }

        // Apply all 18 implants (including +1 INT, +1 AGI, +1 PER, +1 END)
        BuildOperations.ApplyAllChips(session.Player);

        int energyBeforeReset = session.Computed.GetSkill(SkillId.EnergyWeapons);
        int faBeforeReset = session.Computed.GetSkill(SkillId.FirstAid);
        int drBeforeReset = session.Computed.GetSkill(SkillId.Doctor);
        int repairBeforeReset = session.Computed.GetSkill(SkillId.Repair);
        int outdoorsBeforeReset = session.Computed.GetSkill(SkillId.Outdoorsman);

        BuildOperations.ResetBooks(session.Player);
        AssertEqual(0, session.Player.TotalBooksRead, "Books reset to 0");
        Assert(session.Computed.GetSkill(SkillId.EnergyWeapons) < energyBeforeReset, "Energy dropped after book reset");

        int booksSecond = BuildOperations.ReadAllBooks(session.Player);
        AssertEqual(booksFirst, booksSecond, "Re-reading all books after manual SP and lvl-36 implants must restore exact total book gain");
        AssertEqual(energyBeforeReset, session.Computed.GetSkill(SkillId.EnergyWeapons), "EnergyWeapons fully restored");
        AssertEqual(faBeforeReset, session.Computed.GetSkill(SkillId.FirstAid), "FirstAid fully restored");
        AssertEqual(drBeforeReset, session.Computed.GetSkill(SkillId.Doctor), "Doctor fully restored");
        AssertEqual(repairBeforeReset, session.Computed.GetSkill(SkillId.Repair), "Repair fully restored");
        AssertEqual(outdoorsBeforeReset, session.Computed.GetSkill(SkillId.Outdoorsman), "Outdoorsman fully restored");

        // Verify no SP-bracket exploit: spending SP BEFORE reading books gives exact same result as reading books first
        var sBooksFirst = CreateValidSession(
            statAdjustments: new[] { -2, +2, +5, -4, +1, +2, +1 },
            tags: new[] { SkillId.BigGuns, SkillId.FirstAid, SkillId.Doctor });
        BuildOperations.ReadMaxBooksForSkill(sBooksFirst.Player, SkillId.BigGuns);
        sBooksFirst.Player.FreeSkillPoints = 139;
        while (BuildOperations.RaiseSkill(sBooksFirst.Player, SkillId.BigGuns)) { }

        var sSpFirst = CreateValidSession(
            statAdjustments: new[] { -2, +2, +5, -4, +1, +2, +1 },
            tags: new[] { SkillId.BigGuns, SkillId.FirstAid, SkillId.Doctor });
        sSpFirst.Player.FreeSkillPoints = 139;
        while (BuildOperations.RaiseSkill(sSpFirst.Player, SkillId.BigGuns)) { }
        BuildOperations.ReadMaxBooksForSkill(sSpFirst.Player, SkillId.BigGuns);

        AssertEqual(
            sBooksFirst.Computed.GetSkill(SkillId.BigGuns),
            sSpFirst.Computed.GetSkill(SkillId.BigGuns),
            "Spending 139 SP before vs after books must yield identical skill value (no low-bracket exploit)");
    }

    private static void TestResetProgressionAndLevelDown()
    {
        var session = CreateValidSession(
            statAdjustments: new[] { 0, 0, 0, 0, +2, +3, 0 },
            traits: new[] { TraitId.SmallFrame },
            tags: new[] { SkillId.SmallGuns, SkillId.FirstAid, SkillId.Doctor });

        while (session.Player.Level < GameConstants.MaxLevel)
            session.LevelUp();

        Assert(session.TrySelectPerk(GameConstants.PerkIdLifegiver, null, out var err), err ?? "Take Lifegiver");
        Assert(session.TrySelectPerk(GameConstants.PerkIdHereAndNow, null, out err) == false, "HereAndNow blocked at lvl 36");
        BuildOperations.ReadAllBooks(session.Player);
        BuildOperations.ApplyAllChips(session.Player);
        BuildOperations.ApplyQuest(session.Player, QuestId.BrotherhoodMaxHp);
        BuildOperations.RaiseSkill(session.Player, SkillId.SmallGuns);

        session.ResetProgressionKeepCreation();
        AssertEqual(1, session.Player.Level, "Reset level to 1");
        AssertEqual(0, session.Player.FreeSkillPoints, "Reset SP to 0");
        AssertEqual(0, session.Player.PendingPerkPoints, "Reset pending perks to 0");
        AssertEqual(0, session.Player.SelectedPerks.Count, "Reset perks to 0");
        AssertEqual(0, session.Player.TotalBooksRead, "Reset books to 0");
        AssertEqual(0, session.Player.AppliedChipIds.Count, "Reset chips to 0");
        AssertEqual(0, session.Player.AppliedQuestIds.Count, "Reset quests to 0");
        AssertEqual(1, session.Player.SelectedTraits.Count, "Creation trait preserved");
        AssertEqual(3, session.Player.InitialTaggedSkills.Count, "Creation tags preserved");
        Assert(session.Progress[2] == null && session.Progress[36] == null, "Higher-level snapshots cleared");
    }

    private static void TestRadioQuestsAndRecalculation()
    {
        var session = CreateValidSession();
        var before = session.Computed;

        // Independent parameter bonuses
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_hp", out _), "Apply +48 HP");
        Assert(!BuildOperations.ApplyRadioQuest(session.Player, "rq_hp", out _), "Duplicate rq_hp rejected");
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_crit", out _), "Apply +5% crit");
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_carry", out _), "Apply +20 carry weight");
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_heal", out _), "Apply +4 healing rate");
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_anticrit", out _), "Apply +5% anticrit");
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_melee", out _), "Apply +8 melee damage");
        AssertEqual("Блокирует РК на резисты!", GameCatalog.GetRadioQuest("rq_melee").BoldRedWarning, "rq_melee bold red warning");

        // Free skill points (+36)
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_sp", out _), "Apply +36 SP");
        AssertEqual(36, session.Player.FreeSkillPoints, "rq_sp adds +36 free skill points");

        // Mutually exclusive skill groups (flat +35 for all groups, no SP cost)
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_small_guns", out _), "Apply +35 Small Guns");
        Assert(!BuildOperations.ApplyRadioQuest(session.Player, "rq_big_guns", out _), "Big Guns blocked by Small Guns");
        Assert(!BuildOperations.ApplyRadioQuest(session.Player, "rq_energy", out _), "Energy blocked by Small Guns");
        Assert(!BuildOperations.ApplyRadioQuest(session.Player, "rq_throwing", out _), "Throwing blocked by Small Guns");
        Assert(!BuildOperations.ApplyRadioQuest(session.Player, "rq_unarmed", out _), "Unarmed blocked by Small Guns");

        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_doctor", out _), "Apply +35 Doctor");
        Assert(!BuildOperations.ApplyRadioQuest(session.Player, "rq_first_aid", out _), "FirstAid blocked by Doctor");

        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_repair", out _), "Apply +35 Repair");
        Assert(!BuildOperations.ApplyRadioQuest(session.Player, "rq_outdoorsman", out _), "Outdoorsman blocked by Repair");

        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_lockpick", out _), "Apply +35 Lockpick");
        Assert(!BuildOperations.ApplyRadioQuest(session.Player, "rq_traps", out _), "Traps blocked by Lockpick");

        AssertEqual(11, session.Player.AppliedRadioQuestIds.Count, "Max 11 active radio quest slots");

        var after = session.Computed;
        AssertEqual(before.GetParam(ParamId.MaxHp) + 48, after.GetParam(ParamId.MaxHp), "MaxHp +48");
        AssertEqual(before.GetParam(ParamId.CriticalChance) + 5, after.GetParam(ParamId.CriticalChance), "Crit +5%");
        AssertEqual(before.GetParam(ParamId.CarryWeight) + 20, after.GetParam(ParamId.CarryWeight), "CarryWeight +20");
        AssertEqual(before.GetParam(ParamId.HealingRate) + 4, after.GetParam(ParamId.HealingRate), "HealingRate +4");
        AssertEqual(before.GetParam(ParamId.AntiCrit) + 5, after.GetParam(ParamId.AntiCrit), "AntiCrit +5%");
        AssertEqual(before.GetParam(ParamId.MeleeDamage) + 8, after.GetParam(ParamId.MeleeDamage), "MeleeDamage +8");
        AssertEqual(before.GetSkill(SkillId.SmallGuns) + 35, after.GetSkill(SkillId.SmallGuns), "SmallGuns +35");
        AssertEqual(before.GetSkill(SkillId.Doctor) + 35, after.GetSkill(SkillId.Doctor), "Doctor +35");
        AssertEqual(before.GetSkill(SkillId.Repair) + 35, after.GetSkill(SkillId.Repair), "Repair +35");
        AssertEqual(before.GetSkill(SkillId.Lockpick) + 35, after.GetSkill(SkillId.Lockpick), "Lockpick +35");

        // ValidateCompletedBuild must reject forged state with conflicting radio quest group
        var forged = session.Player.DeepClone();
        forged.AppliedRadioQuestIds.Add("rq_first_aid");
        Assert(!BuildOperations.ValidateCompletedBuild(forged).IsValid, "Forged conflicting radio quests must fail validation");

        // Removing rq_doctor unlocks rq_first_aid
        Assert(BuildOperations.RemoveRadioQuest(session.Player, "rq_doctor", out _), "Remove rq_doctor");
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_first_aid", out _), "Apply rq_first_aid after unlocking");

        // Remove rq_sp safely succeeds while 36 SP are available, fails if spent
        session.Player.FreeSkillPoints = 10;
        Assert(!BuildOperations.RemoveRadioQuest(session.Player, "rq_sp", out _), "Cannot remove rq_sp when FreeSkillPoints < 36");
        session.Player.FreeSkillPoints = 36;
        Assert(BuildOperations.RemoveRadioQuest(session.Player, "rq_sp", out _), "Remove rq_sp when 36 SP available");
        AssertEqual(0, session.Player.FreeSkillPoints, "SP reverted to 0");

        // Reset clears radio quests
        session.ResetProgressionKeepCreation();
        AssertEqual(0, session.Player.AppliedRadioQuestIds.Count, "Reset clears radio quests");
    }

    private static void TestPngBuildCodecRoundTripAndRejection()
    {
        // Minimal valid 1x1 PNG (IHDR + IDAT + IEND)
        byte[] minimalPng = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

        // Plain PNG without metadata must be rejected
        Assert(!PngBuildCodec.TryExtractJson(minimalPng, out _), "Plain PNG without build chunk must fail extraction");

        // Non-PNG bytes must be rejected
        Assert(!PngBuildCodec.TryExtractJson(System.Text.Encoding.UTF8.GetBytes("not a png"), out _), "Non-PNG bytes must fail extraction");

        // Round-trip via EmbedJson + TryExtractJson + BuildSerializer.SaveToPngFile/LoadFromPngFile
        var session = CreateValidSession();
        BuildOperations.ApplyRadioQuest(session.Player, "rq_hp", out _);
        string json = BuildSerializer.SerializeToJson(session);
        byte[] embedded = PngBuildCodec.EmbedJson(minimalPng, json);
        Assert(PngBuildCodec.TryExtractJson(embedded, out string? extracted) && extracted == json, "Embedded PNG JSON round-trip must match");

        // Corrupted byte inside tEXt chunk must fail CRC32 check
        byte[] corrupted = (byte[])embedded.Clone();
        corrupted[embedded.Length - 20] ^= 0xFF;
        Assert(!PngBuildCodec.TryExtractJson(corrupted, out _), "Corrupted PNG chunk must fail CRC32 check");

        // Temp file SaveToPngFile / LoadFromPngFile round-trip & invalid image message
        string tempPng = Path.Combine(Path.GetTempPath(), $"focalc_test_{Guid.NewGuid():N}.png");
        string plainPng = Path.Combine(Path.GetTempPath(), $"focalc_plain_{Guid.NewGuid():N}.png");
        try
        {
            BuildSerializer.SaveToPngFile(tempPng, minimalPng, session);
            var okLoad = BuildSerializer.LoadFromPngFile(tempPng);
            Assert(okLoad.Success && okLoad.Player != null && okLoad.Player.AppliedRadioQuestIds.Contains("rq_hp"), "LoadFromPngFile restores radio quests");

            File.WriteAllBytes(plainPng, minimalPng);
            var badLoad = BuildSerializer.LoadFromPngFile(plainPng);
            Assert(!badLoad.Success, "Plain PNG must fail LoadFromPngFile");
            AssertEqual(BuildSerializer.InvalidBuildImageMessage, badLoad.ErrorMessage, "Exact Russian invalid-build-image message required");
        }
        finally
        {
            if (File.Exists(tempPng)) File.Delete(tempPng);
            if (File.Exists(plainPng)) File.Delete(plainPng);
        }
    }

    private static void TestQuestRequirementsAndLivingAnatomy()
    {
        var low = new CharacterBuildState { Level = 10 };
        low.BaseStats[(int)StatId.Intellect] = 3;

        // NCR quests blocked by INT, level, Outdoorsman, Speech (display-only items are NOT checked)
        var ncrUnmet = BuildOperations.GetUnmetQuestRequirements(low, QuestId.Perception);
        AssertEqual(4, ncrUnmet.Count, "NCR quest must report 4 checked unmet requirements");
        Assert(!BuildOperations.ApplyQuest(low, QuestId.Perception), "NCR Perception blocked when requirements unmet");
        Assert(!BuildOperations.ApplyQuest(low, QuestId.Endurance), "NCR Endurance blocked when requirements unmet");

        var ncrReqs = BuildOperations.GetQuestRequirements(low, QuestId.Perception);
        Assert(ncrReqs.Any(r => !r.IsChecked && r.Text == "Положительная карма"), "Karma is display-only underlined");
        Assert(ncrReqs.Any(r => !r.IsChecked && r.Text == "минимум 105 - Убитых мужчин"), "105 kills is display-only underlined");

        // NCR Endurance (+1 ВН) bypasses all requirements at level 2 (still mutually exclusive with Perception)
        var endLvl2 = new CharacterBuildState { Level = 2 };
        endLvl2.BaseStats[(int)StatId.Intellect] = 1;
        var endLvl2Reqs = BuildOperations.GetQuestRequirements(endLvl2, QuestId.Endurance);
        Assert(endLvl2Reqs.Any(r => !r.IsChecked && r.Text.Contains("ТОЛЬКО на 2м уровне")), "Endurance displays level-2 underlined note");
        AssertEqual(0, BuildOperations.GetUnmetQuestRequirements(endLvl2, QuestId.Endurance).Count, "Endurance bypasses requirements at level 2");
        Assert(!BuildOperations.ApplyQuest(endLvl2, QuestId.Perception), "Perception still blocked at level 2");
        Assert(BuildOperations.ApplyQuest(endLvl2, QuestId.Endurance), "Endurance allowed at level 2 ignoring requirements");
        AssertEqual(QuestId.Endurance, BuildOperations.GetBlockingQuest(endLvl2, QuestId.Perception), "Endurance at level 2 still blocks Perception");
        var endLvl3 = new CharacterBuildState { Level = 3 };
        endLvl3.BaseStats[(int)StatId.Intellect] = 1;
        Assert(!BuildOperations.ApplyQuest(endLvl3, QuestId.Endurance), "Endurance blocked at level 3 without normal requirements");

        // New quests: NoobFruitHp, DenPriestHp, NoobFarmerRepair, NoobBenderRepair
        var fruitOk = new CharacterBuildState { Level = 1 };
        Assert(BuildOperations.ApplyQuest(fruitOk, QuestId.NoobFruitHp), "NoobFruitHp allowed at level 1");
        var fruitHigh = new CharacterBuildState { Level = 9 };
        Assert(!BuildOperations.ApplyQuest(fruitHigh, QuestId.NoobFruitHp), "NoobFruitHp blocked at level 9");

        var priestLowLvl = new CharacterBuildState { Level = 15 };
        ForceSkillTo(priestLowLvl, SkillId.Speech, 100);
        Assert(!BuildOperations.ApplyQuest(priestLowLvl, QuestId.DenPriestHp), "DenPriestHp blocked at level 15 (needs > 15)");
        var priestLowSpeech = new CharacterBuildState { Level = 16 };
        ForceSkillTo(priestLowSpeech, SkillId.Speech, 99);
        Assert(!BuildOperations.ApplyQuest(priestLowSpeech, QuestId.DenPriestHp), "DenPriestHp blocked at Speech 99 (needs > 99)");
        var priestOk = new CharacterBuildState { Level = 16 };
        ForceSkillTo(priestOk, SkillId.Speech, 100);
        Assert(BuildOperations.ApplyQuest(priestOk, QuestId.DenPriestHp), "DenPriestHp allowed at level 16 and Speech 100");

        var farmerLow = new CharacterBuildState { Level = 1 };
        Assert(!BuildOperations.ApplyQuest(farmerLow, QuestId.NoobFarmerRepair), "NoobFarmerRepair blocked without 40% Repair");
        ForceSkillTo(farmerLow, SkillId.Repair, 40);
        Assert(BuildOperations.ApplyQuest(farmerLow, QuestId.NoobFarmerRepair), "NoobFarmerRepair allowed at level 1 with 40% Repair");
        var farmerHigh = new CharacterBuildState { Level = 9 };
        ForceSkillTo(farmerHigh, SkillId.Repair, 40);
        Assert(!BuildOperations.ApplyQuest(farmerHigh, QuestId.NoobFarmerRepair), "NoobFarmerRepair blocked at level 9");

        var benderLow = new CharacterBuildState { Level = 1 };
        Assert(!BuildOperations.ApplyQuest(benderLow, QuestId.NoobBenderRepair), "NoobBenderRepair blocked without 30% Speech");
        ForceSkillTo(benderLow, SkillId.Speech, 30);
        var benderReqs = BuildOperations.GetQuestRequirements(benderLow, QuestId.NoobBenderRepair);
        Assert(benderReqs.Any(r => !r.IsChecked && !r.IsBoldDisplayOnly && r.Text == "бутылка пива"), "Bender beer note is underlined display-only");
        Assert(benderReqs.Any(r => !r.IsChecked && r.IsBoldDisplayOnly && r.Text == "Только при ПЕРВОМ диалоге"), "Bender first-dialogue note is bold neutral display-only");
        Assert(BuildOperations.ApplyQuest(benderLow, QuestId.NoobBenderRepair), "NoobBenderRepair allowed at level 1 with 30% Speech");
        var benderHigh = new CharacterBuildState { Level = 9 };
        ForceSkillTo(benderHigh, SkillId.Speech, 30);
        Assert(!BuildOperations.ApplyQuest(benderHigh, QuestId.NoobBenderRepair), "NoobBenderRepair blocked at level 9");

        // +1 AP blocked by INT, level 18, Outdoorsman > 91, Speech 101 (48 kills display-only)
        var apUnmet = BuildOperations.GetUnmetQuestRequirements(low, QuestId.ActionPoints);
        AssertEqual(4, apUnmet.Count, "+1 AP quest must report 4 checked unmet requirements");
        Assert(apUnmet.Any(r => r.Contains("Красноречие 101 или выше")), "+1 AP must require Speech >= 101");
        Assert(!BuildOperations.ApplyQuest(low, QuestId.ActionPoints), "+1 AP blocked when requirements unmet");

        // Brotherhood +50 HP requires level 30, Outdoorsman >= 100 (Enclave tags & NCR karma display-only)
        var hpReqs = BuildOperations.GetQuestRequirements(low, QuestId.BrotherhoodMaxHp);
        Assert(hpReqs.Any(r => !r.IsChecked && r.Text.Contains("50 жетонов Анклава")), "+50 HP lists Enclave tags on its own line");
        Assert(hpReqs.Any(r => !r.IsChecked && r.Text.Contains("минимум 15 кармы НКР")), "+50 HP lists NCR karma underlined");
        Assert(!BuildOperations.ApplyQuest(low, QuestId.BrotherhoodMaxHp), "+50 HP blocked at low level/outdoorsman");

        // Lambada quest (lvl 2..8, STR >= 6, INT >= 3, 0 books read)
        var lambadaLvl1 = new CharacterBuildState { Level = 1 };
        lambadaLvl1.BaseStats[(int)StatId.Strength] = 6;
        lambadaLvl1.BaseStats[(int)StatId.Intellect] = 3;
        Assert(!BuildOperations.ApplyQuest(lambadaLvl1, QuestId.LambadaMedicine), "Lambada blocked at level 1 (requires 2..8)");

        var lambada = new CharacterBuildState { Level = 2 };
        lambada.BaseStats[(int)StatId.Strength] = 6;
        lambada.BaseStats[(int)StatId.Intellect] = 3;
        Assert(BuildOperations.GetQuestRequirements(lambada, QuestId.LambadaMedicine).Any(r => r.IsBoldWarning), "Lambada bold warning flag set");
        Assert(BuildOperations.ReadBookForSkill(lambada, SkillId.SmallGuns) > 0, "Read 1 book");
        Assert(!BuildOperations.ApplyQuest(lambada, QuestId.LambadaMedicine), "Lambada blocked once any book is read");
        BuildOperations.ResetBooks(lambada);
        Assert(BuildOperations.ApplyQuest(lambada, QuestId.LambadaMedicine), "Lambada allowed at lvl 2 with 0 books");
        var lambadaLvl9 = new CharacterBuildState { Level = 9 };
        lambadaLvl9.BaseStats[(int)StatId.Strength] = 6;
        lambadaLvl9.BaseStats[(int)StatId.Intellect] = 3;
        Assert(!BuildOperations.ApplyQuest(lambadaLvl9, QuestId.LambadaMedicine), "Lambada blocked after level 8");

        // San Francisco Captain 3-way mutual exclusion & Speech 110 for Both
        var sf = new CharacterBuildState();
        Assert(BuildOperations.ApplyQuest(sf, QuestId.SfCaptainEnergy), "SF Energy allowed");
        Assert(!BuildOperations.ApplyQuest(sf, QuestId.SfCaptainFirstAid), "SF FirstAid blocked by Energy");
        Assert(!BuildOperations.ApplyQuest(sf, QuestId.SfCaptainBoth), "SF Both blocked by Energy");
        BuildOperations.RemoveQuest(sf, QuestId.SfCaptainEnergy);
        Assert(!BuildOperations.ApplyQuest(sf, QuestId.SfCaptainBoth), "SF Both requires 110 Speech");
        ForceSkillTo(sf, SkillId.Speech, 110);
        Assert(BuildOperations.ApplyQuest(sf, QuestId.SfCaptainBoth), "SF Both allowed at 110 Speech");

        // Valerie quest requires INT > 5, Speech > 89, Outdoorsman > 99, and ActionPoints quest
        var valState = new CharacterBuildState { Level = 20 };
        valState.BaseStats[(int)StatId.Intellect] = 6;
        ForceSkillTo(valState, SkillId.Speech, 101);
        ForceSkillTo(valState, SkillId.Outdoorsman, 100);
        Assert(!BuildOperations.ApplyQuest(valState, QuestId.ValerieSmallRepair), "Valerie blocked without +1 AP quest");
        Assert(BuildOperations.ApplyQuest(valState, QuestId.ActionPoints), "Apply +1 AP quest");
        Assert(BuildOperations.ApplyQuest(valState, QuestId.ValerieSmallRepair), "Valerie allowed after +1 AP quest");

        // ReadMaxBooksForSkills & ResetBooksForSkill helpers
        var booksState = new CharacterBuildState();
        int gainedMulti = BuildOperations.ReadMaxBooksForSkills(booksState, new[] { SkillId.SmallGuns, SkillId.Repair });
        Assert(gainedMulti > 0, "ReadMaxBooksForSkills gained skill points");
        AssertEqual(20, booksState.TotalBooksRead, "Read 10 books for each of 2 selected skills");
        int clearedSmall = BuildOperations.ResetBooksForSkill(booksState, SkillId.SmallGuns);
        AssertEqual(10, clearedSmall, "ResetBooksForSkill cleared 10 SmallGuns books");
        AssertEqual(10, booksState.TotalBooksRead, "10 Repair books remain after toggling off SmallGuns");
        AssertEqual(0, booksState.BooksReadBySkill[(int)SkillId.SmallGuns], "SmallGuns book count is 0");

        // Fallout Hintbook quest: no requirements, +2% to all 18 skills
        var hintState = new CharacterBuildState { Level = 1 };
        var hintBefore = BuildCalculator.Calculate(hintState);
        AssertEqual(0, BuildOperations.GetUnmetQuestRequirements(hintState, QuestId.FalloutHintbook).Count, "FalloutHintbook has no requirements");
        Assert(BuildOperations.ApplyQuest(hintState, QuestId.FalloutHintbook), "Apply FalloutHintbook");
        Assert(!BuildOperations.ApplyQuest(hintState, QuestId.FalloutHintbook), "FalloutHintbook applies only once");
        var hintAfter = BuildCalculator.Calculate(hintState);
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
            AssertEqual(hintBefore.EffectiveSkills[sk] + 2, hintAfter.EffectiveSkills[sk], $"FalloutHintbook +2% on {(SkillId)sk}");

        // ignoreRequirements option bypasses checks, NOT mutual exclusion
        var ignState = new CharacterBuildState { Level = 1 };
        ignState.BaseStats[(int)StatId.Intellect] = 1;
        Assert(BuildOperations.ApplyQuest(ignState, QuestId.Perception, ignoreRequirements: true), "ignoreRequirements allows Perception at lvl 1");
        Assert(!BuildOperations.ApplyQuest(ignState, QuestId.Endurance, ignoreRequirements: true), "ignoreRequirements still enforces NCR mutual exclusion");

        // Living Anatomy (ID 63) requires PER >= 7, INT >= 6, Doctor >= 140
        var perk63 = PerkCatalog.GetById(63);
        AssertEqual(7, perk63.RequiredStats[(int)StatId.Perception], "Living Anatomy requires PER >= 7");
        AssertEqual(6, perk63.RequiredStats[(int)StatId.Intellect], "Living Anatomy requires INT >= 6");
        AssertEqual(140, perk63.RequiredSkills[(int)SkillId.Doctor], "Living Anatomy requires Doctor >= 140");
    }

    private static void TestBuildCodeCodec()
    {
        // 1. Creation-only round-trip
        var creation = new CharacterBuildState();
        Assert(BuildOperations.SetTraits(creation, new[] { TraitId.SmallFrame, TraitId.Finesse }), "Set traits");
        Assert(BuildOperations.SetInitialTaggedSkills(creation, new[] { SkillId.SmallGuns, SkillId.FirstAid, SkillId.Speech }, out _), "Set tags");
        string creationCode = BuildCodeCodec.Encode(creation);
        Assert(!creationCode.Contains('0') && !creationCode.Contains('O') && !creationCode.Contains('1') && !creationCode.Contains('I'), "Alphabet excludes 0/O/1/I");
        Assert(BuildCodeCodec.TryDecode(creationCode.ToLowerInvariant().Replace("-", " "), out var decCreation, out var err) && decCreation != null, err ?? "Decode normalized creation code");
        AssertEqual(creation.Level, decCreation!.Level, "Creation level preserved");
        AssertEqual(creation.FreeStatPoints, decCreation.FreeStatPoints, "Creation free stat points preserved");
        AssertEqual(2, decCreation.SelectedTraits.Count, "Creation traits preserved");
        AssertEqual(3, decCreation.InitialTaggedSkills.Count, "Creation tags preserved");

        // 2. Full level-36 build with perks (incl. Tag 77), books, chips, quests (incl. FalloutHintbook), radio quests, and manual SP
        var session = CreateValidSession(
            statAdjustments: new[] { -2, +2, +5, -4, +1, +2, +1 },
            traits: new[] { TraitId.FastShot, TraitId.BloodyMess },
            tags: new[] { SkillId.BigGuns, SkillId.FirstAid, SkillId.Doctor });
        while (session.Player.Level < GameConstants.MaxLevel)
            session.LevelUp();
        while (session.Computed.GetSkill(SkillId.Doctor) < 140)
            Assert(BuildOperations.RaiseSkill(session.Player, SkillId.Doctor), "Raise Doctor");
        Assert(session.TrySelectPerk(63, null, out err), err ?? "Select Living Anatomy");
        Assert(session.TrySelectPerk(GameConstants.PerkIdTag, SkillId.Repair, out err), err ?? "Select Tag 77");
        BuildOperations.ReadAllBooks(session.Player);
        BuildOperations.ApplyAllChips(session.Player);
        Assert(BuildOperations.ApplyQuest(session.Player, QuestId.FalloutHintbook), "Apply FalloutHintbook");
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_hp", out _), "Apply rq_hp");
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_big_guns", out _), "Apply rq_big_guns");
        while (BuildOperations.RaiseSkill(session.Player, SkillId.BigGuns)) { }

        string fullCode = BuildCodeCodec.Encode(session.Player);
        Assert(BuildCodeCodec.TryDecode(fullCode, out var decFull, out err) && decFull != null, err ?? "Decode full lvl-36 code");
        var origCalc = BuildCalculator.Calculate(session.Player);
        var decCalc = BuildCalculator.Calculate(decFull!);
        AssertEqual(session.Player.Level, decFull!.Level, "Full level preserved");
        AssertEqual(session.Player.FreeSkillPoints, decFull.FreeSkillPoints, "Full free SP preserved");
        AssertEqual(session.Player.TotalBooksRead, decFull.TotalBooksRead, "Full books count preserved");
        AssertEqual(session.Player.AppliedChipIds.Count, decFull.AppliedChipIds.Count, "All 18 chips preserved");
        Assert(decFull.AppliedQuestIds.Contains(QuestId.FalloutHintbook), "FalloutHintbook quest preserved");
        Assert(decFull.AppliedRadioQuestIds.Contains("rq_big_guns"), "Radio quest preserved");
        AssertEqual(SkillId.Repair, decFull.ExtraTaggedSkill, "4th tag preserved");
        AssertEqual(origCalc.GetParam(ParamId.MaxHp), decCalc.GetParam(ParamId.MaxHp), "Reconstructed MaxHp matches exactly");
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
            AssertEqual(origCalc.EffectiveSkills[sk], decCalc.EffectiveSkills[sk], $"Reconstructed skill {(SkillId)sk} matches");

        // 3. Boundary values (min stats/lvl 1, max stats 10/lvl 36)
        var boundsState = new CharacterBuildState { Level = 1, FreeStatPoints = 33 };
        Array.Fill(boundsState.BaseStats, GameConstants.MinCreationStat);
        string minCode = BuildCodeCodec.Encode(boundsState);
        Assert(BuildCodeCodec.TryDecode(minCode, out var decMin, out err) && decMin != null, err ?? "Decode min boundary");
        Assert(decMin!.BaseStats.All(v => v == GameConstants.MinCreationStat), "Min base stats preserved");

        var maxState = new CharacterBuildState { Level = GameConstants.MaxLevel, FreeStatPoints = 0 };
        Array.Fill(maxState.BaseStats, GameConstants.MaxCreationStat);
        string maxCode = BuildCodeCodec.Encode(maxState);
        Assert(BuildCodeCodec.TryDecode(maxCode, out var decMax, out err) && decMax != null, err ?? "Decode max boundary");
        Assert(decMax!.BaseStats.All(v => v == GameConstants.MaxCreationStat), "Max base stats preserved");

        // 4. Single-character mutation & invalid characters rejected safely
        char[] chars = fullCode.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '-') continue;
            char orig = chars[i];
            int idx = BuildCodeCodec.Alphabet.IndexOf(orig);
            chars[i] = BuildCodeCodec.Alphabet[(idx + 1) % BuildCodeCodec.Alphabet.Length];
            Assert(!BuildCodeCodec.TryDecode(new string(chars), out _, out var mutErr) && !string.IsNullOrEmpty(mutErr), $"Single-char mutation at {i} must fail checksum");
            chars[i] = orig;
        }
        Assert(!BuildCodeCodec.TryDecode("AAAA-0000-IIII", out _, out _), "Forbidden characters 0/I rejected");
        Assert(!BuildCodeCodec.TryDecode("", out _, out _), "Empty code rejected");
        Assert(!BuildCodeCodec.TryDecode("AB", out _, out _), "Truncated code rejected");

        // 5. Legacy schema v0 decoding
        string v0Code = BuildCodeCodec.Encode(session.Player, BuildCodeCodec.LegacySchemaVersionV0);
        Assert(BuildCodeCodec.TryDecode(v0Code, out var decV0, out err) && decV0 != null, err ?? "Decode legacy v0 code");
        AssertEqual(session.Player.Level, decV0!.Level, "Legacy v0 level preserved");
        Assert(!decV0.AppliedQuestIds.Contains(QuestId.FalloutHintbook), "Legacy v0 does not contain v1-only FalloutHintbook quest");
        AssertEqual(180, decV0.TotalBooksRead, "Legacy v0 explicit books preserved");
    }

    private static void TestUnarmedMeleeDamageBonus()
    {
        AssertEqual(0, BuildCalculator.ComputeUnarmedMeleeBonus(0), "Unarmed 0 -> +0");
        AssertEqual(0, BuildCalculator.ComputeUnarmedMeleeBonus(9), "Unarmed 9 -> +0");
        AssertEqual(1, BuildCalculator.ComputeUnarmedMeleeBonus(10), "Unarmed 10 -> +1");
        AssertEqual(5, BuildCalculator.ComputeUnarmedMeleeBonus(50), "Unarmed 50 -> +5");
        AssertEqual(28, BuildCalculator.ComputeUnarmedMeleeBonus(280), "Unarmed 280 -> +28");
        AssertEqual(29, BuildCalculator.ComputeUnarmedMeleeBonus(290), "Unarmed 290 -> +29");
        AssertEqual(29, BuildCalculator.ComputeUnarmedMeleeBonus(299), "Unarmed 299 -> +29");
        AssertEqual(31, BuildCalculator.ComputeUnarmedMeleeBonus(300), "Unarmed 300 -> +31 (+2 on final 290->300 step)");

        // Creation: STR=5, AGI=5 (5 free points spent in INT=10), tagged Unarmed -> 30 + 2*(5+5) + 20 = 70%
        var session = CreateValidSession(
            statAdjustments: new[] { 0, 0, 0, 0, +5, 0, 0 },
            tags: new[] { SkillId.Unarmed, SkillId.SmallGuns, SkillId.FirstAid });
        var baseCalc = session.Computed;
        AssertEqual(70, baseCalc.GetSkill(SkillId.Unarmed), "Tagged base Unarmed = 70%");
        AssertEqual(8, baseCalc.GetParam(ParamId.MeleeDamage), "MeleeDamage = 1 (STR 5) + 7 (Unarmed 70%)");

        // Books on Unarmed -> MeleeDamage increases; resetting books restores exact pre-book MeleeDamage
        int bookGain = BuildOperations.ReadMaxBooksForSkill(session.Player, SkillId.Unarmed);
        Assert(bookGain > 0, "Books on Unarmed gave positive gain");
        var afterBooks = session.Computed;
        AssertEqual(
            1 + BuildCalculator.ComputeUnarmedMeleeBonus(afterBooks.GetSkill(SkillId.Unarmed)),
            afterBooks.GetParam(ParamId.MeleeDamage),
            "MeleeDamage reflects Unarmed after reading books");

        BuildOperations.ResetBooksForSkill(session.Player, SkillId.Unarmed);
        AssertEqual(70, session.Computed.GetSkill(SkillId.Unarmed), "Unarmed restored to 70% after per-skill book reset");
        AssertEqual(8, session.Computed.GetParam(ParamId.MeleeDamage), "MeleeDamage restored to 8 after per-skill book reset");

        // Re-read books, level up to 36, raise to 290 and 300, then test lowering, book reset, and level rollback
        BuildOperations.ReadMaxBooksForSkill(session.Player, SkillId.Unarmed);
        while (session.Player.Level < GameConstants.MaxLevel)
            Assert(session.LevelUp(), "LevelUp");

        while (session.Computed.GetSkill(SkillId.Unarmed) < 290)
            Assert(BuildOperations.RaiseSkill(session.Player, SkillId.Unarmed), "Raise Unarmed toward 290");
        var at290 = session.Computed;
        AssertEqual(290, at290.GetSkill(SkillId.Unarmed), "Unarmed reached 290");
        AssertEqual(30, at290.GetParam(ParamId.MeleeDamage), "MeleeDamage at Unarmed 290 = 1 + 29 = 30");

        while (session.Computed.GetSkill(SkillId.Unarmed) < 300)
            Assert(BuildOperations.RaiseSkill(session.Player, SkillId.Unarmed), "Raise Unarmed toward 300");
        var at300 = session.Computed;
        AssertEqual(300, at300.GetSkill(SkillId.Unarmed), "Unarmed reached 300");
        AssertEqual(32, at300.GetParam(ParamId.MeleeDamage), "MeleeDamage gains +2 from 290 to 300 (30 -> 32)");

        // Lower back from 300 to 290 -> MeleeDamage drops by 2
        while (session.Computed.GetSkill(SkillId.Unarmed) > 290)
            Assert(BuildOperations.LowerSkill(session.Player, SkillId.Unarmed), "Lower Unarmed back to 290");
        AssertEqual(290, session.Computed.GetSkill(SkillId.Unarmed), "Unarmed lowered to 290");
        AssertEqual(30, session.Computed.GetParam(ParamId.MeleeDamage), "MeleeDamage drops back to 30 at 290");

        // Raise back to 300, then ResetBooks -> Unarmed and MeleeDamage drop consistently; re-read restores 300/+32
        while (session.Computed.GetSkill(SkillId.Unarmed) < 300)
            Assert(BuildOperations.RaiseSkill(session.Player, SkillId.Unarmed), "Raise Unarmed back to 300");
        AssertEqual(32, session.Computed.GetParam(ParamId.MeleeDamage), "MeleeDamage at 300 before book reset");

        BuildOperations.ResetBooks(session.Player);
        var afterResetBooks = session.Computed;
        AssertEqual(
            1 + BuildCalculator.ComputeUnarmedMeleeBonus(afterResetBooks.GetSkill(SkillId.Unarmed)),
            afterResetBooks.GetParam(ParamId.MeleeDamage),
            "MeleeDamage matches lowered Unarmed after ResetBooks");
        Assert(afterResetBooks.GetParam(ParamId.MeleeDamage) < 32, "MeleeDamage dropped after ResetBooks");

        BuildOperations.ReadMaxBooksForSkill(session.Player, SkillId.Unarmed);
        AssertEqual(300, session.Computed.GetSkill(SkillId.Unarmed), "Unarmed restored to 300 after re-reading books");
        AssertEqual(32, session.Computed.GetParam(ParamId.MeleeDamage), "MeleeDamage restored to 32 after re-reading books");

        // Radio quest +35 Unarmed and removal, plus LevelDown / ResetProgressionKeepCreation
        Assert(BuildOperations.ApplyRadioQuest(session.Player, "rq_unarmed", out var rqErr), rqErr ?? "Apply rq_unarmed");
        Assert(BuildOperations.RemoveRadioQuest(session.Player, "rq_unarmed", out rqErr), rqErr ?? "Remove rq_unarmed");
        AssertEqual(32, session.Computed.GetParam(ParamId.MeleeDamage), "MeleeDamage intact after rq_unarmed add/remove");

        Assert(session.LevelDown(), "LevelDown from 36");
        AssertEqual(
            1 + BuildCalculator.ComputeUnarmedMeleeBonus(session.Computed.GetSkill(SkillId.Unarmed)),
            session.Computed.GetParam(ParamId.MeleeDamage),
            "MeleeDamage consistent after LevelDown");

        session.ResetProgressionKeepCreation();
        AssertEqual(70, session.Computed.GetSkill(SkillId.Unarmed), "Unarmed restored to 70% on ResetProgressionKeepCreation");
        AssertEqual(8, session.Computed.GetParam(ParamId.MeleeDamage), "MeleeDamage restored to 8 on ResetProgressionKeepCreation");
    }

    private static void TestGoodNaturedNegativeSkillClamping()
    {
        // Creation tab: GoodNatured + AGI=1 produces negative combat skills (-18% BigGuns/EnergyWeapons, -16% Throwing, -11% SmallGuns)
        var session = new BuildSession();
        Assert(BuildOperations.SetTraits(session.Player, new[] { TraitId.GoodNatured }), "Set GoodNatured");
        while (BuildOperations.ChangeBaseStat(session.Player, StatId.Agility, false)) { }
        for (int i = 0; i < 9; i++)
        {
            if (!BuildOperations.ChangeBaseStat(session.Player, StatId.Intellect, true))
                break;
        }
        // Spend remaining free stat points on Luck so creation is valid
        while (session.Player.FreeStatPoints > 0)
            Assert(BuildOperations.ChangeBaseStat(session.Player, StatId.Luck, true), "Spend remaining stat point on Luck");
        Assert(BuildOperations.SetInitialTaggedSkills(session.Player, new[] { SkillId.FirstAid, SkillId.Doctor, SkillId.Speech }, out _), "Set tags");

        var creationCalc = session.Computed;
        AssertEqual(-18, creationCalc.GetSkill(SkillId.BigGuns), "Creation shows negative BigGuns (-18%)");
        AssertEqual(-18, creationCalc.GetSkill(SkillId.EnergyWeapons), "Creation shows negative EnergyWeapons (-18%)");
        AssertEqual(-16, creationCalc.GetSkill(SkillId.Throwing), "Creation shows negative Throwing (-16%)");
        AssertEqual(-11, creationCalc.GetSkill(SkillId.SmallGuns), "Creation shows negative SmallGuns (-11%)");

        // Switching to Progression zeroes all negative skills immediately
        session.SaveCreationBaseline();
        Assert(session.EnterProgressionFromCreation(out var errors), $"Enter progression: {string.Join("; ", errors)}");
        var progCalc = session.Computed;
        AssertEqual(0, progCalc.GetSkill(SkillId.BigGuns), "Progression zeroes BigGuns to 0%");
        AssertEqual(0, progCalc.GetSkill(SkillId.EnergyWeapons), "Progression zeroes EnergyWeapons to 0%");
        AssertEqual(0, progCalc.GetSkill(SkillId.Throwing), "Progression zeroes Throwing to 0%");
        AssertEqual(0, progCalc.GetSkill(SkillId.SmallGuns), "Progression zeroes SmallGuns to 0%");

        // Raising manually and reading books in Progression starts from 0% (not from -18%)
        Assert(session.LevelUp(), "LevelUp to 2");
        Assert(BuildOperations.RaiseSkill(session.Player, SkillId.Throwing), "Raise Throwing from 0%");
        AssertEqual(1, session.Computed.GetSkill(SkillId.Throwing), "Throwing raises cleanly from 0% to 1%");
        int bookGain = BuildOperations.ReadBookForSkill(session.Player, SkillId.SmallGuns);
        AssertEqual(6, bookGain, "Reading book on clamped 0% SmallGuns grants +6%");
        AssertEqual(6, session.Computed.GetSkill(SkillId.SmallGuns), "SmallGuns becomes 6% after 1 book");

        // Build code round-trip preserves clamped progression skills
        string code = BuildCodeCodec.Encode(session.Player);
        Assert(BuildCodeCodec.TryDecode(code, out var decoded, out var decErr) && decoded != null, decErr ?? "Decode build code");
        var decCalc = BuildCalculator.Calculate(decoded!);
        AssertEqual(0, decCalc.GetSkill(SkillId.BigGuns), "Decoded BigGuns stays 0%");
        AssertEqual(1, decCalc.GetSkill(SkillId.Throwing), "Decoded Throwing stays 1%");
        AssertEqual(6, decCalc.GetSkill(SkillId.SmallGuns), "Decoded SmallGuns stays 6%");

        // Returning to Creation restores negative display
        session.ResetToCreationBaseline();
        AssertEqual(-18, session.Computed.GetSkill(SkillId.BigGuns), "Returning to creation shows -18% BigGuns again");
    }
}
