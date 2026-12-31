using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// The settings, one subject in each tab.
    /// </summary>
    internal class SettingsPage : Panel
    {
        private readonly List<KeyValuePair<SettingsTab, FlatButton>> tabs = new List<KeyValuePair<SettingsTab, FlatButton>>();
        private readonly List<Control> views = new List<Control>();

        public void Add(SettingsTab tab, string title, Control view)
        {
            var button = new FlatButton(title, (s, e) => Show(tab)) { IsTab = true };
            tabs.Add(new KeyValuePair<SettingsTab, FlatButton>(tab, button));
            views.Add(view);
            Controls.Add(button);
            Controls.Add(view);
            Show(SettingsTab.General);
        }

        /// <summary>A tab that this PC does not have opens the first one.</summary>
        public void Show(SettingsTab tab)
        {
            int index = Math.Max(0, tabs.FindIndex(x => x.Key == tab));
            for (int i = 0; i < tabs.Count; i++)
            {
                views[i].Visible = i == index;
                tabs[i].Value.IsActive = i == index;
                tabs[i].Value.Invalidate();
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int x = 0, top = Theme.Px(48);
            foreach (var tab in tabs)
            {
                tab.Value.Location = new Point(x, Theme.Px(4));
                x += tab.Value.Width + Theme.Px(4);
            }

            foreach (var view in views)
                view.SetBounds(0, top, Width, Math.Max(10, Height - top));
        }
    }
}
