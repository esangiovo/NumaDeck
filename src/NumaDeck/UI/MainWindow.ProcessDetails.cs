using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        private TrackedProcess FindProcess(uint pid) => last.Processes.Find(p => p.Pid == pid);

        private void ShowProgram(DrawerView v, bool isNew)
        {
            var ps = last.Processes.FindAll(p => p.Name.Equals(v.Name, StringComparison.OrdinalIgnoreCase));
            if (ps.Count == 1)
            {
                v.Pid = ps[0].Pid;
                UpdateDrawer(true);
                return;
            }

            var l = new List<DrawerItem>();
            var le = hardware.Last;
            double cpu = 0;
            foreach (var p in ps)
                cpu += p.CpuPercent;
            string path = ps.Count > 0 ? ps[0].Path : null;
            if (isNew)
                drawer.SetActions(new FlatButton(T("Create rule"), (s, e) => OpenRuleEditor(v.Name, path)));
            drawer.SetHeader(ps.Count > 0 && ps[0].Title != null ? ps[0].Title : v.Name, T("{0}, {1} processes", v.Name, ps.Count),
                path ?? "");
            l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Processes of this program"),
                B = T("{0} of the PC in total", FormatPercent(cpu)) });
            ps.Sort((a, b) => b.CpuPercent.CompareTo(a.CpuPercent));
            foreach (var p in ps)
            {
                uint pid = p.Pid;
                Dictionary<int, double> g;
                double memory = 0;
                if (le.VramByPid.TryGetValue(pid, out g))
                {
                    foreach (var x in g.Values)
                        memory += x;
                }

                l.Add(new DrawerItem { Kind = BlockKind.Row, A = "PID " + pid,
                    B = AllowedCpuText(p) + ", " + SituationOf(p).ToLowerInvariant()
                        + (memory >= 1 ? T(", {0} of the card", FormatMegabytes(memory)) : ""),
                    C = FormatPercent(p.CpuPercent), Color = p.Role == ProcessRole.Game ? Theme.GameColor : Theme.AppColor,
                    OnClick = () => ShowView(new DrawerView { Pid = pid, Name = v.Name }, true) });
            }

            if (ps.Count == 0)
                l.Add(new DrawerItem { Kind = BlockKind.Text, A = T("This program was closed.") });
            drawerItems = l;
            drawer.SetItems(l, isNew);
        }

        private void ShowProcess(DrawerView v, bool isNew)
        {
            var p = FindProcess(v.Pid);
            if (p == null || !p.Name.Equals(v.Name, StringComparison.OrdinalIgnoreCase))
            {
                drawer.SetActions();
                drawer.SetHeader(v.Name, T("PID {0}, already closed", v.Pid), "");
                drawerItems = new List<DrawerItem>
                {
                    new DrawerItem
                    {
                        Kind = BlockKind.Text,
                        A = T("This process was closed.")
                    }
                };
                drawer.SetItems(drawerItems, isNew);
                return;
            }

            if (isNew)
            {
                bool isSystem = p.Role == ProcessRole.System;
                var b = new List<FlatButton>();
                if (!isSystem)
                    b.Add(new FlatButton(T("Create rule"), (s, e) => OpenRuleEditor(p.Name, p.Path)));
                if (p.Path != null)
                    b.Add(new FlatButton(T("Open folder"), (s, e) =>
                    {
                        try
                        {
                            Process.Start("explorer.exe", "/select,\"" + p.Path + "\"");
                        }
                        catch
                        {
                        }
                    }));
                b.Add(new FlatButton(T("Copy everything"), (s, e) => CopyToClipboard()));
                if (!isSystem && !p.Name.Equals("NumaDeck.exe", StringComparison.OrdinalIgnoreCase))
                    b.Add(new FlatButton(T("End process"), (s, e) => EndProcess(p)));
                drawer.SetActions(b.ToArray());
            }

            var md = CoreProfiler.Last;
            double bs = md.Base;
            var f = processDetails != null && processDetails.Pid == p.Pid ? processDetails : null;
            var l = new List<DrawerItem>();
            Action<string, string> pair = (a, b) =>
            {
                if (!string.IsNullOrEmpty(b))
                    l.Add(new DrawerItem { Kind = BlockKind.Pair, A = a, B = b });
            };
            drawer.SetHeader(p.Title ?? p.Name, p.Name + ", PID " + p.Pid, p.Path ?? "");
            // Now.
            var le = hardware.Last;
            Dictionary<int, double> gu, gm;
            double up = 0, mp = 0;
            if (le.GpuByPid.TryGetValue(p.Pid, out gu))
            {
                foreach (var x in gu.Values)
                    up = Math.Max(up, x);
            }

            if (le.VramByPid.TryGetValue(p.Pid, out gm))
            {
                foreach (var x in gm.Values)
                    mp += x;
            }

            int total = Engine.CountBits(engine.Cpu.AllCores);
            l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Now") });
            pair(T("Processor"),
                T("{0} of the PC, equal to {1} logical cores", FormatPercent(p.CpuPercent), (p.CpuPercent / 100 * total).ToString("0.0")));
            pair(T("Graphics card"),
                up < 0.05 && mp < 0.5 ? T("Not used") : FormatPercent(up) + (mp >= 0.5 ? T(", {0} of memory", FormatMegabytes(mp)) : ""));
            if (f != null)
            {
                pair("RAM", T("{0} in use, {1} private, peak of {2}", FormatMegabytes(f.Ram), FormatMegabytes(f.PrivateMemory),
                    FormatMegabytes(f.PeakRam)));
                pair(T("Read and write"),
                    T("{0}In total, {1} read and {2} written",
                        f.ReadRate < 0 ? "" : T("Reading {0}/s and writing {1}/s now. ", FormatMegabytes(f.ReadRate),
                            FormatMegabytes(f.WriteRate)),
                        FormatMegabytes(f.TotalRead), FormatMegabytes(f.TotalWritten)));
                if (f.Network >= 0)
                    pair(T("Network"), f.Network == 0
                        ? T("No open connections")
                        : f.Network == 1
                        ? T("1 open connection")
                        : T("{0} open connections", f.Network));
                pair(T("Threads"), T("{0} threads and {1} open Windows resources (handles)", f.Threads, f.Handles));
            }
            else
                pair("RAM", T("Reading"));
            // Where it runs.
            var byCore = new int[64];
            var ownerByThread = new Dictionary<uint, int[]>();
            int sum = 0;
            foreach (var x in md.Cores)
            {
                foreach (var a in x.Value)
                {
                    if (a.Pid == p.Pid)
                    {
                        byCore[x.Key] += a.N;
                        sum += a.N;
                        int[] t;
                        if (!ownerByThread.TryGetValue(a.Tid, out t))
                            ownerByThread[a.Tid] = t = new int[64];
                        t[x.Key] += a.N;
                    }
                }
            }

            var d1 = new List<double>();
            var d2 = new List<double>();
            int used = 0;
            for (int b = 0; b < 64; b++)
            {
                if ((engine.Cpu.AllCores & (1UL << b)) != 0)
                {
                    d1.Add(byCore[b]);
                    d2.Add((engine.Cpu.SocketMasks[engine.GameSocket] & (1UL << b)) != 0 ? 1 : 0);
                    if (byCore[b] > 0)
                        used++;
                }
            }

            l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Where it runs"),
                B = sum == 0 ? T("Idle in the last measurement") : T("Ran on {0} cores", used) });
            l.Add(new DrawerItem { Kind = BlockKind.CoreGrid, Values = d1.ToArray(), Highlight = d2.ToArray() });
            pair(T("May use"), p.AllowedMask == 0
                ? T("Not reported by Windows")
                : T("Cores {0}, {1}", CpuTopology.FormatRange(p.AllowedMask), AllowedCpuText(p)));
            pair(T("Status"), SituationOf(p) + ". " + p.Reason);
            // Threads.
            if (ownerByThread.Count > 0)
            {
                var o = new List<KeyValuePair<uint, int[]>>(ownerByThread);
                Func<int[], int> sm = t =>
                {
                    int s = 0;
                    foreach (int q in t)
                        s += q;
                    return s;
                };
                o.Sort((a, b) => sm(b.Value).CompareTo(sm(a.Value)));
                l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Busiest threads"), B = T("100% = one whole core") });
                for (int i = 0; i < o.Count && i < 12; i++)
                {
                    var t = o[i];
                    int largestVersion = 0;
                    for (int b = 1; b < 64; b++)
                    {
                        if (t.Value[b] > t.Value[largestVersion])
                            largestVersion = b;
                    }

                    string name;
                    if (f == null || !f.ThreadNames.TryGetValue(t.Key, out name))
                        name = T("Unnamed thread");
                    int s = sm(t.Value);
                    l.Add(new DrawerItem { Kind = BlockKind.Row, A = name, B = T("Number {0}, mostly on core {1}", t.Key, largestVersion),
                        C = FormatPercent(s * 100.0 / bs), Percent = s * 100.0 / bs,
                        Color = p.Role == ProcessRole.Game ? Theme.GameColor : Theme.AppColor });
                }
            }

            if (md.FocusPid == p.Pid && md.Modules.Count > 0)
            {
                var o = new List<KeyValuePair<string, int>>(md.Modules);
                o.Sort((a, b) => b.Value.CompareTo(a.Value));
                double s = 0;
                foreach (var x in o)
                    s += x.Value;
                l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Parts of the program that use CPU"), B = T("Of its own time") });
                for (int i = 0; i < o.Count && i < 8; i++)
                    l.Add(new DrawerItem { Kind = BlockKind.Row, A = o[i].Key,
                        B = o[i].Key.Equals(p.Name, StringComparison.OrdinalIgnoreCase) ? T("The program itself") : T("Library it loaded"),
                        C = FormatPercent(o[i].Value * 100 / s), Percent = o[i].Value * 100 / s, Color = Theme.Muted });
            }

            // Identity.
            l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Who it is") });
            if (f != null)
            {
                pair(T("Company"), f.Company);
                pair(T("Product"), f.Product);
                pair(T("Version"), f.Version);
            }

            pair(T("File"), p.Path ?? T("Not reported by Windows"));
            if (f != null)
            {
                pair(T("Command line"), f.CommandLine);
                pair(T("Windows services"), f.Services);
                pair(T("Opened by"), f.Parent);
                pair(T("User"), f.User == null ? null : f.User + (f.IsElevated ? T(", as administrator") : ""));
                if (f.StartedAt > DateTime.MinValue)
                {
                    var ha = DateTime.Now - f.StartedAt;
                    pair(T("Opened at"),
                        T("{0}, {1} ago", f.StartedAt.ToString("dd/MM HH:mm:ss"),
                            ha.TotalDays >= 1 ? (int)ha.TotalDays + " d " + ha.Hours + " h" : ha.TotalHours >= 1
                                ? (int)ha.TotalHours + " h " + ha.Minutes + " min" : (int)ha.TotalMinutes + " min"));
                }

                pair(T("CPU time"), T("{0} h {1} min {2} s since it opened", (int)f.CpuTime.TotalHours, f.CpuTime.Minutes,
                    f.CpuTime.Seconds));
                l.Add(new DrawerItem { Kind = BlockKind.Heading, A = T("Priorities") });
                pair(T("Processor"), f.Priority);
                pair(T("Disk"), f.Disk);
                pair(T("Memory"), f.Memory);
            }

            ProcessRule rg = p.Rule;
            pair(T("Rule"), rg == null ? T("None|feminine") : rg.Describe());
            l.Add(new DrawerItem { Kind = BlockKind.Text,
                A = T("Measured at {0}. Updates by itself while this panel is open.", md.When.ToString("HH:mm:ss")) });
            drawerItems = l;
            drawer.SetItems(l, isNew);
            if (loadingDetails || f != null && (DateTime.Now - f.ReadAt).TotalSeconds < 2.5)
                return;
            loadingDetails = true;
            var tids = new List<uint>(ownerByThread.Keys);
            uint which = p.Pid;
            string path = p.Path;
            ThreadPool.QueueUserWorkItem(x =>
            {
                ProcessDetails n = null;
                try
                {
                    n = ProcessDetails.Read(which, path, f, tids);
                }
                catch (Exception e)
                {
                    engine.Log.Add(LogKind.Error, T("Details: {0}", e.Message));
                }

                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        loadingDetails = false;
                        if (n == null || CurrentView == null || CurrentView.Pid != which)
                            return;
                        bool first = processDetails == null;
                        processDetails = n;
                        if (first)
                            UpdateDrawer(false);
                    }));
                }
                catch
                {
                }
            });
        }

        private void CopyToClipboard()
        {
            var sb = new System.Text.StringBuilder();
            var v = CurrentView;
            if (v != null)
                sb.AppendLine(v.Driver != null ? "Driver " + v.Driver : v.Part != null ? v.Name : v.Name + ", PID " + v.Pid);
            foreach (var p in drawerItems)
            {
                if (p.Kind == BlockKind.Heading)
                    sb.AppendLine().AppendLine(p.A + (p.B == null ? "" : " (" + p.B + ")"));
                else if (p.Kind == BlockKind.Pair)
                    sb.AppendLine("  " + p.A + ": " + p.B);
                else if (p.Kind == BlockKind.Row)
                    sb.AppendLine("  " + p.C + "  " + p.A + ", " + p.B);
            }

            try
            {
                Clipboard.SetText(sb.ToString());
            }
            catch
            {
            }
        }

        private void EndProcess(TrackedProcess p)
        {
            bool windowsPath = p.Path == null || Engine.IsInside(p.Path, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            if (MessageBox.Show(this,
                T("End {0} (PID {1})?\n\nUnsaved work in it is lost.{2}", p.Name, p.Pid,
                    windowsPath ? T("\n\nIt is part of Windows. The system may be unstable until you restart.") : ""),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            try
            {
                using (var x = Process.GetProcessById((int)p.Pid))
                {
                    if (!(x.ProcessName + ".exe").Equals(p.Name, StringComparison.OrdinalIgnoreCase))
                        return;
                    x.Kill();
                }

                engine.Log.Add(LogKind.General, T("You ended {0} (PID {1})", p.Name, p.Pid));
            }
            catch (Exception e)
            {
                MessageBox.Show(this, T("Windows did not allow ending it: {0}", e.Message), Text);
            }
        }
    }
}
