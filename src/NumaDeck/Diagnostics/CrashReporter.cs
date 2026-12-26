using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Catches errors nobody handled, writes them down and offers to report them.
    /// </summary>
    internal class CrashReporter
    {
        private readonly string appFolder, crashFolder;
        private readonly ActivityLog log;
        private readonly HashSet<string> shown = new HashSet<string>();

        public CrashReporter(string folder, ActivityLog activityLog)
        {
            appFolder = folder;
            crashFolder = Path.Combine(folder, "crashes");
            log = activityLog;
        }

        public void Attach()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) =>
            {
                var report = Record(e.Exception, false);
                // The same error may repeat on every repaint; asking once is enough.
                if (report != null && shown.Add(report.Title))
                    CrashDialog.Ask(report);
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Record(e.ExceptionObject as Exception, e.IsTerminating);
        }

        /// <summary>Report of the crash that closed the program last time, or null.</summary>
        public CrashReport TakePending()
        {
            try
            {
                return CrashReport.TakePending(crashFolder);
            }
            catch (IOException)
            {
                return null;
            }
        }

        private CrashReport Record(Exception e, bool isFatal)
        {
            if (e == null)
                return null;
            log.Add(LogKind.Error, e.ToString());
            var report = CrashReport.From(e, appFolder);
            try
            {
                report.Save(crashFolder, isFatal);
            }
            catch (IOException)
            {
                // Disk full or folder locked: the dialog still works.
            }
            catch (UnauthorizedAccessException)
            {
            }

            return report;
        }
    }
}
