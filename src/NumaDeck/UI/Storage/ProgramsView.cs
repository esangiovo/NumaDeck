using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Programs tab: what is installed and how much space each program really uses.
    /// </summary>
    internal class ProgramsView : StorageView
    {
        private const int MeasuredAtOnce = 4;

        private readonly ItemTable<InstalledProgram> table = new ItemTable<InstalledProgram> { Dock = DockStyle.Fill };
        private readonly TextBox search = new TextBox
        {
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            Font = Theme.MediumFont
        };
        private readonly Label summary;
        private List<InstalledProgram> programs;
        private CancellationTokenSource cancellation;
        private long largest = 1;

        public ProgramsView(StorageSession session) : base(session)
        {
            table.AddColumn(T("Program"), 300, x => x.Name);
            table.AddColumn(T("Size"), 110, x => x.Size == 0 ? T("unknown") : (x.IsMeasured ? "" : "~ ") + SizeFormat.Format(x.Size), x => x.Size,
                x => (double)x.Size / largest, x => Theme.Text);
            table.AddColumn(T("Publisher"), 200, x => x.Publisher);
            table.AddColumn(T("Version"), 120, x => x.Version);
            table.AddColumn(T("Installed on"), 110, x => x.InstalledOn == null ? "" : x.InstalledOn.Value.ToShortDateString(), x => x.InstalledOn);
            table.SortBy(1);
            table.SelectionChanged += Select;
            table.Activated += x => ShowInExplorer(x.Location);
            var toolbar = CreateToolbar();
            AddLabel(toolbar, T("Search"), 52);
            search.Width = Px(220);
            search.Margin = new Padding(0, Px(2), Px(12), 0);
            search.TextChanged += (s, e) => ShowList();
            toolbar.Controls.Add(search);
            AddButton(toolbar, T("Read again"), Load);
            AddButton(toolbar, T("Windows apps"), () => WindowsShell.Run("ms-settings:appsfeatures"));
            summary = AddLabel(toolbar, "", 420);
            Controls.Add(table);
            Controls.Add(CreateGap());
            Controls.Add(Details);
            Controls.Add(toolbar);
            Select(null);
        }

        public override string Title => T("Programs");

        public override void Open()
        {
            if (programs == null)
                Load();
            else if (UseScan())
                ShowList();
        }

        // async void: started by events.
        private async void Load()
        {
            if (cancellation != null)
                cancellation.Cancel();
            var own = cancellation = new CancellationTokenSource();
            summary.Text = T("Reading the list of programs");
            var list = await Task.Run((Func<List<InstalledProgram>>)InstalledPrograms.Load);
            if (own.IsCancellationRequested)
                return;
            programs = list;
            UseScan();
            ShowList();
            await MeasureFolders(own.Token);
        }

        /// <summary>The size in the registry is often wrong, so each folder is measured.</summary>
        private async Task MeasureFolders(CancellationToken cancel)
        {
            var pending = programs.FindAll(p => !p.IsMeasured && InstalledPrograms.CanMeasure(p.Location));
            int done = 0;
            using (var slots = new SemaphoreSlim(MeasuredAtOnce))
            {
                var tasks = pending.ConvertAll(async p =>
                {
                    await slots.WaitAsync(cancel);
                    try
                    {
                        var total = await Task.Run(() => FolderReader.Measure(p.Location, null, cancel), cancel);
                        SetSize(p, total.Bytes);
                        summary.Text = T("Measuring folders: {0} of {1}", ++done, pending.Count);
                    }
                    finally
                    {
                        slots.Release();
                    }
                });
                try
                {
                    await Task.WhenAll(tasks);
                }
                catch (OperationCanceledException)
                {
                    // Read again was clicked: the new reading takes over.
                    return;
                }
            }

            ShowList();
        }

        private static void SetSize(InstalledProgram p, long bytes)
        {
            p.IsMeasured = true;
            if (bytes > 0)
                p.Size = bytes;
        }

        /// <summary>Folders already read in the Folders tab do not need to be measured again.</summary>
        private bool UseScan()
        {
            if (Session.Current == null)
                return false;
            bool changed = false;
            foreach (var p in programs)
            {
                if (p.IsMeasured || !InstalledPrograms.CanMeasure(p.Location))
                    continue;
                var node = Session.Current.Root.Find(p.Location);
                if (node == null)
                    continue;
                SetSize(p, node.TotalSize);
                changed = true;
            }

            return changed;
        }

        private void ShowList()
        {
            if (programs == null)
                return;
            var visible = programs.FindAll(p => p.Matches(search.Text.Trim()));
            long total = 0;
            largest = 1;
            foreach (var p in visible)
            {
                total += p.Size;
                largest = Math.Max(largest, p.Size);
            }

            table.SetItems(visible);
            summary.Text = T("{0} programs, {1} in total", visible.Count, SizeFormat.Format(total));
        }

        private void Select(InstalledProgram p)
        {
            if (p == null)
            {
                Details.SetText(T("Choose a program"),
                    T("The sign ~ marks a size declared by the installer. The others were measured in the program's folder."));
                Details.SetButtons();
                return;
            }

            Details.SetText(p.Name, p.Location ?? T("The installer did not say where the program is."));
            var buttons = new List<FlatButton>();
            if (p.Location != null)
                buttons.Add(OpenButton(p.Location));
            if (p.UninstallCommand != null)
                buttons.Add(new FlatButton(T("Uninstall"), (s, e) => Uninstall(p)));
            Details.SetButtons(buttons.ToArray());
        }

        private void Uninstall(InstalledProgram p)
        {
            if (MessageBox.Show(FindForm(),
                T("Open the uninstaller of {0}?\n\nThe program's own uninstaller opens and guides the removal. Nothing is removed until you confirm there.",
                    p.Name),
                T("Uninstall"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            var command = InstalledProgram.SplitCommand(p.UninstallCommand);
            Session.Report(WindowsShell.Run(command[0], command[1])
                ? T("Uninstaller of {0} opened. When it finishes, click Read again.", p.Name)
                : T("Could not open the uninstaller. Use Windows apps to remove it."));
        }
    }
}
