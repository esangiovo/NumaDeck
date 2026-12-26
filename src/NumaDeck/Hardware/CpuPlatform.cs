using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// PCI Express of the processor itself. Windows does not report it, so it comes from the family and model; what is not certain
    /// stays at 0 and is not shown.
    /// </summary>
    internal class CpuPlatform
    {
        public int Lanes, PcieGeneration;

        public static CpuPlatform Find(string vendor, int family, int model, string name)
        {
            name = name ?? "";
            var platform = vendor == "Intel" && family == 6 ? FindIntel(model, name) : vendor == "AMD" ? FindAmd(family, model, name) : null;
            return platform ?? new CpuPlatform { PcieGeneration = GpuLinkReader.CpuPcieGeneration(name) };
        }

        private static CpuPlatform Of(int lanes, int generation) => new CpuPlatform { Lanes = lanes, PcieGeneration = generation };

        private static CpuPlatform FindIntel(int model, string name)
        {
            switch (model)
            {
                case 45: // Sandy Bridge, Ivy Bridge, Haswell and Broadwell for servers and enthusiasts.
                case 62:
                case 63:
                case 79:
                    return Of(name.Contains("E7-") ? 32 : Regex.IsMatch(name, @"E5-\d4\d\d") ? 24
                        : Regex.IsMatch(name, @"i7-(5820|6800)") ? 28 : 40, 3);
                case 85: // Skylake, Cascade Lake and Cooper Lake; the number of lanes varies in the versions for desktops.
                    return Of(Regex.IsMatch(name, "Gold|Silver|Bronze|Platinum") ? 48 : 0, 3);
                case 106: // Ice Lake
                    return Of(64, 4);
                case 143: // Sapphire Rapids and Emerald Rapids
                case 207:
                    return Of(Regex.IsMatch(name, "Gold|Silver|Bronze|Platinum") ? 80 : 0, 5);
                default:
                    return null;
            }
        }

        private static CpuPlatform FindAmd(int family, int model, string name)
        {
            if (!name.Contains("EPYC"))
                return null;
            int generation = family == 23 ? (model < 48 ? 3 : 4) : family == 25 ? (model < 16 ? 4 : 5) : family == 26 ? 5 : 0;
            return Of(0, generation); // The lanes depend on the board: part of them links the two processors.
        }
    }
}
