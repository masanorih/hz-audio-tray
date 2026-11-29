namespace HzAudioTray.Core;

/// <summary>
/// リフレッシュレートを分数のまま持つ表示モード。DXGI の GetDisplayModeList が返すモードを表す。
/// EnumDisplaySettings の整数の周波数を、59.94 Hz のような正確な値で表示するために使う。
/// </summary>
public readonly struct ExactDisplayMode
{
    public ExactDisplayMode(int width, int height, RefreshRate refreshRate)
    {
        Width = width;
        Height = height;
        RefreshRate = refreshRate;
    }

    public int Width { get; }

    public int Height { get; }

    public RefreshRate RefreshRate { get; }

    public DisplayResolution Resolution => new(Width, Height);
}
