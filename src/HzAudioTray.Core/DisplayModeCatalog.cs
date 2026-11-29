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
    private readonly ExactDisplayMode[] _exactModes;
    private readonly RefreshRate _currentRefreshRate;

    private DisplayModeCatalog(
        DisplayMode current, DisplayMode[] modes, ExactDisplayMode[] exactModes, RefreshRate currentRefreshRate)
    {
        Current = current;
        _modes = modes;
        _exactModes = exactModes;
        _currentRefreshRate = currentRefreshRate;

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

        if (NeedsSwap(usable.Select(m => m.Resolution).ToList(), current.Resolution))
        {
            usable = usable
                .Select(m => new DisplayMode(m.Height, m.Width, m.Frequency, m.BitsPerPixel, m.IsInterlaced))
                .ToList();
        }

        var exact = (exactModes ?? Enumerable.Empty<ExactDisplayMode>())
            .Where(m => m.RefreshRate.IsKnown)
            .ToList();

        if (NeedsSwap(exact.Select(m => m.Resolution).ToList(), current.Resolution))
        {
            exact = exact
                .Select(m => new ExactDisplayMode(m.Height, m.Width, m.RefreshRate))
                .ToList();
        }

        // 今のモードは列挙に含まれていなくても必ず選択肢に出す。
        usable.Add(current);
        return new DisplayModeCatalog(current, usable.Distinct().ToArray(), exact.ToArray(), currentRefreshRate);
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
    /// <remarks>
    /// 今のモードには、QueryDisplayConfig で取った値を優先して使う (メニューの他の表示と揃えるため)。
    /// それ以外は DXGI のモードから、切り捨てると frequency になるものを探し、なければ四捨五入で
    /// frequency になるものを探す。表示上の値 (小数第 2 位) が 1 つに決まらなければ整数のままにする。
    /// </remarks>
    public RefreshRate RefreshRateOf(DisplayResolution resolution, int frequency)
    {
        if (resolution == CurrentResolution
            && frequency == Current.Frequency
            && _currentRefreshRate.IsKnown
            && (frequency <= 1 || IsCloseTo(_currentRefreshRate, frequency)))
        {
            return _currentRefreshRate;
        }

        // 0 と 1 は「ハードウェア既定」で、周波数そのものではない。
        if (frequency <= 1)
        {
            return RefreshRate.Unknown;
        }

        var rates = _exactModes
            .Where(m => m.Resolution == resolution)
            .Select(m => m.RefreshRate)
            .ToList();

        var matches = rates.Where(r => Truncate(r) == frequency).ToList();
        if (matches.Count == 0)
        {
            matches = rates.Where(r => Round(r) == frequency).ToList();
        }

        var shown = matches
            .GroupBy(r => Math.Round(r.Hz, 2, MidpointRounding.AwayFromZero))
            .ToList();
        return shown.Count == 1 ? shown[0].First() : new RefreshRate((uint)frequency, 1);
    }

    private int[] FrequenciesFor(DisplayResolution resolution) =>
        _modes
            .Where(m => m.Resolution == resolution)
            .Select(m => m.Frequency)
            .Distinct()
            .OrderByDescending(f => f)
            .ToArray();

    private static bool NeedsSwap(List<DisplayResolution> resolutions, DisplayResolution current)
    {
        if (current.Width == current.Height)
        {
            return false;
        }

        var swapped = new DisplayResolution(current.Height, current.Width);
        return !resolutions.Contains(current) && resolutions.Contains(swapped);
    }

    private static bool IsCloseTo(RefreshRate rate, int frequency) =>
        Truncate(rate) == frequency || Round(rate) == frequency;

    /// <summary>整数部分 (切り捨て)。rate は IsKnown であること。</summary>
    private static long Truncate(RefreshRate rate) => rate.Numerator / rate.Denominator;

    /// <summary>四捨五入した整数。rate は IsKnown であること。</summary>
    private static long Round(RefreshRate rate) =>
        (long)((2UL * rate.Numerator + rate.Denominator) / (2UL * rate.Denominator));
}
