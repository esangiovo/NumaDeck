using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Starts the program with Windows, through a scheduled task.
    /// </summary>
    internal static class StartupTask
    {
        private const string TaskName = "NumaDeck";

        private static int RunSchtasks(string args)
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false }))
                {
                    p.WaitForExit(15000);
                    return p.HasExited ? p.ExitCode : -1;
                }
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                return -1;
            }
        }

        public static bool IsEnabled() => RunSchtasks("/Query /TN " + TaskName) == 0;

        // Scheduled task: opens as administrator without asking and without the default 3-day limit.
        public static string BuildXml(string user, string exe)
        {
            Func<string, string> x = s => System.Security.SecurityElement.Escape(s);
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n"
                + "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + x(user) + "</UserId></LogonTrigger></Triggers>\r\n"
                + "<Principals><Principal id=\"Author\"><UserId>" + x(user)
                + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n"
                + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
                + "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>\r\n"
                + "<Actions Context=\"Author\"><Exec><Command>" + x(exe)
                + "</Command><Arguments>/tray</Arguments></Exec></Actions>\r\n</Task>\r\n";
        }

        public static bool SetEnabled(bool enabled)
        {
            if (!enabled)
                return RunSchtasks("/Delete /F /TN " + TaskName) == 0;
            string f = Path.Combine(Path.GetTempPath(), "NumaDeck-task-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(f, BuildXml(WindowsIdentity.GetCurrent().Name, Application.ExecutablePath), Encoding.Unicode);
                return RunSchtasks("/Create /F /TN " + TaskName + " /XML \"" + f + "\"") == 0;
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                return false;
            }
            finally
            {
                try
                {
                    File.Delete(f);
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }
            }
        }
    }
}
