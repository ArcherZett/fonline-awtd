using FOCalcNext.App.Theming;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.App.Forms;

public sealed class QuestSelectForm : Form
{
    private sealed record QuestListItem(QuestId Id, string Name)
    {
        public override string ToString() => Name;
    }

    private readonly BuildSession _session;
    private readonly AppTheme _theme;
    private readonly Action _onChanged;
    private readonly Action<string>? _onMicroLog;
    private readonly bool _ignoreRequirements;

    private readonly ListBox _listQuests = new();
    private readonly Label _lblCounts = new();
    private readonly Label _lblConflict = new();
    private readonly GroupBox _grpHolodisk = new();
    private readonly Button _btnHolodiskMinus = new();
    private readonly Label _lblHolodiskCount = new();
    private readonly Button _btnHolodiskPlus = new();
    private readonly Button _btnHolodiskX10 = new();
    private readonly Label _lblHolodiskFreeSp = new();
    private readonly RichTextBox _txtDescription = new();
    private readonly Button _btnApplySelected = new();
    private readonly Button _btnRemoveSelected = new();
    private readonly Button _btnClose = new();
    private bool _syncingSelection;
    private int _restoreToggleIndex = -1;
    private bool _restoreToggleWasSelected;
    private HashSet<QuestId> _previousSelectedQuestIds = new();
    private readonly int _initialHolodiskSteps;

    public QuestSelectForm(
        BuildSession session,
        AppTheme theme,
        Action onChanged,
        bool ignoreRequirements = false,
        Action<string>? onMicroLog = null)
    {
        _session = session;
        _theme = theme;
        _onChanged = onChanged;
        _ignoreRequirements = ignoreRequirements;
        _onMicroLog = onMicroLog;
        _initialHolodiskSteps = _session.Player.HolodiskSteps;

        Text = "Задания (квесты)";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(748, 620);
        Font = new Font("Segoe UI", 9.25f);

        // Exact fit for 16 quests: 16 * 26 + 2 = 418px (no scrollbar, no dead space).
        _listQuests.Location = new Point(12, 12);
        _listQuests.Size = new Size(410, 418);
        _listQuests.IntegralHeight = false;
        _listQuests.SelectionMode = SelectionMode.MultiSimple;
        _listQuests.DrawMode = DrawMode.OwnerDrawFixed;
        _listQuests.ItemHeight = 26;
        _listQuests.DrawItem += ListQuests_DrawItem;
        _listQuests.MouseDown += ListQuests_MouseDown;
        _listQuests.SelectedIndexChanged += ListQuests_SelectedIndexChanged;

        _lblCounts.Location = new Point(12, 436);
        _lblCounts.Size = new Size(410, 20);
        _lblCounts.Tag = "muted";

        _lblConflict.Location = new Point(12, 458);
        _lblConflict.Size = new Size(410, 44);
        _lblConflict.Tag = "warning";
        _lblConflict.Text = string.Empty;

        _grpHolodisk.Text = "Голодиск (+6 своб. очков навыков, до 10 раз, без требований)";
        _grpHolodisk.Location = new Point(12, 508);
        _grpHolodisk.Size = new Size(410, 56);

        _btnHolodiskMinus.Text = "−";
        _btnHolodiskMinus.Location = new Point(10, 20);
        _btnHolodiskMinus.Size = new Size(32, 26);
        _btnHolodiskMinus.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        _btnHolodiskMinus.Click += (_, _) => StepHolodisk(-1);

        _lblHolodiskCount.Location = new Point(46, 20);
        _lblHolodiskCount.Size = new Size(132, 26);
        _lblHolodiskCount.TextAlign = ContentAlignment.MiddleCenter;
        _lblHolodiskCount.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

        _btnHolodiskPlus.Text = "+";
        _btnHolodiskPlus.Location = new Point(182, 20);
        _btnHolodiskPlus.Size = new Size(32, 26);
        _btnHolodiskPlus.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
        _btnHolodiskPlus.Click += (_, _) => StepHolodisk(1);

        _btnHolodiskX10.Text = "х10";
        _btnHolodiskX10.Location = new Point(218, 20);
        _btnHolodiskX10.Size = new Size(42, 26);
        _btnHolodiskX10.Font = new Font("Segoe UI", 8.75f, FontStyle.Bold);
        _btnHolodiskX10.Click += (_, _) => StepHolodisk(GameConstants.MaxHolodiskSteps - _session.Player.HolodiskSteps);

        _lblHolodiskFreeSp.Location = new Point(264, 20);
        _lblHolodiskFreeSp.Size = new Size(136, 26);
        _lblHolodiskFreeSp.TextAlign = ContentAlignment.MiddleRight;
        _lblHolodiskFreeSp.Tag = "muted";

        _grpHolodisk.Controls.AddRange(new Control[]
        {
            _btnHolodiskMinus, _lblHolodiskCount, _btnHolodiskPlus, _btnHolodiskX10, _lblHolodiskFreeSp
        });

        _txtDescription.Location = new Point(434, 12);
        _txtDescription.Size = new Size(302, 552);
        _txtDescription.ReadOnly = true;
        _txtDescription.WordWrap = true;
        _txtDescription.ScrollBars = RichTextBoxScrollBars.Vertical;
        _txtDescription.DetectUrls = false;
        _txtDescription.Font = new Font("Segoe UI", 9.25f);

        _btnApplySelected.Text = "Применить выбранные";
        _btnApplySelected.Location = new Point(12, 574);
        _btnApplySelected.Size = new Size(200, 34);
        _btnApplySelected.Click += BtnApplySelected_Click;

        _btnRemoveSelected.Text = "Отменить выбранные";
        _btnRemoveSelected.Location = new Point(222, 574);
        _btnRemoveSelected.Size = new Size(200, 34);
        _btnRemoveSelected.Click += BtnRemoveSelected_Click;

        _btnClose.Text = "Закрыть";
        _btnClose.Location = new Point(434, 574);
        _btnClose.Size = new Size(302, 34);
        _btnClose.DialogResult = DialogResult.Cancel;

        Controls.AddRange(new Control[]
        {
            _listQuests, _lblCounts, _lblConflict, _grpHolodisk, _txtDescription,
            _btnApplySelected, _btnRemoveSelected, _btnClose
        });
        CancelButton = _btnClose;

        _theme.ApplyToForm(this);
        Populate();
    }

    private void Populate()
    {
        _listQuests.BeginUpdate();
        _listQuests.Items.Clear();
        for (int i = 0; i < GameCatalog.Quests.Count; i++)
        {
            var q = GameCatalog.Quests[i];
            _listQuests.Items.Add(new QuestListItem(q.Id, q.Name));
        }
        _listQuests.EndUpdate();

        UpdateDetailsAndButtons();
    }

    private bool HasMutualExclusionInSelection(IReadOnlyList<QuestListItem> selected, out string? conflictMessage)
    {
        var selectedIds = selected.Select(x => x.Id).ToHashSet();
        foreach (var item in selected)
        {
            var def = GameCatalog.GetQuest(item.Id);
            if (def.MutuallyExclusiveQuestIds == null)
                continue;

            foreach (var excl in def.MutuallyExclusiveQuestIds)
            {
                if (selectedIds.Contains(excl))
                {
                    conflictMessage = $"Квесты «{def.Name}» и «{GameCatalog.GetQuest(excl).Name}» взаимоисключающие: можно выбрать только один.";
                    return true;
                }
            }
        }
        conflictMessage = null;
        return false;
    }

    private QuestId? GetSelectionBlocker(QuestId questId, IReadOnlyCollection<QuestId> selectedIds)
    {
        var def = GameCatalog.GetQuest(questId);
        if (def.MutuallyExclusiveQuestIds == null)
            return null;

        foreach (var excl in def.MutuallyExclusiveQuestIds)
        {
            if (selectedIds.Contains(excl))
                return excl;
        }
        return null;
    }

    private QuestId? GetActiveOrSelectedBlocker(QuestId questId, IReadOnlyCollection<QuestId> selectedIds)
    {
        if (_session.Player.AppliedQuestIds.Contains(questId))
            return null;

        return BuildOperations.GetBlockingQuest(_session.Player, questId)
            ?? GetSelectionBlocker(questId, selectedIds);
    }

    private static (Rectangle QuestRect, Rectangle BuyRect) GetModeToggleRects(Rectangle bounds)
    {
        var buyRect = new Rectangle(bounds.Right - 64, bounds.Y + 2, 58, Math.Max(0, bounds.Height - 4));
        var questRect = new Rectangle(buyRect.Left - 50, bounds.Y + 2, 46, Math.Max(0, bounds.Height - 4));
        return (questRect, buyRect);
    }

    private void ListQuests_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        int idx = _listQuests.IndexFromPoint(e.Location);
        if (idx < 0 || idx >= _listQuests.Items.Count)
            return;

        var item = (QuestListItem)_listQuests.Items[idx];
        if (!BuildOperations.IsQuestPurchasable(item.Id))
            return;

        var rect = _listQuests.GetItemRectangle(idx);
        var (questRect, buyRect) = GetModeToggleRects(rect);
        bool hitQuest = questRect.Contains(e.Location);
        bool hitBuy = buyRect.Contains(e.Location);
        if (!hitQuest && !hitBuy)
            return;

        // Preserve current selection state so toggling Квест / Покупка doesn't accidentally deselect/select the row
        _restoreToggleIndex = idx;
        _restoreToggleWasSelected = _listQuests.GetSelected(idx);

        bool purchaseMode = hitBuy;
        if (BuildOperations.SetQuestPurchaseMode(_session.Player, item.Id, purchaseMode))
        {
            if (_session.Player.AppliedQuestIds.Contains(item.Id))
                _onChanged();
        }

        UpdateDetailsAndButtons();
        _listQuests.Invalidate();
    }

    private void ListQuests_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_syncingSelection)
            return;

        _syncingSelection = true;
        try
        {
            if (_restoreToggleIndex >= 0 && _restoreToggleIndex < _listQuests.Items.Count)
            {
                int restoreIdx = _restoreToggleIndex;
                bool restoreSel = _restoreToggleWasSelected;
                _restoreToggleIndex = -1;
                _listQuests.SetSelected(restoreIdx, restoreSel);
                return;
            }

            var currentSelected = new List<(int Index, QuestId Id)>();
            for (int i = 0; i < _listQuests.Items.Count; i++)
            {
                if (_listQuests.GetSelected(i))
                    currentSelected.Add((i, ((QuestListItem)_listQuests.Items[i]).Id));
            }

            // Keep previously valid selection first so clicking the conflicting counterpart never replaces or selects both
            var keptIds = new HashSet<QuestId>();
            foreach (var entry in currentSelected)
            {
                if (!_previousSelectedQuestIds.Contains(entry.Id))
                    continue;

                bool applied = _session.Player.AppliedQuestIds.Contains(entry.Id);
                bool blockedByApplied = !applied && BuildOperations.GetBlockingQuest(_session.Player, entry.Id).HasValue;
                if (blockedByApplied || (!applied && GetSelectionBlocker(entry.Id, keptIds).HasValue))
                    _listQuests.SetSelected(entry.Index, false);
                else
                    keptIds.Add(entry.Id);
            }

            foreach (var entry in currentSelected)
            {
                if (_previousSelectedQuestIds.Contains(entry.Id))
                    continue;

                bool applied = _session.Player.AppliedQuestIds.Contains(entry.Id);
                bool blockedByApplied = !applied && BuildOperations.GetBlockingQuest(_session.Player, entry.Id).HasValue;
                bool blockedByKept = !applied && GetSelectionBlocker(entry.Id, keptIds).HasValue;

                if (blockedByApplied || blockedByKept)
                    _listQuests.SetSelected(entry.Index, false);
                else
                    keptIds.Add(entry.Id);
            }

            _previousSelectedQuestIds = keptIds;
        }
        finally
        {
            _syncingSelection = false;
        }

        UpdateDetailsAndButtons();
        _listQuests.Invalidate();
    }

    private bool HasHolodiskChanges() => _session.Player.HolodiskSteps != _initialHolodiskSteps;

    private void StepHolodisk(int delta)
    {
        if (delta == 0)
            return;

        if (!BuildOperations.StepHolodisk(_session.Player, delta, out var error))
        {
            if (!string.IsNullOrEmpty(error))
                MessageBox.Show(this, error, "Голодиск", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _onMicroLog?.Invoke($"Голодиски: {_session.Player.HolodiskSteps}/{GameConstants.MaxHolodiskSteps}");
        _onChanged();
        UpdateDetailsAndButtons();
    }

    private void UpdateHolodiskUi()
    {
        int steps = _session.Player.HolodiskSteps;
        _lblHolodiskCount.Text = $"{steps}/{GameConstants.MaxHolodiskSteps} (+{steps * GameConstants.HolodiskSkillPointsPerStep} SP)";
        _lblHolodiskFreeSp.Text = $"Своб. SP: {_session.Player.FreeSkillPoints}";
        _btnHolodiskMinus.Enabled = steps > 0;
        _btnHolodiskPlus.Enabled = steps < GameConstants.MaxHolodiskSteps;
        _btnHolodiskX10.Enabled = steps < GameConstants.MaxHolodiskSteps;
    }

    private void UpdateDetailsAndButtons()
    {
        UpdateHolodiskUi();
        var selected = _listQuests.SelectedItems.OfType<QuestListItem>().ToList();
        int appliedTotal = _session.Player.AppliedQuestIds.Count;
        _lblCounts.Text = $"Выбрано: {selected.Count} | Выполнено: {appliedTotal}/{GameCatalog.Quests.Count}";

        bool hasSelectionConflict = HasMutualExclusionInSelection(selected, out var conflictText);
        if (hasSelectionConflict)
        {
            _lblConflict.Text = conflictText;
        }
        else
        {
            var selectedIds = selected.Select(x => x.Id).ToHashSet();
            var blockedItem = selected.FirstOrDefault(x => BuildOperations.GetBlockingQuest(_session.Player, x.Id).HasValue);
            if (blockedItem != null)
            {
                var blocker = BuildOperations.GetBlockingQuest(_session.Player, blockedItem.Id)!.Value;
                _lblConflict.Text = $"«{blockedItem.Name}» заблокировано активным квестом «{GameCatalog.GetQuest(blocker).Name}».";
            }
            else if (selectedIds.Any(id => id is QuestId.SfCaptainEnergy or QuestId.SfCaptainFirstAid or QuestId.SfCaptainBoth))
            {
                _lblConflict.Text = "Варианты квеста капитана в СФ взаимоисключающие: выберите один.";
            }
            else if (selectedIds.Any(id => id is QuestId.Perception or QuestId.Endurance))
            {
                _lblConflict.Text = "Квесты НКР (+1 ВС и +1 ВН) взаимоисключающие.";
            }
            else
            {
                _lblConflict.Text = "Взаимоисключающие: НКР (+1 ВС / +1 ВН) и варианты капитана СФ.";
            }
        }

        _txtDescription.Clear();
        using var regFont = new Font(_txtDescription.Font, FontStyle.Regular);
        using var boldFont = new Font(_txtDescription.Font, FontStyle.Bold);
        using var underlineFont = new Font(_txtDescription.Font, FontStyle.Underline);

        if (selected.Count == 0)
        {
            _txtDescription.SelectionFont = regFont;
            _txtDescription.SelectionColor = _theme.ForePrimary;
            _txtDescription.AppendText("Выберите одно или несколько заданий в списке слева.\n\nВзаимоисключающие группы:\n— «+1 ВС Квест НКР» и «+1 ВН Квест НКР».\n— Варианты квеста капитана в Сан-Франциско (+10% ЭО, +10% Санитара или оба при 110 Красноречия).");
            _txtDescription.SelectionStart = 0;
            _btnApplySelected.Enabled = HasHolodiskChanges();
            _btnRemoveSelected.Enabled = false;
            return;
        }

        int canApply = 0;
        int canRemove = 0;
        bool hasUnmetRequirements = false;

        bool actionPointsSelectedAndSatisfied = false;
        var selectedIdSet = selected.Select(x => x.Id).ToHashSet();
        if (!_session.Player.AppliedQuestIds.Contains(QuestId.ActionPoints) && selectedIdSet.Contains(QuestId.ActionPoints))
        {
            var apBlocker = BuildOperations.GetBlockingQuest(_session.Player, QuestId.ActionPoints);
            bool apPurchaseBypassed = BuildOperations.IsQuestPurchasedMode(_session.Player, QuestId.ActionPoints);
            bool apLevelBypassed = !apPurchaseBypassed && BuildOperations.IsQuestRequirementsBypassed(_session.Player, QuestId.ActionPoints);
            bool apBypassed = _ignoreRequirements || apPurchaseBypassed || apLevelBypassed;
            var apReqs = BuildOperations.GetQuestRequirements(_session.Player, QuestId.ActionPoints);
            actionPointsSelectedAndSatisfied = !apBlocker.HasValue && (apBypassed || !apReqs.Any(r => r.IsChecked && !r.IsMet));
        }

        CharacterBuildState evalState = _session.Player;
        if (actionPointsSelectedAndSatisfied)
        {
            evalState = _session.Player.DeepClone();
            evalState.AppliedQuestIds.Add(QuestId.ActionPoints);
        }

        for (int idx = 0; idx < selected.Count; idx++)
        {
            var item = selected[idx];
            var def = GameCatalog.GetQuest(item.Id);
            bool applied = _session.Player.AppliedQuestIds.Contains(item.Id);
            var blocker = BuildOperations.GetBlockingQuest(_session.Player, item.Id);
            var reqState = item.Id == QuestId.ValerieSmallRepair ? evalState : _session.Player;
            var reqs = BuildOperations.GetQuestRequirements(reqState, item.Id);
            bool isNcrQuest = item.Id is QuestId.Perception or QuestId.Endurance;
            bool purchaseBypassed = BuildOperations.IsQuestPurchasedMode(_session.Player, item.Id);
            bool levelBypassed = !purchaseBypassed && BuildOperations.IsQuestRequirementsBypassed(_session.Player, item.Id);
            bool bypassed = _ignoreRequirements || levelBypassed || purchaseBypassed;
            bool unmet = !applied && !bypassed && reqs.Any(r => r.IsChecked && !r.IsMet);
            bool enduranceAppliedAtLvl2 = applied
                && item.Id == QuestId.Endurance
                && _session.Player.QuestAppliedLevels != null
                && _session.Player.QuestAppliedLevels.TryGetValue(QuestId.Endurance, out int appLvl)
                && appLvl == 2;

            string status;
            Color headerColor = _theme.ForePrimary;
            if (applied)
            {
                if (purchaseBypassed)
                    status = "[Выполнено — Покупка: 1 000 000]";
                else if (enduranceAppliedAtLvl2)
                    status = "[Выполнено — 1 000 000 (2 ур.)]";
                else if (isNcrQuest)
                    status = "[Выполнено — Квест: 50 000]";
                else
                    status = "[Выполнено]";
                headerColor = _theme.SuccessText;
                if (def.IsRemovable) canRemove++;
            }
            else if (blocker.HasValue)
            {
                status = $"[Заблокировано: «{GameCatalog.GetQuest(blocker.Value).Name}»]";
                headerColor = _theme.WarningText;
            }
            else if (unmet)
            {
                status = isNcrQuest ? "[Не выполнены требования — Квест: 50 000]" : "[Не выполнены требования]";
                headerColor = _theme.DangerText;
                hasUnmetRequirements = true;
            }
            else if (purchaseBypassed)
            {
                status = "[Доступно — Покупка: 1 000 000]";
                headerColor = _theme.SuccessText;
                canApply++;
            }
            else if (_ignoreRequirements)
            {
                status = isNcrQuest ? "[Доступно — Квест: 50 000, треб. откл.]" : "[Доступно — требования отключены]";
                headerColor = _theme.SuccessText;
                canApply++;
            }
            else if (levelBypassed)
            {
                status = item.Id == QuestId.Endurance
                    ? $"[Доступно на {def.BypassAllRequirementsAtLevel} ур. — 1 000 000, без обычных требований]"
                    : $"[Доступно на {def.BypassAllRequirementsAtLevel} ур. — без обычных требований]";
                headerColor = _theme.SuccessText;
                canApply++;
            }
            else
            {
                status = isNcrQuest ? "[Доступно — Квест: 50 000]" : "[Не выполнено]";
                canApply++;
            }

            if (idx > 0)
                _txtDescription.AppendText("\n\n");

            _txtDescription.SelectionFont = boldFont;
            _txtDescription.SelectionColor = headerColor;
            _txtDescription.AppendText($"• {def.Name} {status}\n");

            _txtDescription.SelectionFont = regFont;
            _txtDescription.SelectionColor = _theme.ForePrimary;
            _txtDescription.AppendText(def.Description);

            if (!string.IsNullOrWhiteSpace(def.BoldHint))
            {
                _txtDescription.SelectionFont = boldFont;
                _txtDescription.SelectionColor = _theme.ForePrimary;
                _txtDescription.AppendText($"\n{def.BoldHint}");
            }

            if (reqs.Count > 0)
            {
                _txtDescription.SelectionFont = boldFont;
                _txtDescription.SelectionColor = _theme.ForePrimary;
                _txtDescription.AppendText("\nТребования:");

                foreach (var req in reqs)
                {
                    _txtDescription.SelectionFont = regFont;
                    _txtDescription.SelectionColor = _theme.ForePrimary;
                    _txtDescription.AppendText("\n— ");
                    if (req.IsBoldDisplayOnly)
                    {
                        _txtDescription.SelectionFont = boldFont;
                        _txtDescription.SelectionColor = _theme.ForePrimary;
                        _txtDescription.AppendText(req.Text);
                    }
                    else if (req.IsBoldWarning)
                    {
                        _txtDescription.SelectionFont = boldFont;
                        _txtDescription.SelectionColor = bypassed ? _theme.ForeSecondary : (req.IsMet ? _theme.SuccessText : _theme.DangerText);
                        _txtDescription.AppendText(req.Text);
                    }
                    else if (!req.IsChecked)
                    {
                        _txtDescription.SelectionFont = underlineFont;
                        _txtDescription.SelectionColor = _theme.ForePrimary;
                        _txtDescription.AppendText(req.Text);
                    }
                    else if (bypassed)
                    {
                        _txtDescription.SelectionFont = regFont;
                        _txtDescription.SelectionColor = _theme.ForeSecondary;
                        _txtDescription.AppendText(req.Text);
                    }
                    else if (!req.IsMet)
                    {
                        _txtDescription.SelectionFont = boldFont;
                        _txtDescription.SelectionColor = _theme.DangerText;
                        _txtDescription.AppendText(req.Text);
                    }
                    else
                    {
                        _txtDescription.SelectionFont = regFont;
                        _txtDescription.SelectionColor = _theme.SuccessText;
                        _txtDescription.AppendText(req.Text);
                    }
                }
            }
        }

        _txtDescription.SelectionStart = 0;
        _txtDescription.ScrollToCaret();
        _btnApplySelected.Enabled = (canApply > 0 && !hasSelectionConflict && !hasUnmetRequirements) || HasHolodiskChanges();
        _btnRemoveSelected.Enabled = canRemove > 0;
    }

    private void BtnApplySelected_Click(object? sender, EventArgs e)
    {
        var selected = _listQuests.SelectedItems.OfType<QuestListItem>().ToList();
        var pending = selected.Where(item => !_session.Player.AppliedQuestIds.Contains(item.Id)).ToList();

        if (pending.Count == 0 && HasHolodiskChanges())
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        if (HasMutualExclusionInSelection(selected, out var conflictText))
        {
            MessageBox.Show(this, conflictText, "Конфликт заданий", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var ordered = selected
            .OrderBy(item =>
            {
                var def = GameCatalog.GetQuest(item.Id);
                return (def.RequiredQuestIds != null && def.RequiredQuestIds.Length > 0) ? 1 : 0;
            })
            .ToList();

        var validationClone = _session.Player.DeepClone();
        var unmetErrors = new List<string>();
        foreach (var item in ordered)
        {
            if (validationClone.AppliedQuestIds.Contains(item.Id))
                continue;
            var unmet = BuildOperations.GetUnmetQuestRequirements(validationClone, item.Id, _ignoreRequirements);
            if (unmet.Count > 0)
                unmetErrors.Add($"«{item.Name}»: не выполнено — {string.Join(", ", unmet)}.");
            else if (!BuildOperations.GetBlockingQuest(validationClone, item.Id).HasValue)
                validationClone.AppliedQuestIds.Add(item.Id);
        }
        if (unmetErrors.Count > 0)
        {
            MessageBox.Show(this, string.Join("\n", unmetErrors), "Требования не выполнены", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            UpdateDetailsAndButtons();
            return;
        }

        var appliedNames = new List<string>();
        bool changed = false;
        var blocked = new List<string>();
        foreach (var item in ordered)
        {
            if (_session.Player.AppliedQuestIds.Contains(item.Id))
                continue;

            var blocker = BuildOperations.GetBlockingQuest(_session.Player, item.Id);
            if (blocker.HasValue)
            {
                blocked.Add($"«{item.Name}» заблокировано квестом «{GameCatalog.GetQuest(blocker.Value).Name}».");
                continue;
            }

            if (BuildOperations.ApplyQuest(_session.Player, item.Id, _ignoreRequirements))
            {
                changed = true;
                appliedNames.Add(item.Name);
            }
        }

        if (changed)
        {
            _onMicroLog?.Invoke(appliedNames.Count == 1
                ? $"Выполнено задание: {appliedNames[0]}"
                : $"Выполнено заданий: {appliedNames.Count}");
            _onChanged();
        }

        if (blocked.Count > 0)
            MessageBox.Show(this, string.Join("\n", blocked), "Часть заданий не применена", MessageBoxButtons.OK, MessageBoxIcon.Information);

        if (changed || HasHolodiskChanges())
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        UpdateDetailsAndButtons();
        _listQuests.Invalidate();
    }

    private void BtnRemoveSelected_Click(object? sender, EventArgs e)
    {
        var removedNames = new List<string>();
        bool changed = false;
        foreach (var item in _listQuests.SelectedItems.OfType<QuestListItem>())
        {
            if (BuildOperations.RemoveQuest(_session.Player, item.Id))
            {
                changed = true;
                removedNames.Add(item.Name);
            }
        }

        if (changed)
        {
            _onMicroLog?.Invoke(removedNames.Count == 1
                ? $"Отменено задание: {removedNames[0]}"
                : $"Отменено заданий: {removedNames.Count}");
            _onChanged();
        }

        UpdateDetailsAndButtons();
        _listQuests.Invalidate();
    }

    private void ListQuests_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _listQuests.Items.Count)
            return;

        var item = (QuestListItem)_listQuests.Items[e.Index];
        var selectedIds = _listQuests.SelectedItems.OfType<QuestListItem>().Select(x => x.Id).ToHashSet();
        bool applied = _session.Player.AppliedQuestIds.Contains(item.Id);
        bool blocked = GetActiveOrSelectedBlocker(item.Id, selectedIds).HasValue;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        Color back = selected
            ? _theme.SelectionBack
            : (applied ? _theme.AppliedItemBack : (blocked ? _theme.SurfaceBack : _theme.InputBack));
        Color fore = blocked
            ? _theme.ForeDisabled
            : (selected ? _theme.SelectionFore : (applied ? _theme.AppliedItemFore : _theme.ForePrimary));

        using var backBrush = new SolidBrush(back);
        e.Graphics.FillRectangle(backBrush, e.Bounds);

        var font = e.Font ?? Font;
        bool isPurchasable = BuildOperations.IsQuestPurchasable(item.Id);
        int badgeWidth = applied ? 40 : (blocked ? 46 : 0);
        int toggleReserve = isPurchasable ? 120 : 0;
        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - badgeWidth - toggleReserve - 16), e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            item.Name,
            font,
            textRect,
            fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (isPurchasable)
        {
            var (questRect, buyRect) = GetModeToggleRects(e.Bounds);
            bool isBuy = BuildOperations.IsQuestPurchasedMode(_session.Player, item.Id);

            if (applied || blocked)
            {
                var badgeRect = new Rectangle(questRect.Left - badgeWidth - 2, e.Bounds.Y, badgeWidth, e.Bounds.Height);
                TextRenderer.DrawText(
                    e.Graphics,
                    applied ? "Вып." : "Блок.",
                    font,
                    badgeRect,
                    fore,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

            using var activeFont = new Font(font.FontFamily, font.Size, FontStyle.Bold | FontStyle.Underline);
            Color activeFore = (selected || applied) ? fore : _theme.Accent;
            Color inactiveFore = (selected || applied)
                ? Color.FromArgb(185, fore)
                : _theme.ForeDisabled;

            TextRenderer.DrawText(
                e.Graphics,
                "Квест",
                !isBuy ? activeFont : font,
                questRect,
                !isBuy ? activeFore : inactiveFore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                e.Graphics,
                "Покупка",
                isBuy ? activeFont : font,
                buyRect,
                isBuy ? activeFore : inactiveFore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        }
        else if (applied || blocked)
        {
            var badgeRect = new Rectangle(e.Bounds.Right - badgeWidth - 4, e.Bounds.Y, badgeWidth, e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                applied ? "Вып." : "Блок.",
                font,
                badgeRect,
                fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
        }

        e.DrawFocusRectangle();
    }
}
