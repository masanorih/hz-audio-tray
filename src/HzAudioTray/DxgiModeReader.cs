using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HzAudioTray.Core;
using HzAudioTray.Native;

namespace HzAudioTray;

/// <summary>
/// DXGI で表示モードを列挙し、リフレッシュレートを分数のまま取る。
/// EnumDisplaySettings は 59.94 Hz を 59 のような整数でしか返さないため、メニューの表示に使う。
/// 取れなかったときは空の一覧を返す (メニューは整数のまま表示される)。
/// </summary>
internal static class DxgiModeReader
{
    // デスクトップ (32 bpp) で使われる形式。先に列挙できた方を使う。
    private static readonly uint[] Formats =
    {
        DxgiNative.DXGI_FORMAT_R8G8B8A8_UNORM,
        DxgiNative.DXGI_FORMAT_B8G8R8A8_UNORM,
    };

    // ドライバーが異常な数を返しても止まらないようにするための上限。
    private const uint MaxModeCount = 65536;
    private const uint MaxAdapterCount = 64;
    private const uint MaxOutputCount = 64;

    /// <param name="gdiDeviceName">GDI のデバイス名 (\\.\DISPLAY1 など)。</param>
    public static IReadOnlyList<ExactDisplayMode> ReadModes(string gdiDeviceName)
    {
        if (string.IsNullOrEmpty(gdiDeviceName))
        {
            return Array.Empty<ExactDisplayMode>();
        }

        try
        {
            return ReadModesCore(gdiDeviceName);
        }
        catch (Exception ex) when (ex is ExternalException or InvalidCastException or DllNotFoundException or EntryPointNotFoundException)
        {
            return Array.Empty<ExactDisplayMode>();
        }
    }

    private static IReadOnlyList<ExactDisplayMode> ReadModesCore(string gdiDeviceName)
    {
        var iid = DxgiNative.IID_IDXGIFactory1;
        if (DxgiNative.CreateDXGIFactory1(ref iid, out var factory) < 0 || factory is null)
        {
            return Array.Empty<ExactDisplayMode>();
        }

        try
        {
            for (uint i = 0; i < MaxAdapterCount; i++)
            {
                if (factory.EnumAdapters(i, out var adapter) < 0 || adapter is null)
                {
                    // DXGI_ERROR_NOT_FOUND で列挙の終わり。
                    break;
                }

                try
                {
                    var modes = ReadModesOfAdapter(adapter, gdiDeviceName);
                    if (modes is not null)
                    {
                        return modes;
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(adapter);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }

        return Array.Empty<ExactDisplayMode>();
    }

    /// <summary>そのアダプターに目的の出力があればモードを返す。なければ null。</summary>
    private static IReadOnlyList<ExactDisplayMode>? ReadModesOfAdapter(IDXGIAdapter adapter, string gdiDeviceName)
    {
        for (uint i = 0; i < MaxOutputCount; i++)
        {
            if (adapter.EnumOutputs(i, out var output) < 0 || output is null)
            {
                break;
            }

            try
            {
                if (output.GetDesc(out var desc) >= 0
                    && string.Equals(desc.DeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    return ReadModesOfOutput(output);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(output);
            }
        }

        return null;
    }

    private static IReadOnlyList<ExactDisplayMode> ReadModesOfOutput(IDXGIOutput output)
    {
        foreach (var format in Formats)
        {
            var modes = ReadModeList(output, format);
            if (modes.Count > 0)
            {
                return modes;
            }
        }

        return Array.Empty<ExactDisplayMode>();
    }

    private static IReadOnlyList<ExactDisplayMode> ReadModeList(IDXGIOutput output, uint format)
    {
        // 数を数えてから取るまでの間にモードが増えると DXGI_ERROR_MORE_DATA になるので数回やり直す。
        for (var attempt = 0; attempt < 3; attempt++)
        {
            uint count = 0;
            if (output.GetDisplayModeList(format, 0, ref count, null) < 0 || count == 0 || count > MaxModeCount)
            {
                return Array.Empty<ExactDisplayMode>();
            }

            var descs = new DxgiModeDesc[count];
            var result = output.GetDisplayModeList(format, 0, ref count, descs);
            if (result == DxgiNative.DXGI_ERROR_MORE_DATA)
            {
                continue;
            }

            if (result < 0)
            {
                return Array.Empty<ExactDisplayMode>();
            }

            var modes = new List<ExactDisplayMode>((int)count);
            for (var i = 0; i < count && i < descs.Length; i++)
            {
                var desc = descs[i];
                modes.Add(new ExactDisplayMode(
                    (int)desc.Width,
                    (int)desc.Height,
                    new RefreshRate(desc.RefreshRate.Numerator, desc.RefreshRate.Denominator)));
            }

            return modes;
        }

        return Array.Empty<ExactDisplayMode>();
    }
}
