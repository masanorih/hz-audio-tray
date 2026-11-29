using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using HzAudioTray.Core;
using HzAudioTray.Native;

namespace HzAudioTray;

/// <summary>
/// アクティブなディスプレイのリフレッシュレートを取得する。
/// QueryDisplayConfig で 59.94 Hz のような端数まで取り、失敗したら EnumDisplaySettings (整数) に切り替える。
/// </summary>
internal static class DisplayConfigReader
{
    private const string InternalDisplayName = "内蔵ディスプレイ";

    public static IReadOnlyList<DisplayInfo> ReadDisplays()
    {
        var displays = TryQueryDisplayConfig();
        return displays is { Count: > 0 } ? displays : ReadWithEnumDisplaySettings();
    }

    private static List<DisplayInfo>? TryQueryDisplayConfig()
    {
        DisplayConfigPathInfo[] paths;
        DisplayConfigModeInfo[] modes;
        uint pathCount;
        uint modeCount;

        // バッファ取得からクエリまでの間に構成が変わると ERROR_INSUFFICIENT_BUFFER になるので数回やり直す。
        var attempts = 0;
        while (true)
        {
            if (DisplayConfigNative.GetDisplayConfigBufferSizes(
                    DisplayConfigNative.QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount) != DisplayConfigNative.ERROR_SUCCESS)
            {
                return null;
            }

            paths = new DisplayConfigPathInfo[pathCount];
            modes = new DisplayConfigModeInfo[modeCount];
            var result = DisplayConfigNative.QueryDisplayConfig(
                DisplayConfigNative.QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);

            if (result == DisplayConfigNative.ERROR_SUCCESS)
            {
                break;
            }

            if (result != DisplayConfigNative.ERROR_INSUFFICIENT_BUFFER || ++attempts >= 3)
            {
                return null;
            }
        }

        var displays = new List<DisplayInfo>((int)pathCount);
        for (var i = 0; i < pathCount; i++)
        {
            var path = paths[i];
            var rate = ReadRefreshRate(path, modes, modeCount);
            var isPrimary = IsAtDesktopOrigin(path, modes, modeCount);
            var gdiName = ReadGdiDeviceName(path);
            var name = ReadMonitorName(path) ?? (gdiName is null ? "ディスプレイ " + (i + 1) : TrimGdiPrefix(gdiName));
            displays.Add(new DisplayInfo(name, rate, isPrimary, gdiName));
        }

        return displays;
    }

    private static RefreshRate ReadRefreshRate(DisplayConfigPathInfo path, DisplayConfigModeInfo[] modes, uint modeCount)
    {
        var pathRate = path.TargetInfo.RefreshRate;
        var rate = new RefreshRate(pathRate.Numerator, pathRate.Denominator);
        if (rate.IsKnown)
        {
            return rate;
        }

        // パス側が未指定 (0/0) のときは、実際の信号の垂直同期周波数を使う。
        var index = path.TargetInfo.ModeInfoIdx;
        if (index < modeCount && modes[index].InfoType == DisplayConfigNative.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
        {
            var vsync = modes[index].VSyncFreq;
            return new RefreshRate(vsync.Numerator, vsync.Denominator);
        }

        return RefreshRate.Unknown;
    }

    /// <summary>メインディスプレイはデスクトップ座標の原点 (0, 0) に置かれる。</summary>
    private static bool IsAtDesktopOrigin(DisplayConfigPathInfo path, DisplayConfigModeInfo[] modes, uint modeCount)
    {
        var index = path.SourceInfo.ModeInfoIdx;
        if (index >= modeCount || modes[index].InfoType != DisplayConfigNative.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
        {
            return false;
        }

        return modes[index].SourcePositionX == 0 && modes[index].SourcePositionY == 0;
    }

    /// <summary>モニターの表示名。取れなければ null。</summary>
    private static string? ReadMonitorName(DisplayConfigPathInfo path)
    {
        var target = new DisplayConfigTargetDeviceName
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = DisplayConfigNative.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                Size = (uint)Marshal.SizeOf<DisplayConfigTargetDeviceName>(),
                AdapterId = path.TargetInfo.AdapterId,
                Id = path.TargetInfo.Id,
            },
        };

        if (DisplayConfigNative.DisplayConfigGetDeviceInfo(ref target) == DisplayConfigNative.ERROR_SUCCESS)
        {
            if (!string.IsNullOrWhiteSpace(target.MonitorFriendlyDeviceName))
            {
                return target.MonitorFriendlyDeviceName;
            }

            // ノート PC の内蔵パネルは表示名が空のことが多い。
            if (IsInternalOutput(target.OutputTechnology))
            {
                return InternalDisplayName;
            }
        }

        return null;
    }

    /// <summary>GDI のデバイス名 (\\.\DISPLAY1 など)。取れなければ null。</summary>
    private static string? ReadGdiDeviceName(DisplayConfigPathInfo path)
    {
        var source = new DisplayConfigSourceDeviceName
        {
            Header = new DisplayConfigDeviceInfoHeader
            {
                Type = DisplayConfigNative.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                Size = (uint)Marshal.SizeOf<DisplayConfigSourceDeviceName>(),
                AdapterId = path.SourceInfo.AdapterId,
                Id = path.SourceInfo.Id,
            },
        };

        return DisplayConfigNative.DisplayConfigGetDeviceInfo(ref source) == DisplayConfigNative.ERROR_SUCCESS
            && !string.IsNullOrWhiteSpace(source.ViewGdiDeviceName)
            ? source.ViewGdiDeviceName
            : null;
    }

    private static bool IsInternalOutput(uint outputTechnology) =>
        outputTechnology == DisplayConfigNative.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL
        || outputTechnology == DisplayConfigNative.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS
        || outputTechnology == DisplayConfigNative.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED
        || outputTechnology == DisplayConfigNative.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED;

    private static List<DisplayInfo> ReadWithEnumDisplaySettings()
    {
        var displays = new List<DisplayInfo>();
        foreach (var screen in Screen.AllScreens)
        {
            var mode = new DevMode { Size = (ushort)Marshal.SizeOf<DevMode>() };
            var rate = RefreshRate.Unknown;

            // dmDisplayFrequency が 0 や 1 のときは「ハードウェア既定」を意味するので不明扱いにする。
            if (DisplayConfigNative.EnumDisplaySettings(screen.DeviceName, DisplayConfigNative.ENUM_CURRENT_SETTINGS, ref mode)
                && mode.DisplayFrequency > 1)
            {
                rate = new RefreshRate(mode.DisplayFrequency, 1);
            }

            displays.Add(new DisplayInfo(TrimGdiPrefix(screen.DeviceName), rate, screen.Primary, screen.DeviceName));
        }

        return displays;
    }

    private static string TrimGdiPrefix(string deviceName) =>
        deviceName.StartsWith(@"\\.\", StringComparison.Ordinal) ? deviceName.Substring(4) : deviceName;
}
