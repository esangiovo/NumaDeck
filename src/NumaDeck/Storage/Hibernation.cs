using System;
using System.ComponentModel;
using System.Diagnostics;

namespace NumaDeck
{
    /// <summary>
    /// Turns hibernation off, down or back on through powercfg, the Windows tool for it.
    /// </summary>
    internal static class Hibernation
    {
        private const int TimeoutMs = 30000;

        /// <summary>Deletes hiberfil.sys. Hibernate and Fast Startup stop working.</summary>
        public static readonly string[] Off = { "/hibernate off" };

        /// <summary>Keeps only what Fast Startup needs. Hibernate leaves the menu.</summary>
        public static readonly string[] Reduced = { "/hibernate on", "/hibernate /type reduced" };

        /// <summary>The Windows default.</summary>
        public static readonly string[] Full = { "/hibernate on", "/hibernate /type full" };

        /// <summary>Returns null if it worked, or what Windows answered.</summary>
        public static string Apply(string[] commands)
        {
            foreach (var command in commands)
            {
                string error = Run(command);
                if (error != null)
                    return error;
            }

            return null;
        }

        private static string Run(string arguments)
        {
            var start = new ProcessStartInfo("powercfg.exe", arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            try
            {
                using (var p = Process.Start(start))
                {
                    string error = p.StandardError.ReadToEnd().Trim();
                    if (!p.WaitForExit(TimeoutMs))
                        return "powercfg: timeout";
                    return p.ExitCode == 0 ? null : error == "" ? "powercfg: " + p.ExitCode : error;
                }
            }
            catch (Exception e) when (e is Win32Exception || e is InvalidOperationException)
            {
                return e.Message;
            }
        }
    }
}
