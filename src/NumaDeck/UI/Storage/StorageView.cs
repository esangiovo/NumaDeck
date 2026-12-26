using System;
using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Base of the tabs of the Storage page.
    /// </summary>
    internal abstract class StorageView : Panel
    {
        protected readonly StorageSession Session;
        protected readonly DetailsBar Details = new DetailsBar();

        protected StorageView(StorageSession session)
        {
            Session = session;
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            Visible = false;
        }

        public abstract string Title { get; }

        /// <summary>The tab came to the front or the scan changed while it was in front.</summary>
        public abstract void Open();

        protected static int Px(int v) => Theme.Px(v);

        /// <summary>Strip above a list, for filters and buttons.</summary>
        protected static FlowLayoutPanel CreateToolbar() => new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = Px(44),
            WrapContents = false,
            BackColor = Theme.Background
        };

        protected static FlatButton AddButton(FlowLayoutPanel toolbar, string text, Action action)
        {
            var button = new FlatButton(text, (s, e) => action()) { Margin = new Padding(0, 0, Px(8), 0) };
            toolbar.Controls.Add(button);
            return button;
        }

        protected static Label AddLabel(FlowLayoutPanel toolbar, string text, int width)
        {
            var label = new Label
            {
                Text = text,
                Font = Theme.NormalFont,
                ForeColor = Theme.Muted,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(Px(width), Px(34)),
                Margin = new Padding(0, 0, Px(8), 0),
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            toolbar.Controls.Add(label);
            return label;
        }

        /// <summary>Gap between the list and the details below it.</summary>
        protected static Panel CreateGap() => new Panel { Dock = DockStyle.Bottom, Height = Px(8), BackColor = Theme.Background };

        protected FlatButton OpenButton(string path) => new FlatButton(T("Show in Explorer"), (s, e) => ShowInExplorer(path));

        protected FlatButton CopyButton(string path) => new FlatButton(T("Copy path"), (s, e) =>
        {
            try
            {
                Clipboard.SetText(path);
                Session.Report(T("Copied: {0}", path));
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                Session.Report(T("Another program is holding the clipboard. Try again."));
            }
        });

        protected void ShowInExplorer(string path)
        {
            if (!WindowsShell.Show(path))
                Session.Report(T("It no longer exists: {0}", path));
        }
    }
}
