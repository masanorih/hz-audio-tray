using System.Reflection;
using HzAudioTray.Core;

namespace HzAudioTray;

/// <summary>メニューの見出しや About ダイアログに出すアプリの情報。</summary>
internal static class AppInfo
{
    public const string Name = "HzAudioTray";
    public const string Summary = "メインディスプレイのリフレッシュレートと既定のサウンド出力先をタスクトレイに表示します。";
    public const string License = "MIT License";
    public const string ProjectUrl = "https://github.com/masanorih/hz-audio-tray";

    private static readonly Assembly Assembly = typeof(AppInfo).Assembly;

    /// <summary>"0.1.0 (dcee32f)" の形のバージョン。取れなければ "不明"。</summary>
    public static string Version =>
        StatusFormatter.FormatVersion(
            Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>Directory.Build.props の Copyright。取れなければ空文字。</summary>
    public static string Copyright =>
        Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty;
}
