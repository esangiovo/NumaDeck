using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Buttons that turn hibernation off, down or back on. Each one explains what changes and asks first.
    /// </summary>
    internal class HibernationActions
    {
        private readonly StorageSession session;

        /// <summary>Hibernation changed, so the sizes on screen are old.</summary>
        public event Action Changed = delegate
        {
        };

        public HibernationActions(StorageSession storage)
        {
            session = storage;
        }

        public FlatButton[] CreateButtons() => new[]
        {
            Create(T("Turn off hibernation"), Hibernation.Off,
                T("This deletes hiberfil.sys and frees all of its space now.\n\nThe PC loses the Hibernate option and Fast Startup, so it may take a few more seconds to turn on.\n\nYou can undo it at any time with Turn on again.")),
            Create(T("Reduce by half"), Hibernation.Reduced,
                T("The file drops to about 20% of the RAM, about half of what it uses.\n\nFast Startup keeps working, but Hibernate leaves the menu.\n\nYou can undo it with Turn on again.")),
            Create(T("Turn on again"), Hibernation.Full,
                T("Back to the Windows default, with Hibernate and Fast Startup on.\n\nThe file uses about 40% of the RAM on the system disk again."))
        };

        private FlatButton Create(string title, string[] commands, string explanation)
        {
            FlatButton button = null;
            // async void: event handler.
            button = new FlatButton(title, async (s, e) =>
            {
                var window = button.FindForm();
                if (MessageBox.Show(window, explanation, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                    return;
                button.Enabled = false;
                session.Report(T("Changing hibernation"));
                long before = SystemFile.HibernationSize();
                string error = await Task.Run(() => Hibernation.Apply(commands));
                if (error != null)
                {
                    session.Report(T("Windows did not accept the change: {0}", error));
                    button.Enabled = true;
                    return;
                }

                long after = SystemFile.HibernationSize();
                session.Report(T("Hibernation file: from {0} to {1}", SizeFormat.Format(before), SizeFormat.Format(after)));
                Changed();
            });
            return button;
        }
    }
}
