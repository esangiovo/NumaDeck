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

            var l = new DetailsList();
            var le = hardware.Last;
            double cpu = 0;
            foreach (var p in ps)
                cpu += p.CpuPercent;
            string path = ps.Count > 0 ? ps[0].Path : null;
            if (isNew)
                drawer.SetActions(new FlatButton(T("Create rule"), (s, e) => OpenRuleEditor(v.Name, path)));
            drawer.SetHeader(ps.Count > 0 && ps[0].Title != null ? ps[0].Title : v.Name, T("{0}, {1} processes", v.Name, ps.Count),
                path ?? "");
            l.Heading(T("Processes of this program"), T("{0} of the PC in total", FormatPercent(cpu)));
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

                l.Row("PID " + pid, AllowedCpuText(p) + ", " + SituationOf(p).ToLowerInvariant()
                        + (memory >= 1 ? T(", {0} of the card", FormatMegabytes(memory)) : ""), FormatPercent(p.CpuPercent),
                            p.Role == ProcessRole.Game ? Theme.GameColor : Theme.AppColor,
                            onClick: () => ShowView(new DrawerView { Pid = pid, Name = v.Name }, true));
            }

            if (ps.Count == 0)
                l.Paragraph(T("This program was closed."));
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

            SetProcessActions(isNew, p);

            var md = CoreProfiler.Last;
            double bs = md.Base;
            var f = processDetails != null && processDetails.Pid == p.Pid ? processDetails : null;
            var l = new DetailsList();
            drawer.SetHeader(p.Title ?? p.Name, p.Name + ", PID " + p.Pid, p.Path ?? "");
            AddProcessLoad(p, f, l);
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

            AddProcessCores(p, l, byCore, sum);
            AddProcessThreads(p, bs, f, l, ownerByThread);

            AddProcessModules(p, md, l);

            AddProcessIdentity(p, f, l);
            l.Paragraph(T("Measured at {0}. Updates by itself while this panel is open.", md.When.ToString("HH:mm:ss")));
            drawerItems = l;
            drawer.SetItems(l, isNew);
            ReadProcessDetails(p, f, ownerByThread);
        }

        private void SetProcessActions(bool isNew, TrackedProcess p)
        {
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
                        catch (Exception ignored)
                        {
                            Suppressed.Note(ignored);
                        }
                    }));
                b.Add(new FlatButton(T("Copy everything"), (s, e) => CopyToClipboard()));
                if (!isSystem && !p.Name.Equals("NumaDeck.exe", StringComparison.OrdinalIgnoreCase))
                    b.Add(new FlatButton(T("End process"), (s, e) => EndProcess(p)));
                drawer.SetActions(b.ToArray());
            }
        }

        // Now.
        private void AddProcessLoad(TrackedProcess p, ProcessDetails f, DetailsList l)
        {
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
            l.Heading(T("Now"));
            l.Pair(T("Processor"),
                T("{0} of the PC, equal to {1} logical cores", FormatPercent(p.CpuPercent), (p.CpuPercent / 100 * total).ToString("0.0")));
            l.Pair(T("Graphics card"),
                up < 0.05 && mp < 0.5 ? T("Not used") : FormatPercent(up) + (mp >= 0.5 ? T(", {0} of memory", FormatMegabytes(mp)) : ""));
            if (f != null)
            {
                l.Pair("RAM", T("{0} in use, {1} private, peak of {2}", FormatMegabytes(f.Ram), FormatMegabytes(f.PrivateMemory),
                    FormatMegabytes(f.PeakRam)));
                l.Pair(T("Read and write"),
                    T("{0}In total, {1} read and {2} written",
                        f.ReadRate < 0 ? "" : T("Reading {0}/s and writing {1}/s now. ", FormatMegabytes(f.ReadRate),
                            FormatMegabytes(f.WriteRate)),
                        FormatMegabytes(f.TotalRead), FormatMegabytes(f.TotalWritten)));
                if (f.Network >= 0)
                    l.Pair(T("Network"), f.Network == 0
                        ? T("No open connections")
                        : f.Network == 1
                        ? T("1 open connection")
                        : T("{0} open connections", f.Network));
                l.Pair(T("Threads"), T("{0} threads and {1} open Windows resources (handles)", f.Threads, f.Handles));
            }
            else
                l.Pair("RAM", T("Reading"));
        }

        private void AddProcessCores(TrackedProcess p, DetailsList l, int[] byCore, int sum)
        {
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

            l.Heading(T("Where it runs"), sum == 0 ? T("Idle in the last measurement") : T("Ran on {0} cores", used));
            l.Grid(d1.ToArray(), d2.ToArray());
            l.Pair(T("May use"), p.AllowedMask == 0
                ? T("Not reported by Windows")
                : T("Cores {0}, {1}", CpuTopology.FormatRange(p.AllowedMask), AllowedCpuText(p)));
            l.Pair(T("Status"), SituationOf(p) + ". " + p.Reason);
        }

        // Threads.
        private static void AddProcessThreads(TrackedProcess p, double bs, ProcessDetails f, DetailsList l,
            Dictionary<uint, int[]> ownerByThread)
        {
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
                l.Heading(T("Busiest threads"), T("100% = one whole core"));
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
                    l.Row(name, T("Number {0}, mostly on core {1}", t.Key, largestVersion), FormatPercent(s * 100.0 / bs),
                        p.Role == ProcessRole.Game ? Theme.GameColor : Theme.AppColor, percent: s * 100.0 / bs);
                }
            }
        }

        private static void AddProcessModules(TrackedProcess p, Measurement md, DetailsList l)
        {
            if (md.FocusPid == p.Pid && md.Modules.Count > 0)
            {
                var o = new List<KeyValuePair<string, int>>(md.Modules);
                o.Sort((a, b) => b.Value.CompareTo(a.Value));
                double s = 0;
                foreach (var x in o)
                    s += x.Value;
                l.Heading(T("Parts of the program that use CPU"), T("Of its own time"));
                for (int i = 0; i < o.Count && i < 8; i++)
                    l.Row(o[i].Key, o[i].Key.Equals(p.Name, StringComparison.OrdinalIgnoreCase) ? T("The program itself")
                        : T("Library it loaded"),
                        FormatPercent(o[i].Value * 100 / s), Theme.Muted, percent: o[i].Value * 100 / s);
            }
        }

        // Identity.
        private static void AddProcessIdentity(TrackedProcess p, ProcessDetails f, DetailsList l)
        {
            l.Heading(T("Who it is"));
            if (f != null)
            {
                l.Pair(T("Company"), f.Company);
                l.Pair(T("Product"), f.Product);
                l.Pair(T("Version"), f.Version);
            }

            l.Pair(T("File"), p.Path ?? T("Not reported by Windows"));
            if (f != null)
            {
                l.Pair(T("Command line"), f.CommandLine);
                l.Pair(T("Windows services"), f.Services);
                l.Pair(T("Opened by"), f.Parent);
                l.Pair(T("User"), f.User == null ? null : f.User + (f.IsElevated ? T(", as administrator") : ""));
                if (f.StartedAt > DateTime.MinValue)
                {
                    var ha = DateTime.Now - f.StartedAt;
                    l.Pair(T("Opened at"),
                        T("{0}, {1} ago", f.StartedAt.ToString("dd/MM HH:mm:ss"),
                            ha.TotalDays >= 1 ? (int)ha.TotalDays + " d " + ha.Hours + " h" : ha.TotalHours >= 1
                                ? (int)ha.TotalHours + " h " + ha.Minutes + " min" : (int)ha.TotalMinutes + " min"));
                }

                l.Pair(T("CPU time"), T("{0} h {1} min {2} s since it opened", (int)f.CpuTime.TotalHours, f.CpuTime.Minutes,
                    f.CpuTime.Seconds));
                l.Heading(T("Priorities"));
                l.Pair(T("Processor"), f.Priority);
                l.Pair(T("Disk"), f.Disk);
                l.Pair(T("Memory"), f.Memory);
            }

            ProcessRule rg = p.Rule;
            l.Pair(T("Rule"), rg == null ? T("None|feminine") : rg.Describe());
        }

        /// <summary>Reads the slow part in the background and shows it when it arrives.</summary>
        private void ReadProcessDetails(TrackedProcess p, ProcessDetails f, Dictionary<uint, int[]> ownerByThread)
        {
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
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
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
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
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
