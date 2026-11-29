using System.Drawing;
using System.Windows.Forms;

namespace HzAudioTray;

/// <summary>アプリ名、バージョン、著作権、ライセンス、GitHub のリンクを表示する。</summary>
internal sealed class AboutDialog : Form
{
    private const int TextWidth = 360;

    private readonly Font _titleFont;

    public AboutDialog()
    {
        Text = AppInfo.Name + " について";
        Font = SystemFonts.MessageBoxFont;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowIcon = false;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);

        _titleFont = new Font(Font.FontFamily, Font.Size * 1.5f, FontStyle.Bold);

        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Dock = DockStyle.Fill,
        };

        layout.Controls.Add(NewLabel(AppInfo.Name, top: 0, font: _titleFont));
        layout.Controls.Add(NewLabel("バージョン " + AppInfo.Version, top: 4));
        layout.Controls.Add(NewLabel(AppInfo.Summary, top: 12));

        var copyright = AppInfo.Copyright;
        if (copyright.Length > 0)
        {
            layout.Controls.Add(NewLabel(copyright, top: 12));
        }

        layout.Controls.Add(NewLabel(AppInfo.License, top: copyright.Length > 0 ? 2 : 12));

        var link = new LinkLabel
        {
            Text = AppInfo.ProjectUrl,
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 0),
        };
        link.LinkClicked += (_, _) => ShellLauncher.TryOpen(AppInfo.ProjectUrl);
        layout.Controls.Add(link);

        var okButton = new Button
        {
            Text = "OK",
            AutoSize = true,
            MinimumSize = new Size(88, 0),
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0, 16, 0, 0),
        };
        okButton.Click += (_, _) => Close();
        layout.Controls.Add(okButton);

        Controls.Add(layout);

        AcceptButton = okButton;
        CancelButton = okButton;
        ActiveControl = okButton;
    }

    protected override void OnShown(System.EventArgs e)
    {
        base.OnShown(e);
        Activate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private static Label NewLabel(string text, int top, Font? font = null)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(TextWidth, 0),
            Margin = new Padding(0, top, 0, 0),
        };

        if (font is not null)
        {
            label.Font = font;
        }

        return label;
    }
}
