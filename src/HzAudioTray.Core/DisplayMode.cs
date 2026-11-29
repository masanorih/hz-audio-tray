using System;

namespace HzAudioTray.Core;

/// <summary>画面の解像度 (横 x 縦ピクセル)。</summary>
public readonly struct DisplayResolution : IEquatable<DisplayResolution>
{
    public DisplayResolution(int width, int height)
    {
        Width = width;
        Height = height;
    }

    public int Width { get; }

    public int Height { get; }

    public bool Equals(DisplayResolution other) => Width == other.Width && Height == other.Height;

    public override bool Equals(object? obj) => obj is DisplayResolution other && Equals(other);

    public override int GetHashCode() => unchecked((Width * 397) ^ Height);

    public static bool operator ==(DisplayResolution left, DisplayResolution right) => left.Equals(right);

    public static bool operator !=(DisplayResolution left, DisplayResolution right) => !left.Equals(right);
}

/// <summary>EnumDisplaySettings が返す 1 つの表示モード。</summary>
public readonly struct DisplayMode : IEquatable<DisplayMode>
{
    public DisplayMode(int width, int height, int frequency, int bitsPerPixel, bool isInterlaced)
    {
        Width = width;
        Height = height;
        Frequency = frequency;
        BitsPerPixel = bitsPerPixel;
        IsInterlaced = isInterlaced;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>リフレッシュレート (Hz, 整数)。0 と 1 は「ハードウェア既定」を表す。</summary>
    public int Frequency { get; }

    public int BitsPerPixel { get; }

    public bool IsInterlaced { get; }

    public DisplayResolution Resolution => new(Width, Height);

    public bool Equals(DisplayMode other) =>
        Width == other.Width
        && Height == other.Height
        && Frequency == other.Frequency
        && BitsPerPixel == other.BitsPerPixel
        && IsInterlaced == other.IsInterlaced;

    public override bool Equals(object? obj) => obj is DisplayMode other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = Width;
            hash = (hash * 397) ^ Height;
            hash = (hash * 397) ^ Frequency;
            hash = (hash * 397) ^ BitsPerPixel;
            hash = (hash * 397) ^ (IsInterlaced ? 1 : 0);
            return hash;
        }
    }

    public static bool operator ==(DisplayMode left, DisplayMode right) => left.Equals(right);

    public static bool operator !=(DisplayMode left, DisplayMode right) => !left.Equals(right);
}
