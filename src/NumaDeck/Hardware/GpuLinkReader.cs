using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Asks the card's own driver how many PCIe lanes it is using, through the libraries that AMD and NVIDIA install.
    /// </summary>
    internal static class GpuLinkReader
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate IntPtr AdlAllocCallback(int n);
        [DllImport("atiadlxx", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ADL2_Main_Control_Create(AdlAllocCallback r, int connected, out IntPtr c);
        [DllImport("atiadlxx", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr c, out int n);
        [DllImport("atiadlxx", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr c, IntPtr b, int size);
        [DllImport("atiadlxx", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int ADL2_New_QueryPMLogData_Get(IntPtr c, int gpu, IntPtr b);
        [DllImport("nvml", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int nvmlInit_v2();
        [DllImport("nvml", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int nvmlDeviceGetHandleByPciBusId_v2(string id, out IntPtr d);
        [DllImport("nvml", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr d, out uint v);
        [DllImport("nvml", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int nvmlDeviceGetCurrPcieLinkGeneration(IntPtr d, out uint v);
        private static readonly AdlAllocCallback allocator = n => Marshal.AllocCoTaskMem(n);
        private static IntPtr adlContext;
        private static readonly Dictionary<int, int> amdAdapterByBus = new Dictionary<int, int>();
        private static int amdState, nvidiaState;
        public static string LastStatus = "";
        private const int AdapterInfoSize = 1572; // Size of AdapterInfo on Windows.

        private static void OpenAdl()
        {
            amdState = -1;
            int e = ADL2_Main_Control_Create(allocator, 1, out adlContext);
            if (e != 0 && e != 1)
            {
                LastStatus = T("AMD: open {0}", e);
                return;
            }

            int n;
            if (ADL2_Adapter_NumberOfAdapters_Get(adlContext, out n) != 0 || n <= 0 || n > 250)
            {
                LastStatus = T("AMD: no cards");
                return;
            }

            IntPtr b = Marshal.AllocHGlobal(n * AdapterInfoSize);
            try
            {
                for (int i = 0; i < n * AdapterInfoSize; i += 4)
                    Marshal.WriteInt32(b, i, 0);
                for (int i = 0; i < n; i++)
                    Marshal.WriteInt32(b, i * AdapterInfoSize, AdapterInfoSize);
                e = ADL2_Adapter_AdapterInfo_Get(adlContext, b, n * AdapterInfoSize);
                if (e != 0)
                {
                    LastStatus = T("AMD: list {0}", e);
                    return;
                }

                for (int i = 0; i < n; i++)
                {
                    int o = i * AdapterInfoSize, bus = Marshal.ReadInt32(b, o + 264);
                    if (!amdAdapterByBus.ContainsKey(bus))
                        amdAdapterByBus[bus] = Marshal.ReadInt32(b, o + 4);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(b);
            }

            amdState = 1;
        }

        // AMD's speed sensor tends to read below the real value, so only its lane count is used.
        public static bool Read(GpuDevice g, out int lanes, out int generation)
        {
            lanes = generation = -1;
            bool isAmd = g.Id.IndexOf("VEN_1002", StringComparison.OrdinalIgnoreCase) >= 0,
                isNvidia = g.Id.IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) >= 0;
            try
            {
                if (isAmd && amdState >= 0)
                {
                    if (amdState == 0)
                        OpenAdl();
                    int i;
                    if (amdState != 1 || !amdAdapterByBus.TryGetValue(g.Bus, out i))
                    {
                        if (amdState == 1)
                            LastStatus = T("AMD: bus {0} is not in the list", g.Bus);
                        return false;
                    }

                    const int bufferSize = 4 + 256 * 8;
                    IntPtr b = Marshal.AllocHGlobal(bufferSize);
                    try
                    {
                        for (int k = 0; k < bufferSize; k += 4)
                            Marshal.WriteInt32(b, k, 0);
                        Marshal.WriteInt32(b, bufferSize);
                        int e = ADL2_New_QueryPMLogData_Get(adlContext, i, b);
                        if (e != 0)
                        {
                            LastStatus = T("AMD: sensors {0}", e);
                            return false;
                        }

                        int ok1 = Marshal.ReadInt32(b, 4 + 40 * 8), v = Marshal.ReadInt32(b, 8 + 40 * 8),
                            ok2 = Marshal.ReadInt32(b, 4 + 41 * 8), l = Marshal.ReadInt32(b, 8 + 41 * 8);
                        LastStatus = T("AMD: speed {0}, lanes {1}", ok1 != 0 ? v.ToString() : T("not available"),
                            ok2 != 0 ? l.ToString() : T("not available"));
                        if (ok2 != 0 && l > 0 && l <= 32)
                            lanes = l;
                        return lanes > 0;
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(b);
                    }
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
                if (isAmd)
                    amdState = -1;
                else
                    nvidiaState = -1;
                LastStatus = (isAmd ? "AMD: " : "NVIDIA: ") + e.GetType().Name;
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
