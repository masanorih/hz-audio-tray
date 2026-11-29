using System;
using System.Collections.Generic;
using System.Linq;

namespace HzAudioTray.Core;

/// <summary>
/// 1 台のディスプレイで選べる解像度とリフレッシュレートを、メニューに出せる形に整理したもの。
/// </summary>
public sealed class DisplayModeCatalog
{
    private readonly DisplayMode[] _modes;

    private DisplayModeCatalog(DisplayMode current, DisplayMode[] modes)
    {
        Current = current;
        _modes = modes;

        Resolutions = _modes
            .Select(m => m.Resolution)
            .Distinct()
            .OrderByDescending(r => r.Width)
            .ThenByDescending(r => r.Height)
            .ToArray();

        FrequenciesForCurrentResolution = FrequenciesFor(CurrentResolution);
    }

    /// <summary>
    /// 列挙したモードから、今と同じ色深度のプログレッシブ表示だけを残して整理する。
    /// 回転中のディスプレイで縦横が入れ替わって列挙されたときは、今の向きに揃える。
    /// </summary>
    /// <param name="availableModes">EnumDisplaySettings で列挙したモード。</param>
    /// <param name="current">今のモード。</param>
    /// <param name="exactModes">DXGI で列挙した、リフレッシュレートが分数のモード。なければ null。</param>
    /// <param name="currentRefreshRate">QueryDisplayConfig で取った今のリフレッシュレート。なければ Unknown。</param>
    public static DisplayModeCatalog Create(
        IEnumerable<DisplayMode> availableModes,
        DisplayMode current,
        IEnumerable<ExactDisplayMode>? exactModes = null,
        RefreshRate currentRefreshRate = default)
    {
        if (availableModes is null)
        {
            throw new ArgumentNullException(nameof(availableModes));
        }

        var usable = availableModes
            .Where(m => !m.IsInterlaced && m.Frequency > 1 && m.BitsPerPixel == current.BitsPerPixel)
            .ToList();

        if (NeedsSwap(usable, current))
        {
            usable = usable
                .Select(m => new DisplayMode(m.Height, m.Width, m.Frequency, m.BitsPerPixel, m.IsInterlaced))
                .ToList();
        }

        // 今のモードは列挙に含まれていなくても必ず選択肢に出す。
        usable.Add(current);
        return new DisplayModeCatalog(current, usable.Distinct().ToArray());
    }

    public DisplayMode Current { get; }

    public DisplayResolution CurrentResolution => Current.Resolution;

    /// <summary>選べる解像度。横幅の大きい順、同じ横幅なら縦の大きい順。</summary>
    public IReadOnlyList<DisplayResolution> Resolutions { get; }

    /// <summary>今の解像度で選べるリフレッシュレート。高い順。</summary>
    public IReadOnlyList<int> FrequenciesForCurrentResolution { get; }

    /// <summary>
    /// 解像度を変えるときに設定するモード。今のリフレッシュレートが使えればそれを保ち、
    /// 使えなければその解像度で一番高いリフレッシュレートにする。
    /// </summary>
    public DisplayMode ModeForResolution(DisplayResolution resolution)
    {
        var frequencies = FrequenciesFor(resolution);
        if (frequencies.Length == 0)
        {
            throw new ArgumentException("The resolution is not available on this display.", nameof(resolution));
        }

        var frequency = frequencies.Contains(Current.Frequency) ? Current.Frequency : frequencies[0];
        return new DisplayMode(resolution.Width, resolution.Height, frequency, Current.BitsPerPixel, false);
    }

    /// <summary>今の解像度のまま、リフレッシュレートだけを変えるモード。</summary>
    public DisplayMode ModeForFrequency(int frequency)
    {
        if (!FrequenciesForCurrentResolution.Contains(frequency))
        {
            throw new ArgumentException("The frequency is not available at the current resolution.", nameof(frequency));
        }

        return new DisplayMode(Current.Width, Current.Height, frequency, Current.BitsPerPixel, false);
    }

    /// <summary>
    /// 解像度と整数の周波数 (EnumDisplaySettings の値) に対応する正確なリフレッシュレート。
    /// 特定できなければ整数のまま (frequency / 1) を返す。
    /// </summary>
    public RefreshRate RefreshRateOf(DisplayResolution resolution, int frequency) =>
        throw new NotImplementedException();

    private int[] FrequenciesFor(DisplayResolution resolution) =>
        _modes
            .Where(m => m.Resolution == resolution)
            .Select(m => m.Frequency)
            .Distinct()
            .OrderByDescending(f => f)
            .ToArray();

    private static bool NeedsSwap(List<DisplayMode> modes, DisplayMode current)
    {
        if (current.Width == current.Height)
        {
            return false;
        }

        var resolution = current.Resolution;
        var swapped = new DisplayResolution(current.Height, current.Width);
        return !modes.Any(m => m.Resolution == resolution) && modes.Any(m => m.Resolution == swapped);
    }
}
