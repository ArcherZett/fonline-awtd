using System.Runtime.InteropServices;
using FOCalcNext.App.Theming;

namespace FOCalcNext.App.Forms;

public sealed class BuildCodeForm : Form
{
    private readonly AppTheme _theme;
    private readonly Label _lblMessage = new();
    private readonly TextBox _txtCode = new();
    private readonly Label _lblError = new();
    private readonly Button _btnPrimary = new();
    private readonly Button _btnSecondary = new();
    private readonly bool _isSaveMode;
    private readonly Func<string, (bool Ok, string? Error)>? _validator;

    public string EnteredCode => _txtCode.Text;

    private BuildCodeForm(
        AppTheme theme,
        bool isSaveMode,
        string initialCode,
        string messageText,
        bool messageIsSuccess,
        Func<string, (bool Ok, string? Error)>? validator)
    {
        _theme = theme;
        _isSaveMode = isSaveMode;
        _validator = validator;

        Text = isSaveMode ? "Код билда" : "Загрузить билд по коду";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, isSaveMode ? 176 : 196);
        Font = new Font("Segoe UI", 9.25f);

        _lblMessage.Location = new Point(12, 12);
        _lblMessage.Size = new Size(496, 22);
        _lblMessage.Font = new Font("Segoe UI", 9.5f, isSaveMode ? FontStyle.Bold : FontStyle.Regular);
        _lblMessage.Text = messageText;
        _lblMessage.Tag = messageIsSuccess ? "success" : (isSaveMode ? "warning" : null);

        _txtCode.Location = new Point(12, 40);
        _txtCode.Size = new Size(496, 78);
        _txtCode.Multiline = true;
        _txtCode.WordWrap = true;
        _txtCode.ReadOnly = isSaveMode;
        _txtCode.Font = new Font("Consolas", 10.5f, isSaveMode ? FontStyle.Bold : FontStyle.Regular);
        _txtCode.Text = initialCode;

        _lblError.Location = new Point(12, 122);
        _lblError.Size = new Size(496, 22);
        _lblError.Tag = "danger";
        _lblError.Visible = false;

        int btnY = isSaveMode ? 130 : 150;
        _btnPrimary.Location = new Point(282, btnY);
        _btnPrimary.Size = new Size(110, 32);
        _btnPrimary.Text = isSaveMode ? "Копировать" : "ОК";
        _btnPrimary.Click += BtnPrimary_Click;

        _btnSecondary.Location = new Point(398, btnY);
        _btnSecondary.Size = new Size(110, 32);
        _btnSecondary.Text = isSaveMode ? "Закрыть" : "Отмена";
        _btnSecondary.DialogResult = DialogResult.Cancel;

        Controls.AddRange(new Control[]
        {
            _lblMessage, _txtCode, _lblError, _btnPrimary, _btnSecondary
        });

        AcceptButton = _btnPrimary;
        CancelButton = _btnSecondary;

        _theme.ApplyToForm(this);

        Shown += (_, _) =>
        {
            _txtCode.Focus();
            if (_isSaveMode)
                _txtCode.SelectAll();
        };
    }

    private void BtnPrimary_Click(object? sender, EventArgs e)
    {
        if (_isSaveMode)
        {
            try
            {
                Clipboard.SetText(_txtCode.Text);
                _lblMessage.Text = "Код сохранен в буфер обмена";
                _lblMessage.Tag = "success";
                _lblMessage.ForeColor = _theme.SuccessText;
                _txtCode.SelectAll();
                _txtCode.Focus();
            }
            catch (ExternalException)
            {
                _lblMessage.Text = "Не удалось скопировать: буфер обмена занят.";
                _lblMessage.Tag = "warning";
                _lblMessage.ForeColor = _theme.WarningText;
            }
            return;
        }

        if (_validator != null)
        {
            var (ok, error) = _validator(_txtCode.Text);
            if (!ok)
            {
                _lblError.Text = error ?? "Некорректный код билда.";
                _lblError.Visible = true;
                _txtCode.Focus();
                return;
            }
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    public static void ShowSaveDialog(IWin32Window owner, AppTheme theme, string code, bool copiedToClipboard)
    {
        string message = copiedToClipboard
            ? "Код сохранен в буфер обмена"
            : "Не удалось скопировать автоматически — скопируйте код вручную:";
        using var dlg = new BuildCodeForm(theme, isSaveMode: true, code, message, copiedToClipboard, null);
        dlg.ShowDialog(owner);
    }

    public static string? ShowLoadDialog(
        IWin32Window owner,
        AppTheme theme,
        Func<string, (bool Ok, string? Error)> validator)
    {
        using var dlg = new BuildCodeForm(theme, isSaveMode: false, string.Empty, "Вставьте код билда:", false, validator);
        return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.EnteredCode : null;
    }
}
