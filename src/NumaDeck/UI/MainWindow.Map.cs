using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        private void BuildMapPage(Panel t)
        {
            t.Controls.Add(statusBand);
            t.Controls.Add(map);
            statusBand.Navigate += item =>
            {
                if (item.TargetTab == (int)Page.Settings)
                    OpenSettings(item.Settings);
                else
                    GoToPage(item.TargetTab);
            };
            t.Resize += (s, e) =>
            {
                statusBand.SetBounds(0, Px(4), t.Width, Px(56));
                map.SetBounds(0, Px(74), t.Width, t.Height - Px(74));
            };
            map.MoreClicked += () =>
            {
                searchBox.Text = "";
                ApplyFilter(0);
                GoToPage((int)Page.Processes);
            };
            map.Order = engine.Config.MapOrder;
            map.OrderChanged += () =>
            {
                engine.WithLock(() => engine.Config.MapOrder = map.Order);
                engine.Config.Save();
            };
            map.PartClicked += p =>
            {
                if (p.StartsWith("disk"))
                {
                    GoToPage((int)Page.Storage);
                    storagePage.SelectDrive(p.Substring(4));
                    return;
                }

                ShowView(new DrawerView { Part = p,
                    Name = p.StartsWith("ram") ? T("Memory") : p.StartsWith("cpu") ? "CPU" + p.Substring(3) : T("Graphics card") },
                    false);
            };
            map.CoreClicked += (i, j) =>
            {
                var li = ThreadsOfCore(i, j);
                if (li != null)
                    ShowView(new DrawerView { Cpu = i, Index = j, Threads = li }, false);
            };
            map.ProgramClicked += g =>
            {
                if (g.Name == "*")
                {
                    ShowView(new DrawerView { Driver = "*" }, false);
                    return;
                }

                var c = DarkMenu.Create();
                var name = new ToolStripMenuItem(g.Title ?? g.Name)
                {
                    Enabled = false,
                    Font = Theme.StrongFont
                };
                c.Items.Add(name);
                c.Items.Add(new ToolStripSeparator());
                DarkMenu.AddItem(c, T("Show details"), () => ShowInProcesses(g.Name));
                DarkMenu.AddItem(c, T("Show in the process list"), () =>
                {
                    searchBox.Text = g.Name;
                    ApplyFilter(0);
                    GoToPage((int)Page.Processes);
                });
                if (!g.IsGame || !engine.Config.Rules.Exists(r => r.Name == g.Name && r.Cpu >= 0))
                    DarkMenu.AddItem(c, g.IsGame ? T("Not a game: treat as an app") : T("It is a game: pin to CPU{0}", engine.GameSocket),
                        () => ChangeRole(g));
                DarkMenu.AddItem(c, T("Create or change the rule"), () => OpenRuleEditor(g.Name, g.Path));
                c.Closed += (s, e) => BeginInvoke((Action)c.Dispose);
                c.Show(Cursor.Position);
            };
        }

        private void ChangeRole(ProgramCard g)
        {
            engine.WithLock(() =>
            {
                if (g.IsGame)
                {
                    AppConfig.Remove(engine.Config.Games, g.Name);
                    AppConfig.JoinLines(engine.Config.Ignored, g.Name);
                }
                else
                {
                    AppConfig.Remove(engine.Config.Ignored, g.Name);
                    AppConfig.JoinLines(engine.Config.Games, g.Name);
                }
            });
            engine.Log.Add(LogKind.General, T("You marked: {0}{1}", g.Name, g.IsGame ? T(" is not a game") : T(" is a game")));
            RefreshNow();
        }

        // Top user of a core, according to the last measurement.
        private string CoreTip(int cpu, int i, List<int> li, List<double> u)
        {
            double t = 0;
            foreach (var x in u)
                t = Math.Max(t, x);
            var md = CoreProfiler.Last;
            var sum = new Dictionary<uint, int>();
            foreach (int lp in li)
            {
                List<Sample> z;
                if (md.Cores.TryGetValue(lp, out z))
                {
                    foreach (var a in z)
                    {
                        int v;
                        sum.TryGetValue(a.Pid, out v);
                        sum[a.Pid] = v + a.N;
                    }
                }
            }

            uint pid = 0;
            int largest = 0;
            foreach (var x in sum)
            {
                if (x.Value > largest)
                {
                    largest = x.Value;
                    pid = x.Key;
                }
            }

            var p = largest == 0 ? null : FindProcess(pid);
            return T("Core {0} of CPU{1} ({2} in Windows): {3}{4}\n\nClick to see everything that runs on it", i, cpu,
                JoinNames(li.ToArray()), FormatPercent(t),
                p == null ? "" : T("\nTop user: {0}, {1}", p.Title ?? p.Name, FormatPercent(largest * 100.0 / md.Base)));
        }

        private static string FormatChannels(int uses, int max)
            => uses == max ? max + (max == 1 ? T(" channel") : T(" channels")) : T("{0} of {1} channels", uses, max);

        private RamView BuildRamView(NodeMemory memory)
        {
            int cpu = memory.Cpu;
            if (cpu >= 0 && engine.Cpu.SocketMasks.Count > 1 && !machine.KnowsModuleCpu)
                return null;
            var l = machine.ModulesOf(cpu);
            var ch = l.FindAll(p => p.IsPopulated);
            if (ch.Count == 0)
                return null;
            int uses = MachineInfo.CountChannels(l, true), max = MachineInfo.CountChannels(l, false), speed = MachineInfo.CurrentSpeed(l),
                ratedSpeed = MachineInfo.RatedSpeed(l);
            string kind = ch[0].Kind + (speed > 0 ? "-" + speed : "");
            var v = new RamView
            {
                Channels = uses,
                MaxChannels = max,
                Speed = speed,
                HasEmptyChannels = uses < max,
                // The sensor does not say which processor the module belongs to.
                Temperature = hardware.Last.Ram.Count == 1 ? hardware.Last.RamTemperature : null
            };
            v.Line1 = uses > 0 ? FormatChannels(uses, max) + ", " + kind : kind;
            v.Line2 = machine.CurrentTimings != null
                ? T("Timings {0}", machine.CurrentTimings)
                : ch.Count + (ch.Count == 1 ? T(" module") : T(" modules"));
            foreach (var p in l)
                v.Modules.Add(p.IsPopulated);
            int cpus = engine.Cpu.SocketMasks.Count;
            for (int i = 0; cpu < 0 && i < cpus; i++)
                v.ModulesByCpu.Add(machine.KnowsModuleCpu ? machine.ModulesOf(i).ConvertAll(p => p.IsPopulated)
                    : v.Modules.GetRange(v.Modules.Count * i / cpus, v.Modules.Count * (i + 1) / cpus - v.Modules.Count * i / cpus));
            v.Tip = T("{0}Speed in use: {1}\nModule's rated speed: {2}\nTimings in use: {3}\nRated timings: {4}\n\nClick to see each module",
                TemperatureTip(T("Hottest module: {0}\n"), v.Temperature) + (uses > 0 ? T("Channels in use: {0} of {1}\n", uses, max) : ""),
                speed > 0 ? speed + " MT/s" : T("not reported"),
                ratedSpeed > 0 ? ratedSpeed + " MT/s" : T("not reported"),
                machine.CurrentTimings ?? (machine.IsReading ? T("reading") : T("not read yet")),
                MachineInfo.TimingsFromPartNumber(ch[0])
                    ?? machine.SpdTimings
                    ?? MachineInfo.JedecTimings(ch[0].Kind, speed)
                    ?? T("not reported|plural"));
            if (cpus > 1 && machine.IsModuleCpuEstimated)
                v.Tip += T("\n\nThis BIOS does not say which CPU each slot belongs to, so it was estimated from the order of the slots.");
            int installed = 0;
            l.ForEach(p => installed += p.Megabytes);
            if (cpus > 1 && MachineInfo.IsMemoryMissing(installed / 1024.0, memory.Total))
            {
                v.Warning = T("{0} GB out of use", (installed / 1024.0 - memory.Total).ToString("0"));
                v.Tip = T("The modules add up to {0} GB, but Windows only sees {1} GB. In the BIOS, check whether memory mirroring is on and whether every module is detected.",
                    (installed / 1024.0).ToString("0"), memory.Total.ToString("0")) + "\n\n" + v.Tip;
            }

            return v;
        }

        private string LanesTip(int cpu)
        {
            var l = machine.LanesOf(cpu);
            if (l.Count == 0)
                return "";
            int s = 0;
            var t = new List<string>();
            foreach (var x in l)
            {
                s += x.Lanes;
                t.Add("  x" + x.Lanes + "  " + x.Name);
            }

            return T("\n\nPCIe lanes in use: {0}{1}\n{2}", s, machine.LanesPerCpu > 0 ? " / " + machine.LanesPerCpu : "",
                string.Join("\n", t.ToArray()));
        }

        private string LinkTip(GpuDevice g, PcieLink e)
        {
            string b = MachineInfo.Bandwidth(e.Lanes, e.Generation).ToString("0.0");
            string vl = e.Generation > 0
                ? T("{0}, up to {1} GB/s", MachineInfo.FormatGeneration(e.Generation), b)
                : T("slot speed not reported");
            return T("Link {0}\nIn use: {1} lanes, {2}\nThe card supports: {3} lanes, {4}{5}{6}",
                g.Cpu >= 0 ? T("to CPU{0}", g.Cpu) : "PCI Express", e.Lanes, vl, e.MaxLanes, MachineInfo.FormatGeneration(e.MaxGeneration),
                e.SlotLanes > 0 ? T("\nThe slot offers: {0} lanes, {1}", e.SlotLanes, MachineInfo.FormatGeneration(e.SlotGeneration)) : "",
                g.Cpu >= 0 ? LanesTip(g.Cpu).Replace(T("\n\nPCIe lanes in use"), T("\n\nCPU{0} lanes in use", g.Cpu)) : "");
        }

        private void UpdateMap(EngineSummary r)
        {
            int n = engine.Cpu.SocketMasks.Count, total = Math.Max(1, Engine.CountBits(engine.Cpu.AllCores));
            var le = hardware.Last;
            var c = new Scene
            {
                GameCpu = engine.GameSocket,
                Notice = engine.CanSplit && !engine.IsActive
                    ? T("Paused.")
                    : r.MeasuredAt == DateTime.MinValue
                    ? T("Measuring what runs here.")
                    : null
            };
            // Processors.
            var order = new Dictionary<int, int>();
            for (int b = 0, k = 0; b < 64; b++)
            {
                if ((engine.Cpu.AllCores & (1UL << b)) != 0)
                    order[b] = k++;
            }

            var interrupts = new double[n];
            AddProcessors(r, n, c, order, interrupts);

            c.Ram = le.Ram;
            foreach (var rm in le.Ram)
            {
                var rv = BuildRamView(rm);
                if (rv != null)
                    c.Modules[rm.Cpu] = rv;
            }

            AddCards(n, le, c);
            AddStorage(le, c);

            // Programs: each one appears once, with the share of its work that ran on each CPU.
            var all = new Dictionary<string, ProgramCard>(StringComparer.OrdinalIgnoreCase);
            AddPrograms(r, n, total, le, c, all);
            AddDiskUse(r, all);

            AddInterrupts(c, interrupts, all);
            c.Programs.AddRange(all.Values);
            c.SelectedCore = CurrentView != null && CurrentView.Threads != null ? CurrentView.Threads[0] : -1;
            map.SetScene(c);
            UpdateStatusBand(r, le);
        }

        private void AddStorage(HardwareSnapshot hardwareNow, Scene c)
        {
            var volumes = driveSpace;
            foreach (var group in machine.Storage)
            {
                bool isAlone = group.Controller == null && !group.IsChipset;
                string link = group.IsChipset ? "DMI"
                    : (group.Generation > 0 ? MachineInfo.FormatGeneration(group.Generation) + " " : "") + (group.Lanes > 0 ? "x" + group.Lanes : "");
                var card = new StorageCard
                {
                    Title = isAlone ? null : group.IsChipset ? "Chipset" + (machine.Chipset == null ? "" : " " + machine.Chipset.Replace("Intel ", ""))
                        : group.Controller,
                    Cpu = Math.Min(group.Cpu, c.Cpus.Count - 1),
                    Lanes = group.Lanes,
                    LinkText = link
                };
                var tip = new StringBuilder(group.IsChipset
                    ? T("The chipset is attached to CPU0 by a link of its own (DMI). The SATA and USB disks reach the processors through it.")
                    : c.Cpus.Count > 1 ? T("Attached directly to CPU{0}{1}.", card.Cpu, link == "" ? "" : ", " + link.Trim())
                    : T("Attached directly to the CPU{0}.", link == "" ? "" : ", " + link.Trim()));
                foreach (var disk in group.Disks)
                {
                    var row = DescribeDisk(disk, volumes, hardwareNow);
                    card.Disks.Add(row);
                    tip.Append("\n\n").Append(disk.Model).Append(", ").Append(disk.Kind).Append(", ").Append(SizeFormat.Format(disk.Size));
                    if (row.Temperature != null)
                        tip.Append(", ").Append(row.Temperature.Text);
                    foreach (var v in volumes)
                    {
                        if (v.Key == disk.Number)
                            tip.Append("\n").Append(v.Value.Name).Append(' ').Append(T("{0} free of {1}", SizeFormat.Format(v.Value.Free),
                                SizeFormat.Format(v.Value.Total)));
                    }
                }

                tip.Append("\n\n").Append(T("Click a disk to see what takes up its space."));
                card.Tip = tip.ToString();
                c.Storage.Add(card);
            }
        }

        private DiskRow DescribeDisk(PhysicalDisk disk, List<KeyValuePair<int, StorageDrive>> volumes, HardwareSnapshot hardwareNow)
        {
            const double LeastActivity = 100 * 1024;
            var own = volumes.FindAll(x => x.Key == disk.Number).ConvertAll(x => x.Value);
            long used = 0, total = 0;
            own.ForEach(x => used += x.Used);
            own.ForEach(x => total += x.Total);
            double bytes;
            hardwareNow.DiskBytesPerSecond.TryGetValue(disk.Number, out bytes);
            double percent = total > 0 ? used * 100.0 / total : -1;
            var rival = diskWatch.Rival;
            Temperature temperature;
            hardwareNow.DiskTemperatures.TryGetValue(disk.Number, out temperature);
            return new DiskRow
            {
                Name = disk.Model,
                Number = disk.Number,
                Temperature = temperature,
                Warning = rival == null || rival.Disk != disk.Number ? null : T("Contended by {0}", rival.Name),
                Drive = own.Count > 0 ? own[0].Path : null,
                UsedPercent = percent,
                Detail = own.Count == 0 ? disk.Kind + ", " + SizeFormat.Format(disk.Size)
                    : T("{0} {1} used of {2}", string.Join(" ", own.ConvertAll(x => x.Name)), SizeFormat.Percent(percent),
                        SizeFormat.Format(total)),
                Activity = bytes >= LeastActivity ? SizeFormat.Format((long)bytes) + "/s" : null
            };
        }

        private void AddProcessors(EngineSummary r, int n, Scene c, Dictionary<int, int> order, double[] interrupts)
        {
            for (int i = 0; i < n; i++)
            {
                bool games = n > 1 && i == engine.GameSocket;
                string mode = games ? engine.Config.GameCores : engine.Config.AppCores;
                var v = new CpuView
                {
                    Name = "CPU" + i,
                    IsGameCpu = games
                };
                ulong free = engine.Cpu.FilterCores(i, mode);
                double t = 0;
                int q = 0;
                var coreCells = engine.Cpu.Cores.FindAll(x => (x & engine.Cpu.SocketMasks[i]) != 0);
                if (coreCells.Count == 0)
                {
                    for (int b = 0; b < 64; b++)
                    {
                        if ((engine.Cpu.SocketMasks[i] & (1UL << b)) != 0)
                            coreCells.Add(1UL << b);
                    }
                }

                foreach (var x in coreCells)
                {
                    var u = new List<double>();
                    var l = new List<bool>();
                    for (int b = 0; b < 64; b++)
                    {
                        int k;
                        if ((x & (1UL << b)) == 0 || !order.TryGetValue(b, out k))
                            continue;
                        double z = k < r.Cores.Length ? r.Cores[k] : 0;
                        u.Add(z);
                        l.Add((free & (1UL << b)) != 0);
                        t += z;
                        q++;
                        if (k < r.Interrupts.Length)
                            interrupts[i] += r.Interrupts[k];
                    }

                    v.Cores.Add(u.ToArray());
                    v.FreeCores.Add(l.ToArray());
                    var li = new List<int>();
                    for (int b = 0; b < 64; b++)
                    {
                        if ((x & (1UL << b)) != 0)
                            li.Add(b);
                    }

                    v.Lines.Add(li.ToArray());
                    v.Tips.Add(CoreTip(i, v.Lines.Count - 1, li, u));
                }

                if (q > 0)
                {
                    t /= q;
                    interrupts[i] /= q;
                }

                v.Load = t;
                v.Subtitle = (cpuName == "" ? T("Cores {0}", CpuTopology.FormatRange(engine.Cpu.SocketMasks[i])) : cpuName)
                    + (mode != "all" ? CpuTopology.ModeSuffix(mode) : "")
                    + (games && engine.GameClock.CurrentGhz > 0 ? ", " + engine.GameClock.CurrentGhz.ToString("0.0") + " GHz" : "");
                v.SubtitleExtra = coreCells.Count + (coreCells.Count == 1 ? T(" core") : T(" cores")) + ", " + q + " threads";
                if (i < hardware.Last.CpuTemperatures.Count)
                    v.Temperature = hardware.Last.CpuTemperatures[i];
                v.Tip = TemperatureTip(T("\nTemperature: {0}"), v.Temperature) + LanesTip(i);
                c.Cpus.Add(v);
            }
        }

        private void AddCards(int n, HardwareSnapshot le, Scene c)
        {
            foreach (var g in engine.Gpus)
            {
                GpuUsage u;
                le.Gpus.TryGetValue(g.Bus, out u);
                PcieLink el;
                machine.GpuLinks.TryGetValue(g.Bus, out el);
                c.Gpus.Add(new GpuView { Bus = g.Bus, Maker = GpuMaker.OfChip(g.Id), Lanes = el == null ? 0 : el.Lanes,
                    LanesMax = el == null ? 0 : Math.Max(el.Lanes, el.SlotLanes > 0 ? el.SlotLanes : el.MaxLanes),
                    LinkText = el == null
                        ? null
                        : (el.Generation > 0 ? MachineInfo.FormatGeneration(el.Generation) + " " : "") + "x" + el.Lanes,
                    LinkTip = el == null ? null : LinkTip(g, el), Name = g.Name, Cpu = g.Cpu < n ? g.Cpu : -1,
                    HostsGames = g == engine.GamesGpu, Total = g.Memory / 1073741824.0, Load = u == null ? 0 : u.Load,
                    Vram = u == null ? 0 : u.Vram, ProgramsVram = u == null ? 0 : u.ProgramsVram,
                    IsVramConsistent = u == null || u.IsVramConsistent, Temperature = u == null ? null : u.Temperature,
                    MemoryTemperature = u == null ? null : u.MemoryTemperature,
                    HotspotTemperature = u == null ? null : u.HotspotTemperature });
            }
        }

        private void AddPrograms(EngineSummary r, int n, int total, HardwareSnapshot le, Scene c, Dictionary<string, ProgramCard> all)
        {
            foreach (var p in r.Processes)
            {
                if (p.Pid == 0)
                    continue;
                bool isSystem = p.Role == ProcessRole.System;
                int target = isSystem || !r.IsLimiting && p.Role == ProcessRole.App ? -1 : engine.TargetSocket(p);
                if (target > 1)
                    target = -1;
                string situation = isSystem ? T("Uses all") : SituationOf(p);
                ProgramCard x;
                if (!all.TryGetValue(p.Name, out x))
                    all[p.Name] = x = new ProgramCard
                    {
                        Name = p.Name,
                        Title = p.Title,
                        Path = p.Path,
                        Situation = situation,
                        Reason = isSystem ? T("Part of Windows, uses all CPUs") : p.Reason,
                        Target = target,
                        IsGame = p.Role == ProcessRole.Game,
                        IsReadOnly = isSystem || p.IsNearGpu,
                        Cpu = new double[n],
                        GpuPercent = new double[c.Gpus.Count],
                        Memory = new double[c.Gpus.Count]
                    };
                if (x.Path == null)
                {
                    x.Path = p.Path;
                    x.Title = p.Title;
                }

                if (WorstState(situation) > WorstState(x.Situation))
                    x.Situation = situation;
                x.Instances++;
                long ram;
                if (ramByProcess.TryGetValue(p.Pid, out ram))
                    x.Ram += ram / 1024.0 / 1024;
                if (p.MeasuredCpu0 >= 0)
                {
                    x.IsMeasured = true;
                    x.WorkOnCpu0 += p.MeasuredCpu0;
                    x.WorkOnCpu1 += p.MeasuredCpu1;
                }

                for (int i = 0; i < n; i++)
                {
                    double part = n == 1 ? 1 : p.Cpu0Share >= 0 ? (i == 0 ? p.Cpu0Share : i == 1 ? 1 - p.Cpu0Share : 0) : p.Placement == i
                        ? 1 : p.Placement == 2 ? 1.0 / n : 0;
                    x.Cpu[i] += p.CpuPercent * part * total / Math.Max(1, Engine.CountBits(engine.Cpu.SocketMasks[i]));
                }

                Dictionary<int, double> pl;
                if (le.GpuByPid.TryGetValue(p.Pid, out pl))
                {
                    for (int i = 0; i < c.Gpus.Count; i++)
                    {
                        double z;
                        if (pl.TryGetValue(engine.Gpus[i].Bus, out z))
                            x.GpuPercent[i] = Math.Min(100, x.GpuPercent[i] + z);
                    }
                }

                if (le.VramByPid.TryGetValue(p.Pid, out pl))
                {
                    for (int i = 0; i < c.Gpus.Count; i++)
                    {
                        double z;
                        if (pl.TryGetValue(engine.Gpus[i].Bus, out z))
                            x.Memory[i] += z;
                    }
                }
            }
        }

        private static void AddInterrupts(Scene c, double[] interrupts, Dictionary<string, ProgramCard> all)
        {
            double si = 0;
            foreach (var z in interrupts)
                si += z;
            if (si >= 0.05)
                all["*"] = new ProgramCard
                {
                    Name = "*",
                    Title = T("Interrupts"),
                    Reason = T("Graphics card, network, USB and disk"),
                    Situation = T("Uses all"),
                    Target = -1,
                    IsReadOnly = true,
                    Instances = 1,
                    Cpu = interrupts,
                    GpuPercent = new double[c.Gpus.Count],
                    Memory = new double[c.Gpus.Count]
                };
        }

        /// <summary>TPM, Secure Boot and HVCI. Being off is not a problem by itself, so it does not ask for attention.</summary>
        private void AddProtections(List<StatusItem> items)
        {
            var windows = windowsState;
            if (windows == null)
                return;
            var switches = new List<KeyValuePair<string, bool>>();
            var tip = new StringBuilder();
            Action<string, bool?, string> add = (name, isOn, detail) =>
            {
                if (isOn == null)
                    return;
                switches.Add(new KeyValuePair<string, bool>(name, isOn.Value));
                tip.Append(name).Append(": ").Append(detail ?? (isOn.Value ? T("On") : T("Off"))).Append('\n');
            };
            add("TPM", windows.TpmVersion == null ? (bool?)null : windows.TpmVersion != "",
                windows.TpmVersion == "" ? T("Not found: none, or off in the BIOS") : windows.TpmVersion);
            add("Secure Boot", windows.HasSecureBoot, null);
            add("HVCI", windows.HasMemoryIntegrity, null);
            if (switches.Count == 0)
                return;
            tip.Append('\n').Append(T("Some online games only open with TPM 2.0 and Secure Boot. Memory integrity protects Windows and can cost some performance in games."));
            items.Add(new StatusItem { Label = T("Windows protections"), Switches = switches, Weight = 1.7, TargetTab = (int)Page.About,
                Tip = tip.ToString() });
        }

        private void UpdateStatusBand(EngineSummary r, HardwareSnapshot le)
        {
            var l = new List<StatusItem>();
            int n = engine.Cpu.SocketMasks.Count, sj = engine.GameSocket;
            bool numa = engine.Cpu.IsNumaEnabled;
            var g = engine.GamesGpu;
            if (n > 1)
                l.Add(new StatusItem { Label = "NUMA", Value = numa ? T("On") : T("Off in the BIOS"), Level = numa ? 1 : 2,
                    Weight = numa ? 0.7 : 1.1,
                    Tip = numa ? T("Each CPU has its own RAM. Windows tries to give the game the memory next to its CPU.")
                        : T("The RAM is interleaved between the CPUs, so the map shows a single block.\nEnable NUMA in the BIOS so each CPU uses the memory closest to it.") });
            AddProtections(l);
            if (g != null && n > 1)
                l.Add(new StatusItem { Label = T("Games card"), TargetTab = (int)Page.Settings, Weight = 1.15,
                    Settings = engine.CanSplit ? SettingsTab.TwoProcessors : SettingsTab.Games,
                    Value = g.Cpu < 0 ? T("Unknown CPU") : g.Cpu == sj ? T("CPU{0}, with the games", g.Cpu)
                        : T("CPU{0}, away from the games", g.Cpu),
                    Level = g.Cpu == sj ? 1 : 2,
                    Tip = g.Name + "\n" + (g.Cpu < 0
                        ? T("The CPU it is attached to is unknown. Choose it in Settings.")
                        : T("Attached to CPU{0}, {1}.", g.Cpu, g.CpuSource)) });
            if (engine.CanSplit)
                l.Add(new StatusItem { Label = T("Games cores"), TargetTab = (int)Page.Settings, Settings = SettingsTab.TwoProcessors,
                    Value = T("{0}, {1} of CPU{2}",
                        engine.Config.GameCores == "physical"
                            ? T("Physical only")
                            : engine.Config.GameCores == "logical"
                            ? T("Logical only")
                            : T("All"),
                        Engine.CountBits(engine.Cpu.FilterCores(sj, engine.Config.GameCores)), sj),
                    Tip = T("Windows cores {0}.\nClick to change it in Settings.",
                        CpuTopology.FormatRange(engine.Cpu.FilterCores(sj, engine.Config.GameCores))) });
            l.Add(new StatusItem { Label = T("CPU{0} speed", sj),
                Value = engine.GameClock.CurrentGhz > 0 ? engine.GameClock.CurrentGhz.ToString("0.0") + " GHz" : T("Only with a game open"),
                Tip = T("Average speed of the cores working on the games CPU.") });
            string plan = PowerPlanManager.GetName(PowerPlanManager.GetActive());
            l.Add(new StatusItem { Label = T("Power plan"), TargetTab = (int)Page.Settings, Settings = SettingsTab.Games, Value = plan,
                Tip = T("{0}\nClick to change it in Settings.",
                    engine.Power != null && engine.Power.IsChanged
                        ? T("Changed by this program. The previous one comes back later.")
                        : T("Plan in use in Windows.")) });
            int nr = engine.Config.Rules.Count;
            l.Add(new StatusItem { Label = T("Rules"), TargetTab = (int)Page.Rules,
                Weight = engine.Config.AutoBalance ? 1.1 : 0.7,
                Value = (nr == 0 ? T("None|feminine") : nr == 1 ? T("1 active") : T("{0} active", nr))
                    + (engine.Config.AutoBalance ? T(", balance on") : ""),
                Tip = T("Rules per program and automatic balance.\nClick to open.") });
            l.Add(new StatusItem { Label = T("Start with Windows"), TargetTab = (int)Page.Settings, Value = startupEnabled ? T("Yes") : T("No"),
                Level = startupEnabled ? 1 : 2,
                Tip = startupEnabled
                    ? T("Everything comes back by itself after a restart.")
                    : T("After a restart, none of this comes back by itself. Turn it on in Settings.") });
            statusBand.SetItems(l);
        }

        private static int WorstState(string s)
            => s == T("Misplaced") || s == T("Contested") ? 3 : s == T("Blocked") ? 2 : s == T("Protected") ? 1 : 0;
    }
}
