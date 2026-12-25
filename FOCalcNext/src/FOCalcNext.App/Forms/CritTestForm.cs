using System.Globalization;
using FOCalcNext.App.Theming;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.App.Forms;

/// <summary>
/// Modal calculator testing final critical hit chance against typical target anti-crit values
/// using the exact str_142 rules from FOLauncher/strings.xml.
/// All output rows are non-selectable Label controls.
/// </summary>
public sealed class CritTestForm : Form
{
    private readonly record struct TargetScenario(string Title, int AntiCrit, bool EyesOnly);

    private static readonly TargetScenario[] Scenarios =
    {
        new("Антикрит цели 12 (пижама)", 12, EyesOnly: false),
        new("Антикрит цели 40 (ББмк2)", 40, EyesOnly: false),
        new("Антикрит цели 60 (Силовухи)", 60, EyesOnly: false),
        new("Антикрит цели 85 (Вообще топ)", 85, EyesOnly: true)
    };

    private sealed record RowRefs(int AntiCrit, int PerkBonus, Label LblEffective, Label LblChance);

    private readonly BuildSession _session;
    private readonly AppTheme _theme;
    private readonly CheckBox _chkSniperWeapon = new();
    private readonly Button _btnClose = new();
    private readonly List<RowRefs> _rows = new();
    private readonly bool _forbidsCrits;
    private readonly bool _hasSniperOrSlayer;
    private readonly int _baseCritChance;

    public CritTestForm(BuildSession session, AppTheme theme)
    {
        _session = session;
        _theme = theme;

        var computed = _session.Computed;
        _baseCritChance = computed.GetParam(ParamId.CriticalChance);
        _forbidsCrits = computed.ForbidsCriticalHits;
        bool hasSniper = _session.Player.HasPerk(GameConstants.PerkIdSniper);
        bool hasSlayer = _session.Player.HasPerk(GameConstants.PerkIdSlayer);
        _hasSniperOrSlayer = hasSniper || hasSlayer;

        Text = "Тест шанса крита";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9.25f);

        int y = 12;

        var lblBase = new Label
        {
            Text = $"Базовый шанс крита персонажа: {_baseCritChance}%",
            Location = new Point(14, y),
            Size = new Size(404, 20),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        Controls.Add(lblBase);
        y += 22;

        string perkText = (hasSniper, hasSlayer) switch
        {
            (true, true) => "Перки: Снайпер и Дробила (+45% глаза / +30% части тела)",
            (true, false) => "Перк: Снайпер (+45% глаза / +30% части тела)",
            (false, true) => "Перк: Дробила (+45% глаза / +30% части тела)",
            _ => "Перки Снайпер / Дробила: не взяты (+0%)"
        };
        var lblPerks = new Label
        {
            Text = perkText,
            Location = new Point(14, y),
            Size = new Size(404, 20),
            Tag = _hasSniperOrSlayer ? "success" : "muted"
        };
        Controls.Add(lblPerks);
        y += 22;

        if (_forbidsCrits)
        {
            var lblForbid = new Label
            {
                Text = "Внимание: выбранный трейт запрещает критические удары (всегда 0%).",
                Location = new Point(14, y),
                Size = new Size(404, 20),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Tag = "danger"
            };
            Controls.Add(lblForbid);
            y += 22;
        }

        _chkSniperWeapon.Text = "Оружие с перком \"Снайперское\" (+10%)";
        _chkSniperWeapon.Location = new Point(14, y + 4);
        _chkSniperWeapon.Size = new Size(404, 24);
        _chkSniperWeapon.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        _chkSniperWeapon.CheckedChanged += (_, _) => Recalculate();
        Controls.Add(_chkSniperWeapon);
        y += 34;

        // Column header
        var lblHdrZone = new Label
        {
            Text = "Тип атаки",
            Location = new Point(22, y),
            Size = new Size(168, 18),
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Tag = "muted"
        };
        var lblHdrEff = new Label
        {
            Text = "Крит атакующего",
            Location = new Point(194, y),
            Size = new Size(112, 18),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Tag = "muted"
        };
        var lblHdrRes = new Label
        {
            Text = "Итоговый шанс",
            Location = new Point(310, y),
            Size = new Size(98, 18),
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Tag = "muted"
        };
        Controls.AddRange(new Control[] { lblHdrZone, lblHdrEff, lblHdrRes });
        y += 20;

        foreach (var scenario in Scenarios)
        {
            int rowCount = scenario.EyesOnly ? 1 : 3;
            int groupHeight = 26 + rowCount * 22;
            var grp = new GroupBox
            {
                Text = scenario.Title,
                Location = new Point(12, y),
                Size = new Size(408, groupHeight),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            int ry = 20;
            void AddRow(string zoneName, int perkBonus)
            {
                var lblZone = new Label
                {
                    Text = zoneName,
                    Location = new Point(10, ry),
                    Size = new Size(172, 20),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = new Font("Segoe UI", 9.25f)
                };
                var lblEff = new Label
                {
                    Text = "",
                    Location = new Point(182, ry),
                    Size = new Size(112, 20),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9.25f),
                    Tag = "muted"
                };
                var lblChance = new Label
                {
                    Text = "",
                    Location = new Point(298, ry),
                    Size = new Size(98, 20),
                    TextAlign = ContentAlignment.MiddleRight,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
                };
                grp.Controls.AddRange(new Control[] { lblZone, lblEff, lblChance });
                _rows.Add(new RowRefs(scenario.AntiCrit, perkBonus, lblEff, lblChance));
                ry += 22;
            }

            AddRow("Глаза", _hasSniperOrSlayer ? 45 : 0);
            if (!scenario.EyesOnly)
            {
                AddRow("По частям тела", _hasSniperOrSlayer ? 30 : 0);
                AddRow("Неприцельный", 0);
            }

            Controls.Add(grp);
            y += groupHeight + 8;
        }

        _btnClose.Text = "Закрыть";
        _btnClose.Location = new Point(12, y + 2);
        _btnClose.Size = new Size(408, 32);
        _btnClose.DialogResult = DialogResult.Cancel;
        Controls.Add(_btnClose);
        CancelButton = _btnClose;

        ClientSize = new Size(432, y + 46);
        _theme.ApplyToForm(this);
        Recalculate();
    }

    /// <summary>
    /// Exact str_142 formula:
    /// - If attackerCrit &gt; 100: effAnti = max(0, targetAntiCrit - (attackerCrit - 100)); chance = 100 - effAnti.
    /// - Else: chance = attackerCrit * (100 - targetAntiCrit) / 100.
    /// </summary>
    public static double ComputeFinalCritChance(int attackerCrit, int targetAntiCrit)
    {
        if (attackerCrit <= 0)
            return 0.0;

        if (attackerCrit > 100)
        {
            int effectiveAntiCrit = Math.Max(0, targetAntiCrit - (attackerCrit - 100));
            return Math.Clamp(100 - effectiveAntiCrit, 0, 100);
        }

        return Math.Clamp(attackerCrit * Math.Max(0, 100 - targetAntiCrit) / 100.0, 0.0, 100.0);
    }

    private static string FormatPercent(double value)
    {
        double rounded = Math.Round(value, 1);
        if (Math.Abs(rounded - Math.Round(rounded)) < 0.05)
            return $"{(int)Math.Round(rounded)}%";
        return rounded.ToString("0.0", CultureInfo.InvariantCulture) + "%";
    }

    private void Recalculate()
    {
        int weaponBonus = _chkSniperWeapon.Checked ? 10 : 0;

        foreach (var row in _rows)
        {
            if (_forbidsCrits)
            {
                row.LblEffective.Text = "0% (запрет)";
                row.LblChance.Text = "0%";
                row.LblChance.ForeColor = _theme.DangerText;
                continue;
            }

            int attackerCrit = Math.Max(0, _baseCritChance + row.PerkBonus + weaponBonus);
            double finalChance = ComputeFinalCritChance(attackerCrit, row.AntiCrit);

            row.LblEffective.Text = $"{attackerCrit}%";
            row.LblChance.Text = FormatPercent(finalChance);
            row.LblChance.ForeColor = finalChance >= 99.95
                ? _theme.SuccessText
                : (finalChance <= 0.05 ? _theme.DangerText : _theme.ForePrimary);
        }
    }
}
