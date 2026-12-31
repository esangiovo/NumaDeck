using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Finds and installs the PawnIO driver, always the same version of the official installer. The installer of NumaDeck carries the same
    /// file: build/installer.ps1 reads the two constants from here.
    /// </summary>
    internal static class PawnIoDriver
    {
        public const string Url = "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe";
        public const string Sha256 = "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032";
        public const string Home = "https://pawnio.eu";

        private const int MaxSize = 20 * 1024 * 1024, DownloadMs = 60000, InstallMs = 120000;

        public static bool IsInstalled
        {
            get
            {
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO"))
                    {
                        if (key != null)
                            return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Returns null if it worked, or what went wrong. Takes a few seconds.</summary>
        public static string Install()
        {
            if (IsInstalled)
                return null;
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PawnIO_setup.exe");
            try
            {
                var content = Updater.Download(Url, DownloadMs, MaxSize, null);
                if (Updater.Hash(content) != Sha256)
                    return T("the file that came is not the expected one");
                File.WriteAllBytes(path, content);
                // Kept open so that nobody can change it between the check and the start.
                using (var guard = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var written = new byte[guard.Length];
                    int read = 0, count;
                    while (read < written.Length && (count = guard.Read(written, read, written.Length - read)) > 0)
                        read += count;
                    if (Updater.Hash(written) != Sha256)
                        return T("the file that came is not the expected one");
                    using (var p = Process.Start(new ProcessStartInfo(path, "-install -silent") { UseShellExecute = false }))
                    {
                        if (!p.WaitForExit(InstallMs))
                            return T("the installation did not finish");
                        return IsInstalled ? null : T("the installation ended with code {0}", p.ExitCode);
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is System.Net.WebException || e is UnauthorizedAccessException || e is Win32Exception)
            {
                return e.Message;
            }
            finally
            {
                Delete(path);
            }
        }

        private static void Delete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Suppressed.Note(e);
            }
        }
    }
}
