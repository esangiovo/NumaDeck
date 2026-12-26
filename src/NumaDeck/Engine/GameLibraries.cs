using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// Finds the folders of the Steam, Epic, GOG and Xbox libraries.
    /// </summary>
    internal static class GameLibraries
    {
        public static List<string> FindAll()
        {
            var r = new List<string>();
            Try(() => Steam(r));
            Try(() => Gog(r));
            Try(() => Epic(r));
            Try(() => Xbox(r));
            return r;
        }

        private static void Try(Action a)
        {
            try
            {
                a();
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }

        private static void AddFolder(List<string> r, string p)
        {
            if (string.IsNullOrEmpty(p))
                return;
            p = p.Replace('/', '\\').TrimEnd('\\');
            if (p.Length > 3 && Directory.Exists(p))
                AppConfig.JoinLines(r, p);
        }

        private static void Steam(List<string> r)
        {
            string s = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string
                ?? Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (s == null)
                return;
            AddFolder(r, s + @"\steamapps\common");
            string vdf = s + @"\steamapps\libraryfolders.vdf";
            if (File.Exists(vdf))
            {
                foreach (var p in ParseVdf(File.ReadAllText(vdf)))
                    AddFolder(r, p + @"\steamapps\common");
            }
        }

        public static List<string> ParseVdf(string t)
        {
            var l = new List<string>();
            foreach (Match m in Regex.Matches(t, "\"path\"\\s+\"([^\"]+)\""))
                l.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            return l;
        }

        private static void Gog(List<string> r)
        {
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games"))
                if (k != null)
                {
                    foreach (var n in k.GetSubKeyNames())
                    {
                        using (var s = k.OpenSubKey(n))
                            if (s != null)
                                AddFolder(r, s.GetValue("path") as string);
                    }
                }
        }

        private static void Epic(List<string> r)
        {
            string d = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
                + @"\Epic\EpicGamesLauncher\Data\Manifests";
            if (!Directory.Exists(d))
                return;
            foreach (var f in Directory.GetFiles(d, "*.item"))
            {
                var m = Regex.Match(File.ReadAllText(f), "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success)
                    AddFolder(r, m.Groups[1].Value.Replace(@"\\", @"\"));
            }
        }

        private static void Xbox(List<string> r)
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType == DriveType.Fixed && d.IsReady)
                    AddFolder(r, d.Name + "XboxGames");
            }
        }
    }
}
