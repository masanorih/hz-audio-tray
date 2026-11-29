using System;

namespace HzAudioTray.Core;

/// <summary>1 台のディスプレイの表示用情報。</summary>
public sealed class DisplayInfo : IEquatable<DisplayInfo>
{
    public DisplayInfo(string? name, RefreshRate refreshRate, bool isPrimary, string? deviceName = null)
    {
        Name = name ?? string.Empty;
        RefreshRate = refreshRate;
        IsPrimary = isPrimary;
        DeviceName = deviceName ?? string.Empty;
    }

    public string Name { get; }

    /// <summary>
    /// GDI のデバイス名 (\\.\DISPLAY1 など)。表示モードの列挙と変更に使う。不明なら空文字。
    /// </summary>
    public string DeviceName { get; }

    public RefreshRate RefreshRate { get; }

    public bool IsPrimary { get; }

    public bool Equals(DisplayInfo? other) =>
        other is not null
        && string.Equals(Name, other.Name, StringComparison.Ordinal)
        && RefreshRate == other.RefreshRate
        && IsPrimary == other.IsPrimary
        && string.Equals(DeviceName, other.DeviceName, StringComparison.Ordinal);

    public override bool Equals(object? obj) => Equals(obj as DisplayInfo);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = StringComparer.Ordinal.GetHashCode(Name);
            hash = (hash * 397) ^ RefreshRate.GetHashCode();
            hash = (hash * 397) ^ (IsPrimary ? 1 : 0);
            hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(DeviceName);
            return hash;
        }
    }
}
