using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NumaDeck
{
    /// <summary>
    /// Shows the opening screen while the checks run, offers the update and then opens the main window.
    /// </summary>
    internal class StartupContext : ApplicationContext
    {
        private readonly StartupSequence sequence;
        private readonly AppConfig config;
        private readonly Func<StartupSequence, MainWindow> createWindow;
        private readonly SplashForm splash;

        public StartupContext(StartupSequence checks, AppConfig settings, Func<StartupSequence, MainWindow> windowFactory)
        {
            sequence = checks;
            config = settings;
            createWindow = windowFactory;
            splash = new SplashForm(checks);
            splash.Show();
            Run();
        }

        // async void: an error here must reach the crash reporter, not get lost in a Task.
        private async void Run()
        {
            await Task.Run((Action)sequence.Run);
            // Leaves the last result on screen long enough to be read.
            await Task.Delay(500);
            var update = sequence.Update;
            if (update != null && update.Version.ToString() != config.SkippedVersion && UpdateDialog.Ask(splash, update, config))
            {
                splash.Close();
                ExitThread();
                return;
            }

            var window = createWindow(sequence);
            MainForm = window;
            window.Shown += (s, e) => splash.Close();
            window.Show();
        }
    }
}
