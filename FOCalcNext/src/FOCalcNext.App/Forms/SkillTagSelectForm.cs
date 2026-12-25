using FOCalcNext.App.Theming;
using FOCalcNext.Core.Catalog;
using FOCalcNext.Core.Domain;

namespace FOCalcNext.App.Forms;

public sealed class SkillTagSelectForm : Form
{
    private sealed record SkillListItem(SkillId SkillId, string Name)
    {
        public override string ToString() => Name;
    }

    private readonly CharacterBuildState _state;
    private readonly ListBox _listSkills = new();
    private readonly Label _lblInfo = new();
    private readonly Button _btnSelect = new();
    private readonly Button _btnCancel = new();

    public SkillId? SelectedSkillId { get; private set; }

    public SkillTagSelectForm(CharacterBuildState state, AppTheme theme)
    {
        _state = state;

        Text = "Выбор дополнительного навыка";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(340, 340);

        _lblInfo.Location = new Point(12, 10);
        _lblInfo.Size = new Size(316, 32);
        _lblInfo.Text = "Выберите 4-й навык для тега (+20% и ускоренная прокачка):";

        _listSkills.Location = new Point(12, 46);
        _listSkills.Size = new Size(316, 236);

        _btnSelect.Text = "Выбрать";
        _btnSelect.Location = new Point(116, 294);
        _btnSelect.Size = new Size(100, 32);
        _btnSelect.Click += BtnSelect_Click;

        _btnCancel.Text = "Отмена";
        _btnCancel.Location = new Point(228, 294);
        _btnCancel.Size = new Size(100, 32);
        _btnCancel.DialogResult = DialogResult.Cancel;

        Controls.AddRange(new Control[] { _lblInfo, _listSkills, _btnSelect, _btnCancel });
        AcceptButton = _btnSelect;
        CancelButton = _btnCancel;

        theme.ApplyToForm(this);
        Populate();
    }

    private void Populate()
    {
        _listSkills.Items.Clear();
        for (int i = 0; i < GameCatalog.Skills.Count; i++)
        {
            var skill = GameCatalog.Skills[i];
            if (!_state.IsSkillTagged(skill.Id))
                _listSkills.Items.Add(new SkillListItem(skill.Id, skill.Name));
        }

        if (_listSkills.Items.Count == 0)
        {
            _lblInfo.Text = "Все навыки уже отмечены.";
            _btnSelect.Enabled = false;
            return;
        }

        _btnSelect.Enabled = true;
        _listSkills.SelectedIndex = 0;
    }

    private void BtnSelect_Click(object? sender, EventArgs e)
    {
        if (_listSkills.SelectedItem is not SkillListItem item)
            return;

        SelectedSkillId = item.SkillId;
        DialogResult = DialogResult.OK;
        Close();
    }
}
