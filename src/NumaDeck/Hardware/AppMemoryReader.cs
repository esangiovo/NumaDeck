using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace NumaDeck
{
    /// <summary>
    /// Reads how much memory each app uses. Runs only while the Memory page is open.
    /// </summary>
    internal class AppMemoryReader : IDisposable
    {
        /// <summary>Apps below this that do not use the graphics card are left out: there are hundreds of them.</summary>
        private const long SmallestRam = 1024 * 1024;

        private readonly Dictionary<string, string> friendlyNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private PdhQuery query;
        private IntPtr ramCounter, sharedCounter;
        private bool isOpen;

        /// <param name="byApp">True to add up the processes of the same program.</param>
        public List<AppMemory> Read(List<TrackedProcess> processes, HardwareSnapshot hardware, bool byApp)
        {
            Open();
            var ram = ReadRam();
            var shared = ReadShared();
            var apps = new Dictionary<string, AppMemory>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in processes)
            {
                if (p.Pid == 0)
                    continue; // The idle process uses no real memory.
                string key = byApp ? p.Path ?? p.Name : p.Pid.ToString();
                AppMemory app;
                if (!apps.TryGetValue(key, out app))
                    apps[key] = app = new AppMemory { Key = key, Name = FriendlyName(p), ExeName = p.Name, Path = p.Path };
                Add(app, p, ram, shared, hardware);
            }

            var result = new List<AppMemory>();
            foreach (var app in apps.Values)
            {
                if (app.Ram >= SmallestRam || app.GpuBus >= 0)
                    result.Add(app);
            }

            return result;
        }

        private void Open()
        {
            if (isOpen)
                return;
            isOpen = true;
            query = PdhQuery.Open();
            if (query == null)
                return;
            // "Process V2" names each instance as "name:pid". It exists from Windows 11 on.
            ramCounter = query.Add(@"\Process V2(*)\Working Set - Private");
            sharedCounter = query.Add(@"\GPU Process Memory(*)\Shared Usage");
        }

        private Dictionary<uint, long> ReadRam()
        {
            var ram = new Dictionary<uint, long>();
            if (query != null && query.Collect())
            {
                foreach (var x in PdhQuery.Read(ramCounter))
                {
                    uint pid;
                    int colon = x.Key.LastIndexOf(':');
                    if (colon >= 0 && uint.TryParse(x.Key.Substring(colon + 1), out pid))
                        ram[pid] = (long)x.Value;
                }
            }

            return ram.Count > 0 ? ram : WorkingSets();
        }

        /// <summary>For Windows 10. Slightly larger, because it also counts libraries shared with other programs.</summary>
        private static Dictionary<uint, long> WorkingSets()
        {
            var ram = new Dictionary<uint, long>();
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        ram[(uint)p.Id] = p.WorkingSet64;
                    }
                    catch (Exception e) when (e is InvalidOperationException || e is Win32Exception)
                    {
                        // It closed in the meantime.
                    }
                }
            }

            return ram;
        }

        private Dictionary<uint, long> ReadShared()
        {
            var shared = new Dictionary<uint, long>();
            foreach (var x in PdhQuery.Read(sharedCounter))
            {
                uint pid;
                long sum;
                if (!HardwareMonitor.ParsePid(x.Key, out pid))
                    continue;
                shared.TryGetValue(pid, out sum);
                shared[pid] = sum + (long)x.Value;
            }

            return shared;
        }

        private static void Add(AppMemory app, TrackedProcess p, Dictionary<uint, long> ram, Dictionary<uint, long> shared,
            HardwareSnapshot hardware)
        {
            app.Pids.Add(p.Pid);
            app.IsSystem |= p.Role == ProcessRole.System;
            long bytes;
            if (ram.TryGetValue(p.Pid, out bytes))
                app.Ram += bytes;
            if (shared.TryGetValue(p.Pid, out bytes))
                app.SharedVram += bytes;
            Dictionary<int, double> perCard;
            if (hardware.VramByPid.TryGetValue(p.Pid, out perCard))
            {
                foreach (var x in perCard)
                {
                    app.Vram += (long)(x.Value * 1024 * 1024);
                    app.GpuBus = x.Key;
                }
            }

            if (hardware.GpuByPid.TryGetValue(p.Pid, out perCard))
            {
                double busiest = 0;
                foreach (var x in perCard)
                {
                    busiest = Math.Max(busiest, x.Value);
                    app.GpuBus = x.Key;
                }

                app.GpuPercent += busiest;
            }
        }

        /// <summary>The description in the program file, such as "Google Chrome" for chrome.exe.</summary>
        private string FriendlyName(TrackedProcess p)
        {
            if (p.Path == null)
                return p.Title ?? p.Name;
            string name;
            if (friendlyNames.TryGetValue(p.Path, out name))
                return name;
            name = p.Name;
            try
            {
                var info = FileVersionInfo.GetVersionInfo(p.Path);
                if (!string.IsNullOrWhiteSpace(info.FileDescription))
                    name = info.FileDescription.Trim();
                else if (!string.IsNullOrWhiteSpace(info.ProductName))
                    name = info.ProductName.Trim();
            }
            catch (IOException e)
            {
                Suppressed.Note(e);
            }

            friendlyNames[p.Path] = name;
            return name;
        }

        public void Dispose()
        {
            if (query != null)
                query.Dispose();
            query = null;
            isOpen = false;
        }
    }
}
