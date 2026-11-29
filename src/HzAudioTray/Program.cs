using System;
using System.Threading;
using System.Windows.Forms;

namespace HzAudioTray;

internal static class Program
{
    private const string SingleInstanceMutexName = @"Local\HzAudioTray.SingleInstance";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            // すでに常駐しているので何もしない。
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var context = new TrayApplicationContext();
        Application.Run(context);
    }
}
