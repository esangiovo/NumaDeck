using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// A graphics card and the CPU it is attached to.
    /// </summary>
    internal class GpuDevice
    {
        public string Name, Id, CpuSource, DriverVersion, DriverDate;
        public int Bus = -1, Node = -1, Cpu = -1;
        public ulong Memory;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public int Size;
            public Guid Class;
            public uint Inst;
            public IntPtr Res;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DEVPROPKEY
        {
            public Guid Fmt;
            public uint Pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GROUP_AFFINITY
        {
            public ulong Mask;
            public ushort Group, R1, R2, R3;
        }

        [DllImport("setupapi", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetClassDevsW")]
        private static extern IntPtr GetClassDevs(ref Guid g, string e, IntPtr w, uint flags);
        [DllImport("setupapi")]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr h, uint i, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi")]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
        [DllImport("setupapi", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDeviceInstanceIdW")]
        private static extern bool GetInstanceId(IntPtr h, ref SP_DEVINFO_DATA d, StringBuilder sb, uint n, out uint need);
        [DllImport("setupapi", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDevicePropertyW")]
        private static extern bool GetProp(IntPtr h, ref SP_DEVINFO_DATA d, ref DEVPROPKEY k, out uint type, byte[] buf, uint n,
            out uint need, uint flags);
        [DllImport("kernel32")]
        private static extern bool GetNumaHighestNodeNumber(out uint n);
        [DllImport("kernel32")]
        private static extern bool GetNumaNodeProcessorMaskEx(ushort node, out GROUP_AFFINITY g);

        // Identifier Windows uses: vendor&device&board, without leading zeros.
        public string AdapterKey
        {
            get
            {
                var x = Regex.Match(Id, "VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})&SUBSYS_([0-9A-F]{8})", RegexOptions.IgnoreCase);
                if (!x.Success)
                    return null;
                string subtitle = x.Groups[3].Value.ToUpperInvariant().TrimStart('0');
                return x.Groups[1].Value.ToUpperInvariant() + "&" + x.Groups[2].Value.ToUpperInvariant() + "&"
                    + (subtitle == "" ? "0" : subtitle);
            }
        }

        private static readonly Guid DeviceKeys = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
            Numa = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2");

        private static byte[] Read(IntPtr h, ref SP_DEVINFO_DATA d, Guid g, uint pid)
        {
            var k = new DEVPROPKEY
            {
                Fmt = g,
                Pid = pid
            };
            uint t, n;
            var b = new byte[2048];
            if (!GetProp(h, ref d, ref k, out t, b, 2048, out n, 0) || n == 0 || n > 2048)
                return null;
            Array.Resize(ref b, (int)n);
            return b;
        }

        private static string ReadString(byte[] b) => b == null ? null : Encoding.Unicode.GetString(b).TrimEnd('\0');

        private static int ReadNumber(byte[] b) => b == null || b.Length < 4 ? -1 : BitConverter.ToInt32(b, 0);

        /// <summary>Windows stores it as month-day-year; shown in the format of the user.</summary>
        internal static string FormatDriverDate(string text)
        {
            DateTime date;
            return DateTime.TryParseExact(text, "M-d-yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                ? date.ToShortDateString() : null;
        }

        public static List<GpuDevice> FindAll(CpuTopology t)
        {
            var l = new List<GpuDevice>();
            try
            {
                var className = new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
                IntPtr h = GetClassDevs(ref className, null, IntPtr.Zero, 2);
                if (h == new IntPtr(-1))
                    return l;
                var d = new SP_DEVINFO_DATA();
                d.Size = Marshal.SizeOf(d);
                for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    var id = new StringBuilder(400);
                    uint n;
                    if (!GetInstanceId(h, ref d, id, 400, out n) || !id.ToString().StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase))
                        continue;
                    var g = new GpuDevice
                    {
                        Id = id.ToString(),
                        Name = ReadString(Read(h, ref d, DeviceKeys, 14)) ?? ReadString(Read(h, ref d, DeviceKeys, 2)) ?? T("Graphics card")
                    };
                    g.Bus = ReadNumber(Read(h, ref d, DeviceKeys, 23));
                    g.Node = ReadNumber(Read(h, ref d, Numa, 3));
                    try
                    {
                        string driverKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Class\"
                            + ReadString(Read(h, ref d, DeviceKeys, 11));
                        object v = Registry.GetValue(driverKey, "HardwareInformation.qwMemorySize", null);
                        g.DriverVersion = Registry.GetValue(driverKey, "DriverVersion", null) as string;
                        g.DriverDate = FormatDriverDate(Registry.GetValue(driverKey, "DriverDate", null) as string);
                        if (v is long)
                            g.Memory = (ulong)(long)v;
                    }
                    catch (Exception ignored)
                    {
                        Suppressed.Note(ignored);
                    }

                    l.Add(g);
                }

                SetupDiDestroyDeviceInfoList(h);
                uint largest;
                if (!GetNumaHighestNodeNumber(out largest))
                    largest = 0;
                int secondCpu = 0;
                foreach (var g in l)
                {
                    GROUP_AFFINITY m;
                    ulong mask = 0;
                    if (largest > 0 && g.Node >= 0 && g.Node <= largest && GetNumaNodeProcessorMaskEx((ushort)g.Node, out m)
                        && m.Group == 0)
                        mask = m.Mask;
                    if (mask == 0 && secondCpu == 0 && t.SocketMasks.Count == 2)
                        secondCpu = PciRoots.ReadStartOfSecondCpu();
                    g.ResolveCpus(t, mask, secondCpu);
                }

                l.Sort((a, b) => b.Memory.CompareTo(a.Memory));
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            return l;
        }

        /// <param name="maskOfNode">Cores of the NUMA node Windows reports for the card, or 0.</param>
        /// <param name="secondCpuStart">Without the node: first PCI bus of the second processor.</param>
        public void ResolveCpus(CpuTopology t, ulong maskOfNode, int secondCpuStart)
        {
            Cpu = -1;
            CpuSource = T("Windows does not report which CPU it is on");
            if (t.SocketMasks.Count != 2)
                return;
            if (maskOfNode != 0)
            {
                Cpu = (t.SocketMasks[1] & maskOfNode) != 0 ? 1 : 0;
                CpuSource = T("reported by Windows");
                return;
            }

            if (Bus >= 0)
            {
                Cpu = Bus >= secondCpuStart ? 1 : 0;
                CpuSource = T("estimated from PCI bus {0}", Bus);
            }
        }
    }
}
