using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// The board and its BIOS, as Windows copied them from the BIOS at startup.
    /// </summary>
    internal class Motherboard
    {
        private const string Key = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS";

        public string Maker, Model, Revision, BiosMaker, BiosVersion, BiosDate;

        public static Motherboard Read() => new Motherboard
        {
            Maker = Read("BaseBoardManufacturer"),
            Model = Read("BaseBoardProduct"),
            Revision = Read("BaseBoardVersion"),
            BiosMaker = Read("BIOSVendor"),
            BiosVersion = Read("BIOSVersion"),
            BiosDate = Read("BIOSReleaseDate")
        };

        /// <summary>Everything in one line, for the report.</summary>
        public string ToReport()
            => string.Join(" | ", Maker ?? "?", Model ?? "?", Revision ?? "?", BiosMaker ?? "?", BiosVersion ?? "?", BiosDate ?? "?");

        /// <summary>
        /// Windows does not name the chipset, but the names of its devices do, such as
        /// "Intel(R) C610 series/X99 chipset LPC Controller - 8D44" or "Intel(R) LPC Controller/eSPI Controller (Z790) - 7A04".
        /// </summary>
        internal static string FindChipset(List<string> deviceNames)
        {
            foreach (var pattern in new[] { @"^Intel\(R\) (.+?) (?:Family )?chipset\b", @"^Intel\(R\) .*LPC.*\(([A-Z]+\d+\w*)\)" })
            {
                foreach (var name in deviceNames)
                {
                    var match = Regex.Match(name ?? "", pattern, RegexOptions.IgnoreCase);
                    if (match.Success)
                        return "Intel " + match.Groups[1].Value;
                }
            }

            return null;
        }

        private static string Read(string name)
        {
            try
            {
                var value = Registry.GetValue(Key, name, null) as string;
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
            catch (System.Exception e) when (e is SecurityException || e is IOException)
            {
                Suppressed.Note(e);
                return null;
            }
        }
    }
}
