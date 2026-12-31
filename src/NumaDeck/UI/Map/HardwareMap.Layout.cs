using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class HardwareMap
    {
        private void Rebuild()
        {
            if (Width < 50 || Height < 50)
                return;
            if (frame == null || frame.Width != Width || frame.Height != Height)
            {
                if (frame != null)
                    frame.Dispose();
                frame = new PixelSurface(Width, Height);
            }

            var clock = Stopwatch.StartNew();
            using (var g = Graphics.FromImage(frame.Image))
            {
                g.Clear(Theme.Background);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Build(g);
            }

            DrawingMs = clock.Elapsed.TotalMilliseconds;
            UpdateFlow();
            FlowMs = clock.Elapsed.TotalMilliseconds - DrawingMs;

            Invalidate();
        }

        private void Build(Graphics g)
        {
            ribbons.Clear();
            rows.Clear();
            tipZones.Clear();
            cells.Clear();
            hotspots.Clear();
            columnTitles.Clear();
            storage.Clear();
            covers.Clear();
            int n = scene.Cpus.Count;
            if (n == 0)
                return;
            int w = Width, h = Height;
            double k = Math.Max(0, Math.Min(1, (w / Theme.Scale - 820) / 1300.0));
            Func<double, double, int> e = (a, b) => Px(a + (b - a) * k);
            int wr = e(112, 250), g1 = e(22, 76), wc = e(178, 400), g2 = e(24, 100), wg = scene.Gpus.Count + scene.Storage.Count == 0 ? 0 : e(128, 300),
                g3 = e(44, 210), wp = w - wr - g1 - wc - g2 - wg - g3, lh = h / n;
            if (wp > Px(760))
            {
                int slack = wp - Px(760);
                wp = Px(760);
                g3 += slack / 2;
                g2 += slack / 4;
                g1 += slack / 4;
            }

            var chip = new Rectangle[n];
            var channel = new Rectangle[n];
            var gpus = new Dictionary<GpuView, Rectangle>();
            int xc = wr + g1, xg = xc + wc + g2, xp = w - wp;
            PlaceProcessors(n, wc, wg, lh, chip, channel, gpus, xc, xg);

            BuildRows(xp, wp, h);
            // Fixed connections, like the traces of a motherboard.
            for (int i = 0; i + 1 < n; i++)
                DrawTraces(g, new PointF(xc + wc / 2f, chip[i].Bottom), new PointF(xc + wc / 2f, chip[i + 1].Y), 7,
                    Mix(Theme.Line, Theme.Metal, 0.35), true);
            AddMemoryLinks(g, n, h, wr, chip, xc);

            AddGpuLinks(g, chip, gpus);
            AddStorageLinks(g, chip);

            // Measured ribbons.
            var ends = new Dictionary<ProgramCard, float>();
            var height2 = new Dictionary<ProgramCard, float>();
            Func<ProgramCard, int, double> fallback = (p, i) => i < n ? Math.Max(1.2 * Theme.Scale, p.Cpu[i] / 100 * channel[i].Height) : 0;
            var logicalOf = new Dictionary<ProgramCard, Rectangle>();
            foreach (var f in rows)
            {
                if (f.Program != null)
                    logicalOf[f.Program] = f.Bounds;
            }

            var order = rows.FindAll(f => f.Program != null).ConvertAll(f => f.Program);
            foreach (var p in order)
            {
                double s = 0;
                for (int i = 0; i < n; i++)
                {
                    if (p.Cpu[i] >= 0.05)
                        s += fallback(p, i);
                }

                for (int q = 0; q < scene.Gpus.Count; q++)
                {
                    if (p.UsesGpu(q) && gpus.ContainsKey(scene.Gpus[q]))
                        s += Math.Max(1.2 * Theme.Scale, p.GpuPercent[q] / 100 * gpus[scene.Gpus[q]].Height * 0.8);
                }

                ForEachDisk(p, (origin, rate) => s += ThicknessOf(rate));
                float ceiling = logicalOf[p].Height - Px(12);
                height2[p] = s > ceiling ? (float)(ceiling / s) : 1;
                ends[p] = logicalOf[p].Y + logicalOf[p].Height / 2f - (float)(s * height2[p]) / 2;
            }

            AddCpuRibbons(n, wg, chip, channel, xg, xp, ends, height2, fallback, order);

            AddGpuRibbons(gpus, xp, ends, height2, order);

            AddDiskRibbons(xp, ends, height2, order);

            AddTipZones(g, n, chip, gpus);
            covers.AddRange(chip);
            covers.AddRange(gpus.Values);
            covers.AddRange(storage.Values);
        }

        private void PlaceProcessors(int n, int wc, int wg, int lh, Rectangle[] chip, Rectangle[] channel,
            Dictionary<GpuView, Rectangle> gpus, int xc, int xg)
        {
            for (int i = 0; i < n; i++)
            {
                int m = Px(n > 1 ? 15 : 8), height = Math.Min(lh - m * 2, Px(600));
                chip[i] = new Rectangle(xc, i * lh + (lh - height) / 2, wc, height);
                int used = PlaceDevices(i, chip[i], xg, wg, gpus);
                int middle = used == 0 ? chip[i].Bottom - Px(12) : chip[i].Bottom - used - Px(14);
                channel[i] = new Rectangle(chip[i].Right, chip[i].Y + Px(12), 0, middle - chip[i].Y - Px(12));
            }
        }

        private void AddMemoryLinks(Graphics g, int n, int h, int wr, Rectangle[] chip, int xc)
        {
            foreach (var r in scene.Ram)
            {
                Rectangle b;
                if (r.Cpu >= 0 && r.Cpu < n)
                {
                    RamView rv;
                    scene.Modules.TryGetValue(r.Cpu, out rv);
                    int ah = Math.Min(chip[r.Cpu].Height, Px(rv == null ? 270 : 330));
                    b = new Rectangle(0, chip[r.Cpu].Y + (chip[r.Cpu].Height - ah) / 2, wr, ah);
                    if (rv != null && rv.MaxChannels > 0)
                    {
                        float d = Px(13), my = b.Y + ah / 2f;
                        DrawTraces(g, new PointF(b.Right, my), new PointF(xc, my), rv.MaxChannels, Mix(Theme.Line, ColorOfCpu(r.Cpu), 0.8),
                            false, rv.Channels, d, 2.6f);
                        PaintChannelText(g, rv.LinkTexts(1), b.Right, xc, my - rv.MaxChannels * d / 2, ColorOfCpu(r.Cpu));
                        var zr = new Rectangle(b.Right, (int)(my - rv.MaxChannels * d / 2), xc - b.Right, (int)(rv.MaxChannels * d));
                        tipZones.Add(new KeyValuePair<Rectangle, string>(zr, rv.Tip));
                        hotspots.Add(new KeyValuePair<Rectangle, string>(zr, "ram" + r.Cpu));
                    }
                    else
                        DrawTraces(g, new PointF(b.Right, b.Y + ah / 2f), new PointF(xc, b.Y + ah / 2f), 8,
                            Mix(Theme.Line, ColorOfCpu(r.Cpu), 0.45), false);
                }
                else if (n > 1)
                {
                    PaintSharedRam(g, r, chip, wr, xc);
                    continue;
                }
                else
                {
                    int ah = Math.Min(h - Px(20), Px(330));
                    b = new Rectangle(0, (h - ah) / 2, wr, ah);
                    // The only processor takes the whole height, so the middle of one is the middle of the other.
                    float y = chip[0].Y + chip[0].Height / 2f, step = Px(13);
                    RamView view;
                    if (scene.Modules.TryGetValue(r.Cpu, out view) && view.MaxChannels > 0)
                    {
                        DrawTraces(g, new PointF(b.Right, y), new PointF(xc, y), view.MaxChannels, Mix(Theme.Line, ColorOfCpu(0), 0.8), false,
                            view.Channels, step, 2.6f);
                        PaintChannelText(g, view.LinkTexts(1), b.Right, xc, y - view.MaxChannels * step / 2, ColorOfCpu(0));
                    }
                    else
                        DrawTraces(g, new PointF(b.Right, y), new PointF(xc, y), 6, Mix(Theme.Line, ColorOfCpu(0), 0.45), false);
                }

                PaintFrame(g, b, r.Cpu < 0 ? Theme.Line : Mix(Theme.Line, ColorOfCpu(r.Cpu), 0.4));
                PaintRam(g, Rectangle.FromLTRB(b.X + Px(8), b.Y + Px(6), b.Right - Px(8), b.Bottom - Px(8)), r);
            }
        }

        /// <summary>Above the lines of the channels, the longest text that fits between the RAM and the processor.</summary>
        private static void PaintChannelText(Graphics g, string[] texts, int left, int right, float linesTop, Color color)
        {
            int x = left + Px(4), width = right - Px(6) - x;
            string text = Array.Find(texts, t => Theme.MeasureWidth(t, Theme.SmallFont) <= width);
            if (text != null)
                Theme.DrawText(g, text, Theme.SmallFont, new Rectangle(x, (int)linesTop - Px(20), width, Px(18)), color,
                    Theme.CenterAlign | TextFormatFlags.NoPadding);
        }

        private static void PaintFrame(Graphics g, Rectangle r, Color color)
        {
            using (var path = Theme.RoundedPath(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), Px(16)))
            using (var pen = new Pen(color, Theme.Scale * 1.4f))
                g.DrawPath(pen, path);
        }

        /// <summary>
        /// With NUMA off the RAM is a single pool: one frame, with the slots of each CPU still next to it and the numbers in between.
        /// </summary>
        private void PaintSharedRam(Graphics g, NodeMemory memory, Rectangle[] chip, int width, int processorsX)
        {
            RamView view;
            scene.Modules.TryGetValue(memory.Cpu, out view);
            int margin = Px(8), textHeight = Px(view != null && view.Warning != null ? 137 : 118), step = chip[1].Y - chip[0].Y;
            var groups = new Rectangle[chip.Length];
            for (int i = 0; i < chip.Length; i++)
            {
                int height = Math.Min(Px(190), Math.Min(chip[i].Height - margin * 2, step - textHeight - margin));
                groups[i] = new Rectangle(margin, chip[i].Y + (chip[i].Height - height) / 2, width - margin * 2, height);
            }

            var frame = Rectangle.FromLTRB(0, groups[0].Y - margin, width, groups[groups.Length - 1].Bottom + margin);
            PaintFrame(g, frame, Theme.Line);
            for (int i = 0; i < chip.Length; i++)
            {
                float y = groups[i].Y + groups[i].Height / 2f;
                bool isKnown = view != null && view.MaxChannels > 0;
                int channels = isKnown ? Math.Max(1, view.MaxChannels / chip.Length) : 4;
                DrawTraces(g, new PointF(width, y), new PointF(processorsX, y), channels, Mix(Theme.Line, ColorOfCpu(i), 0.8), false,
                    isKnown ? view.Channels / chip.Length : channels, Px(13), 2.6f);
                if (isKnown)
                    PaintChannelText(g, view.LinkTexts(chip.Length), width, processorsX, y - channels * Px(13) / 2f, ColorOfCpu(i));
                PaintModules(g, groups[i], view != null && i < view.ModulesByCpu.Count ? view.ModulesByCpu[i] : null, memory, Theme.Muted);
            }

            int top = groups[0].Bottom, bottom = groups[1].Y;
            PaintRamText(g, new Rectangle(margin, top + (bottom - top - textHeight) / 2, width - margin - Px(2), textHeight), memory, view);
            AddRamZone(new Rectangle(0, frame.Y, processorsX, frame.Height), memory, view);
        }

        private void AddGpuLinks(Graphics g, Rectangle[] chip, Dictionary<GpuView, Rectangle> gpus)
        {
            foreach (var p in gpus)
            {
                int i = Math.Max(0, p.Key.Cpu);
                float y = p.Value.Y + p.Value.Height / 2f;
                int laneCount = p.Key.LanesMax;
                Color kl = Mix(Theme.Line, Theme.VideoColor, 0.45 + p.Key.Load / 180);
                if (laneCount <= 0)
                {
                    y = Math.Min(y, chip[i].Bottom - Px(24));
                    DrawTraces(g, new PointF(chip[i].Right, y), new PointF(p.Value.X, y), 6, kl, false);
                    continue;
                }

                // One trace per lane: lit for those the card uses, dim for those left over in the slot.
                float dl = Math.Min(Px(5.5), (p.Value.Height - Px(30)) / (float)laneCount), half = laneCount * dl / 2;
                y = Math.Min(y, chip[i].Bottom - half - Px(4));
                DrawTraces(g, new PointF(chip[i].Right, y), new PointF(p.Value.X, y), laneCount, kl, false, p.Key.Lanes, dl, 1.6f);
                int vx = chip[i].Right + Px(4), vl = p.Value.X - vx - Px(4);
                string te = p.Key.LinkText;
                if (Theme.MeasureWidth(te, Theme.SmallFont) > vl)
                    te = "x" + p.Key.Lanes;
                if (y - half - Px(20) > chip[i].Y)
                    TextRenderer.DrawText(g, te, Theme.SmallFont, new Rectangle(vx, (int)(y - half) - Px(20), vl, Px(18)),
                        Theme.VideoColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                var zl = new Rectangle(chip[i].Right, (int)(y - half) - Px(20), p.Value.X - chip[i].Right, (int)(half * 2) + Px(22));
                tipZones.Add(new KeyValuePair<Rectangle, string>(zl, p.Key.LinkTip));
                hotspots.Add(new KeyValuePair<Rectangle, string>(zl, "gpu" + p.Key.Bus));
            }
        }

        private void AddCpuRibbons(int n, int wg, Rectangle[] chip, Rectangle[] channel, int xg, int xp,
            Dictionary<ProgramCard, float> ends, Dictionary<ProgramCard, float> height2, Func<ProgramCard, int, double> fallback,
            List<ProgramCard> order)
        {
            for (int i = 0; i < n; i++)
            {
                float y = channel[i].Y;
                double total = 0;
                foreach (var p in order)
                {
                    if (p.Cpu[i] >= 0.05)
                        total += fallback(p, i);
                }

                float ap = total > channel[i].Height ? (float)(channel[i].Height / total) : 1;
                y += Math.Max(0, (channel[i].Height - (float)total * ap) / 2);
                foreach (var p in order)
                {
                    if (p.Cpu[i] >= 0.05)
                    {
                        float a = (float)fallback(p, i) * ap, b = (float)fallback(p, i) * height2[p];
                        AddRow(new PointF(chip[i].Right + Px(7), y + a / 2), new PointF(xg + wg + Px(6), y + a / 2),
                            new PointF(xp - Px(4), ends[p] + b / 2), a, b, ColorOfCpu(i), p, p.Cpu[i], "c" + i + p.Name);
                        y += a;
                        ends[p] += b;
                    }
                }
            }
        }

        private void AddGpuRibbons(Dictionary<GpuView, Rectangle> gpus, int xp, Dictionary<ProgramCard, float> ends,
            Dictionary<ProgramCard, float> height2, List<ProgramCard> order)
        {
            for (int q = 0; q < scene.Gpus.Count; q++)
            {
                Rectangle r;
                if (!gpus.TryGetValue(scene.Gpus[q], out r))
                    continue;
                float filled = r.Height * 0.8f, y = r.Y + r.Height * 0.1f;
                double total = 0;
                foreach (var p in order)
                {
                    if (p.UsesGpu(q))
                        total += Math.Max(1.2 * Theme.Scale, p.GpuPercent[q] / 100 * filled);
                }

                float ap = total > filled ? (float)(filled / total) : 1;
                y += Math.Max(0, (filled - (float)total * ap) / 2);
                foreach (var p in order)
                {
                    if (p.UsesGpu(q))
                    {
                        float a = Math.Max(1.2f * Theme.Scale, (float)(p.GpuPercent[q] / 100 * filled)), b = a * height2[p];
                        a *= ap;
                        AddRow(new PointF(r.Right, y + a / 2), new PointF(r.Right + Px(4), y + a / 2),
                            new PointF(xp - Px(4), ends[p] + b / 2), a, b, Theme.VideoColor, p, p.GpuPercent[q], "g" + q + p.Name);
                        y += a;
                        ends[p] += b;
                    }
                }
            }
        }

        private void AddTipZones(Graphics g, int n, Rectangle[] chip, Dictionary<GpuView, Rectangle> gpus)
        {
            foreach (var f in ribbons)
                Draw(g, f);
            for (int i = 0; i < n; i++)
                PaintCpu(g, chip[i], scene.Cpus[i], i);
            foreach (var p in gpus)
                PaintGpu(g, p.Value, p.Key);
            foreach (var p in storage)
                PaintStorage(g, p.Key, p.Value);
            foreach (var f in rows)
                PaintRow(g, f);
        }

        private void AddRow(PointF a, PointF m, PointF b, float t1, float t2, Color k, ProgramCard p, double load, string key)
        {
            ribbons.Add(new Ribbon { A = a, BendX = m, B = b, StartThickness = t1, EndThickness = t2, C = k, Program = p, Load = load,
                Key = key });
        }

        // Each CPU gets a section in the list, level with its drawing; what belongs to all of them sits in the middle.
        private void BuildRows(int x, int w, int h)
        {
            int n = scene.Cpus.Count, lh = Px(46), header = Px(30), gap = Px(12);
            var section = new List<KeyValuePair<string, List<ProgramCard>>>();
            var colors = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (i == (n + 1) / 2 && n > 1)
                {
                    var all = scene.Programs.FindAll(p => p.Target < 0
                        && (p.AddUp >= 0.05 || Order == ProgramOrder.Ram && p.Ram >= LeastRam));
                    if (all.Count > 0)
                    {
                        section.Add(new KeyValuePair<string, List<ProgramCard>>(T("Using more than one CPU"), all));
                        colors.Add(-1);
                    }
                }

                section.Add(new KeyValuePair<string, List<ProgramCard>>(n == 1
                    ? T("Programs")
                    : T("{0}, on {1}", scene.Cpus[i].IsGameCpu ? T("Games") : T("Windows and apps"), scene.Cpus[i].Name),
                    scene.Programs.FindAll(p => p.Target == i || n == 1)));
                colors.Add(i);
            }

            foreach (var s in section)
                s.Value.Sort((a, b) => ProgramCard.Compare(a, b, Order));
            int free = Math.Max(section.Count, (h - section.Count * (header + gap)) / lh);
            var fits = new int[section.Count];
            for (int i = 0; i < fits.Length; i++)
            {
                fits[i] = 1;
                free--;
            }

            // Games and split programs first, then the rest.
            for (int wrapped = 0; wrapped < 2; wrapped++)
            {
                while (free > 0)
                {
                    int best = -1;
                    for (int i = 0; i < fits.Length; i++)
                    {
                        bool game = colors[i] >= 0 && scene.Cpus[colors[i]].IsGameCpu;
                        int ceiling = wrapped == 0 ? (game ? 5 : 3) : 999;
                        if (fits[i] < Math.Min(ceiling, section[i].Value.Count) && (best < 0 || fits[i] < fits[best]))
                            best = i;
                    }

                    if (best < 0)
                        break;
                    fits[best]++;
                    free--;
                }
            }

            int used = 0;
            for (int i = 0; i < fits.Length; i++)
                used += header + fits[i] * lh;
            int rest = h - used - (fits.Length - 1) * gap, y = 0;
            for (int i = 0; i < section.Count; i++)
            {
                if (i > 0)
                    y += gap + (i == section.Count - 1 ? Math.Max(0, rest) : 0);
                rows.Add(new MapRow { Text = section[i].Key, Bounds = new Rectangle(x, y, w, header), Header = i == 0 });
                y += header;
                var l = section[i].Value;
                if (l.Count == 0)
                {
                    rows.Add(new MapRow { Text = scene.Notice != null
                        ? scene.Notice
                        : colors[i] >= 0 && scene.Cpus[colors[i]].IsGameCpu
                        ? T("Open a game and it shows up here by itself.")
                        : T("Nothing running here right now."),
                        Bounds = new Rectangle(x, y, w, lh), Program = null, IsMoreRow = false });
                    y += lh * fits[i];
                    continue;
                }

                for (int q = 0; q < fits[i]; q++)
                {
                    bool more = q == fits[i] - 1 && l.Count > fits[i] && fits[i] > 1;
                    rows.Add(new MapRow { Program = more ? null : l[q], IsMoreRow = more,
                        Text = more ? T("Show {0} more programs", l.Count - q) : null, Bounds = new Rectangle(x, y, w, lh) });
                    y += lh;
                }
            }
        }
    }
}
