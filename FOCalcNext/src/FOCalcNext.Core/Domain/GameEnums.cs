namespace FOCalcNext.Core.Domain;

public static class GameConstants
{
    public const string ApplicationTitle = "FOnline Калькулятор для сервера AWTD";
    public const string ApplicationVersion = "2.5";
    public const string BuildDate = "25.12.2026";
    public const int BuildSchemaVersion = 7;
    public const int LegacyBuildSchemaVersionV6 = 6;
    public const int LegacyBuildSchemaVersionV5 = 5;
    public const int LegacyBuildSchemaVersionV4 = 4;
    public const int LegacyBuildSchemaVersionV3 = 3;
    public const int LegacyBuildSchemaVersionV2 = 2;
    public const string CatalogVersion = "awtd-2010-v12-86p-16t-18c-16q-15rq-18pb-hd-mut";
    public const string LegacyCatalogVersionV11 = "awtd-2010-v11-86p-16t-18c-16q-15rq-18pb-hd-mut";
    public const string LegacyCatalogVersionV10 = "awtd-2010-v10-86p-16t-18c-15q-15rq-18pb-hd-mut";
    public const string LegacyCatalogVersionV9 = "awtd-2010-v9-86p-16t-18c-15q-18rq-17pb-hd-mut";
    public const string LegacyCatalogVersionV8 = "awtd-2010-v8-86p-16t-18c-15q-18rq-17pb-hd";
    public const string LegacyCatalogVersionV7 = "awtd-2010-v7-86p-16t-18c-15q-18rq-17pb";
    public const string LegacyCatalogVersionV6 = "awtd-2010-v6-86p-16t-18c-15q-18rq";

    public const int StatCount = 7;
    public const int SkillCount = 18;
    public const int ParamCount = 15;
    public const int LegacyPerkParamCount = 14;
    public const int TraitCount = 16;
    public const int ExpectedPerkCount = 86;
    public const int ChipCount = 18;
    public const int QuestCount = 16;
    public const int ExpectedRadioQuestCount = 15;
    public const int ExpectedRadioQuestSlotCount = 9;
    public const int ExpectedPurchasedBonusCount = 18;
    public const int RadioRepeatableSkillStep = 6;
    public const int MaxRadioRepeatableSteps = 50;
    public const int MaxHolodiskSteps = 10;
    public const int HolodiskSkillPointsPerStep = 6;
    public const long NcrQuestOperationCost = 50_000;
    public const long TeyRayLockpickCost = 500_000;
    public const long MutationCost = 2_500_000;
    public const long RobotCombatSkillCost = 2_000_000;

    public const int MinLevel = 1;
    public const int MaxLevel = 36;
    public const int MaxSelectedPerks = 12;

    public const int StartingStatValue = 5;
    public const int StartingFreeStatPoints = 5;
    public const int MinCreationStat = 1;
    public const int MaxCreationStat = 10;
    public const int MaxTotalStat = 15;

    public const int MaxTraits = 2;
    public const int InitialTagCount = 3;
    public const int MaxTagCountWithPerk = 4;
    public const int TagSkillBonus = 20;

    public const int MinSkillValue = -100;
    public const int MaxSkillValue = 300;
    public const int DefaultPerkInterval = 3;
    public const int SkilledPerkInterval = 4;

    public const int DefaultBooksPerSkill = 10;
    public const int BookwormBooksPerSkill = 15;
    public const int HarmlessRequiredKarma = 50;

    public const int PerkIdNightVision = 11;      // Ночное зрение
    public const int PerkIdDodger = 42;           // Увертливость
    public const int PerkIdHereAndNow = 44;       // Прямо сейчас
    public const int PerkIdHarmless = 29;         // Безвредность
    public const int PerkIdGainStrength = 54;     // Получить Силу
    public const int PerkIdGainLuck = 60;         // Получить Удачу
    public const int PerkIdCombatDodger = 61;     // Уклонение в бою
    public const int PerkIdLifegiver = 62;        // Сила жизни
    public const int PerkIdSlayer = 73;           // Дробила
    public const int PerkIdSniper = 74;           // Снайпер
    public const int PerkIdTag = 77;              // Новый навык
    public const int PerkIdToughness = 78;        // Крутизна
    public const int PerkIdBookworm = 82;         // Книжный червь
}

public enum StatId
{
    Strength = 0,
    Perception = 1,
    Endurance = 2,
    Charisma = 3,
    Intellect = 4,
    Agility = 5,
    Luck = 6
}

public enum SkillId
{
    SmallGuns = 0,
    BigGuns = 1,
    EnergyWeapons = 2,
    Unarmed = 3,
    Dodge = 4,
    Throwing = 5,
    FirstAid = 6,
    Doctor = 7,
    Sneak = 8,
    Lockpick = 9,
    Steal = 10,
    Traps = 11,
    Science = 12,
    Repair = 13,
    Speech = 14,
    Barter = 15,
    Gambling = 16,
    Outdoorsman = 17
}

public enum ParamId
{
    MaxHp = 0,
    ArmorClass = 1,
    ActionPoints = 2,
    CarryWeight = 3,
    MeleeDamage = 4,
    DamageResistance = 5,
    PoisonResistance = 6,
    RadiationResistance = 7,
    Sequence = 8,
    HealingRate = 9,
    CriticalChance = 10,
    SightRange = 11,
    SkillPointsPerLevel = 12,
    HpPerLevel = 13,
    AntiCrit = 14
}

public enum TraitId
{
    FastMetabolism = 0,   // Быстрый метаболизм
    Bruiser = 1,          // Крушила
    SmallFrame = 2,       // Хилое тело
    OneHander = 3,        // Косой
    Finesse = 4,          // Точность
    Kamikaze = 5,         // Камикадзе
    HeavyHanded = 6,      // Крепкие руки
    FastShot = 7,         // Быстрый стрелок
    BloodyMess = 8,       // Маньяк
    Jinxed = 9,           // Дурной глаз
    GoodNatured = 10,     // Добродушие
    ChemReliant = 11,     // Устойчивость к критам (название из новой версии!)
    ChemResistant = 12,   // Устойчивость к химии
    RobotHunter = 13,     // Охотник на роботов
    Skilled = 14,         // Умелец
    NightPerson = 15      // Ночная персона
}

public enum ChipId
{
    Strength = 0,
    Perception = 1,
    Endurance = 2,
    Charisma = 3,
    Intellect = 4,
    Agility = 5,
    Luck = 6,
    MaxHp = 7,
    ActionPoints = 8,
    ArmorClass = 9,
    CarryWeight = 10,
    MeleeDamage = 11,
    DamageResistance = 12,
    RadiationResistance = 13,
    PoisonResistance = 14,
    Sequence = 15,
    HealingRate = 16,
    CriticalChance = 17
}

public enum QuestId
{
    Perception = 0,
    Endurance = 1,
    ActionPoints = 2,
    BrotherhoodMaxHp = 3,
    LambadaMedicine = 4,
    MarcusCombat = 5,
    SfCaptainEnergy = 6,
    SfCaptainFirstAid = 7,
    SfCaptainBoth = 8,
    ValerieSmallRepair = 9,
    NoobFruitHp = 10,
    DenPriestHp = 11,
    NoobFarmerRepair = 12,
    NoobBenderRepair = 13,
    FalloutHintbook = 14,
    NewRenoLockpick = 15
}

public enum MutationType
{
    None = 0,
    SuperMutant = 1,
    Ghoul = 2,
    Deathclaw = 3,
    RobotEyebot = 4,
    RobotHandy = 5,
    RobotSentry = 6,
    RobotHumanoid = 7
}

public enum ThemeMode
{
    Light = 0,
    DarkGray = 1
}
