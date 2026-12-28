using FOCalcNext.App.Theming;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.App.Forms;

public sealed class RadioQuestSelectForm : Form
{
    private sealed record RadioRowItem(bool IsHeader, string Text, RadioQuestDefinition? Quest)
    {
        public override string ToString() => Text;
    }

    private sealed record PurchasedRowItem(bool IsHeader, string Text, PurchasedBonusDefinition? Bonus)
    {
        public override string ToString() => Text;
    }

    private readonly BuildSession _session;
    private readonly AppTheme _theme;
    private readonly Action _onChanged;
    private readonly Action<string>? _onMicroLog;

    private readonly TabControl _tabs = new();
    private readonly TabPage _tabPurchased = new("Покупные радиоквесты");
    private readonly TabPage _tabRegular = new("Обычные радиоквесты");

    // Tab 1: Purchased bonuses
    private readonly ListBox _listPurchased = new();
    private readonly GroupBox _grpRepeatable = new();
    private readonly Label _lblRepairValue = new();
    private readonly Label _lblRepairBlocker = new();
    private readonly Button _btnRepairMinus = new();
    private readonly Button _btnRepairPlus = new();
    private readonly Label _lblLockpickValue = new();
    private readonly Label _lblLockpickBlocker = new();
    private readonly Button _btnLockpickMinus = new();
    private readonly Button _btnLockpickPlus = new();
    private readonly RichTextBox _txtPurchasedDescription = new();
    private readonly Label _lblPurchasedSummary = new();
    private readonly Button _btnPurchasedApply = new();
    private readonly Button _btnPurchasedRemove = new();
    private readonly Button _btnPurchasedClose = new();
    private bool _syncingPurchasedSelection;
    private HashSet<string> _previousPurchasedSelectedIds = new(StringComparer.Ordinal);

    // Tab 2: Regular radio quests
    private readonly ListBox _listItems = new();
    private readonly GroupBox _grpRegularRepeatable = new();
    private readonly Label _lblRegRepairValue = new();
    private readonly Label _lblRegRepairBlocker = new();
    private readonly Button _btnRegRepairMinus = new();
    private readonly Button _btnRegRepairPlus = new();
    private readonly Label _lblRegLockpickValue = new();
    private readonly Label _lblRegLockpickBlocker = new();
    private readonly Button _btnRegLockpickMinus = new();
    private readonly Button _btnRegLockpickPlus = new();
    private readonly Label _lblRegOutdoorsmanValue = new();
    private readonly Label _lblRegOutdoorsmanBlocker = new();
    private readonly Button _btnRegOutdoorsmanMinus = new();
    private readonly Button _btnRegOutdoorsmanPlus = new();
    private readonly RichTextBox _txtDescription = new();
    private readonly Label _lblSummary = new();
    private readonly Button _btnApply = new();
    private readonly Button _btnRemove = new();
    private readonly Button _btnClose = new();
    private bool _syncingSelection;
    private HashSet<string> _previousSelectedIds = new(StringComparer.Ordinal);

    private readonly int _initialPurchasedRepairSteps;
    private readonly int _initialPurchasedLockpickSteps;
    private readonly int _initialRadioRepairSteps;
    private readonly int _initialRadioLockpickSteps;
    private readonly int _initialRadioOutdoorsmanSteps;

    public RadioQuestSelectForm(
        BuildSession session,
        AppTheme theme,
        Action onChanged,
        int targetFormHeight = 640,
        Action<string>? onMicroLog = null)
    {
        _session = session;
        _theme = theme;
        _onChanged = onChanged;
        _onMicroLog = onMicroLog;
        _initialPurchasedRepairSteps = session.Player.PurchasedRepairSteps;
        _initialPurchasedLockpickSteps = session.Player.PurchasedLockpickSteps;
        _initialRadioRepairSteps = session.Player.RadioRepairSteps;
        _initialRadioLockpickSteps = session.Player.RadioLockpickSteps;
        _initialRadioOutdoorsmanSteps = session.Player.RadioOutdoorsmanSteps;

        Text = "Радиоквесты и покупные бонусы";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9.25f);

        int workingHeight = Screen.PrimaryScreen?.WorkingArea.Height ?? 800;
        int desiredHeight = Math.Clamp(targetFormHeight, 580, Math.Max(580, workingHeight - 40));
        int frameOverhead = 39;
        int clientHeight = Math.Max(540, desiredHeight - frameOverhead);
        ClientSize = new Size(684, clientHeight);

        BuildLayout(clientHeight);
        _theme.ApplyToForm(this);
        PopulatePurchasedItems();
        PopulateRegularItems();
        UpdateRepeatableControls();
        UpdateRegularRepeatableControls();
        _tabs.SelectedTab = _tabPurchased; // Default to "Покупные радиоквесты"
    }

    private bool HasPurchasedRepeatableChanges() =>
        _session.Player.PurchasedRepairSteps != _initialPurchasedRepairSteps
        || _session.Player.PurchasedLockpickSteps != _initialPurchasedLockpickSteps;

    private bool HasRegularRepeatableChanges() =>
        _session.Player.RadioRepairSteps != _initialRadioRepairSteps
        || _session.Player.RadioLockpickSteps != _initialRadioLockpickSteps
        || _session.Player.RadioOutdoorsmanSteps != _initialRadioOutdoorsmanSteps;

    private void BuildLayout(int clientHeight)
    {
        _tabs.Location = new Point(8, 8);
        _tabs.Size = new Size(668, clientHeight - 16);
        _tabs.Controls.Add(_tabPurchased);
        _tabs.Controls.Add(_tabRegular);
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            CancelButton = _tabs.SelectedTab == _tabPurchased ? _btnPurchasedClose : _btnClose;
            UpdatePurchasedDetailsAndButtons();
            UpdateRepeatableControls();
            UpdateRegularRepeatableControls();
            UpdateRegularDetailsAndButtons();
            _listPurchased.Invalidate();
            _listItems.Invalidate();
        };

        int pageH = _tabs.Size.Height - 32;
        BuildPurchasedTab(pageH);
        BuildRegularTab(pageH);

        Controls.Add(_tabs);
        CancelButton = _btnPurchasedClose;
    }

    private void BuildPurchasedTab(int pageHeight)
    {
        int listWidth = 372;
        int repeatHeight = 96;
        int listHeight = Math.Max(310, pageHeight - repeatHeight - 28);
        int rightX = 392;
        int rightWidth = 260;
        int btnCloseY = pageHeight - 42;
        int btnActionY = btnCloseY - 38;
        int summaryY = btnActionY - 24;
        int descHeight = Math.Max(220, summaryY - 16);

        _listPurchased.Location = new Point(10, 10);
        _listPurchased.Size = new Size(listWidth, listHeight);
        _listPurchased.IntegralHeight = false;
        _listPurchased.SelectionMode = SelectionMode.MultiSimple;
        _listPurchased.DrawMode = DrawMode.OwnerDrawFixed;
        _listPurchased.ItemHeight = 23;
        _listPurchased.DrawItem += ListPurchased_DrawItem;
        _listPurchased.SelectedIndexChanged += ListPurchased_SelectedIndexChanged;

        _grpRepeatable.Text = "Ремонт и Взлом (+50 за шаг, 500 000/шаг, до 300%)";
        _grpRepeatable.Location = new Point(10, 16 + listHeight);
        _grpRepeatable.Size = new Size(listWidth, repeatHeight);

        var lblRepairName = new Label
        {
            Text = "Ремонт:",
            Location = new Point(10, 26),
            Size = new Size(64, 24),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        _lblRepairValue.Location = new Point(76, 26);
        _lblRepairValue.Size = new Size(92, 24);
        _lblRepairValue.TextAlign = ContentAlignment.MiddleLeft;
        _lblRepairBlocker.Location = new Point(170, 26);
        _lblRepairBlocker.Size = new Size(124, 24);
        _lblRepairBlocker.TextAlign = ContentAlignment.MiddleRight;
        _lblRepairBlocker.Font = new Font("Segoe UI", 8.25f);
        _lblRepairBlocker.Tag = "warning";
        _btnRepairMinus.Text = "−";
        _btnRepairMinus.Location = new Point(298, 24);
        _btnRepairMinus.Size = new Size(30, 26);
        _btnRepairMinus.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        _btnRepairMinus.Click += (_, _) => StepRepeatableSkill(SkillId.Repair, -1);
        _btnRepairPlus.Text = "+";
        _btnRepairPlus.Location = new Point(332, 24);
        _btnRepairPlus.Size = new Size(30, 26);
        _btnRepairPlus.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        _btnRepairPlus.Click += (_, _) => StepRepeatableSkill(SkillId.Repair, +1);

        var lblLockpickName = new Label
        {
            Text = "Взлом:",
            Location = new Point(10, 58),
            Size = new Size(64, 24),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };
        _lblLockpickValue.Location = new Point(76, 58);
        _lblLockpickValue.Size = new Size(92, 24);
        _lblLockpickValue.TextAlign = ContentAlignment.MiddleLeft;
        _lblLockpickBlocker.Location = new Point(170, 58);
        _lblLockpickBlocker.Size = new Size(124, 24);
        _lblLockpickBlocker.TextAlign = ContentAlignment.MiddleRight;
        _lblLockpickBlocker.Font = new Font("Segoe UI", 8.25f);
        _lblLockpickBlocker.Tag = "warning";
        _btnLockpickMinus.Text = "−";
        _btnLockpickMinus.Location = new Point(298, 56);
        _btnLockpickMinus.Size = new Size(30, 26);
        _btnLockpickMinus.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        _btnLockpickMinus.Click += (_, _) => StepRepeatableSkill(SkillId.Lockpick, -1);
        _btnLockpickPlus.Text = "+";
        _btnLockpickPlus.Location = new Point(332, 56);
        _btnLockpickPlus.Size = new Size(30, 26);
        _btnLockpickPlus.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        _btnLockpickPlus.Click += (_, _) => StepRepeatableSkill(SkillId.Lockpick, +1);

        _grpRepeatable.Controls.AddRange(new Control[]
        {
            lblRepairName, _lblRepairValue, _lblRepairBlocker, _btnRepairMinus, _btnRepairPlus,
            lblLockpickName, _lblLockpickValue, _lblLockpickBlocker, _btnLockpickMinus, _btnLockpickPlus
        });

        _txtPurchasedDescription.Location = new Point(rightX, 10);
        _txtPurchasedDescription.Size = new Size(rightWidth, descHeight);
        _txtPurchasedDescription.ReadOnly = true;
        _txtPurchasedDescription.WordWrap = true;
        _txtPurchasedDescription.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtPurchasedDescription.DetectUrls = false;
        _txtPurchasedDescription.Font = new Font("Segoe UI", 9.5f);

        _lblPurchasedSummary.Location = new Point(rightX, summaryY);
        _lblPurchasedSummary.Size = new Size(rightWidth, 20);
        _lblPurchasedSummary.Tag = "muted";

        _btnPurchasedApply.Text = "Применить";
        _btnPurchasedApply.Location = new Point(rightX, btnActionY);
        _btnPurchasedApply.Size = new Size(124, 30);
        _btnPurchasedApply.Click += BtnPurchasedApply_Click;

        _btnPurchasedRemove.Text = "Снять";
        _btnPurchasedRemove.Location = new Point(rightX + 136, btnActionY);
        _btnPurchasedRemove.Size = new Size(124, 30);
        _btnPurchasedRemove.Click += BtnPurchasedRemove_Click;

        _btnPurchasedClose.Text = "Закрыть";
        _btnPurchasedClose.Location = new Point(rightX, btnCloseY);
        _btnPurchasedClose.Size = new Size(rightWidth, 32);
        _btnPurchasedClose.DialogResult = DialogResult.Cancel;

        _tabPurchased.Controls.AddRange(new Control[]
        {
            _listPurchased, _grpRepeatable, _txtPurchasedDescription,
            _lblPurchasedSummary, _btnPurchasedApply, _btnPurchasedRemove, _btnPurchasedClose
        });
    }

    private void BuildRegularTab(int pageHeight)
    {
        int listWidth = 372;
        int repeatHeight = 128;
        int listHeight = Math.Max(290, pageHeight - repeatHeight - 28);
        int rightX = 392;
        int rightWidth = 260;
        int btnCloseY = pageHeight - 42;
        int btnActionY = btnCloseY - 38;
        int summaryY = btnActionY - 24;
        int descHeight = Math.Max(220, summaryY - 16);

        _listItems.Location = new Point(10, 10);
        _listItems.Size = new Size(listWidth, listHeight);
        _listItems.IntegralHeight = false;
        _listItems.SelectionMode = SelectionMode.MultiSimple;
        _listItems.DrawMode = DrawMode.OwnerDrawFixed;
        _listItems.ItemHeight = 23;
        _listItems.DrawItem += ListItems_DrawItem;
        _listItems.SelectedIndexChanged += ListItems_SelectedIndexChanged;

        _grpRegularRepeatable.Text = "Ремонт, Взлом и Скиталец (+6 за шаг, до 300%)";
        _grpRegularRepeatable.Location = new Point(10, 16 + listHeight);
        _grpRegularRepeatable.Size = new Size(listWidth, repeatHeight);

        void AddRegularRow(string labelText, int y, Label lblVal, Label lblBlock, Button btnMinus, Button btnPlus, SkillId skillId)
        {
            var lblName = new Label
            {
                Text = labelText,
                Location = new Point(10, y),
                Size = new Size(74, 24),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            lblVal.Location = new Point(84, y);
            lblVal.Size = new Size(96, 24);
            lblVal.TextAlign = ContentAlignment.MiddleLeft;
            lblBlock.Location = new Point(182, y);
            lblBlock.Size = new Size(112, 24);
            lblBlock.TextAlign = ContentAlignment.MiddleRight;
            lblBlock.Font = new Font("Segoe UI", 8.25f);
            lblBlock.Tag = "warning";
            btnMinus.Text = "−";
            btnMinus.Location = new Point(298, y - 2);
            btnMinus.Size = new Size(30, 26);
            btnMinus.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            btnMinus.Click += (_, _) => StepRegularRepeatableSkill(skillId, -1);
            btnPlus.Text = "+";
            btnPlus.Location = new Point(332, y - 2);
            btnPlus.Size = new Size(30, 26);
            btnPlus.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            btnPlus.Click += (_, _) => StepRegularRepeatableSkill(skillId, +1);

            _grpRegularRepeatable.Controls.AddRange(new Control[]
            {
                lblName, lblVal, lblBlock, btnMinus, btnPlus
            });
        }

        AddRegularRow("Ремонт:", 26, _lblRegRepairValue, _lblRegRepairBlocker, _btnRegRepairMinus, _btnRegRepairPlus, SkillId.Repair);
        AddRegularRow("Взлом:", 58, _lblRegLockpickValue, _lblRegLockpickBlocker, _btnRegLockpickMinus, _btnRegLockpickPlus, SkillId.Lockpick);
        AddRegularRow("Скиталец:", 90, _lblRegOutdoorsmanValue, _lblRegOutdoorsmanBlocker, _btnRegOutdoorsmanMinus, _btnRegOutdoorsmanPlus, SkillId.Outdoorsman);

        _txtDescription.Location = new Point(rightX, 10);
        _txtDescription.Size = new Size(rightWidth, descHeight);
        _txtDescription.ReadOnly = true;
        _txtDescription.WordWrap = true;
        _txtDescription.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtDescription.DetectUrls = false;
        _txtDescription.Font = new Font("Segoe UI", 9.5f);

        _lblSummary.Location = new Point(rightX, summaryY);
        _lblSummary.Size = new Size(rightWidth, 20);
        _lblSummary.Tag = "muted";

        _btnApply.Text = "Применить";
        _btnApply.Location = new Point(rightX, btnActionY);
        _btnApply.Size = new Size(124, 30);
        _btnApply.Click += BtnApply_Click;

        _btnRemove.Text = "Снять";
        _btnRemove.Location = new Point(rightX + 136, btnActionY);
        _btnRemove.Size = new Size(124, 30);
        _btnRemove.Click += BtnRemove_Click;

        _btnClose.Text = "Закрыть";
        _btnClose.Location = new Point(rightX, btnCloseY);
        _btnClose.Size = new Size(rightWidth, 32);
        _btnClose.DialogResult = DialogResult.Cancel;

        _tabRegular.Controls.AddRange(new Control[]
        {
            _listItems, _grpRegularRepeatable, _txtDescription, _lblSummary, _btnApply, _btnRemove, _btnClose
        });
    }

    // --- Tab 1: Purchased Bonuses ---

    private void PopulatePurchasedItems()
    {
        _listPurchased.BeginUpdate();
        _listPurchased.Items.Clear();

        void AddSection(string title, IEnumerable<PurchasedBonusDefinition> group)
        {
            var list = group.ToList();
            if (list.Count == 0)
                return;

            _listPurchased.Items.Add(new PurchasedRowItem(true, title, null));
            foreach (var pb in list)
                _listPurchased.Items.Add(new PurchasedRowItem(false, pb.Name, pb));
        }

        AddSection("Параметры", GameCatalog.PurchasedBonuses.Where(p => p.Category == PurchasedBonusCategory.Parameter && string.IsNullOrEmpty(p.ExclusionGroup)));
        AddSection("Резисты / Рукопашный урон (выберите один)", GameCatalog.PurchasedBonuses.Where(p => p.ExclusionGroup == "pb_def_melee"));
        AddSection("Очки навыков", GameCatalog.PurchasedBonuses.Where(p => p.Category == PurchasedBonusCategory.SkillPoints));
        AddSection("Боевой навык +35 (выберите один)", GameCatalog.PurchasedBonuses.Where(p => p.ExclusionGroup == "pb_combat"));
        AddSection("Медицина +35 (выберите один)", GameCatalog.PurchasedBonuses.Where(p => p.ExclusionGroup == "pb_medicine"));

        _listPurchased.EndUpdate();
        UpdatePurchasedDetailsAndButtons();
    }

    private void StepRepeatableSkill(SkillId skillId, int delta)
    {
        if (BuildOperations.StepPurchasedSkillBonus(_session.Player, skillId, delta, out var err))
        {
            _onChanged();
            UpdateRepeatableControls();
            UpdateRegularRepeatableControls();
            UpdatePurchasedDetailsAndButtons();
            UpdateRegularDetailsAndButtons();
            _listPurchased.Invalidate();
            _listItems.Invalidate();
        }
        else if (!string.IsNullOrEmpty(err))
        {
            MessageBox.Show(this, err, "Покупные радиоквесты", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void StepRegularRepeatableSkill(SkillId skillId, int delta)
    {
        if (BuildOperations.StepRadioSkillBonus(_session.Player, skillId, delta, out var err))
        {
            _onChanged();
            UpdateRegularRepeatableControls();
            UpdateRepeatableControls();
            UpdateRegularDetailsAndButtons();
            UpdatePurchasedDetailsAndButtons();
            _listItems.Invalidate();
            _listPurchased.Invalidate();
        }
        else if (!string.IsNullOrEmpty(err))
        {
            MessageBox.Show(this, err, "Обычные радиоквесты", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void UpdateRepeatableControls()
    {
        var computed = BuildCalculator.Calculate(_session.Player);

        bool mutationActive = _session.Player.SelectedMutation != MutationType.None;
        void SyncRow(SkillId skillId, Label lblVal, Label lblBlock, Button btnMinus, Button btnPlus)
        {
            int steps = BuildOperations.GetPurchasedSkillSteps(_session.Player, skillId);
            int curSkill = computed.GetSkill(skillId);
            lblVal.Text = $"+{steps * 50} ({curSkill}%)";
            lblBlock.Text = mutationActive ? "Блок. мут." : string.Empty;
            btnMinus.Enabled = steps > 0;
            btnPlus.Enabled = !mutationActive && curSkill < GameConstants.MaxSkillValue;
        }

        SyncRow(SkillId.Repair, _lblRepairValue, _lblRepairBlocker, _btnRepairMinus, _btnRepairPlus);
        SyncRow(SkillId.Lockpick, _lblLockpickValue, _lblLockpickBlocker, _btnLockpickMinus, _btnLockpickPlus);
    }

    private void UpdateRegularRepeatableControls()
    {
        var computed = BuildCalculator.Calculate(_session.Player);

        bool mutationActive = _session.Player.SelectedMutation != MutationType.None;
        void SyncRow(SkillId skillId, Label lblVal, Label lblBlock, Button btnMinus, Button btnPlus)
        {
            int steps = BuildOperations.GetRadioSkillSteps(_session.Player, skillId);
            int curSkill = computed.GetSkill(skillId);
            lblVal.Text = $"+{steps * GameConstants.RadioRepeatableSkillStep} ({curSkill}%)";
            lblBlock.Text = mutationActive ? "Блок. мут." : string.Empty;
            btnMinus.Enabled = steps > 0;
            btnPlus.Enabled = !mutationActive && steps < GameConstants.MaxRadioRepeatableSteps && curSkill < GameConstants.MaxSkillValue;
        }

        SyncRow(SkillId.Repair, _lblRegRepairValue, _lblRegRepairBlocker, _btnRegRepairMinus, _btnRegRepairPlus);
        SyncRow(SkillId.Lockpick, _lblRegLockpickValue, _lblRegLockpickBlocker, _btnRegLockpickMinus, _btnRegLockpickPlus);
        SyncRow(SkillId.Outdoorsman, _lblRegOutdoorsmanValue, _lblRegOutdoorsmanBlocker, _btnRegOutdoorsmanMinus, _btnRegOutdoorsmanPlus);
    }

    private string? GetPurchasedSelectionBlocker(PurchasedBonusDefinition pb, IReadOnlyCollection<string> selectedIds)
    {
        if (string.IsNullOrEmpty(pb.ExclusionGroup))
            return null;

        foreach (var selId in selectedIds)
        {
            if (string.Equals(selId, pb.Id, StringComparison.Ordinal))
                continue;
            if (GameCatalog.TryGetPurchasedBonus(selId, out var selDef)
                && selDef != null
                && string.Equals(selDef.ExclusionGroup, pb.ExclusionGroup, StringComparison.Ordinal))
            {
                return selDef.Name;
            }
        }
        return null;
    }

    private string? GetPurchasedActiveOrSelectedBlocker(PurchasedBonusDefinition pb, IReadOnlyCollection<string> selectedIds)
    {
        if (_session.Player.PurchasedBonusIds.Contains(pb.Id))
            return null;

        var activeGroupBlocker = BuildOperations.GetBlockingPurchasedBonus(_session.Player, pb.Id);
        if (activeGroupBlocker != null)
            return GameCatalog.GetPurchasedBonus(activeGroupBlocker).Name;

        var rqBlocker = BuildOperations.GetPurchasedBonusBlockerByRadioQuest(_session.Player, pb.Id);
        if (rqBlocker != null)
            return $"РК «{rqBlocker}»";

        return GetPurchasedSelectionBlocker(pb, selectedIds);
    }

    private HashSet<string> GetSelectedPurchasedIdSet()
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < _listPurchased.Items.Count; i++)
        {
            if (_listPurchased.GetSelected(i) && _listPurchased.Items[i] is PurchasedRowItem { IsHeader: false, Bonus: { } pb })
                result.Add(pb.Id);
        }
        return result;
    }

    private List<PurchasedBonusDefinition> GetSelectedPurchasedBonuses()
    {
        var result = new List<PurchasedBonusDefinition>();
        for (int i = 0; i < _listPurchased.Items.Count; i++)
        {
            if (_listPurchased.GetSelected(i) && _listPurchased.Items[i] is PurchasedRowItem { IsHeader: false, Bonus: { } pb })
                result.Add(pb);
        }
        return result;
    }

    private void ListPurchased_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_syncingPurchasedSelection)
            return;

        _syncingPurchasedSelection = true;
        try
        {
            var currentSelected = new List<(int Index, PurchasedBonusDefinition Bonus)>();
            for (int i = 0; i < _listPurchased.Items.Count; i++)
            {
                if (!_listPurchased.GetSelected(i))
                    continue;
                if (_listPurchased.Items[i] is PurchasedRowItem { IsHeader: false, Bonus: { } pb })
                    currentSelected.Add((i, pb));
                else
                    _listPurchased.SetSelected(i, false);
            }

            var keptIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in currentSelected)
            {
                if (!_previousPurchasedSelectedIds.Contains(entry.Bonus.Id))
                    continue;

                bool applied = _session.Player.PurchasedBonusIds.Contains(entry.Bonus.Id);
                bool blocked = !applied && (BuildOperations.GetBlockingPurchasedBonus(_session.Player, entry.Bonus.Id) != null
                    || BuildOperations.GetPurchasedBonusBlockerByRadioQuest(_session.Player, entry.Bonus.Id) != null
                    || GetPurchasedSelectionBlocker(entry.Bonus, keptIds) != null);
                if (blocked)
                    _listPurchased.SetSelected(entry.Index, false);
                else
                    keptIds.Add(entry.Bonus.Id);
            }

            foreach (var entry in currentSelected)
            {
                if (_previousPurchasedSelectedIds.Contains(entry.Bonus.Id))
                    continue;

                bool applied = _session.Player.PurchasedBonusIds.Contains(entry.Bonus.Id);
                bool blocked = !applied && (BuildOperations.GetBlockingPurchasedBonus(_session.Player, entry.Bonus.Id) != null
                    || BuildOperations.GetPurchasedBonusBlockerByRadioQuest(_session.Player, entry.Bonus.Id) != null
                    || GetPurchasedSelectionBlocker(entry.Bonus, keptIds) != null);
                if (blocked)
                    _listPurchased.SetSelected(entry.Index, false);
                else
                    keptIds.Add(entry.Bonus.Id);
            }

            _previousPurchasedSelectedIds = keptIds;
        }
        finally
        {
            _syncingPurchasedSelection = false;
        }

        UpdatePurchasedDetailsAndButtons();
        _listPurchased.Invalidate();
    }

    private void UpdatePurchasedDetailsAndButtons()
    {
        var selected = GetSelectedPurchasedBonuses();
        int activeCount = _session.Player.PurchasedBonusIds.Count
            + (_session.Player.PurchasedRepairSteps > 0 ? 1 : 0)
            + (_session.Player.PurchasedLockpickSteps > 0 ? 1 : 0);
        _lblPurchasedSummary.Text = $"Выбрано: {selected.Count} | Активно: {activeCount}";

        _txtPurchasedDescription.Clear();
        using var regFont = new Font(_txtPurchasedDescription.Font, FontStyle.Regular);
        using var boldFont = new Font(_txtPurchasedDescription.Font, FontStyle.Bold);

        if (selected.Count == 0)
        {
            _txtPurchasedDescription.SelectionFont = regFont;
            _txtPurchasedDescription.SelectionColor = _theme.ForePrimary;
            _txtPurchasedDescription.AppendText(
                "Выберите покупные бонусы слева.\n\n" +
                "• Стоимость каждого бонуса учитывается на вкладке «Стоимость».\n" +
                "• Активный покупной бонус блокирует обычный радиоквест на ту же группу/характеристику.\n" +
                "• «Ремонт» и «Взлом» можно докупать шагами по +50 кнопками «+» / «−» снизу (до 300%).");
            _txtPurchasedDescription.SelectionStart = 0;
            _btnPurchasedApply.Enabled = HasPurchasedRepeatableChanges();
            _btnPurchasedRemove.Enabled = false;
            return;
        }

        int canApply = 0;
        int canRemove = 0;

        for (int idx = 0; idx < selected.Count; idx++)
        {
            var pb = selected[idx];
            bool active = _session.Player.PurchasedBonusIds.Contains(pb.Id);
            string? groupBlocker = active ? null : BuildOperations.GetBlockingPurchasedBonus(_session.Player, pb.Id);
            string? rqBlocker = active ? null : BuildOperations.GetPurchasedBonusBlockerByRadioQuest(_session.Player, pb.Id);

            string status;
            Color headerColor;
            if (active)
            {
                status = "[Куплено]";
                headerColor = _theme.SuccessText;
                canRemove++;
            }
            else if (groupBlocker != null)
            {
                status = $"[Заблокировано: «{GameCatalog.GetPurchasedBonus(groupBlocker).Name}»]";
                headerColor = _theme.WarningText;
            }
            else if (rqBlocker != null)
            {
                status = $"[Заблокировано РК: «{rqBlocker}»]";
                headerColor = _theme.WarningText;
            }
            else
            {
                status = "[Не выбрано]";
                headerColor = _theme.ForePrimary;
                canApply++;
            }

            if (idx > 0)
                _txtPurchasedDescription.AppendText("\n\n");

            _txtPurchasedDescription.SelectionFont = boldFont;
            _txtPurchasedDescription.SelectionColor = headerColor;
            _txtPurchasedDescription.AppendText($"• {pb.Name} ({BuildCostCalculator.FormatAmount(pb.Cost)}) {status}\n");

            _txtPurchasedDescription.SelectionFont = regFont;
            _txtPurchasedDescription.SelectionColor = _theme.ForePrimary;
            _txtPurchasedDescription.AppendText(pb.Description);
        }

        _txtPurchasedDescription.SelectionStart = 0;
        _txtPurchasedDescription.ScrollToCaret();
        bool mutLocked = _session.Player.SelectedMutation != MutationType.None;
        _btnPurchasedApply.Enabled = (canApply > 0 && !mutLocked) || HasPurchasedRepeatableChanges();
        _btnPurchasedRemove.Enabled = canRemove > 0;
    }

    private void BtnPurchasedApply_Click(object? sender, EventArgs e)
    {
        var pending = GetSelectedPurchasedBonuses()
            .Where(pb => !_session.Player.PurchasedBonusIds.Contains(pb.Id))
            .ToList();

        if (pending.Count > 0 && _session.Player.SelectedMutation != MutationType.None)
        {
            MessageBox.Show(
                this,
                "После мутации нельзя приобретать новые покупные бонусы в СФ.\nУже взятые бонусы остаются активными.",
                "Покупки заблокированы",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var appliedNames = new List<string>();
        bool changed = false;
        var errors = new List<string>();
        foreach (var pb in pending)
        {
            if (BuildOperations.ApplyPurchasedBonus(_session.Player, pb.Id, out var err))
            {
                changed = true;
                appliedNames.Add(pb.Name);
            }
            else if (!string.IsNullOrEmpty(err))
                errors.Add(err);
        }

        if (changed)
        {
            _onMicroLog?.Invoke(appliedNames.Count == 1
                ? "Применён покупной бонус"
                : $"Применено покупных бонусов: {appliedNames.Count}");
            _onChanged();
        }

        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors), "Покупные радиоквесты", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        if (changed || HasPurchasedRepeatableChanges())
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        UpdatePurchasedDetailsAndButtons();
        UpdateRepeatableControls();
        UpdateRegularRepeatableControls();
        UpdateRegularDetailsAndButtons();
        _listPurchased.Invalidate();
        _listItems.Invalidate();
    }

    private void BtnPurchasedRemove_Click(object? sender, EventArgs e)
    {
        var removedNames = new List<string>();
        bool changed = false;
        var errors = new List<string>();
        foreach (var pb in GetSelectedPurchasedBonuses())
        {
            if (!_session.Player.PurchasedBonusIds.Contains(pb.Id))
                continue;
            if (BuildOperations.RemovePurchasedBonus(_session.Player, pb.Id, out var err))
            {
                changed = true;
                removedNames.Add(pb.Name);
            }
            else if (!string.IsNullOrEmpty(err))
                errors.Add(err);
        }

        if (changed)
        {
            _onMicroLog?.Invoke(removedNames.Count == 1
                ? "Снят покупной бонус"
                : $"Снято покупных бонусов: {removedNames.Count}");
            _onChanged();
        }

        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors), "Невозможно снять бонус", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        UpdatePurchasedDetailsAndButtons();
        UpdateRepeatableControls();
        UpdateRegularRepeatableControls();
        UpdateRegularDetailsAndButtons();
        _listPurchased.Invalidate();
        _listItems.Invalidate();
    }

    private void ListPurchased_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listPurchased.Items.Count)
            return;

        var row = (PurchasedRowItem)_listPurchased.Items[e.Index];
        var font = e.Font ?? Font;

        if (row.IsHeader)
        {
            using var hdrBrush = new SolidBrush(_theme.GridHeaderBack);
            e.Graphics.FillRectangle(hdrBrush, e.Bounds);
            using var hdrFont = new Font(font.FontFamily, font.Size, FontStyle.Bold);
            var hdrRect = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                row.Text,
                hdrFont,
                hdrRect,
                _theme.ForeSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            return;
        }

        var pb = row.Bonus!;
        var selectedIds = GetSelectedPurchasedIdSet();
        bool applied = _session.Player.PurchasedBonusIds.Contains(pb.Id);
        bool blocked = !applied && GetPurchasedActiveOrSelectedBlocker(pb, selectedIds) != null;
        bool selected = !blocked && (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        Color back = selected
            ? _theme.SelectionBack
            : (applied ? _theme.AppliedItemBack : (blocked ? _theme.SurfaceBack : _theme.InputBack));
        Color fore = selected
            ? _theme.SelectionFore
            : (applied ? _theme.AppliedItemFore : (blocked ? _theme.ForeDisabled : _theme.ForePrimary));

        using var backBrush = new SolidBrush(back);
        e.Graphics.FillRectangle(backBrush, e.Bounds);

        int badgeWidth = (applied || blocked) ? 48 : 74;
        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - badgeWidth - 16), e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            row.Text,
            font,
            textRect,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        var badgeRect = new Rectangle(e.Bounds.Right - badgeWidth - 4, e.Bounds.Y, badgeWidth, e.Bounds.Height);
        string rightLabel = applied ? "Прим." : (blocked ? "Блок." : (pb.Cost >= 1_000_000 ? "1 млн" : "500 тыс"));
        TextRenderer.DrawText(
            e.Graphics,
            rightLabel,
            font,
            badgeRect,
            selected || applied ? fore : (blocked ? fore : _theme.ForeSecondary),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);

        e.DrawFocusRectangle();
    }

    // --- Tab 2: Regular Radio Quests ---

    private void PopulateRegularItems()
    {
        _listItems.BeginUpdate();
        _listItems.Items.Clear();

        void AddSection(string title, IEnumerable<RadioQuestDefinition> group)
        {
            var list = group.ToList();
            if (list.Count == 0)
                return;

            _listItems.Items.Add(new RadioRowItem(true, title, null));
            foreach (var rq in list)
                _listItems.Items.Add(new RadioRowItem(false, rq.Name, rq));
        }

        AddSection("Параметры", GameCatalog.RadioQuests.Where(q => q.Category == RadioQuestCategory.Parameter));
        AddSection("Очки навыков", GameCatalog.RadioQuests.Where(q => q.Category == RadioQuestCategory.SkillPoints));
        AddSection("Боевой навык (выберите один)", GameCatalog.RadioQuests.Where(q => q.ExclusionGroup == "combat"));
        AddSection("Медицина (выберите один)", GameCatalog.RadioQuests.Where(q => q.ExclusionGroup == "medicine"));

        _listItems.EndUpdate();
        UpdateRegularDetailsAndButtons();
    }

    private string? GetSelectionBlocker(RadioQuestDefinition rq, IReadOnlyCollection<string> selectedIds)
    {
        if (string.IsNullOrEmpty(rq.ExclusionGroup))
            return null;

        foreach (var selId in selectedIds)
        {
            if (string.Equals(selId, rq.Id, StringComparison.Ordinal))
                continue;
            if (GameCatalog.TryGetRadioQuest(selId, out var selDef)
                && selDef != null
                && string.Equals(selDef.ExclusionGroup, rq.ExclusionGroup, StringComparison.Ordinal))
            {
                return selId;
            }
        }
        return null;
    }

    private string? GetActiveOrSelectedBlocker(RadioQuestDefinition rq, IReadOnlyCollection<string> selectedIds)
    {
        if (_session.Player.AppliedRadioQuestIds.Contains(rq.Id))
            return null;

        return BuildOperations.GetRadioQuestBlockerByPurchasedBonus(_session.Player, rq.Id)
            ?? BuildOperations.GetBlockingRadioQuest(_session.Player, rq.Id)
            ?? GetSelectionBlocker(rq, selectedIds);
    }

    private HashSet<string> GetSelectedIdSet()
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < _listItems.Items.Count; i++)
        {
            if (_listItems.GetSelected(i) && _listItems.Items[i] is RadioRowItem { IsHeader: false, Quest: { } rq })
                result.Add(rq.Id);
        }
        return result;
    }

    private List<RadioQuestDefinition> GetSelectedQuests()
    {
        var result = new List<RadioQuestDefinition>();
        for (int i = 0; i < _listItems.Items.Count; i++)
        {
            if (_listItems.GetSelected(i) && _listItems.Items[i] is RadioRowItem { IsHeader: false, Quest: { } rq })
                result.Add(rq);
        }
        return result;
    }

    private void ListItems_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_syncingSelection)
            return;

        _syncingSelection = true;
        try
        {
            var currentSelected = new List<(int Index, RadioQuestDefinition Quest)>();
            for (int i = 0; i < _listItems.Items.Count; i++)
            {
                if (!_listItems.GetSelected(i))
                    continue;
                if (_listItems.Items[i] is RadioRowItem { IsHeader: false, Quest: { } rq })
                    currentSelected.Add((i, rq));
                else
                    _listItems.SetSelected(i, false);
            }

            var keptIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in currentSelected)
            {
                if (!_previousSelectedIds.Contains(entry.Quest.Id))
                    continue;

                bool applied = _session.Player.AppliedRadioQuestIds.Contains(entry.Quest.Id);
                bool blocked = !applied && (BuildOperations.GetRadioQuestBlockerByPurchasedBonus(_session.Player, entry.Quest.Id) != null
                    || BuildOperations.GetBlockingRadioQuest(_session.Player, entry.Quest.Id) != null
                    || GetSelectionBlocker(entry.Quest, keptIds) != null);
                if (blocked)
                    _listItems.SetSelected(entry.Index, false);
                else
                    keptIds.Add(entry.Quest.Id);
            }

            foreach (var entry in currentSelected)
            {
                if (_previousSelectedIds.Contains(entry.Quest.Id))
                    continue;

                bool applied = _session.Player.AppliedRadioQuestIds.Contains(entry.Quest.Id);
                bool blocked = !applied && (BuildOperations.GetRadioQuestBlockerByPurchasedBonus(_session.Player, entry.Quest.Id) != null
                    || BuildOperations.GetBlockingRadioQuest(_session.Player, entry.Quest.Id) != null
                    || GetSelectionBlocker(entry.Quest, keptIds) != null);
                if (blocked)
                    _listItems.SetSelected(entry.Index, false);
                else
                    keptIds.Add(entry.Quest.Id);
            }

            _previousSelectedIds = keptIds;
        }
        finally
        {
            _syncingSelection = false;
        }

        UpdateRegularDetailsAndButtons();
        _listItems.Invalidate();
    }

    private void UpdateRegularDetailsAndButtons()
    {
        var selected = GetSelectedQuests();
        int appliedTotal = _session.Player.AppliedRadioQuestIds.Count;
        int repActive = (_session.Player.RadioRepairSteps > 0 ? 1 : 0)
            + (_session.Player.RadioLockpickSteps > 0 ? 1 : 0)
            + (_session.Player.RadioOutdoorsmanSteps > 0 ? 1 : 0);
        string repSuffix = repActive > 0 ? $" | Повт.: {repActive}" : string.Empty;
        _lblSummary.Text = $"Выбрано: {selected.Count} | Активно: {appliedTotal}/{GameConstants.ExpectedRadioQuestSlotCount}{repSuffix}";

        _txtDescription.Clear();
        using var regFont = new Font(_txtDescription.Font, FontStyle.Regular);
        using var boldFont = new Font(_txtDescription.Font, FontStyle.Bold);

        if (selected.Count == 0)
        {
            _txtDescription.SelectionFont = regFont;
            _txtDescription.SelectionColor = _theme.ForePrimary;
            _txtDescription.AppendText(
                "Выберите нужные полные бонусы радиоквестов в списке слева.\n\n" +
                "• Обычные радиоквесты бесплатны (0 на вкладке «Стоимость»).\n" +
                "• В каждой взаимоисключающей группе можно выбрать только один вариант — остальные автоматически блокируются.\n" +
                "• «Ремонт», «Взлом» и «Скиталец» повышаются плоскими шагами по +6 кнопками «+» / «−» снизу (до 300%).\n" +
                "• Бонусы, занятые покупными бонусами на первой вкладке, здесь недоступны.");
            _txtDescription.SelectionStart = 0;
            _btnApply.Enabled = HasRegularRepeatableChanges();
            _btnRemove.Enabled = false;
            return;
        }

        int canApply = 0;
        int canRemove = 0;

        for (int idx = 0; idx < selected.Count; idx++)
        {
            var rq = selected[idx];
            bool active = _session.Player.AppliedRadioQuestIds.Contains(rq.Id);
            string? pbBlocker = active ? null : BuildOperations.GetRadioQuestBlockerByPurchasedBonus(_session.Player, rq.Id);
            string? blockerId = active ? null : BuildOperations.GetBlockingRadioQuest(_session.Player, rq.Id);

            string status;
            Color headerColor;
            if (active)
            {
                status = "[Применено]";
                headerColor = _theme.SuccessText;
                canRemove++;
            }
            else if (pbBlocker != null)
            {
                status = $"[Заблокировано покупным бонусом: «{pbBlocker}»]";
                headerColor = _theme.WarningText;
            }
            else if (blockerId != null)
            {
                status = $"[Заблокировано: «{GameCatalog.GetRadioQuest(blockerId).Name}»]";
                headerColor = _theme.WarningText;
            }
            else
            {
                status = "[Не применено]";
                headerColor = _theme.ForePrimary;
                canApply++;
            }

            if (idx > 0)
                _txtDescription.AppendText("\n\n");

            _txtDescription.SelectionFont = boldFont;
            _txtDescription.SelectionColor = headerColor;
            _txtDescription.AppendText($"• {rq.Name} {status}\n");

            _txtDescription.SelectionFont = regFont;
            _txtDescription.SelectionColor = _theme.ForePrimary;
            _txtDescription.AppendText(rq.Description);

            if (!string.IsNullOrWhiteSpace(rq.RequiredItems))
            {
                _txtDescription.AppendText("\n");
                _txtDescription.SelectionFont = regFont;
                _txtDescription.SelectionColor = _theme.ForeSecondary;
                _txtDescription.AppendText($"Предметы: {rq.RequiredItems}");
            }

            if (!string.IsNullOrWhiteSpace(rq.BoldRedWarning))
            {
                _txtDescription.AppendText("\n");
                _txtDescription.SelectionFont = boldFont;
                _txtDescription.SelectionColor = _theme.DangerText;
                _txtDescription.AppendText(rq.BoldRedWarning);
            }
        }

        _txtDescription.SelectionStart = 0;
        _txtDescription.ScrollToCaret();
        bool mutLocked = _session.Player.SelectedMutation != MutationType.None;
        _btnApply.Enabled = (canApply > 0 && !mutLocked) || HasRegularRepeatableChanges();
        _btnRemove.Enabled = canRemove > 0;
    }

    private void BtnApply_Click(object? sender, EventArgs e)
    {
        var pending = GetSelectedQuests()
            .Where(rq => !_session.Player.AppliedRadioQuestIds.Contains(rq.Id))
            .ToList();

        if (pending.Count > 0 && _session.Player.SelectedMutation != MutationType.None)
        {
            MessageBox.Show(
                this,
                "После мутации нельзя брать новые радиоквесты.\nУже активированные радиоквесты остаются активными.",
                "Радиоквесты заблокированы",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var appliedNames = new List<string>();
        bool changed = false;
        var errors = new List<string>();
        foreach (var rq in pending)
        {
            if (BuildOperations.ApplyRadioQuest(_session.Player, rq.Id, out var err))
            {
                changed = true;
                appliedNames.Add(rq.Name);
            }
            else if (!string.IsNullOrEmpty(err))
                errors.Add(err);
        }

        if (changed)
        {
            _onMicroLog?.Invoke(appliedNames.Count == 1
                ? $"Применён РК: {appliedNames[0]}"
                : $"Применено РК: {appliedNames.Count}");
            _onChanged();
        }

        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors), "Радиоквесты", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        if (changed || HasRegularRepeatableChanges())
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        UpdateRegularDetailsAndButtons();
        _listItems.Invalidate();
    }

    private void BtnRemove_Click(object? sender, EventArgs e)
    {
        var removedNames = new List<string>();
        bool changed = false;
        var errors = new List<string>();
        foreach (var rq in GetSelectedQuests())
        {
            if (!_session.Player.AppliedRadioQuestIds.Contains(rq.Id))
                continue;
            if (BuildOperations.RemoveRadioQuest(_session.Player, rq.Id, out var err))
            {
                changed = true;
                removedNames.Add(rq.Name);
            }
            else if (!string.IsNullOrEmpty(err))
                errors.Add(err);
        }

        if (changed)
        {
            _onMicroLog?.Invoke(removedNames.Count == 1
                ? $"Снят РК: {removedNames[0]}"
                : $"Снято РК: {removedNames.Count}");
            _onChanged();
        }

        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors), "Невозможно снять бонус", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        UpdateRegularDetailsAndButtons();
        UpdateRepeatableControls();
        UpdateRegularRepeatableControls();
        UpdatePurchasedDetailsAndButtons();
        _listItems.Invalidate();
        _listPurchased.Invalidate();
    }

    private void ListItems_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listItems.Items.Count)
            return;

        var row = (RadioRowItem)_listItems.Items[e.Index];
        var font = e.Font ?? Font;

        if (row.IsHeader)
        {
            using var hdrBrush = new SolidBrush(_theme.GridHeaderBack);
            e.Graphics.FillRectangle(hdrBrush, e.Bounds);
            using var hdrFont = new Font(font.FontFamily, font.Size, FontStyle.Bold);
            var hdrRect = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                row.Text,
                hdrFont,
                hdrRect,
                _theme.ForeSecondary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            return;
        }

        var rq = row.Quest!;
        var selectedIds = GetSelectedIdSet();
        bool applied = _session.Player.AppliedRadioQuestIds.Contains(rq.Id);
        bool blocked = !applied && GetActiveOrSelectedBlocker(rq, selectedIds) != null;
        bool selected = !blocked && (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        Color back = selected
            ? _theme.SelectionBack
            : (applied ? _theme.AppliedItemBack : (blocked ? _theme.SurfaceBack : _theme.InputBack));
        Color fore = selected
            ? _theme.SelectionFore
            : (applied ? _theme.AppliedItemFore : (blocked ? _theme.ForeDisabled : _theme.ForePrimary));

        using var backBrush = new SolidBrush(back);
        e.Graphics.FillRectangle(backBrush, e.Bounds);

        int badgeWidth = (applied || blocked) ? 48 : 0;
        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - badgeWidth - 16), e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            row.Text,
            font,
            textRect,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (applied || blocked)
        {
            var badgeRect = new Rectangle(e.Bounds.Right - badgeWidth - 4, e.Bounds.Y, badgeWidth, e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                applied ? "Прим." : "Блок.",
                font,
                badgeRect,
                fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
        }

        e.DrawFocusRectangle();
    }
}
