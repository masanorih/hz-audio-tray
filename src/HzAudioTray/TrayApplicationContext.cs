using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using HzAudioTray.Core;
using HzAudioTray.Native;
using Microsoft.Win32;
using FormsTimer = System.Windows.Forms.Timer;

namespace HzAudioTray;

/// <summary>
/// トレイアイコン (リフレッシュレートと出力デバイスの 2 つ) とメニューを管理する。
/// 変更通知 (オーディオ / ディスプレイ / テーマ) を受けたら少し待ってまとめて更新し、
/// 通知を取りこぼしたときのために定期的にも状態を確かめる。
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private const int DebounceMilliseconds = 300;
    private const int PollMilliseconds = 5000;

    private readonly ContextMenuStrip _menu;
    private readonly Font _titleFont;
    private readonly NotifyIcon _notifyIcon;
    private readonly NotifyIcon _audioNotifyIcon;
    private readonly ToolStripMenuItem _audioItem;
    private readonly ToolStripSeparator _displaysEnd;
    private readonly ToolStripMenuItem _startupItem;
    private readonly List<ToolStripItem> _displayItems = new();
    private readonly SynchronizationContext _uiContext;
    private readonly FormsTimer _debounceTimer;
    private readonly FormsTimer _pollTimer;
    private readonly AudioDeviceMonitor? _audioMonitor;

    private StatusSnapshot? _lastSnapshot;
    private bool _lastLightTaskbar;
    private int _lastIconSize;
    private Icon? _currentIcon;
    private Icon? _currentAudioIcon;
    private AboutDialog? _aboutDialog;
    private bool _menuStale;
    private bool _changingDisplayMode;
    private bool _disposed;

    public TrayApplicationContext()
    {
        // Control を作ると WindowsFormsSynchronizationContext が設定される。
        _menu = new ContextMenuStrip();
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        // 一番上にアプリ名の見出しを出す。ラベルなのでクリックしても何も起きない。
        _titleFont = new Font(_menu.Font, FontStyle.Bold);
        var titleItem = new ToolStripLabel(AppInfo.Name) { Font = _titleFont };

        // サブメニューの中身は開くたびに取り直す。矢印を出すために仮の項目を入れておく。
        _audioItem = new ToolStripMenuItem();
        AddPlaceholder(_audioItem);
        _audioItem.DropDownOpening += (_, _) => BuildAudioSubmenu();

        _displaysEnd = new ToolStripSeparator();

        _startupItem = new ToolStripMenuItem("Windows の起動時に実行") { CheckOnClick = false };
        _startupItem.Click += (_, _) => ToggleStartup();

        var aboutItem = new ToolStripMenuItem(AppInfo.Name + " について");
        aboutItem.Click += (_, _) => _uiContext.Post(_ => ShowAbout(), null);

        var exitItem = new ToolStripMenuItem("終了");
        exitItem.Click += (_, _) => ExitThread();

        _menu.Items.Add(titleItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_audioItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_displaysEnd);
        _menu.Items.Add(_startupItem);
        _menu.Items.Add(aboutItem);
        _menu.Items.Add(exitItem);
        _menu.Opening += (_, _) =>
        {
            RefreshStatus();
            _startupItem.Checked = SafeIsStartupEnabled();
        };

        // メニューを開いている間に状態が変わったら、閉じてから作り直す。
        // クリックされた項目の Click より先に消さないよう、Post で後回しにする。
        _menu.Closed += (_, _) => _uiContext.Post(_ => RebuildDisplayItemsIfStale(), null);

        // NotifyIcon は作った順に ID が振られ、Windows はその ID で表示 / 非表示の設定を覚えている。
        // 既存の設定がずれないよう、リフレッシュレート、出力デバイスの順に作る。
        // どちらのアイコンからも同じメニューを開く。
        _notifyIcon = new NotifyIcon { ContextMenuStrip = _menu };
        _notifyIcon.MouseClick += OnNotifyIconMouseClick;
        _audioNotifyIcon = new NotifyIcon { ContextMenuStrip = _menu };
        _audioNotifyIcon.MouseClick += OnNotifyIconMouseClick;

        _debounceTimer = new FormsTimer { Interval = DebounceMilliseconds };
        _debounceTimer.Tick += (_, _) =>
        {
            _debounceTimer.Stop();
            RefreshStatus();
        };

        _pollTimer = new FormsTimer { Interval = PollMilliseconds };
        _pollTimer.Tick += (_, _) => RefreshStatus();

        _audioMonitor = TryCreateAudioMonitor();
        if (_audioMonitor is not null)
        {
            _audioMonitor.Changed += OnAudioChanged;
        }

        SystemEvents.DisplaySettingsChanged += OnSystemChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        RefreshStatus(force: true);
        _notifyIcon.Visible = true;
        _audioNotifyIcon.Visible = true;
        _pollTimer.Start();
    }

    protected override void ExitThreadCore()
    {
        _notifyIcon.Visible = false;
        _audioNotifyIcon.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            SystemEvents.DisplaySettingsChanged -= OnSystemChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

            _pollTimer.Dispose();
            _debounceTimer.Dispose();

            if (_audioMonitor is not null)
            {
                _audioMonitor.Changed -= OnAudioChanged;
                _audioMonitor.Dispose();
            }

            _aboutDialog?.Dispose();
            _aboutDialog = null;

            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _audioNotifyIcon.Visible = false;
            _audioNotifyIcon.Dispose();
            _menu.Dispose();
            _titleFont.Dispose();
            ReleaseIcon(_currentIcon);
            _currentIcon = null;
            ReleaseIcon(_currentAudioIcon);
            _currentAudioIcon = null;
        }

        base.Dispose(disposing);
    }

    private static AudioDeviceMonitor? TryCreateAudioMonitor()
    {
        try
        {
            return new AudioDeviceMonitor();
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            // オーディオサービスが止まっている環境でも、リフレッシュレート表示だけは動かす。
            return null;
        }
    }

    private void OnAudioChanged(object? sender, EventArgs e) => PostRefresh();

    private void OnSystemChanged(object? sender, EventArgs e) => PostRefresh();

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e) => PostRefresh();

    /// <summary>どのスレッドから呼ばれても、UI スレッドで RequestRefresh を実行する。</summary>
    private void PostRefresh()
    {
        try
        {
            _uiContext.Post(_ => RequestRefresh(), null);
        }
        catch (InvalidOperationException)
        {
            // 終了処理中でメッセージループがもうないときは無視する。
        }
    }

    /// <summary>短時間に続けて来る通知を 1 回の更新にまとめる。</summary>
    private void RequestRefresh()
    {
        if (_disposed)
        {
            return;
        }

        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void RefreshStatus(bool force = false)
    {
        if (_disposed)
        {
            return;
        }

        var (audioName, audioFormFactor) = SafeGetAudio();
        var snapshot = new StatusSnapshot(audioName, SafeGetDisplays(), audioFormFactor);
        var lightTaskbar = TrayIconRenderer.IsTaskbarLight();
        var iconSize = SystemInformation.SmallIconSize.Width;

        if (!force
            && snapshot.Equals(_lastSnapshot)
            && lightTaskbar == _lastLightTaskbar
            && iconSize == _lastIconSize)
        {
            return;
        }

        ReplaceIcon(
            _notifyIcon,
            ref _currentIcon,
            TrayIconRenderer.RenderIcon(StatusFormatter.IconLabel(snapshot), StatusFormatter.IconUnit(snapshot), iconSize, lightTaskbar));
        ReplaceIcon(
            _audioNotifyIcon,
            ref _currentAudioIcon,
            TrayIconRenderer.RenderAudioIcon(StatusFormatter.AudioIconKind(snapshot), iconSize, lightTaskbar));

        var tooltip = StatusFormatter.BuildTooltip(snapshot, StatusFormatter.NotifyIconTextMaxLength);
        _notifyIcon.Text = tooltip;
        _audioNotifyIcon.Text = tooltip;
        _audioItem.Text = StatusFormatter.AudioMenuText(snapshot);
        if (_menu.Visible)
        {
            _menuStale = true;
        }
        else
        {
            RebuildDisplayItems(snapshot);
        }

        _lastSnapshot = snapshot;
        _lastLightTaskbar = lightTaskbar;
        _lastIconSize = iconSize;
    }

    private (string? Name, uint? FormFactor) SafeGetAudio()
    {
        try
        {
            return _audioMonitor?.GetDefaultOutput() ?? (null, null);
        }
        catch (COMException)
        {
            return (null, null);
        }
    }

    private static IReadOnlyList<DisplayInfo> SafeGetDisplays()
    {
        try
        {
            return DisplayConfigReader.ReadDisplays();
        }
        catch (Exception ex) when (ex is ExternalException or EntryPointNotFoundException or DllNotFoundException)
        {
            return Array.Empty<DisplayInfo>();
        }
    }

    /// <summary>新しい Icon に差し替えてから、前の Icon を解放する。</summary>
    private static void ReplaceIcon(NotifyIcon notifyIcon, ref Icon? current, Icon next)
    {
        var previous = current;
        current = next;
        notifyIcon.Icon = next;
        ReleaseIcon(previous);
    }

    private static void ReleaseIcon(Icon? icon)
    {
        if (icon is null)
        {
            return;
        }

        // Icon.FromHandle で作った Icon は Dispose してもハンドルを解放しない。
        var handle = icon.Handle;
        icon.Dispose();
        IconNative.DestroyIcon(handle);
    }

    private void RebuildDisplayItemsIfStale()
    {
        if (_disposed || !_menuStale || _lastSnapshot is null || _menu.Visible)
        {
            return;
        }

        _menuStale = false;
        RebuildDisplayItems(_lastSnapshot);
    }

    private void RebuildDisplayItems(StatusSnapshot snapshot)
    {
        foreach (var item in _displayItems)
        {
            _menu.Items.Remove(item);
            item.Dispose();
        }

        _displayItems.Clear();

        var insertAt = _menu.Items.IndexOf(_displaysEnd);
        foreach (var display in snapshot.Displays)
        {
            var item = new ToolStripMenuItem(StatusFormatter.DisplayMenuText(display));
            AddPlaceholder(item);
            item.DropDownOpening += (_, _) => BuildDisplaySubmenu(item, display);
            _menu.Items.Insert(insertAt++, item);
            _displayItems.Add(item);
        }
    }

    // ---- 出力デバイス ----

    private void BuildAudioSubmenu()
    {
        ClearDropDown(_audioItem);

        var devices = SafeGetOutputDevices();
        if (devices.Count == 0)
        {
            _audioItem.DropDownItems.Add(new ToolStripMenuItem("出力デバイスが見つかりません") { Enabled = false });
        }

        foreach (var device in devices)
        {
            var item = new ToolStripMenuItem(device.Name) { Checked = device.IsDefault };
            if (!device.IsDefault)
            {
                item.Click += (_, _) => _uiContext.Post(_ => SwitchAudioOutput(device), null);
            }

            _audioItem.DropDownItems.Add(item);
        }

        _audioItem.DropDownItems.Add(new ToolStripSeparator());
        var settingsItem = new ToolStripMenuItem("サウンド設定を開く");
        settingsItem.Click += (_, _) => ShellLauncher.TryOpen("ms-settings:sound");
        _audioItem.DropDownItems.Add(settingsItem);
    }

    private IReadOnlyList<AudioOutputDevice> SafeGetOutputDevices()
    {
        try
        {
            return _audioMonitor?.GetOutputDevices() ?? Array.Empty<AudioOutputDevice>();
        }
        catch (COMException)
        {
            return Array.Empty<AudioOutputDevice>();
        }
    }

    private void SwitchAudioOutput(AudioOutputDevice device)
    {
        if (_disposed || _audioMonitor is null)
        {
            return;
        }

        try
        {
            _audioMonitor.SetDefaultOutput(device.Id);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            ShowWarning("出力デバイスを切り替えられませんでした。\n" + ex.Message);
        }

        RequestRefresh();
    }

    // ---- 解像度とリフレッシュレート ----

    private void BuildDisplaySubmenu(ToolStripMenuItem parent, DisplayInfo display)
    {
        ClearDropDown(parent);

        var catalog = SafeLoadCatalog(display);
        if (catalog is null)
        {
            parent.DropDownItems.Add(new ToolStripMenuItem("表示モードを取得できませんでした") { Enabled = false });
        }
        else
        {
            var resolutionItem = new ToolStripMenuItem("解像度: " + StatusFormatter.FormatResolution(catalog.CurrentResolution));
            foreach (var resolution in catalog.Resolutions)
            {
                var isCurrent = resolution == catalog.CurrentResolution;
                var item = new ToolStripMenuItem(StatusFormatter.FormatResolution(resolution)) { Checked = isCurrent };
                if (!isCurrent)
                {
                    var mode = catalog.ModeForResolution(resolution);
                    var rate = catalog.RefreshRateOf(mode.Resolution, mode.Frequency);
                    item.Click += (_, _) => _uiContext.Post(_ => ChangeDisplayMode(display, mode, rate), null);
                }

                resolutionItem.DropDownItems.Add(item);
            }

            var currentRate = catalog.RefreshRateOf(catalog.CurrentResolution, catalog.Current.Frequency);
            var frequencyItem = new ToolStripMenuItem("リフレッシュレート: " + StatusFormatter.FormatFrequency(currentRate));
            foreach (var frequency in catalog.FrequenciesForCurrentResolution)
            {
                var isCurrent = frequency == catalog.Current.Frequency;
                var rate = catalog.RefreshRateOf(catalog.CurrentResolution, frequency);
                var item = new ToolStripMenuItem(StatusFormatter.FormatFrequency(rate)) { Checked = isCurrent };
                if (!isCurrent)
                {
                    var mode = catalog.ModeForFrequency(frequency);
                    item.Click += (_, _) => _uiContext.Post(_ => ChangeDisplayMode(display, mode, rate), null);
                }

                frequencyItem.DropDownItems.Add(item);
            }

            // 確認ダイアログを出している間は、続けて変更できないようにする。
            resolutionItem.Enabled = !_changingDisplayMode;
            frequencyItem.Enabled = !_changingDisplayMode;

            parent.DropDownItems.Add(resolutionItem);
            parent.DropDownItems.Add(frequencyItem);
        }

        parent.DropDownItems.Add(new ToolStripSeparator());
        var settingsItem = new ToolStripMenuItem("ディスプレイの詳細設定を開く");
        settingsItem.Click += (_, _) => ShellLauncher.TryOpen("ms-settings:display-advanced");
        parent.DropDownItems.Add(settingsItem);
    }

    private static DisplayModeCatalog? SafeLoadCatalog(DisplayInfo display)
    {
        try
        {
            return DisplayModeService.LoadCatalog(display.DeviceName, display.RefreshRate);
        }
        catch (Exception ex) when (ex is ExternalException or EntryPointNotFoundException or DllNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// 一時的に切り替えてから確認ダイアログを出し、維持なら保存、それ以外 (時間切れを含む) なら元に戻す。
    /// </summary>
    /// <param name="rate">ダイアログに表示する正確なリフレッシュレート。切り替えには mode の整数値を使う。</param>
    private void ChangeDisplayMode(DisplayInfo display, DisplayMode mode, RefreshRate rate)
    {
        if (_disposed || _changingDisplayMode)
        {
            return;
        }

        _changingDisplayMode = true;
        try
        {
            var result = DisplayModeService.ApplyTemporarily(display.DeviceName, mode);
            if (result != DisplayConfigNative.DISP_CHANGE_SUCCESSFUL)
            {
                ShowWarning(DisplayModeService.DescribeError(result));
                return;
            }

            var displayName = string.IsNullOrWhiteSpace(display.Name) ? "ディスプレイ" : display.Name;
            var description = displayName + " を "
                + StatusFormatter.FormatResolution(mode.Resolution) + ", "
                + StatusFormatter.FormatFrequency(rate);

            bool keep;
            using (var dialog = new KeepDisplaySettingsDialog(description))
            {
                keep = dialog.ShowDialog() == DialogResult.Yes;
            }

            if (keep)
            {
                result = DisplayModeService.Keep(display.DeviceName, mode);
                if (result != DisplayConfigNative.DISP_CHANGE_SUCCESSFUL)
                {
                    ShowWarning("新しい設定を保存できませんでした。Windows を再起動すると元の設定に戻ることがあります。\n"
                        + DisplayModeService.DescribeError(result));
                }
            }
            else
            {
                result = DisplayModeService.Revert(display.DeviceName);
                if (result != DisplayConfigNative.DISP_CHANGE_SUCCESSFUL)
                {
                    ShowWarning("元の設定に戻せませんでした。\n" + DisplayModeService.DescribeError(result));
                }
            }
        }
        finally
        {
            _changingDisplayMode = false;
            RequestRefresh();
        }
    }

    // ---- メニューの小物 ----

    private static void AddPlaceholder(ToolStripMenuItem item) =>
        item.DropDownItems.Add(new ToolStripMenuItem("読み込み中...") { Enabled = false });

    private static void ClearDropDown(ToolStripMenuItem item)
    {
        while (item.DropDownItems.Count > 0)
        {
            var child = item.DropDownItems[0];
            item.DropDownItems.RemoveAt(0);
            child.Dispose();
        }
    }

    private static void ShowWarning(string message) =>
        MessageBox.Show(message, "HzAudioTray", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private static void OnNotifyIconMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || sender is not NotifyIcon notifyIcon)
        {
            return;
        }

        // 左クリックでも右クリックと同じ位置にメニューを出す (NotifyIcon の非公開メソッド)。
        var showContextMenu = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
        showContextMenu?.Invoke(notifyIcon, null);
    }

    private void ToggleStartup()
    {
        try
        {
            StartupRegistration.SetEnabled(!StartupRegistration.IsEnabled());
            _startupItem.Checked = StartupRegistration.IsEnabled();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            ShowWarning("自動起動の設定を変更できませんでした。\n" + ex.Message);
        }
    }

    private static bool SafeIsStartupEnabled()
    {
        try
        {
            return StartupRegistration.IsEnabled();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            return false;
        }
    }

    /// <summary>About ダイアログを出す。すでに開いていれば前面に出すだけにする。</summary>
    private void ShowAbout()
    {
        if (_disposed)
        {
            return;
        }

        if (_aboutDialog is { IsDisposed: false })
        {
            if (_aboutDialog.WindowState == FormWindowState.Minimized)
            {
                _aboutDialog.WindowState = FormWindowState.Normal;
            }

            _aboutDialog.Activate();
            return;
        }

        var dialog = new AboutDialog();
        dialog.FormClosed += (_, _) =>
        {
            if (ReferenceEquals(_aboutDialog, dialog))
            {
                _aboutDialog = null;
            }
        };
        _aboutDialog = dialog;
        dialog.Show();
    }
}
