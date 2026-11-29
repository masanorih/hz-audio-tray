using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HzAudioTray.Core;
using HzAudioTray.Native;

namespace HzAudioTray;

/// <summary>
/// EnumDisplaySettings / ChangeDisplaySettingsEx で表示モードを列挙・変更する。
/// 変更はまずレジストリに保存せずに試し、利用者が維持を選んだときだけ保存する。
/// 途中でアプリが落ちても、保存済みの元の設定はそのまま残る。
/// </summary>
internal static class DisplayModeService
{
    // ドライバーが異常な数を返しても止まらないようにするための上限。
    private const int MaxModeCount = 4096;

    /// <param name="deviceName">GDI のデバイス名 (\\.\DISPLAY1 など)。</param>
    /// <param name="currentRefreshRate">QueryDisplayConfig で取った今のリフレッシュレート。</param>
    public static DisplayModeCatalog? LoadCatalog(string deviceName, RefreshRate currentRefreshRate)
    {
        if (string.IsNullOrEmpty(deviceName))
        {
            return null;
        }

        var current = NewDevMode();
        if (!DisplayConfigNative.EnumDisplaySettings(deviceName, DisplayConfigNative.ENUM_CURRENT_SETTINGS, ref current))
        {
            return null;
        }

        var modes = new List<DisplayMode>();
        for (var i = 0; i < MaxModeCount; i++)
        {
            var mode = NewDevMode();
            if (!DisplayConfigNative.EnumDisplaySettings(deviceName, i, ref mode))
            {
                break;
            }

            modes.Add(ToDisplayMode(mode));
        }

        // 一覧の周波数を 59.94 Hz のような正確な値で表示するために、DXGI のモードも渡す。
        return DisplayModeCatalog.Create(
            modes, ToDisplayMode(current), DxgiModeReader.ReadModes(deviceName), currentRefreshRate);
    }

    /// <summary>そのモードに切り替えられるかを、実際には変えずに確かめる。</summary>
    public static int Test(string deviceName, DisplayMode mode)
    {
        var devMode = BuildDevMode(deviceName, mode);
        return DisplayConfigNative.ChangeDisplaySettingsEx(
            deviceName, ref devMode, IntPtr.Zero, DisplayConfigNative.CDS_TEST, IntPtr.Zero);
    }

    /// <summary>レジストリに保存せずに切り替える。確認してから Keep か Revert を呼ぶこと。</summary>
    public static int ApplyTemporarily(string deviceName, DisplayMode mode)
    {
        var result = Test(deviceName, mode);
        if (result != DisplayConfigNative.DISP_CHANGE_SUCCESSFUL)
        {
            return result;
        }

        var devMode = BuildDevMode(deviceName, mode);
        return DisplayConfigNative.ChangeDisplaySettingsEx(deviceName, ref devMode, IntPtr.Zero, 0, IntPtr.Zero);
    }

    /// <summary>今の (一時的な) モードをレジストリに保存する。画面の切り替えは起きない。</summary>
    public static int Keep(string deviceName, DisplayMode mode)
    {
        var devMode = BuildDevMode(deviceName, mode);
        return DisplayConfigNative.ChangeDisplaySettingsEx(
            deviceName,
            ref devMode,
            IntPtr.Zero,
            DisplayConfigNative.CDS_UPDATEREGISTRY | DisplayConfigNative.CDS_NORESET,
            IntPtr.Zero);
    }

    /// <summary>レジストリに保存されている (変更前の) モードに戻す。</summary>
    public static int Revert(string deviceName) =>
        DisplayConfigNative.ChangeDisplaySettingsEx(deviceName, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);

    public static string DescribeError(int result) => result switch
    {
        DisplayConfigNative.DISP_CHANGE_BADMODE => "このディスプレイはその表示モードに対応していません。",
        DisplayConfigNative.DISP_CHANGE_RESTART => "変更を反映するには Windows の再起動が必要です。",
        _ => "表示モードを変更できませんでした (コード " + result + ")。",
    };

    private static DevMode NewDevMode() => new() { Size = (ushort)Marshal.SizeOf<DevMode>() };

    private static DisplayMode ToDisplayMode(DevMode devMode) => new(
        (int)devMode.PelsWidth,
        (int)devMode.PelsHeight,
        (int)devMode.DisplayFrequency,
        (int)devMode.BitsPerPel,
        (devMode.DisplayFlags & DisplayConfigNative.DM_INTERLACED) != 0);

    /// <summary>
    /// 今の設定 (位置や向き) を土台にして、解像度・リフレッシュレート・色深度だけを差し替える。
    /// </summary>
    private static DevMode BuildDevMode(string deviceName, DisplayMode mode)
    {
        var devMode = NewDevMode();
        DisplayConfigNative.EnumDisplaySettings(deviceName, DisplayConfigNative.ENUM_CURRENT_SETTINGS, ref devMode);

        devMode.PelsWidth = (uint)mode.Width;
        devMode.PelsHeight = (uint)mode.Height;
        devMode.DisplayFrequency = (uint)mode.Frequency;
        devMode.BitsPerPel = (uint)mode.BitsPerPixel;
        devMode.Fields = DisplayConfigNative.DM_PELSWIDTH
            | DisplayConfigNative.DM_PELSHEIGHT
            | DisplayConfigNative.DM_DISPLAYFREQUENCY
            | DisplayConfigNative.DM_BITSPERPEL;
        return devMode;
    }
}
