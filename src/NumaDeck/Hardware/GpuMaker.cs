using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// Who made the chip and the board of a graphics card, from the codes the card reports.
    /// </summary>
    internal static class GpuMaker
    {
        private static readonly string ProgramFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        /// <summary>
        /// Programs the drivers install. NumaDeck shows their icon, which has the logo of the maker, instead of carrying copies of logos.
        /// </summary>
        private static readonly KeyValuePair<string, string>[] DriverPrograms =
        {
            new KeyValuePair<string, string>("AMD", @"AMD\CNext\CNext\RadeonSoftware.exe"),
            new KeyValuePair<string, string>("NVIDIA", @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe"),
            new KeyValuePair<string, string>("NVIDIA", @"NVIDIA Corporation\NVIDIA GeForce Experience\NVIDIA GeForce Experience.exe"),
            new KeyValuePair<string, string>("NVIDIA", @"NVIDIA Corporation\Control Panel Client\nvcplui.exe"),
            new KeyValuePair<string, string>("Intel", @"Intel\Intel Graphics Software\IntelGraphicsSoftware.exe"),
            new KeyValuePair<string, string>("Intel", @"Intel\Intel Arc Control\ArcControl.exe")
        };

        // Codes given by the PCI-SIG to each company.
        private static readonly Dictionary<string, string> Companies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "1002", "AMD" },
            { "10DE", "NVIDIA" },
            { "8086", "Intel" },
            { "1043", "ASUS" },
            { "1458", "Gigabyte" },
            { "1462", "MSI" },
            { "1DA2", "Sapphire" },
            { "174B", "Sapphire" },
            { "1EAE", "XFX" },
            { "1682", "XFX" },
            { "148C", "PowerColor" },
            { "1849", "ASRock" },
            { "3842", "EVGA" },
            { "19DA", "Zotac" },
            { "1569", "Palit" },
            { "10B0", "Gainward" },
            { "196E", "PNY" },
            { "1B4C", "Galax" },
            { "7377", "Colorful" },
            { "1028", "Dell" },
            { "103C", "HP" },
            { "17AA", "Lenovo" },
            { "1787", "HIS" },
            { "196D", "Club 3D" },
            { "1ACC", "Point of View" },
            { "1025", "Acer" },
            { "1B0A", "Pegatron" }
        };

        /// <summary>AMD, NVIDIA or Intel; null for others.</summary>
        public static string OfChip(string deviceId) => Find(deviceId, @"VEN_(\w{4})");

        /// <summary>Such as XFX or ASUS; null if unknown.</summary>
        public static string OfBoard(string deviceId) => Find(deviceId, @"SUBSYS_\w{4}(\w{4})");

        private static readonly Dictionary<string, string> found = new Dictionary<string, string>();

        /// <summary>The program that came with the driver of this maker, or null if it is not installed.</summary>
        public static string FindDriverProgram(string maker)
        {
            if (maker == null)
                return null;
            string path;
            // Asked on every repaint of the map.
            if (!found.TryGetValue(maker, out path))
                found[maker] = path = SearchDriverProgram(maker);
            return path;
        }

        private static string SearchDriverProgram(string maker)
        {
            foreach (var x in DriverPrograms)
            {
                string path = Path.Combine(ProgramFiles, x.Value);
                if (x.Key == maker && File.Exists(path))
                    return path;
            }

            return null;
        }

        private static string Find(string deviceId, string pattern)
        {
            var match = Regex.Match(deviceId ?? "", pattern, RegexOptions.IgnoreCase);
            string name;
            return match.Success && Companies.TryGetValue(match.Groups[1].Value, out name) ? name : null;
        }
    }
}
