using System;
using System.Collections.Generic;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    // Games found on the PC, waiting for the user to confirm, and the notice when one opens.
    internal partial class MainWindow
    {
        private const int NoticeMs = 5000;

        /// <summary>What to do if the user clicks the last notice next to the clock.</summary>
        private Action noticeAction;

        private bool isAskingGames;

        private void Notify(string title, string text, ToolTipIcon kind, Action onClick)
        {
            noticeAction = onClick;
            icon.ShowBalloonTip(NoticeMs, title, text, kind);
        }

        private bool IsInTray => !Visible || WindowState == FormWindowState.Minimized;

        private List<InstalledGame> GamesToConfirm()
        {
            List<InstalledGame> l = null;
            engine.WithLock(() => l = engine.Config.Installed.With(GameAnswer.New, GameAnswer.Waiting));
            l.Sort((a, b) => a.CountsAsGame != b.CountsAsGame ? (a.CountsAsGame ? -1 : 1)
                : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return l;
        }

        /// <summary>Runs after each cycle, on the thread of the timer.</summary>
        private void CheckGames()
        {
            var started = engine.TakeStartedGames();
            var found = engine.TakeNewGames();
            if (started.Count == 0 && found.Count == 0 || IsDisposed || !IsHandleCreated)
                return;
            BeginInvoke((Action)(() =>
            {
                if (engine.Config.NotifyGameStart && IsInTray)
                    started.ForEach(x => Notify(x.Title, x.Text, x.IsPlaced ? ToolTipIcon.Info : ToolTipIcon.Warning, BringUp));
                if (found.Count > 0)
                    AnnounceGames(found);
            }));
        }

        private void AnnounceGames(List<InstalledGame> found)
        {
            bannerDismissed = false;
            ShowBanner();
            if (Form.ActiveForm == this)
            {
                AskGames();
                return;
            }

            Notify(found.Count == 1 ? T("Game found: {0}", found[0].Name) : T("{0} games found", found.Count),
                T("Click to confirm which ones go to the processor of the games."), ToolTipIcon.Info, () =>
                {
                    BringUp();
                    AskGames();
                });
        }

        private void AskGames()
        {
            var games = GamesToConfirm();
            if (isAskingGames || games.Count == 0)
                return;
            isAskingGames = true;
            var answers = GamesFoundDialog.Ask(this, games);
            isAskingGames = false;
            if (answers == null)
            {
                ShowBanner();
                return;
            }

            int accepted = 0;
            engine.WithLock(() =>
            {
                foreach (var x in answers)
                {
                    x.Key.Answer = x.Value ? GameAnswer.Yes : GameAnswer.No;
                    accepted += x.Value ? 1 : 0;
                }
            });
            engine.Log.Add(LogKind.Game, T("You confirmed {0} of the {1} games found", accepted, answers.Count));
            RefreshNow();
            ShowBanner();
        }

        /// <summary>Button of the settings: looks right now, instead of waiting for the next time.</summary>
        private void FindGamesNow()
        {
            findGamesButton.Enabled = false;
            RunInBackground(() =>
            {
                try
                {
                    engine.SearchGames();
                }
                finally
                {
                    BeginInvoke((Action)ShowSearchResult);
                }
            });
        }

        private void ShowSearchResult()
        {
            findGamesButton.Enabled = true;
            engine.TakeNewGames(); // The user is already looking, so no notice is needed.
            ShowSettings();
            ShowBanner();
            if (GamesToConfirm().Count > 0)
                AskGames();
            else
                MessageBox.Show(this, T("No new game found. The ones you confirmed are in the list."), Text);
        }
    }
}
