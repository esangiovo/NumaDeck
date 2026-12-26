using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Entry point.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string folder = Path.GetDirectoryName(Application.ExecutablePath);
            var config = AppConfig.Load(Path.Combine(folder, "settings.ini"));
            Localizer.Use(config.Language);
            if (Array.IndexOf(args, "/selftest") >= 0)
                return SelfTest.Run(folder);
            int measure = Array.IndexOf(args, "/measure");
            if (measure >= 0)
                return CoreProfiler.RunHelper((int)Number(args, measure + 1, 1000), Number(args, measure + 2, 0), Number(args, measure + 3, 0) == 1);
            bool isFirst;
            using (new Mutex(true, @"Global\NumaDeck_single", out isFirst))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Global\NumaDeck_show"))
            {
                if (!isFirst)
                {
                    // Already open: ask that one to show its window.
                    show.Set();
                    return 1;
                }

                RunWindow(folder, config, show, Array.IndexOf(args, "/tray") >= 0);
            }

            // Only now, with the mutex free, can the new version take over.
            if (Updater.RestartRequested)
                Process.Start(Application.ExecutablePath);
            return 0;
        }

        private static uint Number(string[] args, int index, uint fallback)
        {
            uint n;
            return index < args.Length && uint.TryParse(args[index], out n) ? n : fallback;
        }

        private static void RunWindow(string folder, AppConfig config, WaitHandle show, bool trayOnly)
        {
            NativeMethods.SetProcessDPIAware();
            NativeMethods.EnablePrivilege("SeDebugPrivilege");
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
                Theme.Scale = g.DpiX / 96f;
            var log = new ActivityLog(Path.Combine(folder, "logs"));
            Suppressed.Log = log;
            var crashes = new CrashReporter(folder, log);
            crashes.Attach();
            Updater.CleanUp(Application.ExecutablePath);
            var sequence = new StartupSequence(folder, config, log, trayOnly);
            RegisteredWaitHandle wait = null;
            Func<StartupSequence, MainWindow> createWindow = s =>
            {
                var window = new MainWindow(s.Engine, folder, trayOnly) { PendingCrash = crashes.TakePending() };
                // The user may have answered "Not now" when it opened: the menu keeps showing that there is a new version.
                if (s.Update != null && s.Update.Version.ToString() != config.SkippedVersion)
                    window.SetUpdate(s.Update);
                wait = ThreadPool.RegisterWaitForSingleObject(show, (state, timedOut) => window.BringUpFromAnyThread(), null, -1, false);
                return window;
            };
            if (trayOnly)
            {
                sequence.Run();
                Application.Run(createWindow(sequence));
            }
            else
                Application.Run(new StartupContext(sequence, config, createWindow));
            if (wait != null)
                wait.Unregister(null);
            RunningMarker.Stop();
        }
    }
}
