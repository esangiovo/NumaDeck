using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// Finds the games installed on the PC from what each store, and Windows itself, writes about them. Nothing is searched file by file.
    /// </summary>
    internal static class GameFinder
    {
        private const string ProgramsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        /// <summary>Tools that Steam lists next to the games: shared components, SteamVR and Wallpaper Engine.</summary>
        private static readonly HashSet<string> SteamTools = new HashSet<string> { "228980", "250820", "431960" };

        /// <summary>Stores that are recognized by who signs the installed program.</summary>
        private static readonly string[][] Publishers =
        {
            new[] { "Electronic Arts", "EA" },
            new[] { "Blizzard", "Battle.net" },
            new[] { "Ubisoft", "Ubisoft" },
            new[] { "Rockstar", "Rockstar Games" }
        };

        private static readonly string[] Launchers =
        {
            "EA app", "EA Desktop", "Origin", "Battle.net", "Ubisoft Connect", "Ubisoft Game Launcher", "Uplay", "Launcher",
            "Rockstar Games Launcher", "Rockstar Games Social Club", "Social Club", "Amazon Games"
        };

        public static List<InstalledGame> FindAll()
        {
            var r = new List<InstalledGame>();
            // The stores that know the name come first: the same folder is not added twice.
            Suppressed.Try(() => FindSteam(r));
            Suppressed.Try(() => FindEpic(r));
            Suppressed.Try(() => FindGog(r));
            Suppressed.Try(() => FindXbox(r));
            Suppressed.Try(() => FindRiot(r));
            Suppressed.Try(() => FindInstalledPrograms(r));
            Suppressed.Try(() => FindUbisoft(r));
            Suppressed.Try(() => FindRockstar(r));
            Suppressed.Try(() => FindRememberedByWindows(r));
            return r;
        }

        private static void Add(List<InstalledGame> r, string store, string name, string folder)
        {
            if (string.IsNullOrEmpty(folder))
                return;
            folder = CleanPath(folder);
            if (!IsUsable(folder) || !Directory.Exists(folder) || r.Exists(x => IsSameOrInside(folder, x.Location)))
                return;
            name = CleanName(name);
            r.Add(new InstalledGame { Store = store, Name = name == "" ? Path.GetFileName(folder) : name, Location = folder });
        }

        internal static string CleanPath(string path) => path.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');

        /// <summary>Without trademark signs and characters that the settings file uses.</summary>
        internal static string CleanName(string name)
            => name == null ? "" : Regex.Replace(Regex.Replace(name, "[™®©|\r\n]", ""), @"\s+", " ").Trim();

        /// <summary>Never a whole disk nor the folder of Windows, whatever the store says.</summary>
        internal static bool IsUsable(string folder)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return folder.Length > 3 && folder.IndexOf(":\\", StringComparison.Ordinal) == 1
                && (windows == "" || !IsSameOrInside(folder, windows) && !IsSameOrInside(windows, folder));
        }

        internal static bool IsSameOrInside(string path, string folder)
            => path.Equals(folder, StringComparison.OrdinalIgnoreCase) || Engine.IsInside(path, folder);

        private static void FindSteam(List<InstalledGame> r)
        {
            foreach (string library in GameLibraries.FindSteam())
            {
                if (!Directory.Exists(library))
                    continue;
                foreach (string file in Directory.GetFiles(library, "appmanifest_*.acf"))
                {
                    var game = ReadSteam(File.ReadAllText(file));
                    if (game != null)
                        Add(r, "Steam", game.Name, library + @"\common\" + game.Location);
                }
            }
        }

        /// <summary>Returns the name and the folder inside "common", or null if it is not a game or is not fully installed.</summary>
        internal static InstalledGame ReadSteam(string manifest)
        {
            const int FullyInstalled = 4;
            Func<string, string> read = key => Regex.Match(manifest, "\"" + key + "\"\\s+\"([^\"]*)\"").Groups[1].Value;
            string name = read("name"), folder = read("installdir");
            int state;
            if (!int.TryParse(read("StateFlags"), out state) || (state & FullyInstalled) == 0 || folder == "" || SteamTools.Contains(read("appid"))
                || name.StartsWith("Proton ", StringComparison.Ordinal) || name.StartsWith("Steam Linux Runtime", StringComparison.Ordinal))
                return null;
            return new InstalledGame { Store = "Steam", Name = name, Location = folder };
        }

        private static void FindEpic(List<InstalledGame> r)
        {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
                + @"\Epic\EpicGamesLauncher\Data\Manifests";
            if (!Directory.Exists(folder))
                return;
            foreach (string file in Directory.GetFiles(folder, "*.item"))
            {
                var game = ReadEpic(File.ReadAllText(file));
                if (game != null)
                    Add(r, "Epic Games", game.Name, game.Location);
            }
        }

        /// <summary>Returns null for the Unreal editor, its plugins and what is still downloading.</summary>
        internal static InstalledGame ReadEpic(string manifest)
        {
            Func<string, string> read = key => Regex.Unescape(
                Regex.Match(manifest, "\"" + key + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"").Groups[1].Value);
            var categories = Regex.Match(manifest, "\"AppCategories\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (categories.Success && categories.Groups[1].Value.IndexOf("\"games\"", StringComparison.OrdinalIgnoreCase) < 0
                || Regex.IsMatch(manifest, "\"bIsIncompleteInstall\"\\s*:\\s*true"))
                return null;
            string location = read("InstallLocation");
            return location == "" ? null : new InstalledGame { Store = "Epic Games", Name = read("DisplayName"), Location = location };
        }

        private static void FindGog(List<InstalledGame> r)
        {
            ForEachKey(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\GOG.com\Games", (name, key) =>
            {
                if (string.IsNullOrEmpty(key.GetValue("dependsOn") as string)) // Otherwise it is an expansion.
                    Add(r, "GOG", key.GetValue("gameName") as string, key.GetValue("path") as string);
            });
        }

        private static void FindXbox(List<InstalledGame> r)
        {
            foreach (string library in GameLibraries.FindXbox())
            {
                foreach (string folder in Directory.GetDirectories(library))
                {
                    if (Directory.Exists(folder + @"\Content"))
                        Add(r, "Xbox", Path.GetFileName(folder), folder);
                }
            }
        }

        private static void FindRiot(List<InstalledGame> r)
        {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) + @"\Riot Games\Metadata";
            if (!Directory.Exists(folder))
                return;
            foreach (string file in Directory.GetFiles(folder, "*.product_settings.yaml", SearchOption.AllDirectories))
            {
                string location = ReadRiot(File.ReadAllText(file));
                if (location != null)
                    Add(r, "Riot Games", Path.GetFileName(location), location);
            }
        }

        /// <summary>Folder of the game. Valorant keeps its files one level below, in "live".</summary>
        internal static string ReadRiot(string settings)
        {
            var match = Regex.Match(settings, "^\\s*product_install_full_path:\\s*(.+?)\\s*$", RegexOptions.Multiline);
            if (!match.Success)
                return null;
            string path = CleanPath(match.Groups[1].Value);
            return path.EndsWith(@"\live", StringComparison.OrdinalIgnoreCase) ? path.Substring(0, path.Length - 5) : path;
        }

        /// <summary>EA, Battle.net, Amazon and others, from the list of installed programs.</summary>
        private static void FindInstalledPrograms(List<InstalledGame> r)
        {
            Action<string, RegistryKey> read = (id, key) =>
            {
                string name = CleanName(key.GetValue("DisplayName") as string), folder = key.GetValue("InstallLocation") as string;
                if (string.IsNullOrEmpty(folder) || name == "")
                    return;
                string store = StoreOf(id, name, key.GetValue("Publisher") as string);
                if (store == null && IsUsable(CleanPath(folder)) && File.Exists(CleanPath(folder) + @"\__Installer\installerdata.xml"))
                    store = "EA";
                if (store != null)
                    Add(r, store, name, folder);
            };
            ForEachKey(RegistryHive.LocalMachine, RegistryView.Registry64, ProgramsKey, read);
            ForEachKey(RegistryHive.LocalMachine, RegistryView.Registry32, ProgramsKey, read);
            ForEachKey(RegistryHive.CurrentUser, RegistryView.Default, ProgramsKey, read);
        }

        /// <summary>Returns null if it is not a game of a known store.</summary>
        internal static string StoreOf(string id, string name, string publisher)
        {
            if (IsLauncher(name))
                return null;
            if (id.StartsWith("AmazonGames/", StringComparison.OrdinalIgnoreCase))
                return "Amazon Games";
            foreach (var x in Publishers)
            {
                if (publisher != null && publisher.StartsWith(x[0], StringComparison.OrdinalIgnoreCase))
                    return x[1];
            }

            return null;
        }

        private static bool IsLauncher(string name) => Array.Exists(Launchers, x => x.Equals(name, StringComparison.OrdinalIgnoreCase));

        private static void FindUbisoft(List<InstalledGame> r)
        {
            ForEachKey(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Ubisoft\Launcher\Installs",
                (id, key) => Add(r, "Ubisoft", null, key.GetValue("InstallDir") as string));
        }

        private static void FindRockstar(List<InstalledGame> r)
        {
            ForEachKey(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Rockstar Games", (name, key) =>
            {
                if (!IsLauncher(name))
                    Add(r, "Rockstar Games", name, key.GetValue("InstallFolder") as string);
            });
        }

        /// <summary>Windows keeps a list of the games that already ran, for the Game Bar.</summary>
        private static void FindRememberedByWindows(List<InstalledGame> r)
        {
            ForEachKey(RegistryHive.CurrentUser, RegistryView.Default, @"System\GameConfigStore\Children", (id, key) =>
            {
                string path = key.GetValue("MatchedExeFullPath") as string;
                if (string.IsNullOrEmpty(path))
                    return;
                path = CleanPath(path);
                string file = path.Substring(path.LastIndexOf('\\') + 1);
                if (!IsUsable(path) || Engine.IsNeverGame(file) || r.Exists(x => IsSameOrInside(path, x.Location)) || !File.Exists(path))
                    return;
                var info = FileVersionInfo.GetVersionInfo(path);
                string name = CleanName(info.ProductName);
                if (name == "")
                    name = CleanName(info.FileDescription);
                r.Add(new InstalledGame { Store = InstalledGame.FromWindows, Name = name == "" ? file : name, Location = path });
            });
        }

        private static void ForEachKey(RegistryHive hive, RegistryView view, string path, Action<string, RegistryKey> action)
        {
            using (var root = RegistryKey.OpenBaseKey(hive, view))
            using (var parent = root.OpenSubKey(path))
            {
                if (parent == null)
                    return;
                foreach (string name in parent.GetSubKeyNames())
                {
                    // One bad entry does not hide the others.
                    Suppressed.Try(() =>
                    {
                        using (var key = parent.OpenSubKey(name))
                        {
                            if (key != null)
                                action(name, key);
                        }
                    });
                }
            }
        }

        /// <summary>
        /// Folder where the Xbox app installs games on a disk, from its file .GamingRoot: the letters RGBX, a count and the folder in UTF-16.
        /// </summary>
        internal static string ReadGamingRoot(byte[] content)
        {
            const int Header = 8;
            if (content.Length <= Header || Encoding.ASCII.GetString(content, 0, 4) != "RGBX")
                return null;
            string text = Encoding.Unicode.GetString(content, Header, (content.Length - Header) / 2 * 2);
            int end = text.IndexOf('\0');
            return CleanPath(end < 0 ? text : text.Substring(0, end));
        }
    }
}
