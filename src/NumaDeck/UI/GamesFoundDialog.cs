using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Shows the games that were found, for the user to confirm which ones really are.
    /// </summary>
    internal class GamesFoundDialog : DarkDialog
    {
        private readonly List<InstalledGame> games;
        private readonly HashSet<InstalledGame> selected = new HashSet<InstalledGame>();
        private readonly ListBox list;
        private readonly FlatButton confirm, all;
        private Dictionary<InstalledGame, bool> answers;

        private GamesFoundDialog(List<InstalledGame> found)
        {
            games = found;
            // What only Windows remembers may be something else, so it starts unchecked.
            foreach (var x in games)
            {
                if (x.CountsAsGame)
                    selected.Add(x);
            }

            Text = AppInfo.Name;
            ClientSize = new Size(Px(620), Px(560));
            int x0 = Px(24), w = ClientSize.Width - x0 * 2;
            var title = CreateText(games.Count == 1 ? T("1 game found") : T("{0} games found", games.Count), Theme.LargeFont, Theme.Text);
            title.SetBounds(x0, Px(18), w, Px(34));
            var intro = CreateText(T("Check the ones that are games. When they open, they go to the processor of the games. The others are treated as ordinary programs."),
                Theme.NormalFont, Theme.Muted);
            intro.SetBounds(x0, Px(56), w, Px(44));
            list = CreateList();
            list.SetBounds(x0, Px(108), w, Px(384));
            Controls.AddRange(new Control[] { title, intro, list });
            confirm = new FlatButton("", (s, e) => Confirm()) { IsPrimary = true };
            all = new FlatButton("", (s, e) => ToggleAll());
            Controls.Add(all);
            PlaceButtons(ClientSize.Width - x0, Px(508), new FlatButton(T("Not now"), (s, e) => Close()));
            Controls.Add(confirm);
            UpdateButtons();
        }

        /// <summary>Returns true or false for each game, or null if the user left it for later.</summary>
        public static Dictionary<InstalledGame, bool> Ask(IWin32Window owner, List<InstalledGame> games)
        {
            using (var d = new GamesFoundDialog(games))
            {
                d.ShowDialog(owner);
                return d.answers;
            }
        }

        private ListBox CreateList()
        {
            var l = new ListBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Panel,
                ForeColor = Theme.Text,
                Font = Theme.NormalFont,
                IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = Px(48)
            };
            l.HandleCreated += (s, e) => Theme.UseDarkFrame(l, "DarkMode_Explorer");
            l.DrawItem += DrawGame;
            foreach (var x in games)
                l.Items.Add(x);
            l.MouseClick += (s, e) => Toggle(l.IndexFromPoint(e.Location));
            l.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Space)
                    return;
                Toggle(l.SelectedIndex);
                e.Handled = e.SuppressKeyPress = true;
            };
            return l;
        }

        private void Toggle(int index)
        {
            if (index < 0 || index >= games.Count)
                return;
            if (!selected.Remove(games[index]))
                selected.Add(games[index]);
            list.Invalidate();
            UpdateButtons();
        }

        private void ToggleAll()
        {
            bool isFull = selected.Count == games.Count;
            selected.Clear();
            if (!isFull)
                selected.UnionWith(games);
            list.Invalidate();
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            confirm.Text = selected.Count == 0 ? T("None is a game") : selected.Count == 1 ? T("Add 1 game") : T("Add {0} games", selected.Count);
            all.Text = selected.Count == games.Count ? T("Uncheck all") : T("Check all");
            confirm.Measure();
            all.Measure();
            all.Location = new Point(Px(24), Px(508));
            var later = Controls[Controls.IndexOf(confirm) - 1];
            later.Location = new Point(ClientSize.Width - Px(24) - later.Width, Px(508));
            confirm.Location = new Point(later.Left - Px(8) - confirm.Width, Px(508));
        }

        private void DrawGame(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            var game = games[e.Index];
            var g = e.Graphics;
            var r = e.Bounds;
            using (var b = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Theme.Raised : Theme.Panel))
                g.FillRectangle(b, r);
            int box = Px(20);
            DrawCheck(g, new Rectangle(r.X + Px(14), r.Y + (r.Height - box) / 2, box, box), selected.Contains(game));
            int x = r.X + Px(48), store = Theme.MeasureWidth(game.StoreName, Theme.SmallFont) + Px(4), width = r.Width - Px(48) - Px(14);
            Theme.DrawText(g, game.Name, Theme.StrongFont, new Rectangle(x, r.Y + Px(5), width - store - Px(8), Px(20)), Theme.Text,
                Theme.LeftAlign | TextFormatFlags.NoPadding);
            Theme.DrawText(g, game.StoreName, Theme.SmallFont, new Rectangle(x, r.Y + Px(5), width, Px(20)), Theme.Muted,
                Theme.RightAlign | TextFormatFlags.NoPadding);
            Theme.DrawText(g, game.Location, Theme.SmallFont, new Rectangle(x, r.Y + Px(25), width, Px(18)), Theme.Muted,
                Theme.LeftAlign | TextFormatFlags.NoPadding);
        }

        private static void DrawCheck(Graphics g, Rectangle r, bool isChecked)
        {
            var mode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRounded(g, r, Px(5), isChecked ? Theme.GameColor : Theme.Hover);
            if (isChecked)
            {
                using (var pen = new Pen(Theme.Background, Px(2)))
                    g.DrawLines(pen, new[]
                    {
                        new PointF(r.X + r.Width * 0.24f, r.Y + r.Height * 0.52f), new PointF(r.X + r.Width * 0.43f, r.Y + r.Height * 0.71f),
                        new PointF(r.X + r.Width * 0.77f, r.Y + r.Height * 0.31f)
                    });
            }

            g.SmoothingMode = mode;
        }

        private void Confirm()
        {
            answers = new Dictionary<InstalledGame, bool>();
            foreach (var x in games)
                answers[x] = selected.Contains(x);
            Close();
        }
    }
}
