using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Dialog that creates or changes the rule of a program.
    /// </summary>
    internal class RuleEditor : Form
    {
        /// <summary>
        /// One choice of a drop-down.
        /// </summary>
        private class ChoiceItem
        {
            public int Value;
            public string Name;

            public override string ToString() => Name;
        }

        private readonly TextBox name;
        private readonly Label summary, error;
        private readonly ToggleSwitch exclude;
        private readonly DropDown priority, disk, memory, ecoMode, cpu, limit, open, watch, time, action;
        private string path = "";
        public ProcessRule Result;

        private static int Px(int v) => Theme.Px(v);

        public RuleEditor(ProcessRule r, bool isNew)
        {
            Text = isNew ? T("New rule") : T("Change rule");
            Font = Theme.NormalFont;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            int y = Px(18), x = Px(20), lr = Px(190), lc = Px(330);
            path = r.Path;
            name = new TextBox
            {
                Text = r.Name,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Raised,
                ForeColor = Theme.Text,
                Font = Theme.NormalFont
            };
            var process = new FlatButton(T("Browse"), (s, e) => Search());
            Label(T("Program"), x, y, lr);
            name.SetBounds(x + lr, y + Px(2), lc - process.Width - Px(8), Px(26));
            process.Location = new Point(x + lr + lc - process.Width, y - Px(2));
            Controls.Add(name);
            Controls.Add(process);
            y += Px(44);
            Func<string, int, object[], DropDown> line = (t, v, o) =>
            {
                Label(t, x, y, lr);
                var c = List(v, o);
                c.SetBounds(x + lr, y, lc, Px(31));
                Controls.Add(c);
                y += Px(39);
                return c;
            };
            cpu = line(T("Where it runs"), r.Cpu,
                new object[] { -1, T("Automatic"), 0, T("Always on CPU0"), 1, T("Always on CPU1"), 2, T("On both CPUs") });
            limit = line(T("Usage limit"), r.CpuLimit,
                new object[] { 0, T("No limit"), 75, T("Up to 75% of the CPU"), 50, T("Up to 50% of the CPU"), 25,
                    T("Up to 25% of the CPU"), 10, T("Up to 10% of the CPU") });
            priority = line(T("Processor priority"), r.Priority,
                new object[] { -1, T("Leave as is"), 0, T("Low"), 1, T("Below normal"), 2, T("Normal"), 3, T("Above normal"), 4,
                    T("High") });
            disk = line(T("Disk priority"), r.DiskPriority,
                new object[] { -1, T("Leave as is"), 0, T("Very low"), 1, T("Low"), 2, T("Normal") });
            memory = line(T("Memory priority"), r.MemoryPriority,
                new object[] { -1, T("Leave as is"), 1, T("Very low"), 2, T("Low"), 3, T("Medium"), 4, T("Below normal"), 5, T("Normal") });
            ecoMode = line(T("Efficiency mode"), r.EcoMode,
                new object[] { -1, T("Leave as is"), 1, T("On: saves power"), 0, T("Off: full speed") });
            open = line(T("Open and close"), r.LaunchPolicy,
                new object[] { 0, T("Normal"), ProcessRule.Close, T("Always close it when it opens"), ProcessRule.Reopen,
                    T("Reopen it if it closes"), 1, T("Only 1 instance"), 2, T("Up to 2 instances"), 3, T("Up to 3 instances"), 5,
                    T("Up to 5 instances") });
            // Watch: positive = percent of the CPU, negative = MB of RAM.
            watch = line(T("Watch"), r.WatchCpu > 0 ? r.WatchCpu : -r.WatchRamMb,
                new object[] { 0, T("Do not watch"), 25, T("CPU above 25%"), 50, T("CPU above 50%"), 75, T("CPU above 75%"), 90,
                    T("CPU above 90%"), -2048, T("RAM above 2 GB"), -4096, T("RAM above 4 GB"), -8192, T("RAM above 8 GB"), -16384,
                    T("RAM above 16 GB"), -32768, T("RAM above 32 GB") });
            time = line(T("    for how long"), r.WatchSeconds,
                new object[] { 10, T("10 seconds"), 30, T("30 seconds"), 60, T("1 minute"), 300, T("5 minutes") });
            action = line(T("    and then"), r.WatchAction,
                new object[] { 0, T("Just log it"), 1, T("Lower its priority for 5 minutes"), 2, T("Close the program"), 3,
                    T("Close and open again") });
            exclude = new ToggleSwitch(T("Automatic balance leaves this program alone"), r.ExcludeFromBalance)
            {
                Location = new Point(x, y + Px(2))
            };
            Controls.Add(exclude);
            y += Px(34);
            summary = Label("", x, y, lr + lc);
            summary.AutoEllipsis = false;
            summary.TextAlign = ContentAlignment.TopLeft;
            summary.Height = Px(54);
            y += Px(58);
            error = Label("", x, y, lr + lc);
            error.ForeColor = Theme.Amber;
            y += Px(30);
            var ok = new FlatButton(T("Save rule"), (s, e) => Save())
            {
                IsPrimary = true
            };
            var no = new FlatButton(T("Cancel"), (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
            });
            no.Location = new Point(x + lr + lc - no.Width, y);
            ok.Location = new Point(no.Left - Px(8) - ok.Width, y);
            Controls.Add(ok);
            Controls.Add(no);
            ClientSize = new Size(x * 2 + lr + lc, y + Px(52));
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                    DialogResult = DialogResult.Cancel;
            };
            foreach (var c in new[]
            {
                cpu,
                limit,
                priority,
                disk,
                memory,
                ecoMode,
                open,
                watch,
                time,
                action
            }

            )
                c.SelectedIndexChanged += (s, e) => UpdateForm();
            exclude.CheckedChanged += (s, e) => UpdateForm();
            name.TextChanged += (s, e) => error.Text = "";
            UpdateForm();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int v = 1;
                NativeMethods.DwmSetWindowAttribute(Handle, 20, ref v, 4);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }

        private Label Label(string t, int x, int y, int w)
        {
            var l = new Label
            {
                Text = t,
                ForeColor = Theme.Muted,
                Font = Theme.NormalFont,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft
            };
            l.SetBounds(x, y, w - Px(6), Px(28));
            Controls.Add(l);
            return l;
        }

        private static DropDown List(int v, object[] o)
        {
            var c = new DropDown(Px(330));
            int q = -1;
            for (int i = 0; i < o.Length; i += 2)
            {
                c.Items.Add(new ChoiceItem { Value = (int)o[i], Name = (string)o[i + 1] });
                if ((int)o[i] == v)
                    q = i / 2;
            }

            if (q < 0)
            {
                c.Items.Add(new ChoiceItem { Value = v, Name = T("As stored in the settings file: {0}", Math.Abs(v)) });
                q = c.Items.Count - 1;
            }

            c.SelectedIndex = q;
            return c;
        }

        private static int SelectedValue(DropDown c) => ((ChoiceItem)c.SelectedItem).Value;

        private ProcessRule Build()
        {
            int g = SelectedValue(watch);
            return new ProcessRule
            {
                Name = name.Text.Trim(),
                Path = path,
                Priority = SelectedValue(priority),
                DiskPriority = SelectedValue(disk),
                MemoryPriority = SelectedValue(memory),
                EcoMode = SelectedValue(ecoMode),
                Cpu = SelectedValue(cpu),
                CpuLimit = SelectedValue(limit),
                LaunchPolicy = SelectedValue(open),
                WatchCpu = Math.Max(0, g),
                WatchRamMb = Math.Max(0, -g),
                WatchSeconds = SelectedValue(time),
                WatchAction = SelectedValue(action),
                ExcludeFromBalance = exclude.Checked
            };
        }

        private void UpdateForm()
        {
            bool v = SelectedValue(watch) != 0;
            time.Enabled = action.Enabled = v;
            summary.Text = T("Summary: {0}", Build().Describe());
            error.Text = "";
        }

        private void Search()
        {
            using (var d = new OpenFileDialog
            {
                Filter = T("Programs (*.exe)|*.exe"),
                Title = T("Choose the program")
            }

            )
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    name.Text = Path.GetFileName(d.FileName);
                    path = d.FileName;
                }
        }

        private void Save()
        {
            var r = Build();
            if (r.Name.IndexOfAny(new[] { '\\', '/' }) >= 0)
                r.Name = Path.GetFileName(r.Name);
            if (r.Name != "" && !r.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                r.Name += ".exe";
            if (r.Name == "" || r.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || r.Name.IndexOf('|') >= 0)
            {
                error.Text = T("Type the program name, such as chrome.exe.");
                return;
            }

            if (Engine.IsProtected(r.Name) || r.Name.Equals("NumaDeck.exe", StringComparison.OrdinalIgnoreCase))
            {
                error.Text = T("This one cannot have a rule, for safety.");
                return;
            }

            if (r.Describe() == T("Nothing"))
            {
                error.Text = T("Choose at least one option.");
                return;
            }

            if (!r.Name.Equals(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase))
                r.Path = "";
            if ((r.LaunchPolicy == ProcessRule.Close || r.LaunchPolicy > 0 || r.WatchCpu + r.WatchRamMb > 0 && r.WatchAction >= 2)
                && MessageBox.Show(this,
                    T("{0} may be closed at once, without asking to save. Unsaved work is lost.{1}\n\nCreate the rule anyway?", r.Name,
                        r.LaunchPolicy > 0 ? T("\n\nEach process counts as one instance. Chrome, Discord and similar programs open several on purpose and may stop working.")
                            : ""),
                    Text, MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            Result = r;
            DialogResult = DialogResult.OK;
        }
    }
}
