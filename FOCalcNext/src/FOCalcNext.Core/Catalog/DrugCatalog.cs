using FOCalcNext.Core.Domain;

namespace FOCalcNext.Core.Catalog;

public sealed record DrugWithdrawalEffect(
    string Label,
    int Delta,
    bool IsPercent = false);

public sealed record DrugDefinition(
    string Id,
    string Name,
    bool IsPhoenixToggle,
    int StrDelta = 0,
    int PerDelta = 0,
    int EndDelta = 0,
    int ChaDelta = 0,
    int IntDelta = 0,
    int AgiDelta = 0,
    int LckDelta = 0,
    int MaxHpDelta = 0,
    int ArmorClassDelta = 0,
    int ActionPointsDelta = 0,
    int DamageResistanceDelta = 0,
    int HealingRateDelta = 0,
    int DurationSeconds = 0,
    DrugWithdrawalEffect[]? WithdrawalEffects = null,
    string? NonModeledEffect = null,
    bool CountsTowardLimit = true,
    int MaxDoses = 0);

/// <summary>
/// Live temporary drug/Phoenix buff overlay for level-36 inspection.
/// Deliberately separate from CharacterBuildState so it never mutates saved builds or build codes.
/// </summary>
public sealed class DrugOverlayState
{
    public bool Active { get; set; }
    public bool PhoenixActive { get; set; }
    public Dictionary<string, int> DrugCounts { get; } = new(StringComparer.Ordinal);

    public int GetCount(string drugId) => DrugCounts.TryGetValue(drugId, out int c) ? c : 0;

    public int TotalDrugDoses
    {
        get
        {
            int sum = 0;
            foreach (var (id, count) in DrugCounts)
            {
                if (count <= 0) continue;
                if (DrugCatalog.TryGet(id, out var def) && def != null && def.CountsTowardLimit)
                    sum += count;
            }
            return sum;
        }
    }

    public bool HasAnyEffect
    {
        get
        {
            if (!Active) return false;
            if (PhoenixActive) return true;
            foreach (var count in DrugCounts.Values)
            {
                if (count > 0) return true;
            }
            return false;
        }
    }

    public void Clear()
    {
        PhoenixActive = false;
        DrugCounts.Clear();
    }

    public void SetCount(string drugId, int count)
    {
        if (count <= 0)
            DrugCounts.Remove(drugId);
        else
            DrugCounts[drugId] = count;
    }

    public static int GetDrugLimit(CharacterBuildState state)
    {
        int limit = 2;
        if (state.SelectedTraits.Contains(TraitId.ChemResistant))
            limit += 1;
        if (state.SelectedMutation == MutationType.Ghoul)
            limit += 1;
        return limit;
    }
}

/// <summary>
/// Drug definitions sourced from FOLauncher/strings.xml (str_148) plus Phoenix base buff (str_144).
/// </summary>
public static class DrugCatalog
{
    public const string PhoenixId = "phoenix";
    public const string JetId = "jet";

    public static readonly IReadOnlyList<DrugDefinition> All = new[]
    {
        new DrugDefinition(
            Id: PhoenixId,
            Name: "Феникс",
            IsPhoenixToggle: true,
            StrDelta: 2,
            PerDelta: 2,
            AgiDelta: 2),
        new DrugDefinition(
            Id: JetId,
            Name: "Джет",
            IsPhoenixToggle: false,
            StrDelta: 1,
            PerDelta: 1,
            ActionPointsDelta: 1,
            DurationSeconds: 12 * 60,
            WithdrawalEffects: new[]
            {
                new DrugWithdrawalEffect("ОД", -2),
                new DrugWithdrawalEffect("Сила", -4),
                new DrugWithdrawalEffect("Восприятие", -4)
            }),
        new DrugDefinition(
            Id: "cookie",
            Name: "Печенька",
            IsPhoenixToggle: false,
            ActionPointsDelta: 1,
            DurationSeconds: 45,
            CountsTowardLimit: false,
            MaxDoses: 20),
        new DrugDefinition(
            Id: "turbo_gum",
            Name: "Форсажная жвачка",
            IsPhoenixToggle: false,
            StrDelta: 1,
            AgiDelta: -1,
            DurationSeconds: 11 * 60,
            WithdrawalEffects: new[]
            {
                new DrugWithdrawalEffect("Сила", -2)
            },
            NonModeledEffect: "Ускорение движения"),
        new DrugDefinition(
            Id: "postament",
            Name: "Постамент",
            IsPhoenixToggle: false,
            StrDelta: 3,
            AgiDelta: 3,
            DamageResistanceDelta: 5,
            DurationSeconds: 11 * 60,
            WithdrawalEffects: new[]
            {
                new DrugWithdrawalEffect("Сила", -6),
                new DrugWithdrawalEffect("Ловкость", -6),
                new DrugWithdrawalEffect("Уст. к повр.", -10, IsPercent: true)
            },
            CountsTowardLimit: false,
            MaxDoses: 1),
        new DrugDefinition(
            Id: "mentats",
            Name: "Ментат",
            IsPhoenixToggle: false,
            StrDelta: -1,
            PerDelta: 2,
            ChaDelta: 2,
            IntDelta: 1,
            DurationSeconds: 48 * 60,
            WithdrawalEffects: new[]
            {
                new DrugWithdrawalEffect("Интеллект", -3),
                new DrugWithdrawalEffect("Восприятие", -4),
                new DrugWithdrawalEffect("Обаяние", -3)
            }),
        new DrugDefinition(
            Id: "voodoo",
            Name: "Вуду",
            IsPhoenixToggle: false,
            PerDelta: -1,
            AgiDelta: 1,
            LckDelta: 2,
            DurationSeconds: 18 * 60,
            WithdrawalEffects: new[]
            {
                new DrugWithdrawalEffect("Удача", -4),
                new DrugWithdrawalEffect("Ловкость", -3),
                new DrugWithdrawalEffect("Восприятие", -1)
            }),
        new DrugDefinition(
            Id: "buffout",
            Name: "Баффаут",
            IsPhoenixToggle: false,
            StrDelta: 2,
            EndDelta: 2,
            AgiDelta: 1,
            HealingRateDelta: -4,
            DurationSeconds: 18 * 60,
            WithdrawalEffects: new[]
            {
                new DrugWithdrawalEffect("Сила", -4),
                new DrugWithdrawalEffect("Ловкость", -3),
                new DrugWithdrawalEffect("Выносливость", -3),
                new DrugWithdrawalEffect("Ур. лечения", +1)
            }),
        new DrugDefinition(
            Id: "psycho",
            Name: "Психо",
            IsPhoenixToggle: false,
            PerDelta: -1,
            AgiDelta: 3,
            MaxHpDelta: 50,
            ArmorClassDelta: -10,
            DurationSeconds: 12 * 60,
            WithdrawalEffects: new[]
            {
                new DrugWithdrawalEffect("Ловкость", -3),
                new DrugWithdrawalEffect("Макс. ХП", -25),
                new DrugWithdrawalEffect("Восприятие", +1),
                new DrugWithdrawalEffect("Класс брони", +3)
            },
            NonModeledEffect: "+50 Текущие очки жизней"),
        new DrugDefinition(
            Id: "mutabor",
            Name: "Мутабор",
            IsPhoenixToggle: false,
            StrDelta: 3,
            PerDelta: -2,
            EndDelta: 3,
            IntDelta: -3,
            DurationSeconds: 18 * 60,
            WithdrawalEffects: new[]
            {
                new DrugWithdrawalEffect("Сила", -4),
                new DrugWithdrawalEffect("Восприятие", -2),
                new DrugWithdrawalEffect("Выносливость", -5)
            })
    };

    private static readonly Dictionary<string, DrugDefinition> ById = All.ToDictionary(d => d.Id, StringComparer.Ordinal);

    public static bool TryGet(string id, out DrugDefinition? def) => ById.TryGetValue(id, out def);
}
