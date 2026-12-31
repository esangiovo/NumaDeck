using System;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Turns the temperatures of the processors and of the memory on and off, installing the driver they need.
    /// </summary>
    internal partial class MainWindow
    {
        private volatile bool isInstallingDriver;

        private bool SensorsAreOn => engine.Config.ReadSensors && PawnIoDriver.IsInstalled;

        /// <summary>The value of the line "Temperature" in the details.</summary>
        private string SensorText(Temperature value) => value != null ? value.Text
            : isInstallingDriver ? T("Installing the driver")
            : !engine.Config.ReadSensors ? T("Turned off in the settings")
            : !PawnIoDriver.IsInstalled ? T("Needs the PawnIO driver") : T("No sensor answered on this PC");

        /// <summary>For who updated from inside the program: only the installer brings the driver.</summary>
        private bool OffersSensors => engine.Config.ReadSensors && !engine.Config.SensorsOffered && !isInstallingDriver && !PawnIoDriver.IsInstalled;

        private void RememberSensorsOffer()
        {
            engine.WithLock(() => engine.Config.SensorsOffered = true);
            engine.Config.Save();
        }

        private static string TemperatureTip(string format, Temperature value) => value == null ? "" : string.Format(format, value.Text);

        private void SetSensors(bool isOn)
        {
            if (isOn && !PawnIoDriver.IsInstalled)
            {
                AskForDriver();
                return;
            }

            engine.WithLock(() => engine.Config.ReadSensors = isOn);
            engine.Config.Save();
            hardware.RetrySensors();
        }

        private void AskForDriver()
        {
            if (isInstallingDriver)
                return;
            bool agreed = MessageBox.Show(this,
                T("Windows does not let programs read the temperature of the processor and of the memory. PawnIO, a free and signed driver that other monitoring programs also use, makes it possible.\n\nDownload it from its official page on GitHub and install it now?\n\nIt stays in the list of apps of Windows, where you can remove it at any time."),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            if (agreed)
                InstallDriver();
            else
                ShowSensorsToggle();
        }

        private void InstallDriver()
        {
            if (isInstallingDriver)
                return;
            isInstallingDriver = true;
            UpdateDrawer(true);
            RunInBackground(() =>
            {
                string error;
                try
                {
                    error = PawnIoDriver.Install();
                }
                finally
                {
                    isInstallingDriver = false;
                }

                BeginInvoke((Action)(() => FinishDriver(error)));
            });
        }

        private void FinishDriver(string error)
        {
            engine.Log.Add(error == null ? LogKind.General : LogKind.Error,
                error == null ? T("PawnIO driver installed") : T("PawnIO driver not installed: {0}", error));
            if (error == null)
                SetSensors(true);
            else
                MessageBox.Show(this, T("The driver was not installed: {0}.\n\nYou can also get it at {1}.", error.TrimEnd('.'), PawnIoDriver.Home), Text);
            ShowSensorsToggle();
            if (drawer.Visible)
                UpdateDrawer(true);
            RefreshNow();
        }

        private void ShowSensorsToggle()
        {
            bool before = isBuilding;
            isBuilding = true;
            sensorsToggle.Checked = SensorsAreOn;
            isBuilding = before;
        }
    }
}
