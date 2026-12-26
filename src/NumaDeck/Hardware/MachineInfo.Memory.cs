using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MachineInfo
    {
        /// <summary>
        /// Windows always keeps a little for the hardware, so only a large difference counts. Mirroring, for example, hides half of the RAM.
        /// </summary>
        internal static bool IsMemoryMissing(double installedGb, double visibleGb) => visibleGb > 0 && visibleGb < installedGb * 0.8;

        private void ReadModules()
        {
            uint n = Firmware(0x52534D42, 0, null, 0);
            if (n < 16)
                return;
            var b = new byte[n];
            if (Firmware(0x52534D42, 0, b, n) == 0)
                return;
            int o = 8, end = Math.Min(b.Length, 8 + BitConverter.ToInt32(b, 4));
            while (o + 4 <= end)
            {
                int kind = b[o], size = b[o + 1];
                if (size < 4 || o + size > end)
                    break;
                int s = o + size;
                var t = new List<string>();
                while (s < end && b[s] != 0)
                {
                    int z = s;
                    while (z < end && b[z] != 0)
                        z++;
                    t.Add(Encoding.ASCII.GetString(b, s, z - s).Trim());
                    s = z + 1;
                }

                if (t.Count == 0)
                    s++;
                if (kind == 17 && size >= 0x15)
                {
                    int w = o;
                    Func<int, int> u16 = q => size >= q + 2 ? b[w + q] | b[w + q + 1] << 8 : 0;
                    Func<int, string> tx = q =>
                    {
                        int i = size > q ? b[w + q] : 0;
                        string v = i > 0 && i <= t.Count ? t[i - 1] : null;
                        return string.IsNullOrEmpty(v) ? null : v;
                    };
                    int mb = u16(0xC);
                    if (mb == 0xFFFF)
                        mb = 0;
                    else if (mb == 0x7FFF && size >= 0x20)
                        mb = BitConverter.ToInt32(b, o + 0x1C) & 0x7FFFFFFF;
                    else if ((mb & 0x8000) != 0)
                        mb = (mb & 0x7FFF) / 1024;
                    int dd = b[o + 0x12];
                    var p = new MemoryModule
                    {
                        Megabytes = mb,
                        Slot = tx(0x10),
                        Bank = tx(0x11),
                        Kind = dd == 0x18 ? "DDR3" : dd == 0x1A ? "DDR4" : dd == 0x22 ? "DDR5" : dd == 0x13 ? "DDR2" : dd == 0x1E
                            ? "LPDDR4" : dd == 0x23 ? "LPDDR5" : "",
                        RatedSpeed = u16(0x15),
                        CurrentSpeed = u16(0x20),
                        Brand = tx(0x17),
                        Model = tx(0x1A),
                        Ranks = size > 0x1B ? b[o + 0x1B] & 15 : 0,
                        Millivolts = u16(0x26),
                        HasEcc = u16(8) != 0xFFFF && u16(8) > u16(0xA),
                        IsRegistered = (u16(0x13) & 0x2000) != 0
                    };
                    if (p.CurrentSpeed == 0xFFFF)
                        p.CurrentSpeed = 0;
                    if (p.RatedSpeed == 0xFFFF)
                        p.RatedSpeed = 0;
                    Modules.Add(p);
                }

                if (kind == 127)
                    break;
                o = s + 1;
            }

            // Some BIOSes list slots that do not exist on the board ("NO DIMM"): empty and without a channel name, they do not count.
            ghostSlots = Modules.RemoveAll(p => !p.IsPopulated && (p.Slot == null || p.Slot.ToUpperInvariant().Contains("NO DIMM")));
            AssignChannels();
        }

        // Each motherboard names its memory slots differently. Look for the CPU and the channel in both texts.
        private void AssignChannels()
        {
            var with = new List<int>();
            foreach (var p in Modules)
            {
                string t = ((p.Bank ?? "") + " | " + (p.Slot ?? "")).ToUpperInvariant();
                var c = Regex.Match(t, "(?:CHANNEL|CHAN|CH)[ _-]*([A-H]|\\d)(?![A-Z0-9]*[A-Z]{2})");
                if (!c.Success)
                    c = Regex.Match(t, "DIMM[ _-]*([A-H])[ _-]*\\d?");
                if (!c.Success)
                    c = Regex.Match(t, "(?:^|[ _|-])([A-H])[ _-]?\\d(?:$|[ _|-])");
                if (c.Success)
                    p.Channel = c.Groups[1].Value;
                var s = Regex.Match(t, "(?:NODE|CPU|SOCKET|PROC|(?:^|[ _|])P)[ _-]*(\\d)");
                if (s.Success)
                {
                    p.Cpu = s.Groups[1].Value[0] - '0';
                    with.Add(p.Cpu);
                }
            }

            if (cpus < 2)
            {
                foreach (var p in Modules)
                    p.Cpu = 0;
                return;
            }

            // "NODE 1" to "NODE 4" on a dual-CPU PC are memory controllers, not CPUs.
            if (with.Count == Modules.Count && with.Count > 0)
            {
                with.Sort();
                if (with[0] == 1 && with[with.Count - 1] == cpus)
                {
                    foreach (var p in Modules)
                        p.Cpu--;
                }

                if (with[0] != with[with.Count - 1] && with[with.Count - 1] <= cpus && Modules.TrueForAll(p => p.Cpu < cpus))
                {
                    foreach (var p in Modules)
                    {
                        if (p.Cpu >= cpus)
                            p.Cpu = -1;
                    }

                    return;
                }
            }

            // Without a CPU number: channels A to D belong to the first and E to H to the second.
            bool hasLetters = Modules.Exists(p => p.Channel != null && p.Channel[0] >= 'E' && p.Channel[0] <= 'H');
            foreach (var p in Modules)
                p.Cpu = hasLetters && p.Channel != null ? (p.Channel[0] >= 'E' ? 1 : 0) : -1;
        }

        public List<MemoryModule> ModulesOf(int cpu) => Modules.FindAll(p => cpu < 0 || p.Cpu == cpu);

        // Populated channels and channels the board has.
        public static int CountChannels(List<MemoryModule> l, bool used)
        {
            var h = new HashSet<string>();
            foreach (var p in l)
            {
                if (p.Channel != null && (!used || p.IsPopulated))
                    h.Add(p.Cpu + p.Channel);
            }

            return h.Count;
        }

        public static int CurrentSpeed(List<MemoryModule> l)
        {
            int m = 0;
            foreach (var p in l)
            {
                if (p.IsPopulated && p.CurrentSpeed > 0)
                    m = m == 0 ? p.CurrentSpeed : Math.Min(m, p.CurrentSpeed);
            }

            return m;
        }

        public static int RatedSpeed(List<MemoryModule> l)
        {
            int m = 0;
            foreach (var p in l)
            {
                if (p.IsPopulated && p.RatedSpeed > 0)
                    m = m == 0 ? p.RatedSpeed : Math.Min(m, p.RatedSpeed);
            }

            return m;
        }

        // The part number tells the factory speed and timings.
        public static string TimingsFromPartNumber(MemoryModule p)
        {
            string m = (p.Model ?? "").ToUpperInvariant();
            if (m == "")
                return null;
            int v = 0;
            if (p.Kind == "DDR4")
            {
                var x = Regex.Match(m, "-C(PB|RC|TD|VF|WE)$");
                if (x.Success && m.StartsWith("M3") || x.Success && m.StartsWith("M4"))
                {
                    string k = x.Groups[1].Value;
                    v = k == "PB" ? 2133 : k == "RC" ? 2400 : k == "TD" ? 2666 : k == "VF" ? 2933 : 3200;
                }

                x = Regex.Match(m, "^HM.*-(TF|UH|VK|WM|XN)");
                if (v == 0 && x.Success)
                {
                    string k = x.Groups[1].Value;
                    v = k == "TF" ? 2133 : k == "UH" ? 2400 : k == "VK" ? 2666 : k == "WM" ? 2933 : 3200;
                }

                x = Regex.Match(m, "^\\d+[A-Z]+.*-(2G1|2G3|2G4|2G6|2G9|3G2)");
                if (v == 0 && x.Success)
                {
                    string k = x.Groups[1].Value;
                    v = k == "2G1" ? 2133 : k == "2G3" || k == "2G4" ? 2400 : k == "2G6" ? 2666 : k == "2G9" ? 2933 : 3200;
                }

                if (v > 0)
                    return T("{0} at {1}", JedecTimings("DDR4", v), v);
            }

            var c = Regex.Match(m, "(\\d{4})C(\\d{2})");
            if (c.Success)
                return "CL" + c.Groups[2].Value + " a " + c.Groups[1].Value;
            c = Regex.Match(m, "^(?:HX|KF|KHX)[45](\\d{2})C(\\d{2})");
            if (c.Success)
                return "CL" + c.Groups[2].Value + " a " + c.Groups[1].Value + "00";
            return null;
        }

        // Usual JEDEC values, used only when the module itself could not be read.
        public static string JedecTimings(string kind, int v)
        {
            if (kind != "DDR4")
                return null;
            return v == 2133 ? "15-15-15-36" : v == 2400 ? "17-17-17-39" : v == 2666 || v == 2667 ? "19-19-19-43" : v == 2933
                ? "21-21-21-47" : v == 3200 ? "22-22-22-52" : null;
        }

        public static double Bandwidth(int lanes, int g)
        {
            double[] v =
            {
                0,
                0.25,
                0.5,
                0.985,
                1.969,
                3.938,
                7.56
            };
            return g > 0 && g < v.Length ? lanes * v[g] : 0;
        } // GB/s each way.
    }
}
