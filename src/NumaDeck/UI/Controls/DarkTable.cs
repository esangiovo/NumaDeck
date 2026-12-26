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
                Theme.DrawText(e.Graphics, e.Header.Text, Theme.SmallFont,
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
                Theme.DrawText(e.Graphics, e.SubItem.Text, Theme.NormalFont,
                    new Rectangle(e.Bounds.X + Theme.Px(8), e.Bounds.Y, e.Bounds.Width - Theme.Px(10), e.Bounds.Height),
                    e.SubItem.ForeColor, Theme.LeftAlign | TextFormatFlags.NoPadding);
            };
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
