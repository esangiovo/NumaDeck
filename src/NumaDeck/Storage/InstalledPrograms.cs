using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// Reads the installed programs from the same registry keys the Control Panel uses.
    /// </summary>
    internal static class InstalledPrograms
    {
        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        private const string UninstallKey32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

        public static List<InstalledProgram> Load()
        {
            var all = new List<InstalledProgram>();
            Read(Registry.LocalMachine, UninstallKey, all);
            Read(Registry.LocalMachine, UninstallKey32, all);
            Read(Registry.CurrentUser, UninstallKey, all);
            return RemoveDuplicates(all);
        }

        /// <summary>The same program may be in two keys: the entry with more information stays.</summary>
        internal static List<InstalledProgram> RemoveDuplicates(List<InstalledProgram> all)
        {
            var best = new Dictionary<string, InstalledProgram>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in all)
            {
                string key = p.Name + "|" + p.Version;
                InstalledProgram other;
                if (!best.TryGetValue(key, out other) || IsBetter(p, other))
                    best[key] = p;
            }

            return new List<InstalledProgram>(best.Values);
        }

        private static bool IsBetter(InstalledProgram a, InstalledProgram b)
            => (a.Location != null) != (b.Location != null) ? a.Location != null : a.Size > b.Size;

        private static void Read(RegistryKey hive, string path, List<InstalledProgram> all)
        {
            using (var root = hive.OpenSubKey(path))
            {
                if (root == null)
                    return;
                foreach (var name in root.GetSubKeyNames())
                {
                    try
                    {
                        using (var key = root.OpenSubKey(name))
                        {
                            var program = key == null ? null : Read(key);
                            if (program != null)
                                all.Add(program);
                        }
                    }
                    catch (Exception e) when (e is SecurityException || e is UnauthorizedAccessException || e is IOException)
                    {
                        Suppressed.Note(e);
                    }
                }
            }
        }

        private static InstalledProgram Read(RegistryKey key)
        {
            string name = Text(key, "DisplayName");
            string release = Text(key, "ReleaseType");
            // Internal components and updates are not in the Windows list either.
            if (name == null || Equals(key.GetValue("SystemComponent"), 1) || Text(key, "ParentKeyName") != null
                || release != null && release.Contains("Update"))
                return null;
            var kilobytes = key.GetValue("EstimatedSize") as int?;
            DateTime date;
            return new InstalledProgram
            {
                Name = name,
                Publisher = Text(key, "Publisher"),
                Version = Text(key, "DisplayVersion"),
                Location = ExistingFolder(Text(key, "InstallLocation")),
                UninstallCommand = Text(key, "UninstallString"),
                Size = (uint)(kilobytes ?? 0) * 1024L,
                InstalledOn = DateTime.TryParseExact(Text(key, "InstallDate"), "yyyyMMdd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out date) ? date : (DateTime?)null
            };
        }

        private static string Text(RegistryKey key, string name)
        {
            var text = key.GetValue(name) as string;
            return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        }

        private static string ExistingFolder(string path)
        {
            if (path == null)
                return null;
            path = path.Trim('"').TrimEnd('\\');
            return path.Length > 2 && path.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Directory.Exists(path) ? path : null;
        }

        /// <summary>
        /// False for the root of a drive and for shared folders: measuring them would count other programs too.
        /// </summary>
        public static bool CanMeasure(string folder)
        {
            if (folder == null)
                return false;
            folder = folder.TrimEnd('\\');
            if (string.Equals(Path.GetPathRoot(folder + "\\").TrimEnd('\\'), folder, StringComparison.OrdinalIgnoreCase))
                return false;
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (windows != "" && (folder + "\\").StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase))
                return false;
            foreach (var shared in new[]
            {
                Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.CommonProgramFiles,
                Environment.SpecialFolder.CommonProgramFilesX86,
                Environment.SpecialFolder.CommonApplicationData,
                Environment.SpecialFolder.UserProfile,
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolder.ApplicationData
            })
            {
                if (string.Equals(Environment.GetFolderPath(shared).TrimEnd('\\'), folder, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }
    }
}
