using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// The entry the installer leaves in the Windows list of apps. The portable program has none.
    /// </summary>
    internal static class Installation
    {
        /// <summary>AppId of installer/NumaDeck.iss, with the suffix Inno Setup adds.</summary>
        private const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8C0B7C2E-5D0B-4F0A-9D7E-6A3B1E5F2C41}_is1";

        /// <summary>False for the portable program.</summary>
        public static bool IsInstalled(string programPath)
        {
            using (var key = Open(programPath, false))
                return key != null;
        }

        /// <summary>After an automatic update, Windows must show the new version in the list of apps.</summary>
        public static void SetVersion(string programPath, Version version)
        {
            using (var key = Open(programPath, true))
            {
                if (key == null)
                    return;
                key.SetValue("DisplayVersion", version.ToString());
                key.SetValue("DisplayName", AppInfo.Name);
            }
        }

        /// <summary>The entry of this copy of the program, or null.</summary>
        private static RegistryKey Open(string programPath, bool canWrite)
        {
            try
            {
                var key = Registry.LocalMachine.OpenSubKey(Key, canWrite);
                if (key == null || IsSameFolder(key.GetValue("InstallLocation") as string, Path.GetDirectoryName(programPath)))
                    return key;
                key.Dispose();
            }
            catch (Exception e) when (e is SecurityException || e is UnauthorizedAccessException || e is IOException)
            {
                // Only the text in the list of apps stays old.
                Suppressed.Note(e);
            }

            return null;
        }

        internal static bool IsSameFolder(string a, string b)
            => a != null && b != null && a.TrimEnd('\\').Equals(b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }
}
