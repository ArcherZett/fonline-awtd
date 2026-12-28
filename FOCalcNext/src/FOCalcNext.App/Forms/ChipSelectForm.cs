using FOCalcNext.App.Theming;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.App.Forms;

public sealed class ChipSelectForm : Form
{
    private sealed record ChipListItem(ChipId Id, string Name)
    {
        public override string ToString() => Name;
    }

    private readonly BuildSession _session;
    private readonly AppTheme _theme;
    private readonly Action _onChanged;
    private readonly Action<string>? _onMicroLog;

    private readonly ListBox _listChips = new();
    private readonly Label _lblCounts = new();
    private readonly TextBox _txtDescription = new();
    private readonly Button _btnSelectAll = new();
    private readonly Button _btnClearSelection = new();
    private readonly Button _btnApplySelected = new();
    private readonly Button _btnRemoveSelected = new();
    private readonly Button _btnClose = new();

    public ChipSelectForm(BuildSession session, AppTheme theme, Action onChanged, Action<string>? onMicroLog = null)
    {
        _session = session;
        _theme = theme;
        _onChanged = onChanged;
        _onMicroLog = onMicroLog;

        Text = "Импланты (чипы)";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(560, 422);
        Font = new Font("Segoe UI", 9.25f);

        // Exact fit for 18 chips: 18 * 22 + 2 = 398px (no scrollbar, no dead space).
        _listChips.Location = new Point(12, 12);
        _listChips.Size = new Size(274, 398);
        _listChips.IntegralHeight = false;
        _listChips.SelectionMode = SelectionMode.MultiSimple;
        _listChips.DrawMode = DrawMode.OwnerDrawFixed;
        _listChips.ItemHeight = 22;
        _listChips.DrawItem += ListChips_DrawItem;
        _listChips.SelectedIndexChanged += ListChips_SelectedIndexChanged;

        _lblCounts.Location = new Point(298, 12);
        _lblCounts.Size = new Size(250, 20);
        _lblCounts.Tag = "muted";

        _txtDescription.Location = new Point(298, 36);
        _txtDescription.Size = new Size(250, 198);
        _txtDescription.Multiline = true;
        _txtDescription.ReadOnly = true;
        _txtDescription.ScrollBars = ScrollBars.Vertical;

        _btnSelectAll.Text = "Выбрать все";
        _btnSelectAll.Location = new Point(298, 244);
        _btnSelectAll.Size = new Size(121, 30);
        _btnSelectAll.Click += (_, _) => SetAllSelection(true);

        _btnClearSelection.Text = "Сбросить выбор";
        _btnClearSelection.Location = new Point(427, 244);
        _btnClearSelection.Size = new Size(121, 30);
        _btnClearSelection.Click += (_, _) => SetAllSelection(false);

        _btnApplySelected.Text = "Применить выбранные";
        _btnApplySelected.Location = new Point(298, 286);
        _btnApplySelected.Size = new Size(250, 34);
        _btnApplySelected.Click += BtnApplySelected_Click;

        _btnRemoveSelected.Text = "Удалить выбранные";
        _btnRemoveSelected.Location = new Point(298, 328);
        _btnRemoveSelected.Size = new Size(250, 34);
        _btnRemoveSelected.Click += BtnRemoveSelected_Click;

        _btnClose.Text = "Закрыть";
        _btnClose.Location = new Point(298, 376);
        _btnClose.Size = new Size(250, 34);
        _btnClose.DialogResult = DialogResult.Cancel;

        Controls.AddRange(new Control[]
        {
            _listChips, _lblCounts, _txtDescription,
            _btnSelectAll, _btnClearSelection,
            _btnApplySelected, _btnRemoveSelected, _btnClose
        });
        CancelButton = _btnClose;

        _theme.ApplyToForm(this);
        Populate();
    }

    private void Populate()
    {
        _listChips.BeginUpdate();
        _listChips.Items.Clear();
        for (int i = 0; i < GameCatalog.Chips.Count; i++)
        {
            var chip = GameCatalog.Chips[i];
            _listChips.Items.Add(new ChipListItem(chip.Id, chip.Name));
        }
        _listChips.EndUpdate();

        UpdateDetailsAndButtons();
    }

    private void SetAllSelection(bool selected)
    {
        _listChips.BeginUpdate();
        for (int i = 0; i < _listChips.Items.Count; i++)
            _listChips.SetSelected(i, selected);
        _listChips.EndUpdate();
        UpdateDetailsAndButtons();
        _listChips.Invalidate();
    }

    private void ListChips_SelectedIndexChanged(object? sender, EventArgs e)
    {
        UpdateDetailsAndButtons();
        _listChips.Invalidate();
    }

    private void UpdateDetailsAndButtons()
    {
        var selected = _listChips.SelectedItems.OfType<ChipListItem>().ToList();
        int installedTotal = _session.Player.AppliedChipIds.Count;
        _lblCounts.Text = $"Выбрано: {selected.Count} | Установлено: {installedTotal}/{GameCatalog.Chips.Count}";

        if (selected.Count == 0)
        {
            _txtDescription.Text = "Щёлкайте по строкам списка, чтобы выбрать один или несколько имплантов для массового применения или удаления.";
            _btnApplySelected.Enabled = false;
            _btnRemoveSelected.Enabled = false;
            return;
        }

        int canApply = 0;
        int canRemove = 0;
        var lines = new List<string>();
        foreach (var item in selected)
        {
            var def = GameCatalog.GetChip(item.Id);
            bool applied = _session.Player.AppliedChipIds.Contains(item.Id);
            if (applied) canRemove++; else canApply++;
            string status = applied ? "[Установлен]" : "[Не установлен]";
            lines.Add($"• {def.Name} {status}\r\n  {def.Description}");
        }

        _txtDescription.Text = string.Join("\r\n\r\n", lines);
        bool mutationActive = _session.Player.SelectedMutation != MutationType.None;
        if (mutationActive)
            _txtDescription.Text = "⚠ После мутации нельзя устанавливать новые импланты (уже установленные остаются активными).\r\n\r\n" + _txtDescription.Text;
        _btnApplySelected.Enabled = canApply > 0 && !mutationActive;
        _btnRemoveSelected.Enabled = canRemove > 0;
    }

    private void BtnApplySelected_Click(object? sender, EventArgs e)
    {
        if (_session.Player.SelectedMutation != MutationType.None)
        {
            MessageBox.Show(
                this,
                "После мутации нельзя устанавливать новые импланты.\nУже установленные импланты остаются активными.",
                "Импланты заблокированы",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var appliedNames = new List<string>();
        bool changed = false;
        foreach (var item in _listChips.SelectedItems.OfType<ChipListItem>())
        {
            if (BuildOperations.ApplyChip(_session.Player, item.Id))
            {
                changed = true;
                appliedNames.Add(item.Name);
            }
        }

        if (changed)
        {
            _onMicroLog?.Invoke(appliedNames.Count == 1
                ? $"Имплант: {appliedNames[0]}"
                : $"Установлено имплантов: {appliedNames.Count}");
            _onChanged();
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        UpdateDetailsAndButtons();
        _listChips.Invalidate();
    }

    private void BtnRemoveSelected_Click(object? sender, EventArgs e)
    {
        var removedNames = new List<string>();
        bool changed = false;
        foreach (var item in _listChips.SelectedItems.OfType<ChipListItem>())
        {
            if (BuildOperations.RemoveChip(_session.Player, item.Id))
            {
                changed = true;
                removedNames.Add(item.Name);
            }
        }

        if (changed)
        {
            _onMicroLog?.Invoke(removedNames.Count == 1
                ? $"Снят имплант: {removedNames[0]}"
                : $"Снято имплантов: {removedNames.Count}");
            _onChanged();
        }

        UpdateDetailsAndButtons();
        _listChips.Invalidate();
    }

    private void ListChips_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listChips.Items.Count)
            return;

        var item = (ChipListItem)_listChips.Items[e.Index];
        bool applied = _session.Player.AppliedChipIds.Contains(item.Id);
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        Color back = selected ? _theme.SelectionBack : (applied ? _theme.AppliedItemBack : _theme.InputBack);
        Color fore = selected ? _theme.SelectionFore : (applied ? _theme.AppliedItemFore : _theme.ForePrimary);

        using var backBrush = new SolidBrush(back);
        e.Graphics.FillRectangle(backBrush, e.Bounds);

        var font = e.Font ?? Font;
        int badgeWidth = applied ? 40 : 0;
        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - badgeWidth - 16), e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            item.Name,
            font,
            textRect,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (applied)
        {
            var badgeRect = new Rectangle(e.Bounds.Right - 40, e.Bounds.Y, 36, e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                "Уст.",
                font,
                badgeRect,
                fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
        }

        e.DrawFocusRectangle();
    }
}
