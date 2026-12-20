using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BatteryPlug;

internal static class Program
{
    public const string TrayArgument = "--tray";

    private const string MutexName = @"Local\BatteryPlug-7C1E5B0A-SingleInstance";

    [STAThread]
    private static void Main(string[] args)
    {
#if NET
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
#endif
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show(
                "Battery Plug is already running.\n\nLook for its icon in the system tray, near the clock.",
                "Battery Plug", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using var form = new MainForm(startInTray: args.Contains(TrayArgument));
        Application.Run(form);
        GC.KeepAlive(mutex);
    }
}
