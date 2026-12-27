using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// Finds the folders where Steam and Xbox keep all their games. The other stores install each one anywhere.
    /// </summary>
    internal static class GameLibraries
    {
        /// <summary>Folders in which everything is a game.</summary>
        public static List<string> FindAll()
        {
            var r = new List<string>();
            Suppressed.Try(() => FindSteam().ForEach(x => AddFolder(r, x + @"\common")));
            Suppressed.Try(() => FindXbox().ForEach(x => AddFolder(r, x)));
            return r;
        }

        private static void AddFolder(List<string> r, string p)
        {
            p = p.Replace('/', '\\').TrimEnd('\\');
            if (p.Length > 3 && Directory.Exists(p))
                AppConfig.JoinLines(r, p);
        }

        /// <summary>The "steamapps" folder of each library, on any disk.</summary>
        public static List<string> FindSteam()
        {
            var r = new List<string>();
            string steam = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string
                ?? Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam == null)
                return r;
            AppConfig.JoinLines(r, steam.Replace('/', '\\') + @"\steamapps");
            string list = steam + @"\steamapps\libraryfolders.vdf";
            if (File.Exists(list))
            {
                foreach (var p in ParseVdf(File.ReadAllText(list)))
                    AppConfig.JoinLines(r, p + @"\steamapps");
            }

            return r;
        }

        public static List<string> ParseVdf(string t)
        {
            var l = new List<string>();
            foreach (Match m in Regex.Matches(t, "\"path\"\\s+\"([^\"]+)\""))
                l.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            return l;
        }

        /// <summary>The folder that the Xbox app uses on each disk, which the user may have renamed.</summary>
        public static List<string> FindXbox()
        {
            var r = new List<string>();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady)
                    continue;
                string mark = d.Name + ".GamingRoot", name = null;
                Suppressed.Try(() => name = File.Exists(mark) ? GameFinder.ReadGamingRoot(File.ReadAllBytes(mark)) : null);
                string folder = d.Name + (string.IsNullOrEmpty(name) ? "XboxGames" : name.TrimStart('\\'));
                if (Directory.Exists(folder))
                    r.Add(folder);
            }

            return r;
        }
    }
}
