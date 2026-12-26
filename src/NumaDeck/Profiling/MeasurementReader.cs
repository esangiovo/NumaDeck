using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Reads what the measuring process prints. Each line is one of:
    /// "n core pid thread samples", "t core samples", "k core samples driver", "u samples module",
    /// "d disk pid bytesRead bytesWritten", "w disk microseconds" (response time),
    /// "pid samplesOnCpu0 samplesOnCpu1" or "error text".
    /// </summary>
    internal class MeasurementReader
    {
        public readonly Measurement Result;

        /// <summary>Samples on each socket, for each process.</summary>
        public readonly Dictionary<uint, int[]> Placement = new Dictionary<uint, int[]>();

        /// <summary>Error reported by the measuring process, or null.</summary>
        public string Error { get; private set; }

        public MeasurementReader(uint focusPid, uint helperPid)
        {
            Result = new Measurement { FocusPid = focusPid, HelperPid = helperPid };
        }

        public void Read(string text)
        {
            foreach (var line in text.Split('\n'))
            {
                ReadLine(line.Trim());
                if (Error != null)
                    return;
            }
        }

        private void ReadLine(string line)
        {
            if (line.StartsWith("error "))
            {
                Error = line.Substring(6).Trim();
                return;
            }

            var part = line.Split(' ');
            if (part.Length < 3)
                return;
            switch (part[0])
            {
                case "n":
                    ReadThread(part);
                    break;
                case "t":
                    Result.Total[Core(part)] = Number(part[2]);
                    break;
                case "k":
                    ReadDriver(part);
                    break;
                case "u":
                    Result.Modules[Rest(part, 2)] = Number(part[1]);
                    break;
                case "d":
                    ReadDisk(part);
                    break;
                case "w":
                    Result.DiskResponseMs[Number(part[1])] = Number(part[2]) / 1000.0;
                    break;
                default:
                    uint pid;
                    if (part.Length == 3 && uint.TryParse(part[0], out pid))
                        Placement[pid] = new[] { Number(part[1]), Number(part[2]) };
                    break;
            }
        }

        private void ReadThread(string[] part)
        {
            if (part.Length != 5)
                return;
            List<Sample> samples;
            if (!Result.Cores.TryGetValue(Core(part), out samples))
                Result.Cores[Core(part)] = samples = new List<Sample>();
            samples.Add(new Sample { Pid = (uint)Number(part[2]), Tid = (uint)Number(part[3]), N = Number(part[4]) });
        }

        private void ReadDisk(string[] part)
        {
            long read = 0, written = 0;
            if (part.Length == 5 && long.TryParse(part[3], out read) && long.TryParse(part[4], out written))
                Result.Disks.Add(new DiskUse { Disk = Number(part[1]), Pid = (uint)Number(part[2]), Read = read, Written = written });
        }

        private void ReadDriver(string[] part)
        {
            if (part.Length < 4)
                return;
            Dictionary<string, int> drivers;
            if (!Result.Drivers.TryGetValue(Core(part), out drivers))
                Result.Drivers[Core(part)] = drivers = new Dictionary<string, int>();
            drivers[Rest(part, 3)] = Number(part[2]);
        }

        private static int Core(string[] part)
        {
            int core = Number(part[1]);
            return core < 0 || core > 63 ? 0 : core;
        }

        /// <summary>Names may have spaces, so they come last.</summary>
        private static string Rest(string[] part, int start) => string.Join(" ", part, start, part.Length - start);

        private static int Number(string s)
        {
            int n;
            return int.TryParse(s, out n) ? n : 0;
        }
    }
}
