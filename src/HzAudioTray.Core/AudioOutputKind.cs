namespace HzAudioTray.Core;

/// <summary>出力デバイス用のトレイアイコンに描く、既定の出力デバイスの種類。</summary>
public enum AudioOutputKind
{
    /// <summary>既定の出力デバイスがない。</summary>
    None,

    /// <summary>スピーカー。ヘッドホン以外はすべてこれにまとめる。</summary>
    Speakers,

    /// <summary>ヘッドホンとヘッドセット。</summary>
    Headphones,
}
