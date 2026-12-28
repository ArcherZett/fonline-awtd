using FOCalcNext.Core.Domain;

namespace FOCalcNext.Core.Catalog;

public static class GameCatalog
{
    public static readonly IReadOnlyList<SkillDefinition> Skills = new[]
    {
        new SkillDefinition(SkillId.SmallGuns,     "Легкое оружие",   true),
        new SkillDefinition(SkillId.BigGuns,       "Тяжелое оружие",  false),
        new SkillDefinition(SkillId.EnergyWeapons, "Энергооружие",    false),
        new SkillDefinition(SkillId.Unarmed,       "Ближний бой",     false),
        new SkillDefinition(SkillId.Dodge,         "Уклонение",       false),
        new SkillDefinition(SkillId.Throwing,      "Метательное",     false),
        new SkillDefinition(SkillId.FirstAid,      "Санитар",         true),
        new SkillDefinition(SkillId.Doctor,        "Доктор",          false),
        new SkillDefinition(SkillId.Sneak,         "Скрытность",      false),
        new SkillDefinition(SkillId.Lockpick,      "Взлом",           false),
        new SkillDefinition(SkillId.Steal,         "Воровство",       false),
        new SkillDefinition(SkillId.Traps,         "Ловушки",         false),
        new SkillDefinition(SkillId.Science,       "Наука",           true),
        new SkillDefinition(SkillId.Repair,        "Ремонт",          true),
        new SkillDefinition(SkillId.Speech,        "Красноречие",    false),
        new SkillDefinition(SkillId.Barter,        "Торговля",        false),
        new SkillDefinition(SkillId.Gambling,      "Азартные игры",   false),
        new SkillDefinition(SkillId.Outdoorsman,   "Скиталец",        true)
    };

    /// <summary>
    /// Preserves the exact book slot ordering from original Chosen.Book[0..17, 0].
    /// Slots 0..4 correspond to the UI ComboBox shortcuts (Легкое оружие, Санитар, Наука, Ремонт, Скиталец).
    /// </summary>
    public static readonly IReadOnlyList<SkillId> BookSkillOrder = new[]
    {
        SkillId.SmallGuns,      // 0 -> 0
        SkillId.FirstAid,       // 1 -> 6
        SkillId.Science,        // 2 -> 12
        SkillId.Repair,         // 3 -> 13
        SkillId.Outdoorsman,    // 4 -> 17
        SkillId.BigGuns,        // 5 -> 1
        SkillId.EnergyWeapons,  // 6 -> 2
        SkillId.Unarmed,        // 7 -> 3
        SkillId.Dodge,          // 8 -> 4
        SkillId.Throwing,       // 9 -> 5
        SkillId.Doctor,         // 10 -> 7
        SkillId.Sneak,          // 11 -> 8
        SkillId.Lockpick,       // 12 -> 9
        SkillId.Steal,          // 13 -> 10
        SkillId.Traps,          // 14 -> 11
        SkillId.Speech,         // 15 -> 14
        SkillId.Barter,         // 16 -> 15
        SkillId.Gambling        // 17 -> 16
    };

    public static readonly IReadOnlyList<TraitDefinition> Traits = new[]
    {
        new TraitDefinition(
            TraitId.FastMetabolism,
            "Быстрый метаболизм",
            "Ваш уровень метаболизма увеличен. Это означает, что вы будете менее устойчивы к воздействию радиации и ядов (сопр. яду и радиации = 0%), но лечиться будете быстрее, +5 уровня лечения.",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            PoisonResistanceMultiplier: 0,
            RadiationResistanceMultiplier: 0,
            HealingRateBonus: 5),

        new TraitDefinition(
            TraitId.Bruiser,
            "Крушила",
            "Бьём нечасто, но зато так, чтобы на всю жизнь запомнили! +3 силы (мин. эффективной силы 4 при создании), -1 ОД.",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: CreateStatArray(StatId.Strength, 3),
            MinEffectiveStatWithTrait: CreateStatArray(StatId.Strength, 4),
            SkillBonuses: new int[GameConstants.SkillCount],
            ActionPointsBonus: -1),

        new TraitDefinition(
            TraitId.SmallFrame,
            "Хилое тело",
            "Вы не так велики, как окружающие, хотя это никогда вам особо не мешало. При стрельбе считается, что ваша сила меньше на 3, переносимый груз уменьшен на 40%, зато вы более проворны (+2 ловк., мин. 3 при создании).",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: CreateStatArray(StatId.Agility, 2),
            MinEffectiveStatWithTrait: CreateStatArray(StatId.Agility, 3),
            SkillBonuses: new int[GameConstants.SkillCount],
            CarryWeightMultiplier: 0.6,
            NonModeledEffectSummary: "Штраф −3 силы при стрельбе."),

        new TraitDefinition(
            TraitId.OneHander,
            "Косой",
            "Ваша меткость страдает (ваши атаки не критуют), но вы лучше других разбираетесь в Лёгком Одноручном оружии (+6 мин. +6 макс. урона).",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            ForbidsCriticalHits: true,
            NonModeledEffectSummary: "Лёгкое одноручное оружие: +6 мин. / +6 макс. урона."),

        new TraitDefinition(
            TraitId.Finesse,
            "Точность",
            "Все ваши атаки очень точны. Повреждений наносится поменьше, но при этом больше вероятность критического удара: +15% шанса крита, но +30 резиста у цели.",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            CriticalChanceBonus: 15,
            NonModeledEffectSummary: "+30 к сопротивлению урону у цели."),

        new TraitDefinition(
            TraitId.Kamikaze,
            "Камикадзе",
            "В бою вы не обращаете внимания на окружающую обстановку и действуете напролом. Это снижает класс брони до 0 (если КБ > 0), но ускоряет уход в скрытность (+10 порядок действий).",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            SequenceBonus: 10,
            SetsLegacyArmorClassZero: true),

        new TraitDefinition(
            TraitId.HeavyHanded,
            "Крепкие руки",
            "Вы много времени провели в спортзале, качая бицепс, но совсем не разбираетесь в современной робототехнике. +8 рукопашных повреждений, -10 критролла по роботам.",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            MeleeDamageBonus: 8,
            NonModeledEffectSummary: "−10 критролла по роботам."),

        new TraitDefinition(
            TraitId.FastShot,
            "Быстрый стрелок",
            "У вас нет времени для нормального прицеливания, поэтому стреляете быстро, но не стараясь попасть в уязвимые места противника. Для применения оружия требуется на 1 ОД меньше, но критролл уменьшается.",
            HasConfirmedNumericEffect: false,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            NonModeledEffectSummary: "−1 ОД на атаку оружием; снижен критролл."),

        new TraitDefinition(
            TraitId.BloodyMess,
            "Маньяк",
            "По странной случайности люди вокруг вас умирают страшной, мучительной смертью. +10% шанса крита, -30% антикрита.",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            CriticalChanceBonus: 10,
            AntiCritBonus: -30),

        new TraitDefinition(
            TraitId.Jinxed,
            "Дурной глаз",
            "Хорошая сторона дела заключается в том, что вы сильнее критуете (+5 критролл). Плохо то, что вы хуже переносите урон (-30% антикрита)!",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            AntiCritBonus: -30,
            NonModeledEffectSummary: "+5 к критроллу."),

        new TraitDefinition(
            TraitId.GoodNatured,
            "Добродушие",
            "Ваши боевые умения меньше, чем у других (-20%: Лёгкое, Тяжёлое, Энерго, Ближний бой, Метательное), но зато Первая Помощь (Санитар), Доктор, Беседа (Красноречие) и Торговля заметно лучше (+30%).",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: CreateGoodNaturedSkillBonuses()),

        new TraitDefinition(
            TraitId.ChemReliant,
            "Устойчивость к критам",
            "Вы получаете +30% устойчивости к криту, но больше не можете наносить критический урон.",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            AntiCritBonus: 30,
            ForbidsCriticalHits: true),

        new TraitDefinition(
            TraitId.ChemResistant,
            "Устойчивость к химии",
            "Вы можете употребить больше наркотических препаратов без фатальных последствий. Но и их действие проходит на треть быстрее.",
            HasConfirmedNumericEffect: false,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            NonModeledEffectSummary: "Выше допуск к химии; длительность −1/3."),

        new TraitDefinition(
            TraitId.RobotHunter,
            "Охотник на роботов",
            "Вы всем говорите, что вы охотник, но вы лишь изучили строение роботов. Ваш урон по роботам немного увеличен, но вы наносите меньше урона по животным (например, по Когтям Смерти).",
            HasConfirmedNumericEffect: false,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            NonModeledEffectSummary: "Больше урона по роботам, меньше по животным."),

        new TraitDefinition(
            TraitId.Skilled,
            "Умелец",
            "Вы неустанно работали над собой и постоянно улучшали свои возможности. +10 скиллпоинтов за каждый уровень. С другой стороны, вы получаете меньше доп. умений — одно за каждые 4 уровня.",
            HasConfirmedNumericEffect: true,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            SkillPointsRawBonus: 5,
            PerkIntervalOverride: GameConstants.SkilledPerkInterval),

        new TraitDefinition(
            TraitId.NightPerson,
            "Ночная персона",
            "Совы, вроде вас, просыпаются обычно тогда, когда солнце заходит за горизонт. Ваша Сила, Ловкость, Восприятие и Уровень лечения повышаются в ночное время суток и понижаются в дневное.",
            HasConfirmedNumericEffect: false,
            UnconfirmedNote: "",
            StatBonuses: new int[GameConstants.StatCount],
            MinEffectiveStatWithTrait: new int[GameConstants.StatCount],
            SkillBonuses: new int[GameConstants.SkillCount],
            NonModeledEffectSummary: "Ночью: +СИЛ/ЛВК/ВОС/Лечение; днём: штраф.")
    };

    public static readonly IReadOnlyList<ChipDefinition> Chips = new[]
    {
        new ChipDefinition(ChipId.Strength,            "+1 Сила",                   "Увеличивает Силу на 1.",                                    StatId.Strength,   null, 1),
        new ChipDefinition(ChipId.Perception,          "+1 Восприятие",             "Увеличивает Восприятие на 1.",                              StatId.Perception, null, 1),
        new ChipDefinition(ChipId.Endurance,           "+1 Выносливость",           "Увеличивает Выносливость на 1.",                            StatId.Endurance,  null, 1),
        new ChipDefinition(ChipId.Charisma,            "+1 Обаяние",                "Увеличивает Обаяние на 1.",                                 StatId.Charisma,   null, 1),
        new ChipDefinition(ChipId.Intellect,           "+1 Интеллект",              "Увеличивает Интеллект на 1.",                               StatId.Intellect,  null, 1),
        new ChipDefinition(ChipId.Agility,             "+1 Ловкость",               "Увеличивает Ловкость на 1.",                                StatId.Agility,    null, 1),
        new ChipDefinition(ChipId.Luck,                "+1 Удача",                  "Увеличивает Удачу на 1.",                                   StatId.Luck,       null, 1),
        new ChipDefinition(ChipId.MaxHp,               "+48 очков здоровья",        "Увеличивает максимальные очки здоровья на 48.",             null, ParamId.MaxHp,               48),
        new ChipDefinition(ChipId.ActionPoints,        "+1 ОД",                     "Увеличивает Очки действия на 1.",                           null, ParamId.ActionPoints,        1),
        new ChipDefinition(ChipId.ArmorClass,          "+4 Класс брони",            "Увеличивает Класс брони на 4.",                             null, ParamId.ArmorClass,          4),
        new ChipDefinition(ChipId.CarryWeight,         "+22 Макс. груз",            "Увеличивает максимальный переносимый груз на 22.",          null, ParamId.CarryWeight,         22),
        new ChipDefinition(ChipId.MeleeDamage,         "+4 Рукопашные поврежд.",    "Увеличивает рукопашные повреждения на 4.",                  null, ParamId.MeleeDamage,         4),
        new ChipDefinition(ChipId.DamageResistance,    "+4% Устойчивость к повр.",  "Увеличивает устойчивость к повреждениям на 4%.",            null, ParamId.DamageResistance,    4),
        new ChipDefinition(ChipId.RadiationResistance, "+8% Устойчив. к радиации",  "Увеличивает устойчивость к радиации на 8%.",                null, ParamId.RadiationResistance, 8),
        new ChipDefinition(ChipId.PoisonResistance,    "+8% Устойчив. к яду",       "Увеличивает устойчивость к яду на 8%.",                     null, ParamId.PoisonResistance,    8),
        new ChipDefinition(ChipId.Sequence,            "+3 Порядок действий",       "Увеличивает порядок действий на 3.",                        null, ParamId.Sequence,            3),
        new ChipDefinition(ChipId.HealingRate,         "+4 Уровень лечения",        "Увеличивает уровень лечения на 4.",                         null, ParamId.HealingRate,         4),
        new ChipDefinition(ChipId.CriticalChance,      "+5% Шанс крита",            "Увеличивает шанс критического удара на 5%.",                null, ParamId.CriticalChance,      5)
    };

    public static readonly IReadOnlyList<QuestDefinition> Quests = new[]
    {
        new QuestDefinition(
            QuestId.Perception,
            "+1 ВС Квест НКР",
            "Выполните квест НКР, чтобы получить +1 к Восприятию (операция у доктора Клауса стоит 50 000 крышек). Блокирует квест «+1 ВН Квест НКР».",
            StatId.Perception,
            null,
            1,
            MutuallyExclusiveQuestIds: new[] { QuestId.Endurance },
            MinLevel: 21,
            MinIntellect: 4,
            MinOutdoorsman: 90,
            MinSpeech: 101,
            DisplayOnlyRequirements: new[] { "Положительная карма", "минимум 105 - Убитых мужчин" }),
        new QuestDefinition(
            QuestId.Endurance,
            "+1 ВН Квест НКР",
            "Выполните квест НКР, чтобы получить +1 к Выносливости (операция у доктора Клауса стоит 50 000 крышек). Блокирует квест «+1 ВС Квест НКР».",
            StatId.Endurance,
            null,
            1,
            MutuallyExclusiveQuestIds: new[] { QuestId.Perception },
            MinLevel: 21,
            BypassAllRequirementsAtLevel: 2,
            BypassLevelNote: "Может быть взят ТОЛЬКО на 2м уровне (это стоит 1 лям денег!), иначе будут активны обычные требования.",
            MinIntellect: 4,
            MinOutdoorsman: 90,
            MinSpeech: 101,
            DisplayOnlyRequirements: new[] { "Положительная карма", "минимум 105 - Убитых мужчин" }),
        new QuestDefinition(
            QuestId.ActionPoints,
            "+1 ОД",
            "Выполните это задание, чтобы получить +1 к Очкам действия.",
            null,
            ParamId.ActionPoints,
            1,
            MinLevel: 18,
            MinIntellect: 4,
            MinOutdoorsman: 91,
            MinOutdoorsmanExclusive: true,
            MinSpeech: 101,
            MinSpeechLabel: "Красноречие 101 или выше (Только для финального квеста)",
            DisplayOnlyRequirements: new[] { "48 или больше убитых мужчин" }),
        new QuestDefinition(
            QuestId.BrotherhoodMaxHp,
            "+50 ХП",
            "Выполните квест Братства Стали, чтобы получить +50 ХП.",
            null,
            ParamId.MaxHp,
            50,
            MinLevel: 30,
            MinOutdoorsman: 100,
            DisplayOnlyRequirementsBeforeChecks: new[]
            {
                "Сдать в общем 100 жетонов Анклава (10, 15, 20, 25, 30 — можно сдавать частями).",
                "минимум 15 кармы НКР"
            },
            BoldHint: "Требуется пройти начальные квесты Элизы (Примитивное племя и работорговцы возле Ямы/Кламата)."),
        new QuestDefinition(
            QuestId.LambadaMedicine,
            "+7 к Санитару и Доктору",
            "Выполнить 3 последовательных квеста Ламбады на нуболоке.",
            null,
            null,
            0,
            MinLevel: 2,
            MaxLevel: 8,
            MinStrength: 6,
            MinIntellect: 3,
            RequireNoBooksRead: true,
            BoldWarningRequirement: "НЕ читайте книги до 9 уровня для доступности этого квеста",
            SkillBonuses: new[]
            {
                new SkillBonusEntry(SkillId.FirstAid, 7),
                new SkillBonusEntry(SkillId.Doctor, 7)
            },
            BoldHint: "Сдавать последний 3-й квест желательно после прокачки Санитара/Доктора очками навыков: после 100% тратится больше скиллпоинтов, поэтому лучше довести навык до 101–102% и сдать квест. Если в планах сделать 300% Санитара, можно качаться до 8 уровня и сдать квест после 150%."),
        new QuestDefinition(
            QuestId.MarcusCombat,
            "+10% ТО и 8% ББ",
            "Квест Маркуса в Брокен-Хиллс.",
            null,
            null,
            0,
            MinIntellect: 4,
            MinOutdoorsman: 99,
            MinSpeech: 79,
            MinSpeechLabel: "79 и выше Красноречие",
            DisplayOnlyRequirements: new[] { "66 и больше убитых мужчин" },
            SkillBonuses: new[]
            {
                new SkillBonusEntry(SkillId.BigGuns, 10),
                new SkillBonusEntry(SkillId.Unarmed, 8)
            }),
        new QuestDefinition(
            QuestId.SfCaptainEnergy,
            "+10% ЭО (Капитан СФ)",
            "Квест капитана в Сан-Франциско. Вариант награды: +10% Энергооружие.",
            null,
            null,
            0,
            MutuallyExclusiveQuestIds: new[] { QuestId.SfCaptainFirstAid, QuestId.SfCaptainBoth },
            DisplayOnlyRequirements: new[]
            {
                "убить лично хотя бы одного моба в трюме",
                "полностью зачистить трюм от мобов"
            },
            SkillBonuses: new[] { new SkillBonusEntry(SkillId.EnergyWeapons, 10) }),
        new QuestDefinition(
            QuestId.SfCaptainFirstAid,
            "+10% Санитара (Капитан СФ)",
            "Квест капитана в Сан-Франциско. Вариант награды: +10% Санитар.",
            null,
            null,
            0,
            MutuallyExclusiveQuestIds: new[] { QuestId.SfCaptainEnergy, QuestId.SfCaptainBoth },
            DisplayOnlyRequirements: new[]
            {
                "убить лично хотя бы одного моба в трюме",
                "полностью зачистить трюм от мобов"
            },
            SkillBonuses: new[] { new SkillBonusEntry(SkillId.FirstAid, 10) }),
        new QuestDefinition(
            QuestId.SfCaptainBoth,
            "+10% ЭО и 10% Санитара (Оба)",
            "Квест капитана в Сан-Франциско. Вариант награды: оба бонуса (+10% Энергооружие и +10% Санитар).",
            null,
            null,
            0,
            MutuallyExclusiveQuestIds: new[] { QuestId.SfCaptainEnergy, QuestId.SfCaptainFirstAid },
            MinSpeech: 110,
            MinSpeechLabel: "110 Красноречия (для обоих бонусов)",
            DisplayOnlyRequirements: new[]
            {
                "убить лично хотя бы одного моба в трюме",
                "полностью зачистить трюм от мобов"
            },
            SkillBonuses: new[]
            {
                new SkillBonusEntry(SkillId.EnergyWeapons, 10),
                new SkillBonusEntry(SkillId.FirstAid, 10)
            }),
        new QuestDefinition(
            QuestId.ValerieSmallRepair,
            "+10% ЛО и 10% ремонт",
            "Квест Валери в ГУ.",
            null,
            null,
            0,
            MinIntellect: 5,
            MinIntellectExclusive: true,
            MinOutdoorsman: 99,
            MinOutdoorsmanExclusive: true,
            MinSpeech: 89,
            MinSpeechExclusive: true,
            RequiredQuestIds: new[] { QuestId.ActionPoints },
            SkillBonuses: new[]
            {
                new SkillBonusEntry(SkillId.SmallGuns, 10),
                new SkillBonusEntry(SkillId.Repair, 10)
            }),
        new QuestDefinition(
            QuestId.NoobFruitHp,
            "+5 ХП (нуболока)",
            "Квест на фрукт на нуболоке. Можно взять в любой момент, но только в калькуляторе.",
            null,
            ParamId.MaxHp,
            5,
            MinLevel: 1,
            MaxLevel: 8,
            LevelRangeDisplayOnly: true),
        new QuestDefinition(
            QuestId.DenPriestHp,
            "+5 ХП (Яма)",
            "Священник в Яме",
            null,
            ParamId.MaxHp,
            5,
            MinLevel: 15,
            MinLevelExclusive: true,
            MinSpeech: 101,
            MinSpeechExclusive: false,
            MinSpeechLabel: "красноречие больше либо равно 101"),
        new QuestDefinition(
            QuestId.NoobFarmerRepair,
            "+10% ремонта",
            "Фермер на нуболоке",
            null,
            null,
            0,
            MinLevel: 1,
            MaxLevel: 8,
            MinRepair: 40,
            SkillBonuses: new[] { new SkillBonusEntry(SkillId.Repair, 10) }),
        new QuestDefinition(
            QuestId.NoobBenderRepair,
            "+15% ремонта",
            "Бендер на нуболоке",
            null,
            null,
            0,
            MinLevel: 1,
            MaxLevel: 8,
            MinSpeech: 30,
            MinSpeechLabel: "минимум 30% красноречия",
            DisplayOnlyRequirements: new[] { "бутылка пива" },
            BoldDisplayOnlyRequirements: new[] { "Только при ПЕРВОМ диалоге" },
            SkillBonuses: new[] { new SkillBonusEntry(SkillId.Repair, 15) }),
        new QuestDefinition(
            QuestId.FalloutHintbook,
            "Книга советов Fallout",
            "Единократно добавляет +6 скиллпоинтов во все навыки.",
            null,
            null,
            0,
            AllSkillsSkillPointBonus: 6),
        new QuestDefinition(
            QuestId.NewRenoLockpick,
            "+100 Взлома",
            "Купить в Нью-Рено у Ти-Рея.",
            null,
            null,
            0,
            MaxLockpick: 149,
            DisplayOnlyRequirements: new[] { "500 000 денег" },
            SkillBonuses: new[] { new SkillBonusEntry(SkillId.Lockpick, 100) })
    };

    /// <summary>
    /// Full radio quest bonus limits (9 single-pick slots / 15 selectable options + 3 repeatable +6 flat skills).
    /// Combat (incl. Traps) and Medicine are mutually exclusive within each group.
    /// </summary>
    public static readonly IReadOnlyList<RadioQuestDefinition> RadioQuests = new[]
    {
        // --- Параметры (6) ---
        new RadioQuestDefinition("rq_hp",       "+48 ХП",                         "Максимальный бонус радиоквестов: +48 ХП.",                                     RadioQuestCategory.Parameter, TargetParam: ParamId.MaxHp,          AppliedAmount: 48, RequiredItems: "Мантия Стража моста, Кольт Анаконда, XL70E3, H&K G36, M41A/2, Гатлинг-лазер"),
        new RadioQuestDefinition("rq_crit",     "+5% шанса крита",                "Максимальный бонус радиоквестов: +5% к шансу критического удара.",             RadioQuestCategory.Parameter, TargetParam: ParamId.CriticalChance, AppliedAmount: 5, IsPercent: true, RequiredItems: "Гаусс-винтовка, Слонобой, Бозар, Импульсное ружье YK42B"),
        new RadioQuestDefinition("rq_carry",    "+20 грузоподъёмности",           "Максимальный бонус радиоквестов: +20 кг к максимальному переносимому грузу.",  RadioQuestCategory.Parameter, TargetParam: ParamId.CarryWeight,    AppliedAmount: 20, RequiredItems: "Ручная бомбарда, Камень, Пушечные ядра"),
        new RadioQuestDefinition("rq_heal",     "+4 Уровень лечения",             "Максимальный бонус радиоквестов: +4 к уровню лечения.",                        RadioQuestCategory.Parameter, TargetParam: ParamId.HealingRate,    AppliedAmount: 4, RequiredItems: "Противоядие от винта"),
        new RadioQuestDefinition("rq_anticrit", "+5% антикрит",                   "Максимальный бонус радиоквестов: +5% к антикриту.",                            RadioQuestCategory.Parameter, TargetParam: ParamId.AntiCrit,       AppliedAmount: 5, IsPercent: true, RequiredItems: ".700 Найтро Экспресс"),
        new RadioQuestDefinition("rq_melee",    "+8 рукопашный урон",             "Максимальный бонус радиоквестов: +8 к рукопашным повреждениям.",               RadioQuestCategory.Parameter, TargetParam: ParamId.MeleeDamage,    AppliedAmount: 8, BoldRedWarning: "Блокирует РК на резисты!", RequiredItems: "Суперкувалда, Суперэлектрокнут, Силовой кастет, Силовой суперкастет"),

        // --- Очки навыков (1) ---
        new RadioQuestDefinition("rq_sp",       "+36 скиллпоинтов (очков навыков)", "Максимальный бонус радиоквестов: +36 свободных очков навыков.",              RadioQuestCategory.SkillPoints, AppliedAmount: 36, RequiredItems: "Кевларовая мантия"),

        // --- Боевой навык: +35 в сумме, взаимоисключающие (6, включая Ловушки) ---
        new RadioQuestDefinition("rq_small_guns", "+35 к Легкому",       "Максимальный бонус радиоквестов: +35 к навыку «Легкое оружие». Блокирует остальные боевые навыки.",  RadioQuestCategory.Skill, TargetSkill: SkillId.SmallGuns,     AppliedAmount: 35, IsPercent: true, ExclusionGroup: "combat", RequiredItems: "Гаусс-пистолет, Панкор Джекхаммер, Патроны 2мм EC"),
        new RadioQuestDefinition("rq_big_guns",   "+35 к Тяжелому",      "Максимальный бонус радиоквестов: +35 к навыку «Тяжелое оружие». Блокирует остальные боевые навыки.", RadioQuestCategory.Skill, TargetSkill: SkillId.BigGuns,       AppliedAmount: 35, IsPercent: true, ExclusionGroup: "combat", RequiredItems: "Миниган Виндикатор, MSP"),
        new RadioQuestDefinition("rq_energy",     "+35 к Энерго",        "Максимальный бонус радиоквестов: +35 к навыку «Энергооружие». Блокирует остальные боевые навыки.",   RadioQuestCategory.Skill, TargetSkill: SkillId.EnergyWeapons, AppliedAmount: 35, IsPercent: true, ExclusionGroup: "combat", RequiredItems: "Солнечный скорчер, Ядерный микрореактор"),
        new RadioQuestDefinition("rq_throwing",   "+35 к Метательному",  "Максимальный бонус радиоквестов: +35 к навыку «Метательное». Блокирует остальные боевые навыки.",    RadioQuestCategory.Skill, TargetSkill: SkillId.Throwing,      AppliedAmount: 35, IsPercent: true, ExclusionGroup: "combat", RequiredItems: "Коктейль Молотова, Осколочная граната, Плазменная граната, Метательный нож, Шип растения"),
        new RadioQuestDefinition("rq_unarmed",    "+35 к Ближнему бою",  "Максимальный бонус радиоквестов: +35 к навыку «Ближний бой». Блокирует остальные боевые навыки.",    RadioQuestCategory.Skill, TargetSkill: SkillId.Unarmed,       AppliedAmount: 35, IsPercent: true, ExclusionGroup: "combat", RequiredItems: "Вакидзаси, Боксерские перчатки, Перчатки с утяжелителем, Цепь"),
        new RadioQuestDefinition("rq_traps",      "+35 к Ловушкам",      "Максимальный бонус радиоквестов: +35 к навыку «Ловушки». Блокирует остальные боевые навыки.",        RadioQuestCategory.Skill, TargetSkill: SkillId.Traps,         AppliedAmount: 35, IsPercent: true, ExclusionGroup: "combat", RequiredItems: "Динамит, Пластиковая взрывчатка, Мина, Ловушка"),

        // --- Медицина: Санитар или Доктор (2) ---
        new RadioQuestDefinition("rq_first_aid", "+35 к Санитару",       "Максимальный бонус радиоквестов: +35 к навыку «Санитар». Блокирует бонус к «Доктору».",              RadioQuestCategory.Skill, TargetSkill: SkillId.FirstAid, AppliedAmount: 35, IsPercent: true, ExclusionGroup: "medicine", RequiredItems: "Аптечка первой помощи, Аптечка военфельдшера"),
        new RadioQuestDefinition("rq_doctor",    "+35 к Доктору",        "Максимальный бонус радиоквестов: +35 к навыку «Доктор». Блокирует бонус к «Санитару».",              RadioQuestCategory.Skill, TargetSkill: SkillId.Doctor,   AppliedAmount: 35, IsPercent: true, ExclusionGroup: "medicine", RequiredItems: "Пистолет-иньектор, Ружье-иньектор, Докторский чемоданчик, Сумка парамедика")
    };

    /// <summary>
    /// Purchased bonuses ("Покупные бонусы") available on tab 1 of the RadioQuests dialog.
    /// </summary>
    public static readonly IReadOnlyList<PurchasedBonusDefinition> PurchasedBonuses = new[]
    {
        // --- Параметры ---
        new PurchasedBonusDefinition("pb_hp",       "+50 ХП",               "Покупной бонус: +50 ХП. Блокирует обычный РК «+48 ХП».",                                                1_000_000, PurchasedBonusCategory.Parameter, TargetParam: ParamId.MaxHp,            AppliedAmount: 50, BlockedRadioQuestIds: new[] { "rq_hp" }),
        new PurchasedBonusDefinition("pb_crit",     "+5% шанса крита",      "Покупной бонус: +5% к шансу крита. Блокирует обычный РК «+5% шанса крита».",                             500_000, PurchasedBonusCategory.Parameter, TargetParam: ParamId.CriticalChance,   AppliedAmount: 5, IsPercent: true, BlockedRadioQuestIds: new[] { "rq_crit" }),
        new PurchasedBonusDefinition("pb_anticrit", "+5% антикрит",         "Покупной бонус: +5% к антикриту. Блокирует обычный РК «+5% антикрит».",                                  500_000, PurchasedBonusCategory.Parameter, TargetParam: ParamId.AntiCrit,         AppliedAmount: 5, IsPercent: true, BlockedRadioQuestIds: new[] { "rq_anticrit" }),
        new PurchasedBonusDefinition("pb_carry",    "+20 грузоподъёмности", "Покупной бонус: +20 кг к максимальному грузу. Блокирует обычный РК «+20 грузоподъёмности».",             500_000, PurchasedBonusCategory.Parameter, TargetParam: ParamId.CarryWeight,      AppliedAmount: 20, BlockedRadioQuestIds: new[] { "rq_carry" }),
        new PurchasedBonusDefinition("pb_heal",     "+4 Уровень лечения",   "Покупной бонус: +4 к уровню лечения. Блокирует обычный РК «+4 Уровень лечения».",                        500_000, PurchasedBonusCategory.Parameter, TargetParam: ParamId.HealingRate,      AppliedAmount: 4, BlockedRadioQuestIds: new[] { "rq_heal" }),

        // --- Резисты или Рукопашный урон (взаимоисключающие) ---
        new PurchasedBonusDefinition("pb_resists",  "+4% резисты (норма)",  "Покупной бонус: +4% к устойчивости к повреждениям (норма). Взаимоисключаем с «+8 рукопашный урон». Блокирует обычный РК на рукопашный урон.", 1_000_000, PurchasedBonusCategory.Parameter, TargetParam: ParamId.DamageResistance, AppliedAmount: 4, IsPercent: true, ExclusionGroup: "pb_def_melee", BlockedRadioQuestIds: new[] { "rq_melee" }),
        new PurchasedBonusDefinition("pb_melee",    "+8 рукопашный урон",   "Покупной бонус: +8 к рукопашным повреждениям. Взаимоисключаем с «+4% резисты (норма)». Блокирует обычный РК на рукопашный урон.",              1_000_000, PurchasedBonusCategory.Parameter, TargetParam: ParamId.MeleeDamage,      AppliedAmount: 8, ExclusionGroup: "pb_def_melee", BlockedRadioQuestIds: new[] { "rq_melee" }),

        // --- Очки навыков ---
        new PurchasedBonusDefinition("pb_sp",       "+36 скиллпоинтов",     "Покупной бонус: +36 свободных очков навыков. Блокирует обычный РК «+36 скиллпоинтов».",                    500_000, PurchasedBonusCategory.SkillPoints, AppliedAmount: 36, BlockedRadioQuestIds: new[] { "rq_sp" }),

        // --- Боевой навык: +35 (выберите один, включая Ловушки) ---
        new PurchasedBonusDefinition("pb_small_guns", "+35 к Легкому",      "Покупной бонус: +35 к навыку «Легкое оружие». Блокирует остальные боевые покупные бонусы и боевые РК.",     1_000_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.SmallGuns,     AppliedAmount: 35, IsPercent: true, ExclusionGroup: "pb_combat", BlockedRadioExclusionGroups: new[] { "combat" }),
        new PurchasedBonusDefinition("pb_big_guns",   "+35 к Тяжелому",     "Покупной бонус: +35 к навыку «Тяжелое оружие». Блокирует остальные боевые покупные бонусы и боевые РК.",    1_000_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.BigGuns,       AppliedAmount: 35, IsPercent: true, ExclusionGroup: "pb_combat", BlockedRadioExclusionGroups: new[] { "combat" }),
        new PurchasedBonusDefinition("pb_energy",     "+35 к Энерго",       "Покупной бонус: +35 к навыку «Энергооружие». Блокирует остальные боевые покупные бонусы и боевые РК.",      1_000_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.EnergyWeapons, AppliedAmount: 35, IsPercent: true, ExclusionGroup: "pb_combat", BlockedRadioExclusionGroups: new[] { "combat" }),
        new PurchasedBonusDefinition("pb_throwing",   "+35 к Метательному", "Покупной бонус: +35 к навыку «Метательное». Блокирует остальные боевые покупные бонусы и боевые РК.",       1_000_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.Throwing,      AppliedAmount: 35, IsPercent: true, ExclusionGroup: "pb_combat", BlockedRadioExclusionGroups: new[] { "combat" }),
        new PurchasedBonusDefinition("pb_unarmed",    "+35 к Ближнему бою", "Покупной бонус: +35 к навыку «Ближний бой». Блокирует остальные боевые покупные бонусы и боевые РК.",       1_000_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.Unarmed,       AppliedAmount: 35, IsPercent: true, ExclusionGroup: "pb_combat", BlockedRadioExclusionGroups: new[] { "combat" }),
        new PurchasedBonusDefinition("pb_traps",      "+35 к Ловушкам",     "Покупной бонус: +35 к навыку «Ловушки». Блокирует остальные боевые покупные бонусы и боевые РК.",           1_000_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.Traps,         AppliedAmount: 35, IsPercent: true, ExclusionGroup: "pb_combat", BlockedRadioExclusionGroups: new[] { "combat" }),

        // --- Медицина: +35 (Санитар или Доктор) ---
        new PurchasedBonusDefinition("pb_first_aid", "+35 к Санитару",      "Покупной бонус: +35 к навыку «Санитар». Блокирует покупной бонус к «Доктору» и медицинские РК.",             500_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.FirstAid, AppliedAmount: 35, IsPercent: true, ExclusionGroup: "pb_medicine", BlockedRadioExclusionGroups: new[] { "medicine" }),
        new PurchasedBonusDefinition("pb_doctor",    "+35 к Доктору",       "Покупной бонус: +35 к навыку «Доктор». Блокирует покупной бонус к «Санитару» и медицинские РК.",             500_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.Doctor,   AppliedAmount: 35, IsPercent: true, ExclusionGroup: "pb_medicine", BlockedRadioExclusionGroups: new[] { "medicine" }),

        // --- Повторяемые покупки (+50 за шаг до 300%) ---
        new PurchasedBonusDefinition("pb_repair",    "Ремонт (+50 за шаг)", "Покупной бонус: +50 к навыку «Ремонт» за каждую покупку (до 300%).", 500_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.Repair,   AppliedAmount: 50, IsPercent: true, Repeatable: true),
        new PurchasedBonusDefinition("pb_lockpick",  "Взлом (+50 за шаг)",  "Покупной бонус: +50 к навыку «Взлом» за каждую покупку (до 300%).",  500_000, PurchasedBonusCategory.Skill, TargetSkill: SkillId.Lockpick, AppliedAmount: 50, IsPercent: true, Repeatable: true)
    };

    private static readonly Dictionary<TraitId, TraitDefinition> TraitMap = Traits.ToDictionary(t => t.Id);
    private static readonly Dictionary<ChipId, ChipDefinition> ChipMap = Chips.ToDictionary(c => c.Id);
    private static readonly Dictionary<QuestId, QuestDefinition> QuestMap = Quests.ToDictionary(q => q.Id);
    private static readonly Dictionary<SkillId, SkillDefinition> SkillMap = Skills.ToDictionary(s => s.Id);
    private static readonly Dictionary<string, RadioQuestDefinition> RadioQuestMap = RadioQuests.ToDictionary(r => r.Id, StringComparer.Ordinal);
    private static readonly Dictionary<string, PurchasedBonusDefinition> PurchasedBonusMap = PurchasedBonuses.ToDictionary(p => p.Id, StringComparer.Ordinal);

    public static TraitDefinition GetTrait(TraitId id) => TraitMap[id];
    public static ChipDefinition GetChip(ChipId id) => ChipMap[id];
    public static QuestDefinition GetQuest(QuestId id) => QuestMap[id];
    public static SkillDefinition GetSkill(SkillId id) => SkillMap[id];
    public static RadioQuestDefinition GetRadioQuest(string id) => RadioQuestMap[id];
    public static bool TryGetRadioQuest(string id, out RadioQuestDefinition? def) => RadioQuestMap.TryGetValue(id, out def);
    public static PurchasedBonusDefinition GetPurchasedBonus(string id) => PurchasedBonusMap[id];
    public static bool TryGetPurchasedBonus(string id, out PurchasedBonusDefinition? def) => PurchasedBonusMap.TryGetValue(id, out def);

    private static int[] CreateStatArray(StatId id, int value)
    {
        var arr = new int[GameConstants.StatCount];
        arr[(int)id] = value;
        return arr;
    }

    private static int[] CreateGoodNaturedSkillBonuses()
    {
        var arr = new int[GameConstants.SkillCount];
        arr[(int)SkillId.SmallGuns] = -20;
        arr[(int)SkillId.BigGuns] = -20;
        arr[(int)SkillId.EnergyWeapons] = -20;
        arr[(int)SkillId.Unarmed] = -20;
        arr[(int)SkillId.Throwing] = -20;
        arr[(int)SkillId.FirstAid] = 30;
        arr[(int)SkillId.Doctor] = 30;
        arr[(int)SkillId.Speech] = 30;
        arr[(int)SkillId.Barter] = 30;
        return arr;
    }

    private static SkillBonusEntry[] CreateAllSkillsBonus(int amount)
    {
        var arr = new SkillBonusEntry[GameConstants.SkillCount];
        for (int i = 0; i < GameConstants.SkillCount; i++)
            arr[i] = new SkillBonusEntry((SkillId)i, amount);
        return arr;
    }
}
