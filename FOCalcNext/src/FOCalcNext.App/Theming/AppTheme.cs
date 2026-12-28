using FOCalcNext.Core.Domain;

namespace FOCalcNext.App.Theming;

public sealed class AppTheme
{
    public ThemeMode Mode { get; init; }
    public string DisplayName { get; init; } = "";
    public Color WindowBack { get; init; }
    public Color PanelBack { get; init; }
    public Color SurfaceBack { get; init; }
    public Color InputBack { get; init; }
    public Color MenuBack { get; init; }
    public Color ButtonBack { get; init; }
    public Color ButtonHoverBack { get; init; }
    public Color ButtonBorder { get; init; }
    public Color ForePrimary { get; init; }
    public Color ForeSecondary { get; init; }
    public Color ForeDisabled { get; init; }
    public Color Accent { get; init; }
    public Color AccentText { get; init; }
    public Color DangerText { get; init; }
    public Color WarningText { get; init; }
    public Color SuccessText { get; init; }
    public Color GridLine { get; init; }
    public Color GridHeaderBack { get; init; }
    public Color GridHeaderFore { get; init; }
    public Color BorderColor { get; init; }
    public Color SelectionBack { get; init; }
    public Color SelectionFore { get; init; }
    public Color AppliedItemBack { get; init; }
    public Color AppliedItemFore { get; init; }
    public Color ParamNegOrange { get; init; }    // -1: orange
    public Color ParamNegBrightRed { get; init; } // -2: bright red, -3: bold bright red
    public Color ParamPosLightBlue { get; init; } // +1: light blue
    public Color ParamPosGreen { get; init; }     // +2: green, +3: bold green
    public Color TaggedSkillFore { get; init; }   // bold black (light) / bold bright white (dark)
    public Color UntaggedSkillFore { get; init; } // normal readable color for untagged skills
    public Color StatBoostedFore { get; init; }   // deep blue-green (light) / bright teal (dark)
    public Color DrugModifiedFore { get; init; }  // bright lilac (overrides all other colors, cannot be disabled)
    public Color CostLinkFore { get; init; }      // clickable "Стоимость:" link color
    public Color CostSpecialNoteFore { get; init; } // slightly lighter note color in dark mode ("100 жетонов Анклава")

    public static readonly AppTheme Light = new()
    {
        Mode = ThemeMode.Light,
        DisplayName = "Светлая",
        WindowBack = SystemColors.Control,
        PanelBack = Color.FromArgb(245, 246, 248),
        SurfaceBack = Color.White,
        InputBack = Color.White,
        MenuBack = Color.FromArgb(240, 241, 243),
        ButtonBack = Color.FromArgb(232, 234, 238),
        ButtonHoverBack = Color.FromArgb(218, 222, 228),
        ButtonBorder = Color.FromArgb(180, 184, 192),
        ForePrimary = Color.FromArgb(24, 24, 27),
        ForeSecondary = Color.FromArgb(82, 82, 91),
        ForeDisabled = Color.FromArgb(148, 152, 160),
        Accent = Color.FromArgb(37, 99, 235),
        AccentText = Color.White,
        DangerText = Color.FromArgb(185, 28, 28),
        WarningText = Color.FromArgb(180, 83, 9),
        SuccessText = Color.FromArgb(21, 128, 61),
        GridLine = Color.FromArgb(212, 212, 216),
        GridHeaderBack = Color.FromArgb(228, 230, 235),
        GridHeaderFore = Color.FromArgb(24, 24, 27),
        BorderColor = Color.FromArgb(196, 200, 206),
        SelectionBack = Color.FromArgb(37, 99, 235),
        SelectionFore = Color.White,
        AppliedItemBack = Color.FromArgb(22, 163, 74),
        AppliedItemFore = Color.White,
        ParamNegOrange = Color.FromArgb(217, 100, 12),    // orange
        ParamNegBrightRed = Color.FromArgb(220, 38, 38),  // bright red
        ParamPosLightBlue = Color.FromArgb(2, 132, 199),  // light blue
        ParamPosGreen = Color.FromArgb(21, 128, 61),      // green
        TaggedSkillFore = Color.Black,                    // bold black
        UntaggedSkillFore = Color.FromArgb(52, 56, 64),
        StatBoostedFore = Color.FromArgb(15, 118, 110),   // deep blue-green teal
        DrugModifiedFore = Color.FromArgb(162, 28, 175),  // bright lilac (readable on light)
        CostLinkFore = Color.FromArgb(29, 78, 216),       // rich blue link on light
        CostSpecialNoteFore = Color.FromArgb(180, 83, 9)  // warning amber on light
    };

    /// <summary>
    /// Rich dark-grey theme (насыщенно-серая тёмная тема) with high text contrast.
    /// </summary>
    public static readonly AppTheme DarkGray = new()
    {
        Mode = ThemeMode.DarkGray,
        DisplayName = "Тёмная",
        WindowBack = Color.FromArgb(34, 36, 40),
        PanelBack = Color.FromArgb(42, 45, 50),
        SurfaceBack = Color.FromArgb(49, 53, 59),
        InputBack = Color.FromArgb(28, 30, 34),
        MenuBack = Color.FromArgb(38, 40, 45),
        ButtonBack = Color.FromArgb(62, 66, 74),
        ButtonHoverBack = Color.FromArgb(78, 83, 93),
        ButtonBorder = Color.FromArgb(95, 100, 110),
        ForePrimary = Color.FromArgb(236, 238, 242),
        ForeSecondary = Color.FromArgb(180, 185, 194),
        ForeDisabled = Color.FromArgb(120, 125, 134),
        Accent = Color.FromArgb(76, 134, 214),
        AccentText = Color.White,
        DangerText = Color.FromArgb(248, 113, 113),
        WarningText = Color.FromArgb(251, 191, 36),
        SuccessText = Color.FromArgb(74, 222, 128),
        GridLine = Color.FromArgb(72, 76, 84),
        GridHeaderBack = Color.FromArgb(56, 60, 67),
        GridHeaderFore = Color.FromArgb(236, 238, 242),
        BorderColor = Color.FromArgb(78, 82, 92),
        SelectionBack = Color.FromArgb(76, 134, 214),
        SelectionFore = Color.White,
        AppliedItemBack = Color.FromArgb(46, 125, 76),
        AppliedItemFore = Color.White,
        ParamNegOrange = Color.FromArgb(245, 148, 52),    // orange (readable on dark)
        ParamNegBrightRed = Color.FromArgb(255, 86, 86),  // bright red
        ParamPosLightBlue = Color.FromArgb(96, 196, 255), // light blue
        ParamPosGreen = Color.FromArgb(74, 222, 128),     // green
        TaggedSkillFore = Color.White,                    // bold brighter white
        UntaggedSkillFore = Color.FromArgb(198, 204, 214),
        StatBoostedFore = Color.FromArgb(45, 212, 191),   // bright teal
        DrugModifiedFore = Color.FromArgb(232, 121, 249), // bright lilac (vibrant on dark)
        CostLinkFore = Color.FromArgb(125, 200, 255),     // soft sky-blue link on dark
        CostSpecialNoteFore = Color.FromArgb(253, 224, 110) // slightly lighter warm yellow on dark
    };

    public (Color ForeColor, bool IsBold) GetParamModifierStyle(int colorStage) => colorStage switch
    {
        <= -3 => (ParamNegBrightRed, true),  // bold bright red
        -2 => (ParamNegBrightRed, false),    // bright red
        -1 => (ParamNegOrange, false),       // orange
        1 => (ParamPosLightBlue, false),     // light blue
        2 => (ParamPosGreen, false),         // green
        >= 3 => (ParamPosGreen, true),       // bold green
        _ => (ForePrimary, false)            // normal
    };

    public static Color BlendColor(Color from, Color to, double t)
    {
        double clamped = Math.Clamp(t, 0.0, 1.0);
        int r = (int)Math.Round(from.R + (to.R - from.R) * clamped);
        int g = (int)Math.Round(from.G + (to.G - from.G) * clamped);
        int b = (int)Math.Round(from.B + (to.B - from.B) * clamped);
        return Color.FromArgb(from.A, Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
    }

    public Color GetCostValueColor(long totalCost)
    {
        const long startCost = 2_500_000;
        const long maxCost = 12_000_000;
        if (totalCost <= startCost)
            return ForePrimary;

        double t = Math.Clamp((totalCost - startCost) / (double)(maxCost - startCost), 0.0, 1.0);
        Color target = Mode == ThemeMode.DarkGray
            ? Color.FromArgb(96, 196, 255)  // bright light-blue on dark theme
            : Color.FromArgb(29, 78, 216);  // crisp blue on light theme
        return BlendColor(ForePrimary, target, t);
    }

    public Color GetSkillCapColor(SkillId skillId, int value, Color normalColor, bool isRobot = false)
    {
        Color darkOrange = Mode == ThemeMode.DarkGray
            ? Color.FromArgb(234, 118, 28)
            : Color.FromArgb(194, 65, 12);
        Color warmYellow = Mode == ThemeMode.DarkGray
            ? Color.FromArgb(245, 190, 42)
            : Color.FromArgb(198, 128, 12);

        if (isRobot)
        {
            if (skillId is SkillId.FirstAid or SkillId.Doctor)
                return BlendColor(normalColor, darkOrange, 0.62);

            if (skillId is SkillId.Repair or SkillId.Science)
            {
                Color blueTint = Mode == ThemeMode.DarkGray
                    ? Color.FromArgb(96, 165, 250)
                    : Color.FromArgb(37, 99, 235);
                return BlendColor(normalColor, blueTint, 0.55);
            }
        }

        int? hardCap = FOCalcNext.Core.Engine.SkillMath.GetHardCap(skillId);
        if (hardCap.HasValue && value >= hardCap.Value)
            return BlendColor(normalColor, darkOrange, 0.62);

        // Repair: mild intensification from 150 to 200 (~50% blend at 190-200), immediately full red above 201.
        if (skillId == SkillId.Repair)
        {
            if (value > 201)
                return ParamNegBrightRed;
            if (value >= 150)
            {
                double t = value >= 200
                    ? 0.52
                    : (0.08 + 0.42 * Math.Clamp((value - 150) / 50.0, 0.0, 1.0));
                return BlendColor(normalColor, ParamNegBrightRed, t);
            }
            return normalColor;
        }

        // Speech: slightly yellow from 102 to 110, sharply full red at 111 and above.
        if (skillId == SkillId.Speech)
        {
            if (value >= 111)
                return ParamNegBrightRed;
            if (value >= 102)
            {
                double t = 0.30 + 0.40 * Math.Clamp((value - 102) / 8.0, 0.0, 1.0);
                return BlendColor(normalColor, warmYellow, t);
            }
            return normalColor;
        }

        var softCap = FOCalcNext.Core.Engine.SkillMath.GetSoftCapRange(skillId);
        if (softCap.HasValue && value >= softCap.Value.Optimum)
        {
            double span = Math.Max(1, softCap.Value.FullRed - softCap.Value.Optimum);
            double ratio = Math.Clamp((value - softCap.Value.Optimum) / span, 0.0, 1.0);
            if (ratio < 0.75)
            {
                double yellowT = 0.35 + 0.55 * (ratio / 0.75);
                return BlendColor(normalColor, warmYellow, yellowT);
            }
            double redT = Math.Clamp((ratio - 0.75) / 0.25, 0.0, 1.0);
            return BlendColor(warmYellow, ParamNegBrightRed, redT);
        }

        return normalColor;
    }

    public static AppTheme FromMode(ThemeMode mode) => mode == ThemeMode.DarkGray ? DarkGray : Light;

    public void ApplyToForm(Form form)
    {
        form.ShowIcon = true;
        if (AppIcon.Shared != null)
            form.Icon = AppIcon.Shared;
        form.BackColor = WindowBack;
        form.ForeColor = ForePrimary;
        ApplyToControls(form.Controls);
    }

    public void ApplyToContextMenu(ContextMenuStrip menu)
    {
        menu.BackColor = MenuBack;
        menu.ForeColor = ForePrimary;
        menu.Renderer = new ToolStripProfessionalRenderer(new ThemedColorTable(this));
        ApplyToToolStripItems(menu.Items);
    }

    private void ApplyToControls(Control.ControlCollection controls)
    {
        foreach (Control control in controls)
        {
            switch (control)
            {
                case MenuStrip menu:
                    menu.BackColor = MenuBack;
                    menu.ForeColor = ForePrimary;
                    menu.Renderer = new ToolStripProfessionalRenderer(new ThemedColorTable(this));
                    ApplyToToolStripItems(menu.Items);
                    break;

                case StatusStrip status:
                    status.BackColor = MenuBack;
                    status.ForeColor = ForePrimary;
                    ApplyToToolStripItems(status.Items);
                    break;

                case TabControl tabControl:
                    tabControl.BackColor = WindowBack;
                    tabControl.ForeColor = ForePrimary;
                    break;

                case TabPage tabPage:
                    tabPage.UseVisualStyleBackColor = false;
                    tabPage.BackColor = PanelBack;
                    tabPage.ForeColor = ForePrimary;
                    break;

                case GroupBox groupBox:
                    groupBox.BackColor = PanelBack;
                    groupBox.ForeColor = ForePrimary;
                    break;

                case Button button:
                    button.UseVisualStyleBackColor = false;
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderColor = ButtonBorder;
                    button.FlatAppearance.MouseOverBackColor = ButtonHoverBack;
                    button.BackColor = ButtonBack;
                    button.ForeColor = ForePrimary;
                    break;

                case TextBox textBox:
                    textBox.BackColor = textBox.ReadOnly ? SurfaceBack : InputBack;
                    textBox.ForeColor = ForePrimary;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case RichTextBox richTextBox:
                    richTextBox.BackColor = InputBack;
                    richTextBox.ForeColor = ForePrimary;
                    richTextBox.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case ListBox listBox:
                    listBox.BackColor = InputBack;
                    listBox.ForeColor = ForePrimary;
                    listBox.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case TreeView treeView:
                    treeView.BackColor = InputBack;
                    treeView.ForeColor = ForePrimary;
                    treeView.LineColor = GridLine;
                    treeView.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case ComboBox comboBox:
                    comboBox.BackColor = InputBack;
                    comboBox.ForeColor = ForePrimary;
                    comboBox.FlatStyle = FlatStyle.Flat;
                    break;

                case NumericUpDown num:
                    num.BackColor = InputBack;
                    num.ForeColor = ForePrimary;
                    num.BorderStyle = BorderStyle.FixedSingle;
                    break;

                case DataGridView grid:
                    grid.BackgroundColor = SurfaceBack;
                    grid.GridColor = GridLine;
                    grid.EnableHeadersVisualStyles = false;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = GridHeaderBack;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = GridHeaderFore;
                    grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = GridHeaderBack;
                    grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = GridHeaderFore;
                    grid.DefaultCellStyle.BackColor = InputBack;
                    grid.DefaultCellStyle.ForeColor = ForePrimary;
                    grid.DefaultCellStyle.SelectionBackColor = SelectionBack;
                    grid.DefaultCellStyle.SelectionForeColor = SelectionFore;
                    grid.RowHeadersDefaultCellStyle.BackColor = GridHeaderBack;
                    grid.RowHeadersDefaultCellStyle.ForeColor = ForeSecondary;
                    break;

                case Label label:
                    // Preserve semantic warning/danger/success label colors flagged via Tag
                    if (Equals(label.Tag, "danger"))
                        label.ForeColor = DangerText;
                    else if (Equals(label.Tag, "warning"))
                        label.ForeColor = WarningText;
                    else if (Equals(label.Tag, "success"))
                        label.ForeColor = SuccessText;
                    else if (Equals(label.Tag, "muted"))
                        label.ForeColor = ForeSecondary;
                    else
                        label.ForeColor = ForePrimary;
                    break;

                case SplitContainer split:
                    split.BackColor = WindowBack;
                    split.Panel1.BackColor = WindowBack;
                    split.Panel2.BackColor = WindowBack;
                    break;

                case Panel panel:
                    panel.BackColor = Equals(panel.Tag, "transparent") ? WindowBack : PanelBack;
                    panel.ForeColor = ForePrimary;
                    break;

                case CheckBox checkBox:
                    checkBox.ForeColor = ForePrimary;
                    checkBox.BackColor = Color.Transparent;
                    break;
            }

            if (control.HasChildren)
                ApplyToControls(control.Controls);
        }
    }

    private void ApplyToToolStripItems(ToolStripItemCollection items)
    {
        foreach (ToolStripItem item in items)
        {
            item.BackColor = MenuBack;
            item.ForeColor = ForePrimary;
            if (item is ToolStripDropDownItem dropDown && dropDown.HasDropDownItems)
                ApplyToToolStripItems(dropDown.DropDownItems);
        }
    }

    private sealed class ThemedColorTable : ProfessionalColorTable
    {
        private readonly AppTheme _theme;
        public ThemedColorTable(AppTheme theme) => _theme = theme;

        public override Color MenuStripGradientBegin => _theme.MenuBack;
        public override Color MenuStripGradientEnd => _theme.MenuBack;
        public override Color MenuItemSelected => _theme.ButtonHoverBack;
        public override Color MenuItemSelectedGradientBegin => _theme.ButtonHoverBack;
        public override Color MenuItemSelectedGradientEnd => _theme.ButtonHoverBack;
        public override Color MenuItemBorder => _theme.ButtonBorder;
        public override Color MenuItemPressedGradientBegin => _theme.SurfaceBack;
        public override Color MenuItemPressedGradientEnd => _theme.SurfaceBack;
        public override Color ToolStripDropDownBackground => _theme.SurfaceBack;
        public override Color ImageMarginGradientBegin => _theme.MenuBack;
        public override Color ImageMarginGradientMiddle => _theme.MenuBack;
        public override Color ImageMarginGradientEnd => _theme.MenuBack;
        public override Color MenuBorder => _theme.BorderColor;
        public override Color SeparatorDark => _theme.BorderColor;
        public override Color SeparatorLight => _theme.BorderColor;
    }
}
