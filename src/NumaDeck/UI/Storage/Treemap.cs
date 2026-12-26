using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Map of a folder: each block is a subfolder or file, with an area proportional to its size.
    /// Click selects, double click opens the folder.
    /// </summary>
    internal class Treemap : Control
    {
        private static readonly Color[] FolderColors =
        {
            Color.FromArgb(38, 105, 166),
            Color.FromArgb(34, 124, 82),
            Color.FromArgb(166, 82, 58),
            Color.FromArgb(108, 84, 168),
            Color.FromArgb(24, 122, 130),
            Color.FromArgb(158, 112, 32),
            Color.FromArgb(164, 66, 108),
            Color.FromArgb(76, 98, 176)
        };
        private static readonly Color FileColor = Color.FromArgb(74, 92, 98), SystemColor = Color.FromArgb(52, 66, 72);

        private readonly DarkToolTip tip;
        private List<FolderItem> items = new List<FolderItem>();
        private RectangleF[] blocks = new RectangleF[0];
        private int hover = -1;
        private FolderItem selected;

        public event Action<FolderItem> Selected = delegate
        {
        };
        public event Action<FolderItem> Activated = delegate
        {
        };

        public Treemap()
        {
            tip = new DarkToolTip(this);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
        }

        public static Color ColorOf(FolderItem item)
            => item.Node != null ? FolderColors[item.Index % FolderColors.Length] : item.System != null ? SystemColor : FileColor;

        public FolderItem SelectedItem
        {
            get
            {
                return selected;
            }

            set
            {
                selected = value;
                Invalidate();
            }
        }

        public void SetItems(List<FolderItem> list)
        {
            items = list.FindAll(x => x.Size > 0);
            selected = null;
            hover = -1;
            Arrange();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Arrange();
        }

        private void Arrange()
        {
            blocks = TreemapLayout.Arrange(items.ConvertAll(x => x.Size), new RectangleF(0, 0, Width, Height));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Background);
            for (int i = 0; i < blocks.Length; i++)
            {
                var r = Rectangle.Truncate(blocks[i]);
                r.Width -= Theme.Px(2);
                r.Height -= Theme.Px(2);
                if (r.Width > 0 && r.Height > 0)
                    DrawBlock(g, items[i], r, i == hover);
            }
        }

        private void DrawBlock(Graphics g, FolderItem item, Rectangle r, bool isHover)
        {
            var color = ColorOf(item);
            Theme.FillRounded(g, r, Theme.Px(4), isHover ? ControlPaint.Light(color, 0.3f) : color);
            if (r.Width > Theme.Px(54) && r.Height > Theme.Px(22))
            {
                Theme.DrawText(g, item.Name, Theme.StrongFont,
                    new Rectangle(r.X + Theme.Px(6), r.Y + Theme.Px(3), r.Width - Theme.Px(10), Theme.Px(19)), Theme.Text,
                    Theme.LeftAlign | TextFormatFlags.NoPadding);
                if (r.Height > Theme.Px(40))
                    Theme.DrawText(g, SizeFormat.Format(item.Size) + (r.Width > Theme.Px(100) ? "   " + SizeFormat.Percent(item.Percent) : ""), Theme.SmallFont,
                        new Rectangle(r.X + Theme.Px(6), r.Y + Theme.Px(21), r.Width - Theme.Px(10), Theme.Px(17)), Theme.Text,
                        Theme.LeftAlign | TextFormatFlags.NoPadding);
            }

            if (item != selected)
                return;
            using (var pen = new Pen(Theme.Text, Theme.Px(2)))
                g.DrawRectangle(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
        }

        private int BlockAt(Point p) => Array.FindIndex(blocks, b => b.Contains(p));

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int now = BlockAt(e.Location);
            if (now == hover)
                return;
            hover = now;
            Cursor = hover < 0 ? Cursors.Default : Cursors.Hand;
            tip.Show(hover < 0 ? null
                : T("{0}\n{1}, {2} of this folder\n{3} files\n{4}", items[hover].Name, SizeFormat.Format(items[hover].Size),
                    SizeFormat.Percent(items[hover].Percent), SizeFormat.Count(items[hover].FileCount), items[hover].Path));
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = -1;
            tip.Show(null);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int i = BlockAt(e.Location);
            if (i < 0)
                return;
            SelectedItem = items[i];
            Selected(items[i]);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            int i = BlockAt(e.Location);
            if (i >= 0 && e.Button == MouseButtons.Left)
                Activated(items[i]);
        }
    }
}
