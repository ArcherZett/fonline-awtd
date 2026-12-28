using FOCalcNext.App.Theming;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.App.Forms;

/// <summary>
/// Compact popup breakdown of build costs opened by clicking the "Стоимость:" label on the Progression tab.
/// Features collapsible "Импланты" and "Покупные бонусы" sections and a dedicated "Лут" section
/// for regular radio quest turn-in items.
/// </summary>
public sealed class CostDetailsForm : Form
{
    private readonly BuildSession _session;
    private readonly AppTheme _theme;
    private readonly Panel _listPanel = new();
    private readonly Panel _divider = new();
    private readonly Label _lblTotalTitle = new();
    private readonly Label _lblTotalValue = new();
    private readonly Label _lblSpecialNotes = new();
    private readonly Button _btnClose = new();
    private bool _implantsExpanded;
    private bool _purchasedExpanded;

    public CostDetailsForm(BuildSession session, AppTheme theme)
    {
        _session = session;
        _theme = theme;

        Text = "Стоимость билда — подробно";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(396, 480);
        Font = new Font("Segoe UI", 9f);

        _listPanel.Location = new Point(12, 12);
        _listPanel.Size = new Size(372, 360);
        _listPanel.BorderStyle = BorderStyle.None;
        _listPanel.AutoScroll = true;

        _divider.Location = new Point(12, 378);
        _divider.Size = new Size(372, 1);

        _lblTotalTitle.Text = "Итого:";
        _lblTotalTitle.Location = new Point(12, 386);
        _lblTotalTitle.Size = new Size(120, 26);
        _lblTotalTitle.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        _lblTotalTitle.TextAlign = ContentAlignment.MiddleLeft;

        _lblTotalValue.Location = new Point(136, 384);
        _lblTotalValue.Size = new Size(248, 30);
        _lblTotalValue.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
        _lblTotalValue.TextAlign = ContentAlignment.MiddleRight;

        _lblSpecialNotes.Location = new Point(12, 414);
        _lblSpecialNotes.Size = new Size(372, 18);
        _lblSpecialNotes.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        _lblSpecialNotes.TextAlign = ContentAlignment.MiddleRight;

        _btnClose.Text = "Закрыть";
        _btnClose.Location = new Point(284, 438);
        _btnClose.Size = new Size(100, 30);
        _btnClose.DialogResult = DialogResult.Cancel;

        Controls.AddRange(new Control[]
        {
            _listPanel, _divider, _lblTotalTitle, _lblTotalValue, _lblSpecialNotes, _btnClose
        });
        CancelButton = _btnClose;

        _theme.ApplyToForm(this);
        RefreshList();
    }

    private static string FormatPluralRu(int count, string one, string few, string many)
    {
        int abs = Math.Abs(count);
        int mod100 = abs % 100;
        if (mod100 is >= 11 and <= 14)
            return $"{count} {many}";
        return (abs % 10) switch
        {
            1 => $"{count} {one}",
            2 or 3 or 4 => $"{count} {few}",
            _ => $"{count} {many}"
        };
    }

    private void RefreshList()
    {
        var breakdown = BuildCostCalculator.Calculate(_session.Player);
        _divider.BackColor = _theme.BorderColor;
        _lblTotalValue.Text = BuildCostCalculator.FormatAmount(breakdown.TotalCost);
        _lblTotalValue.ForeColor = _theme.GetCostValueColor(breakdown.TotalCost);
        _lblTotalTitle.ForeColor = _theme.ForePrimary;
        _lblSpecialNotes.Text = string.Join("  |  ", breakdown.SpecialRequirements);
        _lblSpecialNotes.ForeColor = _theme.CostSpecialNoteFore;

        _listPanel.SuspendLayout();
        try
        {
            foreach (Control old in _listPanel.Controls)
                old.Dispose();
            _listPanel.Controls.Clear();

            bool hasAny = breakdown.Lines.Count > 0 || breakdown.RadioQuestLootLines.Count > 0;
            if (!hasAny)
            {
                _listPanel.Controls.Add(new Label
                {
                    Text = "Платных улучшений и лута пока нет.",
                    Location = new Point(0, 8),
                    Size = new Size(348, 24),
                    ForeColor = _theme.ForeSecondary,
                    Font = new Font("Segoe UI", 9.25f)
                });
                return;
            }

            int width = _listPanel.ClientSize.Width > 100 ? _listPanel.ClientSize.Width - 20 : 348;
            int y = 2;

            void AddCostRow(string labelText, long cost, int leftIndent, bool isSubRow)
            {
                int costColW = 94;
                var lblName = new Label
                {
                    Text = labelText,
                    Location = new Point(leftIndent, y),
                    Size = new Size(Math.Max(100, width - costColW - leftIndent - 4), isSubRow ? 19 : 21),
                    TextAlign = ContentAlignment.MiddleLeft,
                    ForeColor = isSubRow ? _theme.ForeSecondary : _theme.ForePrimary,
                    Font = new Font("Segoe UI", isSubRow ? 8.25f : 9f),
                    AutoEllipsis = true
                };
                var lblCost = new Label
                {
                    Text = $"+{BuildCostCalculator.FormatAmount(cost)}",
                    Location = new Point(Math.Max(120, width - costColW), y),
                    Size = new Size(costColW, isSubRow ? 19 : 21),
                    TextAlign = ContentAlignment.MiddleRight,
                    ForeColor = isSubRow ? _theme.ForeSecondary : _theme.ForePrimary,
                    Font = new Font("Segoe UI", isSubRow ? 8.25f : 9f, isSubRow ? FontStyle.Regular : FontStyle.Bold)
                };
                _listPanel.Controls.Add(lblName);
                _listPanel.Controls.Add(lblCost);
                y += isSubRow ? 19 : 23;
            }

            Button CreateToggleButton(bool expanded, EventHandler onClick)
            {
                var btn = new Button
                {
                    Text = expanded ? "−" : "+",
                    Location = new Point(0, y + 1),
                    Size = new Size(19, 19),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = _theme.ButtonBack,
                    ForeColor = _theme.ForePrimary,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Padding = Padding.Empty,
                    TabStop = false,
                    Cursor = Cursors.Hand
                };
                btn.FlatAppearance.BorderColor = _theme.ButtonBorder;
                btn.FlatAppearance.BorderSize = 1;
                btn.Click += onClick;
                return btn;
            }

            if (breakdown.ImplantLines.Count > 0)
            {
                _listPanel.Controls.Add(CreateToggleButton(_implantsExpanded, (_, _) =>
                {
                    _implantsExpanded = !_implantsExpanded;
                    RefreshList();
                }));

                AddCostRow(
                    FormatPluralRu(breakdown.ImplantLines.Count, "имплант", "импланта", "имплантов"),
                    breakdown.ImplantsTotalCost,
                    leftIndent: 24,
                    isSubRow: false);

                if (_implantsExpanded)
                {
                    foreach (var line in breakdown.ImplantLines)
                        AddCostRow(line.Label, line.Cost, leftIndent: 24, isSubRow: true);
                    y += 4;
                }
            }

            if (breakdown.PurchasedBonusLines.Count > 0)
            {
                _listPanel.Controls.Add(CreateToggleButton(_purchasedExpanded, (_, _) =>
                {
                    _purchasedExpanded = !_purchasedExpanded;
                    RefreshList();
                }));

                AddCostRow(
                    FormatPluralRu(breakdown.PurchasedBonusLines.Count, "покупной бонус", "покупных бонуса", "покупных бонусов"),
                    breakdown.PurchasedBonusesTotalCost,
                    leftIndent: 24,
                    isSubRow: false);

                if (_purchasedExpanded)
                {
                    foreach (var line in breakdown.PurchasedBonusLines)
                        AddCostRow(line.Label, line.Cost, leftIndent: 24, isSubRow: true);
                    y += 4;
                }
            }

            foreach (var line in breakdown.OtherLines)
                AddCostRow(line.Label, line.Cost, leftIndent: 0, isSubRow: false);

            if (breakdown.RadioQuestLootLines.Count > 0)
            {
                y += 6;
                _listPanel.Controls.Add(new Panel
                {
                    Location = new Point(0, y),
                    Size = new Size(width, 1),
                    BackColor = _theme.BorderColor
                });
                y += 6;

                _listPanel.Controls.Add(new Label
                {
                    Text = "Лут",
                    Location = new Point(0, y),
                    Size = new Size(width, 20),
                    Font = new Font("Segoe UI", 9.25f, FontStyle.Bold),
                    ForeColor = _theme.ForePrimary
                });
                y += 22;

                foreach (var lootText in breakdown.RadioQuestLootLines)
                {
                    var lblLoot = new Label
                    {
                        Text = $"• {lootText}",
                        Location = new Point(6, y),
                        Size = new Size(Math.Max(120, width - 6), 18),
                        AutoSize = false,
                        ForeColor = _theme.ForeSecondary,
                        Font = new Font("Segoe UI", 8.5f)
                    };
                    // Measure wrapped height cleanly so long item lists never clip
                    int measuredH = TextRenderer.MeasureText(
                        lblLoot.Text,
                        lblLoot.Font,
                        new Size(lblLoot.Width, int.MaxValue),
                        TextFormatFlags.WordBreak).Height + 3;
                    lblLoot.Height = Math.Max(18, measuredH);
                    _listPanel.Controls.Add(lblLoot);
                    y += lblLoot.Height + 2;
                }
            }
        }
        finally
        {
            _listPanel.ResumeLayout();
        }
    }
}
