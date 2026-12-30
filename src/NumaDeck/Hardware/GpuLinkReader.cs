using System;
using System.Runtime.InteropServices;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Asks the card's own driver how many PCIe lanes it is using, through the libraries that AMD and NVIDIA install.
    /// </summary>
    internal static class GpuLinkReader
    {
        [DllImport("nvml", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int nvmlInit_v2();
        [DllImport("nvml", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int nvmlDeviceGetHandleByPciBusId_v2(string id, out IntPtr d);
        [DllImport("nvml", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr d, out uint v);
        [DllImport("nvml", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int nvmlDeviceGetCurrPcieLinkGeneration(IntPtr d, out uint v);
        private static int nvidiaState;
        public static string LastStatus = "";

        // AMD's speed sensor tends to read below the real value, so only its lane count is used.
        public static bool Read(GpuDevice g, out int lanes, out int generation)
        {
            lanes = generation = -1;
            bool isAmd = g.Id.IndexOf("VEN_1002", StringComparison.OrdinalIgnoreCase) >= 0,
                isNvidia = g.Id.IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) >= 0;
            try
            {
                if (isAmd)
                {
                    var sensors = AmdSensors.Read(g.Bus);
                    if (sensors == null)
                    {
                        LastStatus = AmdSensors.Status;
                        return false;
                    }

                    int speed = AmdSensors.ValueOf(sensors, AmdSensors.LinkSpeed), width = AmdSensors.ValueOf(sensors, AmdSensors.LinkLanes);
                    LastStatus = T("AMD: speed {0}, lanes {1}", speed > 0 ? speed.ToString() : T("not available"),
                        width > 0 ? width.ToString() : T("not available"));
                    if (width > 0 && width <= 32)
                        lanes = width;
                    return lanes > 0;
                }

                if (isNvidia && nvidiaState >= 0)
                {
                    if (nvidiaState == 0)
                        nvidiaState = nvmlInit_v2() == 0 ? 1 : -1;
                    if (nvidiaState != 1)
                    {
                        LastStatus = T("NVIDIA: did not open");
                        return false;
                    }

                    IntPtr d;
                    uint w, v;
                    if (nvmlDeviceGetHandleByPciBusId_v2("00000000:" + g.Bus.ToString("X2") + ":00.0", out d) != 0)
                    {
                        LastStatus = T("NVIDIA: card not found");
                        return false;
                    }

                    if (nvmlDeviceGetCurrPcieLinkWidth(d, out w) == 0 && w > 0 && w <= 32)
                        lanes = (int)w;
                    if (nvmlDeviceGetCurrPcieLinkGeneration(d, out v) == 0 && v > 0 && v < 9)
                        generation = (int)v;
                    LastStatus = T("NVIDIA: generation {0}, lanes {1}", generation, lanes);
                    return lanes > 0;
                }
            }
            catch (Exception e)
            {
                nvidiaState = -1;
                LastStatus = "NVIDIA: " + e.GetType().Name;
            }

            return false;
        }

        // Highest PCI Express generation each processor family supports. 0: unknown.
        public static int CpuPcieGeneration(string n)
        {
            var o = System.Text.RegularExpressions.RegexOptions.IgnoreCase;
            Func<string, System.Text.RegularExpressions.Match> m = p => System.Text.RegularExpressions.Regex.Match(n ?? "", p, o);
            if (m("E5-[1246]\\d{3}").Success)
                return 3;
            var x = m("E3-12\\d\\d( v(\\d))?");
            if (x.Success)
                return x.Groups[2].Success ? 3 : 2;
            x = m("Core i\\d-(\\d{4,5})|\\bi[3579]-(\\d{4,5})");
            if (x.Success)
            {
                string s = x.Groups[1].Success ? x.Groups[1].Value : x.Groups[2].Value;
                int g = int.Parse(s.Length == 5 ? s.Substring(0, 2) : s.Substring(0, 1));
                return g <= 2 ? 2 : g <= 10 ? 3 : g == 11 ? 4 : 5;
            }

            if (m("Core Ultra").Success)
                return 5;
            x = m("Ryzen \\d (\\d)\\d{3}(\\w*)");
            if (x.Success)
            {
                int g = int.Parse(x.Groups[1].Value);
                bool apu = x.Groups[2].Value.ToUpperInvariant().StartsWith("G");
                return g <= 2 ? 3 : g <= 5 ? (apu ? 3 : 4) : g == 8 ? 4 : g == 7 || g == 9 ? (apu ? 4 : 5) : 0;
            }

            return 0;
        }
    }
}
