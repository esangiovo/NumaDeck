using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        private void BuildLogPage(Panel t)
        {
            logTable = new DarkTable(T("Time"), 100, T("Type"), 110, T("What happened"), 700);
            showMovedBox = AddToggle(T("Also show every ordinary program that opened"), false);
            var ab = new FlatButton(T("Open the log folder"), (s, e) => WindowsShell.Show(engine.Log.Folder));
            t.Controls.AddRange(new Control[] { logTable, showMovedBox, ab });
            t.Resize += (s, e) =>
            {
                showMovedBox.Location = new Point(0, Px(12));
                ab.Location = new Point(t.Width - ab.Width, Px(6));
                logTable.SetBounds(0, Px(50), t.Width, t.Height - Px(50));
            };
            showMovedBox.CheckedChanged += (s, e) =>
            {
                logVersion = -1;
                UpdateLog();
            };
            string[] n =
            {
                T("Game"),
                T("Program"),
                T("Warning"),
                T("Error"),
                T("General")
            };
            Color[] c =
            {
                Theme.GameColor,
                Theme.Muted,
                Theme.Amber,
                Theme.Red,
                Theme.AppColor
            };
            logTable.RetrieveVirtualItem += (s, e) =>
            {
                if (e.ItemIndex >= eventList.Count)
                {
                    e.Item = new ListViewItem(new[] { "", "", "" });
                    return;
                }

                var l = eventList[e.ItemIndex];
                var it = new ListViewItem(new[] { l.When.ToString("HH:mm:ss"), n[(int)l.Kind], l.Text })
                {
                    UseItemStyleForSubItems = false
                };
                it.SubItems[0].ForeColor = Theme.Muted;
                it.SubItems[1].ForeColor = c[(int)l.Kind];
                it.SubItems[2].ForeColor = Theme.Text;
                e.Item = it;
            };
        }

        private void UpdateLog()
        {
            if (engine.Log.Version == logVersion)
                return;
            logVersion = engine.Log.Version;
            eventList = engine.Log.Read(showMovedBox.Checked);
            logTable.VirtualListSize = eventList.Count;
            logTable.Invalidate();
        }
    }
}
