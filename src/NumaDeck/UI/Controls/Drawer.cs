using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Side panel with the details of a core, process, driver or part.
    /// </summary>
    internal class Drawer : Panel
    {
        private readonly DetailsView body = new DetailsView();
        private readonly FlatButton closeButton, backButton;
        private readonly List<FlatButton> actionBar = new List<FlatButton>();
        private string title = "", subtitle = "", icon;
        public event Action CloseRequested = delegate
        {
        };
        public event Action BackRequested = delegate
        {
        };

        private static int Px(int v) => Theme.Px(v);

        public Drawer()
        {
            BackColor = Theme.Panel;
            Visible = false;
            Theme.EnableDoubleBuffer(this);
            closeButton = new FlatButton(T("Close"), (s, e) => CloseRequested());
            backButton = new FlatButton(T("Back"), (s, e) => BackRequested())
            {
                Visible = false
            };
            Controls.Add(body);
            Controls.Add(closeButton);
            Controls.Add(backButton);
        }

        public bool CanGoBack
        {
            set
            {
                if (backButton.Visible != value)
                {
                    backButton.Visible = value;
                    PerformLayout();
                }
            }
        }

        public void SetHeader(string t, string s, string ic)
        {
            if (t == title && s == subtitle && ic == icon)
                return;
            title = t;
            subtitle = s;
            icon = ic;
            Invalidate();
        }

        public void SetActions(params FlatButton[] b)
        {
            foreach (var x in actionBar)
            {
                Controls.Remove(x);
                x.Dispose();
            }

            actionBar.Clear();
            foreach (var x in b)
            {
                actionBar.Add(x);
                Controls.Add(x);
            }

            PerformLayout();
        }

        public void SetItems(List<DrawerItem> l, bool header)
        {
            body.SetItems(l, header);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (closeButton == null)
                return;
            int x = Width - Px(16) - closeButton.Width;
            closeButton.Location = new Point(x, Px(16));
            backButton.Location = new Point(x - Px(8) - backButton.Width, Px(16));
            int y = Height;
            if (actionBar.Count > 0)
            {
                int ax = Px(16);
                y = Height - Px(50);
                foreach (var b in actionBar)
                {
                    b.Location = new Point(ax, y + Px(6));
                    ax += b.Width + Px(8);
                }
            }

            body.SetBounds(Px(2), Px(76), Math.Max(10, Width - Px(4)), Math.Max(10, y - Px(78)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var p = new Pen(Theme.Line, Px(2)))
                g.DrawLine(p, 1, 0, 1, Height);
            int x = Px(20), end = (backButton.Visible ? backButton.Left : closeButton.Left) - Px(10);
            if (icon != null)
            {
                Theme.DrawIcon(g, icon == "" ? null : icon, title, new Rectangle(x, Px(20), Px(32), Px(32)));
                x += Px(44);
            }

            Theme.DrawText(g, title, Theme.MediumFont, new Rectangle(x, Px(14), end - x, Px(26)), Theme.Text,
                Theme.LeftAlign | TextFormatFlags.NoPadding);
            Theme.DrawText(g, subtitle, Theme.SmallFont, new Rectangle(x, Px(41), end - x, Px(20)), Theme.Muted,
                Theme.LeftAlign | TextFormatFlags.NoPadding);
            using (var p = new Pen(Theme.Line))
            {
                g.DrawLine(p, Px(2), Px(74), Width, Px(74));
                if (actionBar.Count > 0)
                    g.DrawLine(p, Px(2), Height - Px(52), Width, Height - Px(52));
            }
        }
    }
}
