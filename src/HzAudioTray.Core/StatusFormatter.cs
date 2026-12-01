using System;
using System.Globalization;
using System.Linq;

namespace HzAudioTray.Core;

/// <summary>トレイアイコン、ツールチップ、メニューに出す文字列を組み立てる。</summary>
public static class StatusFormatter
{
    /// <summary>
    /// .NET Framework の NotifyIcon.Text に設定できる最大文字数。
    /// </summary>
    public const int NotifyIconTextMaxLength = 63;

    private const string Unknown = "?";
    private const string UnknownText = "不明";
    private const string Ellipsis = "…";
    private const string NoAudioDevice = "出力デバイスなし";
    private const string NoDisplays = "ディスプレイ情報なし";
    private const string UnknownDisplayName = "不明なディスプレイ";

    // Windows の EndpointFormFactor のうち、ヘッドホンとして描く値。
    private const uint FormFactorHeadphones = 3;
    private const uint FormFactorHeadset = 5;

    /// <summary>"144" や "59.94" のように小数第 2 位までで表す。不明なら "?"。</summary>
    public static string FormatHz(RefreshRate rate)
    {
        if (!rate.IsKnown)
        {
            return Unknown;
        }

        var rounded = Math.Round(rate.Hz, 2, MidpointRounding.AwayFromZero);
        return rounded.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>アイコンに描く文字列。メインディスプレイの Hz を整数に丸める。</summary>
    public static string IconLabel(StatusSnapshot snapshot)
    {
        var primary = snapshot.PrimaryDisplay;
        if (primary is null || !primary.RefreshRate.IsKnown)
        {
            return Unknown;
        }

        var rounded = Math.Round(primary.RefreshRate.Hz, MidpointRounding.AwayFromZero);
        return rounded.ToString("0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// アイコンの数字の下に描く単位。数字が "?" のときは単位を付けないので空文字。
    /// </summary>
    public static string IconUnit(StatusSnapshot snapshot) =>
        snapshot.PrimaryDisplay is { RefreshRate.IsKnown: true } ? "Hz" : string.Empty;

    /// <summary>
    /// 出力デバイス用のアイコンに描く種類。ヘッドホンとヘッドセットはヘッドホン、
    /// それ以外 (種類が取れないときを含む) はスピーカー、デバイスがなければ None。
    /// </summary>
    public static AudioOutputKind AudioIconKind(StatusSnapshot snapshot)
    {
        if (!HasAudioDevice(snapshot))
        {
            return AudioOutputKind.None;
        }

        return snapshot.AudioFormFactor is FormFactorHeadphones or FormFactorHeadset
            ? AudioOutputKind.Headphones
            : AudioOutputKind.Speakers;
    }

    /// <summary>
    /// 1 行目に出力デバイス名、2 行目にリフレッシュレート (メインが先頭) を並べる。
    /// maxLength を超えるときはデバイス名を優先して省略する。
    /// </summary>
    public static string BuildTooltip(StatusSnapshot snapshot, int maxLength)
    {
        if (maxLength < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "maxLength must be positive.");
        }

        var audioLine = AudioDeviceNameOrPlaceholder(snapshot);
        var ratesLine = BuildRatesLine(snapshot);

        var full = audioLine + "\n" + ratesLine;
        if (full.Length <= maxLength)
        {
            return full;
        }

        var audioBudget = maxLength - 1 - ratesLine.Length;
        if (audioBudget >= 2)
        {
            return Truncate(audioLine, audioBudget) + "\n" + ratesLine;
        }

        return Truncate(ratesLine, maxLength);
    }

    public static string AudioMenuText(StatusSnapshot snapshot) =>
        "出力: " + (HasAudioDevice(snapshot) ? snapshot.AudioDeviceName : "なし");

    public static string DisplayMenuText(DisplayInfo display)
    {
        var name = string.IsNullOrWhiteSpace(display.Name) ? UnknownDisplayName : display.Name;
        if (!display.RefreshRate.IsKnown)
        {
            return name + ": 不明";
        }

        var text = name + ": " + FormatHz(display.RefreshRate) + " Hz";
        return display.IsPrimary ? text + " (メイン)" : text;
    }

    /// <summary>
    /// アセンブリの情報バージョン ("0.1.0+コミットハッシュ" など) を "0.1.0 (dcee32f)" の形にする。
    /// コミットハッシュは先頭 7 文字に縮め、それ以外のビルドメタデータはそのまま括弧に入れる。
    /// バージョンがなければ "不明"。
    /// </summary>
    public static string FormatVersion(string? informationalVersion)
    {
        var text = informationalVersion?.Trim() ?? string.Empty;
        var plus = text.IndexOf('+');
        var version = (plus >= 0 ? text.Substring(0, plus) : text).Trim();
        if (version.Length == 0)
        {
            return UnknownText;
        }

        var metadata = plus >= 0 ? text.Substring(plus + 1).Trim() : string.Empty;
        if (metadata.Length == 0)
        {
            return version;
        }

        if (IsCommitHash(metadata))
        {
            metadata = metadata.Substring(0, 7);
        }

        return version + " (" + metadata + ")";
    }

    /// <summary>"1920 x 1080" の形にする。</summary>
    public static string FormatResolution(DisplayResolution resolution) =>
        resolution.Width.ToString(CultureInfo.InvariantCulture) + " x " + resolution.Height.ToString(CultureInfo.InvariantCulture);

    /// <summary>"320 Hz" や "59.94 Hz" の形にする。不明なら "不明"。</summary>
    public static string FormatFrequency(RefreshRate rate) =>
        rate.IsKnown ? FormatHz(rate) + " Hz" : UnknownText;

    /// <summary>git のコミットハッシュ (SHA-1 の 40 桁または SHA-256 の 64 桁の 16 進数) か。</summary>
    private static bool IsCommitHash(string text) =>
        (text.Length == 40 || text.Length == 64) && text.All(Uri.IsHexDigit);

    private static bool HasAudioDevice(StatusSnapshot snapshot) =>
        !string.IsNullOrWhiteSpace(snapshot.AudioDeviceName);

    private static string AudioDeviceNameOrPlaceholder(StatusSnapshot snapshot) =>
        HasAudioDevice(snapshot) ? snapshot.AudioDeviceName! : NoAudioDevice;

    private static string BuildRatesLine(StatusSnapshot snapshot)
    {
        if (snapshot.Displays.Count == 0)
        {
            return NoDisplays;
        }

        // OrderBy は安定ソートなので、メイン以外は元の並び順を保つ。
        var rates = snapshot.Displays
            .OrderBy(d => d.IsPrimary ? 0 : 1)
            .Select(d => FormatHz(d.RefreshRate) + " Hz");
        return string.Join(" / ", rates);
    }

    private static string Truncate(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        if (maxLength == 1)
        {
            return Ellipsis;
        }

        var cut = maxLength - 1;
        if (char.IsHighSurrogate(text[cut - 1]))
        {
            cut--;
        }

        return text.Substring(0, cut) + Ellipsis;
    }
}
