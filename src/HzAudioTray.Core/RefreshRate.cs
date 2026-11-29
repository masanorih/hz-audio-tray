using System;

namespace HzAudioTray.Core;

/// <summary>
/// ディスプレイのリフレッシュレートを分数 (Numerator / Denominator) で保持する。
/// QueryDisplayConfig が返す DISPLAYCONFIG_RATIONAL をそのまま扱うための型。
/// </summary>
public readonly struct RefreshRate : IEquatable<RefreshRate>
{
    public RefreshRate(uint numerator, uint denominator)
    {
        Numerator = numerator;
        Denominator = denominator;
    }

    public static RefreshRate Unknown => default;

    public uint Numerator { get; }

    public uint Denominator { get; }

    /// <summary>分子・分母ともに 0 でないときだけ有効な値とみなす。</summary>
    public bool IsKnown => Numerator != 0 && Denominator != 0;

    /// <summary>Hz 単位の値。不明なときは 0。</summary>
    public double Hz => IsKnown ? (double)Numerator / Denominator : 0.0;

    public bool Equals(RefreshRate other) =>
        Numerator == other.Numerator && Denominator == other.Denominator;

    public override bool Equals(object? obj) => obj is RefreshRate other && Equals(other);

    public override int GetHashCode() => unchecked((int)(Numerator * 397) ^ (int)Denominator);

    public static bool operator ==(RefreshRate left, RefreshRate right) => left.Equals(right);

    public static bool operator !=(RefreshRate left, RefreshRate right) => !left.Equals(right);
}
