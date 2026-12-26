using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Data of each CPU, read from Windows itself.
    /// </summary>
    internal class ProcessorInfo
    {
        [DllImport("kernel32")]
        private static extern bool IsProcessorFeaturePresent(uint f);
        public string Name, Vendor, Codename, Process, Signature, Microcode, Instructions;
        public double BaseGhz;
        public bool IsVirtualizationEnabled;
        public string L1, L2, L3;
        private static readonly string[] KnownFamilies =
        {
            "6 42 Sandy Bridge|32 nm",
            "6 45 Sandy Bridge-E/EP|32 nm",
            "6 58 Ivy Bridge|22 nm",
            "6 62 Ivy Bridge-E/EP|22 nm",
            "6 60 Haswell|22 nm",
            "6 69 Haswell|22 nm",
            "6 70 Haswell|22 nm",
            "6 63 Haswell-E/EP|22 nm",
            "6 61 Broadwell|14 nm",
            "6 71 Broadwell|14 nm",
            "6 79 Broadwell-E/EP|14 nm",
            "6 78 Skylake|14 nm",
            "6 94 Skylake|14 nm",
            "6 85 Skylake-X/SP or Cascade Lake|14 nm",
            "6 142 Kaby Lake or newer|14 nm",
            "6 158 Kaby Lake or Coffee Lake|14 nm",
            "6 165 Comet Lake|14 nm",
            "6 167 Rocket Lake|14 nm",
            "6 126 Ice Lake|10 nm",
            "6 140 Tiger Lake|10 nm",
            "6 151 Alder Lake|Intel 7",
            "6 154 Alder Lake|Intel 7",
            "6 183 Raptor Lake|Intel 7",
            "6 186 Raptor Lake|Intel 7",
            "6 191 Raptor Lake|Intel 7",
            "6 198 Arrow Lake|",
            "23 1 Zen|14 nm",
            "23 8 Zen+|12 nm",
            "23 17 Zen|14 nm",
            "23 24 Zen+|12 nm",
            "23 49 Zen 2|7 nm",
            "23 96 Zen 2|7 nm",
            "23 113 Zen 2|7 nm",
            "25 1 Zen 3|7 nm",
            "25 33 Zen 3|7 nm",
            "25 80 Zen 3|7 nm",
            "25 68 Zen 3+|6 nm",
            "25 17 Zen 4|5 nm",
            "25 97 Zen 4|5 nm",
            "25 116 Zen 4|4 nm",
            "26 68 Zen 5|4 nm"
        };

        public static ProcessorInfo Read(CpuTopology t, int cpu)
        {
            var p = new ProcessorInfo();
            int lp = 0;
            for (int b = 63; b >= 0; b--)
            {
                if ((t.SocketMasks[cpu] & (1UL << b)) != 0)
                    lp = b;
            }

            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey("HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\" + lp))
                    if (k != null)
                    {
                        p.Name = (k.GetValue("ProcessorNameString") as string ?? "").Trim();
                        string v = k.GetValue("VendorIdentifier") as string;
                        p.Vendor = v == "GenuineIntel" ? "Intel" : v == "AuthenticAMD" ? "AMD" : v;
                        object z = k.GetValue("~MHz");
                        if (z is int)
                            p.BaseGhz = (int)z / 1000.0;
                        string id = k.GetValue("Identifier") as string ?? "";
                        var m = Regex.Match(id, "Family (\\d+) Model (\\d+) Stepping (\\d+)");
                        if (m.Success)
                        {
                            p.Signature = T("Family {0}, model {1}, stepping {2}", m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value);
                            string q = m.Groups[1].Value + " " + m.Groups[2].Value + " ";
                            foreach (var f in KnownFamilies)
                            {
                                if (f.StartsWith(q, StringComparison.Ordinal))
                                {
                                    var a = f.Substring(q.Length).Split('|');
                                    p.Codename = a[0];
                                    p.Process = a[1];
                                }
                            }
                        }

                        var u = k.GetValue("Update Revision") as byte[];
                        if (u != null && u.Length >= 8)
                        {
                            uint r = BitConverter.ToUInt32(u, 4);
                            if (r == 0)
                                r = BitConverter.ToUInt32(u, 0);
                            if (r != 0)
                                p.Microcode = "0x" + r.ToString("X");
                        }
                    }

                var g = Regex.Match(p.Name ?? "", "@ *([\\d.]+) *GHz", RegexOptions.IgnoreCase);
                double ghz;
                if (g.Success && double.TryParse(g.Groups[1].Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out ghz))
                    p.BaseGhz = ghz;
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            var instructions = new List<string>();
            uint[] fs =
            {
                38,
                39,
                40,
                41
            };
            string[] ns =
            {
                "SSE4.2",
                "AVX",
                "AVX2",
                "AVX-512"
            };
            for (int i = 0; i < 4; i++)
            {
                if (IsProcessorFeaturePresent(fs[i]))
                    instructions.Add(ns[i]);
            }

            p.Instructions = instructions.Count == 0 ? null : string.Join(", ", instructions.ToArray());
            p.IsVirtualizationEnabled = IsProcessorFeaturePresent(21);
            try
            {
                p.ReadCaches(t.SocketMasks[cpu]);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            return p;
        }

        private static string FormatSize(long kb) => kb >= 1024 && kb % 512 == 0 ? (kb / 1024.0).ToString("0.#") + " MB" : kb + " KB";

        private void ReadCaches(ulong mask)
        {
            uint n = 0;
            NativeMethods.GetLogicalProcessorInformationEx(2, IntPtr.Zero, ref n);
            if (n == 0)
                return;
            IntPtr b = Marshal.AllocHGlobal((int)n);
            var qt = new Dictionary<int, SortedDictionary<long, int>>();
            try
            {
                if (!NativeMethods.GetLogicalProcessorInformationEx(2, b, ref n))
                    return;
                for (int o = 0; o < n;)
                {
                    int size = Marshal.ReadInt32(b, o + 4);
                    if (size <= 0)
                        break;
                    int level = Marshal.ReadByte(b, o + 8), kind = Marshal.ReadInt32(b, o + 16);
                    long kb = (uint)Marshal.ReadInt32(b, o + 12) / 1024;
                    if (Marshal.ReadInt16(b, o + 48) == 0 && ((ulong)Marshal.ReadInt64(b, o + 40) & mask) != 0)
                    {
                        int k = level * 10 + (level == 1 ? kind : 0);
                        SortedDictionary<long, int> d;
                        if (!qt.TryGetValue(k, out d))
                            qt[k] = d = new SortedDictionary<long, int>();
                        int v;
                        d.TryGetValue(kb, out v);
                        d[kb] = v + 1;
                    }

                    o += size;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(b);
            }

            Func<int, string> tx = k =>
            {
                SortedDictionary<long, int> d;
                if (!qt.TryGetValue(k, out d))
                    return null;
                long s = 0;
                var l = new List<string>();
                foreach (var x in d)
                {
                    s += x.Key * x.Value;
                    l.Add(x.Value + " \u00d7 " + FormatSize(x.Key));
                }

                return l.Count == 1 && l[0].StartsWith("1 \u00d7")
                    ? FormatSize(s)
                    : FormatSize(s) + " (" + string.Join(" + ", l.ToArray()) + ")";
            };
            string da = tx(12), instruction = tx(11);
            L1 = da == null ? instruction : instruction == null ? da : T("{0} data and {1} instructions", da, instruction);
            L2 = tx(20);
            L3 = tx(30);
        }
    }
}
