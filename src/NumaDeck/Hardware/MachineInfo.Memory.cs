using System;
using System.Collections.Generic;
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
            var records = SmbiosTable.Read();
            var arrays = records.FindAll(x => x.Type == SmbiosRecord.MemoryArray).ConvertAll(x => x.Handle);
            foreach (var record in records)
            {
                if (record.Type == SmbiosRecord.MemoryDevice && record.Data.Length >= 0x15)
                    Modules.Add(ReadModule(record, arrays));
            }

            // Some BIOSes list slots that do not exist on the board ("NO DIMM"): empty and without a channel name, they do not count.
            ghostSlots = Modules.RemoveAll(p => !p.IsPopulated && (p.Slot == null || p.Slot.ToUpperInvariant().Contains("NO DIMM")));
            IsModuleCpuEstimated = MemoryLayout.Assign(Modules, cpus);
        }

        /// <summary>The offsets are those of the "Memory Device" record in the SMBIOS standard.</summary>
        internal static MemoryModule ReadModule(SmbiosRecord record, List<int> arrays)
        {
            const int Unknown = 0xFFFF, InExtendedField = 0x7FFF, InKilobytes = 0x8000, Registered = 0x2000;
            int size = record.Word(0xC), total = record.Word(8), data = record.Word(0xA);
            int megabytes = size == Unknown ? 0 : size == InExtendedField ? record.Number(0x1C) & 0x7FFFFFFF
                : (size & InKilobytes) != 0 ? (size & 0x7FFF) / 1024 : size;
            return new MemoryModule
            {
                Array = arrays.IndexOf(record.Word(4)),
                Megabytes = megabytes,
                Slot = record.Text(0x10),
                Bank = record.Text(0x11),
                Kind = KindOf(record.Byte(0x12)),
                RatedSpeed = SpeedOf(record.Word(0x15), record.Number(0x54)),
                CurrentSpeed = SpeedOf(record.Word(0x20), record.Number(0x58)),
                Brand = record.Text(0x17),
                Model = record.Text(0x1A),
                Ranks = record.Byte(0x1B) & 15,
                Millivolts = record.Word(0x26),
                HasEcc = total != Unknown && total > data,
                IsRegistered = (record.Word(0x13) & Registered) != 0
            };
        }

        /// <summary>Speeds that do not fit in the original field are in an extended one.</summary>
        private static int SpeedOf(int speed, int extended) => speed == 0xFFFF ? extended & 0x7FFFFFFF : speed;

        private static string KindOf(int code)
        {
            switch (code)
            {
                case 0x12: return "DDR";
                case 0x13: return "DDR2";
                case 0x14: return "DDR2 FB-DIMM";
                case 0x18: return "DDR3";
                case 0x1A: return "DDR4";
                case 0x1B: return "LPDDR";
                case 0x1C: return "LPDDR2";
                case 0x1D: return "LPDDR3";
                case 0x1E: return "LPDDR4";
                case 0x20: return "HBM";
                case 0x21: return "HBM2";
                case 0x22: return "DDR5";
                case 0x23: return "LPDDR5";
                default: return "";
            }
        }

        public List<MemoryModule> ModulesOf(int cpu) => Modules.FindAll(p => cpu < 0 || p.Cpu == cpu);

        /// <summary>Such as "DDR4"; null if Windows does not say.</summary>
        public string MemoryKind
        {
            get
            {
                var module = Modules.Find(p => p.IsPopulated);
                return module == null ? null : module.Kind;
            }
        }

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
                return T("{0} at {1}", "CL" + c.Groups[2].Value, c.Groups[1].Value);
            c = Regex.Match(m, "^(?:HX|KF|KHX)[45](\\d{2})C(\\d{2})");
            if (c.Success)
                return T("{0} at {1}", "CL" + c.Groups[2].Value, c.Groups[1].Value + "00");
            return null;
        }

        // Usual JEDEC values, used only when the module itself could not be read.
        public static string JedecTimings(string kind, int v)
        {
            switch (kind + "-" + v)
            {
                case "DDR3-1333": return "9-9-9-24";
                case "DDR3-1600": return "11-11-11-28";
                case "DDR3-1866": return "13-13-13-32";
                case "DDR4-2133": return "15-15-15-36";
                case "DDR4-2400": return "17-17-17-39";
                case "DDR4-2666":
                case "DDR4-2667": return "19-19-19-43";
                case "DDR4-2933": return "21-21-21-47";
                case "DDR4-3200": return "22-22-22-52";
                default: return null;
            }
        }

        /// <summary>In theory, in GB/s: each channel takes 8 bytes in each transfer.</summary>
        /// <param name="speed">In millions of transfers per second.</param>
        public static double MemoryBandwidth(int channels, int speed) => channels * speed * 8 / 1000.0;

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
