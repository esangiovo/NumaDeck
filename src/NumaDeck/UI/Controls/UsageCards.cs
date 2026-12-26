using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Cards with a usage bar, side by side or one above the other. The vertical form lets the user choose one.
    /// </summary>
    internal class UsageCards : Control
    {
        private const int CardHeight = 76, NoteHeight = 18, Gap = 8;

        private readonly bool isVertical;
        private List<UsageCard> cards = new List<UsageCard>();
        private int selected = -1, hover = -1;

        public event Action SelectionChanged = delegate
        {
        };
        public event Action Activated = delegate
        {
        };

        public UsageCards(bool vertical)
        {
            isVertical = vertical;
            TabStop = vertical;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>Selected card, in the vertical form; -1 for none.</summary>
        public int SelectedIndex
        {
            get
            {
                return selected;
            }

            set
            {
                if (selected == value)
                    return;
                selected = value;
                Invalidate();
                SelectionChanged();
            }
        }

        public int NeededHeight => isVertical ? cards.Count * Theme.Px(CardHeight + NoteHeight + Gap) : Theme.Px(CardHeight);

        public void SetCards(List<UsageCard> list)
        {
            cards = list;
            Invalidate();
        }

        private Rectangle BoundsOf(int i)
        {
            int height = Theme.Px(isVertical ? CardHeight + NoteHeight : CardHeight), gap = Theme.Px(Gap);
            if (isVertical)
                return new Rectangle(0, i * (height + gap), Width, height);
            int width = (Width - gap * (cards.Count - 1)) / Math.Max(1, cards.Count);
            return new Rectangle(i * (width + gap), 0, width, height);
        }

        private int CardAt(Point p)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (BoundsOf(i).Contains(p))
                    return i;
            }

            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int now = isVertical ? CardAt(e.Location) : -1;
            if (now == hover)
                return;
            hover = now;
            Cursor = hover < 0 ? Cursors.Default : Cursors.Hand;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!isVertical || CardAt(e.Location) < 0)
                return;
            Focus();
            SelectedIndex = CardAt(e.Location);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (isVertical && CardAt(e.Location) >= 0)
                Activated();
        }

        protected override bool IsInputKey(Keys k) => k == Keys.Up || k == Keys.Down || base.IsInputKey(k);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Down && selected < cards.Count - 1)
                SelectedIndex++;
            else if (e.KeyCode == Keys.Up && selected > 0)
                SelectedIndex--;
            else if (e.KeyCode == Keys.Enter && selected >= 0)
                Activated();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent == null ? Theme.Background : Parent.BackColor);
            for (int i = 0; i < cards.Count; i++)
                DrawCard(g, cards[i], BoundsOf(i), i == selected, i == hover);
        }

        private static void DrawCard(Graphics g, UsageCard card, Rectangle r, bool isSelected, bool isHover)
        {
            Theme.FillRounded(g, r, Theme.Px(8), isSelected ? Theme.Hover : isHover ? Theme.Raised : Theme.Panel);
            int x = r.X + Theme.Px(12), width = r.Width - Theme.Px(24), valueWidth = Theme.MeasureWidth(card.Value ?? "", Theme.StrongFont);
            Theme.DrawText(g, card.Title, Theme.StrongFont, new Rectangle(x, r.Y + Theme.Px(8), width - valueWidth - Theme.Px(8), Theme.Px(20)),
                Theme.Text, Theme.LeftAlign | TextFormatFlags.NoPadding);
            Theme.DrawText(g, card.Value, Theme.StrongFont, new Rectangle(x, r.Y + Theme.Px(8), width, Theme.Px(20)), Theme.Text,
                Theme.RightAlign | TextFormatFlags.NoPadding);
            if (card.Percent >= 0)
            {
                var bar = new Rectangle(x, r.Y + Theme.Px(35), width, Theme.Px(6));
                Theme.FillRounded(g, bar, Theme.Px(3), Theme.Line);
                bar.Width = (int)(width * Math.Min(100, card.Percent) / 100);
                Theme.FillRounded(g, bar, Theme.Px(3), card.Color ?? ColorOf(card.Percent));
            }

            Theme.DrawText(g, card.Detail, Theme.SmallFont, new Rectangle(x, r.Y + Theme.Px(48), width, Theme.Px(18)), Theme.Muted,
                Theme.LeftAlign | TextFormatFlags.NoPadding);
            Theme.DrawText(g, card.Note, Theme.SmallFont, new Rectangle(x, r.Y + Theme.Px(66), width, Theme.Px(18)), Theme.Muted,
                Theme.LeftAlign | TextFormatFlags.NoPadding);
        }

        private static Color ColorOf(double percent) => percent >= 90 ? Theme.Red : percent >= 75 ? Theme.Amber : Theme.GameColor;
    }
}
