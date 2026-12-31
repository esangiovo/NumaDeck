using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class HardwareMap
    {
        private static void DrawTraces(Graphics g, PointF a, PointF b, int n, Color k, bool vertical, int litCount = 99, float step = 0,
            float thickness = 1.3f)
        {
            float d = step > 0 ? step : Px(5);
            using (var litPen = new Pen(k, Math.Max(1, Theme.Scale * thickness)))
            using (var dimPen = new Pen(Theme.Raised, Math.Max(1, Theme.Scale * thickness)))
                for (int i = 0; i < n; i++)
                {
                    var p = i < litCount ? litPen : dimPen;
                    float o = (i - (n - 1) / 2f) * d;
                    var u = vertical ? new PointF(a.X + o, a.Y) : new PointF(a.X, a.Y + o);
                    var v = vertical ? new PointF(b.X + o, b.Y) : new PointF(b.X, b.Y + o);
                    if (vertical || Math.Abs(u.Y - v.Y) < 1)
                        g.DrawLine(p, u, v);
                    else
                    {
                        float mx = (u.X + v.X) / 2 + (u.Y < v.Y ? -o : o) * 0.5f;
                        g.DrawBezier(p, u, new PointF(mx, u.Y), new PointF(mx, v.Y), v);
                    }
                }
        }

        private static void DrawPins(Graphics g, Rectangle r, bool left, bool right, bool top, bool endpoint)
        {
            int p = Px(9), c = Px(4), a = Px(4);
            using (var b = new SolidBrush(Theme.Metal))
            {
                for (int y = r.Y + Px(14); y < r.Bottom - Px(14); y += p)
                {
                    if (left)
                        g.FillRectangle(b, r.X - c, y, c, a);
                    if (right)
                        g.FillRectangle(b, r.Right, y, c, a);
                }

                for (int x = r.X + Px(14); x < r.Right - Px(14); x += p)
                {
                    if (top)
                        g.FillRectangle(b, x, r.Y - c, a, c);
                    if (endpoint)
                        g.FillRectangle(b, x, r.Bottom, a, c);
                }
            }
        }

        private bool CloseTo(ProgramCard p)
        {
            for (int q = 0; q < scene.Gpus.Count; q++)
            {
                if (p.Memory[q] >= 0.5 && !scene.Gpus[q].IsVramConsistent)
                    return false;
            }

            return true;
        }

        private static void DrawLabel(Graphics g, string t, Font f, int x, int y, int w, int h, Color k, bool right)
        {
            Theme.DrawText(g, t, f, new Rectangle(x, y, w, h), k, (right ? Theme.RightAlign : Theme.LeftAlign) | TextFormatFlags.NoPadding);
        }

        private void PaintCpu(Graphics g, Rectangle r, CpuView v, int i)
        {
            Color k = ColorOfCpu(i);
            DrawPins(g, r, true, true, true, true);
            Theme.FillRounded(g, r, Px(8), Theme.Panel);
            using (var p = Theme.RoundedPath(r, Px(16)))
            using (var n = new Pen(Mix(Theme.Line, k, 0.5), Theme.Scale * 1.4f))
                g.DrawPath(n, p);
            int m = Px(16), width = r.Width - m * 2;
            string load = FormatPercent(v.Load);
            int lu = Theme.MeasureWidth(load, Theme.NumberFont) + Px(4);
            DrawLabel(g, v.Name, Theme.GpuFont, r.X + m, r.Y + Px(8), width - lu, Px(36), k, false);
            DrawLabel(g, load, Theme.NumberFont, r.X + m, r.Y + Px(8), width, Px(36), Theme.Text, true);
            int temperature = DrawTemperature(g, v.Temperature, r.X + m, r.Y + Px(42), width, Px(20));
            DrawLabel(g, v.Subtitle, Theme.SmallFont, r.X + m, r.Y + Px(42), width - temperature, Px(20), Theme.Muted, false);
            int cb = Px(72);
            if (v.SubtitleExtra != null && r.Height > Px(230))
            {
                DrawLabel(g, v.SubtitleExtra, Theme.SmallFont, r.X + m, r.Y + Px(61), width, Px(20), Theme.Muted, false);
                cb = Px(90);
            }

            var a = new Rectangle(r.X + m, r.Y + cb, width, r.Height - cb - m);
            int q = v.Cores.Count;
            if (q == 0 || a.Height < Px(20))
                return;
            int columns = 1;
            double best = 1e9;
            for (int t1 = 1; t1 <= q; t1++)
            {
                if (q % t1 != 0 && q > 3 && t1 != 1)
                    continue;
                double portion = (double)a.Width / t1 / ((double)a.Height / ((q + t1 - 1) / t1));
                double error = Math.Abs(Math.Log(portion / 1.25));
                if (error < best)
                {
                    best = error;
                    columns = t1;
                }
            }

            int row = (q + columns - 1) / columns;
            float gp = Px(5), tw = (a.Width - gp * (columns - 1)) / columns, th = (a.Height - gp * (row - 1)) / row;
            for (int j = 0; j < q; j++)
            {
                float x = a.X + (j % columns) * (tw + gp), y = a.Y + (j / columns) * (th + gp);
                int nt = v.Cores[j].Length;
                float lw = (tw - (nt - 1) * Px(2)) / nt;
                cells.Add(new CoreCell { Bounds = new RectangleF(x, y, tw, th), Cpu = i, Index = j });
                for (int z = 0; z < nt; z++)
                {
                    var fillRegion = new RectangleF(x + z * (lw + Px(2)), y, lw, th);
                    bool free = v.FreeCores[j][z];
                    double u = v.Cores[j][z] / 100;
                    using (var b = new SolidBrush(free ? Theme.Raised : Theme.Panel))
                        g.FillRectangle(b, fillRegion);
                    if (!free)
                    {
                        using (var n = new Pen(Theme.Raised))
                            g.DrawRectangle(n, fillRegion.X, fillRegion.Y, fillRegion.Width - 1, fillRegion.Height - 1);
                    }

                    if (u > 0.01)
                    {
                        float hh = (float)(fillRegion.Height * u);
                        using (var b = new SolidBrush(Mix(Mix(Theme.Raised, k, 0.45), k, u)))
                            g.FillRectangle(b, fillRegion.X, fillRegion.Bottom - hh, fillRegion.Width, hh);
                    }
                }

                bool selected = j < v.Lines.Count && Array.IndexOf(v.Lines[j], scene.SelectedCore) >= 0;
                if (selected || cells.Count - 1 == hoverCell)
                {
                    using (var n = new Pen(selected ? Color.White : Theme.Muted, Theme.Scale * 2))
                        g.DrawRectangle(n, x - Px(2), y - Px(2), tw + Px(3), th + Px(3));
                }
            }

            tipZones.Add(new KeyValuePair<Rectangle, string>(r,
                T("{0}: {1} in use\n{2}{3}{4}\n\nClick here to see the whole CPU and its lanes. Each square is a physical core: click one to see what runs on it.",
                    v.Name, load, v.Subtitle, v.SubtitleExtra == null ? "" : "\n" + v.SubtitleExtra, v.Tip)));
            hotspots.Add(new KeyValuePair<Rectangle, string>(r, "cpu" + i));
        }

        private void PaintRam(Graphics g, Rectangle r, NodeMemory v)
        {
            RamView view;
            scene.Modules.TryGetValue(v.Cpu, out view);
            int top = PaintRamText(g, r, v, view);
            PaintModules(g, Rectangle.FromLTRB(r.X, top + Px(9), r.Right, r.Bottom), view == null ? null : view.Modules, v,
                v.Cpu < 0 ? Theme.Muted : ColorOfCpu(v.Cpu));
            AddRamZone(r, v, view);
        }

        /// <summary>Name, amount in use and up to three lines of details. Returns where the text ends.</summary>
        private int PaintRamText(Graphics g, Rectangle r, NodeMemory v, RamView view)
        {
            bool isShared = v.Cpu < 0 && scene.Cpus.Count > 1;
            r.Width += Px(6); // The frame leaves some room on the right.
            string used = v.Used.ToString("0");
            DrawLabel(g, v.Cpu < 0 || scene.Cpus.Count < 2 ? "RAM" : T("{0} RAM", scene.Cpus[v.Cpu].Name), Theme.MediumFont, r.X, r.Y,
                r.Width, Px(26), Theme.Text, false);
            if (view != null)
                DrawTemperature(g, view.Temperature, r.X, r.Y, r.Width - Px(isShared ? 14 : 6), Px(26));
            int width = Theme.MeasureWidth(used, Theme.NumberFont);
            DrawLabel(g, used, Theme.NumberFont, r.X, r.Y + Px(26), width + Px(4), Px(36), Theme.Text, false);
            DrawLabel(g, T(" of {0} GB", v.Total.ToString("0")), Theme.NormalFont, r.X + width, r.Y + Px(32), r.Width - width, Px(28),
                Theme.Muted, false);
            int y = r.Y + Px(61);
            Action<string, Color> add = (text, color) =>
            {
                if (text == null)
                    return;
                DrawLabel(g, text, Theme.SmallFont, r.X, y, r.Width, Px(19), color, false);
                y += Px(19);
            };
            add(isShared ? T("Shared between the CPUs") : null, Theme.Muted);
            add(view == null ? null : view.Warning, Theme.Amber);
            add(view == null ? null : view.Line1, view != null && view.HasEmptyChannels ? Theme.Amber : Theme.Muted);
            add(view == null ? null : view.Line2, Theme.Muted);
            return y;
        }

        /// <summary>One bar for each slot, filled as much as the RAM.</summary>
        /// <param name="slots">True for the slots with a module; null if unknown.</param>
        private static void PaintModules(Graphics g, Rectangle r, List<bool> slots, NodeMemory v, Color color)
        {
            const int Cells = 8, MostSlots = 8;
            var modules = slots == null || slots.Count == 0 ? new List<bool> { true, true, true, true } : slots;
            if (modules.Count > MostSlots)
            {
                modules = modules.FindAll(x => x);
                if (modules.Count > MostSlots)
                    modules = modules.GetRange(0, MostSlots);
            }

            int count = modules.Count, gap = Px(count > 4 ? 5 : 8), height = Math.Min(Px(46), (r.Height - gap * (count - 1)) / count);
            if (height < Px(8))
                return;
            double filled = v.Total <= 0 ? 0 : v.Used / v.Total * Cells;
            for (int i = 0; i < count; i++)
            {
                var bar = new Rectangle(r.X, r.Y + i * (height + gap), r.Width - Px(4), height);
                if (!modules[i])
                {
                    using (var pen = new Pen(Theme.Line))
                    using (var path = Theme.RoundedPath(bar, Px(6)))
                        g.DrawPath(pen, path);
                    if (height >= Px(16))
                        DrawLabel(g, T("Empty"), Theme.SmallFont, bar.X + Px(8), bar.Y, bar.Width, bar.Height, Theme.Hover, false);
                    continue;
                }

                DrawPins(g, new Rectangle(bar.X, bar.Y - Px(9), bar.Width, bar.Height + Px(18)), false, true, false, false);
                Theme.FillRounded(g, bar, Px(3), Theme.Panel);
                float margin = height < Px(20) ? Px(4) : Px(6), cellWidth = (bar.Width - Px(6) * (Cells + 1)) / Cells;
                for (int j = 0; j < Cells; j++)
                {
                    double part = Math.Max(0, Math.Min(1, filled - j));
                    var cell = new RectangleF(bar.X + Px(6) + j * (cellWidth + Px(6)), bar.Y + margin, cellWidth, bar.Height - margin * 2);
                    using (var brush = new SolidBrush(Theme.Raised))
                        g.FillRectangle(brush, cell);
                    if (part <= 0)
                        continue;
                    using (var brush = new SolidBrush(Mix(Theme.Raised, color, 0.75)))
                        g.FillRectangle(brush, cell.X, cell.Y, (float)(cell.Width * part), cell.Height);
                }
            }
        }

        private void AddRamZone(Rectangle r, NodeMemory v, RamView view)
        {
            if (view != null)
                hotspots.Add(new KeyValuePair<Rectangle, string>(r, "ram" + v.Cpu));
            string text = v.Cpu >= 0
                ? T("Memory attached to {0}. Windows tries to give each program the RAM of the CPU it runs on.", scene.Cpus[v.Cpu].Name)
                : scene.Cpus.Count > 1
                ? T("The RAM is shared between the CPUs. With NUMA enabled in the BIOS, each CPU gets its own.")
                : T("RAM in use");
            tipZones.Add(new KeyValuePair<Rectangle, string>(r, text + (view == null || view.Tip == null ? "" : "\n\n" + view.Tip)));
        }

        /// <summary>Load of the card as a ring, with the icon of its maker inside. Without the icon, the name.</summary>
        private static void PaintLoadRing(Graphics g, Rectangle area, GpuView v)
        {
            float thickness = Px(6);
            var ring = new RectangleF(area.X + thickness / 2, area.Y + thickness / 2, area.Width - thickness, area.Height - thickness);
            using (var pen = new Pen(Theme.Raised, thickness))
                g.DrawEllipse(pen, ring);
            if (v.Load > 0.5)
            {
                using (var pen = new Pen(Theme.VideoColor, thickness))
                    g.DrawArc(pen, ring, -90, (float)(v.Load * 3.6));
            }

            if (v.Maker == null)
                return;
            // The largest square that fits inside the ring, with some air around.
            int size = (int)(area.Width * 0.52);
            var center = new Rectangle(area.X + (area.Width - size) / 2, area.Y + (area.Height - size) / 2, size, size);
            var icon = Theme.LoadLargeIcon(GpuMaker.FindDriverProgram(v.Maker));
            if (icon == null)
            {
                Theme.DrawText(g, v.Maker, Theme.MediumFont, area, Theme.Muted, Theme.CenterAlign | TextFormatFlags.NoPadding);
                return;
            }

            var mode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(icon, center);
            g.InterpolationMode = mode;
        }

        private static string DescribeTemperatures(GpuView v)
            => (v.Temperature == null ? "" : T("\nChip: {0}", v.Temperature.Text))
                + (v.HotspotTemperature == null ? "" : T("\nHottest point of the chip: {0}", v.HotspotTemperature.Text))
                + (v.MemoryTemperature == null ? "" : T("\nVideo memory: {0}", v.MemoryTemperature.Text));

        /// <summary>At the right end of a line, in yellow if it is too hot. Returns the width it took.</summary>
        private static int DrawTemperature(Graphics g, Temperature temperature, int x, int y, int width, int height)
        {
            if (temperature == null)
                return 0;
            DrawLabel(g, temperature.Text, Theme.SmallFont, x, y, width, height, temperature.IsHigh ? Theme.Amber : Theme.Text, true);
            return Theme.MeasureWidth(temperature.Text, Theme.SmallFont) + Px(6);
        }

        private static void PaintLargeGpu(Graphics g, Rectangle r, GpuView v, string name)
        {
            int margin = Px(14), ring = Math.Min(r.Height - margin - Px(38), (int)(r.Width * 0.44));
            bool hasRing = r.Width > Px(176) && ring > Px(56);
            int width = r.Width - margin * 2 - (hasRing ? ring + Px(12) : 0);
            int temperature = DrawTemperature(g, v.Temperature, r.X + margin, r.Y + Px(9), r.Width - margin * 2, Px(22));
            DrawLabel(g, name, Theme.StrongFont, r.X + margin, r.Y + Px(9), r.Width - margin * 2 - temperature, Px(22), Theme.VideoColor, false);
            DrawLabel(g, FormatPercent(v.Load), Theme.NumberFont, r.X + margin, r.Y + Px(34), width, Px(36), Theme.Text, false);
            if (r.Height > Px(104))
                PaintGpuMemory(g, r.X + margin, r.Bottom - margin - Px(28), width, v);
            if (hasRing)
                PaintLoadRing(g, new Rectangle(r.Right - margin - ring, r.Y + Px(34) + (r.Height - Px(34) - margin - ring) / 2, ring, ring), v);
        }

        /// <summary>With several devices on the same processor: name and load in one line, memory below.</summary>
        private static void PaintCompactGpu(Graphics g, Rectangle r, GpuView v, string name)
        {
            int x = r.X + Px(12), width = r.Width - Px(24);
            string load = FormatPercent(v.Load) + (v.MemoryTemperature == null || v.Temperature == null ? "" : ", " + v.Temperature.Text);
            DrawLabel(g, name, Theme.StrongFont, x, r.Y + Px(6), width - Theme.MeasureWidth(load, Theme.StrongFont) - Px(6), Px(20),
                Theme.VideoColor, false);
            DrawLabel(g, load, Theme.StrongFont, x, r.Y + Px(6), width, Px(20), Theme.Text, true);
            PaintGpuMemory(g, x, r.Y + Px(26), width, v);
            if (v.MemoryTemperature == null)
                DrawTemperature(g, v.Temperature, x, r.Y + Px(26), width, Px(18));
        }

        private static void PaintGpuMemory(Graphics g, int x, int y, int width, GpuView v)
        {
            if (v.Total <= 0)
                return;
            string used = T("{0} of {1} GB", v.Vram.ToString("0.0"), v.Total.ToString("0"));
            DrawLabel(g, used, Theme.SmallFont, x, y, width + Px(10), Px(18), Theme.Muted, false);
            // In a narrow card it does not fit, and stays in the text of the mouse and in the details.
            if (v.MemoryTemperature != null
                && Theme.MeasureWidth(used, Theme.SmallFont) + Theme.MeasureWidth(v.MemoryTemperature.Text, Theme.SmallFont) + Px(10) <= width)
                DrawTemperature(g, v.MemoryTemperature, x, y, width, Px(18));
            var bar = new Rectangle(x, y + Px(22), width, Px(6));
            Theme.FillRounded(g, bar, Px(3), Theme.Raised);
            bar.Width = (int)(width * Math.Min(1, v.Vram / v.Total));
            if (bar.Width > Px(6))
                Theme.FillRounded(g, bar, Px(3), Theme.VideoColor);
        }

        private void PaintGpu(Graphics g, Rectangle r, GpuView v)
        {
            DrawPins(g, r, true, false, false, false);
            Theme.FillRounded(g, r, Px(8), Theme.Panel);
            using (var p = Theme.RoundedPath(r, Px(16)))
            using (var n = new Pen(Mix(Theme.Line, Theme.VideoColor, 0.5), Theme.Scale * 1.4f))
                g.DrawPath(n, p);
            string name = v.Name.Replace("AMD ", "").Replace("NVIDIA ", "").Replace("Intel(R) ", "");
            if (r.Height > Px(CompactGpuHeight) * 3 / 2)
                PaintLargeGpu(g, r, v, name);
            else
                PaintCompactGpu(g, r, v, name);

            tipZones.Add(new KeyValuePair<Rectangle, string>(r,
                T("{0}{1}\n{2} in use{3}{4}\n\nClick to see everything", v.Name,
                    v.Cpu >= 0 && v.Cpu < scene.Cpus.Count
                        ? T("\nAttached to {0}", scene.Cpus[v.Cpu].Name)
                        : T("\nThe CPU it is attached to is unknown"),
                    FormatPercent(v.Load) + DescribeTemperatures(v),
                    v.IsVramConsistent && v.ProgramsVram > 0
                        ? T("\n\nMemory: {0} used by programs and {1} by Windows and the driver", FormatMegabytes(v.ProgramsVram),
                            FormatMegabytes(Math.Max(0, v.Vram * 1024 - v.ProgramsVram)))
                        : "",
                    v.LinkTip == null ? "" : "\n\n" + v.LinkTip)));
            hotspots.Add(new KeyValuePair<Rectangle, string>(r, "gpu" + v.Bus));
        }

        private void Draw(Graphics g, Ribbon f)
        {
            bool outside = focusedRow != null && f.Program.Name != focusedRow;
            float x3 = (f.BendX.X + f.B.X) / 2;
            using (var p = new GraphicsPath())
            {
                float a = f.StartThickness / 2, b = f.EndThickness / 2;
                p.AddLine(f.A.X, f.A.Y - a, f.BendX.X, f.BendX.Y - a);
                p.AddBezier(f.BendX.X, f.BendX.Y - a, x3, f.BendX.Y - a, x3, f.B.Y - b, f.B.X, f.B.Y - b);
                p.AddLine(f.B.X, f.B.Y - b, f.B.X, f.B.Y + b);
                p.AddBezier(f.B.X, f.B.Y + b, x3, f.B.Y + b, x3, f.BendX.Y + a, f.BendX.X, f.BendX.Y + a);
                p.AddLine(f.BendX.X, f.BendX.Y + a, f.A.X, f.A.Y + a);
                p.CloseFigure();
                using (var s = new LinearGradientBrush(new PointF(f.A.X - 1, 0), new PointF(f.B.X + 1, 0),
                    WithAlpha(outside ? 22 : focusedRow != null ? 190 : 135, f.C),
                    WithAlpha(outside ? 14 : focusedRow != null ? 130 : 70, f.C)))
                    g.FillPath(s, p);
            }
        }

        /// <summary>In MB. Less than this is not worth showing.</summary>
        private const double LeastRam = 1;

        /// <summary>In a narrow window the columns shrink, to leave room for the names.</summary>
        private static int ColumnWidthIn(int row) => Px(row < Px(400) ? 46 : 58);

        /// <summary>Returns where they start.</summary>
        private int PaintColumnTitles(Graphics g, Rectangle r)
        {
            int right = r.Right - Px(12), width = ColumnWidthIn(r.Width);
            Action<ProgramOrder, string> paint = (order, name) =>
            {
                bool isActive = Order == order;
                var box = new Rectangle(right - width, r.Y, width, r.Height);
                DrawLabel(g, name + (isActive ? " \u25BE" : ""), Theme.SmallFont, box.X, box.Y, box.Width, box.Height,
                    isActive ? Theme.Text : Theme.Muted, true);
                columnTitles.Add(new KeyValuePair<Rectangle, ProgramOrder>(box, order));
                tipZones.Add(new KeyValuePair<Rectangle, string>(box, isActive
                    ? T("In order of {0}.\nClick to go back to the automatic order: processor, graphics card and disk together.", name)
                    : T("Click to see first the programs that use the most {0}", name)));
                right -= width;
            };
            if (scene.Gpus.Count > 0)
                paint(ProgramOrder.Gpu, "GPU");
            paint(ProgramOrder.Ram, "RAM");
            paint(ProgramOrder.Cpu, "CPU");
            return right;
        }

        private void PaintRow(Graphics g, MapRow f)
        {
            var r = f.Bounds;
            bool em = hover >= 0 && hover < rows.Count && rows[hover] == f;
            if (f.Program == null)
            {
                if (f.IsMoreRow)
                {
                    if (em)
                        Theme.FillRounded(g, new Rectangle(r.X, r.Y + Px(2), r.Width, r.Height - Px(4)), Px(6), Theme.Raised);
                    DrawLabel(g, f.Text, Theme.NormalFont, r.X + Px(50), r.Y, r.Width - Px(60), r.Height, em ? Theme.Text : Theme.Muted,
                        false);
                }
                else if (r.Height == Px(30))
                {
                    int left = f.Header ? PaintColumnTitles(g, r) : r.Right;
                    DrawLabel(g, f.Text, Theme.StrongFont, r.X + Px(12), r.Y, left - r.X - Px(12), r.Height, Theme.Muted, false);
                }
                else
                    DrawLabel(g, f.Text, Theme.NormalFont, r.X + Px(12), r.Y, r.Width - Px(12), r.Height, Theme.Muted, false);
                return;
            }

            var p = f.Program;
            Theme.FillRounded(g, new Rectangle(r.X, r.Y + Px(2), r.Width, r.Height - Px(4)), Px(6), em ? Theme.Hover : Theme.Panel);
            int ic = Px(26), x = r.X + Px(12);
            Theme.DrawIcon(g, p.Path, p.Name == "*" ? p.Title : p.Name, new Rectangle(x, r.Y + (r.Height - ic) / 2, ic, ic));
            x += ic + Px(12);
            int end = r.Right - Px(12), column = ColumnWidthIn(r.Width);
            double cpu = p.CpuTotal, pl = p.GpuBusiest;
            if (scene.Gpus.Count > 0)
            {
                if (pl >= 0.3)
                    DrawLabel(g, FormatPercent(pl), Theme.SmallNumberFont, end - column, r.Y, column, r.Height, Theme.VideoColor, true);
                else if (p.MemoryTotal >= 0.5)
                    DrawLabel(g, CloseTo(p) ? FormatMegabytes(p.MemoryTotal) : T("open"), Theme.SmallFont, end - column, r.Y, column,
                        r.Height, Mix(Theme.VideoColor, Theme.Muted, 0.35), true);
                end -= column;
            }

            if (p.Ram >= LeastRam)
                DrawLabel(g, FormatMegabytes(p.Ram), Theme.SmallFont, end - column, r.Y, column, r.Height,
                    Order == ProgramOrder.Ram ? Theme.Text : Mix(Theme.Text, Theme.Muted, 0.5), true);
            end -= column;

            DrawLabel(g, cpu < 0.05 ? "0%" : FormatPercent(cpu), Theme.SmallNumberFont, end - column, r.Y, column, r.Height,
                cpu < 0.05 ? Theme.Muted : p.Target < 0 ? Theme.Text : ColorOfCpu(p.Target), true);
            end -= column + Px(8);
            string name = p.Title ?? p.Name;
            if (p.Instances > 1)
                name += "  \u00d7" + p.Instances;
            DrawLabel(g, name, Theme.StrongFont, x, r.Y + Px(5), end - x, Px(19), Theme.Text, false);
            Color k = Theme.ColorOf(p.Situation);
            int bx = 0;
            if (!p.IsReadOnly)
            {
                using (var b = new SolidBrush(k))
                    g.FillEllipse(b, x, r.Y + Px(29.5), Px(7), Px(7));
                bx = Px(13);
            }

            DrawLabel(g, StatusOf(p), Theme.SmallFont, x + bx, r.Y + Px(23), end - x - bx, Px(18), k == Theme.Amber ? k : Theme.Muted,
                false);
        }

        private string StatusOf(ProgramCard p)
        {
            if (p.IsReadOnly)
                return p.Reason;
            string s = p.Situation;
            double t = p.WorkOnCpu0 + p.WorkOnCpu1;
            if (s == T("Observing"))
                return !p.IsMeasured ? T("Observing") : t > 0 ? T("Running") : T("Idle in memory");
            if (!p.IsMeasured || s != T("Confirmed") && s != T("Compiling"))
                return s;
            if (t == 0)
                return T("Idle on {0}", p.Target < 0 ? T("memory") : scene.Cpus[p.Target].Name);
            if (s == T("Compiling"))
                return T("Compiling shaders");
            if (p.Target < 0)
                return T("Rule: all CPUs");
            int outside = (int)Math.Round((p.Target == 0 ? p.WorkOnCpu1 : p.WorkOnCpu0) / t * 100);
            return outside == 0 ? T("Runs only on {0}", scene.Cpus[p.Target].Name)
                : T("Runs on {0}, {1}% of it outside", scene.Cpus[p.Target].Name, outside);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (frame == null)
            {
                e.Graphics.Clear(Theme.Background);
                return;
            }

            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.DrawImage(frame.Image, e.ClipRectangle.X, e.ClipRectangle.Y, e.ClipRectangle, GraphicsUnit.Pixel);
            if (flow != null)
                flow.Paint(e.Graphics);
        }
    }
}
