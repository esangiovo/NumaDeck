using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace NumaDeck
{
    /// <summary>
    /// Opens folders, files and Windows settings.
    /// </summary>
    internal static class WindowsShell
    {
        /// <summary>Opens a folder, or the folder of a file with the file selected. False if it no longer exists.</summary>
        public static bool Show(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;
            if (Directory.Exists(path))
                return OpenInExplorer("\"" + path + "\"");
            if (File.Exists(path))
                return OpenInExplorer("/select,\"" + path + "\"");
            // Locked system files do not always answer, but their folder does.
            string folder = Path.GetDirectoryName(path);
            return Directory.Exists(folder) && OpenInExplorer("\"" + folder + "\"");
        }

        /// <summary>Opens a "shell:" address. Through Explorer, so it does not open as administrator.</summary>
        public static bool OpenInExplorer(string arguments) => Run("explorer.exe", arguments);

        /// <summary>Opens a program, a web page or an "ms-settings:" address.</summary>
        public static bool Run(string target, string arguments = "")
        {
            try
            {
                using (Process.Start(new ProcessStartInfo(target, arguments) { UseShellExecute = true }))
                    return true;
            }
            catch (Exception e) when (e is Win32Exception || e is IOException || e is InvalidOperationException)
            {
                Suppressed.Note(e);
                return false;
            }
        }
    }
}
