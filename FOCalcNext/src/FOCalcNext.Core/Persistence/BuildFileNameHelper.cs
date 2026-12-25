using System.Globalization;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.Core.Persistence;

/// <summary>
/// Generates descriptive, Windows-safe PNG filenames when the "Не называть билды кодом" option is enabled.
/// </summary>
public static class BuildFileNameHelper
{
    private static readonly (SkillId Skill, string Prefix, int Threshold)[] CombatSkillPrefixes =
    {
        (SkillId.SmallGuns,     "ЛО",  200),
        (SkillId.BigGuns,       "ТО",  200),
        (SkillId.EnergyWeapons, "ЭО",  200),
        (SkillId.Throwing,      "Мет", 200),
        (SkillId.Unarmed,       "ББ",  200),
        (SkillId.Traps,         "Лов", 120)
    };

    public static string BuildDescriptiveFileName(CharacterBuildState state, ComputedCharacter computed, string extension = ".png")
    {
        if (state == null)
            throw new ArgumentNullException(nameof(state));
        if (computed == null)
            throw new ArgumentNullException(nameof(computed));

        var parts = new List<string>(8);

        for (int i = 0; i < CombatSkillPrefixes.Length; i++)
        {
            var (skill, prefix, threshold) = CombatSkillPrefixes[i];
            if (computed.GetSkill(skill) >= threshold)
                parts.Add(prefix);
        }

        if (state.AppliedChipIds != null && state.AppliedChipIds.Count > 6)
            parts.Add("Чиповик");

        string? mutationLabel = state.SelectedMutation switch
        {
            MutationType.SuperMutant => "Мутант",
            MutationType.Ghoul => "Гуль",
            MutationType.Deathclaw => "Коготь",
            MutationType.RobotEyebot => "Р.Глаз",
            MutationType.RobotHandy => "Р.Хэнди",
            MutationType.RobotSentry => "Р.Страж",
            MutationType.RobotHumanoid => "Р.Штурмовик",
            _ => null
        };
        if (mutationLabel != null)
            parts.Add(mutationLabel);

        var cost = BuildCostCalculator.Calculate(state);
        string costPart = FormatAbbreviatedCost(cost);
        parts.Add(costPart);

        string baseName = string.Join("-", parts);
        baseName = SanitizeFileName(baseName);
        if (string.IsNullOrWhiteSpace(baseName))
            baseName = "character";

        if (!string.IsNullOrEmpty(extension) && !extension.StartsWith('.'))
            extension = "." + extension;

        return baseName + extension;
    }

    public static string FormatAbbreviatedCost(BuildCostBreakdown cost)
    {
        decimal millions = cost.TotalCost / 1_000_000m;
        // Note: Windows forbids ':' in filenames, so a space is used instead of ':' ("5 Лямов", "7.85 Лямов", "+100 Ж.Анклава").
        string milText = millions.ToString("0.###", CultureInfo.InvariantCulture);
        string result = $"{milText} Лямов";

        bool hasEnclaveTokens = cost.SpecialRequirements != null
            && cost.SpecialRequirements.Any(s => string.Equals(s, BuildCostCalculator.BrotherhoodEnclaveTokensNote, StringComparison.Ordinal));
        if (hasEnclaveTokens)
            result += "+100 Ж.Анклава";

        return result;
    }

    private static string SanitizeFileName(string raw)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = raw.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (Array.IndexOf(invalid, chars[i]) >= 0)
                chars[i] = ' ';
        }
        return new string(chars).Trim().TrimEnd('.');
    }
}
