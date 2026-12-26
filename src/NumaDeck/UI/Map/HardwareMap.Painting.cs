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
            DrawLabel(g, v.Subtitle, Theme.SmallFont, r.X + m, r.Y + Px(42), width, Px(20), Theme.Muted, false);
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
            Color k = v.Cpu < 0 ? Theme.Muted : ColorOfCpu(v.Cpu);
            string a = v.Used.ToString("0"), b = T(" of {0} GB", v.Total.ToString("0"));
            DrawLabel(g, v.Cpu < 0 || scene.Cpus.Count < 2 ? "RAM" : T("{0} RAM", scene.Cpus[v.Cpu].Name), Theme.MediumFont, r.X, r.Y,
                r.Width, Px(26), Theme.Text, false);
            int la = Theme.MeasureWidth(a, Theme.NumberFont);
            DrawLabel(g, a, Theme.NumberFont, r.X, r.Y + Px(26), la + Px(4), Px(36), Theme.Text, false);
            DrawLabel(g, b, Theme.NormalFont, r.X + la, r.Y + Px(32), r.Width - la, Px(28), Theme.Muted, false);
            if (v.Cpu < 0 && scene.Cpus.Count > 1)
                DrawLabel(g, T("Shared between the CPUs"), Theme.SmallFont, r.X, r.Y + Px(60), r.Width, Px(20), Theme.Muted, false);
            RamView rv;
            scene.Modules.TryGetValue(v.Cpu, out rv);
            int e = v.Cpu < 0 && scene.Cpus.Count > 1 ? 80 : 61;
            if (rv != null)
            {
                if (rv.Line1 != null)
                {
                    DrawLabel(g, rv.Line1, Theme.SmallFont, r.X, r.Y + Px(e), r.Width, Px(19),
                        rv.HasEmptyChannels ? Theme.Amber : Theme.Muted, false);
                    e += 19;
                }

                if (rv.Line2 != null)
                {
                    DrawLabel(g, rv.Line2, Theme.SmallFont, r.X, r.Y + Px(e), r.Width, Px(19), Theme.Muted, false);
                    e += 19;
                }
            }

            var modules = rv == null || rv.Modules.Count == 0 ? new List<bool>
            {
                true,
                true,
                true,
                true
            }

            : rv.Modules;
            if (modules.Count > 8)
            {
                modules = modules.FindAll(x => x);
                if (modules.Count > 8)
                    modules = modules.GetRange(0, 8);
            }

            int y = r.Y + Px(e + 9), n = modules.Count, gp = Px(n > 4 ? 5 : 8), ph = Math.Min(Px(46), (r.Bottom - y - gp * (n - 1)) / n),
                ch = 8;
            if (ph < Px(8))
            {
                tipZones.Add(new KeyValuePair<Rectangle, string>(r, rv == null ? "" : rv.Tip));
                return;
            }

            double filled = v.Total <= 0 ? 0 : v.Used / v.Total * ch;
            for (int i = 0; i < n; i++)
            {
                var p = new Rectangle(r.X, y + i * (ph + gp), r.Width - Px(4), ph);
                if (!modules[i])
                {
                    using (var nn = new Pen(Theme.Line))
                    using (var gpuPath = Theme.RoundedPath(p, Px(6)))
                        g.DrawPath(nn, gpuPath);
                    if (ph >= Px(16))
                        DrawLabel(g, T("Empty"), Theme.SmallFont, p.X + Px(8), p.Y, p.Width, p.Height, Theme.Hover, false);
                    continue;
                }

                DrawPins(g, new Rectangle(p.X, p.Y - Px(9), p.Width, p.Height + Px(18)), false, true, false, false);
                Theme.FillRounded(g, p, Px(3), Theme.Panel);
                float m = ph < Px(20) ? Px(4) : Px(6), w = (p.Width - Px(6) * (ch + 1)) / ch;
                for (int j = 0; j < ch; j++)
                {
                    double u = Math.Max(0, Math.Min(1, filled - j));
                    var q = new RectangleF(p.X + Px(6) + j * (w + Px(6)), p.Y + m, w, p.Height - m * 2);
                    using (var bb = new SolidBrush(Theme.Raised))
                        g.FillRectangle(bb, q);
                    if (u > 0)
                    {
                        using (var bb = new SolidBrush(Mix(Theme.Raised, k, 0.75)))
                            g.FillRectangle(bb, q.X, q.Y, (float)(q.Width * u), q.Height);
                    }
                }
            }

            if (rv != null)
                hotspots.Add(new KeyValuePair<Rectangle, string>(r, "ram" + v.Cpu));
            tipZones.Add(new KeyValuePair<Rectangle, string>(r,
                (v.Cpu < 0 ? scene.Cpus.Count > 1
                    ? T("The RAM is shared between the CPUs. With NUMA enabled in the BIOS, each CPU gets its own.")
                    : T("RAM in use")
                    : T("Memory attached to {0}. Windows tries to give each program the RAM of the CPU it runs on.",
                        scene.Cpus[v.Cpu].Name))
                    + (rv == null || rv.Tip == null ? "" : "\n\n" + rv.Tip)));
        }

        private static Rectangle FitInside(Image f, Rectangle a)
        {
            if (a.Width < 5 || a.Height < 5)
                return Rectangle.Empty;
            double z = Math.Min((double)a.Width / f.Width, (double)a.Height / f.Height);
            int w = (int)(f.Width * z), h = (int)(f.Height * z);
            return new Rectangle(a.X + (a.Width - w) / 2, a.Y + (a.Height - h) / 2, w, h);
        }

        private void PaintGpu(Graphics g, Rectangle r, GpuView v)
        {
            DrawPins(g, r, true, false, false, false);
            Theme.FillRounded(g, r, Px(8), Theme.Panel);
            using (var p = Theme.RoundedPath(r, Px(16)))
            using (var n = new Pen(Mix(Theme.Line, Theme.VideoColor, 0.5), Theme.Scale * 1.4f))
                g.DrawPath(n, p);
            int m = Px(14), d = Math.Min(r.Height - m - Px(38), (int)(r.Width * 0.44));
            bool hasFan = r.Width > Px(176) && d > Px(56);
            int lt = r.Width - m * 2 - (hasFan ? d + Px(12) : 0);
            var lf = Rectangle.Empty;
            if (v.Photo != null && r.Width > Px(110))
            {
                // The photo goes below the number or beside it, wherever it fits larger.
                int ln = Theme.MeasureWidth(FormatPercent(v.Load), Theme.NumberFont) + Px(12);
                var below = FitInside(v.Photo,
                    new Rectangle(r.X + m, r.Y + Px(66), r.Width - m * 2, r.Height - Px(66) - m - Px(v.Total > 0 ? 30 : 0)));
                var beside = FitInside(v.Photo,
                    new Rectangle(r.X + m + ln, r.Y + Px(34), r.Width - m * 2 - ln, r.Height - Px(34) - m - Px(v.Total > 0 ? 30 : 0)));
                lf = below.Width >= beside.Width ? below : beside;
                lt = r.Width - m * 2;
            }

            string name = v.Name.Replace("AMD ", "").Replace("NVIDIA ", "").Replace("Intel(R) ", "");
            DrawLabel(g, name, Theme.StrongFont, r.X + m, r.Y + Px(9), r.Width - m * 2, Px(22), Theme.VideoColor, false);
            DrawLabel(g, FormatPercent(v.Load), Theme.NumberFont, r.X + m, r.Y + Px(34), lt, Px(36), Theme.Text, false);
            int yv = r.Bottom - m - Px(6);
            if (v.Total > 0 && r.Height > Px(104))
            {
                DrawLabel(g, T("{0} of {1} GB", v.Vram.ToString("0.0"), v.Total.ToString("0")), Theme.SmallFont, r.X + m, yv - Px(22), lt,
                    Px(18), Theme.Muted, false);
                Theme.FillRounded(g, new Rectangle(r.X + m, yv, lt, Px(6)), Px(3), Theme.Raised);
                int lv = (int)(lt * Math.Min(1, v.Vram / v.Total));
                if (lv > Px(6))
                    Theme.FillRounded(g, new Rectangle(r.X + m, yv, lv, Px(6)), Px(3), Theme.VideoColor);
            }

            if (lf.Width > 4)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(v.Photo, lf);
            }
            else if (hasFan)
            {
                float cx = r.Right - m - d / 2f, cy = r.Y + Px(34) + (r.Height - Px(34) - m) / 2f, e = Px(6);
                var o = new RectangleF(cx - d / 2f + e / 2, cy - d / 2f + e / 2, d - e, d - e);
                using (var n = new Pen(Theme.Raised, e))
                    g.DrawEllipse(n, o);
                if (v.Load > 0.5)
                {
                    using (var n = new Pen(Theme.VideoColor, e))
                        g.DrawArc(n, o, -90, (float)(v.Load * 3.6));
                }

                float ra = d / 2f - Px(13);
                using (var b = new SolidBrush(Theme.Raised))
                    for (int i = 0; i < 9; i++)
                    {
                        var es = g.Save();
                        g.TranslateTransform(cx, cy);
                        g.RotateTransform(i * 40);
                        using (var pa = new GraphicsPath())
                        {
                            pa.AddBezier(0, -ra * 0.28f, ra * 0.18f, -ra * 0.55f, ra * 0.2f, -ra * 0.8f, ra * 0.05f, -ra);
                            pa.AddBezier(ra * 0.05f, -ra, ra * 0.4f, -ra * 0.92f, ra * 0.5f, -ra * 0.5f, ra * 0.26f, -ra * 0.16f);
                            pa.CloseFigure();
                            g.FillPath(b, pa);
                        }

                        g.Restore(es);
                    }

                using (var b = new SolidBrush(Theme.Line))
                    g.FillEllipse(b, cx - ra * 0.26f, cy - ra * 0.26f, ra * 0.52f, ra * 0.52f);
            }

            tipZones.Add(new KeyValuePair<Rectangle, string>(r,
                T("{0}{1}\n{2} in use{3}{4}\n\nClick to see everything and choose the photo", v.Name,
                    v.Cpu >= 0 && v.Cpu < scene.Cpus.Count
                        ? T("\nAttached to {0}", scene.Cpus[v.Cpu].Name)
                        : T("\nThe CPU it is attached to is unknown"),
                    FormatPercent(v.Load),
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
                    int fx = r.Right - Px(12), cl = Px(58);
                    DrawLabel(g, f.Text, Theme.StrongFont, r.X + Px(12), r.Y, r.Width - Px(150), r.Height, Theme.Muted, false);
                    if (f.Header)
                    {
                        if (scene.Gpus.Count > 0)
                        {
                            DrawLabel(g, T("Card"), Theme.SmallFont, fx - cl, r.Y, cl, r.Height, Theme.Muted, true);
                            fx -= cl;
                        }

                        DrawLabel(g, "CPU", Theme.SmallFont, fx - cl, r.Y, cl, r.Height, Theme.Muted, true);
                    }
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
            int end = r.Right - Px(12), column = Px(58);
            double cpu = 0;
            foreach (var v in p.Cpu)
                cpu += v;
            double pl = 0;
            foreach (var v in p.GpuPercent)
                pl = Math.Max(pl, v);
            if (scene.Gpus.Count > 0)
            {
                if (pl >= 0.3)
                    DrawLabel(g, FormatPercent(pl), Theme.SmallNumberFont, end - column, r.Y, column, r.Height, Theme.VideoColor, true);
                else if (p.MemoryTotal >= 0.5)
                    DrawLabel(g, CloseTo(p) ? FormatMegabytes(p.MemoryTotal) : T("open"), Theme.SmallFont, end - column, r.Y, column,
                        r.Height, Mix(Theme.VideoColor, Theme.Muted, 0.35), true);
                end -= column;
            }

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
            return outside == 0 ? T("100% on {0}", scene.Cpus[p.Target].Name)
                : T("{0}% on {1}, {2}% on another", 100 - outside, scene.Cpus[p.Target].Name, outside);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            var g = e.Graphics;
            var r = e.ClipRectangle;
            if (frame == null)
            {
                g.Clear(Theme.Background);
                return;
            }

            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(frame, r.X, r.Y, r, GraphicsUnit.Pixel);
            if (!isAnimating)
                return;
            double dt = Math.Min(0.6, (DateTime.Now - lastTick).TotalSeconds);
            lastTick = DateTime.Now;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var f in ranges)
            {
                if (f.Load < 0.3 || focusedRow != null && f.Program.Name != focusedRow)
                    continue;
                float isStraight = Math.Max(1, f.BendX.X - f.A.X), curve = Math.Max(1, f.B.X - f.BendX.X), total = isStraight + curve;
                f.PhaseKey = (float)((f.PhaseKey + dt * (70 + f.Load * 1.6) * Theme.Scale / total) % 1);
                phases[f.Key] = f.PhaseKey;
                int n = 1 + (int)Math.Min(7, f.Load / 9);
                float d = Math.Max(2.2f, Math.Min(5, 2 + f.EndThickness / 6)) * Theme.Scale;
                using (var b = new SolidBrush(WithAlpha(215, Mix(f.C, Color.White, 0.45))))
                    for (int i = 0; i < n; i++)
                    {
                        float q = (f.PhaseKey + (float)i / n) % 1 * total, x, y;
                        if (q < isStraight)
                        {
                            x = f.A.X + q;
                            y = f.A.Y;
                        }
                        else
                        {
                            float u = (q - isStraight) / curve, v = 1 - u, cx = (f.BendX.X + f.B.X) / 2;
                            x = v * v * v * f.BendX.X + 3 * v * v * u * cx + 3 * v * u * u * cx + u * u * u * f.B.X;
                            y = v * v * v * f.BendX.Y + 3 * v * v * u * f.BendX.Y + 3 * v * u * u * f.B.Y + u * u * u * f.B.Y;
                        }

                        g.FillEllipse(b, x - d / 2, y - d / 2, d, d);
                    }
            }

            // The animation never takes more than about 2% of a core: if drawing is slow, it slows down.
            frameCostMs = frameCostMs * 0.9 + elapsed.Elapsed.TotalMilliseconds * 0.1;
            int newer = (int)Math.Max(50, Math.Min(500, frameCostMs * 50));
            if (Math.Abs(newer - animationTimer.Interval) > 15)
                animationTimer.Interval = newer;
        }
    }
}
