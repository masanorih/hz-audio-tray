using System;
using System.Drawing;
using System.Windows.Forms;
using FormsTimer = System.Windows.Forms.Timer;

namespace HzAudioTray;

/// <summary>
/// 表示モードを変えた直後に「この設定を維持しますか？」と確かめる。
/// 時間内に「変更を維持する」が押されなければ DialogResult.No で閉じる (呼び出し側で元に戻す)。
/// 画面が映らなくなっても Enter / Esc / 放置のどれでも元に戻るようにしている。
/// </summary>
internal sealed class KeepDisplaySettingsDialog : Form
{
    public const int TimeoutSeconds = 15;

    private readonly string _description;
    private readonly Label _message;
    private readonly FormsTimer _countdown;
    private int _remainingSeconds = TimeoutSeconds;

    public KeepDisplaySettingsDialog(string description)
    {
        _description = description;

        Text = "HzAudioTray";
        Font = SystemFonts.MessageBoxFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowIcon = false;
        ShowInTaskbar = true;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);

        _message = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(480, 0),
            Margin = new Padding(0, 0, 0, 16),
        };

        var keepButton = new Button
        {
            Text = "変更を維持する",
            DialogResult = DialogResult.Yes,
            AutoSize = true,
            Padding = new Padding(8, 2, 8, 2),
        };

        var revertButton = new Button
        {
            Text = "元に戻す",
            DialogResult = DialogResult.No,
            AutoSize = true,
            Padding = new Padding(8, 2, 8, 2),
        };

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty,
        };
        buttons.Controls.Add(revertButton);
        buttons.Controls.Add(keepButton);

        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Dock = DockStyle.Fill,
        };
        layout.Controls.Add(_message, 0, 0);
        layout.Controls.Add(buttons, 0, 1);
        Controls.Add(layout);

        // 画面が見えないまま Enter や Esc を押しても、元に戻る側にする。
        AcceptButton = revertButton;
        CancelButton = revertButton;
        ActiveControl = revertButton;

        _countdown = new FormsTimer { Interval = 1000 };
        _countdown.Tick += OnCountdownTick;

        UpdateMessage();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        _countdown.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _countdown.Dispose();
        }

        base.Dispose(disposing);
    }

    private void OnCountdownTick(object? sender, EventArgs e)
    {
        _remainingSeconds--;
        if (_remainingSeconds <= 0)
        {
            _countdown.Stop();
            DialogResult = DialogResult.No;
            return;
        }

        UpdateMessage();
    }

    private void UpdateMessage() =>
        _message.Text = _description + " に変更しました。\n"
            + "この設定を維持しますか？\n\n"
            + _remainingSeconds + " 秒後に元の設定に戻ります。";
}
