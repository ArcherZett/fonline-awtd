using FOCalcNext.App.Theming;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.App.Forms;

public sealed class PerkSelectForm : Form
{
    private sealed record PerkListItem(int PerkId, string DisplayText, bool IsAvailable, bool IsSeparator = false)
    {
        public override string ToString() => DisplayText;
    }

    private static readonly string[] StatNames =
    {
        "Сила", "Восприятие", "Выносливость", "Обаяние", "Интеллект", "Ловкость", "Удача"
    };

    private static readonly string[] ParamNames =
    {
        "Очки жизней", "Класс брони", "Очки действия", "Максимальный груз",
        "Рукопашные поврежд.", "Устойчивость к повр.", "Устойчив. к Яду", "Устойчив. к Радиации",
        "Порядок действий", "Уровень лечения", "Шанс крита", "Дальность обзора",
        "Прирост скиллов", "Прирост ХП", "Антикрит"
    };

    private readonly BuildSession _session;
    private readonly AppTheme _theme;
    private readonly Action _onExternalDataChanged;
    private readonly bool _ignoreQuestRequirements;

    private readonly ListBox _listPerks = new();
    private readonly RichTextBox _txtDescription = new();
    private readonly Panel _rightDivider = new();
    private readonly Label _lblRequirementsHeader = new();
    private readonly RichTextBox _txtRequirements = new();
    private readonly Label _lblStatus = new();
    private readonly Button _btnSelect = new();
    private readonly Button _btnCancel = new();
    private readonly Button _btnChips = new();
    private readonly Button _btnQuests = new();

    public int? SelectedPerkId { get; private set; }

    public PerkSelectForm(
        BuildSession session,
        AppTheme theme,
        Action onExternalDataChanged,
        int targetFormHeight = 640,
        bool ignoreQuestRequirements = false)
    {
        _session = session;
        _theme = theme;
        _onExternalDataChanged = onExternalDataChanged;
        _ignoreQuestRequirements = ignoreQuestRequirements;

        Text = "Выбор перка";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 9.25f);

        int workingHeight = Screen.PrimaryScreen?.WorkingArea.Height ?? 800;
        int desiredHeight = Math.Clamp(targetFormHeight, 460, Math.Max(460, workingHeight - 40));
        int frameOverhead = 39; // approximate dialog caption + border height
        int clientHeight = Math.Max(420, desiredHeight - frameOverhead);
        ClientSize = new Size(584, clientHeight);

        BuildLayout(clientHeight);
        _theme.ApplyToForm(this);
        _rightDivider.BackColor = _theme.BorderColor;
        PopulateAvailablePerks();
    }

    private void BuildLayout(int clientHeight)
    {
        int listHeight = Math.Max(396, clientHeight - 24);
        int rightX = 282;
        int rightWidth = 290;
        int btnSelectY = clientHeight - 46;
        int btnExtraY = btnSelectY - 40;
        int statusY = btnExtraY - 26;
        int rightAreaBottom = statusY - 6;
        int rightAreaHeight = Math.Max(260, rightAreaBottom - 12);

        int descHeight = Math.Max(110, (int)(rightAreaHeight * 0.44));
        int dividerY = 12 + descHeight + 8;
        int reqHeaderY = dividerY + 6;
        int reqTop = reqHeaderY + 20;
        int reqHeight = Math.Max(100, rightAreaBottom - reqTop);

        _listPerks.Location = new Point(12, 12);
        _listPerks.Size = new Size(258, listHeight);
        _listPerks.IntegralHeight = false;
        _listPerks.DrawMode = DrawMode.OwnerDrawFixed;
        _listPerks.ItemHeight = 20;
        _listPerks.DrawItem += ListPerks_DrawItem;
        _listPerks.SelectedIndexChanged += ListPerks_SelectedIndexChanged;

        _txtDescription.Location = new Point(rightX, 12);
        _txtDescription.Size = new Size(rightWidth, descHeight);
        _txtDescription.ReadOnly = true;
        _txtDescription.WordWrap = true;
        _txtDescription.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtDescription.DetectUrls = false;
        _txtDescription.Font = new Font("Segoe UI", 9.5f);

        _rightDivider.Location = new Point(rightX, dividerY);
        _rightDivider.Size = new Size(rightWidth, 1);

        _lblRequirementsHeader.Text = "Требования:";
        _lblRequirementsHeader.Location = new Point(rightX, reqHeaderY);
        _lblRequirementsHeader.Size = new Size(rightWidth, 18);
        _lblRequirementsHeader.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);

        _txtRequirements.Location = new Point(rightX, reqTop);
        _txtRequirements.Size = new Size(rightWidth, reqHeight);
        _txtRequirements.ReadOnly = true;
        _txtRequirements.WordWrap = true;
        _txtRequirements.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtRequirements.DetectUrls = false;
        _txtRequirements.Font = new Font("Segoe UI", 9.25f);

        _lblStatus.Location = new Point(rightX, statusY);
        _lblStatus.Size = new Size(rightWidth, 22);
        _lblStatus.Tag = "warning";
        _lblStatus.Text = string.Empty;

        _btnChips.Text = "Импланты...";
        _btnChips.Location = new Point(rightX, btnExtraY);
        _btnChips.Size = new Size(139, 30);
        _btnChips.Enabled = _session.Player.Level >= GameConstants.MaxLevel;
        _btnChips.Click += (_, _) =>
        {
            using var dlg = new ChipSelectForm(_session, _theme, () =>
            {
                _onExternalDataChanged();
                PopulateAvailablePerks();
            });
            dlg.ShowDialog(this);
        };

        _btnQuests.Text = "Задания...";
        _btnQuests.Location = new Point(rightX + 151, btnExtraY);
        _btnQuests.Size = new Size(139, 30);
        _btnQuests.Enabled = _session.Player.Level >= 1;
        _btnQuests.Click += (_, _) =>
        {
            using var dlg = new QuestSelectForm(_session, _theme, () =>
            {
                _onExternalDataChanged();
                PopulateAvailablePerks();
            }, _ignoreQuestRequirements);
            dlg.ShowDialog(this);
        };

        _btnSelect.Text = "Выбрать";
        _btnSelect.Location = new Point(rightX, btnSelectY);
        _btnSelect.Size = new Size(139, 34);
        _btnSelect.Click += BtnSelect_Click;

        _btnCancel.Text = "Отмена";
        _btnCancel.Location = new Point(rightX + 151, btnSelectY);
        _btnCancel.Size = new Size(139, 34);
        _btnCancel.DialogResult = DialogResult.Cancel;

        Controls.AddRange(new Control[]
        {
            _listPerks, _txtDescription, _rightDivider, _lblRequirementsHeader, _txtRequirements,
            _lblStatus, _btnChips, _btnQuests, _btnSelect, _btnCancel
        });

        AcceptButton = _btnSelect;
        CancelButton = _btnCancel;
    }

    private void PopulateAvailablePerks()
    {
        int? previousId = (_listPerks.SelectedItem as PerkListItem)?.PerkId;
        if (previousId == -1)
            previousId = null;

        var availableItems = new List<PerkListItem>();
        var unavailableItems = new List<PerkListItem>();

        for (int i = 0; i < PerkCatalog.All.Count; i++)
        {
            var perk = PerkCatalog.All[i];
            if (perk.MaxRanks <= 0)
                continue;

            var avail = BuildOperations.CheckPerkAvailability(_session.Player, perk.Id);
            int taken = _session.Player.GetPerkRankCount(perk.Id);
            string rankSuffix = perk.MaxRanks > 1 ? $" ({taken}/{perk.MaxRanks})" : "";
            var item = new PerkListItem(perk.Id, $"{perk.Name}{rankSuffix}", avail.IsAvailable);

            if (avail.IsAvailable)
                availableItems.Add(item);
            else
                unavailableItems.Add(item);
        }

        _listPerks.BeginUpdate();
        _listPerks.Items.Clear();

        foreach (var item in availableItems)
            _listPerks.Items.Add(item);

        if (unavailableItems.Count > 0)
        {
            _listPerks.Items.Add(new PerkListItem(-1, string.Empty, IsAvailable: false, IsSeparator: true));
            foreach (var item in unavailableItems)
                _listPerks.Items.Add(item);
        }
        _listPerks.EndUpdate();

        if (_listPerks.Items.Count == 0)
        {
            SetPlainText(_txtDescription, "Нет перков в каталоге.");
            SetPlainText(_txtRequirements, string.Empty);
            _lblStatus.Text = string.Empty;
            _btnSelect.Enabled = false;
            return;
        }

        int selectIndex = 0;
        if (previousId.HasValue)
        {
            for (int i = 0; i < _listPerks.Items.Count; i++)
            {
                var item = (PerkListItem)_listPerks.Items[i];
                if (!item.IsSeparator && item.PerkId == previousId.Value)
                {
                    selectIndex = i;
                    break;
                }
            }
        }
        if (((PerkListItem)_listPerks.Items[selectIndex]).IsSeparator && _listPerks.Items.Count > selectIndex + 1)
            selectIndex++;

        _listPerks.SelectedIndex = selectIndex;
        UpdateSelectedPerkDetails();
    }

    private void ListPerks_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listPerks.Items.Count)
            return;

        var item = (PerkListItem)_listPerks.Items[e.Index];
        if (item.IsSeparator)
        {
            using var bg = new SolidBrush(_listPerks.BackColor);
            e.Graphics.FillRectangle(bg, e.Bounds);
            int midY = e.Bounds.Top + e.Bounds.Height / 2;
            using var pen = new Pen(_theme.BorderColor, 1f);
            e.Graphics.DrawLine(pen, e.Bounds.Left + 6, midY, e.Bounds.Right - 6, midY);
            return;
        }

        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        Color back;
        Color fore;
        if (isSelected)
        {
            back = item.IsAvailable ? _theme.SelectionBack : _theme.DangerText;
            fore = Color.White;
        }
        else
        {
            back = _listPerks.BackColor;
            fore = item.IsAvailable ? _theme.ForePrimary : _theme.DangerText;
        }

        using (var bgBrush = new SolidBrush(back))
            e.Graphics.FillRectangle(bgBrush, e.Bounds);

        var textBounds = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 8), e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            item.DisplayText,
            e.Font ?? Font,
            textBounds,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    private void SetPlainText(RichTextBox box, string text)
    {
        box.Clear();
        using var regularFont = new Font(box.Font, FontStyle.Regular);
        box.SelectionFont = regularFont;
        box.SelectionColor = _theme.ForePrimary;
        box.AppendText(text);
        box.SelectionStart = 0;
    }

    private void ListPerks_SelectedIndexChanged(object? sender, EventArgs e)
    {
        UpdateSelectedPerkDetails();
    }

    private void UpdateSelectedPerkDetails()
    {
        if (_listPerks.SelectedItem is not PerkListItem item || item.IsSeparator)
        {
            _txtDescription.Clear();
            _txtRequirements.Clear();
            _btnSelect.Enabled = false;
            _lblStatus.Text = string.Empty;
            return;
        }

        var perk = PerkCatalog.GetById(item.PerkId);
        var state = _session.Player;
        var computed = _session.Computed;
        var avail = BuildOperations.CheckPerkAvailability(state, perk.Id);

        // Top block: description
        _txtDescription.Clear();
        using var regularFont = new Font(_txtDescription.Font, FontStyle.Regular);
        using var boldFont = new Font(_txtDescription.Font, FontStyle.Bold);

        _txtDescription.SelectionFont = regularFont;
        _txtDescription.SelectionColor = _theme.ForePrimary;
        _txtDescription.AppendText(perk.Description);

        if (!string.IsNullOrWhiteSpace(perk.WarningNote))
        {
            Color darkOrange = _theme.Mode == ThemeMode.DarkGray
                ? Color.FromArgb(234, 118, 28)
                : Color.FromArgb(194, 65, 12);
            _txtDescription.SelectionFont = boldFont;
            _txtDescription.SelectionColor = darkOrange;
            _txtDescription.AppendText($"\n\n{perk.WarningNote}");
        }

        if (perk.RequiredKarma > 0)
        {
            _txtDescription.SelectionFont = boldFont;
            _txtDescription.SelectionColor = _theme.WarningText;
            _txtDescription.AppendText($"\n\nТребуется карма: +{perk.RequiredKarma}");
        }

        if (perk.MutuallyExclusivePerkIds.Length > 0)
        {
            var names = string.Join(", ", perk.MutuallyExclusivePerkIds.Select(id => $"«{PerkCatalog.GetById(id).Name}»"));
            _txtDescription.SelectionFont = regularFont;
            _txtDescription.SelectionColor = _theme.ForeSecondary;
            _txtDescription.AppendText($"\n\nВзаимоисключающий с: {names}.");
        }

        _txtDescription.SelectionStart = 0;
        _txtDescription.ScrollToCaret();

        // Bottom block: line-by-line requirements
        _txtRequirements.Clear();
        using var reqReg = new Font(_txtRequirements.Font, FontStyle.Regular);
        using var reqBold = new Font(_txtRequirements.Font, FontStyle.Bold);

        void AppendReqLine(string text, bool isMet, bool isInfoOnly = false)
        {
            if (_txtRequirements.TextLength > 0)
                _txtRequirements.AppendText("\n");
            _txtRequirements.SelectionFont = (!isMet && !isInfoOnly) ? reqBold : reqReg;
            _txtRequirements.SelectionColor = isInfoOnly
                ? _theme.WarningText
                : (isMet ? _theme.SuccessText : _theme.DangerText);
            _txtRequirements.AppendText($"• {text}");
        }

        AppendReqLine($"Уровень ≥ {perk.MinLevel} (текущий: {state.Level})", state.Level >= perk.MinLevel);

        int taken = state.GetPerkRankCount(perk.Id);
        if (perk.MaxRanks <= 0)
            AppendReqLine("Недоступен (0 рангов в каталоге AWTD)", false);
        else
            AppendReqLine($"Ранги: {taken}/{perk.MaxRanks}", taken < perk.MaxRanks);

        if (perk.IsHereAndNow)
            AppendReqLine($"Уровень < {GameConstants.MaxLevel} (текущий: {state.Level})", state.Level < GameConstants.MaxLevel);

        if (perk.IsExtraTag)
            AppendReqLine("Дополнительный тег ещё не выбран", !state.ExtraTaggedSkill.HasValue);

        for (int s = 0; s < GameConstants.StatCount; s++)
        {
            if (perk.StatBonuses[s] > 0)
            {
                int cur = computed.EffectiveStats[s];
                AppendReqLine($"{StatNames[s]} < {GameConstants.MaxTotalStat} (текущее: {cur})", cur < GameConstants.MaxTotalStat);
            }
        }

        for (int s = 0; s < GameConstants.StatCount; s++)
        {
            int req = perk.RequiredStats[s];
            if (req > 0)
            {
                int cur = computed.EffectiveStats[s];
                AppendReqLine($"{StatNames[s]} ≥ {req} (текущее: {cur})", cur >= req);
            }
        }

        int paramLimit = Math.Min(ParamNames.Length, perk.RequiredParams.Length);
        for (int p = 0; p < paramLimit; p++)
        {
            int req = perk.RequiredParams[p];
            if (req > 0)
            {
                int cur = computed.EffectiveParams[p];
                AppendReqLine($"{ParamNames[p]} ≥ {req} (текущее: {cur})", cur >= req);
            }
        }

        for (int sk = 0; sk < GameConstants.SkillCount; sk++)
        {
            int req = perk.RequiredSkills[sk];
            if (req > 0)
            {
                int cur = computed.EffectiveSkills[sk];
                AppendReqLine($"{GameCatalog.Skills[sk].Name} ≥ {req}% (текущее: {cur}%)", cur >= req);
            }
        }

        foreach (int exclId in perk.MutuallyExclusivePerkIds)
        {
            string exclName = PerkCatalog.GetById(exclId).Name;
            bool blocked = state.HasPerk(exclId);
            AppendReqLine(blocked ? $"Несовместим с взятым «{exclName}»" : $"Несовместим с «{exclName}»", !blocked);
        }

        if (perk.RequiredKarma > 0)
            AppendReqLine($"Карма ≥ +{perk.RequiredKarma} (не проверяется в калькуляторе)", true, isInfoOnly: true);

        if (state.PendingPerkPoints <= 0)
            AppendReqLine("Нет доступных очков выбора перка", false);

        if (state.SelectedPerks.Count >= GameConstants.MaxSelectedPerks)
            AppendReqLine($"Лимит выбранных перков ({GameConstants.MaxSelectedPerks})", false);

        _txtRequirements.SelectionStart = 0;
        _txtRequirements.ScrollToCaret();

        _btnSelect.Enabled = avail.IsAvailable;
        _lblStatus.Text = avail.IsAvailable ? string.Empty : "Перк недоступен в текущих условиях";
    }

    private void BtnSelect_Click(object? sender, EventArgs e)
    {
        if (_listPerks.SelectedItem is not PerkListItem item || item.IsSeparator)
            return;

        // Re-verify requirements at the moment of confirmation!
        var avail = BuildOperations.CheckPerkAvailability(_session.Player, item.PerkId);
        if (!avail.IsAvailable)
        {
            MessageBox.Show(this, string.Join("\n", avail.Reasons), "Перк недоступен", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            PopulateAvailablePerks();
            return;
        }

        SelectedPerkId = item.PerkId;
        DialogResult = DialogResult.OK;
        Close();
    }
}
