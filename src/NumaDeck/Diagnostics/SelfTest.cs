using System.IO;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// NumaDeck.exe /selftest: shows how this PC is read and writes selftest.txt. Changes no program on the PC.
    /// The logic itself is covered by the tests project.
    /// </summary>
    internal static class SelfTest
    {
        /// <summary>Returns the number of failures, which becomes the exit code.</summary>
        public static int Run(string folder)
        {
            var output = new StringBuilder();
            int failures = 0;
            var cpu = CpuTopology.Read();
            output.AppendLine(AppInfo.Name + " " + AppInfo.VersionText + ", " + Localizer.Language);
            for (int i = 0; i < cpu.SocketMasks.Count; i++)
            {
                output.AppendLine("CPU" + i + ": " + CpuTopology.FormatRange(cpu.SocketMasks[i]));
                if (cpu.CpuSetIds[i].Length != Engine.CountBits(cpu.SocketMasks[i]))
                {
                    failures++;
                    output.AppendLine("FAILED one CPU Set per logical processor on CPU" + i);
                }
            }

            foreach (var g in GpuDevice.FindAll(cpu))
                output.AppendLine("card: " + g.Name + " | bus " + g.Bus + " | CPU" + g.Cpu + " (" + g.CpuSource + ")");
            using (var sensors = new SensorReader(cpu))
            {
                sensors.Step(true, false, null, new System.Collections.Generic.List<GpuDevice>(),
                    new System.Collections.Generic.Dictionary<int, GpuUsage>());
                output.AppendLine("sensors: " + (PawnIoDriver.IsInstalled ? "driver installed, " : "no driver, ") + PawnIo.Status
                    + ", " + string.Join(", ", sensors.Cpus.ConvertAll(x => x == null ? "?" : x.Text).ToArray()));
            }

            foreach (var disk in PhysicalDisk.FindAll())
            {
                var temperature = disk.ReadTemperature();
                output.AppendLine("disk " + disk.Number + ": " + disk.Model + ", " + disk.Kind + ", "
                    + (temperature == null ? "?" : temperature.Text) + " (" + disk.TemperatureNote + ")");
            }

            output.AppendLine(failures == 0 ? "ALL OK" : failures + " FAILED");
            File.WriteAllText(Path.Combine(folder, "selftest.txt"), output.ToString());
            return failures;
        }
    }
}
