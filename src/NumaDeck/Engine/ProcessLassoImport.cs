using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// Reads, backs up and turns off only the affinity rules of Process Lasso. The rest of it does not change.
    /// </summary>
    internal class ProcessLassoImport
    {
        /// <summary>
        /// One affinity rule read from Process Lasso.
        /// </summary>
        public class AffinityRule
        {
            public string Name;
            public ulong Restrict;
        }

        public string IniPath, BackupPath;
        private const string AffinityKey = "DefaultAffinitiesEx=";

        public ProcessLassoImport(string folder)
        {
            IniPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"ProcessLasso\config\prolasso.ini");
            BackupPath = Path.Combine(folder, "process-lasso-backup.ini");
        }

        public bool HasBackup => File.Exists(BackupPath);

        public static ulong ParseMask(string s)
        {
            ulong m = 0;
            foreach (var p in s.Split(';'))
            {
                var q = p.Split('-');
                int a, b;
                if (!int.TryParse(q[0].Trim(), out a))
                    continue;
                b = a;
                if (q.Length > 1)
                    int.TryParse(q[1].Trim(), out b);
                for (int i = a; i <= b && i < 64; i++)
                    m |= 1UL << i;
            }

            return m;
        }

        public static List<AffinityRule> ExtractLine(string text)
        {
            var l = new List<AffinityRule>();
            foreach (var line in text.Split('\n'))
            {
                if (!line.StartsWith(AffinityKey, StringComparison.OrdinalIgnoreCase))
                    continue;
                var c = line.Substring(AffinityKey.Length).Trim().Split(',');
                for (int i = 0; i + 2 < c.Length; i += 3)
                    l.Add(new AffinityRule { Name = c[i].Trim(), Restrict = ParseMask(c[i + 2]) });
            }

            return l;
        }

        public static string WithoutRules(string text)
        {
            var l = text.Split('\n');
            for (int i = 0; i < l.Length; i++)
            {
                if (l[i].StartsWith(AffinityKey, StringComparison.OrdinalIgnoreCase))
                    l[i] = AffinityKey + (l[i].EndsWith("\r") ? "\r" : "");
            }

            return string.Join("\n", l);
        }

        public List<AffinityRule> Read()
        {
            try
            {
                return File.Exists(IniPath) ? ExtractLine(File.ReadAllText(IniPath, Encoding.Unicode)) : new List<AffinityRule>();
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                return new List<AffinityRule>();
            }
        }

        // Process Lasso games that become games here: those pinned to a single CPU, the games one.
        public static List<string> Games(List<AffinityRule> rules, ulong gameCpu)
        {
            var r = new List<string>();
            foreach (var x in rules)
            {
                string n = x.Name.Substring(x.Name.LastIndexOf('\\') + 1);
                if (x.Restrict != 0 && (x.Restrict & ~gameCpu) == 0 && n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && !n.Contains("*") && !Engine.NeverGames.Contains(n))
                    AppConfig.JoinLines(r, n);
            }

            return r;
        }

        public string Disable()
        {
            try
            {
                string t = File.ReadAllText(IniPath, Encoding.Unicode);
                if (!HasBackup)
                    File.Copy(IniPath, BackupPath);
                else
                    File.Copy(IniPath, BackupPath.Replace(".ini", "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".ini"));
                File.WriteAllText(IniPath, WithoutRules(t), Encoding.Unicode);
                return null;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        // Restores only the rules line, so later changes made in Process Lasso are kept.
        public string Back()
        {
            try
            {
                string rule = AffinityKey;
                foreach (var l in File.ReadAllText(BackupPath, Encoding.Unicode).Split('\n'))
                {
                    if (l.StartsWith(AffinityKey, StringComparison.OrdinalIgnoreCase))
                        rule = l.TrimEnd(new[] { '\r' });
                }

                var a = File.ReadAllText(IniPath, Encoding.Unicode).Split('\n');
                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i].StartsWith(AffinityKey, StringComparison.OrdinalIgnoreCase))
                        a[i] = rule + (a[i].EndsWith("\r") ? "\r" : "");
                }

                File.WriteAllText(IniPath, string.Join("\n", a), Encoding.Unicode);
                return null;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }
    }
}
