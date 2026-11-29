using System.ComponentModel;
using System.Diagnostics;

namespace HzAudioTray;

/// <summary>URL や ms-settings: などを、既定のアプリで開く。</summary>
internal static class ShellLauncher
{
    public static void TryOpen(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            // 開けるアプリがない環境では何もしない。
        }
    }
}
