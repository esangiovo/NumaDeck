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
            var l = new List<DrawerItem>();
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
            l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Load over the last minutes"),
                B = v.Threads.Length > 1 ? T("Colored: {0}. Gray: {1}", v.Threads[0], v.Threads[1]) : null });
            l.Add(new DrawerItem { Kind = BlockKind.History,
                Values = coreHistory[v.Threads[0]] == null ? null : coreHistory[v.Threads[0]].ToArray(),
                Highlight = v.Threads.Length > 1 && coreHistory[v.Threads[1]] != null ? coreHistory[v.Threads[1]].ToArray() : null,
                Color = color });
            double largestInterrupt = 0;
            foreach (int lp in v.Threads)
            {
                double interrupts = InterruptsOf(lp);
                largestInterrupt = Math.Max(largestInterrupt, interrupts);
                l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Logical core {0}", lp),
                    B = T("{0} in use{1}", FormatPercent(LoadOf(lp)),
                        interrupts >= 0.5 ? T(", {0} in interrupts", FormatPercent(interrupts)) : "") });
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
                var here = new List<DrawerItem>();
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
                    here.Add(new DrawerItem { Kind = BlockKind.Row, A = name,
                        B = (isHelper ? "NumaDeck.exe, " : p == null ? "" : p.Name + ", ") + "PID " + pid + ", "
                            + (threadsTable == 1 ? T("1 thread") : T("{0} threads", threadsTable)),
                        C = FormatPercent(x.Value * 100.0 / b), Percent = x.Value * 100.0 / b,
                        Color = p != null && p.Role == ProcessRole.Game ? Theme.GameColor : Theme.AppColor,
                        Icon = p == null ? "" : p.Path ?? "",
                        OnClick = p == null || isHelper
                            ? (Action)null
                            : () => ShowView(new DrawerView { Pid = pid, Name = p.Name }, true) });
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
                        here.Add(new DrawerItem { Kind = BlockKind.Row, A = ProcessDetails.DescribeDriver(x.Key), B = "Driver " + x.Key,
                            C = FormatPercent(x.Value * 100.0 / b), Percent = x.Value * 100.0 / b, Color = Theme.Amber, Icon = "",
                            OnClick = () => ShowView(new DrawerView { Driver = which }, true) });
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
                    l.Add(new DrawerItem { Kind = BlockKind.Text,
                        A = T("And {0} more{1}", weak, weak == 1 ? T(" that barely used it.") : T(" that barely used it.|plural")) });
                if (!isMeasured)
                    l.Add(new DrawerItem { Kind = BlockKind.Text, A = T("Measuring who is here.") });
                else if (order.Count == 0 && dr == null)
                    l.Add(new DrawerItem { Kind = BlockKind.Text, A = T("Nobody worked here in the last measurement.") });
            }

            if (largestInterrupt >= 10)
                l.Add(new DrawerItem { Kind = BlockKind.Text,
                    A = T("Interrupts are calls from the hardware, such as graphics card, network, USB and sound, answered by drivers. The driver in yellow with the highest percentage is the main suspect. Click it to see the devices it serves."),
                    Color = Theme.Amber });
            if (isMeasured)
                l.Add(new DrawerItem { Kind = BlockKind.Text,
                    A = T("Measured at {0}. Each core is sampled about a thousand times per second. The percentage is the share of those samples in which the process or driver was on it.",
                        md.When.ToString("HH:mm:ss")) });
            drawerItems = l;
            drawer.SetItems(l, isNew);
        }

        // Every driver seen in the last measurement.
        private void ShowInterrupts(DrawerView v, bool isNew)
        {
            var md = CoreProfiler.Last;
            var l = new List<DrawerItem>();
            if (isNew)
                drawer.SetActions();
            drawer.SetHeader(T("Interrupts and drivers"), T("Calls from the hardware, such as graphics card, network, USB and sound"),
                null);
            var o = new List<KeyValuePair<string, double>>(md.ByDriver());
            o.Sort((a, b) => b.Value.CompareTo(a.Value));
            l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Drivers using the most CPU"), B = T("100% = one whole core") });
            int n = 0;
            foreach (var x in o)
            {
                if (++n > 25 || x.Value < 0.05 && n > 5)
                    break;
                string q = x.Key;
                l.Add(new DrawerItem { Kind = BlockKind.Row, A = ProcessDetails.DescribeDriver(q), B = "Driver " + q,
                    C = FormatPercent(x.Value), Percent = x.Value, Color = Theme.Amber, Icon = "",
                    OnClick = () => ShowView(new DrawerView { Driver = q }, true) });
            }

            l.Add(new DrawerItem { Kind = BlockKind.Text,
                A = o.Count == 0 ? T("Measuring the drivers.")
                    : T("Click a driver to see the devices it serves. Measured at {0}.", md.When.ToString("HH:mm:ss")) });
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
            var l = new List<DrawerItem>();
            Action<string, string> pair = (x, y) =>
            {
                if (!string.IsNullOrEmpty(y))
                    l.Add(new DrawerItem { Kind = BlockKind.Pair, A = x, B = y });
            };
            drawer.SetHeader(ProcessDetails.DescribeDriver(name), "Driver " + name, "");
            if (isNew)
                drawer.SetActions(new FlatButton(T("Device Manager"), (s, e) =>
                {
                    try
                    {
                        Process.Start("devmgmt.msc");
                    }
                    catch
                    {
                    }
                }), new FlatButton(T("Open folder"), (s, e) =>
                {
                    if (driverDetails != null && driverDetails.Name == name && driverDetails.Path != null)
                    {
                        try
                        {
                            Process.Start("explorer.exe", "/select,\"" + driverDetails.Path + "\"");
                        }
                        catch
                        {
                        }
                    }
                }), new FlatButton(T("Copy everything"), (s, e) => CopyToClipboard()));
            // Now.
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
            l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Now"), B = T("100% = one whole core") });
            pair(T("What it does"), DriverDetails.PurposeOf(name));
            l.Add(new DrawerItem { Kind = BlockKind.Pair, A = T("Uses"),
                B = total <= 0 ? T("Nothing in the last measurement") : T("{0} of one core", FormatPercent(total)),
                Color = total >= 25 ? Theme.Amber : Theme.Text });
            if (where.Count > 0)
                pair(T("Mostly on core"),
                    string.Join(", ", where.GetRange(0,
                        Math.Min(4, where.Count)).ConvertAll(x => x.Key + " (" + FormatPercent(x.Value) + ")").ToArray()));
            l.Add(new DrawerItem { Kind = BlockKind.CoreGrid, Values = d1.ToArray(), Highlight = d2.ToArray() });
            var histogram = CoreProfiler.HistoryOf(name);
            if (histogram != null && histogram.Length > 1)
            {
                l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Use over the last measurements"), B = T("Top = one whole core") });
                l.Add(new DrawerItem { Kind = BlockKind.History, Values = histogram, Color = Theme.Amber });
            }

            // Devices.
            if (f == null)
                l.Add(new DrawerItem { Kind = BlockKind.Text, A = T("Looking for the devices that use this driver.") });
            else
            {
                int link = f.Devices.FindAll(x => x.IsStarted).Count, idleControllers = 0;
                l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Devices it serves"),
                    B = f.Devices.Count == 0
                        ? null
                        : link + (link == 1 ? T(" active") : T(" active|plural"))
                            + (f.Devices.Count > link ? T(", {0} not working", f.Devices.Count - link) : "") });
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
                    l.Add(new DrawerItem { Kind = BlockKind.Row, A = a.Name, B = a.State + (a.Location == null ? "" : ", " + a.Location),
                        C = a.IsStarted ? T("Active") : T("Inactive"), Color = a.IsStarted ? Theme.GameColor : Theme.Muted, Icon = "",
                        OnClick = () => OpenDeviceProperties(id) });
                    pair(T("Interrupt"), DriverDetails.DescribeInterrupt(a));
                    if (attached.Count > 0)
                        pair(T("Connected to it"),
                            string.Join(", ", attached.GetRange(0, Math.Min(8, attached.Count)).ToArray())
                                + (attached.Count > 8 ? T(" and {0} more", attached.Count - 8) : ""));
                    else if (a.HasHub || f.IsLegacyUsb && a.IsStarted)
                        pair(T("Connected to it"), T("Nothing, just the motherboard's internal hub"));
                }

                if (n > 10)
                    l.Add(new DrawerItem { Kind = BlockKind.Text, A = T("And {0} more.", n - 10) });
                l.Add(new DrawerItem { Kind = BlockKind.Text,
                    A = n == 0 ? T("No device points directly to it. It is usually a part used by other drivers.")
                        : T("Click a device to open its properties in Windows, where you can disable it, enable it or change its driver.") });
                if (total >= 25 && idleControllers > 0)
                    l.Add(new DrawerItem { Kind = BlockKind.Text, Color = Theme.Amber,
                        A = T("It uses CPU {0} nothing connected. To test, {1} and see if the chart drops. The USB ports attached to it stop working until you enable it again.",
                            idleControllers == 1 ? T("on a controller that has") : T("on {0} controllers that have", idleControllers),
                            idleControllers == 1 ? T("disable that controller") : T("disable them one at a time")) });
                else if (total >= 25)
                    l.Add(new DrawerItem { Kind = BlockKind.Text, Color = Theme.Amber,
                        A = T("That is a lot for a driver. It can be normal with a game or a file copy. With the PC idle, look for a newer driver or test without the device.") });
                l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Who it is") });
                pair(T("Company"), f.Company);
                pair(T("Product"), f.Product);
                pair(T("File version"), f.Version);
                pair(T("Driver package"),
                    f.PackageVersion == null
                        ? null
                        : f.PackageVersion + (f.PackageDate == null ? "" : T(", from {0}", f.PackageDate))
                            + (f.Provider == null ? "" : ", " + f.Provider));
                pair(T("File"), f.Path ?? T("Not found"));
                if (f.Size > 0)
                    pair(T("Size and date"), FormatMegabytes(f.Size / 1048576.0) + ", " + f.FileDate.ToString("dd/MM/yyyy"));
                pair(T("Service"), f.Service == null ? null : f.Service + (f.ServiceName == null ? "" : " (" + f.ServiceName + ")"));
                pair(T("Starts"), f.StartMode);
                pair(T("In memory"), f.IsLoaded ? T("Yes") : T("No, Windows has unloaded it"));
            }

            l.Add(new DrawerItem { Kind = BlockKind.Text,
                A = T("{0}Updates by itself while this panel is open.",
                    md.Drivers.Count == 0 ? "" : T("Measured at {0}. ", md.When.ToString("HH:mm:ss"))) });
            drawerItems = l;
            drawer.SetItems(l, isNew);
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
                catch
                {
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
