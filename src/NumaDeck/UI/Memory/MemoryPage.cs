using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Memory page: how much RAM, graphics card memory and graphics card time each app uses now.
    /// </summary>
    internal class MemoryPage : Panel
    {
        private readonly UsageCards cards = new UsageCards(false) { Dock = DockStyle.Top };
        private readonly ItemTable<AppMemory> table = new ItemTable<AppMemory> { Dock = DockStyle.Fill };
        private readonly DetailsBar details = new DetailsBar();
        private readonly ToggleSwitch groupToggle = new ToggleSwitch(T("Add up the processes of each app"), true);
        private readonly Label summary = new Label
        {
            Font = Theme.NormalFont,
            ForeColor = Theme.Muted,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false
        };
        private List<GpuDevice> gpus = new List<GpuDevice>();
        private long largestRam = 1, largestVram = 1;
        private AppMemory shown;

        /// <summary>The user wants to end an app.</summary>
        public event Action<AppMemory> EndRequested = delegate
        {
        };

        /// <summary>The user wants to see one process in detail.</summary>
        public event Action<AppMemory> DetailsRequested = delegate
        {
        };

        /// <summary>The way of grouping changed, so the list must be read again.</summary>
        public event Action RefreshRequested = delegate
        {
        };

        public MemoryPage()
        {
            BackColor = Theme.Background;
            table.AddColumn(T("App"), 280, x => x.Name);
            table.AddColumn("RAM", 130, x => SizeFormat.Format(x.Ram), x => x.Ram, x => (double)x.Ram / largestRam, x => Theme.Text);
            table.AddColumn(T("Card memory"), 130, x => x.GpuBus < 0 ? "" : SizeFormat.Format(x.Vram), x => x.Vram,
                x => (double)x.Vram / largestVram, x => Theme.Text);
            table.AddColumn(T("RAM lent to the card"), 165, x => x.SharedVram == 0 ? "" : SizeFormat.Format(x.SharedVram), x => x.SharedVram);
            table.AddColumn(T("Card load"), 100, x => x.GpuBus < 0 ? "" : x.GpuPercent.ToString("0.0") + "%", x => x.GpuPercent,
                x => x.GpuPercent / 100);
            table.AddColumn(T("Processes"), 90, x => x.Pids.Count.ToString(), x => x.Pids.Count);
            table.AddColumn(T("Card"), 200, x => CardOf(x));
            table.IsSame = (a, b) => a.Key == b.Key;
            table.SortBy(1);
            table.SelectionChanged += Select;
            table.Activated += x => DetailsRequested(x);
            groupToggle.CheckedChanged += (s, e) => RefreshRequested();
            var toolbar = new Panel { Dock = DockStyle.Top, Height = Theme.Px(44), BackColor = Theme.Background };
            toolbar.Controls.Add(groupToggle);
            toolbar.Controls.Add(summary);
            toolbar.Resize += (s, e) =>
            {
                groupToggle.Location = new Point(0, Theme.Px(12));
                int x = groupToggle.Right + Theme.Px(16);
                summary.SetBounds(x, Theme.Px(8), Math.Max(10, toolbar.Width - x), Theme.Px(30));
            };
            cards.Height = cards.NeededHeight;
            Controls.Add(table);
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = Theme.Px(8), BackColor = Theme.Background });
            Controls.Add(details);
            Controls.Add(toolbar);
            Controls.Add(cards);
            Select(null);
        }

        public bool IsGrouped => groupToggle.Checked;

        public void Show(List<AppMemory> apps, SystemMemory ram, HardwareSnapshot hardware, List<GpuDevice> cardsOfPc)
        {
            gpus = cardsOfPc;
            ShowCards(ram, hardware);
            largestRam = largestVram = 1;
            long vram = 0;
            int onCard = 0;
            foreach (var a in apps)
            {
                largestRam = Math.Max(largestRam, a.Ram);
                largestVram = Math.Max(largestVram, a.Vram);
                vram += a.Vram;
                onCard += a.GpuBus >= 0 ? 1 : 0;
            }

            table.SetItems(apps);
            summary.Text = T("{0} in the list, {1} using the graphics card with {2}", apps.Count, onCard, SizeFormat.Format(vram));
        }

        private void ShowCards(SystemMemory ram, HardwareSnapshot hardware)
        {
            var list = new List<UsageCard>
            {
                new UsageCard
                {
                    Title = "RAM",
                    Value = ram.Total > 0 ? (ram.Used * 100.0 / ram.Total).ToString("0") + "%" : "",
                    Percent = ram.Total > 0 ? ram.Used * 100.0 / ram.Total : -1,
                    Detail = T("{0} in use of {1}, {2} reserved by programs", SizeFormat.Format(ram.Used), SizeFormat.Format(ram.Total),
                        SizeFormat.Format(ram.Committed))
                }
            };
            foreach (var g in gpus)
            {
                GpuUsage usage;
                if (!hardware.Gpus.TryGetValue(g.Bus, out usage))
                    continue;
                long used = (long)(usage.Vram * 1024 * 1024 * 1024);
                list.Add(new UsageCard
                {
                    Title = g.Name,
                    Value = T("{0} load", usage.Load.ToString("0") + "%"),
                    Percent = g.Memory > 0 ? used * 100.0 / g.Memory : -1,
                    Detail = T("{0} in use of {1}", SizeFormat.Format(used), SizeFormat.Format((long)g.Memory))
                });
            }

            cards.SetCards(list);
        }

        private string CardOf(AppMemory app)
        {
            var g = gpus.Find(x => x.Bus == app.GpuBus);
            return g == null ? "" : g.Name;
        }

        private void Select(AppMemory app)
        {
            if (app == null)
            {
                details.SetText(T("Choose an app"), T("Double click shows its details. Click a column title to sort."));
                details.SetButtons();
                shown = null;
                return;
            }

            details.SetText(app.Name, app.ExeName + (app.Pids.Count == 1 ? ", PID " + app.Pids[0] : T(", {0} processes", app.Pids.Count))
                + "\n" + (app.Path ?? T("Not reported by Windows")));
            // The list is read again every few seconds; new buttons each time would swallow clicks.
            if (shown != null && shown.Key == app.Key && shown.Pids.Count == app.Pids.Count)
                return;
            shown = app;
            var buttons = new List<FlatButton> { new FlatButton(T("Show details"), (s, e) => DetailsRequested(app)) };
            if (app.Path != null)
                buttons.Add(new FlatButton(T("Show in Explorer"), (s, e) => WindowsShell.Show(app.Path)));
            if (!app.IsSystem)
                buttons.Add(new FlatButton(T("End app"), (s, e) => EndRequested(app)));
            details.SetButtons(buttons.ToArray());
        }
    }
}
