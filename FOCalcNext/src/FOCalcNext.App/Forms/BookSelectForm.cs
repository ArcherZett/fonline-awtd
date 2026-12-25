using FOCalcNext.App.Theming;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;
using FOCalcNext.Core.Engine;

namespace FOCalcNext.App.Forms;

/// <summary>
/// Modal dialog for immediately reading max available books (+10, or +15 with Bookworm)
/// for any clicked skill without an extra confirmation button.
/// </summary>
public sealed class BookSelectForm : Form
{
    private readonly BuildSession _session;
    private readonly AppTheme _theme;
    private readonly Action _onChanged;

    private readonly Label _lblHint = new();
    private readonly Label _lblSummary = new();
    private readonly Dictionary<SkillId, Button> _skillButtons = new();
    private readonly Button _btnClose = new();

    public BookSelectForm(BuildSession session, AppTheme theme, Action onChanged)
    {
        _session = session;
        _theme = theme;
        _onChanged = onChanged;

        Text = "Выбрать книги";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(492, 412);
        Font = new Font("Segoe UI", 9.25f);

        _lblHint.Location = new Point(12, 10);
        _lblHint.Size = new Size(468, 20);
        _lblHint.Tag = "muted";

        int colWidth = 228;
        int rowHeight = 30;
        int colGap = 12;
        int rowGap = 6;
        int startX = 12;
        int startY = 36;

        for (int i = 0; i < GameCatalog.Skills.Count; i++)
        {
            var skill = GameCatalog.Skills[i];
            int col = i / 9;
            int row = i % 9;

            var btn = new Button
            {
                Location = new Point(startX + col * (colWidth + colGap), startY + row * (rowHeight + rowGap)),
                Size = new Size(colWidth, rowHeight),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0),
                Tag = skill.Id
            };
            btn.Click += SkillButton_Click;
            _skillButtons[skill.Id] = btn;
            Controls.Add(btn);
        }

        _lblSummary.Location = new Point(12, 366);
        _lblSummary.Size = new Size(340, 26);
        _lblSummary.TextAlign = ContentAlignment.MiddleLeft;
        _lblSummary.Font = new Font("Segoe UI", 9.25f, FontStyle.Bold);

        _btnClose.Text = "Закрыть";
        _btnClose.Location = new Point(360, 364);
        _btnClose.Size = new Size(120, 34);
        _btnClose.DialogResult = DialogResult.Cancel;

        Controls.AddRange(new Control[] { _lblHint, _lblSummary, _btnClose });
        CancelButton = _btnClose;

        _theme.ApplyToForm(this);
        RefreshButtons();
    }

    private void SkillButton_Click(object? sender, EventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not SkillId skillId)
            return;

        int readBefore = _session.Player.BooksReadBySkill[(int)skillId];
        var skillName = GameCatalog.GetSkill(skillId).Name;
        if (readBefore > 0)
        {
            int cleared = BuildOperations.ResetBooksForSkill(_session.Player, skillId);
            _session.AppendActionLog($"Книги «{skillName}» сброшены ({cleared} шт.).");
            _onChanged();
        }
        else
        {
            int gained = BuildOperations.ReadMaxBooksForSkill(_session.Player, skillId);
            if (gained > 0)
            {
                var maxBooks = _session.Computed.MaxBooksPerSkill;
                int readNow = _session.Player.BooksReadBySkill[(int)skillId];
                _session.AppendActionLog($"Книги «{skillName}»: +{gained}% ({readNow}/{maxBooks}).");
            }
            else
            {
                _session.AppendActionLog($"Книги «{skillName}»: лимит книг или навыка уже достигнут.");
            }
            _onChanged();
        }

        RefreshButtons();
    }

    private void RefreshButtons()
    {
        var computed = _session.Computed;
        int maxBooks = computed.MaxBooksPerSkill;
        _lblHint.Text = $"Нажмите на навык: прочитать до {maxBooks} книг (повторно — сбросить).";

        foreach (var skill in GameCatalog.Skills)
        {
            int idx = (int)skill.Id;
            int read = _session.Player.BooksReadBySkill[idx];
            int currentVal = computed.EffectiveSkills[idx];
            bool blockedAtCap = read == 0 && currentVal >= GameConstants.MaxSkillValue;

            var btn = _skillButtons[skill.Id];
            btn.Text = $"{skill.Name} ({read}/{maxBooks})";
            btn.Enabled = !blockedAtCap;

            if (read > 0)
            {
                btn.BackColor = _theme.AppliedItemBack;
                btn.ForeColor = _theme.AppliedItemFore;
            }
            else if (blockedAtCap)
            {
                btn.BackColor = _theme.SurfaceBack;
                btn.ForeColor = _theme.ForeDisabled;
            }
            else
            {
                btn.BackColor = _theme.ButtonBack;
                btn.ForeColor = _theme.ForePrimary;
            }
        }

        _lblSummary.Text = $"Итого книг: {_session.Player.TotalBooksRead} (+{computed.TotalBookBonusPercent}%)";
    }
}
