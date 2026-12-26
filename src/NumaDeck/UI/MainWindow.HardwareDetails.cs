using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        private void ReadTimings()
        {
            machine.RunCpuZ();
            OnTimingsRead();
        }

        private void OnTimingsRead()
        {
            engine.Log.Add(machine.CpuZError == null ? LogKind.General : LogKind.Notice,
                machine.CpuZError == null
                    ? T("Memory timings read: {0}", machine.CurrentTimings)
                    : T("Memory timings: {0}", machine.CpuZError));
            try
            {
                BeginInvoke((Action)(() =>
                {
                    UpdateMap(last);
                    if (CurrentView != null && CurrentView.Part != null)
                        UpdateDrawer(true);
                }));
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }

        private void ShowMemory(DrawerView v, bool isNew)
        {
            int cpu;
            int.TryParse(v.Part.Substring(3), out cpu);
            var l = machine.ModulesOf(cpu);
            var ch = l.FindAll(p => p.IsPopulated);
            double gigabytes = 0;
            foreach (var p in ch)
                gigabytes += p.Megabytes / 1024.0;
            bool has = MachineInfo.FindCpuZ() != null;
            var o = new DetailsList();
            if (isNew)
            {
                var bt = new List<FlatButton>();
                if (has)
                    bt.Add(new FlatButton(T("Read timings again"), (s, e) =>
                    {
                        if (machine.IsReading)
                            return;
                        RunInBackground(ReadTimings);
                        machine.IsReading = true;
                        ShowMemory(v, false);
                    }));
                bt.Add(new FlatButton(T("Copy everything"), (s, e) => CopyToClipboard()));
                drawer.SetActions(bt.ToArray());
            }

            drawer.SetHeader(cpu < 0 ? T("RAM") : T("CPU{0} memory", cpu),
                T("{0} GB in {1}{2}", gigabytes.ToString("0"), ch.Count, ch.Count == 1 ? T(" module") : T(" modules")), null);
            int uses = MachineInfo.CountChannels(l, true), max = MachineInfo.CountChannels(l, false), speed = MachineInfo.CurrentSpeed(l),
                ratedSpeed = MachineInfo.RatedSpeed(l);
            string kind = ch.Count > 0 ? ch[0].Kind : "";
            AddMemoryInUse(ch, has, o, uses, max, speed, kind);
            AddMemoryRatings(ch, o, speed, ratedSpeed, kind);
            o.Heading(T("Modules"), T("{0} of {1} slots", ch.Count, l.Count));
            foreach (var p in l)
                o.Row((p.Channel != null ? T("Channel {0}, ", p.Channel) : "") + (p.Slot ?? T("unnamed slot")),
                    p.IsPopulated ? ((p.Brand ?? "") + " " + (p.Model ?? "")).Trim() + ", " + p.Kind + "-" + p.RatedSpeed
                        + (p.Ranks > 0 ? ", " + p.Ranks + "R" : "") + (p.HasEcc ? ", ECC" : "") + (p.IsRegistered ? T(", registered") : "")
                        : T("Empty"), p.IsPopulated ? (p.Megabytes / 1024.0).ToString("0.#") + " GB" : "",
                            cpu == engine.GameSocket ? Theme.GameColor : Theme.AppColor);
            drawerItems = o;
            drawer.SetItems(o, isNew);
        }

        private void AddMemoryInUse(List<MemoryModule> ch, bool has, DetailsList o, int uses, int max, int speed, string kind)
        {
            o.Heading(T("In use now"));
            if (uses > 0)
                o.Pair(T("Channels"), T("{0} of {1}", uses, max), uses < max ? Theme.Amber : Theme.Text);
            o.Pair(T("Speed|frequency"), speed > 0 ? T("{0}-{1} ({2} MT/s, {3} MHz clock)", kind, speed, speed, speed / 2) : null);
            o.Pair(T("Timings"), machine.CurrentTimings == null ? null : machine.CurrentTimings + " (CL-tRCD-tRP-tRAS)");
            o.Pair(T("Command rate"), machine.CommandLine);
            if (uses > 0 && speed > 0)
                o.Pair(T("Maximum bandwidth"),
                    T("{0} GB/s in theory, {1} channels together", (uses * speed * 8 / 1000.0).ToString("0.0"), uses));
            if (ch.Count > 0 && ch[0].Millivolts > 0)
                o.Pair(T("Voltage"), (ch[0].Millivolts / 1000.0).ToString("0.00") + " V");
            if (machine.IsReading)
                o.Paragraph(T("Reading the timings with CPU-Z. Takes up to a minute."));
            else if (machine.CpuZError != null)
                o.Paragraph(machine.CpuZError, Theme.Amber);
            else if (machine.CurrentTimings == null)
                o.Paragraph(T("Windows does not report the timings in use. {0}",
                        has ? T("This program reads them through CPU-Z by itself, shortly after it opens and with no game running.")
                            : T("Only a program with its own driver can read them.")));
            else
                o.Paragraph(T("Timings read by CPU-Z on {0}. They are read automatically once each time the PC starts.",
                        machine.CpuZReadAt.ToString("dd/MM HH:mm")));
            if (uses > 0 && uses < max)
                o.Paragraph(T("There are {0}{1}. Filling them all makes the memory faster.", max - uses,
                        max - uses == 1 ? T(" empty channel") : T(" empty channels")), Theme.Amber);
        }

        private void AddMemoryRatings(List<MemoryModule> ch, DetailsList o, int speed, int ratedSpeed, string kind)
        {
            o.Heading(T("Module ratings"));
            o.Pair(T("Speed|frequency"), ratedSpeed > 0 ? kind + "-" + ratedSpeed : null);
            string partTimings = ch.Count > 0 ? MachineInfo.TimingsFromPartNumber(ch[0]) : null,
                standard = partTimings ?? machine.SpdTimings, common = MachineInfo.JedecTimings(kind, speed);
            o.Pair(T("Timings"), standard != null
                ? standard + (partTimings != null ? T(", from the part number") : T(", stored in the module (JEDEC)"))
                : common != null
                ? T("{0}, usual JEDEC value for {1}-{2}", common, kind, speed)
                : null);
            o.Pair(T("XMP profiles"),
                machine.Xmp.Count > 0
                    ? string.Join("\n", machine.Xmp.ToArray())
                    : machine.CpuZReadAt > DateTime.MinValue
                    ? T("None")
                    : null);
            if (machine.Jedec.Count > 0)
                o.Pair(T("Other speeds"), string.Join("\n", machine.Jedec.ToArray()));
            int cu, cp;
            if (machine.CurrentTimings != null && standard != null && int.TryParse(machine.CurrentTimings.Split('-')[0], out cu)
                && int.TryParse(standard.Split('-')[0], out cp) && cu != cp)
                o.Paragraph(cu < cp ? T("The timings in use are faster than rated. Someone tuned them in the BIOS, or it came that way. If the PC is stable, it is a gain.")
                        : T("The timings in use are slower than rated. You can fix this in the BIOS."));
            if (speed > 0 && ratedSpeed > speed)
                o.Paragraph(T("The modules support {0} but run at {1}. The limit may be the CPU or the BIOS.", ratedSpeed, speed));
        }

        private void ShowCpu(DrawerView v, bool isNew)
        {
            int c;
            int.TryParse(v.Part.Substring(3), out c);
            if (c >= engine.Cpu.SocketMasks.Count)
                return;
            ulong mk = engine.Cpu.SocketMasks[c];
            var o = new DetailsList();
            bool games = engine.Cpu.SocketMasks.Count > 1 && c == engine.GameSocket;
            Color color = games ? Theme.GameColor : Theme.AppColor;
            if (isNew)
                drawer.SetActions(new FlatButton(T("Show the memory"),
                    (s, e) => ShowView(new DrawerView { Part = "ram" + (hardware.Last.Ram.Exists(x => x.Cpu == c) ? c : -1),
                        Name = T("Memory") },
                        true)),
                    new FlatButton(T("Copy everything"), (s, e) => CopyToClipboard()));
            drawer.SetHeader("CPU" + c,
                (cpuName == "" ? "" : cpuName + ". ")
                    + (engine.Cpu.SocketMasks.Count < 2
                        ? T("The only one in this PC")
                        : games
                        ? T("For games")
                        : T("For Windows and apps")),
                null);
            var interrupts = AddCpuLoad(mk, o);
            ProcessorInfo pr;
            if (!processorInfos.TryGetValue(c, out pr))
                processorInfos[c] = pr = ProcessorInfo.Read(engine.Cpu, c);
            AddCpuSpeed(c, o, interrupts);
            AddCpuLanes(c, o, games, color);

            AddCpuIdentity(o, pr);
            AddCpuTopUsers(mk, o, color);
            drawerItems = o;
            drawer.SetItems(o, isNew);
        }

        /// <summary>Returns the time spent in interrupts, in percent of one core.</summary>
        private double AddCpuLoad(ulong mk, DetailsList o)
        {
            int nf = engine.Cpu.Cores.FindAll(x => (x & mk) != 0).Count, laneCount = Engine.CountBits(mk);
            double load = 0, interrupts = 0;
            for (int b = 0; b < 64; b++)
            {
                if ((mk & (1UL << b)) != 0)
                {
                    load += LoadOf(b);
                    interrupts += InterruptsOf(b);
                }
            }

            o.Heading(T("Now"));
            o.Pair(T("Load"), FormatPercent(load / Math.Max(1, laneCount)));
            o.Pair(T("Cores"), T("{0}{1} threads, {2} in Windows", nf > 0 ? T("{0} cores and ", nf) : "", laneCount,
                CpuTopology.FormatRange(mk)));

            return interrupts;
        }

        private void AddCpuSpeed(int c, DetailsList o, double interrupts)
        {
            if (cpuClock.Cpu == c && cpuClock.Average > 0)
            {
                o.Pair(T("Average speed"), cpuClock.Average.ToString("0.00") + " GHz");
                o.Pair(T("Fastest now"),
                    T("{0} GHz, and {1} GHz since this panel opened", cpuClock.Fastest.ToString("0.00"),
                        cpuClock.PeakSeen.ToString("0.00")));
            }
            else
                o.Pair(T("Speed"), T("Measuring"));
            if (interrupts > 0)
                o.Pair(T("Interrupts"), T("{0} core", (interrupts / 100).ToString("0.00")));
            var rm = hardware.Last.Ram.Find(x => x.Cpu == c);
            if (rm != null)
                o.Pair(T("Memory attached to it"), T("{0} of {1} GB", rm.Used.ToString("0"), rm.Total.ToString("0")));
        }

        // Lanes: one small square each.
        private void AddCpuLanes(int c, DetailsList o, bool games, Color color)
        {
            var l = machine.LanesOf(c);
            int s1 = 0;
            foreach (var x in l)
                s1 += x.Lanes;
            int total = machine.LanesPerCpu;
            o.Heading(T("PCI Express lanes"), s1 + (total > 0 ? T(" of {0} in use", total) : T(" in use")));
            if (total >= s1 && total > 0)
            {
                var d = new double[total];
                var d2 = new double[total];
                for (int i = 0; i < total; i++)
                {
                    d[i] = i < s1 ? 1 : 0;
                    d2[i] = games ? 1 : 0;
                }

                o.Grid(d, d2);
            }

            foreach (var x in l)
            {
                var g = engine.Gpus.Find(z => z.Name == x.Name && z.Cpu == c);
                int bus = g == null ? -1 : g.Bus;
                double bd = MachineInfo.Bandwidth(x.Lanes, x.Generation);
                o.Row(x.Name, MachineInfo.FormatGeneration(x.Generation) + (bd > 0 ? T(", up to {0} GB/s", bd.ToString("0.0")) : "")
                        + (x.SlotLanes > 0 ? T(", {0}-lane slot", x.SlotLanes) : ""), "x" + x.Lanes, g != null ? Theme.VideoColor : color,
                            onClick: g == null ? (Action)null : () => ShowView(new DrawerView { Part = "gpu" + bus, Name = x.Name }, true));
            }

            if (l.Count == 0)
                o.Paragraph(T("No PCI Express device attached directly to this CPU."));
            else if (total > s1)
                o.Paragraph(T("{0} free lanes. How many you can use depends on the motherboard's slots.", total - s1));
            if (machine.CpuPcieGeneration > 0)
                o.Pair(T("Highest generation"), MachineInfo.FormatGeneration(machine.CpuPcieGeneration));
            var cs = machine.Lanes.FindAll(x => x.IsChipset && (x.Cpu == c || x.Cpu < 0));
            if (cs.Count > 0)
            {
                o.Heading(T("Through the chipset"), T("These use no CPU lanes"));
                foreach (var x in cs)
                    o.Row(x.Name, MachineInfo.FormatGeneration(x.Generation), "x" + x.Lanes, Theme.Muted);
            }
        }

        private static void AddCpuIdentity(DetailsList o, ProcessorInfo pr)
        {
            o.Heading(T("Processor"));
            o.Pair(T("Model"), pr.Name);
            o.Pair(T("Code name"), pr.Codename == null ? null : pr.Codename + (pr.Process == "" ? "" : ", " + pr.Process));
            o.Pair(T("Base speed"), pr.BaseGhz > 0 ? pr.BaseGhz.ToString("0.00") + " GHz" : null);
            o.Pair(T("L1 cache"), pr.L1);
            o.Pair(T("L2 cache"), pr.L2);
            o.Pair(T("L3 cache"), pr.L3 == null ? null : T("{0}, shared by the cores", pr.L3));
            o.Pair(T("Virtualization"), pr.IsVirtualizationEnabled ? T("Enabled in the BIOS") : T("Disabled, or in use by Windows itself"));
            o.Pair(T("Signature"), pr.Signature);
            o.Pair(T("Microcode"), pr.Microcode);
            PcSummary.AddFeatures(o, pr);
        }

        // Who works most on it.
        private void AddCpuTopUsers(ulong mk, DetailsList o, Color color)
        {
            var md = CoreProfiler.Last;
            var sum = new Dictionary<uint, int>();
            foreach (var x in md.Cores)
            {
                if ((mk & (1UL << x.Key)) != 0)
                {
                    foreach (var a in x.Value)
                    {
                        int z;
                        sum.TryGetValue(a.Pid, out z);
                        sum[a.Pid] = z + a.N;
                    }
                }
            }

            var q = new List<KeyValuePair<uint, int>>(sum);
            q.Sort((a, b) => b.Value.CompareTo(a.Value));
            o.Heading(T("Top users of this CPU"), T("100% = one whole core"));
            int n = 0;
            foreach (var x in q)
            {
                double pc = x.Value * 100.0 / md.Base;
                if (pc < 0.3 || n >= 5)
                    break;
                var p = FindProcess(x.Key);
                if (p == null || x.Key == md.HelperPid)
                    continue;
                n++;
                uint pid = x.Key;
                o.Row(p.Title ?? p.Name, p.Name + ", PID " + pid, FormatPercent(pc), p.Role == ProcessRole.Game ? Theme.GameColor : color,
                    percent: pc, icon: p.Path ?? "", onClick: () => ShowView(new DrawerView { Pid = pid, Name = p.Name }, true));
            }

            if (n == 0)
                o.Paragraph(md.Cores.Count == 0 ? T("Measuring who is here.") : T("Almost idle in the last measurement."));
        }

        /// <summary>Devices attached to one processor, with the lanes each one uses.</summary>
        private void AddLanesOfCpu(DetailsList o, int cpu, Color color)
        {
            var lanes = machine.LanesOf(cpu);
            if (lanes.Count == 0)
                return;
            int used = 0;
            foreach (var x in lanes)
                used += x.Lanes;
            o.Heading(T("CPU{0} lanes", cpu), used + (machine.LanesPerCpu > 0 ? T(" of {0} in use", machine.LanesPerCpu) : T(" in use")));
            foreach (var x in lanes)
                o.Row(x.Name,
                    MachineInfo.FormatGeneration(x.Generation) + (x.SlotLanes > 0 ? T(", in a {0}-lane slot", x.SlotLanes) : ""),
                    "x" + x.Lanes, color);
        }

        private void ShowGpu(DrawerView v, bool isNew)
        {
            int bus;
            int.TryParse(v.Part.Substring(3), out bus);
            var g = engine.Gpus.Find(x => x.Bus == bus);
            if (g == null)
                return;
            GpuUsage u;
            hardware.Last.Gpus.TryGetValue(bus, out u);
            PcieLink e;
            machine.GpuLinks.TryGetValue(bus, out e);
            var o = new DetailsList();
            v.Name = g.Name;
            var ff = photos.GetRecord(g);
            bool hasPhoto = photos.GetPhoto(g) != null;
            string m1, m2, m3;
            bool canSearch = PhotoStore.TryParseModel(g.Name, out m1, out m2, out m3);
            SetGpuActions(isNew, g, ff, hasPhoto, canSearch);

            drawer.SetHeader(g.Name, g.Cpu >= 0 ? T("Attached to CPU{0}, {1}", g.Cpu, g.CpuSource) : g.CpuSource, null);
            o.Heading(T("Now"));
            o.Pair(T("Brand"), PhotoStore.BoardBrand(g));
            o.Pair("Driver", g.DriverVersion + (g.DriverDate == null ? "" : ", " + g.DriverDate));
            if (u != null)
            {
                o.Pair(T("Load"), FormatPercent(u.Load));
                o.Pair(T("Memory"), T("{0} of {1} GB", u.Vram.ToString("0.0"), (g.Memory / 1073741824.0).ToString("0")));
            }

            AddGpuLink(e, o);

            if (g.Cpu >= 0)
                AddLanesOfCpu(o, g.Cpu, Theme.VideoColor);
            for (int i = 0; i < engine.Cpu.SocketMasks.Count; i++)
            {
                if (i != g.Cpu)
                    AddLanesOfCpu(o, i, Theme.Muted);
            }

            var cs = machine.Lanes.FindAll(x => x.IsChipset);
            AddChipsetDevices(o, cs);
            o.Heading(T("Photo"));
            AddGpuPhoto(o, ff, hasPhoto, canSearch);
            drawer.SetItems(o, isNew);
        }

        private void AddGpuPhoto(DetailsList o, PhotoRecord ff, bool hasPhoto, bool canSearch)
        {
            if (photos.IsSearching)
                o.Paragraph(T("Looking for a photo of this model on Wikimedia Commons."));
            else if (ff.Source == "commons" && hasPhoto)
            {
                o.Row(ff.Title, ff.Author + ", " + ff.License + ", Wikimedia Commons", null, onClick: () =>
                {
                    if (ff.Page != null && ff.Page.StartsWith("https://commons.wikimedia.org/"))
                    {
                        try
                        {
                            Process.Start(ff.Page);
                        }
                        catch (Exception ignored)
                        {
                            Suppressed.Note(ignored);
                        }
                    }
                });
                o.Paragraph(T("{0}The background was removed by this program. Yours may be from another brand: use Another photo to switch.",
                        ff.IsSimilarModel ? T("There was no free photo of this exact model, so this is a similar one. ")
                            : T("Chosen automatically from the card's model. ")));
            }
            else
                o.Paragraph(hasPhoto ? T("Photo chosen by you.") : !canSearch ? T("Integrated or laptop graphics have no card photo.")
                        : ff.Source == "none" ? T("No free photo of this model was found. You can use your own.")
                        : ff.Source == "drawing" ? T("You chose the drawing.") : engine.Config.DownloadPhotos
                        ? T("No photo yet. Finding one needs internet.") : T("The internet search is turned off in Settings."));
            drawerItems = o;
        }

        private void SetGpuActions(bool isNew, GpuDevice g, PhotoRecord ff, bool hasPhoto, bool canSearch)
        {
            if (isNew)
            {
                var bt = new List<FlatButton>();
                if (canSearch)
                    bt.Add(new FlatButton(ff.Source == "commons" ? T("Another photo") : T("Find a photo"), (s, a) =>
                    {
                        bool another = photos.GetRecord(g).Source == "commons";
                        photos.Search(g, another);
                        UpdateDrawer(false);
                    }));
                bt.Add(new FlatButton(T("Use my own"), (s, a) => ChoosePhoto(g)));
                bt.Add(new FlatButton(T("Paste"), (s, a) =>
                {
                    try
                    {
                        var i = Clipboard.GetImage();
                        if (i == null)
                        {
                            MessageBox.Show(this, T("No image was copied."), Text);
                            return;
                        }

                        using (i)
                            SetOwnPhoto(g, i);
                    }
                    catch (Exception x)
                    {
                        MessageBox.Show(this, x.Message, Text);
                    }
                }));
                if (hasPhoto)
                    bt.Add(new FlatButton(T("No photo"), (s, a) =>
                    {
                        photos.UseDrawing(g);
                        UpdateDrawer(true);
                    }));
                bt.Add(new FlatButton(T("Copy everything"), (s, a) => CopyToClipboard()));
                drawer.SetActions(bt.ToArray());
            }
        }

        private static void AddGpuLink(PcieLink e, DetailsList o)
        {
            o.Heading(T("Link to the CPU"));
            if (e == null)
                o.Paragraph(T("Windows did not report this card's lanes."));
            else
            {
                o.Pair(T("Lanes in use"), e.Lanes + (e.SlotLanes > 0 ? T(" of the slot's {0}", e.SlotLanes) : ""),
                    e.Lanes < Math.Min(e.MaxLanes, e.SlotLanes > 0 ? e.SlotLanes : e.MaxLanes) ? Theme.Amber : Theme.Text);
                o.Pair(T("Speed"), e.Generation <= 0
                    ? T("Not reported")
                    : T("{0}, up to {1} GB/s each way", MachineInfo.FormatGeneration(e.Generation),
                        MachineInfo.Bandwidth(e.Lanes, e.Generation).ToString("0.0")));
                o.Pair(T("The card supports"), "x" + e.MaxLanes + ", " + MachineInfo.FormatGeneration(e.MaxGeneration));
                o.Pair(e.SlotLanes > 0 ? T("The slot offers") : T("The CPU supports"),
                    e.SlotLanes > 0 ? "x" + e.SlotLanes + ", " + MachineInfo.FormatGeneration(e.SlotGeneration) : e.CpuGeneration > 0
                        ? MachineInfo.FormatGeneration(e.CpuGeneration) : null);
                int ceiling = e.SlotGeneration > 0 ? e.SlotGeneration : e.CpuGeneration,
                    limit = ceiling > 0 ? Math.Min(e.MaxGeneration, ceiling) : e.MaxGeneration;
                if (e.Lanes < Math.Min(e.MaxLanes, e.SlotLanes > 0 ? e.SlotLanes : e.MaxLanes))
                    o.Paragraph(T("It uses fewer lanes than it could. Check that it is seated firmly and that no other slot shares its lanes."),
                        Theme.Amber);
                if (e.IsInternal || e.IsEstimated)
                    o.Paragraph(e.IsInternal && !e.IsEstimated
                            ? T("The card's driver did not report the link.")
                            : T("The lanes were read, but the speed is calculated: the most the card and the CPU support together."));
                else if (e.Generation > 0 && e.Generation < limit)
                    o.Paragraph(T("The link is below {0}. That is normal while the card is idle, to save power. Look again with a game open.",
                            MachineInfo.FormatGeneration(limit)));
                else if (e.MaxGeneration > limit)
                    o.Paragraph(T("The card supports {0}, but {1} goes up to {2}. It is already at this PC's maximum.",
                            MachineInfo.FormatGeneration(e.MaxGeneration), e.SlotGeneration > 0 ? T("this slot") : T("the CPU"),
                            MachineInfo.FormatGeneration(limit)));
            }
        }

        private static void AddChipsetDevices(DetailsList o, List<LaneUsage> cs)
        {
            if (cs.Count > 0)
            {
                o.Heading(T("Through the chipset"), T("These use no lanes of the CPUs"));
                foreach (var x in cs)
                    o.Row(x.Name, MachineInfo.FormatGeneration(x.Generation), "x" + x.Lanes, Theme.Muted);
            }
        }

        private void ChoosePhoto(GpuDevice g)
        {
            using (var d = new OpenFileDialog
            {
                Title = T("Photo of the {0}", g.Name),
                Filter = T("Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif")
            }

            )
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        using (var i = Image.FromFile(d.FileName))
                            SetOwnPhoto(g, i);
                    }
                    catch (Exception)
                    {
                        MessageBox.Show(this, T("Could not open that image. Use PNG or JPG."), Text);
                    }
                }
        }

        private void SetOwnPhoto(GpuDevice g, Image i)
        {
            photos.UseOwn(g, i);
            UpdateDrawer(true);
            UpdateMap(last);
        }
    }
}
