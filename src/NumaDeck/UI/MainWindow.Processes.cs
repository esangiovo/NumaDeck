using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        private int SortKey(int lp)
        {
            int k = 0;
            for (int b = 0; b < lp; b++)
            {
                if ((engine.Cpu.AllCores & (1UL << b)) != 0)
                    k++;
            }

            return k;
        }

        private void BuildProcessesPage(Panel t)
        {
            searchBox = new TextBox
            {
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Panel,
                ForeColor = Theme.Text,
                Font = Theme.MediumFont
            };
            var rb = AddLabel(Theme.NormalFont, Theme.Muted);
            rb.Text = T("Search");
            table = new DarkTable(T("Process"), 230, "PID", 70, T("May run on"), 150, T("Status"), 130, T("PC use"), 90, T("Measured"),
                170, T("Reason"), 260);
            t.Controls.AddRange(new Control[] { rb, searchBox, table });
            string[] n =
            {
                T("All"),
                T("Games"),
                T("Misplaced"),
                T("Protected|plural")
            };
            for (int i = 0; i < n.Length; i++)
            {
                int q = i;
                var b = new FlatButton(n[i], (s, e) => ApplyFilter(q))
                {
                    IsActive = i == 0,
                    IsTab = true
                };
                filterButtons.Add(b);
                t.Controls.Add(b);
            }

            var report = new FlatButton(T("Save report"), (s, e) =>
            {
                SaveReport();
                WindowsShell.Show(Path.Combine(folder, "report.txt"));
            });
            t.Controls.Add(report);
            t.Resize += (s, e) =>
            {
                rb.SetBounds(0, Px(6), Px(52), Px(34));
                searchBox.SetBounds(Px(56), Px(8), Px(230), Px(30));
                int x = Px(300);
                foreach (var b in filterButtons)
                {
                    b.Location = new Point(x, Px(6));
                    x += b.Width + Px(4);
                }

                report.Location = new Point(t.Width - report.Width, Px(6));
                table.SetBounds(0, Px(50), t.Width, t.Height - Px(50));
            };
            searchBox.TextChanged += (s, e) => UpdateTable();
            table.ColumnClick += (s, e) =>
            {
                if (sortColumn == e.Column)
                    sortDescending = !sortDescending;
                else
                {
                    sortColumn = e.Column;
                    sortDescending = e.Column == 4;
                }

                UpdateTable();
            };
            var mp = DarkMenu.Create();
            DarkMenu.AddItem(mp, T("Show process details"), ShowSelectedDetails);
            DarkMenu.AddItem(mp, T("Create or change this program's rule"), EditRuleOfSelected);
            table.ContextMenuStrip = mp;
            table.DoubleClick += (s, e) => ShowSelectedDetails();
            table.RetrieveVirtualItem += (s, e) =>
            {
                if (e.ItemIndex >= lines.Count)
                {
                    e.Item = new ListViewItem(new[] { "", "", "", "", "", "", "" });
                    return;
                }

                var p = lines[e.ItemIndex];
                string situation = SituationOf(p);
                var it = new ListViewItem(new[] { p.Name, p.Pid.ToString(), AllowedCpuText(p), situation,
                    p.CpuPercent < 0.05 ? "0%" : p.CpuPercent.ToString("0.0") + "%",
                    p.MeasuredCpu0 < 0 ? "" : p.MeasuredCpu0 + p.MeasuredCpu1 == 0 ? T("Stopped") : engine.Cpu.SocketMasks.Count == 1
                        ? T("Running")
                        : p.MeasuredCpu1 == 0 ? T("Only on CPU{0}", 0) : p.MeasuredCpu0 == 0 ? T("Only on CPU{0}", 1)
                        : HardwareMap.ShareOf(p.MeasuredCpu0, p.MeasuredCpu1, 0) + " CPU0 / "
                            + HardwareMap.ShareOf(p.MeasuredCpu0, p.MeasuredCpu1, 1) + " CPU1",
                    p.Reason })
                {
                    UseItemStyleForSubItems = false
                };
                for (int i = 0; i < it.SubItems.Count; i++)
                    it.SubItems[i].ForeColor = i == 0 ? (p.Role == ProcessRole.Game ? Theme.GameColor : Theme.Text) : i == 3
                        ? Theme.ColorOf(situation) : i == 2 ? Theme.Text : Theme.Muted;
                e.Item = it;
            };
        }

        private string AllowedCpuText(TrackedProcess p)
            => engine.Cpu.SocketMasks.Count == 1 ? "CPU0" : p.Placement == 0 || p.Placement == 1 ? T("Only CPU{0}", p.Placement)
                : p.Placement == 2 ? T("CPU0 and CPU1") : T("Not reported|windows");

        private string SituationOf(TrackedProcess p)
            => !engine.CanSplit ? (p.Role == ProcessRole.System ? T("Uses all") : T("Observing"))
                : p.Situation(engine.TargetSocket(p), last.IsLimiting);

        private void ApplyFilter(int q)
        {
            roleFilter = q;
            for (int i = 0; i < filterButtons.Count; i++)
            {
                filterButtons[i].IsActive = i == q;
                filterButtons[i].Invalidate();
            }

            UpdateTable();
        }

        private void UpdateTable()
        {
            string b = searchBox.Text.Trim();
            lines = last.Processes.FindAll(p =>
            {
                string s = SituationOf(p);
                if (roleFilter == 1 && p.Role != ProcessRole.Game || roleFilter == 2 && s != T("Misplaced") && s != T("Contested")
                    || roleFilter == 3 && s != T("Protected") && s != T("Blocked") && p.Role != ProcessRole.System)
                    return false;
                return b == "" || p.Name.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0 || p.Title != null
                    && p.Title.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0 || p.Pid.ToString() == b;
            });
            lines.Sort((x, y) =>
            {
                int c = sortColumn == 1 ? x.Pid.CompareTo(y.Pid) : sortColumn == 2 ? AllowedCpuText(x).CompareTo(AllowedCpuText(y))
                    : sortColumn == 3 ? SituationOf(x).CompareTo(SituationOf(y)) : sortColumn == 4 ? x.CpuPercent.CompareTo(y.CpuPercent)
                    : sortColumn == 5 ? (x.MeasuredCpu0 + x.MeasuredCpu1).CompareTo(y.MeasuredCpu0 + y.MeasuredCpu1) : sortColumn == 6
                    ? string.Compare(x.Reason, y.Reason) : 0;
                if (sortDescending)
                    c = -c;
                if (c == 0)
                    c = string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase) * (sortColumn == 0 && sortDescending ? -1 : 1);
                return c != 0 ? c : x.Pid.CompareTo(y.Pid);
            });
            if (table.VirtualListSize != lines.Count)
                table.VirtualListSize = lines.Count;
            table.Invalidate();
        }
    }
}
