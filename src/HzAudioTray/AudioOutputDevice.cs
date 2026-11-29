namespace HzAudioTray;

/// <summary>メニューに並べる再生デバイス 1 つぶんの情報。</summary>
internal sealed class AudioOutputDevice
{
    public AudioOutputDevice(string id, string name, bool isDefault)
    {
        Id = id;
        Name = name;
        IsDefault = isDefault;
    }

    /// <summary>Core Audio のエンドポイント ID。</summary>
    public string Id { get; }

    public string Name { get; }

    public bool IsDefault { get; }
}
