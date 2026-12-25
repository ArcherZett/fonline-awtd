using System.Text;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.Core.Persistence;

/// <summary>
/// Compact bit-packed build code codec with schema versioning, unambiguous 32-char alphabet
/// (no 0/O/1/I), hyphen-grouped blocks, and CRC-5 (x^5 + x^2 + 1) trailing check symbol.
///
/// Format: XXXXXX-XXXXXX-... (6-char blocks separated by '-').
/// Note: 8x6 = 48 chars (235 payload bits) fits creation/early builds, while a full lossless
/// level-36 build with 12 perks (incl. TakenAtLevel), books, and manual SP runs uses more bits
/// and naturally expands to additional 6-char blocks without losing any data.
///
/// Schema v1 bit layout (MSB-first within each field, packed tightly into 5-bit symbols):
///   SchemaVersion         :  3 bits  (0..7; current = 1, legacy v0 = 0)
///   ProgressionStarted    :  1 bit   (0 = creation, 1 = progression)
///   Level - 1             :  6 bits  (0..63; covers 1..36)
///   FreeStatPoints        :  6 bits  (0..63; covers 0..63)
///   BaseStats[0..6] - 1   : 28 bits  (7 x 4 bits; covers 1..10)
///   TraitSlot[0..1]       : 10 bits  (2 x 5 bits; 0..15 = TraitId, 31 = none)
///   InitialTag[0..2]      : 15 bits  (3 x 5 bits; 0..17 = SkillId, 31 = none)
///   ExtraTag              :  5 bits  (0..17 = SkillId, 31 = none)
///   AppliedChipsMask      : 18 bits  (1 bit per ChipId 0..17)
///   AppliedQuestsMask     : 15 bits  (1 bit per QuestId 0..14; legacy v0 = 14 bits 0..13)
///   RadioIndependenceMask :  7 bits  (hp, crit, carry, heal, anticrit, melee, sp)
///   RadioCombatSlot       :  3 bits  (0=none, 1..5=small/big/energy/throwing/unarmed)
///   RadioMedicineSlot     :  2 bits  (0=none, 1=first_aid, 2=doctor)
///   RadioCraftSlot        :  2 bits  (0=none, 1=repair, 2=outdoorsman)
///   RadioStealthTechSlot  :  2 bits  (0=none, 1=traps, 2=lockpick)
///   PendingPerkPoints     :  4 bits  (0..15; covers 0..12)
///   FreeSkillPoints       : 11 bits  (0..2047)
///   SelectedPerksCount    :  4 bits  (0..15; covers 0..12)
///   SelectedPerks[i]      : 13 bits  (PerkId: 7 bits 0..85, TakenAtLevel-1: 6 bits 0..35)
///   BooksMode (v1+)       :  2 bits  (0=all 0, 1=all 10, 2=all 15, 3=explicit 18x4 bits)
///   BooksReadBySkill[18]  : 0 or 72  (18 x 4 bits, 0..15; legacy v0 always stores 72 bits)
///   ManualSkillsMask      : 18 bits  (1 bit per SkillId 0..17)
///   Per active skill:
///     RunCount            :  3 bits  (1..7 coalesced runs)
///     Run[j]              : 12 bits  (WasTagged: 1, AfterPerks: 1, CostPaid: 10 bits 0..1023)
/// Schema v2 bit layout (extends v1 with purchased bonuses, quest purchase modes, and level-2 Endurance flag; cost is recalculated on load):
///   SchemaVersion          :  3 bits  (0..7; current = 2, legacy v1 = 1, legacy v0 = 0)
///   ... (same v1 fields) ...
///   PurchasedIndepMask (v2):  6 bits  (hp, crit, anticrit, carry, heal, sp)
///   PurchasedDefMelee  (v2):  2 bits  (0=none, 1=resists, 2=melee)
///   PurchasedCombat    (v2):  3 bits  (0=none, 1..5=small/big/energy/throwing/unarmed)
///   PurchasedMedicine  (v2):  2 bits  (0=none, 1=first_aid, 2=doctor)
///   PurchasedRepair    (v2):  3 bits  (0..6 steps of +50)
///   PurchasedLockpick  (v2):  3 bits  (0..6 steps of +50)
///   PurchasedQuests    (v2):  3 bits  (Perception, Endurance, ActionPoints)
///   EnduranceAtLevel2  (v2):  1 bit   (1 if Endurance applied at level 2)
///   Padding                :  0..4 zero bits to align to 5-bit symbol boundary
///   CheckSymbol            :  1 char  (5-bit CRC-5, poly 0x25, seed 0x1F)
/// Schema v4 bit layout (extends v3 with Mutation fields; cost recalculated on load):
///   SelectedMutation       :  3 bits  (0..7 = MutationType)
///   GhoulOnJet             :  1 bit   (0/1)
///   RobotPurchasedCombat   :  2 bits  (0=none, 1=SmallGuns, 2=BigGuns, 3=EnergyWeapons)
/// Schema v5 bit layout (extends v4 with rq_traps/pb_traps in combat slots and repeatable +6 radio skill steps):
///   RadioCombatSlot        :  3 bits  (0=none, 1..6=small/big/energy/throwing/unarmed/traps)
///   PurchasedCombat        :  3 bits  (0=none, 1..6=small/big/energy/throwing/unarmed/traps)
///   RadioRepairSteps       :  6 bits  (0..50 steps of +6 flat)
///   RadioLockpickSteps     :  6 bits  (0..50 steps of +6 flat)
///   RadioOutdoorsmanSteps  :  6 bits  (0..50 steps of +6 flat)
/// Schema v6 bit layout (extends v5 with 16th quest bit QuestId.NewRenoLockpick):
///   AppliedQuestsMask      : 16 bits  (legacy v1..v5 = 15 bits, legacy v0 = 14 bits)
/// </summary>
public static class BuildCodeCodec
{
    public const int CurrentSchemaVersion = 6;
    public const int LegacySchemaVersionV5 = 5;
    public const int LegacySchemaVersionV4 = 4;
    public const int LegacySchemaVersionV3 = 3;
    public const int LegacySchemaVersionV2 = 2;
    public const int LegacySchemaVersionV1 = 1;
    public const int LegacySchemaVersionV0 = 0;
    public const int BlockSize = 6;
    public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"; // 32 chars, no 0/O/1/I
    private const int Crc5Poly = 0x25; // x^5 + x^2 + 1
    private const int Crc5Seed = 0x1F;
    private const int NoneSlot5 = 31;
    private const int MaxManualRunsPerSkill = 7;

    private static readonly int[] AlphabetReverse = BuildReverseAlphabet();

    private static readonly string[] RadioIndependentIds =
    {
        "rq_hp",
        "rq_crit",
        "rq_carry",
        "rq_heal",
        "rq_anticrit",
        "rq_melee",
        "rq_sp"
    };

    private static readonly string?[] RadioCombatIds =
    {
        null, "rq_small_guns", "rq_big_guns", "rq_energy", "rq_throwing", "rq_unarmed", "rq_traps"
    };

    private static readonly string?[] RadioMedicineIds =
    {
        null, "rq_first_aid", "rq_doctor"
    };

    private static readonly string?[] RadioCraftIds =
    {
        null, "rq_repair", "rq_outdoorsman"
    };

    private static readonly string?[] RadioStealthTechIds =
    {
        null, "rq_traps", "rq_lockpick"
    };

    private static readonly string[] PurchasedIndependentIds =
    {
        "pb_hp",
        "pb_crit",
        "pb_anticrit",
        "pb_carry",
        "pb_heal",
        "pb_sp"
    };

    private static readonly string?[] PurchasedDefMeleeIds =
    {
        null, "pb_resists", "pb_melee"
    };

    private static readonly string?[] PurchasedCombatIds =
    {
        null, "pb_small_guns", "pb_big_guns", "pb_energy", "pb_throwing", "pb_unarmed", "pb_traps"
    };

    private static readonly string?[] PurchasedMedicineIds =
    {
        null, "pb_first_aid", "pb_doctor"
    };

    private static readonly QuestId[] PurchasableQuestOrder =
    {
        QuestId.Perception,
        QuestId.Endurance,
        QuestId.ActionPoints
    };

    public static string Encode(CharacterBuildState state, int schemaVersion = CurrentSchemaVersion)
    {
        if (state == null)
            throw new ArgumentNullException(nameof(state));
        if (schemaVersion is not (CurrentSchemaVersion or LegacySchemaVersionV5 or LegacySchemaVersionV4 or LegacySchemaVersionV3 or LegacySchemaVersionV2 or LegacySchemaVersionV1 or LegacySchemaVersionV0))
            throw new ArgumentOutOfRangeException(nameof(schemaVersion), $"Неподдерживаемая версия схемы: {schemaVersion}.");

        var writer = new BitWriter();

        writer.WriteBits(schemaVersion, 3);
        writer.WriteBits(state.ProgressionStarted ? 1 : 0, 1);
        writer.WriteBits(Math.Clamp(state.Level, GameConstants.MinLevel, GameConstants.MaxLevel) - 1, 6);
        writer.WriteBits(Math.Clamp(state.FreeStatPoints, 0, 63), 6);

        for (int s = 0; s < GameConstants.StatCount; s++)
        {
            int raw = (state.BaseStats != null && s < state.BaseStats.Length) ? state.BaseStats[s] : GameConstants.StartingStatValue;
            writer.WriteBits(Math.Clamp(raw, GameConstants.MinCreationStat, GameConstants.MaxCreationStat) - 1, 4);
        }

        for (int t = 0; t < GameConstants.MaxTraits; t++)
        {
            int val = t < state.SelectedTraits.Count
                ? Math.Clamp((int)state.SelectedTraits[t], 0, GameConstants.TraitCount - 1)
                : NoneSlot5;
            writer.WriteBits(val, 5);
        }

        for (int k = 0; k < GameConstants.InitialTagCount; k++)
        {
            int val = k < state.InitialTaggedSkills.Count
                ? Math.Clamp((int)state.InitialTaggedSkills[k], 0, GameConstants.SkillCount - 1)
                : NoneSlot5;
            writer.WriteBits(val, 5);
        }

        int extraTag = state.ExtraTaggedSkill.HasValue
            ? Math.Clamp((int)state.ExtraTaggedSkill.Value, 0, GameConstants.SkillCount - 1)
            : NoneSlot5;
        writer.WriteBits(extraTag, 5);

        int chipsMask = 0;
        for (int i = 0; i < state.AppliedChipIds.Count; i++)
        {
            int idx = (int)state.AppliedChipIds[i];
            if (idx >= 0 && idx < GameConstants.ChipCount)
                chipsMask |= 1 << idx;
        }
        writer.WriteBits(chipsMask, GameConstants.ChipCount);

        int questBitCount = schemaVersion == LegacySchemaVersionV0 ? 14 : (schemaVersion <= LegacySchemaVersionV5 ? 15 : GameConstants.QuestCount);
        int questsMask = 0;
        for (int i = 0; i < state.AppliedQuestIds.Count; i++)
        {
            int idx = (int)state.AppliedQuestIds[i];
            if (idx >= 0 && idx < questBitCount)
                questsMask |= 1 << idx;
        }
        writer.WriteBits(questsMask, questBitCount);

        int radioIndepMask = 0;
        for (int i = 0; i < RadioIndependentIds.Length; i++)
        {
            if (state.AppliedRadioQuestIds.Contains(RadioIndependentIds[i]))
                radioIndepMask |= 1 << i;
        }
        writer.WriteBits(radioIndepMask, 7);
        writer.WriteBits(FindRadioSlotIndex(state.AppliedRadioQuestIds, RadioCombatIds), 3);
        writer.WriteBits(FindRadioSlotIndex(state.AppliedRadioQuestIds, RadioMedicineIds), 2);
        if (schemaVersion <= LegacySchemaVersionV4)
        {
            writer.WriteBits(FindRadioSlotIndex(state.AppliedRadioQuestIds, RadioCraftIds), 2);
            writer.WriteBits(FindRadioSlotIndex(state.AppliedRadioQuestIds, RadioStealthTechIds), 2);
        }

        writer.WriteBits(Math.Clamp(state.PendingPerkPoints, 0, 15), 4);
        writer.WriteBits(Math.Clamp(state.FreeSkillPoints, 0, 2047), 11);

        int perkCount = Math.Min(state.SelectedPerks.Count, GameConstants.MaxSelectedPerks);
        writer.WriteBits(perkCount, 4);
        for (int i = 0; i < perkCount; i++)
        {
            var entry = state.SelectedPerks[i];
            writer.WriteBits(Math.Clamp(entry.PerkId, 0, GameConstants.ExpectedPerkCount - 1), 7);
            writer.WriteBits(Math.Clamp(entry.TakenAtLevel, GameConstants.MinLevel, GameConstants.MaxLevel) - 1, 6);
        }

        if (schemaVersion == LegacySchemaVersionV0)
        {
            for (int sk = 0; sk < GameConstants.SkillCount; sk++)
            {
                int count = (state.BooksReadBySkill != null && sk < state.BooksReadBySkill.Length) ? state.BooksReadBySkill[sk] : 0;
                writer.WriteBits(Math.Clamp(count, 0, 15), 4);
            }
        }
        else
        {
            int booksMode = DetectBooksMode(state.BooksReadBySkill);
            writer.WriteBits(booksMode, 2);
            if (booksMode == 3)
            {
                for (int sk = 0; sk < GameConstants.SkillCount; sk++)
                {
                    int count = (state.BooksReadBySkill != null && sk < state.BooksReadBySkill.Length) ? state.BooksReadBySkill[sk] : 0;
                    writer.WriteBits(Math.Clamp(count, 0, 15), 4);
                }
            }
        }

        var skillRuns = new List<(bool WasTagged, bool AfterPerks, int CostPaid)>?[GameConstants.SkillCount];
        int manualMask = 0;
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            if (state.ManualSkillSteps == null || sk >= state.ManualSkillSteps.Count)
                continue;
            var runs = CoalesceManualSteps(state.ManualSkillSteps[sk]);
            if (runs.Count > 0)
            {
                manualMask |= 1 << sk;
                skillRuns[sk] = runs;
            }
        }
        writer.WriteBits(manualMask, GameConstants.SkillCount);

        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            var runs = skillRuns[sk];
            if (runs == null || runs.Count == 0)
                continue;
            writer.WriteBits(runs.Count, 3);
            for (int r = 0; r < runs.Count; r++)
            {
                writer.WriteBits(runs[r].WasTagged ? 1 : 0, 1);
                writer.WriteBits(runs[r].AfterPerks ? 1 : 0, 1);
                writer.WriteBits(Math.Clamp(runs[r].CostPaid, 0, 1023), 10);
            }
        }

        if (schemaVersion >= LegacySchemaVersionV2)
        {
            var pbIds = state.PurchasedBonusIds ?? new List<string>();
            int pbIndepMask = 0;
            for (int i = 0; i < PurchasedIndependentIds.Length; i++)
            {
                if (pbIds.Contains(PurchasedIndependentIds[i]))
                    pbIndepMask |= 1 << i;
            }
            writer.WriteBits(pbIndepMask, 6);
            writer.WriteBits(FindRadioSlotIndex(pbIds, PurchasedDefMeleeIds), 2);
            writer.WriteBits(FindRadioSlotIndex(pbIds, PurchasedCombatIds), 3);
            writer.WriteBits(FindRadioSlotIndex(pbIds, PurchasedMedicineIds), 2);
            writer.WriteBits(Math.Clamp(state.PurchasedRepairSteps, 0, 7), 3);
            writer.WriteBits(Math.Clamp(state.PurchasedLockpickSteps, 0, 7), 3);

            int purchasedQuestMask = 0;
            if (state.PurchasedQuestIds != null)
            {
                for (int i = 0; i < PurchasableQuestOrder.Length; i++)
                {
                    if (state.PurchasedQuestIds.Contains(PurchasableQuestOrder[i]))
                        purchasedQuestMask |= 1 << i;
                }
            }
            writer.WriteBits(purchasedQuestMask, 3);

            bool endAtLvl2 = state.AppliedQuestIds != null
                && state.AppliedQuestIds.Contains(QuestId.Endurance)
                && state.QuestAppliedLevels != null
                && state.QuestAppliedLevels.TryGetValue(QuestId.Endurance, out int endLvl)
                && endLvl == 2;
            writer.WriteBits(endAtLvl2 ? 1 : 0, 1);
        }

        if (schemaVersion >= LegacySchemaVersionV3)
        {
            writer.WriteBits(Math.Clamp(state.HolodiskSteps, 0, GameConstants.MaxHolodiskSteps), 4);
        }

        if (schemaVersion >= LegacySchemaVersionV4)
        {
            writer.WriteBits(Math.Clamp((int)state.SelectedMutation, 0, 7), 3);
            writer.WriteBits(state.GhoulOnJet ? 1 : 0, 1);
            int robotSkillCode = state.RobotPurchasedCombatSkill switch
            {
                SkillId.SmallGuns => 1,
                SkillId.BigGuns => 2,
                SkillId.EnergyWeapons => 3,
                _ => 0
            };
            writer.WriteBits(robotSkillCode, 2);
        }

        if (schemaVersion >= LegacySchemaVersionV5)
        {
            writer.WriteBits(Math.Clamp(state.RadioRepairSteps, 0, GameConstants.MaxRadioRepeatableSteps), 6);
            writer.WriteBits(Math.Clamp(state.RadioLockpickSteps, 0, GameConstants.MaxRadioRepeatableSteps), 6);
            writer.WriteBits(Math.Clamp(state.RadioOutdoorsmanSteps, 0, GameConstants.MaxRadioRepeatableSteps), 6);
        }

        int[] dataSymbols = writer.To5BitSymbols();
        int check = ComputeCheckSymbol(dataSymbols);

        var sb = new StringBuilder(dataSymbols.Length + 1 + dataSymbols.Length / BlockSize);
        for (int i = 0; i < dataSymbols.Length; i++)
        {
            if (i > 0 && (i % BlockSize) == 0)
                sb.Append('-');
            sb.Append(Alphabet[dataSymbols[i]]);
        }
        if (dataSymbols.Length > 0 && (dataSymbols.Length % BlockSize) == 0)
            sb.Append('-');
        sb.Append(Alphabet[check]);
        return sb.ToString();
    }

    public static bool TryDecode(string? code, out CharacterBuildState? state, out string? error)
    {
        state = null;
        error = null;

        if (string.IsNullOrWhiteSpace(code))
        {
            error = "Введите код билда.";
            return false;
        }

        var normalized = new StringBuilder(code.Length);
        for (int i = 0; i < code.Length; i++)
        {
            char ch = code[i];
            if (ch == '-' || char.IsWhiteSpace(ch))
                continue;
            normalized.Append(char.ToUpperInvariant(ch));
        }

        if (normalized.Length < 4)
        {
            error = "Код билда слишком короткий.";
            return false;
        }

        int[] allSymbols = new int[normalized.Length];
        for (int i = 0; i < normalized.Length; i++)
        {
            char ch = normalized[i];
            int idx = ch < 128 ? AlphabetReverse[ch] : -1;
            if (idx < 0)
            {
                error = $"Недопустимый символ «{ch}» в коде билда (допустимы 2–9 и латинские буквы без I и O).";
                return false;
            }
            allSymbols[i] = idx;
        }

        int dataLen = allSymbols.Length - 1;
        var dataSpan = allSymbols.AsSpan(0, dataLen);
        int expectedCheck = ComputeCheckSymbol(dataSpan);
        int actualCheck = allSymbols[dataLen];
        if (actualCheck != expectedCheck)
        {
            error = "Ошибка контрольной суммы: код билда повреждён или содержит опечатку.";
            return false;
        }

        var reader = new BitReader(dataSpan);

        if (!reader.TryReadBits(3, out int schemaVersion))
        {
            error = "Не удалось прочитать версию схемы кода билда.";
            return false;
        }

        if (schemaVersion is not (CurrentSchemaVersion or LegacySchemaVersionV5 or LegacySchemaVersionV4 or LegacySchemaVersionV3 or LegacySchemaVersionV2 or LegacySchemaVersionV1 or LegacySchemaVersionV0))
        {
            error = $"Неподдерживаемая версия схемы кода билда: {schemaVersion}.";
            return false;
        }

        if (!reader.TryReadBits(1, out int progFlag)
            || !reader.TryReadBits(6, out int levelMinus1)
            || !reader.TryReadBits(6, out int freeStatPoints))
        {
            error = "Код билда обрезан (заголовок).";
            return false;
        }

        int level = levelMinus1 + 1;
        if (level < GameConstants.MinLevel || level > GameConstants.MaxLevel)
        {
            error = $"Недопустимый уровень персонажа в коде: {level}.";
            return false;
        }

        var decoded = new CharacterBuildState
        {
            ProgressionStarted = progFlag != 0,
            Level = level,
            FreeStatPoints = freeStatPoints
        };

        for (int s = 0; s < GameConstants.StatCount; s++)
        {
            if (!reader.TryReadBits(4, out int statMinus1))
            {
                error = "Код билда обрезан (характеристики).";
                return false;
            }
            int val = statMinus1 + 1;
            if (val < GameConstants.MinCreationStat || val > GameConstants.MaxCreationStat)
            {
                error = $"Недопустимое значение характеристики в коде: {val}.";
                return false;
            }
            decoded.BaseStats[s] = val;
        }

        for (int t = 0; t < GameConstants.MaxTraits; t++)
        {
            if (!reader.TryReadBits(5, out int traitIdx))
            {
                error = "Код билда обрезан (трейты).";
                return false;
            }
            if (traitIdx == NoneSlot5)
                continue;
            if (traitIdx < 0 || traitIdx >= GameConstants.TraitCount)
            {
                error = $"Недопустимый индекс трейта в коде: {traitIdx}.";
                return false;
            }
            var traitId = (TraitId)traitIdx;
            if (decoded.SelectedTraits.Contains(traitId))
            {
                error = "Обнаружен дубликат трейта в коде билда.";
                return false;
            }
            decoded.SelectedTraits.Add(traitId);
        }

        for (int k = 0; k < GameConstants.InitialTagCount; k++)
        {
            if (!reader.TryReadBits(5, out int tagIdx))
            {
                error = "Код билда обрезан (стартовые навыки).";
                return false;
            }
            if (tagIdx == NoneSlot5)
                continue;
            if (tagIdx < 0 || tagIdx >= GameConstants.SkillCount)
            {
                error = $"Недопустимый индекс стартового навыка в коде: {tagIdx}.";
                return false;
            }
            var skillId = (SkillId)tagIdx;
            if (decoded.InitialTaggedSkills.Contains(skillId))
            {
                error = "Обнаружен дубликат стартового навыка в коде билда.";
                return false;
            }
            decoded.InitialTaggedSkills.Add(skillId);
        }

        if (!reader.TryReadBits(5, out int extraTagIdx))
        {
            error = "Код билда обрезан (доп. навык).";
            return false;
        }
        if (extraTagIdx != NoneSlot5)
        {
            if (extraTagIdx < 0 || extraTagIdx >= GameConstants.SkillCount)
            {
                error = $"Недопустимый индекс доп. навыка в коде: {extraTagIdx}.";
                return false;
            }
            var extraSkill = (SkillId)extraTagIdx;
            if (decoded.InitialTaggedSkills.Contains(extraSkill))
            {
                error = "Дополнительный навык совпадает со стартовым в коде билда.";
                return false;
            }
            decoded.ExtraTaggedSkill = extraSkill;
        }

        if (!reader.TryReadBits(GameConstants.ChipCount, out int chipsMask))
        {
            error = "Код билда обрезан (импланты).";
            return false;
        }
        for (int i = 0; i < GameConstants.ChipCount; i++)
        {
            if ((chipsMask & (1 << i)) != 0)
                decoded.AppliedChipIds.Add((ChipId)i);
        }

        int questBitCount = schemaVersion == LegacySchemaVersionV0 ? 14 : (schemaVersion <= LegacySchemaVersionV5 ? 15 : GameConstants.QuestCount);
        if (!reader.TryReadBits(questBitCount, out int questsMask))
        {
            error = "Код билда обрезан (задания).";
            return false;
        }
        for (int i = 0; i < questBitCount; i++)
        {
            if ((questsMask & (1 << i)) != 0)
                decoded.AppliedQuestIds.Add((QuestId)i);
        }

        if (!reader.TryReadBits(7, out int radioIndepMask)
            || !reader.TryReadBits(3, out int combatSlot)
            || !reader.TryReadBits(2, out int medSlot))
        {
            error = "Код билда обрезан (радиоквесты).";
            return false;
        }

        int craftSlot = 0;
        int stealthSlot = 0;
        if (schemaVersion <= LegacySchemaVersionV4)
        {
            if (!reader.TryReadBits(2, out craftSlot)
                || !reader.TryReadBits(2, out stealthSlot))
            {
                error = "Код билда обрезан (радиоквесты).";
                return false;
            }
        }

        for (int i = 0; i < RadioIndependentIds.Length; i++)
        {
            if ((radioIndepMask & (1 << i)) != 0)
                decoded.AppliedRadioQuestIds.Add(RadioIndependentIds[i]);
        }

        if (!TryAddRadioSlot(decoded.AppliedRadioQuestIds, RadioCombatIds, combatSlot, "боевых навыков", out error)
            || !TryAddRadioSlot(decoded.AppliedRadioQuestIds, RadioMedicineIds, medSlot, "медицины", out error))
        {
            return false;
        }

        if (schemaVersion <= LegacySchemaVersionV4)
        {
            if (craftSlot == 1)
                decoded.RadioRepairSteps = 6;
            else if (craftSlot == 2)
                decoded.RadioOutdoorsmanSteps = 6;
            else if (craftSlot != 0)
            {
                error = $"Недопустимый индекс радиоквеста группы ремонта/скитальца: {craftSlot}.";
                return false;
            }

            if (stealthSlot == 1)
            {
                if (!decoded.AppliedRadioQuestIds.Contains("rq_traps"))
                    decoded.AppliedRadioQuestIds.Add("rq_traps");
            }
            else if (stealthSlot == 2)
                decoded.RadioLockpickSteps = 6;
            else if (stealthSlot != 0)
            {
                error = $"Недопустимый индекс радиоквеста группы ловушек/взлома: {stealthSlot}.";
                return false;
            }
        }

        if (!reader.TryReadBits(4, out int pendingPerks)
            || !reader.TryReadBits(11, out int freeSkillPoints)
            || !reader.TryReadBits(4, out int perkCount))
        {
            error = "Код билда обрезан (перки и очки навыков).";
            return false;
        }

        if (perkCount > GameConstants.MaxSelectedPerks)
        {
            error = $"Недопустимое количество перков в коде: {perkCount}.";
            return false;
        }

        decoded.PendingPerkPoints = pendingPerks;
        decoded.FreeSkillPoints = freeSkillPoints;

        for (int i = 0; i < perkCount; i++)
        {
            if (!reader.TryReadBits(7, out int perkId) || !reader.TryReadBits(6, out int takenLvlMinus1))
            {
                error = "Код билда обрезан (список перков).";
                return false;
            }
            if (!PerkCatalog.TryGetById(perkId, out var perkDef) || perkDef == null)
            {
                error = $"Неизвестный идентификатор перка в коде: {perkId}.";
                return false;
            }
            int takenLvl = takenLvlMinus1 + 1;
            if (takenLvl < GameConstants.MinLevel || takenLvl > GameConstants.MaxLevel)
            {
                error = $"Недопустимый уровень получения перка в коде: {takenLvl}.";
                return false;
            }
            SkillId? chosenTag = perkDef.IsExtraTag ? decoded.ExtraTaggedSkill : null;
            decoded.SelectedPerks.Add(new SelectedPerkEntry(perkId, takenLvl, chosenTag));
        }

        if (schemaVersion == LegacySchemaVersionV0)
        {
            for (int sk = 0; sk < GameConstants.SkillCount; sk++)
            {
                if (!reader.TryReadBits(4, out int readCount))
                {
                    error = "Код билда обрезан (книги).";
                    return false;
                }
                decoded.BooksReadBySkill[sk] = readCount;
            }
        }
        else
        {
            if (!reader.TryReadBits(2, out int booksMode))
            {
                error = "Код билда обрезан (режим книг).";
                return false;
            }
            if (booksMode == 1)
            {
                Array.Fill(decoded.BooksReadBySkill, GameConstants.DefaultBooksPerSkill);
            }
            else if (booksMode == 2)
            {
                Array.Fill(decoded.BooksReadBySkill, GameConstants.BookwormBooksPerSkill);
            }
            else if (booksMode == 3)
            {
                for (int sk = 0; sk < GameConstants.SkillCount; sk++)
                {
                    if (!reader.TryReadBits(4, out int readCount))
                    {
                        error = "Код билда обрезан (книги).";
                        return false;
                    }
                    decoded.BooksReadBySkill[sk] = readCount;
                }
            }
        }

        if (!reader.TryReadBits(GameConstants.SkillCount, out int manualMask))
        {
            error = "Код билда обрезан (маска навыков).";
            return false;
        }

        var decodedRuns = new List<(bool WasTagged, bool AfterPerks, int CostPaid)>?[GameConstants.SkillCount];
        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            if ((manualMask & (1 << sk)) == 0)
                continue;
            if (!reader.TryReadBits(3, out int runCount) || runCount <= 0)
            {
                error = "Код билда обрезан или повреждён (число шагов навыка).";
                return false;
            }
            var runs = new List<(bool, bool, int)>(runCount);
            for (int r = 0; r < runCount; r++)
            {
                if (!reader.TryReadBits(1, out int wasTagged)
                    || !reader.TryReadBits(1, out int afterPerks)
                    || !reader.TryReadBits(10, out int costPaid))
                {
                    error = "Код билда обрезан (очки навыков).";
                    return false;
                }
                if (costPaid > 0)
                    runs.Add((wasTagged != 0, afterPerks != 0, costPaid));
            }
            decodedRuns[sk] = runs;
        }

        if (schemaVersion >= LegacySchemaVersionV2)
        {
            if (!reader.TryReadBits(6, out int pbIndepMask)
                || !reader.TryReadBits(2, out int pbDefMeleeSlot)
                || !reader.TryReadBits(3, out int pbCombatSlot)
                || !reader.TryReadBits(2, out int pbMedSlot)
                || !reader.TryReadBits(3, out int repairSteps)
                || !reader.TryReadBits(3, out int lockpickSteps)
                || !reader.TryReadBits(3, out int purchasedQuestMask)
                || !reader.TryReadBits(1, out int endAtLvl2))
            {
                error = "Код билда обрезан (покупные бонусы и стоимость).";
                return false;
            }

            for (int i = 0; i < PurchasedIndependentIds.Length; i++)
            {
                if ((pbIndepMask & (1 << i)) != 0)
                    decoded.PurchasedBonusIds.Add(PurchasedIndependentIds[i]);
            }

            if (!TryAddRadioSlot(decoded.PurchasedBonusIds, PurchasedDefMeleeIds, pbDefMeleeSlot, "резистов/рукопашки", out error)
                || !TryAddRadioSlot(decoded.PurchasedBonusIds, PurchasedCombatIds, pbCombatSlot, "покупных боевых навыков", out error)
                || !TryAddRadioSlot(decoded.PurchasedBonusIds, PurchasedMedicineIds, pbMedSlot, "покупной медицины", out error))
            {
                return false;
            }

            if (repairSteps > 6 || lockpickSteps > 6)
            {
                error = "Недопустимое количество шагов покупки Ремонта или Взлома в коде билда.";
                return false;
            }
            decoded.PurchasedRepairSteps = repairSteps;
            decoded.PurchasedLockpickSteps = lockpickSteps;

            for (int i = 0; i < PurchasableQuestOrder.Length; i++)
            {
                if ((purchasedQuestMask & (1 << i)) != 0)
                    decoded.PurchasedQuestIds.Add(PurchasableQuestOrder[i]);
            }

            if (endAtLvl2 != 0 && decoded.AppliedQuestIds.Contains(QuestId.Endurance))
                decoded.QuestAppliedLevels[QuestId.Endurance] = 2;
        }

        if (schemaVersion >= LegacySchemaVersionV3)
        {
            if (!reader.TryReadBits(4, out int holodiskSteps))
            {
                error = "Код билда обрезан (голодиски).";
                return false;
            }
            if (holodiskSteps > GameConstants.MaxHolodiskSteps)
            {
                error = $"Недопустимое количество голодисков в коде билда: {holodiskSteps}.";
                return false;
            }
            decoded.HolodiskSteps = holodiskSteps;
        }

        if (schemaVersion >= LegacySchemaVersionV4)
        {
            if (!reader.TryReadBits(3, out int mutationCode)
                || !reader.TryReadBits(1, out int ghoulOnJetBit)
                || !reader.TryReadBits(2, out int robotSkillCode))
            {
                error = "Код билда обрезан (мутация).";
                return false;
            }
            if (!Enum.IsDefined(typeof(MutationType), mutationCode))
            {
                error = $"Недопустимый код мутации в коде билда: {mutationCode}.";
                return false;
            }
            decoded.SelectedMutation = (MutationType)mutationCode;
            decoded.GhoulOnJet = ghoulOnJetBit != 0 && decoded.SelectedMutation == MutationType.Ghoul;
            decoded.RobotPurchasedCombatSkill = robotSkillCode switch
            {
                1 => SkillId.SmallGuns,
                2 => SkillId.BigGuns,
                3 => SkillId.EnergyWeapons,
                _ => null
            };
        }

        if (schemaVersion >= LegacySchemaVersionV5)
        {
            if (!reader.TryReadBits(6, out int rqRepairSteps)
                || !reader.TryReadBits(6, out int rqLockpickSteps)
                || !reader.TryReadBits(6, out int rqOutdoorsmanSteps))
            {
                error = "Код билда обрезан (повторяемые радиоквесты).";
                return false;
            }
            if (rqRepairSteps > GameConstants.MaxRadioRepeatableSteps
                || rqLockpickSteps > GameConstants.MaxRadioRepeatableSteps
                || rqOutdoorsmanSteps > GameConstants.MaxRadioRepeatableSteps)
            {
                error = "Недопустимое количество шагов повторяемого радиоквеста в коде билда.";
                return false;
            }
            decoded.RadioRepairSteps = rqRepairSteps;
            decoded.RadioLockpickSteps = rqLockpickSteps;
            decoded.RadioOutdoorsmanSteps = rqOutdoorsmanSteps;
        }

        // Reconstruct derived book bonuses, level-up history, and step-by-step manual skill stacks
        ReconstructDerivedState(decoded, decodedRuns);

        if (decoded.ProgressionStarted)
        {
            var validation = BuildOperations.ValidateCompletedBuild(decoded);
            if (!validation.IsValid)
            {
                error = "Код билда содержит противоречивые данные: " + string.Join(" ", validation.Errors);
                return false;
            }
        }
        else if (decoded.SelectedTraits.Count > GameConstants.MaxTraits || decoded.InitialTaggedSkills.Count > GameConstants.InitialTagCount)
        {
            error = "Стартовые данные кода билда некорректны.";
            return false;
        }

        state = decoded;
        return true;
    }

    private static void ReconstructDerivedState(
        CharacterBuildState state,
        List<(bool WasTagged, bool AfterPerks, int CostPaid)>?[] skillRuns)
    {
        // 1. Rebuild deterministic LevelHistory from level 1 -> state.Level
        int perkInterval = GameConstants.DefaultPerkInterval;
        for (int t = 0; t < state.SelectedTraits.Count; t++)
        {
            int overrideVal = GameCatalog.GetTrait(state.SelectedTraits[t]).PerkIntervalOverride;
            if (overrideVal > 0)
                perkInterval = overrideVal;
        }

        int baseStr = state.BaseStats[(int)StatId.Strength];
        int baseEnd = state.BaseStats[(int)StatId.Endurance];
        int baseInt = state.BaseStats[(int)StatId.Intellect];
        for (int t = 0; t < state.SelectedTraits.Count; t++)
        {
            var tr = GameCatalog.GetTrait(state.SelectedTraits[t]);
            baseStr = Math.Min(GameConstants.MaxCreationStat, baseStr + tr.StatBonuses[(int)StatId.Strength]);
            baseEnd = Math.Min(GameConstants.MaxCreationStat, baseEnd + tr.StatBonuses[(int)StatId.Endurance]);
            baseInt = Math.Min(GameConstants.MaxCreationStat, baseInt + tr.StatBonuses[(int)StatId.Intellect]);
        }

        int traitSpRaw = state.SelectedTraits.Sum(t => GameCatalog.GetTrait(t).SkillPointsRawBonus);
        state.LevelHistory.Clear();
        for (int lvl = 1; lvl < state.Level; lvl++)
        {
            int str = baseStr;
            int end = baseEnd;
            int intel = baseInt;
            for (int p = 0; p < state.SelectedPerks.Count; p++)
            {
                if (state.SelectedPerks[p].TakenAtLevel <= lvl)
                {
                    var perk = PerkCatalog.GetById(state.SelectedPerks[p].PerkId);
                    str += perk.StatBonuses[(int)StatId.Strength];
                    end += perk.StatBonuses[(int)StatId.Endurance];
                    intel += perk.StatBonuses[(int)StatId.Intellect];
                }
            }
            int spGain = 5 + intel * 2 + traitSpRaw * 2;
            int hpGain = str / 2 + end + ((str % 2 != 0 && lvl % 2 != 0) ? 1 : 0);
            int nextLvl = lvl + 1;
            bool grantsPerk = (nextLvl % perkInterval) == 0;
            state.LevelHistory.Add(new LevelUpRecord(nextLvl, spGain, hpGain, grantsPerk));
        }

        // 2. Rebuild BookBonusBySkill and TotalBooksRead deterministically from creationStats
        var creationOnly = new CharacterBuildState
        {
            BaseStats = (int[])state.BaseStats.Clone(),
            SelectedTraits = new List<TraitId>(state.SelectedTraits),
            InitialTaggedSkills = new List<SkillId>(state.InitialTaggedSkills),
            ExtraTaggedSkill = state.ExtraTaggedSkill,
            ProgressionStarted = state.ProgressionStarted
        };
        var creationCalc = BuildCalculator.Calculate(creationOnly);
        Array.Clear(state.BookBonusBySkill, 0, state.BookBonusBySkill.Length);
        state.TotalBooksRead = 0;

        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            int count = state.BooksReadBySkill[sk];
            if (count <= 0)
                continue;
            int cur = creationCalc.PreManualSkills[sk];
            bool tagged = creationCalc.IsSkillTagged[sk];
            int totalGain = 0;
            int actualRead = 0;
            for (int b = 0; b < count; b++)
            {
                int gain = SkillMath.ComputeBookGain(cur, tagged);
                if (gain <= 0)
                    break;
                cur += gain;
                totalGain += gain;
                actualRead++;
            }
            state.BookBonusBySkill[sk] = totalGain;
            state.BooksReadBySkill[sk] = actualRead;
            state.TotalBooksRead += actualRead;
        }

        // 3. Expand coalesced manual SP runs into individual SkillManualStep records
        var preManualCalc = BuildCalculator.Calculate(state);
        int[] effectiveBaseSkills = BuildCalculator.ComputeBaseSkills(preManualCalc.EffectiveStats);
        int[] traitSkillBonus = new int[GameConstants.SkillCount];
        for (int t = 0; t < state.SelectedTraits.Count; t++)
        {
            var tr = GameCatalog.GetTrait(state.SelectedTraits[t]);
            for (int sk = 0; sk < GameConstants.SkillCount; sk++)
                traitSkillBonus[sk] += tr.SkillBonuses[sk];
        }

        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            state.ManualSkillSteps[sk].Clear();
            var runs = skillRuns[sk];
            if (runs == null || runs.Count == 0)
                continue;

            int tagBonus = preManualCalc.IsSkillTagged[sk] ? GameConstants.TagSkillBonus : 0;
            int rawStart = effectiveBaseSkills[sk] + traitSkillBonus[sk] + tagBonus;
            if (state.ProgressionStarted)
                rawStart = Math.Max(0, rawStart);
            int startVal = Math.Min(rawStart + state.BookBonusBySkill[sk], GameConstants.MaxSkillValue);
            int preCursor = startVal;
            bool anyPost = runs.Any(r => r.AfterPerks);

            int maxCap = SkillMath.GetHardCap((SkillId)sk) ?? GameConstants.MaxSkillValue;
            for (int r = 0; r < runs.Count; r++)
            {
                var (wasTagged, afterPerks, totalSp) = runs[r];
                if (!afterPerks)
                {
                    ExpandRun(state.ManualSkillSteps[sk], ref preCursor, wasTagged, afterPerks: false, totalSp, maxCap);
                }
            }

            if (anyPost)
            {
                int postCursor = preCursor;
                for (int p = 0; p < state.SelectedPerks.Count; p++)
                {
                    var perk = PerkCatalog.GetById(state.SelectedPerks[p].PerkId);
                    int perkPts = perk.SkillPointBonuses[sk];
                    if (perkPts != 0)
                        postCursor = SkillMath.ComputeSkillAfterPerkPoints(postCursor, perkPts, preManualCalc.IsSkillTagged[sk]);
                }

                if (state.AppliedQuestIds.Contains(QuestId.FalloutHintbook))
                {
                    int hintPts = GameCatalog.GetQuest(QuestId.FalloutHintbook).AllSkillsSkillPointBonus;
                    if (hintPts != 0)
                        postCursor = SkillMath.ComputeSkillAfterPerkPoints(postCursor, hintPts, preManualCalc.IsSkillTagged[sk]);
                }

                for (int r = 0; r < runs.Count; r++)
                {
                    var (wasTagged, afterPerks, totalSp) = runs[r];
                    if (afterPerks)
                    {
                        ExpandRun(state.ManualSkillSteps[sk], ref postCursor, wasTagged, afterPerks: true, totalSp, maxCap);
                    }
                }
            }
        }
    }

    private static void ExpandRun(
        List<SkillManualStep> target,
        ref int cursor,
        bool wasTagged,
        bool afterPerks,
        int totalCost,
        int maxSkillCap = GameConstants.MaxSkillValue)
    {
        int remaining = totalCost;
        while (remaining > 0 && cursor < maxSkillCap)
        {
            var (nextVal, cost) = SkillMath.ComputeManualRaise(cursor, wasTagged, maxSkillCap);
            if (cost <= 0 || nextVal <= cursor || remaining < cost)
                break;
            target.Add(new SkillManualStep(cursor, nextVal, cost, wasTagged, afterPerks));
            cursor = nextVal;
            remaining -= cost;
        }
    }

    private static List<(bool WasTagged, bool AfterPerks, int CostPaid)> CoalesceManualSteps(List<SkillManualStep> steps)
    {
        var runs = new List<(bool WasTagged, bool AfterPerks, int CostPaid)>();
        if (steps == null || steps.Count == 0)
            return runs;

        bool curTag = steps[0].WasTagged;
        bool curAfter = steps[0].AfterPerks;
        int curSum = 0;

        for (int i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            if (step.WasTagged == curTag && step.AfterPerks == curAfter && curSum + step.CostPaid <= 1023)
            {
                curSum += step.CostPaid;
            }
            else
            {
                if (curSum > 0)
                    runs.Add((curTag, curAfter, curSum));
                curTag = step.WasTagged;
                curAfter = step.AfterPerks;
                curSum = step.CostPaid;
            }
        }
        if (curSum > 0)
            runs.Add((curTag, curAfter, curSum));

        if (runs.Count > MaxManualRunsPerSkill)
            runs.RemoveRange(MaxManualRunsPerSkill, runs.Count - MaxManualRunsPerSkill);

        return runs;
    }

    private static int DetectBooksMode(int[]? books)
    {
        if (books == null || books.Length != GameConstants.SkillCount)
            return 0;

        bool allZero = true;
        bool allDefault = true;
        bool allBookworm = true;
        for (int i = 0; i < GameConstants.SkillCount; i++)
        {
            int v = books[i];
            if (v != 0) allZero = false;
            if (v != GameConstants.DefaultBooksPerSkill) allDefault = false;
            if (v != GameConstants.BookwormBooksPerSkill) allBookworm = false;
        }

        if (allZero) return 0;
        if (allDefault) return 1;
        if (allBookworm) return 2;
        return 3;
    }

    private static int FindRadioSlotIndex(List<string> active, string?[] slotOptions)
    {
        for (int i = 1; i < slotOptions.Length; i++)
        {
            string? id = slotOptions[i];
            if (id != null && active.Contains(id))
                return i;
        }
        return 0;
    }

    private static bool TryAddRadioSlot(
        List<string> target,
        string?[] slotOptions,
        int index,
        string groupName,
        out string? error)
    {
        error = null;
        if (index < 0 || index >= slotOptions.Length)
        {
            error = $"Недопустимый индекс радиоквеста группы {groupName}: {index}.";
            return false;
        }
        string? id = slotOptions[index];
        if (id != null)
            target.Add(id);
        return true;
    }

    private static int ComputeCheckSymbol(ReadOnlySpan<int> symbols)
    {
        int rem = Crc5Seed;
        for (int i = 0; i < symbols.Length; i++)
        {
            rem ^= symbols[i] & 0x1F;
            for (int b = 0; b < 5; b++)
            {
                rem <<= 1;
                if ((rem & 0x20) != 0)
                    rem ^= Crc5Poly;
            }
        }
        return rem & 0x1F;
    }

    private static int[] BuildReverseAlphabet()
    {
        var table = new int[128];
        Array.Fill(table, -1);
        for (int i = 0; i < Alphabet.Length; i++)
            table[Alphabet[i]] = i;
        return table;
    }

    private sealed class BitWriter
    {
        private readonly List<bool> _bits = new(320);

        public void WriteBits(int value, int bitCount)
        {
            for (int i = bitCount - 1; i >= 0; i--)
                _bits.Add(((value >> i) & 1) != 0);
        }

        public int[] To5BitSymbols()
        {
            int symbolCount = (_bits.Count + 4) / 5;
            int[] symbols = new int[symbolCount];
            for (int s = 0; s < symbolCount; s++)
            {
                int val = 0;
                for (int b = 0; b < 5; b++)
                {
                    val <<= 1;
                    int idx = s * 5 + b;
                    if (idx < _bits.Count && _bits[idx])
                        val |= 1;
                }
                symbols[s] = val;
            }
            return symbols;
        }
    }

    private sealed class BitReader
    {
        private readonly bool[] _bits;
        private int _pos;

        public BitReader(ReadOnlySpan<int> symbols)
        {
            _bits = new bool[symbols.Length * 5];
            for (int s = 0; s < symbols.Length; s++)
            {
                int val = symbols[s];
                for (int b = 0; b < 5; b++)
                    _bits[s * 5 + b] = ((val >> (4 - b)) & 1) != 0;
            }
        }

        public bool TryReadBits(int bitCount, out int value)
        {
            value = 0;
            if (_pos + bitCount > _bits.Length)
                return false;

            for (int i = 0; i < bitCount; i++)
            {
                value <<= 1;
                if (_bits[_pos++])
                    value |= 1;
            }
            return true;
        }
    }
}
