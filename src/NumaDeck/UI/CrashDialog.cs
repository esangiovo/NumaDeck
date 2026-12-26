using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Shows a crash report and lets the user open it as an issue on GitHub. Nothing is sent by the program itself.
    /// </summary>
    internal class CrashDialog : DarkDialog
    {
        private readonly CrashReport report;
        private readonly Label status;

        private CrashDialog(CrashReport crash)
        {
            report = crash;
            Text = AppInfo.Name;
            ClientSize = new Size(Px(660), Px(480));
            int x = Px(24), w = ClientSize.Width - x * 2;
            var title = CreateText(T("Something went wrong"), Theme.LargeFont, Theme.Text);
            title.SetBounds(x, Px(18), w, Px(34));
            var intro = CreateText(
                T("You can report it on GitHub, which helps to fix it. Your browser opens with the text below filled in, and you decide whether to send it. It goes public, so read it first: your user name, the PC name and personal folders were already removed."),
                Theme.NormalFont, Theme.Muted);
            intro.SetBounds(x, Px(56), w, Px(62));
            var text = CreateReader(report.Title + "\n\n" + report.Text);
            text.SetBounds(x, Px(126), w, Px(264));
            status = CreateText("", Theme.SmallFont, Theme.Amber);
            status.SetBounds(x, Px(394), w, Px(20));
            Controls.AddRange(new Control[] { title, intro, text, status });
            var close = new FlatButton(T("Close"), (s, e) => Close());
            var copy = new FlatButton(T("Copy report"), (s, e) => Copy());
            var send = new FlatButton(T("Report on GitHub"), (s, e) => OpenIssue()) { IsPrimary = true };
            if (AppInfo.HasRepository)
                PlaceButtons(ClientSize.Width - x, Px(426), close, copy, send);
            else
                PlaceButtons(ClientSize.Width - x, Px(426), close, copy);
        }

        public static void Ask(CrashReport crash)
        {
            using (var d = new CrashDialog(crash))
                d.ShowDialog();
        }

        private bool Copy()
        {
            try
            {
                Clipboard.SetText(report.Title + "\r\n\r\n" + report.Text);
                status.Text = T("The full report is in the clipboard.");
                return true;
            }
            catch (ExternalException)
            {
                status.Text = T("Another program is holding the clipboard. Try again.");
                return false;
            }
        }

        private void OpenIssue()
        {
            Copy();
            try
            {
                Process.Start(report.IssueUrl(AppInfo.ProjectUrl));
                status.Text = T("The browser is opening. The full report is also in the clipboard.");
            }
            catch (Win32Exception)
            {
                status.Text = T("Could not open the browser. Paste the report at {0}", AppInfo.ProjectUrl + "/issues");
            }
        }
    }
}
