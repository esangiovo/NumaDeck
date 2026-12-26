using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// A crash, written so that it can be published: no user name, computer name or personal folder.
    /// The text is always in English, because it is meant for a GitHub issue.
    /// </summary>
    internal class CrashReport
    {
        // Windows refuses to open addresses longer than about 2,000 characters.
        private const int MaxUrl = 1900;
        private const string PendingFile = "pending.txt";

        public string Title, Text;

        public static CrashReport From(Exception e, string appFolder)
        {
            var clean = new Func<string, string>(s => Sanitize(s, appFolder));
            var root = e;
            while (root.InnerException != null)
                root = root.InnerException;
            string place = FirstOwnFrame(root.StackTrace) ?? FirstOwnFrame(e.StackTrace);
            var text = new StringBuilder();
            text.AppendLine("NumaDeck " + AppInfo.VersionText + ", " + Localizer.Language);
            text.AppendLine(Environment.OSVersion.VersionString + ", .NET " + Environment.Version);
            text.AppendLine(Environment.ProcessorCount + " logical processors");
            text.AppendLine(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC").AppendLine();
            text.Append(clean(e.ToString()));
            return new CrashReport
            {
                Title = clean("Crash: " + root.GetType().Name + (place == null ? "" : " in " + place)),
                Text = text.ToString()
            };
        }

        /// <summary>Removes what identifies the person or the PC.</summary>
        internal static string Sanitize(string s, string appFolder)
        {
            if (!string.IsNullOrEmpty(appFolder))
                s = Replace(s, appFolder.TrimEnd('\\', '/'), "<app>");
            s = Regex.Replace(s, @"([A-Za-z]:\\Users\\)[^\\\r\n""'<>|:*?]+", "$1<user>", RegexOptions.IgnoreCase);
            // Very short names would also erase parts of ordinary words.
            if (Environment.UserName.Length > 2)
                s = Replace(s, Environment.UserName, "<user>");
            if (Environment.MachineName.Length > 2)
                s = Replace(s, Environment.MachineName, "<pc>");
            return s;
        }

        private static string Replace(string s, string what, string with)
            => Regex.Replace(s, @"(?<!\w)" + Regex.Escape(what) + @"(?!\w)", with.Replace("$", "$$"), RegexOptions.IgnoreCase);

        /// <summary>First method of this program in a stack trace, such as "Engine.RunCycle".</summary>
        internal static string FirstOwnFrame(string stackTrace)
        {
            var m = Regex.Match(stackTrace ?? "", @"\bNumaDeck\.([\w.+<>]+)");
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>
        /// Address that opens a new issue already filled in. Long reports are cut; the full text goes to the clipboard.
        /// </summary>
        public string IssueUrl(string projectUrl)
        {
            string start = projectUrl + "/issues/new?labels=crash&title=" + Uri.EscapeDataString(Title) + "&body=";
            const string Intro = "**What were you doing when it happened?**\n\n\n**Report**\n```\n";
            const string Cut = "\n[cut: the full report is in your clipboard, paste it here]";
            const string End = "\n```\n";
            string text = Text.Replace("\r", "");
            string url = start + Uri.EscapeDataString(Intro + text + End);
            int length = text.Length;
            while (url.Length > MaxUrl && length > 0)
            {
                length -= Math.Max(20, (url.Length - MaxUrl) / 3);
                url = start + Uri.EscapeDataString(Intro + text.Substring(0, Math.Max(0, length)) + Cut + End);
            }

            return url;
        }

        /// <summary>Saves the report. If the program is about to die, the next start offers to send it.</summary>
        public void Save(string crashFolder, bool isFatal)
        {
            Directory.CreateDirectory(crashFolder);
            string content = Title + "\r\n" + Text;
            string name = "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".txt";
            File.WriteAllText(Path.Combine(crashFolder, name), content, Encoding.UTF8);
            if (isFatal)
                File.WriteAllText(Path.Combine(crashFolder, PendingFile), content, Encoding.UTF8);
        }

        /// <summary>Report of the crash that closed the program last time, or null. Offered only once.</summary>
        public static CrashReport TakePending(string crashFolder)
        {
            string file = Path.Combine(crashFolder, PendingFile);
            if (!File.Exists(file))
                return null;
            var parts = File.ReadAllText(file, Encoding.UTF8).Split(new[] { "\r\n" }, 2, StringSplitOptions.None);
            File.Delete(file);
            return parts.Length == 2 ? new CrashReport { Title = parts[0], Text = parts[1] } : null;
        }
    }
}
