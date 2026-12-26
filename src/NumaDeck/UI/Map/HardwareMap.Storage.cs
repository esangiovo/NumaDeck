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

        private readonly Dictionary<StorageCard, Rectangle> storage = new Dictionary<StorageCard, Rectangle>();

        /// <summary>Disks drawn in each card; the others are only counted.</summary>
        private int visibleDisks;

        private int HeightOf(StorageCard card)
        {
            // A single disk is the card itself; a card with a title may show only how many disks it has.
            int rows = Math.Min(card.Disks.Count, card.Title == null ? Math.Max(1, visibleDisks) : visibleDisks);
            bool hasMore = rows < card.Disks.Count;
            return Px(StoragePadding * 2 + (card.Title == null ? 0 : StorageTitleHeight) + rows * DiskHeight + (hasMore ? 18 : 0));
        }

        private int HeightOf(List<StorageCard> cards)
        {
            int height = 0;
            cards.ForEach(x => height += HeightOf(x) + Px(StorageGap));
            return height;
        }

        /// <summary>
        /// Puts the disks of a processor above its graphics cards. Shows fewer disks if there is no room. Returns the height used.
        /// </summary>
        private int PlaceStorage(int cpu, int x, int width, int bottom, int available)
        {
            var cards = scene.Storage.FindAll(c => c.Cpu == cpu);
            visibleDisks = MostDisks;
            while (visibleDisks > 0 && HeightOf(cards) > available)
                visibleDisks--;
            while (cards.Count > 0 && HeightOf(cards) > available)
                cards.RemoveAt(cards.Count - 1);
            int height = HeightOf(cards), y = bottom - height;
            foreach (var card in cards)
            {
                storage[card] = new Rectangle(x, y, width, HeightOf(card));
                y += HeightOf(card) + Px(StorageGap);
            }

            return height;
        }

        private void MoveStorage(int cpu, int distance)
        {
            foreach (var card in new List<StorageCard>(storage.Keys))
            {
                var r = storage[card];
                if (card.Cpu == cpu)
                    storage[card] = new Rectangle(r.X, r.Y + distance, r.Width, r.Height);
            }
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
                DrawLabel(g, rows > 0 ? T("and {0} more", card.Disks.Count - rows) : card.Disks.Count == 1 ? T("1 disk") : T("{0} disks", card.Disks.Count), Theme.SmallFont, x, y, width, Px(18), Theme.Muted, false);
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
