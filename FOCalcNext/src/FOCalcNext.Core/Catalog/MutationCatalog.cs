using FOCalcNext.Core.Domain;

namespace FOCalcNext.Core.Catalog;

public sealed record MutationDefinition(
    MutationType Type,
    string DisplayName,
    string ShortButtonLabel,
    long Cost,
    int[] BonusPerkIds,
    int MaxHpBonus = 0,
    int ArmorClassBonus = 0,
    int CarryWeightBonus = 0,
    int HealingRateBonus = 0,
    int DamageResistanceBonus = 0,
    int RadiationResistanceBonus = 0,
    int AntiCritBonus = 0,
    bool FullRadiationImmunity = false,
    bool FullPoisonImmunity = false,
    bool ZeroesSneak = false,
    bool ZeroesDodge = false,
    int FlatEnergyWeaponsBonus = 0,
    bool CanPurchaseEnergyOnly = false,
    bool CanPurchaseAnyCombatSkill = false,
    int MinStrength = 0,
    int? MaxSneak = null,
    bool MaxSneakExclusive = false,
    int? MinSneak = null,
    int? MaxDodge = null,
    bool MaxDodgeExclusive = false,
    int? MinDodge = null,
    int MinBigGuns = 0,
    TraitId? RequiredTrait = null,
    int[]? ForbiddenPerkIds = null,
    string[]? NonModeledEffects = null);

public static class MutationCatalog
{
    public static readonly SkillId[] GhoulCombatSkills =
    {
        SkillId.SmallGuns,
        SkillId.EnergyWeapons,
        SkillId.Unarmed,
        SkillId.Throwing
    };

    public static readonly SkillId[] RobotPurchasableCombatSkills =
    {
        SkillId.SmallGuns,
        SkillId.BigGuns,
        SkillId.EnergyWeapons
    };

    public static readonly IReadOnlyList<MutationDefinition> All = new[]
    {
        new MutationDefinition(
            MutationType.SuperMutant,
            DisplayName: "Супермутант",
            ShortButtonLabel: "Супермутант",
            Cost: GameConstants.MutationCost,
            BonusPerkIds: new[] { 17, 68, 3 }, // Человек-глыба, Обращение с оружием, Доп. рукопашн. повр.
            MaxHpBonus: 100,
            CarryWeightBonus: 100,
            HealingRateBonus: 3,
            FullRadiationImmunity: true,
            ZeroesSneak: true,
            ZeroesDodge: true,
            MinStrength: 6,
            MaxSneak: 120,
            MaxDodge: 120,
            MaxDodgeExclusive: true,
            ForbiddenPerkIds: new[] { 80, 39, 72 }, // Привидение, Бесшумный бег, Тихая смерть
            NonModeledEffects: new[]
            {
                "• Полный иммунитет к радиации.",
                "• Скрытность и Уклонение обнуляются при мутации.",
                "• Нет части анимаций (нельзя держать лёгкое оружие).",
                "• Носит исключительно броню для мутантов.",
                "• Перед превращением нельзя быть в броне и под наркотой.",
                "• Запрещён перк «Реаниматор» (не учитывается в каталоге перков).",
                "• Мутация необратима; новые импланты и радиоквесты/покупки в СФ заблокированы."
            }),

        new MutationDefinition(
            MutationType.Ghoul,
            DisplayName: "Гуль",
            ShortButtonLabel: "Гуль",
            Cost: GameConstants.MutationCost,
            BonusPerkIds: new[] { 48 }, // Меткость (+6 к обзору)
            FullRadiationImmunity: true,
            ForbiddenPerkIds: new[] { 17 }, // Человек-глыба
            NonModeledEffects: new[]
            {
                "• Может употребить +1 наркотик сверх обычного лимита.",
                "• Полный иммунитет к радиации; может бегать.",
                "• Доступна человеческая броня, кроме металлической и Тесла.",
                "• Оружие: лёгкое (одноручное и двуручное), метательное, рукопашное (кроме суперкувалды), энергопистолеты.",
                "• Зависим от Джета: с активным «Джет» в блоке «Наркота» +10% крит и +50 к доступным боевым навыкам; без него −50% крит и −100.",
                "• Запрещены перки «Человек-глыба» и «Реаниматор».",
                "• Мутация необратима; новые импланты и радиоквесты/покупки в СФ заблокированы."
            }),

        new MutationDefinition(
            MutationType.Deathclaw,
            DisplayName: "Коготь смерти",
            ShortButtonLabel: "Коготь смерти",
            Cost: GameConstants.MutationCost,
            BonusPerkIds: new[] { 11, 17, 3 }, // Ночное зрение, Человек-глыба, Доп. рукопашн. повр.
            ArmorClassBonus: 6,
            CarryWeightBonus: 50,
            DamageResistanceBonus: 35,
            RadiationResistanceBonus: 20,
            AntiCritBonus: 5,
            FullPoisonImmunity: true,
            ZeroesSneak: true,
            MaxSneak: 130,
            MaxSneakExclusive: true,
            NonModeledEffects: new[]
            {
                "• Резисты / поглощение (справочно): Норм 35% / 3, Лазер 30% / 5, Огонь 25% / 6, Взрыв 25% / 6, Плазма 20% / 4, Электро 25% / 2.",
                "• Полный иммунитет к яду. Скрытность обнуляется.",
                "• Особый предмет «Зубы»: +10% крита, +8 критролл, отравление и вампиризм (1/3 урона).",
                "• Поедание трупов: 1/3 макс. ХП (кроме удержания баз), выпадают кости.",
                "• Только рукопашный бой; 2 силовых кастета, 3 брони Когтя, гранаты из доп. слота.",
                "• Нельзя человеческое оружие/броню и сникера. +25% скорости по глобалу.",
                "• Репликация только в пещере, фикс. 210 сек. Запрещён перк «Реаниматор».",
                "• Мутация необратима; новые импланты и радиоквесты/покупки в СФ заблокированы."
            }),

        new MutationDefinition(
            MutationType.RobotEyebot,
            DisplayName: "Робот — Робоглаз",
            ShortButtonLabel: "Робоглаз",
            Cost: GameConstants.MutationCost,
            BonusPerkIds: new[] { 48, 11, 63, 66, 72 }, // Меткость, Ночное зрение, Анатомия жизни, Зубрежка, Тихая смерть
            DamageResistanceBonus: 20,
            AntiCritBonus: 5,
            FullRadiationImmunity: true,
            FullPoisonImmunity: true,
            FlatEnergyWeaponsBonus: 150,
            MinSneak: 150,
            MinDodge: 150,
            NonModeledEffects: new[]
            {
                "• Ремонт вместо Санитара, Наука вместо Доктора; КБ влияет на отхил вместо уровня лечения.",
                "• Резисты без брони (справочно): Норм +20%, Взрыв +20%, Лазер +20%, Плазма +20%. Без брони нет резиста к ЭМП.",
                "• Может быть сникером и уклонистом («Бесшумный бег» не нужен — ходит).",
                "• Своя броня и оружие («Игла», «Игла мод.2»). +25% скорости по глобалу.",
                "• Лечение кусачками и суперремнабором; нельзя наркоту, стимпаки и реанимацию.",
                "• «Анатомия жизни» не действует против роботов. Иммунитет к яду и радиации.",
                "• Репликация рядом с Сиеррой: 60 сек, бесплатно. Запрещён перк «Реаниматор».",
                "• Мутация необратима; новые импланты и радиоквесты/покупки в СФ заблокированы."
            }),

        new MutationDefinition(
            MutationType.RobotHandy,
            DisplayName: "Робот — Помощник",
            ShortButtonLabel: "Робот-помощник",
            Cost: GameConstants.MutationCost,
            BonusPerkIds: new[] { 63, 11, 66, 68 }, // Анатомия жизни, Ночное зрение, Зубрежка, Обращение с оружием
            DamageResistanceBonus: 4,
            AntiCritBonus: 10,
            FullRadiationImmunity: true,
            FullPoisonImmunity: true,
            ZeroesSneak: true,
            ZeroesDodge: true,
            MaxSneak: 130,
            MaxDodge: 130,
            NonModeledEffects: new[]
            {
                "• Ремонт вместо Санитара, Наука вместо Доктора; КБ влияет на отхил вместо уровня лечения.",
                "• Крит +10% (только на прицельные выстрелы, не на очереди). Все резисты +4%.",
                "• Не может использовать пистолеты и ружья. Доп. переносимый вес.",
                "• Скрытность и Уклонение обнуляются. +25% скорости по глобалу.",
                "• Лечение кусачками и суперремнабором; нельзя наркоту, стимпаки и реанимацию.",
                "• «Анатомия жизни» не действует против роботов. Иммунитет к яду и радиации.",
                "• Репликация рядом с Сиеррой: 60 сек, бесплатно. Запрещён перк «Реаниматор».",
                "• Мутация необратима; новые импланты и радиоквесты/покупки в СФ заблокированы."
            }),

        new MutationDefinition(
            MutationType.RobotSentry,
            DisplayName: "Робот — Страж",
            ShortButtonLabel: "Робот-страж",
            Cost: GameConstants.MutationCost,
            BonusPerkIds: new[] { 66, 68, 17, 11, 63, 5 }, // Зубрежка, Обращение, Глыба, Ночное зрение, Анатомия, Бонус точности
            DamageResistanceBonus: 8,
            AntiCritBonus: 15,
            FullRadiationImmunity: true,
            FullPoisonImmunity: true,
            ZeroesSneak: true,
            ZeroesDodge: true,
            CanPurchaseEnergyOnly: true,
            MaxSneak: 130,
            MaxDodge: 130,
            MinBigGuns: 200,
            RequiredTrait: TraitId.FastShot,
            NonModeledEffects: new[]
            {
                "• Ремонт вместо Санитара, Наука вместо Доктора; КБ влияет на отхил вместо уровня лечения.",
                "• Все резисты +8%. Доп. переносимый вес. Скрытность и Уклонение обнуляются.",
                "• Может докупить навык «Энергетическое оружие» до 300% в СФ (2 000 000).",
                "• Стреляет из оружия с анимацией миниганов, бомбард и огнемёта (без Гипера, Бозара, Авиагана).",
                "• Лечение кусачками и суперремнабором; нельзя наркоту, стимпаки и реанимацию.",
                "• «Анатомия жизни» не действует против роботов. Иммунитет к яду и радиации. +25% по глобалу.",
                "• Репликация рядом с Сиеррой: 60 сек, бесплатно. Запрещён перк «Реаниматор».",
                "• Мутация необратима; новые импланты и радиоквесты/покупки в СФ заблокированы."
            }),

        new MutationDefinition(
            MutationType.RobotHumanoid,
            DisplayName: "Робот — Гуманоид-штурмовик",
            ShortButtonLabel: "Гуманоид-штурмовик",
            Cost: GameConstants.MutationCost,
            BonusPerkIds: new[] { 66, 68, 11, 63, 17, 0 }, // Зубрежка, Обращение, Ночное зрение, Анатомия, Глыба, Пробой брони
            DamageResistanceBonus: 4,
            AntiCritBonus: 5,
            FullRadiationImmunity: true,
            FullPoisonImmunity: true,
            ZeroesSneak: true,
            ZeroesDodge: true,
            CanPurchaseAnyCombatSkill: true,
            MaxSneak: 130,
            MaxDodge: 130,
            RequiredTrait: TraitId.FastShot,
            NonModeledEffects: new[]
            {
                "• Ремонт вместо Санитара, Наука вместо Доктора; КБ влияет на отхил вместо уровня лечения.",
                "• Все резисты +4%. Доп. переносимый вес. Скрытность и Уклонение обнуляются.",
                "• Может бегать (в отличие от других роботов). Модули защиты не влияют на скорость.",
                "• Может докупить 1 боевой навык (Лёгкое / Тяжёлое / Энерго) до 300% в СФ (2 000 000).",
                "• Лечение кусачками и суперремнабором; нельзя наркоту, стимпаки и реанимацию.",
                "• «Анатомия жизни» не действует против роботов. Иммунитет к яду и радиации. +25% по глобалу.",
                "• Репликация рядом с Сиеррой: 60 сек, бесплатно. Запрещён перк «Реаниматор».",
                "• Мутация необратима; новые импланты и радиоквесты/покупки в СФ заблокированы."
            })
    };

    public static bool IsRobot(MutationType type) =>
        type is MutationType.RobotEyebot
            or MutationType.RobotHandy
            or MutationType.RobotSentry
            or MutationType.RobotHumanoid;

    public static bool CanPurchaseCombatSkill(MutationType type) =>
        type is MutationType.RobotSentry or MutationType.RobotHumanoid;

    public static MutationDefinition? Get(MutationType type)
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Type == type)
                return All[i];
        }
        return null;
    }
}
