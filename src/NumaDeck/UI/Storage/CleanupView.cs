using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Cleanup tab: how much is piled up in the usual places, and the way to clear each one. Deletes nothing by itself.
    /// </summary>
    internal class CleanupView : StorageView
    {
        private readonly HibernationActions hibernation;
        private readonly ItemTable<CleanupPlace> table = new ItemTable<CleanupPlace> { Dock = DockStyle.Fill };
        private readonly Label summary;
        private List<CleanupPlace> places;
        private CancellationTokenSource cancellation;
        private long largest = 1;

        public CleanupView(StorageSession session, HibernationActions hibernationActions) : base(session)
        {
            hibernation = hibernationActions;
            hibernation.Changed += () =>
            {
                if (places != null)
                    Measure();
            };
            table.AddColumn(T("Place"), 300, x => x.Title);
            table.AddColumn(T("Size"), 130, x => x.Total == null ? T("measuring") : SizeFormat.Format(x.Bytes), x => x.Bytes,
                x => (double)x.Bytes / largest, x => Theme.Text);
            table.AddColumn(T("Files"), 100, x => x.Total == null ? "" : SizeFormat.Count(x.Total.Files),
                x => x.Total == null ? 0 : x.Total.Files);
            table.AddColumn(T("Can it be cleared?"), 300, x => NameOf(x.Safety), null, null, x => ColorOf(x.Safety));
            table.IsSame = (a, b) => a.Title == b.Title;
            table.SortBy(1);
            table.SelectionChanged += Select;
            table.Activated += x => OpenPlace(x.OpenTarget);
            var toolbar = CreateToolbar();
            AddButton(toolbar, T("Windows Disk Cleanup"), () => WindowsShell.Run("cleanmgr.exe"));
            AddButton(toolbar, T("Storage Sense"), () => WindowsShell.Run("ms-settings:storagesense"));
            AddButton(toolbar, T("Measure again"), Measure);
            summary = AddLabel(toolbar, "", 420);
            Controls.Add(table);
            Controls.Add(CreateGap());
            Controls.Add(Details);
            Controls.Add(toolbar);
            Select(null);
        }

        public override string Title => T("Cleanup");

        public override void Open()
        {
            if (places == null)
                Measure();
        }

        private static string NameOf(CleanupSafety safety)
            => safety == CleanupSafety.Safe ? T("Yes, it is safe") : safety == CleanupSafety.Review ? T("Check first, it may be yours")
                : T("Adjust with the buttons");

        private static Color ColorOf(CleanupSafety safety)
            => safety == CleanupSafety.Safe ? Theme.GameColor : safety == CleanupSafety.Review ? Theme.Amber : Theme.AppColor;

        // async void: started by events. Every place is measured at the same time and appears as soon as it is ready.
        private async void Measure()
        {
            if (cancellation != null)
                cancellation.Cancel();
            var own = cancellation = new CancellationTokenSource();
            places = CleanupPlaces.FindAll();
            ShowList();
            var tasks = places.ConvertAll(async place =>
            {
                var total = await Task.Run(() => place.Measure(own.Token), own.Token);
                if (own.IsCancellationRequested)
                    return;
                place.Total = total;
                ShowList();
            });
            try
            {
                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException)
            {
                // Measure again was clicked: the new measurement takes over.
            }
        }

        private void ShowList()
        {
            long total = 0;
            largest = 1;
            foreach (var p in places)
            {
                largest = Math.Max(largest, p.Bytes);
                if (p.Safety != CleanupSafety.Adjust)
                    total += p.Bytes;
            }

            table.SetItems(places);
            bool isReady = places.TrueForAll(p => p.Total != null);
            summary.Text = isReady ? T("Up to {0} can be freed", SizeFormat.Format(total)) : T("Measuring: {0} so far", SizeFormat.Format(total));
        }

        private void Select(CleanupPlace place)
        {
            if (place == null)
            {
                Details.SetText(T("NumaDeck deletes nothing"),
                    T("Choose a place to see what it is and how to clear it. Windows Disk Cleanup is the safest way for the Windows items."));
                Details.SetButtons();
                return;
            }

            Details.SetText(place.Title, place.Description);
            if (place.Safety == CleanupSafety.Adjust)
                Details.SetButtons(hibernation.CreateButtons());
            else
                Details.SetButtons(new FlatButton(T("Show in Explorer"), (s, e) => OpenPlace(place.OpenTarget)));
        }

        private void OpenPlace(string target)
        {
            if (target == null)
                return;
            if (target.StartsWith("shell:"))
                WindowsShell.OpenInExplorer(target);
            else if (Directory.Exists(target))
                WindowsShell.Show(target);
            else
                Session.Report(T("This PC does not have this folder: {0}", target));
        }
    }
}
