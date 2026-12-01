using System;
using System.Collections.Generic;
using System.Linq;

namespace HzAudioTray.Core;

/// <summary>
/// ある時点の「既定の出力デバイス」と「ディスプレイ一覧」。
/// 前回と等しければアイコンを描き直さない、という判定に使う。
/// </summary>
public sealed class StatusSnapshot : IEquatable<StatusSnapshot>
{
    private readonly DisplayInfo[] _displays;

    /// <param name="audioFormFactor">
    /// 既定の出力デバイスの種類 (Windows の EndpointFormFactor の値)。取れないときは null。
    /// </param>
    public StatusSnapshot(string? audioDeviceName, IReadOnlyList<DisplayInfo> displays, uint? audioFormFactor = null)
    {
        if (displays is null)
        {
            throw new ArgumentNullException(nameof(displays));
        }

        AudioDeviceName = audioDeviceName;
        _displays = displays.ToArray();
    }

    /// <summary>既定の出力デバイス名。デバイスがないときは null。</summary>
    public string? AudioDeviceName { get; }

    /// <summary>既定の出力デバイスの種類 (Windows の EndpointFormFactor の値)。取れないときは null。</summary>
    public uint? AudioFormFactor => throw new NotImplementedException();

    public IReadOnlyList<DisplayInfo> Displays => _displays;

    /// <summary>メインディスプレイ。フラグ付きがなければ先頭、空なら null。</summary>
    public DisplayInfo? PrimaryDisplay =>
        _displays.FirstOrDefault(d => d.IsPrimary) ?? _displays.FirstOrDefault();

    public bool Equals(StatusSnapshot? other) =>
        other is not null
        && string.Equals(AudioDeviceName, other.AudioDeviceName, StringComparison.Ordinal)
        && _displays.SequenceEqual(other._displays);

    public override bool Equals(object? obj) => Equals(obj as StatusSnapshot);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = AudioDeviceName is null ? 0 : StringComparer.Ordinal.GetHashCode(AudioDeviceName);
            foreach (var display in _displays)
            {
                hash = (hash * 397) ^ display.GetHashCode();
            }

            return hash;
        }
    }
}
