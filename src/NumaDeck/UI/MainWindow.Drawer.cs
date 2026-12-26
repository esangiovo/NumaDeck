using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        /// <summary>
        /// What the details drawer is showing.
        /// </summary>
        private class DrawerView
        {
            public int Cpu, Index;
            public int[] Threads;
            public uint Pid;
            public string Name, Driver, Part;
        } // Threads: core. Pid: process. Name only: program with several processes.

        private void LayoutDrawer()
        {
            int w = Math.Min(Px(560), Math.Max(Px(380), pageHost.Width * 45 / 100));
            drawer.SetBounds(pageHost.Width - w - Px(20), Px(6), w, pageHost.Height - Px(26));
        }

        private int[] ThreadsOfCore(int cpu, int i)
        {
            var l = engine.Cpu.Cores.FindAll(x => (x & engine.Cpu.SocketMasks[cpu]) != 0);
            if (l.Count == 0)
            {
                for (int b = 0; b < 64; b++)
                {
                    if ((engine.Cpu.SocketMasks[cpu] & (1UL << b)) != 0)
                        l.Add(1UL << b);
                }
            }

            if (i >= l.Count)
                return null;
            var r = new List<int>();
            for (int b = 0; b < 64; b++)
            {
                if ((l[i] & (1UL << b)) != 0)
                    r.Add(b);
            }

            return r.ToArray();
        }

        private double InterruptsOf(int lp)
        {
            int k = SortKey(lp);
            return k < last.Interrupts.Length ? last.Interrupts[k] : 0;
        }

        private void ShowView(DrawerView v, bool push)
        {
            if (!push)
                viewStack.Clear();
            viewStack.Add(v);
            processDetails = null;
            lastAutoMeasure = lastAutoMeasure == DateTime.MinValue ? lastAutoMeasure : DateTime.Now.AddSeconds(-20);
            UpdateDrawer(true);
            AutoMeasure();
        }

        private void ShowInProcesses(string name)
        {
            var l = last.Processes.FindAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (l.Count == 1)
                ShowView(new DrawerView { Pid = l[0].Pid, Name = name }, false);
            else
                ShowView(new DrawerView { Name = name }, false);
        }

        private void ShowSelectedDetails()
        {
            if (table.SelectedIndices.Count == 0 || table.SelectedIndices[0] >= lines.Count)
                return;
            var p = lines[table.SelectedIndices[0]];
            if (p.Pid != 0)
                ShowView(new DrawerView { Pid = p.Pid, Name = p.Name }, false);
        }

        private void UpdateDrawer(bool isNew)
        {
            var v = CurrentView;
            if (v == null)
            {
                bool existing = drawer.Visible;
                drawer.Visible = false;
                focusPid = 0;
                openCpu = -1;
                drawnView = null;
                if (existing && CurrentPage == 0)
                    UpdateMap(last);
                return;
            }

            isNew |= v != drawnView;
            drawnView = v;
            focusPid = v.Pid;
            int ca;
            openCpu = v.Part != null && v.Part.StartsWith("cpu") && int.TryParse(v.Part.Substring(3), out ca)
                && ca < engine.Cpu.SocketMasks.Count
                ? ca
                : -1;
            if (!drawer.Visible)
            {
                LayoutDrawer();
                drawer.Visible = true;
            }

            drawer.CanGoBack = viewStack.Count > 1;
            if (v.Part != null)
            {
                if (v.Part.StartsWith("ram"))
                    ShowMemory(v, isNew);
                else if (v.Part.StartsWith("cpu"))
                    ShowCpu(v, isNew);
                else
                    ShowGpu(v, isNew);
            }
            else if (v.Driver == "*")
                ShowInterrupts(v, isNew);
            else if (v.Driver != null)
                ShowDriver(v, isNew);
            else if (v.Threads != null)
                ShowCore(v, isNew);
            else if (v.Pid != 0)
                ShowProcess(v, isNew);
            else
                ShowProgram(v, isNew);
            if (isNew && CurrentPage == 0)
                UpdateMap(last);
        }

        private void ShowCore(DrawerView v, bool isNew)
        {
            var l = new DetailsList();
            var md = CoreProfiler.Last;
            bool isMeasured = md.Cores.Count > 0;
            double b = md.Base;
            Color color = v.Cpu == engine.GameSocket ? Theme.GameColor : Theme.AppColor;
            if (isNew)
                drawer.SetActions(new FlatButton(T("Show the whole CPU and its lanes"),
                    (s, e) => ShowView(new DrawerView { Part = "cpu" + v.Cpu, Name = "CPU" + v.Cpu }, true)));
            drawer.SetHeader(T("Core {0} of CPU{1}", v.Index, v.Cpu),
                T("In Windows: {0}. {1}", JoinNames(v.Threads), v.Cpu == engine.GameSocket ? T("Games CPU") : T("Windows and apps CPU")),
                null);
            l.Heading(T("Load over the last minutes"),
                v.Threads.Length > 1 ? T("Colored: {0}. Gray: {1}", v.Threads[0], v.Threads[1]) : null);
            l.Add(new DrawerItem { Kind = BlockKind.History,
                Values = coreHistory[v.Threads[0]] == null ? null : coreHistory[v.Threads[0]].ToArray(),
                Highlight = v.Threads.Length > 1 && coreHistory[v.Threads[1]] != null ? coreHistory[v.Threads[1]].ToArray() : null,
                Color = color });
            double largestInterrupt = 0;
            foreach (int lp in v.Threads)
            {
                double interrupts = InterruptsOf(lp);
                largestInterrupt = Math.Max(largestInterrupt, interrupts);
                l.Heading(T("Logical core {0}", lp), T("{0} in use{1}", FormatPercent(LoadOf(lp)),
                        interrupts >= 0.5 ? T(", {0} in interrupts", FormatPercent(interrupts)) : ""));
                AddCoreUsers(l, md, isMeasured, b, lp);
            }

            if (largestInterrupt >= 10)
                l.Paragraph(T("Interrupts are calls from the hardware, such as graphics card, network, USB and sound, answered by drivers. The driver in yellow with the highest percentage is the main suspect. Click it to see the devices it serves."),
                    Theme.Amber);
            if (isMeasured)
                l.Paragraph(T("Measured at {0}. Each core is sampled about a thousand times per second. The percentage is the share of those samples in which the process or driver was on it.",
                        md.When.ToString("HH:mm:ss")));
            drawerItems = l;
            drawer.SetItems(l, isNew);
        }

        private void AddCoreUsers(DetailsList l, Measurement md, bool isMeasured, double b, int lp)
        {
            var info = new Dictionary<uint, List<Sample>>();
            List<Sample> z;
            if (md.Cores.TryGetValue(lp, out z))
            {
                foreach (var a in z)
                {
                    List<Sample> k;
                    if (!info.TryGetValue(a.Pid, out k))
                        info[a.Pid] = k = new List<Sample>();
                    k.Add(a);
                }
            }

            var order = new List<KeyValuePair<uint, int>>();
            foreach (var x in info)
            {
                int s = 0;
                foreach (var a in x.Value)
                    s += a.N;
                order.Add(new KeyValuePair<uint, int>(x.Key, s));
            }

            order.Sort((p, q) => q.Value.CompareTo(p.Value));
            int n = 0;
            var here = new DetailsList();
            foreach (var x in order)
            {
                if (++n > 10)
                    break;
                var p = FindProcess(x.Key);
                uint pid = x.Key;
                bool isHelper = pid == md.HelperPid;
                string name = isHelper
                    ? T("This program's own measurement")
                    : p == null
                    ? T("Process that already closed")
                    : p.Title ?? p.Name;
                int threadsTable = info[pid].Count;
                here.Row(name, (isHelper ? "NumaDeck.exe, " : p == null ? "" : p.Name + ", ") + "PID " + pid + ", "
                        + (threadsTable == 1 ? T("1 thread") : T("{0} threads", threadsTable)), FormatPercent(x.Value * 100.0 / b),
                            p != null && p.Role == ProcessRole.Game ? Theme.GameColor : Theme.AppColor, percent: x.Value * 100.0 / b,
                            icon: p == null ? "" : p.Path ?? "", onClick: p == null || isHelper
                        ? (Action)null
                        : () => ShowView(new DrawerView { Pid = pid, Name = p.Name }, true));
            }

            Dictionary<string, int> dr;
            if (md.Drivers.TryGetValue(lp, out dr))
            {
                var d = new List<KeyValuePair<string, int>>(dr);
                d.Sort((p, q) => q.Value.CompareTo(p.Value));
                n = 0;
                foreach (var x in d)
                {
                    if (++n > 6 || x.Value * 100.0 / b < 0.1 && n > 2)
                        break;
                    string which = x.Key;
                    here.Row(ProcessDetails.DescribeDriver(x.Key), "Driver " + x.Key, FormatPercent(x.Value * 100.0 / b), Theme.Amber,
                        percent: x.Value * 100.0 / b, icon: "", onClick: () => ShowView(new DrawerView { Driver = which }, true));
                }
            }

            here.Sort((p, q) => q.Percent.CompareTo(p.Percent));
            int weak = 0;
            for (int i = 0; i < here.Count; i++)
            {
                if (i < 3 || i < 10 && here[i].Percent >= 0.3)
                    l.Add(here[i]);
                else
                    weak++;
            }

            if (weak > 0)
                l.Paragraph(T("And {0} more{1}", weak, weak == 1 ? T(" that barely used it.") : T(" that barely used it.|plural")));
            if (!isMeasured)
                l.Paragraph(T("Measuring who is here."));
            else if (order.Count == 0 && dr == null)
                l.Paragraph(T("Nobody worked here in the last measurement."));
        }

        // Every driver seen in the last measurement.
        private void ShowInterrupts(DrawerView v, bool isNew)
        {
            var md = CoreProfiler.Last;
            var l = new DetailsList();
            if (isNew)
                drawer.SetActions();
            drawer.SetHeader(T("Interrupts and drivers"), T("Calls from the hardware, such as graphics card, network, USB and sound"),
                null);
            var o = new List<KeyValuePair<string, double>>(md.ByDriver());
            o.Sort((a, b) => b.Value.CompareTo(a.Value));
            l.Heading(T("Drivers using the most CPU"), T("100% = one whole core"));
            int n = 0;
            foreach (var x in o)
            {
                if (++n > 25 || x.Value < 0.05 && n > 5)
                    break;
                string q = x.Key;
                l.Row(ProcessDetails.DescribeDriver(q), "Driver " + q, FormatPercent(x.Value), Theme.Amber, percent: x.Value, icon: "",
                    onClick: () => ShowView(new DrawerView { Driver = q }, true));
            }

            l.Paragraph(o.Count == 0 ? T("Measuring the drivers.")
                    : T("Click a driver to see the devices it serves. Measured at {0}.", md.When.ToString("HH:mm:ss")));
            drawerItems = l;
            drawer.SetItems(l, isNew);
        }

        private void ShowDriver(DrawerView v, bool isNew)
        {
            string name = v.Driver;
            v.Name = name;
            var md = CoreProfiler.Last;
            double b = md.Base;
            var f = driverDetails != null && driverDetails.Name == name ? driverDetails : null;
            var l = new DetailsList();
            drawer.SetHeader(ProcessDetails.DescribeDriver(name), "Driver " + name, "");
            SetDriverActions(isNew, name);
            var total = AddDriverLoad(name, md, b, l);
            var histogram = CoreProfiler.HistoryOf(name);
            if (histogram != null && histogram.Length > 1)
            {
                l.Heading(T("Use over the last measurements"), T("Top = one whole core"));
                l.Add(new DrawerItem { Kind = BlockKind.History, Values = histogram, Color = Theme.Amber });
            }

            // Devices.
            if (f == null)
                l.Paragraph(T("Looking for the devices that use this driver."));
            else
            {
                AddDriverDevices(f, l, total);
                AddDriverFile(f, l);
            }

            l.Paragraph(T("{0}Updates by itself while this panel is open.",
                    md.Drivers.Count == 0 ? "" : T("Measured at {0}. ", md.When.ToString("HH:mm:ss"))));
            drawerItems = l;
            drawer.SetItems(l, isNew);
            ReadDriverDetails(name, f);
        }

        private void SetDriverActions(bool isNew, string name)
        {
            if (isNew)
                drawer.SetActions(new FlatButton(T("Device Manager"), (s, e) =>
                {
                    try
                    {
                        Process.Start("devmgmt.msc");
                    }
                    catch (Exception ignored)
                    {
                        Suppressed.Note(ignored);
                    }
                }), new FlatButton(T("Open folder"), (s, e) =>
                {
                    if (driverDetails != null && driverDetails.Name == name && driverDetails.Path != null)
                    {
                        try
                        {
                            Process.Start("explorer.exe", "/select,\"" + driverDetails.Path + "\"");
                        }
                        catch (Exception ignored)
                        {
                            Suppressed.Note(ignored);
                        }
                    }
                }), new FlatButton(T("Copy everything"), (s, e) => CopyToClipboard()));
        }

        /// <summary>Returns the use of the driver, in percent of one core.</summary>
        private double AddDriverLoad(string name, Measurement md, double b, DetailsList l)
        {
            var d1 = new List<double>();
            var d2 = new List<double>();
            var where = new List<KeyValuePair<int, double>>();
            double total = 0;
            for (int i = 0; i < 64; i++)
            {
                if ((engine.Cpu.AllCores & (1UL << i)) == 0)
                    continue;
                double u = 0;
                Dictionary<string, int> dr;
                int c;
                if (md.Drivers.TryGetValue(i, out dr) && dr.TryGetValue(name, out c))
                    u = c * 100.0 / b;
                total += u;
                if (u > 0)
                    where.Add(new KeyValuePair<int, double>(i, u));
                d1.Add(u);
                d2.Add((engine.Cpu.SocketMasks[engine.GameSocket] & (1UL << i)) != 0 ? 1 : 0);
            }

            where.Sort((x, y) => y.Value.CompareTo(x.Value));
            l.Heading(T("Now"), T("100% = one whole core"));
            l.Pair(T("What it does"), DriverDetails.PurposeOf(name));
            l.Pair(T("Uses"), total <= 0 ? T("Nothing in the last measurement") : T("{0} of one core", FormatPercent(total)),
                total >= 25 ? Theme.Amber : Theme.Text);
            if (where.Count > 0)
                l.Pair(T("Mostly on core"),
                    string.Join(", ", where.GetRange(0,
                        Math.Min(4, where.Count)).ConvertAll(x => x.Key + " (" + FormatPercent(x.Value) + ")").ToArray()));
            l.Grid(d1.ToArray(), d2.ToArray());

            return total;
        }

        private void AddDriverDevices(DriverDetails f, DetailsList l, double total)
        {
            int link = f.Devices.FindAll(x => x.IsStarted).Count, idleControllers = 0;
            l.Heading(T("Devices it serves"), f.Devices.Count == 0
                    ? null
                    : link + (link == 1 ? T(" active") : T(" active|plural"))
                        + (f.Devices.Count > link ? T(", {0} not working", f.Devices.Count - link) : ""));
            int n = 0;
            foreach (var a in f.Devices)
            {
                var attached = new List<string>();
                a.CollectAttached(attached);
                if (f.IsLegacyUsb && a.IsStarted && attached.Count == 0)
                    idleControllers++;
                if (++n > 10)
                    continue;
                string id = a.Id;
                l.Row(a.Name, a.State + (a.Location == null ? "" : ", " + a.Location), a.IsStarted ? T("Active") : T("Inactive"),
                    a.IsStarted ? Theme.GameColor : Theme.Muted, icon: "", onClick: () => OpenDeviceProperties(id));
                l.Pair(T("Interrupt"), DriverDetails.DescribeInterrupt(a));
                if (attached.Count > 0)
                    l.Pair(T("Connected to it"),
                        string.Join(", ", attached.GetRange(0, Math.Min(8, attached.Count)).ToArray())
                            + (attached.Count > 8 ? T(" and {0} more", attached.Count - 8) : ""));
                else if (a.HasHub || f.IsLegacyUsb && a.IsStarted)
                    l.Pair(T("Connected to it"), T("Nothing, just the motherboard's internal hub"));
            }

            if (n > 10)
                l.Paragraph(T("And {0} more.", n - 10));
            l.Paragraph(n == 0 ? T("No device points directly to it. It is usually a part used by other drivers.")
                    : T("Click a device to open its properties in Windows, where you can disable it, enable it or change its driver."));
            if (total >= 25 && idleControllers > 0)
                l.Paragraph(T("It uses CPU {0} nothing connected. To test, {1} and see if the chart drops. The USB ports attached to it stop working until you enable it again.",
                        idleControllers == 1 ? T("on a controller that has") : T("on {0} controllers that have", idleControllers),
                        idleControllers == 1 ? T("disable that controller") : T("disable them one at a time")), Theme.Amber);
            else if (total >= 25)
                l.Paragraph(T("That is a lot for a driver. It can be normal with a game or a file copy. With the PC idle, look for a newer driver or test without the device."),
                    Theme.Amber);
        }

        private static void AddDriverFile(DriverDetails f, DetailsList l)
        {
            l.Heading(T("Who it is"));
            l.Pair(T("Company"), f.Company);
            l.Pair(T("Product"), f.Product);
            l.Pair(T("File version"), f.Version);
            l.Pair(T("Driver package"),
                f.PackageVersion == null
                    ? null
                    : f.PackageVersion + (f.PackageDate == null ? "" : T(", from {0}", f.PackageDate))
                        + (f.Provider == null ? "" : ", " + f.Provider));
            l.Pair(T("File"), f.Path ?? T("Not found"));
            if (f.Size > 0)
                l.Pair(T("Size and date"), FormatMegabytes(f.Size / 1048576.0) + ", " + f.FileDate.ToString("dd/MM/yyyy"));
            l.Pair(T("Service"), f.Service == null ? null : f.Service + (f.ServiceName == null ? "" : " (" + f.ServiceName + ")"));
            l.Pair(T("Starts"), f.StartMode);
            l.Pair(T("In memory"), f.IsLoaded ? T("Yes") : T("No, Windows has unloaded it"));
        }

        /// <summary>Reads the slow part in the background and shows it when it arrives.</summary>
        private void ReadDriverDetails(string name, DriverDetails f)
        {
            if (loadingDriver || f != null && (DateTime.Now - f.When).TotalSeconds < 5)
                return;
            loadingDriver = true;
            ThreadPool.QueueUserWorkItem(x =>
            {
                DriverDetails n = null;
                try
                {
                    n = DriverDetails.Read(name, f);
                }
                catch (Exception e)
                {
                    engine.Log.Add(LogKind.Error, T("Driver details: {0}", e.Message));
                }

                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        loadingDriver = false;
                        if (CurrentView == null || CurrentView.Driver != name)
                        {
                            if (CurrentView != null && CurrentView.Driver != null)
                                UpdateDrawer(false);
                            return;
                        }

                        if (n == null)
                            return;
                        bool first = f == null;
                        driverDetails = n;
                        if (first)
                            UpdateDrawer(false);
                    }));
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }
            });
        }

        // Windows' own properties window; changes nothing.
        private void OpenDeviceProperties(string id)
        {
            try
            {
                Process.Start("rundll32.exe", "devmgr.dll,DeviceProperties_RunDLL /DeviceID \"" + id + "\"");
            }
            catch (Exception e)
            {
                engine.Log.Add(LogKind.Error, e.Message);
            }
        }

        protected override void SetVisibleCore(bool v)
        {
            if (startHidden)
            {
                if (!IsHandleCreated)
                    CreateHandle();
                v = false;
            }

            base.SetVisibleCore(v);
            isShown = v;
        }
    }
}
