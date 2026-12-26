using System;
using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Table with the dark theme.
    /// </summary>
    internal class DarkTable : ListView
    {
        /// <summary>Column with the sort arrow; -1 for none.</summary>
        protected int SortColumn = -1;
        protected bool IsDescending;

        public DarkTable(params object[] columnDefs)
        {
            View = View.Details;
            FullRowSelect = true;
            VirtualMode = true;
            OwnerDraw = true;
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            Font = Theme.NormalFont;
            MultiSelect = false;
            HideSelection = false;
            for (int i = 0; i < columnDefs.Length; i += 2)
                Columns.Add((string)columnDefs[i], Theme.Px((int)columnDefs[i + 1]));
            SmallImageList = new ImageList
            {
                ImageSize = new Size(1, Theme.Px(26))
            };
            Theme.EnableDoubleBuffer(this);
            DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(Theme.Raised))
                    e.Graphics.FillRectangle(b, e.Bounds);
                string arrow = e.ColumnIndex != SortColumn ? "" : IsDescending ? "  \u25BE" : "  \u25B4";
                Theme.DrawText(e.Graphics, e.Header.Text + arrow, Theme.SmallFont,
                    new Rectangle(e.Bounds.X + Theme.Px(8), e.Bounds.Y, e.Bounds.Width - Theme.Px(10), e.Bounds.Height), Theme.Muted,
                    Theme.LeftAlign | TextFormatFlags.NoPadding);
            };
            DrawItem += (s, e) =>
            {
            };
            DrawSubItem += (s, e) =>
            {
                bool selected = SelectedIndices.Count > 0 && SelectedIndices[0] == e.ItemIndex;
                using (var b = new SolidBrush(selected ? Theme.Hover : Theme.Panel))
                    e.Graphics.FillRectangle(b, e.Bounds);
                DrawBehindText(e);
                Theme.DrawText(e.Graphics, e.SubItem.Text, Theme.NormalFont,
                    new Rectangle(e.Bounds.X + Theme.Px(8), e.Bounds.Y, e.Bounds.Width - Theme.Px(10), e.Bounds.Height),
                    e.SubItem.ForeColor, Theme.LeftAlign | TextFormatFlags.NoPadding);
            };
        }

        /// <summary>For tables that show a bar in a cell.</summary>
        protected virtual void DrawBehindText(DrawListViewSubItemEventArgs e)
        {
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseDarkFrame(this, "DarkMode_Explorer");
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            StretchColumn();
        }

        public void StretchColumn()
        {
            if (Columns.Count == 0)
                return;
            int t = 0;
            for (int i = 0; i < Columns.Count - 1; i++)
                t += Columns[i].Width;
            int w = ClientSize.Width - t;
            if (w > 60 && Columns[Columns.Count - 1].Width != w)
                Columns[Columns.Count - 1].Width = w;
        }
    }
}
