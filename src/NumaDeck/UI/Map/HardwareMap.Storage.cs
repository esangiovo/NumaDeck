using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    // Disks, in the same column as the graphics cards.
    internal partial class HardwareMap
    {
        private const int DiskHeight = 37, StorageTitleHeight = 24, StoragePadding = 6, StorageGap = 8, MostDisks = 8;

        /// <summary>A card with a single line: its name and how many disks it has, or how much the disk is working.</summary>
        private const int CompactStorageHeight = 26;

        private const int GpuHeight = 108, CompactGpuHeight = 62, TallestGpu = 210, GpuGap = 10;

        private readonly Dictionary<StorageCard, Rectangle> storage = new Dictionary<StorageCard, Rectangle>();

        /// <param name="mostDisks">Disks to draw in each card; the others are only counted. Negative for the compact form.</param>
        private static int HeightOf(StorageCard card, int mostDisks)
        {
            if (mostDisks < 0)
                return Px(CompactStorageHeight);
            // A single disk is the card itself; a card with a title may show only how many disks it has.
            int rows = Math.Min(card.Disks.Count, card.Title == null ? Math.Max(1, mostDisks) : mostDisks);
            bool hasMore = rows < card.Disks.Count;
            return Px(StoragePadding * 2 + (card.Title == null ? 0 : StorageTitleHeight) + rows * DiskHeight + (hasMore ? 18 : 0));
        }

        /// <summary>
        /// Stacks the disks and graphics cards of a processor beside its lower part; the ribbons leave from the upper one. Without room,
        /// first the long lists of disks get shorter, then the graphics cards get smaller, the ribbons give up some space, and at last
        /// everything becomes a single line. Returns the height used.
        /// </summary>
        private int PlaceDevices(int cpu, Rectangle chip, int x, int width, Dictionary<GpuView, Rectangle> gpus)
        {
            var cards = scene.Gpus.FindAll(p => p.Cpu == cpu || p.Cpu < 0 && cpu == 0);
            var disks = scene.Storage.FindAll(c => c.Cpu == cpu);
            if (cards.Count + disks.Count == 0)
                return 0;
            int room = 0, gpuHeight = 0, mostDisks = 0;
            Func<double, int, int, int, bool> fits = (ribbons, height, from, to) =>
            {
                room = (int)(chip.Height * (1 - ribbons)) - Px(14);
                gpuHeight = Px(height);
                for (mostDisks = from; mostDisks >= to; mostDisks--)
                {
                    if (HeightOfStack(cards.Count, gpuHeight, disks, mostDisks) <= room)
                        return true;
                }

                mostDisks = to;
                return false;
            };
            const double Ordinary = 0.44, Crowded = 0.34;
            if (!fits(Ordinary, GpuHeight, MostDisks, 1) && !fits(Ordinary, CompactGpuHeight, MostDisks, 0)
                && !fits(Crowded, CompactGpuHeight, MostDisks, 0) && !fits(Crowded, CompactGpuHeight, -1, -1))
            {
                // More devices than a small window can show, even so. The lists of the other pages have them all.
                while (disks.Count > 0 && HeightOfStack(cards.Count, gpuHeight, disks, mostDisks) > room)
                    disks.RemoveAt(disks.Count - 1);
            }

            if (cards.Count > 0)
            {
                int free = room - HeightOfStack(cards.Count, gpuHeight, disks, mostDisks);
                gpuHeight = Math.Min(Px(TallestGpu), gpuHeight + free / cards.Count);
            }

            int used = HeightOfStack(cards.Count, gpuHeight, disks, mostDisks), y = chip.Bottom - used;
            foreach (var card in disks)
            {
                storage[card] = new Rectangle(x, y, width, HeightOf(card, mostDisks));
                y += storage[card].Height + Px(StorageGap);
            }

            foreach (var card in cards)
            {
                gpus[card] = new Rectangle(x, y, width, gpuHeight);
                y += gpuHeight + Px(GpuGap);
            }

            return used;
        }

        private static int HeightOfStack(int gpuCount, int gpuHeight, List<StorageCard> disks, int mostDisks)
        {
            int height = gpuCount * (gpuHeight + Px(GpuGap)) - (gpuCount > 0 ? Px(GpuGap) : 0);
            disks.ForEach(x => height += HeightOf(x, mostDisks) + Px(StorageGap));
            return height - (gpuCount == 0 && disks.Count > 0 ? Px(StorageGap) : 0);
        }

        private void AddStorageLinks(Graphics g, Rectangle[] chip)
        {
            foreach (var x in storage)
            {
                var card = x.Key;
                var r = x.Value;
                int lanes = card.Lanes > 0 ? card.Lanes : 4, left = chip[card.Cpu].Right;
                float step = Math.Min(Px(5), (r.Height - Px(12)) / (float)lanes), half = lanes * step / 2, y = r.Y + r.Height / 2f;
                DrawTraces(g, new PointF(left, y), new PointF(r.X, y), lanes, Mix(Theme.Line, Theme.DiskColor, 0.55), false, lanes, step, 1.6f);
                var label = new Rectangle(left, (int)(y - half) - Px(17), r.X - left, Px(16));
                string text = Theme.MeasureWidth(card.LinkText, Theme.SmallFont) < label.Width - Px(6) ? card.LinkText
                    : card.Lanes > 0 ? "x" + card.Lanes : "DMI";
                if (Theme.MeasureWidth(text, Theme.SmallFont) < label.Width - Px(4))
                    Theme.DrawText(g, text, Theme.SmallFont, label, Theme.DiskColor, Theme.CenterAlign | TextFormatFlags.NoPadding);
                tipZones.Add(new KeyValuePair<Rectangle, string>(Rectangle.FromLTRB(left, r.Y, r.X, r.Bottom), card.Tip));
            }
        }

        private void PaintStorage(Graphics g, StorageCard card, Rectangle r)
        {
            DrawPins(g, r, true, false, false, false);
            Theme.FillRounded(g, r, Px(8), Theme.Panel);
            using (var path = Theme.RoundedPath(r, Px(16)))
            using (var pen = new Pen(Mix(Theme.Line, Theme.DiskColor, 0.5), Theme.Scale * 1.4f))
                g.DrawPath(pen, path);
            tipZones.Add(new KeyValuePair<Rectangle, string>(r, card.Tip));
            int x = r.X + Px(12), width = r.Width - Px(24), y = r.Y + Px(StoragePadding);
            if (r.Height <= Px(CompactStorageHeight))
            {
                PaintCompactStorage(g, card, new Rectangle(x, r.Y, width, r.Height));
                return;
            }

            if (card.Title != null)
            {
                DrawLabel(g, card.Title, Theme.StrongFont, x, y, width, Px(StorageTitleHeight), Theme.DiskColor, false);
                y += Px(StorageTitleHeight);
            }

            // The number of disks that fits was worked out for the whole processor; the height of the card tells which it was.
            int rows = Math.Min(card.Disks.Count, (r.Bottom - Px(StoragePadding) - y) / Px(DiskHeight));
            for (int i = 0; i < rows; i++, y += Px(DiskHeight))
                PaintDisk(g, card.Disks[i], new Rectangle(x, y, width, Px(DiskHeight)), card.Title == null);
            if (rows < card.Disks.Count)
                DrawLabel(g, rows > 0 ? T("and {0} more", card.Disks.Count - rows) : CountDisks(card), Theme.SmallFont, x, y, width, Px(18), Theme.Muted, false);
        }

        private static string CountDisks(StorageCard card)
            => card.Disks.Count == 1 ? T("1 disk") : T("{0} disks", card.Disks.Count);

        private void PaintCompactStorage(Graphics g, StorageCard card, Rectangle r)
        {
            string note = card.Title == null ? card.Disks[0].Activity : CountDisks(card);
            int noteWidth = note == null ? 0 : Theme.MeasureWidth(note, Theme.SmallFont) + Px(6);
            DrawLabel(g, card.Title ?? card.Disks[0].Name, Theme.StrongFont, r.X, r.Y, r.Width - noteWidth, r.Height, Theme.DiskColor, false);
            DrawLabel(g, note, Theme.SmallFont, r.X, r.Y, r.Width, r.Height, Theme.Muted, true);
            hotspots.Add(new KeyValuePair<Rectangle, string>(r, "disk" + card.Disks[0].Drive));
        }

        private void PaintDisk(Graphics g, DiskRow disk, Rectangle r, bool isAlone)
        {
            int activityWidth = disk.Activity == null ? 0 : Theme.MeasureWidth(disk.Activity, Theme.SmallFont) + Px(6);
            DrawLabel(g, disk.Name, isAlone ? Theme.StrongFont : Theme.NormalFont, r.X, r.Y, r.Width - activityWidth, Px(18),
                isAlone ? Theme.DiskColor : Theme.Text, false);
            DrawLabel(g, disk.Activity, Theme.SmallFont, r.X, r.Y, r.Width, Px(18), Theme.Text, true);
            DrawLabel(g, disk.Detail, Theme.SmallFont, r.X, r.Y + Px(16), r.Width, Px(16), Theme.Muted, false);
            if (disk.UsedPercent >= 0)
            {
                var bar = new Rectangle(r.X, r.Y + Px(33), r.Width, Px(3));
                Theme.FillRounded(g, bar, Px(1), Theme.Raised);
                bar.Width = (int)(bar.Width * Math.Min(1, disk.UsedPercent / 100));
                if (bar.Width > Px(2))
                    Theme.FillRounded(g, bar, Px(1), disk.UsedPercent >= 90 ? Theme.Red : Theme.DiskColor);
            }

            hotspots.Add(new KeyValuePair<Rectangle, string>(r, "disk" + disk.Drive));
        }
    }
}
