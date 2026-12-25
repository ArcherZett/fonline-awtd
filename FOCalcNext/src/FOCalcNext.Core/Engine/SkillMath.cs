using FOCalcNext.Core.Domain;

namespace FOCalcNext.Core.Engine;

/// <summary>
/// Single source of truth for skill point progression, step costs, perk skill bonuses, and book gains.
/// Preserves the exact AWTD ComputeSkillPoints / ComputeSkillPercent curve and unifies the cap at 300.
/// </summary>
public static class SkillMath
{
    public static int ComputeSkillPoints(int skillPercent)
    {
        if (skillPercent <= 100)
            return skillPercent;
        if (skillPercent <= 125)
            return 2 * (skillPercent - 100) + 100;
        if (skillPercent <= 150)
            return 3 * (skillPercent - 125) + 150;
        if (skillPercent <= 175)
            return 4 * (skillPercent - 150) + 225;
        if (skillPercent <= 200)
            return 5 * (skillPercent - 175) + 325;
        return 6 * (skillPercent - 200) + 450;
    }

    public static int ComputeSkillPercent(int points)
    {
        int result;
        if (points > 450)
            result = (points - 450) / 6 + 200;
        else if (points > 325)
            result = (points - 325) / 5 + 175;
        else if (points > 225)
            result = (points - 225) / 4 + 150;
        else if (points > 150)
            result = (points - 150) / 3 + 125;
        else if (points > 100)
            result = (points - 100) / 2 + 100;
        else
            result = points;

        return Math.Min(result, GameConstants.MaxSkillValue);
    }

    /// <summary>
    /// Exact AWTD / FOnline per-click skill point cost bracket based on the starting skill value
    /// (matches Chosen.ChangeSkillsValue in FoCalc/FoCalc/FOnlineCalc/Objects/Chosen.cs):
    /// <=100 -> 1, <=125 -> 2, <=150 -> 3, <=175 -> 4, <=200 -> 5, >200 -> 6.
    /// </summary>
    public static int GetBracketClickCost(int currentValue)
    {
        if (currentValue <= 100) return 1;
        if (currentValue <= 125) return 2;
        if (currentValue <= 150) return 3;
        if (currentValue <= 175) return 4;
        if (currentValue <= 200) return 5;
        return 6;
    }

    /// <summary>
    /// Cost of raising an untagged skill from currentValue to currentValue + 1
    /// using the exact AWTD ChangeSkillsValue bracket rule.
    /// </summary>
    public static int ComputeUntaggedStepCost(int currentValue)
    {
        return GetBracketClickCost(currentValue);
    }

    /// <summary>
    /// Returns the game-enforced manual skill cap for hard-capped skills, or null if uncapped (uses 300).
    /// </summary>
    public static int? GetHardCap(SkillId skillId) => skillId switch
    {
        SkillId.Gambling => 200,
        SkillId.Barter => 125,
        SkillId.Outdoorsman => 115,
        _ => null
    };

    /// <summary>
    /// Returns the soft optimal threshold and full-red threshold for skills with color-gradient warnings.
    /// </summary>
    public static (int Optimum, int FullRed)? GetSoftCapRange(SkillId skillId) => skillId switch
    {
        SkillId.Science => (200, 210),
        SkillId.Speech => (110, 111),
        SkillId.Doctor => (230, 300),
        SkillId.Repair => (150, 180),
        _ => null
    };

    /// <summary>
    /// Computes the resulting skill value and exact skill-point cost for a single manual raise click.
    /// Matches AWTD (FoCalc) Chosen.ChangeSkillsValue:
    /// - Tagged skills gain +2% per click (capped at maxSkillCap / 300) for the current bracket's click cost.
    ///   Fixes the 200% vs 198% First Aid discrepancy on threshold-crossing tagged clicks (150, 174, 200).
    /// - Capped tagged step (e.g. 299->300 or 124->125, gain of +1% instead of +2%) charges half cost.
    /// </summary>
    public static (int NewValue, int Cost) ComputeManualRaise(int currentValue, bool isTagged, int maxSkillCap = GameConstants.MaxSkillValue)
    {
        int cap = Math.Min(maxSkillCap, GameConstants.MaxSkillValue);
        if (currentValue >= cap)
            return (cap, 0);

        int maxDelta = isTagged ? 2 : 1;
        int targetValue = Math.Min(cap, currentValue + maxDelta);
        int gained = targetValue - currentValue;
        int bracketCost = GetBracketClickCost(currentValue);
        int cost = (isTagged && gained == 1) ? (bracketCost + 1) / 2 : bracketCost;
        return (targetValue, cost);
    }

    public static int ComputeSkillAfterPerkPoints(int currentValue, int perkSkillPoints, bool isTagged)
    {
        if (perkSkillPoints == 0)
            return Math.Min(currentValue, GameConstants.MaxSkillValue);

        int basePoints = ComputeSkillPoints(currentValue);
        int effectiveBonus = perkSkillPoints * (isTagged ? 2 : 1);
        return Math.Clamp(ComputeSkillPercent(basePoints + effectiveBonus), GameConstants.MinSkillValue, GameConstants.MaxSkillValue);
    }

    /// <summary>
    /// Returns the actual percentage gain for reading a single book at currentValue.
    /// Preserves the exact AWTD tier table from Chosen.ReadBook(), unified to cap at MaxSkillValue=300.
    /// Returns 0 if already at cap (so TotalBooksRead is never incremented for a no-op read).
    /// </summary>
    public static int ComputeBookGain(int currentValue, bool isTagged)
    {
        if (currentValue >= GameConstants.MaxSkillValue || currentValue < -50)
            return 0;

        int tierPoints = 0;
        if (isTagged)
        {
            if (currentValue <= 90) tierPoints = 6;
            else if (currentValue <= 94) tierPoints = 5;
            else if (currentValue <= 98) tierPoints = 4;
            else if (currentValue <= 121) tierPoints = 3;
            else if (currentValue <= 148) tierPoints = 2;
            else if (currentValue <= 299) tierPoints = 1;
            tierPoints *= 2;
        }
        else
        {
            if (currentValue <= 95) tierPoints = 6;
            else if (currentValue <= 97) tierPoints = 5;
            else if (currentValue <= 99) tierPoints = 4;
            else if (currentValue <= 123) tierPoints = 3;
            else if (currentValue <= 149) tierPoints = 2;
            else if (currentValue <= 299) tierPoints = 1;
        }

        if (tierPoints <= 0)
            return 0;

        return Math.Min(tierPoints, GameConstants.MaxSkillValue - currentValue);
    }
}
