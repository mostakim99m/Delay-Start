using System;
using System.Threading;
using System.Windows.Forms;
using Suite.Shared;

namespace DelayStart
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            using (var mutex = new Mutex(true, @"Local\DelayedStartupManager.SingleInstance", out bool first))
            {
                if (!first)
                {
                    MessageBox.Show("Delay Start is already running (see the system tray).", "Delay Start",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
#if NET
                Application.SetHighDpiMode(HighDpiMode.SystemAware);
#endif
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(DataStore.Load(), StartedByWindows(args)));
                return 0;
            }
        }

        /// <summary>True when Windows launched us at sign-in (not when the user opened the app).</summary>
        static bool StartedByWindows(string[] args)
        {
            if (Array.IndexOf(args, MainForm.AutostartFlag) >= 0) return true;
            // An older (Python) startup entry without the flag: a launch within 5 min of boot counts.
            string old = StartupRegistry.Get(MainForm.OldStartupName);
            return old != null && !old.Contains(MainForm.AutostartFlag) && Win32.UptimeSeconds() < 300;
        }
    }
}
