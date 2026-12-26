using System;

namespace NumaDeck
{
    /// <summary>
    /// A program from the Windows list of installed apps.
    /// </summary>
    internal class InstalledProgram
    {
        public string Name, Publisher, Version, Location, UninstallCommand;
        public DateTime? InstalledOn;

        /// <summary>Size in bytes: what the installer declared or, once measured, what is on the disk.</summary>
        public long Size;

        public bool IsMeasured;

        public bool Matches(string search)
            => Name.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0
                || Publisher != null && Publisher.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;

        /// <summary>Splits "C:\Program Files\X\unins000.exe" /S into the program and its arguments.</summary>
        internal static string[] SplitCommand(string command)
        {
            command = command.Trim();
            if (command.StartsWith("\""))
            {
                int end = command.IndexOf('"', 1);
                if (end > 0)
                    return new[] { command.Substring(1, end - 1), command.Substring(end + 1).Trim() };
            }

            // Without quotes, paths with spaces are common: look for the end of the .exe first.
            int cut = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            cut = cut > 0 ? cut + 4 : command.IndexOf(' ');
            return cut > 0
                ? new[] { command.Substring(0, cut), command.Substring(cut).Trim() }
                : new[] { command, "" };
        }
    }
}
