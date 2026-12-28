using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using FOCalcNext.App.Controls;
using FOCalcNext.App.Theming;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;
using FOCalcNext.Core.Persistence;

namespace FOCalcNext.App.Forms;

public sealed class MainForm : Form
{
    private const uint PwClientOnly = 0x00000001;
    private const uint PwRenderFullContent = 0x00000002;

    [DllImport("user32.dll")]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    private const int PerkGridVisibleRows = GameConstants.MaxSelectedPerks + 1; // 12 + 1 spare = 13 rows

    private sealed record TraitListItem(TraitId Id, string Name)
    {
        public override string ToString() => Name;
    }

    private sealed record SkillListItem(SkillId Id, string Name)
    {
        public override string ToString() => Name;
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

    private readonly BuildSession _session = new();
    private readonly UiSettings _settings;
    private AppTheme _theme;
    private const int DrugsPanelWidth = 240;
    private const int DrugsPanelGap = 8;
    private bool _syncingUi;
    private bool _logVisible;
    private bool _drugsVisible;
    private int _appliedLeftOffset;
    private int _leftShiftApplied;

    // Continuous skill adjustment on UI thread (zero cross-thread races!)
    private readonly System.Windows.Forms.Timer _skillRepeatTimer = new();
    private SkillId[]? _activeRaiseSkills;
    private bool _activeRaiseIncrement;
    private const int InitialDelayMs = 150;
    private const int MinDelayMs = 50;
    private const int DelayStepMs = 10;

    // Top chrome (no MenuStrip — reclaimed vertical space)
    private readonly Button _btnDrugs = new();
    private readonly Button _btnPerksRef = new();
    private readonly Button _btnHelp = new();
    private readonly Button _btnScreenshot = new();
    private readonly Button _btnSave = new();
    private readonly Button _btnLoad = new();
    private readonly Button _btnToggleTheme = new();
    private readonly Button _btnToggleLog = new();
    private readonly Panel _drugsPanel = new();
    private readonly Label _lblDrugsHeader = new();
    private readonly Label _lblDrugsLimit = new();
    private readonly CheckBox _chkPhoenix = new();
    private readonly Dictionary<string, (Label NameLabel, Label CountLabel, Button MinusBtn, Button PlusBtn)> _drugRowControls = new(StringComparer.Ordinal);
    private readonly RichTextBox _txtDrugsInfo = new();
    private readonly Button _btnDrugsClear = new();
    private readonly TabControl _mainTab = new();
    private readonly TabPage _tabCreation = new("Создание персонажа");
    private readonly TabPage _tabProgression = new("Прокачка");
    private readonly TabPage _tabMutations = new("Мутации");
    private readonly Panel _logPanel = new();
    private readonly Label _lblLogHeader = new();
    private readonly RichTextBox _txtLog = new();
    private readonly Label _lblBookBonusBar = new();
    private readonly Label _lblMicroLog = new();
    private readonly Label _lblNonModeledHeader = new();
    private readonly RichTextBox _txtNonModeled = new();
    private readonly System.Windows.Forms.Timer _microLogTimer = new();
    private DateTime _microLogShownAtUtc = DateTime.MinValue;
    private string _microLogText = string.Empty;
    private const double MicroLogHoldSeconds = 3.0;
    private const double MicroLogFadeSeconds = 2.0;
    private readonly Panel _barcodeStrip = new();
    private Bitmap? _barcodeBitmap;
    private readonly ToolTip _paramToolTip = new();

    // Creation tab controls
    private readonly Dictionary<StatId, NumericStepper> _creationStatSteppers = new();
    private readonly Dictionary<ParamId, TextBox> _creationParamBoxes = new();
    private readonly TextBox _txtFreeStatPoints = new();
    private readonly ListBox _listCreationTraits = new();
    private readonly TextBox _txtTraitInfo = new();
    private readonly ListBox _listCreationSkillNames = new();
    private readonly ListBox _listCreationSkillValues = new();
    private readonly Label _lblTagRemaining = new();
    private readonly Button _btnResetCreation = new();

    // Progression tab controls
    private readonly Dictionary<StatId, TextBox> _progCreationStatBoxes = new();
    private readonly Dictionary<StatId, TextBox> _progStatBoxes = new();
    private readonly Dictionary<ParamId, TextBox> _progParamBoxes = new();
    private readonly TextBox _txtLevel = new();
    private readonly Button _btnLevelDown = new();
    private readonly Button _btnLevelUp = new();
    private readonly CheckBox _chkStepX1 = new();
    private readonly CheckBox _chkStepX3 = new();
    private readonly CheckBox _chkAutoPerkDialog = new();
    private readonly Label _lblAvailablePerks = new();
    private readonly Button _btnSelectPerk = new();
    private readonly Button _btnResetProgression = new();
    private readonly DataGridView _gridPerks = new();
    private readonly Label _lblTrait1 = new();
    private readonly Label _lblTrait2 = new();
    private readonly Panel _traitsDivider = new();
    private readonly Label _lblCostTitle = new();
    private readonly Font _costTitleFont = new("Segoe UI", 8.75f, FontStyle.Bold);
    private readonly Font _costTitleHoverFont = new("Segoe UI", 8.75f, FontStyle.Bold | FontStyle.Underline);
    private readonly Label _lblCostSummaryValue = new();
    private readonly Label _lblCostSummaryNote = new();
    private readonly Button _btnRadioQuests = new();
    private readonly Button _btnOptions = new();
    private readonly ContextMenuStrip _optionsMenu = new();
    private readonly ToolStripMenuItem _miSaveSettings = new("Сохранять настройки калькулятора") { CheckOnClick = true };
    private readonly ToolStripMenuItem _miIgnoreQuestReqs = new("Игнорировать требования заданий") { CheckOnClick = true };
    private readonly ToolStripMenuItem _miDisableParamColors = new("Отключить цвета параметров") { CheckOnClick = true };
    private readonly ToolStripMenuItem _miSkillColors = new("Цветовое выделение навыков") { CheckOnClick = true };
    private readonly ToolStripMenuItem _miUseBuildCode = new("Код билда вместо сохранения/загрузки") { CheckOnClick = true };
    private readonly ToolStripMenuItem _miNoBuildCodeFilename = new("Не называть билды кодом") { CheckOnClick = true };
    private readonly ToolStripMenuItem _miDisableBarcode = new("Отключить бар-код") { CheckOnClick = true };
    private readonly Button _btnCritTest = new();
    private readonly ListBox _listProgSkillNames = new();
    private readonly ListBox _listProgSkillValues = new();
    private readonly Button _btnSkillDown = new();
    private readonly Button _btnSkillUp = new();
    private readonly TextBox _txtFreeSkillPoints = new();
    private readonly Button _btnReadAllBooks = new();
    private readonly Button _btnReadSelectedBooks = new();
    private readonly Button _btnResetBooks = new();
    private readonly Button _btnSelectBooks = new();
    private readonly Button _btnAllChips = new();
    private readonly Button _btnChips = new();
    private readonly Button _btnQuests = new();

    // Mutations tab controls
    private const int MutationGridVisibleRows = 18;
    private readonly Dictionary<StatId, TextBox> _mutCreationStatBoxes = new();
    private readonly Dictionary<StatId, TextBox> _mutStatBoxes = new();
    private readonly Dictionary<ParamId, TextBox> _mutParamBoxes = new();
    private readonly DataGridView _gridMutPerks = new();
    private readonly Button _btnMutCritTest = new();
    private readonly ListBox _listMutSkillNames = new();
    private readonly ListBox _listMutSkillValues = new();
    private readonly Button _btnRobotCombatSkill = new();
    private readonly ContextMenuStrip _robotSkillMenu = new();
    private readonly RichTextBox _txtMutEffects = new();
    private readonly Button _btnMutSuperMutant = new();
    private readonly Button _btnMutGhoul = new();
    private readonly Button _btnMutDeathclaw = new();
    private readonly Button _btnMutRobot = new();
    private readonly Button _btnMutReset = new();
    private readonly ContextMenuStrip _robotMenu = new();

    public MainForm()
    {
        _settings = ThemeSettings.LoadSettings();
        _theme = AppTheme.FromMode(_settings.Theme);

        Text = GameConstants.ApplicationTitle;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(876, 762);
        Font = new Font("Segoe UI", 9.25f);
        KeyPreview = true;
        KeyDown += MainForm_KeyDown;

        _skillRepeatTimer.Tick += SkillRepeatTimer_Tick;
        _microLogTimer.Interval = 50;
        _microLogTimer.Tick += MicroLogTimer_Tick;

        BuildTopChrome();
        BuildCreationTab();
        BuildProgressionTab();
        BuildMutationsTab();

        Controls.AddRange(new Control[]
        {
            _drugsPanel, _mainTab, _logPanel, _barcodeStrip, _btnDrugs, _btnOptions, _btnPerksRef, _btnHelp, _btnScreenshot, _btnSave, _btnLoad, _btnToggleTheme, _btnToggleLog
        });

        ApplySettingsToControls();
        FormClosing += (_, _) =>
        {
            StopSkillRepeat();
            _microLogTimer.Stop();
            _microLogTimer.Dispose();
            SyncSettingsFromControls();
            ThemeSettings.SaveSettings(_settings);
            _barcodeBitmap?.Dispose();
            _barcodeBitmap = null;
        };
        ApplyTheme(_theme.Mode, persist: false);
        SyncCreationSelectorsFromState();
        RefreshCreationView();
        RefreshProgressionView();
        UpdateWindowTitle();
        Load += (_, _) => UpdateWindowTitle();
    }

    private void UpdateWindowTitle()
    {
        string left = GameConstants.ApplicationTitle;
        string center = $"v{GameConstants.ApplicationVersion}";
        string right = $"Сборка {GameConstants.BuildDate}";

        try
        {
            using var sysCaptionFont = SystemFonts.CaptionFont;
            var captionFont = sysCaptionFont ?? Font;
            float dpiScale = Math.Max(1f, DeviceDpi / 96f);
            int leftIconReserve = (int)Math.Round(30 * dpiScale);
            int rightButtonsReserve = (int)Math.Round(158 * dpiScale);

            int winWidth = Width > 0 ? Width : ClientSize.Width + (int)Math.Round(16 * dpiScale);
            var maxSize = new Size(int.MaxValue, int.MaxValue);
            const TextFormatFlags flags = TextFormatFlags.NoPadding;

            int leftW = TextRenderer.MeasureText(left, captionFont, maxSize, flags).Width;
            int centerW = TextRenderer.MeasureText(center, captionFont, maxSize, flags).Width;
            int rightW = TextRenderer.MeasureText(right, captionFont, maxSize, flags).Width;

            int probeW = TextRenderer.MeasureText("a          a", captionFont, maxSize, flags).Width
                - TextRenderer.MeasureText("aa", captionFont, maxSize, flags).Width;
            double spaceW = probeW > 0 ? probeW / 10.0 : 3.5;

            int targetCenterLeft = (winWidth - centerW) / 2;
            int gap1Px = targetCenterLeft - (leftIconReserve + leftW);
            int spaces1 = Math.Max(4, (int)Math.Round(gap1Px / spaceW));

            // Keep extra padding (at least 9 space widths) before the caption buttons so Windows DWM never clips to "...".
            int rightShiftPx = (int)Math.Ceiling(9 * spaceW);
            int availableRightEnd = winWidth - rightButtonsReserve - rightShiftPx;
            int targetRightLeft = availableRightEnd - rightW;
            int actualCenterEnd = leftIconReserve + leftW + (int)Math.Round(spaces1 * spaceW) + centerW;
            int gap2Px = targetRightLeft - actualCenterEnd;
            int spaces2 = Math.Max(4, (int)Math.Round(gap2Px / spaceW));

            // Keep the full string inside the caption bar so the right-aligned build date is not truncated.
            while (spaces1 > 4 && leftIconReserve + leftW + (int)Math.Round(spaces1 * spaceW) + centerW + (int)Math.Round(spaces2 * spaceW) + rightW > availableRightEnd)
                spaces1--;
            while (spaces2 > 4 && leftIconReserve + leftW + (int)Math.Round(spaces1 * spaceW) + centerW + (int)Math.Round(spaces2 * spaceW) + rightW > availableRightEnd)
                spaces2--;

            Text = $"{left}{new string(' ', spaces1)}{center}{new string(' ', spaces2)}{right}";
        }
        catch
        {
            Text = $"{left}               {center}               {right}";
        }
    }

    private void CloseDrugsPanel()
    {
        bool wasVisible = _drugsVisible;
        _drugsVisible = false;
        _session.Drugs.Active = false;
        _session.Drugs.Clear();
        _btnDrugs.Text = "Наркота";
        _btnDrugs.Enabled = _session.Player.Level >= GameConstants.MaxLevel;
        if (wasVisible || _appliedLeftOffset != 0)
            UpdateChromeLayout();
    }

    private void MainForm_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5)
        {
            SaveBuild();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.F9)
        {
            OpenBuild();
            e.Handled = true;
        }
    }

    private void BuildTopChrome()
    {
        _btnDrugs.Location = new Point(8, 6);
        _btnDrugs.Size = new Size(92, 28);
        _btnDrugs.Text = "Наркота";
        _btnDrugs.Enabled = false;
        _btnDrugs.Click += BtnToggleDrugs_Click;

        _miSaveSettings.CheckedChanged += (_, _) =>
        {
            if (!_syncingUi)
                _settings.SaveSettings = _miSaveSettings.Checked;
        };
        _miIgnoreQuestReqs.CheckedChanged += (_, _) =>
        {
            if (!_syncingUi)
                _settings.IgnoreQuestRequirements = _miIgnoreQuestReqs.Checked;
        };
        _miDisableParamColors.CheckedChanged += (_, _) =>
        {
            if (!_syncingUi)
            {
                _settings.DisableParamColors = _miDisableParamColors.Checked;
                RefreshParamStyles();
                RefreshProgStatStyles();
                RefreshMutStatStyles();
            }
        };
        _miSkillColors.CheckedChanged += (_, _) =>
        {
            if (!_syncingUi)
            {
                _settings.EnableSkillColors = _miSkillColors.Checked;
                _listProgSkillNames.Invalidate();
                _listProgSkillValues.Invalidate();
                _listMutSkillNames.Invalidate();
                _listMutSkillValues.Invalidate();
            }
        };
        _miUseBuildCode.CheckedChanged += (_, _) =>
        {
            if (!_syncingUi)
                _settings.UseBuildCode = _miUseBuildCode.Checked;
        };
        _miNoBuildCodeFilename.CheckedChanged += (_, _) =>
        {
            if (!_syncingUi)
                _settings.NoBuildCodeFilename = _miNoBuildCodeFilename.Checked;
        };
        _miDisableBarcode.CheckedChanged += (_, _) =>
        {
            if (!_syncingUi)
            {
                _settings.DisableBarcode = _miDisableBarcode.Checked;
                RefreshBarcodeStrip();
            }
        };
        _optionsMenu.Items.AddRange(new ToolStripItem[]
        {
            _miSaveSettings,
            _miIgnoreQuestReqs,
            _miDisableParamColors,
            _miSkillColors,
            _miUseBuildCode,
            _miNoBuildCodeFilename,
            _miDisableBarcode
        });

        _btnOptions.Text = "Опции";
        _btnOptions.Location = new Point(106, 6);
        _btnOptions.Size = new Size(68, 28);
        _btnOptions.Click += (_, _) =>
        {
            _theme.ApplyToContextMenu(_optionsMenu);
            _optionsMenu.Show(_btnOptions, new Point(0, _btnOptions.Height));
        };

        _btnPerksRef.Location = new Point(180, 6);
        _btnPerksRef.Size = new Size(66, 28);
        _btnPerksRef.Text = "Перки";
        _btnPerksRef.Click += (_, _) =>
        {
            using var dlg = new PerkBrowserForm(_theme);
            dlg.ShowDialog(this);
        };

        _btnHelp.Location = new Point(252, 6);
        _btnHelp.Size = new Size(72, 28);
        _btnHelp.Text = "Справка";
        _btnHelp.Click += (_, _) =>
        {
            using var dlg = new HelpForm(_theme, () =>
            {
                var nextMode = _theme.Mode == ThemeMode.Light ? ThemeMode.DarkGray : ThemeMode.Light;
                ApplyTheme(nextMode, persist: true);
                return _theme;
            });
            dlg.ShowDialog(this);
        };

        _btnScreenshot.Location = new Point(330, 6);
        _btnScreenshot.Size = new Size(88, 28);
        _btnScreenshot.Text = "Скриншот";
        _btnScreenshot.Click += (_, _) => CopyScreenshotToClipboard();

        _btnSave.Location = new Point(424, 6);
        _btnSave.Size = new Size(88, 28);
        _btnSave.Text = "Сохранить";
        _btnSave.Click += (_, _) => SaveBuild();

        _btnLoad.Location = new Point(518, 6);
        _btnLoad.Size = new Size(88, 28);
        _btnLoad.Text = "Загрузить";
        _btnLoad.Click += (_, _) => OpenBuild();

        _btnToggleTheme.Location = new Point(612, 6);
        _btnToggleTheme.Size = new Size(120, 28);
        _btnToggleTheme.Click += (_, _) =>
        {
            var next = _theme.Mode == ThemeMode.Light ? ThemeMode.DarkGray : ThemeMode.Light;
            ApplyTheme(next, persist: true);
        };

        _btnToggleLog.Location = new Point(738, 6);
        _btnToggleLog.Size = new Size(128, 28);
        _btnToggleLog.Text = "Отображать лог";
        _btnToggleLog.Click += BtnToggleLog_Click;

        // Left-side panel: Drugs (only accessible at level 36)
        _drugsPanel.Location = new Point(8, 36);
        _drugsPanel.Size = new Size(DrugsPanelWidth, 710);
        _drugsPanel.BorderStyle = BorderStyle.FixedSingle;
        _drugsPanel.Visible = false;

        _lblDrugsHeader.Text = "Наркота";
        _lblDrugsHeader.Location = new Point(10, 8);
        _lblDrugsHeader.Size = new Size(110, 22);
        _lblDrugsHeader.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        _lblDrugsLimit.Text = "0 / 2";
        _lblDrugsLimit.Location = new Point(122, 8);
        _lblDrugsLimit.Size = new Size(106, 22);
        _lblDrugsLimit.TextAlign = ContentAlignment.MiddleRight;
        _lblDrugsLimit.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _lblDrugsLimit.Tag = "muted";

        _drugsPanel.Controls.AddRange(new Control[] { _lblDrugsHeader, _lblDrugsLimit });

        int dy = 40;
        var phoenixDef = DrugCatalog.All[0];
        _chkPhoenix.Text = phoenixDef.Name;
        _chkPhoenix.Location = new Point(12, dy);
        _chkPhoenix.Size = new Size(216, 26);
        _chkPhoenix.Font = new Font("Segoe UI", 9.75f, FontStyle.Bold);
        _chkPhoenix.CheckedChanged += (_, _) =>
        {
            if (_syncingUi) return;
            _session.Drugs.PhoenixActive = _chkPhoenix.Checked;
            RefreshProgressionView();
        };
        _drugsPanel.Controls.Add(_chkPhoenix);
        dy += 34;

        var drugDivider = new Panel
        {
            Location = new Point(10, dy - 4),
            Size = new Size(218, 1),
            Tag = "divider"
        };
        _drugsPanel.Controls.Add(drugDivider);
        dy += 6;

        for (int i = 0; i < DrugCatalog.All.Count; i++)
        {
            var drug = DrugCatalog.All[i];
            if (drug.IsPhoenixToggle) continue;

            var lblName = new Label
            {
                Text = drug.Name,
                Location = new Point(10, dy + 2),
                Size = new Size(134, 24),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.25f),
                AutoEllipsis = true
            };
            var btnMinus = new Button
            {
                Text = "−",
                Location = new Point(146, dy),
                Size = new Size(24, 26),
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Padding = Padding.Empty
            };
            var lblCnt = new Label
            {
                Text = "0",
                Location = new Point(172, dy + 2),
                Size = new Size(24, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            var btnPlus = new Button
            {
                Text = "+",
                Location = new Point(198, dy),
                Size = new Size(24, 26),
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Padding = Padding.Empty
            };

            string capturedId = drug.Id;
            btnMinus.Click += (_, _) => StepDrugCount(capturedId, -1);
            btnPlus.Click += (_, _) => StepDrugCount(capturedId, 1);

            _drugRowControls[drug.Id] = (lblName, lblCnt, btnMinus, btnPlus);
            _drugsPanel.Controls.AddRange(new Control[] { lblName, btnMinus, lblCnt, btnPlus });
            dy += 34;
        }

        _txtDrugsInfo.Location = new Point(10, dy + 4);
        _txtDrugsInfo.Size = new Size(218, Math.Max(120, 662 - (dy + 4)));
        _txtDrugsInfo.BorderStyle = BorderStyle.None;
        _txtDrugsInfo.ReadOnly = true;
        _txtDrugsInfo.TabStop = false;
        _txtDrugsInfo.WordWrap = true;
        _txtDrugsInfo.DetectUrls = false;
        _txtDrugsInfo.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtDrugsInfo.Font = new Font("Segoe UI", 8.5f);
        _txtDrugsInfo.Cursor = Cursors.Default;
        _drugsPanel.Controls.Add(_txtDrugsInfo);

        _btnDrugsClear.Text = "Сбросить всё";
        _btnDrugsClear.Location = new Point(10, 670);
        _btnDrugsClear.Size = new Size(218, 32);
        _btnDrugsClear.Click += (_, _) =>
        {
            _session.Drugs.Clear();
            RefreshProgressionView();
        };
        _drugsPanel.Controls.Add(_btnDrugsClear);

        _mainTab.Location = new Point(8, 36);
        _mainTab.Size = new Size(860, 710);
        _mainTab.Controls.Add(_tabCreation);
        _mainTab.Controls.Add(_tabProgression);
        _mainTab.Controls.Add(_tabMutations);
        _mainTab.Selecting += MainTab_Selecting;

        // Narrow bottom 2D barcode strip (strictly fits inside 876x762 window without resizing)
        _barcodeStrip.Location = new Point(8, 746);
        _barcodeStrip.Size = new Size(BuildBarcodeCodec.StripWidth, BuildBarcodeCodec.StripHeight);
        _barcodeStrip.Margin = Padding.Empty;
        _barcodeStrip.Padding = Padding.Empty;
        _barcodeStrip.BackColor = Color.White;
        _barcodeStrip.Paint += BarcodeStrip_Paint;

        // Split & widened right-side panel: upper Action Log + 2-line book/micro-log bar + lower Non-Modeled/Combat Effects
        _logPanel.Location = new Point(876, 36);
        _logPanel.Size = new Size(360, 710);
        _logPanel.Visible = false;

        _lblLogHeader.Text = "Лог действий";
        _lblLogHeader.Location = new Point(0, 0);
        _lblLogHeader.Size = new Size(360, 20);
        _lblLogHeader.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);

        _txtLog.Location = new Point(0, 22);
        _txtLog.Size = new Size(360, 368);
        _txtLog.ReadOnly = true;
        _txtLog.WordWrap = true;
        _txtLog.Font = new Font("Consolas", 8.5f);

        _lblBookBonusBar.Text = "Общий бонус от книг: 0%";
        _lblBookBonusBar.Location = new Point(0, 394);
        _lblBookBonusBar.Size = new Size(360, 19);
        _lblBookBonusBar.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        _lblBookBonusBar.TextAlign = ContentAlignment.MiddleLeft;

        _lblMicroLog.Text = string.Empty;
        _lblMicroLog.Location = new Point(0, 415);
        _lblMicroLog.Size = new Size(360, 19);
        _lblMicroLog.Font = new Font("Segoe UI", 8.25f);
        _lblMicroLog.TextAlign = ContentAlignment.MiddleLeft;
        _lblMicroLog.AutoEllipsis = true;

        _lblNonModeledHeader.Text = "Немоделируемые и боевые эффекты";
        _lblNonModeledHeader.Location = new Point(0, 444);
        _lblNonModeledHeader.Size = new Size(360, 20);
        _lblNonModeledHeader.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);

        _txtNonModeled.Location = new Point(0, 466);
        _txtNonModeled.Size = new Size(360, 244);
        _txtNonModeled.ReadOnly = true;
        _txtNonModeled.WordWrap = true;
        _txtNonModeled.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtNonModeled.Font = new Font("Segoe UI", 9.25f);

        _logPanel.Controls.AddRange(new Control[]
        {
            _lblLogHeader, _txtLog, _lblBookBonusBar, _lblMicroLog, _lblNonModeledHeader, _txtNonModeled
        });
    }

    private void BuildCreationTab()
    {
        var grpStats = new GroupBox { Text = "Характеристики", Location = new Point(10, 6), Size = new Size(244, 466) };
        int y = 32;
        foreach (var (id, labelText) in StatLabels)
        {
            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(12, y + 4),
                Size = new Size(128, 24),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 10f)
            };
            var stepper = new NumericStepper
            {
                Location = new Point(150, y),
                Size = new Size(72, 32),
                Minimum = GameConstants.MinCreationStat,
                Maximum = GameConstants.MaxCreationStat,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                Tag = id
            };
            stepper.StepRequested += CreationStat_StepRequested;
            _creationStatSteppers[id] = stepper;
            grpStats.Controls.Add(lbl);
            grpStats.Controls.Add(stepper);
            y += 50;
        }

        var lblFree = new Label
        {
            Text = "Осталось очков:",
            Location = new Point(12, 404),
            Size = new Size(128, 28),
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI", 10f)
        };
        _txtFreeStatPoints.Location = new Point(150, 400);
        _txtFreeStatPoints.Size = new Size(72, 34);
        _txtFreeStatPoints.ReadOnly = true;
        _txtFreeStatPoints.TextAlign = HorizontalAlignment.Center;
        _txtFreeStatPoints.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        grpStats.Controls.AddRange(new Control[] { lblFree, _txtFreeStatPoints });

        var grpParams = new GroupBox { Text = "Параметры", Location = new Point(264, 6), Size = new Size(242, 466) };
        int py = 22;
        foreach (var (id, labelText, _) in ParamLabels)
        {
            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(8, py + 2),
                Size = new Size(166, 20),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.5f)
            };
            var tb = new TextBox
            {
                Location = new Point(180, py),
                Size = new Size(50, 23),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f)
            };
            _creationParamBoxes[id] = tb;
            grpParams.Controls.Add(lbl);
            grpParams.Controls.Add(tb);
            py += 29;
        }

        var grpSkills = new GroupBox { Text = "Стартовые навыки (выберите 3)", Location = new Point(516, 6), Size = new Size(326, 466) };
        // OwnerDrawFixed ensures WinForms actually honors ItemHeight = 23 (18 * 23 + 2 = 416px exact fill).
        _listCreationSkillNames.Location = new Point(10, 20);
        _listCreationSkillNames.Size = new Size(232, 416);
        _listCreationSkillNames.IntegralHeight = false;
        _listCreationSkillNames.SelectionMode = SelectionMode.MultiSimple;
        _listCreationSkillNames.DrawMode = DrawMode.OwnerDrawFixed;
        _listCreationSkillNames.Font = new Font("Segoe UI", 11.5f);
        _listCreationSkillNames.ItemHeight = 23;
        _listCreationSkillNames.DrawItem += CreationSkillNames_DrawItem;
        foreach (var sk in GameCatalog.Skills)
            _listCreationSkillNames.Items.Add(new SkillListItem(sk.Id, sk.Name));
        _listCreationSkillNames.SelectedIndexChanged += CreationSkills_SelectedIndexChanged;

        _listCreationSkillValues.Location = new Point(246, 20);
        _listCreationSkillValues.Size = new Size(70, 416);
        _listCreationSkillValues.IntegralHeight = false;
        _listCreationSkillValues.SelectionMode = SelectionMode.None;
        _listCreationSkillValues.DrawMode = DrawMode.OwnerDrawFixed;
        _listCreationSkillValues.Font = new Font("Segoe UI", 11.5f);
        _listCreationSkillValues.ItemHeight = 23;
        _listCreationSkillValues.DrawItem += CreationSkillValues_DrawItem;

        _lblTagRemaining.Location = new Point(10, 440);
        _lblTagRemaining.Size = new Size(306, 20);
        _lblTagRemaining.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        _lblTagRemaining.Tag = "danger";
        grpSkills.Controls.AddRange(new Control[] { _listCreationSkillNames, _listCreationSkillValues, _lblTagRemaining });

        // 16 traits in 2 columns = 8 rows. 8 * 21 + 2 = 170px (zero scrollbar, zero dead space).
        var grpTraits = new GroupBox { Text = "Трейты (не более 2)", Location = new Point(10, 478), Size = new Size(412, 200) };
        _listCreationTraits.Location = new Point(10, 20);
        _listCreationTraits.Size = new Size(392, 170);
        _listCreationTraits.IntegralHeight = false;
        _listCreationTraits.MultiColumn = true;
        _listCreationTraits.ColumnWidth = 194;
        _listCreationTraits.Font = new Font("Segoe UI", 9.75f);
        _listCreationTraits.ItemHeight = 21;
        _listCreationTraits.SelectionMode = SelectionMode.MultiSimple;
        foreach (var tr in GameCatalog.Traits)
            _listCreationTraits.Items.Add(new TraitListItem(tr.Id, tr.Name));
        _listCreationTraits.SelectedIndexChanged += CreationTraits_SelectedIndexChanged;
        grpTraits.Controls.Add(_listCreationTraits);

        var grpTraitInfo = new GroupBox { Text = "Описание выбранных трейтов", Location = new Point(432, 478), Size = new Size(410, 158) };
        _txtTraitInfo.Location = new Point(8, 20);
        _txtTraitInfo.Size = new Size(394, 130);
        _txtTraitInfo.Multiline = true;
        _txtTraitInfo.ReadOnly = true;
        _txtTraitInfo.ScrollBars = ScrollBars.Vertical;
        _txtTraitInfo.Font = new Font("Segoe UI", 9.5f);
        grpTraitInfo.Controls.Add(_txtTraitInfo);

        _btnResetCreation.Text = "Сбросить создание";
        _btnResetCreation.Location = new Point(432, 644);
        _btnResetCreation.Size = new Size(410, 34);
        _btnResetCreation.Click += (_, _) => ResetAllConfirmed();

        _tabCreation.Controls.AddRange(new Control[] { grpStats, grpParams, grpSkills, grpTraits, grpTraitInfo, _btnResetCreation });
    }

    private void BuildProgressionTab()
    {
        var grpStats = new GroupBox { Text = "Характеристики", Location = new Point(10, 6), Size = new Size(244, 198) };
        int y = 20;
        foreach (var (id, labelText) in StatLabels)
        {
            var tbOrig = new TextBox
            {
                Location = new Point(10, y),
                Size = new Size(48, 22),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(62, y + 2),
                Size = new Size(116, 20),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.5f)
            };
            var tb = new TextBox
            {
                Location = new Point(184, y),
                Size = new Size(48, 22),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _progCreationStatBoxes[id] = tbOrig;
            _progStatBoxes[id] = tb;
            grpStats.Controls.Add(tbOrig);
            grpStats.Controls.Add(lbl);
            grpStats.Controls.Add(tb);
            y += 24;
        }

        var lblLevel = new Label { Text = "Ур.:", Location = new Point(10, 212), Size = new Size(32, 26), TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };

        _btnLevelDown.Text = "−";
        _btnLevelDown.Location = new Point(44, 210);
        _btnLevelDown.Size = new Size(34, 30);
        _btnLevelDown.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        _btnLevelDown.Click += (_, _) => StepLevel(false);

        _txtLevel.Location = new Point(81, 210);
        _txtLevel.Size = new Size(44, 30);
        _txtLevel.ReadOnly = true;
        _txtLevel.TextAlign = HorizontalAlignment.Center;
        _txtLevel.Font = new Font("Segoe UI", 12f, FontStyle.Bold);

        _btnLevelUp.Text = "+";
        _btnLevelUp.Location = new Point(128, 210);
        _btnLevelUp.Size = new Size(34, 30);
        _btnLevelUp.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
        _btnLevelUp.Click += (_, _) => StepLevel(true);

        _btnResetProgression.Text = "Сброс";
        _btnResetProgression.Location = new Point(166, 210);
        _btnResetProgression.Size = new Size(88, 30);
        _btnResetProgression.Click += (_, _) => ResetProgressionConfirmed();

        _chkStepX1.Text = "х1";
        _chkStepX1.Location = new Point(12, 249);
        _chkStepX1.Size = new Size(44, 22);
        _chkStepX1.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        _chkStepX1.Checked = true;
        _chkStepX1.CheckedChanged += (_, _) =>
        {
            if (_syncingUi) return;
            _syncingUi = true;
            try
            {
                if (_chkStepX1.Checked) _chkStepX3.Checked = false;
                else _chkStepX1.Checked = true;
                _settings.StepX3 = _chkStepX3.Checked;
            }
            finally { _syncingUi = false; }
        };

        _chkStepX3.Text = "х3";
        _chkStepX3.Location = new Point(60, 249);
        _chkStepX3.Size = new Size(44, 22);
        _chkStepX3.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        _chkStepX3.CheckedChanged += (_, _) =>
        {
            if (_syncingUi) return;
            _syncingUi = true;
            try
            {
                if (_chkStepX3.Checked) _chkStepX1.Checked = false;
                else _chkStepX3.Checked = true;
                _settings.StepX3 = _chkStepX3.Checked;
            }
            finally { _syncingUi = false; }
        };

        _btnSelectPerk.Text = "Выбрать перк";
        _btnSelectPerk.Location = new Point(114, 246);
        _btnSelectPerk.Size = new Size(140, 28);
        _btnSelectPerk.Click += BtnSelectPerk_Click;

        _lblAvailablePerks.Location = new Point(10, 282);
        _lblAvailablePerks.Size = new Size(106, 22);
        _lblAvailablePerks.TextAlign = ContentAlignment.MiddleLeft;
        _lblAvailablePerks.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        _lblAvailablePerks.Tag = "danger";

        _chkAutoPerkDialog.Text = "Авто-окно перков";
        _chkAutoPerkDialog.Location = new Point(120, 282);
        _chkAutoPerkDialog.Size = new Size(134, 22);
        _chkAutoPerkDialog.Checked = true;
        _chkAutoPerkDialog.Font = new Font("Segoe UI", 9f);
        _chkAutoPerkDialog.CheckedChanged += (_, _) =>
        {
            if (!_syncingUi)
                _settings.AutoPerkDialog = _chkAutoPerkDialog.Checked;
        };

        // Exact fit for 13 rows (12 + 1 spare): 26 header + 13 * 26 rows + 2 border = 366px.
        // Zero horizontal and zero vertical scrollbars!
        _gridPerks.Location = new Point(10, 310);
        _gridPerks.Size = new Size(244, 366);
        _gridPerks.BorderStyle = BorderStyle.FixedSingle;
        _gridPerks.ScrollBars = ScrollBars.None;
        _gridPerks.AllowUserToAddRows = false;
        _gridPerks.AllowUserToDeleteRows = false;
        _gridPerks.AllowUserToResizeRows = false;
        _gridPerks.AllowUserToResizeColumns = false;
        _gridPerks.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _gridPerks.ColumnHeadersHeight = 26;
        _gridPerks.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _gridPerks.RowTemplate.Height = 26;
        _gridPerks.ReadOnly = true;
        _gridPerks.MultiSelect = false;
        _gridPerks.RowHeadersVisible = false;
        _gridPerks.ShowCellToolTips = true;
        _gridPerks.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _gridPerks.Font = new Font("Segoe UI", 9.25f);
        _gridPerks.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        _gridPerks.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

        var colIdx = new DataGridViewTextBoxColumn
        {
            HeaderText = "№",
            Width = 26,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter },
            HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
        };
        var colLvl = new DataGridViewTextBoxColumn
        {
            HeaderText = "Лвл",
            Width = 34,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter },
            HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
        };
        var colPerk = new DataGridViewTextBoxColumn
        {
            HeaderText = "Перк",
            Width = 182,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleLeft }
        };
        _gridPerks.Columns.AddRange(colIdx, colLvl, colPerk);

        for (int r = 0; r < PerkGridVisibleRows; r++)
        {
            int rowIdx = _gridPerks.Rows.Add("", "", "");
            _gridPerks.Rows[rowIdx].Height = 26;
        }

        var grpParams = new GroupBox { Text = "Параметры", Location = new Point(264, 6), Size = new Size(242, 466) };
        int py = 22;
        foreach (var (id, labelText, _) in ParamLabels)
        {
            bool isCritChance = id == ParamId.CriticalChance;
            if (isCritChance)
            {
                _btnCritTest.Text = "Тест";
                _btnCritTest.Location = new Point(6, py - 1);
                _btnCritTest.Size = new Size(46, 24);
                _btnCritTest.Font = new Font("Segoe UI", 8.5f);
                _btnCritTest.Click += (_, _) =>
                {
                    using var dlg = new CritTestForm(_session, _theme);
                    dlg.ShowDialog(this);
                };
                grpParams.Controls.Add(_btnCritTest);
            }

            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(isCritChance ? 54 : 8, py + 2),
                Size = new Size(isCritChance ? 120 : 166, 20),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.5f)
            };
            var tb = new TextBox
            {
                Location = new Point(180, py),
                Size = new Size(50, 23),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f)
            };
            _progParamBoxes[id] = tb;
            grpParams.Controls.Add(lbl);
            grpParams.Controls.Add(tb);
            py += 29;
        }

        var grpTraits = new GroupBox { Text = "Трейты и стоимость", Location = new Point(264, 478), Size = new Size(242, 112) };
        _lblTrait1.Location = new Point(10, 20);
        _lblTrait1.Size = new Size(222, 18);
        _lblTrait1.Font = new Font("Segoe UI", 8.75f, FontStyle.Regular);
        _lblTrait1.AutoEllipsis = true;
        _lblTrait2.Location = new Point(10, 38);
        _lblTrait2.Size = new Size(222, 18);
        _lblTrait2.Font = new Font("Segoe UI", 8.75f, FontStyle.Regular);
        _lblTrait2.AutoEllipsis = true;

        _traitsDivider.Location = new Point(10, 60);
        _traitsDivider.Size = new Size(222, 1);

        _lblCostTitle.Text = "Стоимость:";
        _lblCostTitle.Location = new Point(10, 65);
        _lblCostTitle.Size = new Size(82, 18);
        _lblCostTitle.Font = _costTitleFont;
        _lblCostTitle.TextAlign = ContentAlignment.MiddleLeft;
        _lblCostTitle.Cursor = Cursors.Hand;
        _lblCostTitle.Click += (_, _) =>
        {
            using var dlg = new CostDetailsForm(_session, _theme);
            dlg.ShowDialog(this);
        };
        _lblCostTitle.MouseEnter += (_, _) => _lblCostTitle.Font = _costTitleHoverFont;
        _lblCostTitle.MouseLeave += (_, _) => _lblCostTitle.Font = _costTitleFont;
        _paramToolTip.SetToolTip(_lblCostTitle, "Нажмите, чтобы открыть подробную стоимость билда");

        _lblCostSummaryValue.Text = "0";
        _lblCostSummaryValue.Location = new Point(92, 64);
        _lblCostSummaryValue.Size = new Size(140, 20);
        _lblCostSummaryValue.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _lblCostSummaryValue.TextAlign = ContentAlignment.MiddleRight;

        _lblCostSummaryNote.Text = string.Empty;
        _lblCostSummaryNote.Location = new Point(86, 85);
        _lblCostSummaryNote.Size = new Size(146, 18);
        _lblCostSummaryNote.Font = new Font("Segoe UI", 7.25f, FontStyle.Regular);
        _lblCostSummaryNote.TextAlign = ContentAlignment.MiddleRight;
        _lblCostSummaryNote.AutoEllipsis = true;

        grpTraits.Controls.AddRange(new Control[]
        {
            _lblTrait1, _lblTrait2, _traitsDivider,
            _lblCostTitle, _lblCostSummaryValue, _lblCostSummaryNote
        });

        var grpBottomBonuses = new GroupBox { Text = "Доп. бонусы, импланты и задания", Location = new Point(264, 598), Size = new Size(577, 78) };
        _btnRadioQuests.Text = "Радиоквесты";
        _btnRadioQuests.Location = new Point(10, 28);
        _btnRadioQuests.Size = new Size(132, 32);
        _btnRadioQuests.Click += BtnRadioQuests_Click;

        _btnQuests.Text = "Задания";
        _btnQuests.Location = new Point(150, 28);
        _btnQuests.Size = new Size(120, 32);
        _btnQuests.Click += BtnQuests_Click;

        _btnChips.Text = "Выбрать импланты";
        _btnChips.Location = new Point(278, 28);
        _btnChips.Size = new Size(150, 32);
        _btnChips.Click += BtnChips_Click;

        _btnAllChips.Text = "Все импланты";
        _btnAllChips.Location = new Point(436, 28);
        _btnAllChips.Size = new Size(131, 32);
        _btnAllChips.Click += BtnAllChips_Click;

        grpBottomBonuses.Controls.AddRange(new Control[]
        {
            _btnRadioQuests, _btnQuests, _btnChips, _btnAllChips
        });

        // Right column: Further enlarged Skills (exact 18 * 24 + 2 = 434px, Font 11.5f) + Books + Implants + Quests
        _btnSkillDown.Text = "−";
        _btnSkillDown.Location = new Point(516, 6);
        _btnSkillDown.Size = new Size(30, 434);
        _btnSkillDown.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
        _btnSkillDown.MouseDown += (_, _) => StartSkillRepeat(false);
        _btnSkillDown.MouseUp += (_, _) => StopSkillRepeat();
        _btnSkillDown.MouseLeave += (_, _) => StopSkillRepeat();
        _btnSkillDown.LostFocus += (_, _) => StopSkillRepeat();

        // OwnerDrawFixed ensures WinForms honors ItemHeight = 24 (exact 18 * 24 + 2 = 434px, zero empty bottom space).
        _listProgSkillNames.Location = new Point(549, 6);
        _listProgSkillNames.Size = new Size(190, 434);
        _listProgSkillNames.IntegralHeight = false;
        _listProgSkillNames.SelectionMode = SelectionMode.MultiSimple;
        _listProgSkillNames.DrawMode = DrawMode.OwnerDrawFixed;
        _listProgSkillNames.Font = new Font("Segoe UI", 12f);
        _listProgSkillNames.ItemHeight = 24;
        _listProgSkillNames.DrawItem += ProgSkillNames_DrawItem;

        _listProgSkillValues.Location = new Point(742, 6);
        _listProgSkillValues.Size = new Size(66, 434);
        _listProgSkillValues.IntegralHeight = false;
        _listProgSkillValues.SelectionMode = SelectionMode.None;
        _listProgSkillValues.DrawMode = DrawMode.OwnerDrawFixed;
        _listProgSkillValues.Font = new Font("Segoe UI", 12f);
        _listProgSkillValues.ItemHeight = 24;
        _listProgSkillValues.DrawItem += ProgSkillValues_DrawItem;

        _btnSkillUp.Text = "+";
        _btnSkillUp.Location = new Point(811, 6);
        _btnSkillUp.Size = new Size(30, 434);
        _btnSkillUp.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
        _btnSkillUp.MouseDown += (_, _) => StartSkillRepeat(true);
        _btnSkillUp.MouseUp += (_, _) => StopSkillRepeat();
        _btnSkillUp.MouseLeave += (_, _) => StopSkillRepeat();
        _btnSkillUp.LostFocus += (_, _) => StopSkillRepeat();

        var lblFreeSp = new Label
        {
            Text = "Свободных очков навыков:",
            Location = new Point(512, 444),
            Size = new Size(226, 28),
            TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI", 11f)
        };
        _txtFreeSkillPoints.Location = new Point(742, 443);
        _txtFreeSkillPoints.Size = new Size(66, 30);
        _txtFreeSkillPoints.ReadOnly = true;
        _txtFreeSkillPoints.TextAlign = HorizontalAlignment.Center;
        _txtFreeSkillPoints.Font = new Font("Segoe UI", 13f, FontStyle.Bold);

        var grpBooks = new GroupBox { Text = "Книги навыков", Location = new Point(516, 478), Size = new Size(325, 112) };

        _btnReadAllBooks.Text = "Читать все";
        _btnReadAllBooks.Location = new Point(10, 24);
        _btnReadAllBooks.Size = new Size(148, 34);
        _btnReadAllBooks.Click += BtnReadAllBooks_Click;

        _btnReadSelectedBooks.Text = "Читать выделенные";
        _btnReadSelectedBooks.Location = new Point(167, 24);
        _btnReadSelectedBooks.Size = new Size(148, 34);
        _btnReadSelectedBooks.Click += BtnReadSelectedBooks_Click;

        _btnResetBooks.Text = "Сброс книг";
        _btnResetBooks.Location = new Point(10, 66);
        _btnResetBooks.Size = new Size(148, 34);
        _btnResetBooks.Click += BtnResetBooks_Click;

        _btnSelectBooks.Text = "Выбрать книги";
        _btnSelectBooks.Location = new Point(167, 66);
        _btnSelectBooks.Size = new Size(148, 34);
        _btnSelectBooks.Click += BtnSelectBooks_Click;

        grpBooks.Controls.AddRange(new Control[] { _btnReadAllBooks, _btnReadSelectedBooks, _btnResetBooks, _btnSelectBooks });

        _tabProgression.Controls.AddRange(new Control[]
        {
            grpStats, lblLevel, _btnLevelDown, _txtLevel, _btnLevelUp, _btnResetProgression,
            _chkStepX1, _chkStepX3, _btnSelectPerk, _lblAvailablePerks, _chkAutoPerkDialog,
            _gridPerks, grpParams, grpTraits, grpBottomBonuses,
            _btnSkillDown, _listProgSkillNames, _listProgSkillValues, _btnSkillUp,
            lblFreeSp, _txtFreeSkillPoints, grpBooks
        });
    }

    private void BuildMutationsTab()
    {
        var grpStats = new GroupBox { Text = "Характеристики", Location = new Point(10, 6), Size = new Size(244, 198) };
        int y = 20;
        foreach (var (id, labelText) in StatLabels)
        {
            var tbOrig = new TextBox
            {
                Location = new Point(10, y),
                Size = new Size(48, 22),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(62, y + 2),
                Size = new Size(116, 20),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.5f)
            };
            var tb = new TextBox
            {
                Location = new Point(184, y),
                Size = new Size(48, 22),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _mutCreationStatBoxes[id] = tbOrig;
            _mutStatBoxes[id] = tb;
            grpStats.Controls.Add(tbOrig);
            grpStats.Controls.Add(lbl);
            grpStats.Controls.Add(tb);
            y += 24;
        }

        // Expanded perks grid occupying freed level/perk-control area: 26 header + 18 * 24 + 2 border = 460px
        _gridMutPerks.Location = new Point(10, 212);
        _gridMutPerks.Size = new Size(244, 464);
        _gridMutPerks.BorderStyle = BorderStyle.FixedSingle;
        _gridMutPerks.ScrollBars = ScrollBars.Vertical;
        _gridMutPerks.AllowUserToAddRows = false;
        _gridMutPerks.AllowUserToDeleteRows = false;
        _gridMutPerks.AllowUserToResizeRows = false;
        _gridMutPerks.AllowUserToResizeColumns = false;
        _gridMutPerks.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _gridMutPerks.ColumnHeadersHeight = 26;
        _gridMutPerks.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _gridMutPerks.RowTemplate.Height = 24;
        _gridMutPerks.ReadOnly = true;
        _gridMutPerks.MultiSelect = false;
        _gridMutPerks.RowHeadersVisible = false;
        _gridMutPerks.ShowCellToolTips = true;
        _gridMutPerks.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _gridMutPerks.Font = new Font("Segoe UI", 9f);
        _gridMutPerks.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        _gridMutPerks.DefaultCellStyle.WrapMode = DataGridViewTriState.False;

        var colMutIdx = new DataGridViewTextBoxColumn
        {
            HeaderText = "№",
            Width = 26,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter },
            HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
        };
        var colMutLvl = new DataGridViewTextBoxColumn
        {
            HeaderText = "Лвл",
            Width = 36,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter },
            HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
        };
        var colMutPerk = new DataGridViewTextBoxColumn
        {
            HeaderText = "Перк",
            Width = 180,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleLeft }
        };
        _gridMutPerks.Columns.AddRange(colMutIdx, colMutLvl, colMutPerk);

        for (int r = 0; r < MutationGridVisibleRows; r++)
        {
            int rowIdx = _gridMutPerks.Rows.Add("", "", "");
            _gridMutPerks.Rows[rowIdx].Height = 24;
        }

        var grpParams = new GroupBox { Text = "Параметры", Location = new Point(264, 6), Size = new Size(242, 466) };
        int py = 22;
        foreach (var (id, labelText, _) in ParamLabels)
        {
            bool isCritChance = id == ParamId.CriticalChance;
            bool isAntiCrit = id == ParamId.AntiCrit;

            if (isCritChance)
            {
                _btnMutCritTest.Text = "Тест";
                _btnMutCritTest.Location = new Point(6, py - 1);
                _btnMutCritTest.Size = new Size(46, 24);
                _btnMutCritTest.Font = new Font("Segoe UI", 8.5f);
                _btnMutCritTest.Click += (_, _) =>
                {
                    using var dlg = new CritTestForm(_session, _theme);
                    dlg.ShowDialog(this);
                };
                grpParams.Controls.Add(_btnMutCritTest);
            }

            var lbl = new Label
            {
                Text = labelText,
                Location = new Point(isCritChance ? 54 : 8, py + 2),
                Size = new Size(isCritChance ? 120 : 166, 20),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.5f)
            };
            var tb = new TextBox
            {
                Location = new Point(180, py),
                Size = new Size(50, 23),
                ReadOnly = true,
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 9.5f)
            };
            _mutParamBoxes[id] = tb;
            grpParams.Controls.Add(lbl);
            grpParams.Controls.Add(tb);
            py += 29;
        }

        // Skills list without manual +/- buttons
        _listMutSkillNames.Location = new Point(516, 6);
        _listMutSkillNames.Size = new Size(250, 434);
        _listMutSkillNames.IntegralHeight = false;
        _listMutSkillNames.SelectionMode = SelectionMode.None;
        _listMutSkillNames.DrawMode = DrawMode.OwnerDrawFixed;
        _listMutSkillNames.Font = new Font("Segoe UI", 12f);
        _listMutSkillNames.ItemHeight = 24;
        _listMutSkillNames.DrawItem += MutSkillNames_DrawItem;

        _listMutSkillValues.Location = new Point(770, 6);
        _listMutSkillValues.Size = new Size(71, 434);
        _listMutSkillValues.IntegralHeight = false;
        _listMutSkillValues.SelectionMode = SelectionMode.None;
        _listMutSkillValues.DrawMode = DrawMode.OwnerDrawFixed;
        _listMutSkillValues.Font = new Font("Segoe UI", 12f);
        _listMutSkillValues.ItemHeight = 24;
        _listMutSkillValues.DrawItem += MutSkillValues_DrawItem;

        _btnRobotCombatSkill.Text = "Боевой скилл робота";
        _btnRobotCombatSkill.Location = new Point(516, 442);
        _btnRobotCombatSkill.Size = new Size(325, 30);
        _btnRobotCombatSkill.Enabled = false;
        _btnRobotCombatSkill.Click += BtnRobotCombatSkill_Click;

        var grpMutEffects = new GroupBox
        {
            Text = "Немоделируемые эффекты и особенности мутации",
            Location = new Point(264, 478),
            Size = new Size(577, 112)
        };
        _txtMutEffects.Location = new Point(10, 20);
        _txtMutEffects.Size = new Size(557, 82);
        _txtMutEffects.ReadOnly = true;
        _txtMutEffects.BorderStyle = BorderStyle.None;
        _txtMutEffects.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtMutEffects.Font = new Font("Segoe UI", 8.75f);
        grpMutEffects.Controls.Add(_txtMutEffects);

        var grpMutButtons = new GroupBox
        {
            Text = "Выбор мутации (2 500 000)",
            Location = new Point(264, 598),
            Size = new Size(577, 78)
        };

        _btnMutSuperMutant.Text = "Супермутант";
        _btnMutSuperMutant.Location = new Point(10, 28);
        _btnMutSuperMutant.Size = new Size(122, 32);
        _btnMutSuperMutant.Click += (_, _) => ApplyMutationSelection(MutationType.SuperMutant);

        _btnMutGhoul.Text = "Гуль";
        _btnMutGhoul.Location = new Point(138, 28);
        _btnMutGhoul.Size = new Size(86, 32);
        _btnMutGhoul.Click += (_, _) => ApplyMutationSelection(MutationType.Ghoul);

        _btnMutDeathclaw.Text = "Коготь смерти";
        _btnMutDeathclaw.Location = new Point(230, 28);
        _btnMutDeathclaw.Size = new Size(126, 32);
        _btnMutDeathclaw.Click += (_, _) => ApplyMutationSelection(MutationType.Deathclaw);

        _btnMutRobot.Text = "Робот ▾";
        _btnMutRobot.Location = new Point(362, 28);
        _btnMutRobot.Size = new Size(108, 32);
        _btnMutRobot.Click += BtnMutRobot_Click;

        _btnMutReset.Text = "Сбросить";
        _btnMutReset.Location = new Point(476, 28);
        _btnMutReset.Size = new Size(91, 32);
        _btnMutReset.Click += (_, _) => ApplyMutationSelection(MutationType.None);

        grpMutButtons.Controls.AddRange(new Control[]
        {
            _btnMutSuperMutant, _btnMutGhoul, _btnMutDeathclaw, _btnMutRobot, _btnMutReset
        });

        _tabMutations.Controls.AddRange(new Control[]
        {
            grpStats, _gridMutPerks, grpParams,
            _listMutSkillNames, _listMutSkillValues, _btnRobotCombatSkill,
            grpMutEffects, grpMutButtons
        });
    }

    private void ShowMicroLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        _microLogText = message.Trim();
        _microLogShownAtUtc = DateTime.UtcNow;
        _lblMicroLog.Text = _microLogText;
        _lblMicroLog.ForeColor = _theme.ForePrimary;
        _microLogTimer.Start();
    }

    private void UpdateMicroLogColor()
    {
        if (string.IsNullOrEmpty(_microLogText))
        {
            _lblMicroLog.Text = string.Empty;
            return;
        }

        double elapsed = (DateTime.UtcNow - _microLogShownAtUtc).TotalSeconds;
        if (elapsed <= MicroLogHoldSeconds)
        {
            _lblMicroLog.ForeColor = _theme.ForePrimary;
            return;
        }

        double fadeRatio = (elapsed - MicroLogHoldSeconds) / MicroLogFadeSeconds;
        if (fadeRatio >= 1.0)
        {
            _microLogText = string.Empty;
            _lblMicroLog.Text = string.Empty;
            _microLogTimer.Stop();
            return;
        }

        _lblMicroLog.ForeColor = AppTheme.BlendColor(_theme.ForePrimary, _theme.WindowBack, fadeRatio);
    }

    private void MicroLogTimer_Tick(object? sender, EventArgs e)
    {
        UpdateMicroLogColor();
    }

    private void ApplySettingsToControls()
    {
        _syncingUi = true;
        try
        {
            _chkStepX3.Checked = _settings.StepX3;
            _chkStepX1.Checked = !_settings.StepX3;
            _chkAutoPerkDialog.Checked = _settings.AutoPerkDialog;
            _miSaveSettings.Checked = _settings.SaveSettings;
            _miIgnoreQuestReqs.Checked = _settings.IgnoreQuestRequirements;
            _miDisableParamColors.Checked = _settings.DisableParamColors;
            _miSkillColors.Checked = _settings.EnableSkillColors;
            _miUseBuildCode.Checked = _settings.UseBuildCode;
            _miNoBuildCodeFilename.Checked = _settings.NoBuildCodeFilename;
            _miDisableBarcode.Checked = _settings.DisableBarcode;
        }
        finally
        {
            _syncingUi = false;
        }
    }

    private void SyncSettingsFromControls()
    {
        _settings.Theme = _theme.Mode;
        _settings.StepX3 = _chkStepX3.Checked;
        _settings.AutoPerkDialog = _chkAutoPerkDialog.Checked;
        _settings.SaveSettings = _miSaveSettings.Checked;
        _settings.IgnoreQuestRequirements = _miIgnoreQuestReqs.Checked;
        _settings.DisableParamColors = _miDisableParamColors.Checked;
        _settings.EnableSkillColors = _miSkillColors.Checked;
        _settings.UseBuildCode = _miUseBuildCode.Checked;
        _settings.NoBuildCodeFilename = _miNoBuildCodeFilename.Checked;
        _settings.DisableBarcode = _miDisableBarcode.Checked;
    }

    private void ApplyTheme(ThemeMode mode, bool persist)
    {
        _theme = AppTheme.FromMode(mode);
        _settings.Theme = mode;
        _theme.ApplyToForm(this);
        _theme.ApplyToContextMenu(_optionsMenu);
        _theme.ApplyToContextMenu(_robotMenu);
        _theme.ApplyToContextMenu(_robotSkillMenu);
        _btnToggleTheme.Text = mode == ThemeMode.Light ? "Тема: Светлая" : "Тема: Тёмная";
        if (persist)
            ThemeSettings.SaveSettings(_settings);
        RefreshParamStyles();
        RefreshProgStatStyles();
        RefreshMutStatStyles();
        _txtDrugsInfo.BackColor = _theme.WindowBack;
        _txtDrugsInfo.ForeColor = _theme.ForePrimary;
        RefreshDrugsPanelUi();
        RefreshMutationsView();
        _traitsDivider.BackColor = _theme.BorderColor;
        RefreshCostSummaryBox();
        _lblBookBonusBar.ForeColor = _theme.ForePrimary;
        UpdateMicroLogColor();
        RefreshActionLogView();
        foreach (Control c in _drugsPanel.Controls)
        {
            if (Equals(c.Tag, "divider"))
                c.BackColor = _theme.BorderColor;
        }
        _listCreationSkillNames.Invalidate();
        _listCreationSkillValues.Invalidate();
        _listProgSkillNames.Invalidate();
        _listProgSkillValues.Invalidate();
        _listMutSkillNames.Invalidate();
        _listMutSkillValues.Invalidate();
        RefreshBarcodeStrip();
    }

    private void RefreshParamStyles()
    {
        var computed = _session.Computed;
        foreach (var (id, _, _) in ParamLabels)
        {
            var mod = computed.GetParamModifier(id);
            bool drugMod = computed.DrugModifiedParams[(int)id];
            if (_creationParamBoxes.TryGetValue(id, out var cBox))
                ApplyParamBoxStyle(cBox, mod, drugMod);
            if (_progParamBoxes.TryGetValue(id, out var pBox))
                ApplyParamBoxStyle(pBox, mod, drugMod);
            if (_mutParamBoxes.TryGetValue(id, out var mBox))
                ApplyParamBoxStyle(mBox, mod, drugMod);
        }
    }

    private static string FormatParamValue(ParamId id, int val, bool isPercent)
    {
        if (id == ParamId.AntiCrit)
            return val > 0 ? $"+{val}%" : $"{val}%";
        return isPercent ? $"{val}%" : val.ToString();
    }

    private void ApplyParamBoxStyle(TextBox tb, ParamModifierInfo mod, bool isDrugModified = false)
    {
        if (isDrugModified)
        {
            // Mandatory bright lilac override: cannot be disabled in Options
            tb.ForeColor = _theme.DrugModifiedFore;
            if (tb.Font.Style != FontStyle.Bold)
                tb.Font = new Font(tb.Font.FontFamily, tb.Font.Size, FontStyle.Bold);
        }
        else if (_settings.DisableParamColors)
        {
            tb.ForeColor = _theme.ForePrimary;
            if (tb.Font.Style != FontStyle.Regular)
                tb.Font = new Font(tb.Font.FontFamily, tb.Font.Size, FontStyle.Regular);
        }
        else
        {
            var (fore, isBold) = _theme.GetParamModifierStyle(mod.ColorStage);
            tb.ForeColor = fore;
            var desiredStyle = isBold ? FontStyle.Bold : FontStyle.Regular;
            if (tb.Font.Style != desiredStyle)
                tb.Font = new Font(tb.Font.FontFamily, tb.Font.Size, desiredStyle);
        }

        string tip = string.IsNullOrEmpty(mod.Summary)
            ? string.Empty
            : $"Факторы (трейты, перки, импланты, задания):\n{mod.Summary}";
        _paramToolTip.SetToolTip(tb, tip);
    }

    private void CreationSkillNames_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listCreationSkillNames.Items.Count)
            return;

        var item = (SkillListItem)_listCreationSkillNames.Items[e.Index];
        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        Color back = isSelected ? _theme.SelectionBack : _listCreationSkillNames.BackColor;
        Color fore = isSelected ? _theme.SelectionFore : _theme.UntaggedSkillFore;
        var style = isSelected ? FontStyle.Bold : FontStyle.Regular;

        using (var bgBrush = new SolidBrush(back))
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

        var textBounds = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 6), e.Bounds.Height);
        using var drawFont = new Font(_listCreationSkillNames.Font.FontFamily, _listCreationSkillNames.Font.Size, style);
        TextRenderer.DrawText(
            e.Graphics,
            item.Name,
            drawFont,
            textBounds,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    private void CreationSkillValues_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listCreationSkillValues.Items.Count)
            return;

        string text = _listCreationSkillValues.Items[e.Index]?.ToString() ?? string.Empty;
        bool isTagged = e.Index < _session.Computed.IsSkillTagged.Length && _session.Computed.IsSkillTagged[e.Index];
        Color fore = isTagged ? _theme.TaggedSkillFore : _theme.UntaggedSkillFore;
        var style = isTagged ? FontStyle.Bold : FontStyle.Regular;

        using (var bgBrush = new SolidBrush(_listCreationSkillValues.BackColor))
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

        using var drawFont = new Font(_listCreationSkillValues.Font.FontFamily, _listCreationSkillValues.Font.Size, style);
        TextRenderer.DrawText(
            e.Graphics,
            text,
            drawFont,
            e.Bounds,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
    }

    private void ProgSkillNames_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listProgSkillNames.Items.Count)
            return;

        var item = (SkillListItem)_listProgSkillNames.Items[e.Index];
        int skIdx = (int)item.Id;
        bool isTagged = skIdx >= 0 && skIdx < _session.Computed.IsSkillTagged.Length && _session.Computed.IsSkillTagged[skIdx];
        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        Color back = isSelected ? _theme.SelectionBack : _listProgSkillNames.BackColor;
        Color normalFore = isTagged ? _theme.TaggedSkillFore : _theme.UntaggedSkillFore;
        int skillVal = skIdx >= 0 && skIdx < _session.Computed.EffectiveSkills.Length
            ? _session.Computed.EffectiveSkills[skIdx]
            : 0;
        Color fore = isSelected
            ? _theme.SelectionFore
            : (_settings.EnableSkillColors ? _theme.GetSkillCapColor(item.Id, skillVal, normalFore) : normalFore);
        var style = isTagged ? FontStyle.Bold : FontStyle.Regular;

        using (var bgBrush = new SolidBrush(back))
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

        var textBounds = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 6), e.Bounds.Height);
        using var drawFont = new Font(_listProgSkillNames.Font.FontFamily, _listProgSkillNames.Font.Size, style);
        TextRenderer.DrawText(
            e.Graphics,
            item.Name,
            drawFont,
            textBounds,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    private void ProgSkillValues_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listProgSkillValues.Items.Count)
            return;

        string text = _listProgSkillValues.Items[e.Index]?.ToString() ?? string.Empty;
        bool isTagged = e.Index < _session.Computed.IsSkillTagged.Length && _session.Computed.IsSkillTagged[e.Index];
        Color normalFore = isTagged ? _theme.TaggedSkillFore : _theme.UntaggedSkillFore;
        int skillVal = e.Index < _session.Computed.EffectiveSkills.Length
            ? _session.Computed.EffectiveSkills[e.Index]
            : 0;
        Color fore = _settings.EnableSkillColors && e.Index < GameCatalog.Skills.Count
            ? _theme.GetSkillCapColor(GameCatalog.Skills[e.Index].Id, skillVal, normalFore)
            : normalFore;
        var style = isTagged ? FontStyle.Bold : FontStyle.Regular;

        using (var bgBrush = new SolidBrush(_listProgSkillValues.BackColor))
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

        using var drawFont = new Font(_listProgSkillValues.Font.FontFamily, _listProgSkillValues.Font.Size, style);
        TextRenderer.DrawText(
            e.Graphics,
            text,
            drawFont,
            e.Bounds,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
    }

    private void MutSkillNames_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listMutSkillNames.Items.Count)
            return;

        var item = (SkillListItem)_listMutSkillNames.Items[e.Index];
        int skIdx = (int)item.Id;
        bool isTagged = skIdx >= 0 && skIdx < _session.Computed.IsSkillTagged.Length && _session.Computed.IsSkillTagged[skIdx];
        bool isRobot = MutationCatalog.IsRobot(_session.Player.SelectedMutation);

        Color normalFore = isTagged ? _theme.TaggedSkillFore : _theme.UntaggedSkillFore;
        int skillVal = skIdx >= 0 && skIdx < _session.Computed.EffectiveSkills.Length
            ? _session.Computed.EffectiveSkills[skIdx]
            : 0;
        Color fore = _settings.EnableSkillColors
            ? _theme.GetSkillCapColor(item.Id, skillVal, normalFore, isRobot)
            : normalFore;
        var style = isTagged ? FontStyle.Bold : FontStyle.Regular;

        using (var bgBrush = new SolidBrush(_listMutSkillNames.BackColor))
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

        var textBounds = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 6), e.Bounds.Height);
        using var drawFont = new Font(_listMutSkillNames.Font.FontFamily, _listMutSkillNames.Font.Size, style);
        TextRenderer.DrawText(
            e.Graphics,
            item.Name,
            drawFont,
            textBounds,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    private void MutSkillValues_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listMutSkillValues.Items.Count)
            return;

        string text = _listMutSkillValues.Items[e.Index]?.ToString() ?? string.Empty;
        bool isTagged = e.Index < _session.Computed.IsSkillTagged.Length && _session.Computed.IsSkillTagged[e.Index];
        bool isRobot = MutationCatalog.IsRobot(_session.Player.SelectedMutation);

        Color normalFore = isTagged ? _theme.TaggedSkillFore : _theme.UntaggedSkillFore;
        int skillVal = e.Index < _session.Computed.EffectiveSkills.Length
            ? _session.Computed.EffectiveSkills[e.Index]
            : 0;
        Color fore = _settings.EnableSkillColors && e.Index < GameCatalog.Skills.Count
            ? _theme.GetSkillCapColor(GameCatalog.Skills[e.Index].Id, skillVal, normalFore, isRobot)
            : normalFore;
        var style = isTagged ? FontStyle.Bold : FontStyle.Regular;

        using (var bgBrush = new SolidBrush(_listMutSkillValues.BackColor))
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

        using var drawFont = new Font(_listMutSkillValues.Font.FontFamily, _listMutSkillValues.Font.Size, style);
        TextRenderer.DrawText(
            e.Graphics,
            text,
            drawFont,
            e.Bounds,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
    }

    private void AppendColoredLogLine(string rawLine, Color perkColor, Color skillColor, Color itemColor)
    {
        string line = rawLine.TrimEnd('\r');
        int perkMarkerIdx = line.IndexOf("< Взят перк >", StringComparison.Ordinal);
        if (perkMarkerIdx >= 0)
        {
            int splitIdx = perkMarkerIdx + "< Взят перк >".Length;
            _txtLog.SelectionColor = _theme.ForePrimary;
            _txtLog.AppendText(line[..splitIdx]);
            _txtLog.SelectionColor = perkColor;
            _txtLog.AppendText(line[splitIdx..] + "\n");
            return;
        }

        string trimmed = line.TrimStart();
        if (trimmed.StartsWith("Задание:", StringComparison.Ordinal)
            || trimmed.StartsWith("Радиоквест:", StringComparison.Ordinal)
            || trimmed.StartsWith("Имплант:", StringComparison.Ordinal)
            || trimmed.StartsWith("Покупной бонус:", StringComparison.Ordinal)
            || trimmed.StartsWith("Покупка ", StringComparison.Ordinal)
            || trimmed.StartsWith("РК ", StringComparison.Ordinal))
        {
            int prefixLen = line.Length - trimmed.Length;
            if (prefixLen > 0)
            {
                _txtLog.SelectionColor = _theme.ForePrimary;
                _txtLog.AppendText(line[..prefixLen]);
            }
            _txtLog.SelectionColor = itemColor;
            _txtLog.AppendText(trimmed + "\n");
            return;
        }

        int colonIdx = line.IndexOf(": ", StringComparison.Ordinal);
        if (colonIdx >= 0)
        {
            int secondColonIdx = line.IndexOf(": ", colonIdx + 2, StringComparison.Ordinal);
            if (secondColonIdx >= 0 && line.StartsWith("Уровень:", StringComparison.Ordinal))
            {
                string body = line[(secondColonIdx + 2)..];
                if (body.StartsWith("Задание:", StringComparison.Ordinal)
                    || body.StartsWith("Радиоквест:", StringComparison.Ordinal)
                    || body.StartsWith("Имплант:", StringComparison.Ordinal)
                    || body.StartsWith("Покупной бонус:", StringComparison.Ordinal)
                    || body.StartsWith("Покупка ", StringComparison.Ordinal)
                    || body.StartsWith("РК ", StringComparison.Ordinal))
                {
                    _txtLog.SelectionColor = _theme.ForePrimary;
                    _txtLog.AppendText(line[..(secondColonIdx + 2)]);
                    _txtLog.SelectionColor = itemColor;
                    _txtLog.AppendText(body + "\n");
                    return;
                }
                if (body.Contains("Повышение навыков от чтения книг", StringComparison.Ordinal) || body.Contains("->", StringComparison.Ordinal))
                {
                    _txtLog.SelectionColor = _theme.ForePrimary;
                    _txtLog.AppendText(line[..(secondColonIdx + 2)]);
                    _txtLog.SelectionColor = skillColor;
                    _txtLog.AppendText(body + "\n");
                    return;
                }
            }
        }

        if (trimmed.Contains("Повышение навыков от чтения книг", StringComparison.Ordinal) || trimmed.Contains("->", StringComparison.Ordinal))
        {
            _txtLog.SelectionColor = skillColor;
            _txtLog.AppendText(line + "\n");
            return;
        }

        _txtLog.SelectionColor = _theme.ForePrimary;
        _txtLog.AppendText(line + "\n");
    }

    private void RefreshActionLogView()
    {
        var computed = _session.Computed;
        _lblBookBonusBar.Text = $"Общий бонус от книг: {computed.TotalBookBonusPercent}%";

        Color perkColor = _theme.Mode == ThemeMode.DarkGray
            ? Color.FromArgb(125, 185, 255)
            : Color.FromArgb(37, 99, 235);
        Color skillColor = _theme.Mode == ThemeMode.DarkGray
            ? Color.FromArgb(110, 220, 145)
            : Color.FromArgb(21, 128, 61);
        Color itemColor = _theme.Mode == ThemeMode.DarkGray
            ? Color.FromArgb(210, 165, 255)
            : Color.FromArgb(126, 34, 206);

        var levelLog = _session.BuildFullLogText();
        _txtLog.SuspendLayout();
        try
        {
            _txtLog.Clear();
            if (!string.IsNullOrEmpty(levelLog))
            {
                var lines = levelLog.Split('\n');
                foreach (var raw in lines)
                {
                    if (raw.Length == 0 || raw == "\r")
                        continue;
                    AppendColoredLogLine(raw, perkColor, skillColor, itemColor);
                }
            }

            if (_session.ActionLogs.Count > 0)
            {
                _txtLog.SelectionColor = _theme.ForeSecondary;
                _txtLog.AppendText("— События —\n");
                foreach (var entry in _session.ActionLogs)
                {
                    _txtLog.SelectionColor = _theme.ForeSecondary;
                    _txtLog.AppendText(entry + "\n");
                }
            }
        }
        finally
        {
            _txtLog.ResumeLayout();
        }
        RefreshBarcodeStrip();
    }

    private void BarcodeStrip_Paint(object? sender, PaintEventArgs e)
    {
        e.Graphics.Clear(_settings.DisableBarcode ? _theme.WindowBack : Color.White);
        if (_settings.DisableBarcode || _barcodeBitmap == null)
            return;

        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.None;
        e.Graphics.DrawImageUnscaled(_barcodeBitmap, 0, 0);
    }

    private void RefreshBarcodeStrip()
    {
        if (_settings.DisableBarcode)
        {
            _barcodeStrip.Visible = false;
            _barcodeStrip.BackColor = _theme.WindowBack;
            _barcodeStrip.Invalidate();
            return;
        }

        _barcodeStrip.Visible = true;
        _barcodeStrip.BackColor = Color.White;

        try
        {
            var encoded = BuildBarcodeCodec.Encode(_session);
            byte[] bgra = BuildBarcodeCodec.RenderToBgra32(encoded.Fits ? encoded.Cells : null);

            if (_barcodeBitmap == null
                || _barcodeBitmap.Width != BuildBarcodeCodec.StripWidth
                || _barcodeBitmap.Height != BuildBarcodeCodec.StripHeight)
            {
                _barcodeBitmap?.Dispose();
                _barcodeBitmap = new Bitmap(
                    BuildBarcodeCodec.StripWidth,
                    BuildBarcodeCodec.StripHeight,
                    PixelFormat.Format32bppRgb);
            }

            var rect = new Rectangle(0, 0, BuildBarcodeCodec.StripWidth, BuildBarcodeCodec.StripHeight);
            var data = _barcodeBitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                Marshal.Copy(bgra, 0, data.Scan0, bgra.Length);
            }
            finally
            {
                _barcodeBitmap.UnlockBits(data);
            }

            string tip = encoded.Fits
                ? (encoded.IncludesActionLog
                    ? $"Бар-код билда ({encoded.UsedBytes}/{encoded.CapacityBytes} Б, с логом действий)"
                    : $"Бар-код билда ({encoded.UsedBytes}/{encoded.CapacityBytes} Б, без лога — автосокращение)")
                : "Билд превышает ёмкость узкого бар-кода";
            _paramToolTip.SetToolTip(_barcodeStrip, tip);
        }
        catch
        {
            _barcodeBitmap?.Dispose();
            _barcodeBitmap = null;
        }

        _barcodeStrip.Invalidate();
    }

    private void RefreshNonModeledEffects(ComputedCharacter computed)
    {
        var lines = new List<string>
        {
            $"Итого книг: {_session.Player.TotalBooksRead} (+{computed.TotalBookBonusPercent}%)"
        };

        if (_session.Player.AppliedChipIds.Count > 0)
            lines.Add($"Импланты: {_session.Player.AppliedChipIds.Count}/{GameConstants.ChipCount}");
        if (_session.Player.AppliedQuestIds.Count > 0)
            lines.Add($"Задания: {_session.Player.AppliedQuestIds.Count}/{GameConstants.QuestCount}");
        if (_session.Player.AppliedRadioQuestIds.Count > 0)
            lines.Add($"Радиоквесты: {_session.Player.AppliedRadioQuestIds.Count}/{GameConstants.ExpectedRadioQuestSlotCount}");
        int regRepeatActive = (_session.Player.RadioRepairSteps > 0 ? 1 : 0)
            + (_session.Player.RadioLockpickSteps > 0 ? 1 : 0)
            + (_session.Player.RadioOutdoorsmanSteps > 0 ? 1 : 0);
        if (regRepeatActive > 0)
            lines.Add($"Повторяемые РК: {regRepeatActive}");
        int purchasedCount = (_session.Player.PurchasedBonusIds?.Count ?? 0)
            + (_session.Player.PurchasedRepairSteps > 0 ? 1 : 0)
            + (_session.Player.PurchasedLockpickSteps > 0 ? 1 : 0);
        if (purchasedCount > 0)
            lines.Add($"Покупные бонусы: {purchasedCount}");

        var mutDef = MutationCatalog.Get(_session.Player.SelectedMutation);
        if (mutDef != null)
        {
            string mutExtra = _session.Player.SelectedMutation == MutationType.Ghoul
                ? ((_session.Drugs.Active && _session.Drugs.GetCount(DrugCatalog.JetId) > 0) ? " (под джетом)" : " (без джета)")
                : (_session.Player.RobotPurchasedCombatSkill.HasValue
                    ? $" (+{GameCatalog.GetSkill(_session.Player.RobotPurchasedCombatSkill.Value).Name} → 300%)"
                    : string.Empty);
            lines.Add($"Мутация: {mutDef.DisplayName}{mutExtra}");
        }

        var rqItemLines = new List<string>();
        foreach (var rqId in _session.Player.AppliedRadioQuestIds)
        {
            if (GameCatalog.TryGetRadioQuest(rqId, out var rq) && rq != null && !string.IsNullOrWhiteSpace(rq.RequiredItems))
                rqItemLines.Add($"Для радиоквеста «{rq.Name}» нужно сдавать предметы: {rq.RequiredItems}.");
        }
        if (_session.Player.RadioLockpickSteps > 0)
            rqItemLines.Add($"Отмычки/Большой набор отмычек должны быть сданы {_session.Player.RadioLockpickSteps} раз");
        if (_session.Player.RadioRepairSteps > 0)
            rqItemLines.Add($"Инструменты/Сварка/Швейный набор/Суперремнабор должны быть сданы {_session.Player.RadioRepairSteps} раз");
        if (_session.Player.RadioOutdoorsmanSteps > 0)
            rqItemLines.Add($"Зажигалка/Лопата/Топор должны быть сданы {_session.Player.RadioOutdoorsmanSteps} раз");

        if (rqItemLines.Count > 0)
        {
            lines.Add(string.Empty);
            lines.AddRange(rqItemLines);
        }

        if (computed.DrugNonModeledEffects.Count > 0)
        {
            lines.Add(string.Empty);
            lines.AddRange(computed.DrugNonModeledEffects);
        }

        if (computed.NonModeledEffects.Count > 0)
        {
            lines.Add(string.Empty);
            lines.AddRange(computed.NonModeledEffects);
        }

        _txtNonModeled.Text = string.Join("\r\n", lines);
    }

    private bool ConfirmReturnToCreationIfNeeded()
    {
        if (!_session.Player.ProgressionStarted)
            return true;

        var res = MessageBox.Show(
            this,
            "Вернуться на вкладку создания персонажа? Весь прогресс прокачки будет сброшен.",
            "Подтверждение",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (res != DialogResult.Yes)
            return false;

        _session.ResetToCreationBaseline();
        CloseDrugsPanel();
        _session.AppendActionLog("Прогресс сброшен к созданию персонажа.");
        SyncCreationSelectorsFromState();
        RefreshCreationView();
        RefreshProgressionView();
        return true;
    }

    private void CreationStat_StepRequested(object? sender, bool isIncrease)
    {
        if (sender is not NumericStepper stepper || stepper.Tag is not StatId statId)
            return;

        if (!ConfirmReturnToCreationIfNeeded())
            return;

        BuildOperations.ChangeBaseStat(_session.Player, statId, isIncrease);
        _session.SaveCreationBaseline();
        RefreshCreationView();
    }

    private void CreationTraits_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_syncingUi) return;

        if (!ConfirmReturnToCreationIfNeeded())
        {
            SyncCreationSelectorsFromState();
            return;
        }

        var selected = _listCreationTraits.SelectedItems
            .OfType<TraitListItem>()
            .Select(x => x.Id)
            .ToList();

        if (selected.Count > GameConstants.MaxTraits)
        {
            _session.AppendActionLog($"Можно выбрать не более {GameConstants.MaxTraits} трейтов.");
            RefreshActionLogView();
            SyncCreationSelectorsFromState();
            return;
        }

        BuildOperations.SetTraits(_session.Player, selected);
        _session.SaveCreationBaseline();
        RefreshCreationView();
    }

    private void CreationSkills_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_syncingUi) return;

        if (!ConfirmReturnToCreationIfNeeded())
        {
            SyncCreationSelectorsFromState();
            return;
        }

        var selected = _listCreationSkillNames.SelectedItems
            .OfType<SkillListItem>()
            .Select(x => x.Id)
            .ToList();

        if (selected.Count > GameConstants.InitialTagCount)
        {
            _session.AppendActionLog($"Можно выбрать ровно {GameConstants.InitialTagCount} стартовых навыка.");
            RefreshActionLogView();
            SyncCreationSelectorsFromState();
            return;
        }

        BuildOperations.SetInitialTaggedSkills(_session.Player, selected, out _);
        _session.SaveCreationBaseline();
        RefreshCreationView();
    }

    private void SyncCreationSelectorsFromState()
    {
        _syncingUi = true;
        try
        {
            for (int i = 0; i < _listCreationTraits.Items.Count; i++)
            {
                var item = (TraitListItem)_listCreationTraits.Items[i];
                _listCreationTraits.SetSelected(i, _session.Player.SelectedTraits.Contains(item.Id));
            }

            for (int i = 0; i < _listCreationSkillNames.Items.Count; i++)
            {
                var item = (SkillListItem)_listCreationSkillNames.Items[i];
                _listCreationSkillNames.SetSelected(i, _session.Player.InitialTaggedSkills.Contains(item.Id));
            }
        }
        finally
        {
            _syncingUi = false;
        }
    }

    private void RefreshCreationView()
    {
        var computed = _session.Computed;

        foreach (var (id, _) in StatLabels)
            _creationStatSteppers[id].SetDisplayValue(computed.GetCreationStat(id));

        _txtFreeStatPoints.Text = _session.Player.FreeStatPoints.ToString();

        foreach (var (id, _, isPercent) in ParamLabels)
        {
            int val = computed.GetParam(id);
            var box = _creationParamBoxes[id];
            box.Text = FormatParamValue(id, val, isPercent);
            ApplyParamBoxStyle(box, computed.GetParamModifier(id), computed.DrugModifiedParams[(int)id]);
        }

        _listCreationSkillValues.Items.Clear();
        for (int i = 0; i < GameCatalog.Skills.Count; i++)
            _listCreationSkillValues.Items.Add($"{computed.EffectiveSkills[i]}%");
        _listCreationSkillNames.Invalidate();
        _listCreationSkillValues.Invalidate();

        int remaining = GameConstants.InitialTagCount - _session.Player.InitialTaggedSkills.Count;
        if (remaining > 0)
        {
            _lblTagRemaining.Text = $"Осталось выбрать: {remaining} навык(а)";
            _lblTagRemaining.Tag = "danger";
            _lblTagRemaining.ForeColor = _theme.DangerText;
        }
        else
        {
            _lblTagRemaining.Text = "Готово! (выбрано 3 навыка)";
            _lblTagRemaining.Tag = "success";
            _lblTagRemaining.ForeColor = _theme.SuccessText;
        }

        if (_session.Player.SelectedTraits.Count == 0)
        {
            _txtTraitInfo.Text = "Трейты не выбраны.";
        }
        else
        {
            var lines = new List<string>();
            foreach (var traitId in _session.Player.SelectedTraits)
            {
                var def = GameCatalog.GetTrait(traitId);
                lines.Add($"• {def.Name}: {def.Description}");
            }
            _txtTraitInfo.Text = string.Join("\r\n\r\n", lines);
        }

        _chkStepX3.Text = _session.Player.SelectedTraits.Contains(TraitId.Skilled) ? "х4" : "х3";
        RefreshNonModeledEffects(computed);
        RefreshBarcodeStrip();
    }

    private void MainTab_Selecting(object? sender, TabControlCancelEventArgs e)
    {
        StopSkillRepeat();
        if ((e.TabPage == _tabProgression || e.TabPage == _tabMutations) && !_session.Player.ProgressionStarted)
        {
            if (!_session.EnterProgressionFromCreation(out var errors))
            {
                MessageBox.Show(this, string.Join("\n", errors), "Невозможно перейти к прокачке", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                return;
            }
            RefreshProgressionView();
        }
        else if (e.TabPage == _tabCreation && _session.Player.ProgressionStarted)
        {
            if (!ConfirmReturnToCreationIfNeeded())
            {
                e.Cancel = true;
                return;
            }
        }
        else if (e.TabPage == _tabProgression)
        {
            RefreshProgressionView();
        }
        else if (e.TabPage == _tabMutations)
        {
            RefreshMutationsView();
        }
    }

    private void RefreshProgStatStyles()
    {
        var computed = _session.Computed;
        foreach (var (id, _) in StatLabels)
        {
            if (!_progStatBoxes.TryGetValue(id, out var box))
                continue;
            if (computed.DrugModifiedStats[(int)id])
                box.ForeColor = _theme.DrugModifiedFore;
            else
            {
                bool isBoosted = !_settings.DisableParamColors && computed.GetStat(id) > computed.GetCreationStat(id);
                box.ForeColor = isBoosted ? _theme.StatBoostedFore : _theme.ForePrimary;
            }
        }
    }

    private void RefreshMutStatStyles()
    {
        var computed = _session.Computed;
        foreach (var (id, _) in StatLabels)
        {
            if (!_mutStatBoxes.TryGetValue(id, out var box))
                continue;
            if (computed.DrugModifiedStats[(int)id])
                box.ForeColor = _theme.DrugModifiedFore;
            else
            {
                bool isBoosted = !_settings.DisableParamColors && computed.GetStat(id) > computed.GetCreationStat(id);
                box.ForeColor = isBoosted ? _theme.StatBoostedFore : _theme.ForePrimary;
            }
        }
    }

    private void RefreshCostSummaryBox()
    {
        var breakdown = BuildCostCalculator.Calculate(_session.Player);
        _lblCostTitle.ForeColor = _theme.CostLinkFore;
        _lblCostSummaryValue.Text = BuildCostCalculator.FormatAmount(breakdown.TotalCost);
        _lblCostSummaryValue.ForeColor = _theme.GetCostValueColor(breakdown.TotalCost);
        _lblCostSummaryNote.Text = breakdown.SpecialRequirements.Count > 0
            ? string.Join(" | ", breakdown.SpecialRequirements)
            : string.Empty;
        _lblCostSummaryNote.ForeColor = _theme.CostSpecialNoteFore;
        _traitsDivider.BackColor = _theme.BorderColor;
    }

    private void RefreshProgressionView()
    {
        if (_session.Player.Level < GameConstants.MaxLevel && (_drugsVisible || _session.Drugs.Active || _session.Drugs.HasAnyEffect || _appliedLeftOffset != 0))
            CloseDrugsPanel();
        ClampDrugOverlayToLimit();

        var computed = _session.Computed;

        foreach (var (id, _) in StatLabels)
        {
            int creationVal = computed.GetCreationStat(id);
            int currentVal = computed.GetStat(id);
            _progCreationStatBoxes[id].Text = creationVal.ToString();
            _progCreationStatBoxes[id].ForeColor = _theme.ForePrimary;
            _progStatBoxes[id].Text = currentVal.ToString();
            if (computed.DrugModifiedStats[(int)id])
                _progStatBoxes[id].ForeColor = _theme.DrugModifiedFore;
            else
            {
                bool isBoosted = !_settings.DisableParamColors && currentVal > creationVal;
                _progStatBoxes[id].ForeColor = isBoosted ? _theme.StatBoostedFore : _theme.ForePrimary;
            }
        }

        foreach (var (id, _, isPercent) in ParamLabels)
        {
            int val = computed.GetParam(id);
            var box = _progParamBoxes[id];
            box.Text = FormatParamValue(id, val, isPercent);
            ApplyParamBoxStyle(box, computed.GetParamModifier(id), computed.DrugModifiedParams[(int)id]);
        }

        _txtLevel.Text = _session.Player.Level.ToString();
        _btnLevelDown.Enabled = _session.Player.Level > GameConstants.MinLevel;
        _btnLevelUp.Enabled = _session.Player.Level < GameConstants.MaxLevel;
        _txtFreeSkillPoints.Text = _session.Player.FreeSkillPoints.ToString();

        _chkStepX3.Text = _session.Player.SelectedTraits.Contains(TraitId.Skilled) ? "х4" : "х3";
        _lblTrait1.Text = _session.Player.SelectedTraits.Count > 0
            ? GameCatalog.GetTrait(_session.Player.SelectedTraits[0]).Name
            : "нет";
        _lblTrait2.Text = _session.Player.SelectedTraits.Count > 1
            ? GameCatalog.GetTrait(_session.Player.SelectedTraits[1]).Name
            : "нет";

        int pending = _session.Player.PendingPerkPoints;
        _btnSelectPerk.Enabled = pending > 0 && _session.Player.SelectedPerks.Count < GameConstants.MaxSelectedPerks;
        _lblAvailablePerks.Text = pending > 0 ? $"Доступно: {pending}" : "Перки: 0";
        _lblAvailablePerks.Tag = pending > 0 ? "danger" : "muted";
        _lblAvailablePerks.ForeColor = pending > 0 ? _theme.DangerText : _theme.ForeSecondary;
        _paramToolTip.SetToolTip(
            _lblAvailablePerks,
            computed.WillLosePerkIfMissedNextLevel
                ? "Внимание: на следующем уровне вы можете потерять неиспользованный перк!"
                : string.Empty);

        // Preserve selection in progression skill list (tagged skills highlighted bold without asterisk)
        var selectedIds = _listProgSkillNames.SelectedItems.OfType<SkillListItem>().Select(x => x.Id).ToHashSet();
        int topIndex = _listProgSkillNames.TopIndex;

        _listProgSkillNames.BeginUpdate();
        _listProgSkillValues.BeginUpdate();
        _listProgSkillNames.Items.Clear();
        _listProgSkillValues.Items.Clear();
        for (int i = 0; i < GameCatalog.Skills.Count; i++)
        {
            var sk = GameCatalog.Skills[i];
            _listProgSkillNames.Items.Add(new SkillListItem(sk.Id, sk.Name));
            _listProgSkillValues.Items.Add($"{computed.EffectiveSkills[i]}%");
            if (selectedIds.Contains(sk.Id))
                _listProgSkillNames.SetSelected(i, true);
        }
        if (topIndex >= 0 && topIndex < _listProgSkillNames.Items.Count)
            _listProgSkillNames.TopIndex = topIndex;
        _listProgSkillNames.EndUpdate();
        _listProgSkillValues.EndUpdate();
        _listProgSkillNames.Invalidate();
        _listProgSkillValues.Invalidate();

        // Populate 13-row perk table (12 + 1 spare) with hover tooltips and clear selection
        for (int r = 0; r < PerkGridVisibleRows; r++)
        {
            var row = _gridPerks.Rows[r];
            row.Height = 26;

            if (r < _session.Player.SelectedPerks.Count)
            {
                var entry = _session.Player.SelectedPerks[r];
                var perk = PerkCatalog.GetById(entry.PerkId);
                string suffix = entry.ChosenTagSkill.HasValue ? $" ({GameCatalog.GetSkill(entry.ChosenTagSkill.Value).Name})" : "";
                string displayName = perk.Name + suffix;
                string tooltip = $"{displayName}\n{perk.Description}";
                if (perk.RequiredKarma > 0)
                    tooltip += $"\nТребуется карма: +{perk.RequiredKarma}";

                row.Cells[0].Value = (r + 1).ToString();
                row.Cells[1].Value = entry.TakenAtLevel.ToString();
                row.Cells[2].Value = displayName;
                for (int c = 0; c < 3; c++)
                    row.Cells[c].ToolTipText = tooltip;
            }
            else
            {
                row.Cells[0].Value = "";
                row.Cells[1].Value = "";
                row.Cells[2].Value = "";
                for (int c = 0; c < 3; c++)
                    row.Cells[c].ToolTipText = string.Empty;
            }
        }
        _gridPerks.ClearSelection();
        _gridPerks.CurrentCell = null;

        bool mutationActive = _session.Player.SelectedMutation != MutationType.None;
        _btnAllChips.Enabled = _session.Player.Level >= GameConstants.MaxLevel && !mutationActive;
        _btnChips.Enabled = _session.Player.Level >= GameConstants.MaxLevel;
        _btnQuests.Enabled = _session.Player.Level >= 1;
        _btnDrugs.Enabled = _session.Player.Level >= GameConstants.MaxLevel;

        RefreshDrugsPanelUi();
        RefreshMutationsView();
        RefreshActionLogView();
        RefreshNonModeledEffects(computed);
        RefreshCostSummaryBox();
    }

    private void RefreshMutationsView()
    {
        var computed = _session.Computed;
        var selectedMut = _session.Player.SelectedMutation;
        var mutDef = MutationCatalog.Get(selectedMut);

        foreach (var (id, _) in StatLabels)
        {
            int creationVal = computed.GetCreationStat(id);
            int currentVal = computed.GetStat(id);
            _mutCreationStatBoxes[id].Text = creationVal.ToString();
            _mutCreationStatBoxes[id].ForeColor = _theme.ForePrimary;
            _mutStatBoxes[id].Text = currentVal.ToString();
            if (computed.DrugModifiedStats[(int)id])
                _mutStatBoxes[id].ForeColor = _theme.DrugModifiedFore;
            else
            {
                bool isBoosted = !_settings.DisableParamColors && currentVal > creationVal;
                _mutStatBoxes[id].ForeColor = isBoosted ? _theme.StatBoostedFore : _theme.ForePrimary;
            }
        }

        foreach (var (id, _, isPercent) in ParamLabels)
        {
            int val = computed.GetParam(id);
            var box = _mutParamBoxes[id];
            box.Text = FormatParamValue(id, val, isPercent);
            ApplyParamBoxStyle(box, computed.GetParamModifier(id), computed.DrugModifiedParams[(int)id]);
        }

        // Populate Skills list (read-only on Mutations tab)
        _listMutSkillNames.BeginUpdate();
        _listMutSkillValues.BeginUpdate();
        _listMutSkillNames.Items.Clear();
        _listMutSkillValues.Items.Clear();
        for (int i = 0; i < GameCatalog.Skills.Count; i++)
        {
            var sk = GameCatalog.Skills[i];
            _listMutSkillNames.Items.Add(new SkillListItem(sk.Id, sk.Name));
            _listMutSkillValues.Items.Add($"{computed.EffectiveSkills[i]}%");
        }
        _listMutSkillNames.EndUpdate();
        _listMutSkillValues.EndUpdate();
        _listMutSkillNames.Invalidate();
        _listMutSkillValues.Invalidate();

        // Robot combat skill button
        bool canBuyRobotSkill = MutationCatalog.CanPurchaseCombatSkill(selectedMut);
        _btnRobotCombatSkill.Enabled = canBuyRobotSkill;
        if (canBuyRobotSkill && _session.Player.RobotPurchasedCombatSkill.HasValue)
        {
            string boughtName = GameCatalog.GetSkill(_session.Player.RobotPurchasedCombatSkill.Value).Name;
            _btnRobotCombatSkill.Text = $"Боевой скилл: {boughtName} → 300%";
        }
        else
        {
            _btnRobotCombatSkill.Text = canBuyRobotSkill
                ? "Боевой скилл робота (2 000 000) ▾"
                : "Боевой скилл робота";
        }

        // Populate expanded perks grid: player perks + mutation bonus perks ("Мут")
        var combinedRows = new List<(string LvlText, string Name, string Tooltip)>();
        for (int i = 0; i < _session.Player.SelectedPerks.Count; i++)
        {
            var entry = _session.Player.SelectedPerks[i];
            var perk = PerkCatalog.GetById(entry.PerkId);
            string suffix = entry.ChosenTagSkill.HasValue ? $" ({GameCatalog.GetSkill(entry.ChosenTagSkill.Value).Name})" : "";
            string displayName = perk.Name + suffix;
            string tooltip = $"{displayName}\n{perk.Description}";
            if (perk.RequiredKarma > 0)
                tooltip += $"\nТребуется карма: +{perk.RequiredKarma}";
            combinedRows.Add((entry.TakenAtLevel.ToString(), displayName, tooltip));
        }
        for (int i = 0; i < computed.MutationBonusPerkIds.Count; i++)
        {
            if (PerkCatalog.TryGetById(computed.MutationBonusPerkIds[i], out var mutPerk) && mutPerk != null)
            {
                string tooltip = $"{mutPerk.Name} (получен от мутации)\n{mutPerk.Description}";
                combinedRows.Add(("Мут", mutPerk.Name, tooltip));
            }
        }

        int neededRows = Math.Max(MutationGridVisibleRows, combinedRows.Count);
        while (_gridMutPerks.Rows.Count < neededRows)
        {
            int added = _gridMutPerks.Rows.Add("", "", "");
            _gridMutPerks.Rows[added].Height = 24;
        }
        while (_gridMutPerks.Rows.Count > neededRows)
        {
            _gridMutPerks.Rows.RemoveAt(_gridMutPerks.Rows.Count - 1);
        }

        for (int r = 0; r < _gridMutPerks.Rows.Count; r++)
        {
            var row = _gridMutPerks.Rows[r];
            row.Height = 24;
            if (r < combinedRows.Count)
            {
                var item = combinedRows[r];
                row.Cells[0].Value = (r + 1).ToString();
                row.Cells[1].Value = item.LvlText;
                row.Cells[2].Value = item.Name;
                for (int c = 0; c < 3; c++)
                    row.Cells[c].ToolTipText = item.Tooltip;
            }
            else
            {
                row.Cells[0].Value = "";
                row.Cells[1].Value = "";
                row.Cells[2].Value = "";
                for (int c = 0; c < 3; c++)
                    row.Cells[c].ToolTipText = string.Empty;
            }
        }
        _gridMutPerks.ClearSelection();
        _gridMutPerks.CurrentCell = null;

        // Mutation effects box
        if (mutDef == null)
        {
            _txtMutEffects.Text =
                "Мутация не выбрана.\r\n" +
                "Мутация выполняется после завершения билда (36 уровень, все перки распределены).\r\n" +
                "Стоимость любой мутации: 2 500 000. Новые импланты, радиоквесты и покупки в СФ после мутации блокируются.";
        }
        else
        {
            var lines = new List<string>
            {
                $"Активная мутация: {mutDef.DisplayName} (стоимость: {BuildCostCalculator.FormatAmount(mutDef.Cost)})"
            };
            if (_session.Player.RobotPurchasedCombatSkill.HasValue)
            {
                string skName = GameCatalog.GetSkill(_session.Player.RobotPurchasedCombatSkill.Value).Name;
                lines.Add($"Докуплено в СФ: {skName} → 300% (+{BuildCostCalculator.FormatAmount(GameConstants.RobotCombatSkillCost)})");
            }
            lines.Add(string.Empty);
            lines.AddRange(computed.MutationNonModeledEffects);
            _txtMutEffects.Text = string.Join("\r\n", lines);
        }

        // Highlight active mutation button
        void StyleMutButton(Button btn, bool active)
        {
            btn.BackColor = active ? _theme.AppliedItemBack : _theme.ButtonBack;
            btn.ForeColor = active ? _theme.AppliedItemFore : _theme.ForePrimary;
        }

        StyleMutButton(_btnMutSuperMutant, selectedMut == MutationType.SuperMutant);
        StyleMutButton(_btnMutGhoul, selectedMut == MutationType.Ghoul);
        StyleMutButton(_btnMutDeathclaw, selectedMut == MutationType.Deathclaw);
        bool isRobotSelected = MutationCatalog.IsRobot(selectedMut);
        StyleMutButton(_btnMutRobot, isRobotSelected);
        _btnMutRobot.Text = isRobotSelected && mutDef != null
            ? $"{mutDef.ShortButtonLabel} ▾"
            : "Робот ▾";
        StyleMutButton(_btnMutReset, false);
        _btnMutReset.Enabled = selectedMut != MutationType.None;
    }

    private void ApplyMutationSelection(MutationType targetType)
    {
        if (!BuildOperations.TrySetMutation(_session.Player, targetType, out var unmet))
        {
            var targetDef = MutationCatalog.Get(targetType);
            string mutName = targetDef?.DisplayName ?? targetType.ToString();
            MessageBox.Show(
                this,
                $"Невозможно выбрать мутацию «{mutName}».\n\nНе выполнены требования:\n{string.Join("\n", unmet)}",
                "Требования мутации не выполнены",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        if (targetType == MutationType.None)
        {
            _session.AppendActionLog("Мутация сброшена.");
            ShowMicroLog("Мутация сброшена");
        }
        else
        {
            var targetDef = MutationCatalog.Get(targetType);
            string name = targetDef?.DisplayName ?? targetType.ToString();
            _session.AppendActionLog($"Выбрана мутация: {name}.");
            ShowMicroLog($"Мутация: {name}");
        }

        RefreshProgressionView();
    }

    private void BtnMutRobot_Click(object? sender, EventArgs e)
    {
        _robotMenu.Items.Clear();
        var current = _session.Player.SelectedMutation;

        MutationType[] robotModels =
        {
            MutationType.RobotEyebot,
            MutationType.RobotHandy,
            MutationType.RobotSentry,
            MutationType.RobotHumanoid
        };

        foreach (var model in robotModels)
        {
            var def = MutationCatalog.Get(model);
            if (def == null) continue;
            var mi = new ToolStripMenuItem(def.ShortButtonLabel)
            {
                Checked = current == model
            };
            var captured = model;
            mi.Click += (_, _) => ApplyMutationSelection(captured);
            _robotMenu.Items.Add(mi);
        }

        if (MutationCatalog.IsRobot(current))
        {
            _robotMenu.Items.Add(new ToolStripSeparator());
            var miClear = new ToolStripMenuItem("Снять мутацию");
            miClear.Click += (_, _) => ApplyMutationSelection(MutationType.None);
            _robotMenu.Items.Add(miClear);
        }

        _theme.ApplyToContextMenu(_robotMenu);
        _robotMenu.Show(_btnMutRobot, new Point(0, _btnMutRobot.Height));
    }

    private void BtnRobotCombatSkill_Click(object? sender, EventArgs e)
    {
        var mutDef = MutationCatalog.Get(_session.Player.SelectedMutation);
        if (mutDef == null || !MutationCatalog.CanPurchaseCombatSkill(_session.Player.SelectedMutation))
            return;

        _robotSkillMenu.Items.Clear();
        var currentSkill = _session.Player.RobotPurchasedCombatSkill;

        foreach (var skId in MutationCatalog.RobotPurchasableCombatSkills)
        {
            string skName = GameCatalog.GetSkill(skId).Name;
            int preVal = BuildOperations.GetPrePurchaseSkillValue(_session.Player, skId);
            bool allowedByModel = !mutDef.CanPurchaseEnergyOnly || skId == SkillId.EnergyWeapons;
            bool underCap = preVal < 200;

            string label = !allowedByModel
                ? $"{skName} (недоступно для этой модели)"
                : $"{skName}: {preVal}% → 300% ({BuildCostCalculator.FormatAmount(GameConstants.RobotCombatSkillCost)})";

            var mi = new ToolStripMenuItem(label)
            {
                Enabled = allowedByModel && underCap,
                Checked = currentSkill == skId
            };
            var captured = skId;
            mi.Click += (_, _) =>
            {
                if (!BuildOperations.TrySetRobotCombatSkill(_session.Player, captured, out var err))
                {
                    if (!string.IsNullOrEmpty(err))
                        MessageBox.Show(this, err, "Боевой скилл робота", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _session.AppendActionLog($"Робот: докуплен боевой навык «{GameCatalog.GetSkill(captured).Name}» до 300%.");
                RefreshProgressionView();
            };
            _robotSkillMenu.Items.Add(mi);
        }

        if (currentSkill.HasValue)
        {
            _robotSkillMenu.Items.Add(new ToolStripSeparator());
            var miClear = new ToolStripMenuItem("Снять покупку боевого навыка");
            miClear.Click += (_, _) =>
            {
                BuildOperations.TrySetRobotCombatSkill(_session.Player, null, out _);
                _session.AppendActionLog("Робот: снята покупка боевого навыка.");
                RefreshProgressionView();
            };
            _robotSkillMenu.Items.Add(miClear);
        }

        _theme.ApplyToContextMenu(_robotSkillMenu);
        _robotSkillMenu.Show(_btnRobotCombatSkill, new Point(0, _btnRobotCombatSkill.Height));
    }

    private void StepLevel(bool isIncrease)
    {
        StopSkillRepeat();
        int interval = _session.Player.SelectedTraits.Contains(TraitId.Skilled)
            ? GameConstants.SkilledPerkInterval
            : GameConstants.DefaultPerkInterval;
        int steps = 1;
        if (_chkStepX3.Checked)
        {
            int cur = _session.Player.Level;
            if (isIncrease)
            {
                int target = Math.Min(GameConstants.MaxLevel, ((cur / interval) + 1) * interval);
                steps = Math.Max(1, target - cur);
            }
            else
            {
                int target = Math.Max(GameConstants.MinLevel, ((cur - 1) / interval) * interval);
                steps = Math.Max(1, cur - target);
            }
        }
        int pendingBefore = _session.Player.PendingPerkPoints;
        bool anyChanged = false;

        for (int i = 0; i < steps; i++)
        {
            bool changed = isIncrease ? _session.LevelUp() : _session.LevelDown();
            if (!changed)
                break;
            anyChanged = true;
        }

        if (!anyChanged)
            return;

        RefreshProgressionView();

        bool gainedPerk = isIncrease && _session.Player.PendingPerkPoints > pendingBefore;
        if (gainedPerk
            && _chkAutoPerkDialog.Checked
            && _session.Player.PendingPerkPoints > 0
            && _session.Player.SelectedPerks.Count < GameConstants.MaxSelectedPerks)
        {
            BtnSelectPerk_Click(this, EventArgs.Empty);
        }
    }

    private void StartSkillRepeat(bool isIncrement)
    {
        var snapshot = _listProgSkillNames.SelectedItems
            .OfType<SkillListItem>()
            .Select(x => x.Id)
            .ToArray();

        if (snapshot.Length == 0)
            return;

        _activeRaiseSkills = snapshot;
        _activeRaiseIncrement = isIncrement;
        _skillRepeatTimer.Interval = InitialDelayMs;

        ApplyOneSkillStep();
        _skillRepeatTimer.Start();
    }

    private void StopSkillRepeat()
    {
        if (!_skillRepeatTimer.Enabled && _activeRaiseSkills == null)
            return;

        _skillRepeatTimer.Stop();
        _activeRaiseSkills = null;
        RefreshProgressionView();
    }

    private void SkillRepeatTimer_Tick(object? sender, EventArgs e)
    {
        if (_activeRaiseSkills == null)
        {
            _skillRepeatTimer.Stop();
            return;
        }

        ApplyOneSkillStep();
        if (_skillRepeatTimer.Interval > MinDelayMs)
            _skillRepeatTimer.Interval = Math.Max(MinDelayMs, _skillRepeatTimer.Interval - DelayStepMs);
    }

    private void ApplyOneSkillStep()
    {
        if (_activeRaiseSkills == null)
            return;

        bool anyChanged = false;
        for (int i = 0; i < _activeRaiseSkills.Length; i++)
        {
            var skillId = _activeRaiseSkills[i];
            if (_activeRaiseIncrement)
            {
                if (BuildOperations.RaiseSkill(_session.Player, skillId))
                    anyChanged = true;
            }
            else
            {
                int floor = _session.GetSkillFloorForCurrentLevel(skillId);
                if (BuildOperations.LowerSkill(_session.Player, skillId, floor))
                    anyChanged = true;
            }
        }

        if (anyChanged)
        {
            var computed = _session.Computed;
            for (int i = 0; i < _activeRaiseSkills.Length; i++)
            {
                int idx = (int)_activeRaiseSkills[i];
                _listProgSkillValues.Items[idx] = $"{computed.EffectiveSkills[idx]}%";
            }
            _listProgSkillNames.Invalidate();
            _txtFreeSkillPoints.Text = _session.Player.FreeSkillPoints.ToString();

            foreach (var (id, _, isPercent) in ParamLabels)
            {
                int val = computed.GetParam(id);
                var box = _progParamBoxes[id];
                box.Text = FormatParamValue(id, val, isPercent);
                ApplyParamBoxStyle(box, computed.GetParamModifier(id), computed.DrugModifiedParams[(int)id]);
            }
        }
    }

    private void BtnSelectPerk_Click(object? sender, EventArgs e)
    {
        if (_session.Player.PendingPerkPoints <= 0)
            return;

        using var perkDialog = new PerkSelectForm(_session, _theme, RefreshProgressionView, Height, _settings.IgnoreQuestRequirements);
        if (perkDialog.ShowDialog(this) != DialogResult.OK || !perkDialog.SelectedPerkId.HasValue)
            return;

        int perkId = perkDialog.SelectedPerkId.Value;
        var perk = PerkCatalog.GetById(perkId);
        SkillId? extraTag = null;

        if (perk.IsExtraTag)
        {
            using var tagDialog = new SkillTagSelectForm(_session.Player, _theme);
            if (tagDialog.ShowDialog(this) != DialogResult.OK || !tagDialog.SelectedSkillId.HasValue)
                return;
            extraTag = tagDialog.SelectedSkillId.Value;
        }

        if (!_session.TrySelectPerk(perkId, extraTag, out var error))
        {
            MessageBox.Show(this, error ?? "Не удалось применить перк.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        RefreshProgressionView();
    }

    private void BtnReadAllBooks_Click(object? sender, EventArgs e)
    {
        int total = BuildOperations.ReadAllBooks(_session.Player);
        if (total > 0)
        {
            ShowMicroLog($"Книги: +{total}%");
            RefreshProgressionView();
        }
        else
        {
            ShowMicroLog("Все доступные книги уже прочитаны");
        }
    }

    private void BtnReadSelectedBooks_Click(object? sender, EventArgs e)
    {
        var selectedSkills = _listProgSkillNames.SelectedItems
            .OfType<SkillListItem>()
            .Select(x => x.Id)
            .ToList();

        if (selectedSkills.Count == 0)
        {
            MessageBox.Show(this, "Выделите один или несколько навыков в списке справа сверху.", "Книги навыков", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int total = BuildOperations.ReadMaxBooksForSkills(_session.Player, selectedSkills);
        if (total > 0)
        {
            ShowMicroLog($"Книги (выделенные): +{total}%");
            RefreshProgressionView();
        }
        else
        {
            ShowMicroLog("Для выбранных навыков книги уже прочитаны");
        }
    }

    private void BtnResetBooks_Click(object? sender, EventArgs e)
    {
        if (_session.Player.TotalBooksRead == 0)
        {
            ShowMicroLog("Книг для сброса нет");
            return;
        }

        BuildOperations.ResetBooks(_session.Player);
        _session.AppendActionLog("Прочитанные книги сброшены.");
        ShowMicroLog("Книги сброшены");
        RefreshProgressionView();
    }

    private void BtnSelectBooks_Click(object? sender, EventArgs e)
    {
        using var dlg = new BookSelectForm(_session, _theme, RefreshProgressionView, ShowMicroLog);
        dlg.ShowDialog(this);
    }

    private void BtnAllChips_Click(object? sender, EventArgs e)
    {
        if (_session.Player.SelectedMutation != MutationType.None)
        {
            MessageBox.Show(this, "После мутации нельзя устанавливать новые импланты.\nУже установленные импланты остаются активными.", "Импланты заблокированы", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_session.Player.Level < GameConstants.MaxLevel)
        {
            MessageBox.Show(this, $"Импланты доступны с {GameConstants.MaxLevel} уровня.", "Информация", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        int added = BuildOperations.ApplyAllChips(_session.Player);
        if (added > 0)
        {
            ShowMicroLog(added == 1 ? "Установлен имплант" : $"Установлено имплантов: {added}");
            RefreshProgressionView();
        }
        else
        {
            ShowMicroLog("Все импланты уже установлены");
        }
    }

    private void BtnChips_Click(object? sender, EventArgs e)
    {
        if (_session.Player.Level < GameConstants.MaxLevel)
        {
            MessageBox.Show(this, $"Импланты доступны с {GameConstants.MaxLevel} уровня.", "Информация", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new ChipSelectForm(_session, _theme, RefreshProgressionView, ShowMicroLog);
        dlg.ShowDialog(this);
    }

    private void BtnQuests_Click(object? sender, EventArgs e)
    {
        using var dlg = new QuestSelectForm(_session, _theme, RefreshProgressionView, _settings.IgnoreQuestRequirements, ShowMicroLog);
        dlg.ShowDialog(this);
    }

    private void BtnRadioQuests_Click(object? sender, EventArgs e)
    {
        using var dlg = new RadioQuestSelectForm(_session, _theme, RefreshProgressionView, Height, ShowMicroLog);
        dlg.ShowDialog(this);
    }

    private void BtnToggleDrugs_Click(object? sender, EventArgs e)
    {
        if (_session.Player.Level < GameConstants.MaxLevel)
            return;

        _drugsVisible = !_drugsVisible;
        if (_drugsVisible)
        {
            _session.Drugs.Active = true;
            if (_session.Player.SelectedMutation == MutationType.Ghoul && _session.Drugs.GetCount(DrugCatalog.JetId) == 0)
                _session.Drugs.SetCount(DrugCatalog.JetId, 1);
            ClampDrugOverlayToLimit();
        }
        else
        {
            _session.Drugs.Active = false;
            _session.Drugs.Clear();
        }

        UpdateChromeLayout();
        RefreshProgressionView();
    }

    private void StepDrugCount(string drugId, int delta)
    {
        if (!_session.Drugs.Active || _session.Player.Level < GameConstants.MaxLevel)
            return;

        if (!DrugCatalog.TryGet(drugId, out var def) || def == null || def.IsPhoenixToggle)
            return;

        int current = _session.Drugs.GetCount(drugId);
        int limit = DrugOverlayState.GetDrugLimit(_session.Player);
        int used = _session.Drugs.TotalDrugDoses;

        if (delta > 0)
        {
            if (def.CountsTowardLimit)
            {
                if (used >= limit)
                    return;
            }
            else if (def.MaxDoses > 0 && current >= def.MaxDoses)
            {
                return;
            }
            _session.Drugs.SetCount(drugId, current + 1);
        }
        else if (delta < 0)
        {
            if (current <= 0)
                return;
            _session.Drugs.SetCount(drugId, current - 1);
        }

        RefreshProgressionView();
    }

    private void ClampDrugOverlayToLimit()
    {
        int limit = DrugOverlayState.GetDrugLimit(_session.Player);
        int excess = _session.Drugs.TotalDrugDoses - limit;
        if (excess > 0)
        {
            for (int i = DrugCatalog.All.Count - 1; i >= 0 && excess > 0; i--)
            {
                var drug = DrugCatalog.All[i];
                if (drug.IsPhoenixToggle || !drug.CountsTowardLimit) continue;
                int cnt = _session.Drugs.GetCount(drug.Id);
                if (cnt <= 0) continue;
                int take = Math.Min(cnt, excess);
                _session.Drugs.SetCount(drug.Id, cnt - take);
                excess -= take;
            }
        }

        for (int i = 0; i < DrugCatalog.All.Count; i++)
        {
            var drug = DrugCatalog.All[i];
            if (drug.IsPhoenixToggle || drug.CountsTowardLimit || drug.MaxDoses <= 0) continue;
            int cnt = _session.Drugs.GetCount(drug.Id);
            if (cnt > drug.MaxDoses)
                _session.Drugs.SetCount(drug.Id, drug.MaxDoses);
        }
    }

    private void RefreshDrugsPanelUi()
    {
        int limit = DrugOverlayState.GetDrugLimit(_session.Player);
        int used = _session.Drugs.TotalDrugDoses;
        _lblDrugsLimit.Text = $"Дозы: {used} / {limit}";
        _btnDrugs.Text = _drugsVisible ? "Скрыть" : "Наркота";

        Color nonLimitedTint = _theme.Mode == ThemeMode.Light
            ? Color.FromArgb(52, 101, 194)
            : Color.FromArgb(125, 175, 248);

        _syncingUi = true;
        try
        {
            _chkPhoenix.Checked = _session.Drugs.PhoenixActive;
        }
        finally
        {
            _syncingUi = false;
        }

        foreach (var (drugId, ctrls) in _drugRowControls)
        {
            bool countsTowardLimit = true;
            int maxDoses = 0;
            if (DrugCatalog.TryGet(drugId, out var def) && def != null)
            {
                countsTowardLimit = def.CountsTowardLimit;
                maxDoses = def.MaxDoses;
            }

            int cnt = _session.Drugs.GetCount(drugId);
            ctrls.NameLabel.ForeColor = countsTowardLimit ? _theme.ForePrimary : nonLimitedTint;
            ctrls.CountLabel.Text = cnt.ToString();
            ctrls.CountLabel.ForeColor = cnt > 0 ? _theme.DrugModifiedFore : _theme.ForePrimary;
            ctrls.MinusBtn.Enabled = _drugsVisible && cnt > 0;
            ctrls.PlusBtn.Enabled = _drugsVisible && (countsTowardLimit ? used < limit : (maxDoses <= 0 || cnt < maxDoses));
        }
        _btnDrugsClear.Enabled = _drugsVisible && (_session.Drugs.PhoenixActive || _session.Drugs.DrugCounts.Count > 0);
        RefreshDrugsInfoText();
    }

    private void RefreshDrugsInfoText()
    {
        _txtDrugsInfo.BackColor = _theme.WindowBack;
        _txtDrugsInfo.Clear();

        var durationGroups = new SortedDictionary<int, List<string>>();
        var withdrawalTotals = new Dictionary<(string Label, bool IsPercent), int>();
        var withdrawalOrder = new List<(string Label, bool IsPercent)>();

        for (int i = 0; i < DrugCatalog.All.Count; i++)
        {
            var drug = DrugCatalog.All[i];
            if (drug.IsPhoenixToggle)
                continue;
            int cnt = _session.Drugs.GetCount(drug.Id);
            if (cnt <= 0)
                continue;

            if (drug.DurationSeconds > 0)
            {
                if (!durationGroups.TryGetValue(drug.DurationSeconds, out var names))
                {
                    names = new List<string>();
                    durationGroups[drug.DurationSeconds] = names;
                }
                names.Add(cnt > 1 ? $"{drug.Name} ×{cnt}" : drug.Name);
            }

            if (drug.WithdrawalEffects != null)
            {
                foreach (var w in drug.WithdrawalEffects)
                {
                    var key = (w.Label, w.IsPercent);
                    if (!withdrawalTotals.ContainsKey(key))
                    {
                        withdrawalTotals[key] = 0;
                        withdrawalOrder.Add(key);
                    }
                    withdrawalTotals[key] += w.Delta * cnt;
                }
            }
        }

        if (durationGroups.Count == 0 && withdrawalOrder.Count == 0)
            return;

        using var boldFont = new Font(_txtDrugsInfo.Font, FontStyle.Bold);
        using var regFont = new Font(_txtDrugsInfo.Font, FontStyle.Regular);

        if (durationGroups.Count > 0)
        {
            _txtDrugsInfo.SelectionFont = boldFont;
            _txtDrugsInfo.SelectionColor = _theme.ForePrimary;
            _txtDrugsInfo.AppendText("Длительность:\n");

            foreach (var (sec, names) in durationGroups)
            {
                string durText = sec % 60 == 0 ? $"{sec / 60} мин." : $"{sec} сек.";
                _txtDrugsInfo.SelectionFont = boldFont;
                _txtDrugsInfo.SelectionColor = _theme.ForePrimary;
                _txtDrugsInfo.AppendText($"{durText}: ");
                _txtDrugsInfo.SelectionFont = regFont;
                _txtDrugsInfo.SelectionColor = _theme.ForeSecondary;
                _txtDrugsInfo.AppendText($"{string.Join(", ", names)}\n");
            }
        }

        var nonZeroWithdrawals = withdrawalOrder
            .Select(k => (Key: k, Value: withdrawalTotals[k]))
            .Where(x => x.Value != 0)
            .OrderBy(x => x.Value >= 0 ? 1 : 0) // debuffs first
            .ToList();

        if (nonZeroWithdrawals.Count > 0)
        {
            if (_txtDrugsInfo.TextLength > 0)
                _txtDrugsInfo.AppendText("\n");

            _txtDrugsInfo.SelectionFont = boldFont;
            _txtDrugsInfo.SelectionColor = _theme.ForePrimary;
            _txtDrugsInfo.AppendText("Откат:\n");

            foreach (var (key, val) in nonZeroWithdrawals)
            {
                string sign = val > 0 ? "+" : "−";
                string absVal = Math.Abs(val).ToString();
                string pct = key.IsPercent ? "%" : string.Empty;
                _txtDrugsInfo.SelectionFont = regFont;
                _txtDrugsInfo.SelectionColor = val < 0 ? _theme.DangerText : _theme.SuccessText;
                _txtDrugsInfo.AppendText($"{key.Label}: {sign}{absVal}{pct}\n");
            }
        }

        _txtDrugsInfo.SelectionStart = 0;
        _txtDrugsInfo.ScrollToCaret();
    }

    private void UpdateChromeLayout()
    {
        int leftOffset = _drugsVisible ? DrugsPanelWidth + DrugsPanelGap : 0;
        int deltaLeft = leftOffset - _appliedLeftOffset;
        int newClientWidth = 876 + leftOffset + (_logVisible ? 376 : 0);
        int widthChrome = Math.Max(0, Width - ClientSize.Width);

        SuspendLayout();
        try
        {
            _drugsPanel.Visible = _drugsVisible;
            _btnDrugs.Location = new Point(8, 6);
            _btnOptions.Location = new Point(106 + leftOffset, 6);
            _btnPerksRef.Location = new Point(180 + leftOffset, 6);
            _btnHelp.Location = new Point(252 + leftOffset, 6);
            _btnScreenshot.Location = new Point(330 + leftOffset, 6);
            _btnSave.Location = new Point(424 + leftOffset, 6);
            _btnLoad.Location = new Point(518 + leftOffset, 6);
            _btnToggleTheme.Location = new Point(612 + leftOffset, 6);
            _btnToggleLog.Location = new Point(738 + leftOffset, 6);
            _mainTab.Location = new Point(8 + leftOffset, 36);
            _barcodeStrip.Location = new Point(8 + leftOffset, 746);
            _logPanel.Location = new Point(876 + leftOffset, 36);
            _logPanel.Visible = _logVisible;

            if (deltaLeft > 0 && IsHandleCreated)
            {
                var wa = Screen.FromControl(this).WorkingArea;
                int desiredLeft = Math.Max(wa.Left, Left - deltaLeft);
                _leftShiftApplied = Left - desiredLeft;
                SetBounds(desiredLeft, Top, newClientWidth + widthChrome, Height);
            }
            else if (deltaLeft < 0 && IsHandleCreated)
            {
                int restoreShift = _leftShiftApplied;
                _leftShiftApplied = 0;
                SetBounds(Left + restoreShift, Top, newClientWidth + widthChrome, Height);
            }
            else
            {
                ClientSize = new Size(newClientWidth, 762);
            }

            _appliedLeftOffset = leftOffset;
        }
        finally
        {
            ResumeLayout(true);
        }
        UpdateWindowTitle();
    }

    private void BtnToggleLog_Click(object? sender, EventArgs e)
    {
        _logVisible = !_logVisible;
        _btnToggleLog.Text = _logVisible ? "Скрыть лог" : "Отображать лог";
        UpdateChromeLayout();
    }

    private void ResetProgressionConfirmed()
    {
        StopSkillRepeat();
        _session.ResetProgressionKeepCreation();
        CloseDrugsPanel();
        _session.AppendActionLog("Прокачка сброшена к уровню 1.");
        ShowMicroLog("Прокачка сброшена");
        RefreshProgressionView();
    }

    private void ResetAllConfirmed()
    {
        StopSkillRepeat();
        _session.ResetAll();
        CloseDrugsPanel();
        _session.ActionLogs.Clear();
        _session.AppendActionLog("Создан новый персонаж.");
        ShowMicroLog("Создан новый персонаж");
        _mainTab.SelectedTab = _tabCreation;
        SyncCreationSelectorsFromState();
        RefreshCreationView();
        RefreshProgressionView();
    }

    private void SaveBuild()
    {
        StopSkillRepeat();
        if (_settings.UseBuildCode)
        {
            string code = BuildCodeCodec.Encode(_session.Player);
            bool copied = false;
            try
            {
                Clipboard.SetText(code);
                copied = true;
            }
            catch (ExternalException)
            {
                copied = false;
            }

            _session.AppendActionLog(copied
                ? "Код билда сохранен в буфер обмена."
                : "Не удалось скопировать код билда в буфер обмена.");
            RefreshActionLogView();
            BuildCodeForm.ShowSaveDialog(this, _theme, code, copied);
            return;
        }

        string defaultPngName = "character.png";
        if (_settings.NoBuildCodeFilename)
        {
            try
            {
                defaultPngName = BuildFileNameHelper.BuildDescriptiveFileName(_session.Player, _session.Computed, ".png");
            }
            catch
            {
                defaultPngName = "character.png";
            }
        }
        else
        {
            try
            {
                string autoCode = BuildCodeCodec.Encode(_session.Player);
                if (!string.IsNullOrWhiteSpace(autoCode))
                    defaultPngName = $"{autoCode}.png";
            }
            catch
            {
                defaultPngName = "character.png";
            }
        }

        using var dlg = new SaveFileDialog
        {
            FileName = defaultPngName,
            DefaultExt = ".png",
            InitialDirectory = Environment.CurrentDirectory,
            Filter = "PNG изображения с билдом (*.png)|*.png"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            _session.UpdateCurrentLevelLog();
            RefreshBarcodeStrip();
            using var bitmap = CaptureClientBitmap();
            if (bitmap == null)
                return;

            if (File.Exists(dlg.FileName))
                TryGrantFullAccess(dlg.FileName);

            using var pngStream = new MemoryStream();
            bitmap.Save(pngStream, ImageFormat.Png);
            if (_settings.DisableBarcode)
            {
                BuildSerializer.SaveToPngFile(dlg.FileName, pngStream.ToArray(), _session);
                TryGrantFullAccess(dlg.FileName);
                _session.AppendActionLog("Билд успешно сохранён в PNG.");
            }
            else
            {
                BuildSerializer.SaveRawImageFile(dlg.FileName, pngStream.ToArray());
                TryGrantFullAccess(dlg.FileName);
                _session.AppendActionLog("Билд успешно сохранён в PNG (бар-код без метаданных).");
            }
            RefreshActionLogView();
        }
        catch (Exception ex)
        {
            _session.AppendActionLog("Ошибка сохранения билда.");
            RefreshActionLogView();
            MessageBox.Show(this, $"Не удалось сохранить билд:\n{ex.Message}", "Ошибка сохранения", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void TryGrantFullAccess(string filePath)
    {
        if (!OperatingSystem.IsWindows() || string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return;

        try
        {
            var info = new FileInfo(filePath);
            var security = new FileSecurity();
            security.SetAccessRuleProtection(isProtected: false, preserveInheritance: true);

            void AddFullControl(SecurityIdentifier? sid)
            {
                if (sid == null) return;
                security.AddAccessRule(new FileSystemAccessRule(
                    sid,
                    FileSystemRights.FullControl,
                    AccessControlType.Allow));
            }

            AddFullControl(new SecurityIdentifier(WellKnownSidType.WorldSid, null));
            AddFullControl(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null));
            AddFullControl(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
            AddFullControl(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null));
            using var currentIdentity = WindowsIdentity.GetCurrent();
            AddFullControl(currentIdentity.User);

            FileSystemAclExtensions.SetAccessControl(info, security);
        }
        catch
        {
            // Ignore ACL errors on non-NTFS volumes (e.g., FAT32/exFAT/network shares).
        }
    }

    private static BuildBarcodeDecodeResult TryLoadBuildFromImageBarcode(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var rawImg = Image.FromStream(fs, useEmbeddedColorManagement: false, validateImageData: false);
            using var bmp = new Bitmap(rawImg.Width, rawImg.Height, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(bmp))
                g.DrawImageUnscaled(rawImg, 0, 0);

            var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                int byteCount = Math.Abs(data.Stride) * bmp.Height;
                byte[] buffer = new byte[byteCount];
                Marshal.Copy(data.Scan0, buffer, 0, byteCount);
                return BuildBarcodeCodec.TryDecodeFromBgra32(buffer, bmp.Width, bmp.Height, data.Stride);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }
        catch (Exception ex)
        {
            return new BuildBarcodeDecodeResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    private void OpenBuild()
    {
        StopSkillRepeat();
        if (_settings.UseBuildCode)
        {
            CharacterBuildState? decodedState = null;
            string? entered = BuildCodeForm.ShowLoadDialog(this, _theme, input =>
            {
                if (BuildCodeCodec.TryDecode(input, out var state, out var error) && state != null)
                {
                    decodedState = state;
                    return (true, null);
                }
                return (false, error ?? "Некорректный код билда.");
            });

            if (entered == null || decodedState == null)
                return;

            var baseline = new CharacterBuildState
            {
                BaseStats = (int[])decodedState.BaseStats.Clone(),
                FreeStatPoints = decodedState.FreeStatPoints,
                SelectedTraits = new List<TraitId>(decodedState.SelectedTraits),
                InitialTaggedSkills = new List<SkillId>(decodedState.InitialTaggedSkills),
                ProgressionStarted = decodedState.ProgressionStarted
            };
            var progress = new CharacterBuildState?[BuildSession.SnapshotArrayLength];
            progress[0] = baseline;
            if (decodedState.ProgressionStarted)
                progress[decodedState.Level] = decodedState.DeepClone();

            _session.ReplaceValidatedState(decodedState, progress);
            CloseDrugsPanel();
            _session.AppendActionLog("Билд успешно загружен из кода.");
            SyncCreationSelectorsFromState();
            RefreshCreationView();
            RefreshProgressionView();
            _mainTab.SelectedTab = _session.Player.ProgressionStarted ? _tabProgression : _tabCreation;
            return;
        }

        using var dlg = new OpenFileDialog
        {
            DefaultExt = ".png",
            CheckFileExists = true,
            InitialDirectory = Environment.CurrentDirectory,
            Filter = "Изображения с билдом (*.png;*.jpg;*.jpeg;*.gif;*.bmp)|*.png;*.jpg;*.jpeg;*.gif;*.bmp|Все файлы (*.*)|*.*"
        };

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        if (string.Equals(Path.GetExtension(dlg.FileName), ".webp", StringComparison.OrdinalIgnoreCase))
        {
            const string webpMsg = "Формат WebP не поддерживается напрямую в этой версии программы. Пересохраните изображение в PNG или JPG и попробуйте снова.";
            _session.AppendActionLog(webpMsg);
            RefreshActionLogView();
            MessageBox.Show(this, webpMsg, "Ошибка загрузки", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var result = BuildSerializer.LoadFromPngFile(dlg.FileName);
        if (result.Success && result.Player != null && result.Progress != null)
        {
            _session.ReplaceValidatedState(result.Player, result.Progress, result.ActionLogs);
            CloseDrugsPanel();
            _session.AppendActionLog("Билд успешно загружен.");
            SyncCreationSelectorsFromState();
            RefreshCreationView();
            RefreshProgressionView();
            _mainTab.SelectedTab = _session.Player.ProgressionStarted ? _tabProgression : _tabCreation;
            return;
        }

        var barcodeResult = TryLoadBuildFromImageBarcode(dlg.FileName);
        if (barcodeResult.Success && barcodeResult.Player != null)
        {
            var decodedState = barcodeResult.Player;
            var baseline = new CharacterBuildState
            {
                BaseStats = (int[])decodedState.BaseStats.Clone(),
                FreeStatPoints = decodedState.FreeStatPoints,
                SelectedTraits = new List<TraitId>(decodedState.SelectedTraits),
                InitialTaggedSkills = new List<SkillId>(decodedState.InitialTaggedSkills),
                ProgressionStarted = decodedState.ProgressionStarted
            };
            var progress = new CharacterBuildState?[BuildSession.SnapshotArrayLength];
            progress[0] = baseline;
            if (decodedState.ProgressionStarted)
                progress[decodedState.Level] = decodedState.DeepClone();

            _session.ReplaceValidatedState(decodedState, progress, barcodeResult.ActionLogs);
            CloseDrugsPanel();
            string logSuffix = barcodeResult.CorrectedBytes > 0
                ? $" (восстановлено байт: {barcodeResult.CorrectedBytes})"
                : string.Empty;
            _session.AppendActionLog($"Билд успешно загружен из бар-кода{logSuffix}.");
            SyncCreationSelectorsFromState();
            RefreshCreationView();
            RefreshProgressionView();
            _mainTab.SelectedTab = _session.Player.ProgressionStarted ? _tabProgression : _tabCreation;
            return;
        }

        _session.AppendActionLog(BuildSerializer.InvalidBuildImageMessage);
        RefreshActionLogView();
        MessageBox.Show(this, BuildSerializer.InvalidBuildImageMessage, "Ошибка загрузки", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private Bitmap? CaptureClientBitmap()
    {
        var size = ClientSize;
        if (size.Width <= 0 || size.Height <= 0)
            return null;

        Update();
        var bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            bool captured;
            IntPtr hdc = g.GetHdc();
            try
            {
                captured = PrintWindow(Handle, hdc, PwClientOnly | PwRenderFullContent);
            }
            finally
            {
                g.ReleaseHdc(hdc);
            }

            if (!captured)
            {
                var screenOrigin = PointToScreen(Point.Empty);
                g.CopyFromScreen(screenOrigin, Point.Empty, size);
            }
        }
        return bitmap;
    }

    private void CopyScreenshotToClipboard()
    {
        StopSkillRepeat();
        try
        {
            using var bitmap = CaptureClientBitmap();
            if (bitmap == null)
                return;

            Clipboard.SetImage(bitmap);
            _session.AppendActionLog("Скриншот скопирован в буфер обмена.");
            RefreshActionLogView();
        }
        catch (ExternalException)
        {
            _session.AppendActionLog("Не удалось скопировать: буфер обмена занят.");
            RefreshActionLogView();
            MessageBox.Show(this, "Не удалось поместить скриншот в буфер обмена — возможно, он занят другим приложением.", "Скриншот", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            _session.AppendActionLog("Ошибка создания скриншота.");
            RefreshActionLogView();
            MessageBox.Show(this, $"Не удалось создать скриншот:\n{ex.Message}", "Скриншот", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
