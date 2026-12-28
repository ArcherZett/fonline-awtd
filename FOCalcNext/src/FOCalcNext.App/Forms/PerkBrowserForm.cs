using FOCalcNext.App.Theming;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;

namespace FOCalcNext.App.Forms;

/// <summary>
/// Full perk reference browser sized like MainForm (876x762).
/// Shows all 86 perks (marking disabled entries as [НЕАКТИВЕН]), dedicated Requirements / Adds
/// columns for Stats and Skills, compact conditions/description card, and a wide Parameters block
/// supporting red requirement values and red/blue slash rendering when both apply.
/// </summary>
public sealed class PerkBrowserForm : Form
{
    private sealed record PerkItem(int PerkId, string Name, bool Inactive, bool IsSeparator = false)
    {
        public override string ToString() => IsSeparator ? string.Empty : (Inactive ? $"{Name} [НЕАКТИВЕН]" : Name);
    }

    private sealed class DualColorValueBox : Control
    {
        public string LeftText { get; set; } = "0";
        public Color LeftColor { get; set; } = SystemColors.ControlText;
        public string SlashText { get; set; } = string.Empty;
        public Color SlashColor { get; set; } = SystemColors.GrayText;
        public string RightText { get; set; } = string.Empty;
        public Color RightColor { get; set; } = SystemColors.ControlText;
        public Color BorderColor { get; set; } = SystemColors.ActiveBorder;

        public DualColorValueBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.UserPaint,
                true);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using var bg = new SolidBrush(BackColor);
            e.Graphics.FillRectangle(bg, ClientRectangle);

            using var pen = new Pen(BorderColor, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(0, Width - 1), Math.Max(0, Height - 1));

            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            if (string.IsNullOrEmpty(RightText))
            {
                TextRenderer.DrawText(
                    e.Graphics,
                    LeftText,
                    Font,
                    ClientRectangle,
                    LeftColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                return;
            }

            Size leftSize = TextRenderer.MeasureText(e.Graphics, LeftText, Font, Size.Empty, flags);
            Size slashSize = TextRenderer.MeasureText(e.Graphics, SlashText, Font, Size.Empty, flags);
            Size rightSize = TextRenderer.MeasureText(e.Graphics, RightText, Font, Size.Empty, flags);

            int totalW = leftSize.Width + slashSize.Width + rightSize.Width;
            int startX = Math.Max(2, (Width - totalW) / 2);
            int y = Math.Max(0, (Height - leftSize.Height) / 2);

            TextRenderer.DrawText(e.Graphics, LeftText, Font, new Point(startX, y), LeftColor, flags);
            TextRenderer.DrawText(e.Graphics, SlashText, Font, new Point(startX + leftSize.Width, y), SlashColor, flags);
            TextRenderer.DrawText(e.Graphics, RightText, Font, new Point(startX + leftSize.Width + slashSize.Width, y), RightColor, flags);
        }
    }

    private static readonly (StatId Id, string Label)[] StatLabels =
    {
        (StatId.Strength,     "Сила"),
        (StatId.Perception,   "Восприятие"),
        (StatId.Endurance,    "Выносливость"),
        (StatId.Charisma,     "Обаяние"),
        (StatId.Intellect,    "Интеллект"),
        (StatId.Agility,      "Ловкость"),
        (StatId.Luck,         "Удача")
    };

    private static readonly (ParamId Id, string Label, bool IsPercent)[] ParamLabels =
    {
        (ParamId.MaxHp,               "Очки жизней",          false),
        (ParamId.ArmorClass,          "Класс брони",          false),
        (ParamId.ActionPoints,        "Очки действия",        false),
        (ParamId.CarryWeight,         "Максимальный груз",    false),
        (ParamId.MeleeDamage,         "Рукопашные поврежд.",  false),
        (ParamId.DamageResistance,    "Устойчивость к повр.", true),
        (ParamId.PoisonResistance,    "Устойчив. к Яду",      true),
        (ParamId.RadiationResistance, "Устойчив. к Радиации", true),
        (ParamId.Sequence,            "Порядок действий",     false),
        (ParamId.HealingRate,         "Уровень лечения",      false),
        (ParamId.CriticalChance,      "Шанс крита",           true),
        (ParamId.SightRange,          "Дальность обзора",     false),
        (ParamId.SkillPointsPerLevel, "Прирост скиллов",      false),
        (ParamId.HpPerLevel,          "Прирост ХП",           false),
        (ParamId.AntiCrit,            "Антикрит",             true)
    };

    private readonly AppTheme _theme;
    private readonly Color _bonusBlue;
    private readonly Font _skillRegularFont = new("Segoe UI", 8.75f, FontStyle.Regular);
    private readonly Font _skillBoldFont = new("Segoe UI", 8.75f, FontStyle.Bold);
    private readonly Font _inactiveTagFont = new("Segoe UI", 7.75f, FontStyle.Regular);

    private readonly ListBox _listPerks = new();

    private readonly Dictionary<StatId, TextBox> _statReqBoxes = new();
    private readonly Dictionary<StatId, TextBox> _statAddBoxes = new();

    private readonly Dictionary<SkillId, TextBox> _skillReqBoxes = new();
    private readonly Dictionary<SkillId, TextBox> _skillAddBoxes = new();

    private readonly Dictionary<ParamId, DualColorValueBox> _paramValueBoxes = new();

    private readonly Label _lblPerkTitle = new();
    private readonly Label _lblMetaLine = new();
    private readonly Label _lblKarma = new();
    private readonly Label _lblExclusive = new();
    private readonly RichTextBox _txtInfo = new();
    private readonly CheckBox _chkShowInactive = new();

    public PerkBrowserForm(AppTheme theme)
    {
        _theme = theme;
        _bonusBlue = theme.Mode == ThemeMode.Light
            ? Color.FromArgb(29, 78, 216)
            : Color.FromArgb(96, 165, 250);

        Text = "Справочник перков";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(876, 762);
        Font = new Font("Segoe UI", 9.25f);

        BuildLayout();
        _theme.ApplyToForm(this);
        foreach (var box in _paramValueBoxes.Values)
        {
            box.BackColor = _theme.InputBack;
            box.BorderColor = _theme.BorderColor;
        }
        PopulatePerks();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _skillRegularFont.Dispose();
            _skillBoldFont.Dispose();
            _inactiveTagFont.Dispose();
        }
        base.Dispose(disposing);
    }

    private void BuildLayout()
    {
        // Left block: all perks (width matches Progression tab "Характеристики" = 244px)
        _listPerks.Location = new Point(10, 10);
        _listPerks.Size = new Size(244, 742);
        _listPerks.IntegralHeight = false;
        _listPerks.DrawMode = DrawMode.OwnerDrawFixed;
        _listPerks.ItemHeight = 20;
        _listPerks.DrawItem += ListPerks_DrawItem;
        _listPerks.SelectedIndexChanged += (_, _) => UpdatePerkDisplay();

        // Top-middle block: Характеристики (centered labels, left "Требования", right "Добавляет")
        var grpStats = new GroupBox
        {
            Text = "Характеристики",
            Location = new Point(264, 10),
            Size = new Size(280, 240)
        };

        var lblStatReqHdr = new Label
        {
            Text = "Требования",
            Location = new Point(6, 20),
            Size = new Size(82, 18),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
        };
        var lblStatAddHdr = new Label
        {
            Text = "Добавляет",
            Location = new Point(192, 20),
            Size = new Size(82, 18),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
        };
        grpStats.Controls.AddRange(new Control[] { lblStatReqHdr, lblStatAddHdr });

        int sy = 42;
        foreach (var (id, labelText) in StatLabels)
        {
            var tbReq = new TextBox
            {
                Location = new Point(20, sy),
                Size = new Size(54, 22),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Text = "0"
            };
            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(82, sy + 1),
                Size = new Size(116, 20),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5f)
            };
            var tbAdd = new TextBox
            {
                Location = new Point(206, sy),
                Size = new Size(54, 22),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Text = "0"
            };
            _statReqBoxes[id] = tbReq;
            _statAddBoxes[id] = tbAdd;
            grpStats.Controls.AddRange(new Control[] { tbReq, lbl, tbAdd });
            sy += 27;
        }

        // Middle card under Stats: conditions + description + special effects
        var grpInfo = new GroupBox
        {
            Text = "Условия и описание",
            Location = new Point(264, 258),
            Size = new Size(280, 202)
        };
        _lblPerkTitle.Location = new Point(10, 20);
        _lblPerkTitle.Size = new Size(260, 20);
        _lblPerkTitle.Font = new Font("Segoe UI", 9.75f, FontStyle.Bold);
        _lblPerkTitle.AutoEllipsis = true;

        _lblMetaLine.Location = new Point(10, 42);
        _lblMetaLine.Size = new Size(260, 18);
        _lblMetaLine.Font = new Font("Segoe UI", 8.75f);

        _lblKarma.Location = new Point(10, 61);
        _lblKarma.Size = new Size(260, 18);
        _lblKarma.Font = new Font("Segoe UI", 8.75f);

        _lblExclusive.Location = new Point(10, 80);
        _lblExclusive.Size = new Size(260, 18);
        _lblExclusive.Font = new Font("Segoe UI", 8.5f);
        _lblExclusive.AutoEllipsis = true;

        _txtInfo.Location = new Point(10, 102);
        _txtInfo.Size = new Size(260, 90);
        _txtInfo.ReadOnly = true;
        _txtInfo.WordWrap = true;
        _txtInfo.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtInfo.DetectUrls = false;
        _txtInfo.Font = new Font("Segoe UI", 8.75f);

        grpInfo.Controls.AddRange(new Control[]
        {
            _lblPerkTitle, _lblMetaLine, _lblKarma, _lblExclusive, _txtInfo
        });

        // Top-right block: Навыки (two value columns: Требования / Добавляет в SP)
        var grpSkills = new GroupBox
        {
            Text = "Навыки (требования %, добавляет SP)",
            Location = new Point(554, 10),
            Size = new Size(312, 450)
        };

        var lblSkNameHdr = new Label
        {
            Text = "Навык",
            Location = new Point(8, 22),
            Size = new Size(138, 18),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
        };
        var lblSkReqHdr = new Label
        {
            Text = "Требования",
            Location = new Point(146, 22),
            Size = new Size(80, 18),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
        };
        var lblSkAddHdr = new Label
        {
            Text = "Добавляет",
            Location = new Point(228, 22),
            Size = new Size(76, 18),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
        };
        grpSkills.Controls.AddRange(new Control[] { lblSkNameHdr, lblSkReqHdr, lblSkAddHdr });

        int sky = 44;
        foreach (var sk in GameCatalog.Skills)
        {
            var lbl = new Label
            {
                Text = sk.Name,
                Location = new Point(8, sky),
                Size = new Size(140, 20),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9f),
                AutoEllipsis = true
            };
            var tbReq = new TextBox
            {
                Location = new Point(159, sky - 1),
                Size = new Size(54, 20),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = _skillRegularFont,
                Text = "0"
            };
            var tbAdd = new TextBox
            {
                Location = new Point(239, sky - 1),
                Size = new Size(54, 20),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = _skillRegularFont,
                Text = "0"
            };
            _skillReqBoxes[sk.Id] = tbReq;
            _skillAddBoxes[sk.Id] = tbAdd;
            grpSkills.Controls.AddRange(new Control[] { lbl, tbReq, tbAdd });
            sky += 22;
        }

        // Bottom wide block: Параметры (req in red, or red req / blue bonus if both present)
        var grpParams = new GroupBox
        {
            Text = "Параметры (за 1 ранг перка)",
            Location = new Point(264, 468),
            Size = new Size(602, 284)
        };

        int half = 8; // 8 params in left column, 7 in right column
        for (int i = 0; i < ParamLabels.Length; i++)
        {
            var (id, labelText, _) = ParamLabels[i];
            int col = i < half ? 0 : 1;
            int row = i < half ? i : i - half;
            int xBase = col == 0 ? 16 : 308;
            int py = 30 + row * 31;

            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(xBase, py + 2),
                Size = new Size(188, 22),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.75f)
            };
            var box = new DualColorValueBox
            {
                Location = new Point(xBase + 198, py),
                Size = new Size(82, 24),
                Font = new Font("Segoe UI", 9.75f, FontStyle.Bold)
            };
            _paramValueBoxes[id] = box;
            grpParams.Controls.AddRange(new Control[] { lbl, box });
        }

        _chkShowInactive.Text = "Устаревшие/отключенные перки";
        _chkShowInactive.Location = new Point(316, 30 + 7 * 31 + 2);
        _chkShowInactive.Size = new Size(274, 22);
        _chkShowInactive.Font = new Font("Segoe UI", 8.25f);
        _chkShowInactive.Checked = false;
        _chkShowInactive.CheckedChanged += (_, _) => PopulatePerks();
        grpParams.Controls.Add(_chkShowInactive);

        Controls.AddRange(new Control[]
        {
            _listPerks, grpStats, grpInfo, grpSkills, grpParams
        });
    }

    private static bool IsPerkInactive(PerkDefinition perk) =>
        perk.MaxRanks <= 0 || perk.IsNotWorking || perk.MinLevel > GameConstants.MaxLevel;

    private void PopulatePerks()
    {
        int? previousId = (_listPerks.SelectedItem as PerkItem)?.PerkId;
        if (previousId == -1)
            previousId = null;

        var ordered = PerkCatalog.All.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var activePerks = ordered.Where(p => !IsPerkInactive(p)).ToList();
        var inactivePerks = ordered.Where(IsPerkInactive).ToList();

        _listPerks.BeginUpdate();
        _listPerks.Items.Clear();

        foreach (var perk in activePerks)
            _listPerks.Items.Add(new PerkItem(perk.Id, perk.Name, Inactive: false));

        if (_chkShowInactive.Checked && inactivePerks.Count > 0)
        {
            _listPerks.Items.Add(new PerkItem(-1, string.Empty, Inactive: false, IsSeparator: true));
            foreach (var perk in inactivePerks)
                _listPerks.Items.Add(new PerkItem(perk.Id, perk.Name, Inactive: true));
        }
        _listPerks.EndUpdate();

        if (_listPerks.Items.Count == 0)
            return;

        int selectIndex = 0;
        if (previousId.HasValue)
        {
            for (int i = 0; i < _listPerks.Items.Count; i++)
            {
                var item = (PerkItem)_listPerks.Items[i];
                if (!item.IsSeparator && item.PerkId == previousId.Value)
                {
                    selectIndex = i;
                    break;
                }
            }
        }
        if (((PerkItem)_listPerks.Items[selectIndex]).IsSeparator && _listPerks.Items.Count > selectIndex + 1)
            selectIndex++;

        _listPerks.SelectedIndex = selectIndex;
        UpdatePerkDisplay();
    }

    private void ListPerks_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listPerks.Items.Count)
            return;

        var item = (PerkItem)_listPerks.Items[e.Index];
        if (item.IsSeparator)
        {
            using var bgSep = new SolidBrush(_listPerks.BackColor);
            e.Graphics.FillRectangle(bgSep, e.Bounds);
            int midY = e.Bounds.Top + e.Bounds.Height / 2;
            using var pen = new Pen(_theme.BorderColor, 1f);
            e.Graphics.DrawLine(pen, e.Bounds.Left + 6, midY, e.Bounds.Right - 6, midY);
            return;
        }

        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        Color back = isSelected ? _theme.SelectionBack : _listPerks.BackColor;
        Color nameFore = isSelected
            ? _theme.SelectionFore
            : (item.Inactive ? _theme.ForeDisabled : _theme.ForePrimary);

        using (var bg = new SolidBrush(back))
            e.Graphics.FillRectangle(bg, e.Bounds);

        if (item.Inactive)
        {
            const string tagText = "[НЕАКТИВЕН]";
            int tagW = TextRenderer.MeasureText(
                e.Graphics, tagText, _inactiveTagFont, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 4;
            var nameRect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Width - tagW - 10), e.Bounds.Height);
            var tagRect = new Rectangle(e.Bounds.Right - tagW - 4, e.Bounds.Y, tagW, e.Bounds.Height);

            TextRenderer.DrawText(
                e.Graphics,
                item.Name,
                e.Font ?? Font,
                nameRect,
                nameFore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(
                e.Graphics,
                tagText,
                _inactiveTagFont,
                tagRect,
                isSelected ? _theme.SelectionFore : _theme.DangerText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
        else
        {
            var rect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 8), e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                item.Name,
                e.Font ?? Font,
                rect,
                nameFore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    private void UpdatePerkDisplay()
    {
        if (_listPerks.SelectedItem is not PerkItem item || item.IsSeparator)
            return;

        var perk = PerkCatalog.GetById(item.PerkId);
        bool inactive = IsPerkInactive(perk);

        _lblPerkTitle.Text = inactive ? $"{perk.Name} [НЕАКТИВЕН]" : perk.Name;
        _lblPerkTitle.ForeColor = inactive ? _theme.DangerText : _theme.ForePrimary;

        _lblMetaLine.Text = perk.MaxRanks > 0
            ? $"Уровень: {perk.MinLevel}  |  Макс. рангов: {perk.MaxRanks}  |  ID: {perk.Id}"
            : $"Уровень: {perk.MinLevel}  |  Недоступен  |  ID: {perk.Id}";
        _lblMetaLine.ForeColor = !inactive ? _theme.ForePrimary : _theme.DangerText;

        _lblKarma.Text = perk.RequiredKarma > 0 ? $"Карма: +{perk.RequiredKarma}" : "Карма: не требуется";
        _lblKarma.ForeColor = perk.RequiredKarma > 0 ? _theme.WarningText : _theme.ForeSecondary;

        if (perk.MutuallyExclusivePerkIds.Length > 0)
        {
            string exclNames = string.Join(", ", perk.MutuallyExclusivePerkIds.Select(id => PerkCatalog.GetById(id).Name));
            _lblExclusive.Text = $"Исключает: {exclNames}";
            _lblExclusive.ForeColor = _theme.WarningText;
        }
        else
        {
            _lblExclusive.Text = "Взаимоисключения: нет";
            _lblExclusive.ForeColor = _theme.ForeSecondary;
        }

        // Stats
        foreach (var (id, _) in StatLabels)
        {
            int idx = (int)id;
            int req = perk.RequiredStats[idx];
            int add = perk.StatBonuses[idx];

            var reqBox = _statReqBoxes[id];
            reqBox.Text = req.ToString();
            reqBox.ForeColor = req > 0 ? _theme.DangerText : _theme.ForeSecondary;

            var addBox = _statAddBoxes[id];
            addBox.Text = add > 0 ? $"+{add}" : add.ToString();
            addBox.ForeColor = add != 0 ? _theme.StatBoostedFore : _theme.ForeSecondary;
        }

        // Skills
        foreach (var sk in GameCatalog.Skills)
        {
            int idx = (int)sk.Id;
            int req = perk.RequiredSkills[idx];
            int add = perk.SkillPointBonuses[idx];

            var reqBox = _skillReqBoxes[sk.Id];
            reqBox.Text = req > 0 ? $"{req}%" : "0";
            reqBox.ForeColor = req > 0 ? _theme.DangerText : _theme.ForeSecondary;
            reqBox.Font = req > 0 ? _skillBoldFont : _skillRegularFont;

            var addBox = _skillAddBoxes[sk.Id];
            addBox.Text = add > 0 ? $"+{add}" : add.ToString();
            addBox.ForeColor = add != 0 ? _theme.SuccessText : _theme.ForeSecondary;
            addBox.Font = add != 0 ? _skillBoldFont : _skillRegularFont;
        }

        // Params: requirement in red, bonus in green/red, or red req / blue bonus when both exist
        foreach (var (id, _, isPct) in ParamLabels)
        {
            int idx = (int)id;
            int req = idx < perk.RequiredParams.Length ? perk.RequiredParams[idx] : 0;
            int add = idx < perk.ParamBonuses.Length ? perk.ParamBonuses[idx] : 0;
            var box = _paramValueBoxes[id];
            box.BackColor = _theme.InputBack;
            box.BorderColor = _theme.BorderColor;

            string fmtReq = isPct ? $"{req}%" : $"{req}";
            string sign = add > 0 ? "+" : "";
            string fmtAdd = isPct ? $"{sign}{add}%" : $"{sign}{add}";

            if (req > 0 && add != 0)
            {
                box.LeftText = fmtReq;
                box.LeftColor = _theme.DangerText;
                box.SlashText = " / ";
                box.SlashColor = _theme.ForeSecondary;
                box.RightText = fmtAdd;
                box.RightColor = _bonusBlue;
            }
            else if (req > 0)
            {
                box.LeftText = fmtReq;
                box.LeftColor = _theme.DangerText;
                box.SlashText = string.Empty;
                box.RightText = string.Empty;
            }
            else if (add != 0)
            {
                box.LeftText = fmtAdd;
                box.LeftColor = add > 0 ? _theme.SuccessText : _theme.DangerText;
                box.SlashText = string.Empty;
                box.RightText = string.Empty;
            }
            else
            {
                box.LeftText = "0";
                box.LeftColor = _theme.ForeSecondary;
                box.SlashText = string.Empty;
                box.RightText = string.Empty;
            }
            box.Invalidate();
        }

        // Compact description & special flags inside grpInfo
        _txtInfo.Clear();
        using var reg = new Font(_txtInfo.Font, FontStyle.Regular);
        using var bold = new Font(_txtInfo.Font, FontStyle.Bold);

        _txtInfo.SelectionFont = reg;
        _txtInfo.SelectionColor = _theme.ForePrimary;
        _txtInfo.AppendText(perk.Description);

        if (!string.IsNullOrWhiteSpace(perk.WarningNote))
        {
            Color darkOrange = _theme.Mode == ThemeMode.DarkGray
                ? Color.FromArgb(234, 118, 28)
                : Color.FromArgb(194, 65, 12);
            _txtInfo.SelectionFont = bold;
            _txtInfo.SelectionColor = darkOrange;
            _txtInfo.AppendText($"\n\n{perk.WarningNote}");
        }

        var flags = new List<string>();
        if (perk.IsHereAndNow) flags.Add("Мгновенный +1 уровень");
        if (perk.IsExtraTag) flags.Add("Дополнительный тег навыка");
        if (perk.IsBookworm) flags.Add("Лимит книг: 15 вместо 10");
        if (perk.Id == GameConstants.PerkIdToughness) flags.Add("-5 / -10 / -15 критролла по персонажу");
        if (perk.Id == GameConstants.PerkIdSniper) flags.Add("+5 критролла при прицельной атаке");

        if (flags.Count > 0)
        {
            _txtInfo.SelectionFont = bold;
            _txtInfo.SelectionColor = _theme.WarningText;
            _txtInfo.AppendText("\n\nДоп. эффекты:");
            foreach (var f in flags)
            {
                _txtInfo.SelectionFont = reg;
                _txtInfo.SelectionColor = _theme.ForePrimary;
                _txtInfo.AppendText($"\n• {f}");
            }
        }

        _txtInfo.SelectionStart = 0;
        _txtInfo.ScrollToCaret();
    }
}
