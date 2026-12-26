using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        private void BuildRulesPage(Panel t)
        {
            var general = new Panel
            {
                BackColor = Theme.Panel
            };
            var tg = AddLabel(Theme.MediumFont, Theme.Text);
            tg.Text = T("For every program");
            var tp = AddLabel(Theme.MediumFont, Theme.Text);
            tp.Text = T("Rules per program");
            general.Controls.Add(tg);
            balanceToggle = AddToggle(T("Automatic balance: if the apps CPU fills up, briefly lower the priority of heavy background programs"),
                engine.Config.AutoBalance);
            awakeToggle = AddToggle(T("Keep the PC and the screen awake while a game is open"), engine.Config.KeepAwake);
            var lo = AddLabel(Theme.NormalFont, Theme.Text);
            lo.Text = T("Use the Balanced plan when the PC is idle");
            idleCombo = AddCombo(Px(190));
            foreach (var v in IdleChoices)
                idleCombo.Items.Add(v == 0 ? T("Never") : v == 60 ? T("For 1 hour") : T("For {0} minutes", v));
            idleCombo.SelectedIndex = Math.Max(0, Array.IndexOf(IdleChoices, engine.Config.IdleMinutes));
            if (idleCombo.SelectedIndex == 0 && engine.Config.IdleMinutes > 0)
            {
                idleCombo.Items.Add(T("For {0} minutes", engine.Config.IdleMinutes));
                idleCombo.SelectedIndex = IdleChoices.Length;
            }

            general.Controls.AddRange(new Control[] { balanceToggle, awakeToggle, lo, idleCombo });
            ruleTable = new DarkTable(T("Program"), 240, T("Open now"), 120, T("What the rule does"), 600);
            emptyLabel = AddLabel(Theme.NormalFont, Theme.Muted);
            emptyLabel.BackColor = Theme.Panel;
            emptyLabel.TextAlign = ContentAlignment.MiddleCenter;
            emptyLabel.Text = T("No rules yet. Create one here or right-click a program in the Processes tab.");
            var isNew = new FlatButton(T("New rule"), (s, e) => EditRule(new ProcessRule(), true))
            {
                IsPrimary = true
            };
            var change = new FlatButton(T("Change"), (s, e) =>
            {
                var r = SelectedRule();
                if (r != null)
                    EditRule(r, false);
            });
            var removes = new FlatButton(T("Remove"), (s, e) => RemoveRule());
            t.Controls.AddRange(new Control[] { general, tp, isNew, change, removes, emptyLabel, ruleTable });
            t.Resize += (s, e) =>
            {
                general.SetBounds(0, Px(4), t.Width, Px(148));
                int p = Px(20);
                tg.SetBounds(p, Px(8), t.Width - p * 2, Px(32));
                balanceToggle.Location = new Point(p, Px(44));
                awakeToggle.Location = new Point(p, Px(74));
                lo.SetBounds(p, Px(106), Px(340), Px(28));
                idleCombo.Location = new Point(p + Px(344), Px(106));
                int y = Px(166);
                removes.Location = new Point(t.Width - removes.Width, y);
                change.Location = new Point(removes.Left - Px(8) - change.Width, y);
                isNew.Location = new Point(change.Left - Px(8) - isNew.Width, y);
                tp.SetBounds(0, y, Math.Max(Px(50), isNew.Left), Px(34));
                ruleTable.SetBounds(0, y + Px(44), t.Width, Math.Max(Px(40), t.Height - y - Px(44)));
                emptyLabel.SetBounds(Px(10), y + Px(100), t.Width - Px(20), Px(40));
            };
            balanceToggle.CheckedChanged += (s, e) =>
            {
                engine.WithLock(() => engine.Config.AutoBalance = balanceToggle.Checked);
                engine.Config.Save();
                engine.Log.Add(LogKind.General, T("Automatic balance {0}", balanceToggle.Checked ? T("on") : T("off")));
            };
            awakeToggle.CheckedChanged += (s, e) =>
            {
                engine.WithLock(() => engine.Config.KeepAwake = awakeToggle.Checked);
                engine.Config.Save();
            };
            idleCombo.SelectedIndexChanged += (s, e) =>
            {
                int i = idleCombo.SelectedIndex;
                if (i < 0 || i >= IdleChoices.Length)
                    return;
                engine.WithLock(() => engine.Config.IdleMinutes = IdleChoices[i]);
                engine.Config.Save();
            };
            ruleTable.RetrieveVirtualItem += (s, e) =>
            {
                if (e.ItemIndex >= shownRules.Count)
                {
                    e.Item = new ListViewItem(new[] { "", "", "" });
                    return;
                }

                var r = shownRules[e.ItemIndex];
                int n;
                openPrograms.TryGetValue(r.Name, out n);
                var it = new ListViewItem(new[] { r.Name, n == 0 ? "" : n.ToString(), r.Describe() })
                {
                    UseItemStyleForSubItems = false
                };
                it.SubItems[0].ForeColor = it.SubItems[1].ForeColor = Theme.Text;
                it.SubItems[2].ForeColor = Theme.Muted;
                e.Item = it;
            };
            ruleTable.DoubleClick += (s, e) =>
            {
                var r = SelectedRule();
                if (r != null)
                    EditRule(r, false);
            };
            ruleTable.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete)
                    RemoveRule();
            };
        }

        private void UpdateRules()
        {
            engine.WithLock(() => shownRules = new List<ProcessRule>(engine.Config.Rules));
            shownRules.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            openPrograms.Clear();
            foreach (var p in last.Processes)
            {
                int n;
                openPrograms.TryGetValue(p.Name, out n);
                openPrograms[p.Name] = n + 1;
            }

            if (ruleTable.VirtualListSize != shownRules.Count)
                ruleTable.VirtualListSize = shownRules.Count;
            emptyLabel.Visible = shownRules.Count == 0;
            ruleTable.Invalidate();
        }

        private void EditRule(ProcessRule r, bool isNew)
        {
            using (var f = new RuleEditor(r, isNew))
            {
                if (f.ShowDialog(this) != DialogResult.OK)
                    return;
                var q = f.Result;
                engine.WithLock(() =>
                {
                    if (!isNew)
                        engine.Config.Rules.Remove(r);
                    engine.Config.Rules.RemoveAll(x => x.Name.Equals(q.Name, StringComparison.OrdinalIgnoreCase));
                    engine.Config.Rules.Add(q);
                });
                engine.Log.Add(LogKind.General, T("Rule saved: {0}: {1}", q.Name, q.Describe()));
                RefreshNow();
                UpdateRules();
            }
        }

        private void RemoveRule()
        {
            var r = SelectedRule();
            if (r == null)
                return;
            engine.WithLock(() => engine.Config.Rules.Remove(r));
            engine.Log.Add(LogKind.General, T("Rule removed: {0}", r.Name));
            RefreshNow();
            ruleTable.SelectedIndices.Clear();
            UpdateRules();
        }

        private void EditRuleOfSelected()
        {
            if (table.SelectedIndices.Count == 0 || table.SelectedIndices[0] >= lines.Count)
                return;
            var p = lines[table.SelectedIndices[0]];
            if (p.Role == ProcessRole.System)
            {
                MessageBox.Show(this, T("{0} is part of the Windows core and cannot have a rule.", p.Name), Text);
                return;
            }

            OpenRuleEditor(p.Name, p.Path);
        }

        private void OpenRuleEditor(string name, string path)
        {
            ProcessRule r = null;
            engine.WithLock(() => r = engine.Config.Rules.Find(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase)));
            EditRule(r ?? new ProcessRule { Name = name, Path = path ?? "" }, r == null);
        }
    }
}
