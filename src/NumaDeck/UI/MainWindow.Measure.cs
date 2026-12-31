using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MainWindow
    {
        private double LoadOf(int lp)
        {
            int k = SortKey(lp);
            return k < last.Cores.Length ? last.Cores[k] : 0;
        }

        private void RememberHistory(EngineSummary r)
        {
            double t = 0;
            foreach (var x in r.Cores)
                t += x;
            if (t <= 0)
                return;
            int k = 0;
            for (int b = 0; b < 64; b++)
            {
                if ((engine.Cpu.AllCores & (1UL << b)) == 0)
                    continue;
                if (k < r.Cores.Length)
                {
                    if (coreHistory[b] == null)
                        coreHistory[b] = new List<double>();
                    coreHistory[b].Add(r.Cores[k]);
                    if (coreHistory[b].Count > 60)
                        coreHistory[b].RemoveAt(0);
                }

                k++;
            }
        }

        private string DriversReport()
        {
            var md = CoreProfiler.Last;
            if (md.Drivers.Count == 0)
                return "";
            var t = new Dictionary<string, int>();
            foreach (var x in md.Drivers)
            {
                foreach (var y in x.Value)
                {
                    int v;
                    t.TryGetValue(y.Key, out v);
                    t[y.Key] = v + y.Value;
                }
            }

            var l = new List<KeyValuePair<string, int>>(t);
            l.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb = new System.Text.StringBuilder(T("DRIVERS that used the most CPU at {0} (100% = one core):\r\n",
                md.When.ToString("HH:mm:ss")));
            for (int i = 0; i < l.Count && i < 12; i++)
                sb.Append("  " + (l[i].Value * 100.0 / md.Base).ToString("0.0") + "%  " + l[i].Key + ", "
                    + ProcessDetails.DescribeDriver(l[i].Key) + "\r\n");
            if (l.Count > 0 && l[0].Value * 100.0 / md.Base >= 5)
            {
                try
                {
                    sb.Append(DriverDetails.Read(l[0].Key, null).ToReport());
                }
                catch (Exception e)
                {
                    sb.Append(T("  devices: {0}\r\n", e.Message));
                }
            }

            return sb.ToString();
        }

        private string CoresReport()
        {
            var r = engine.Summarize();
            var sb = new System.Text.StringBuilder(T("CORES (load / interrupts, %): "));
            int k = 0;
            for (int b = 0; b < 64; b++)
            {
                if ((engine.Cpu.AllCores & (1UL << b)) == 0)
                    continue;
                if (k < r.Cores.Length && r.Cores[k] >= 5)
                    sb.Append(b + ": " + r.Cores[k].ToString("0") + "/" + (k < r.Interrupts.Length ? r.Interrupts[k].ToString("0") : "?")
                        + "  ");
                k++;
            }

            return T("{0}\r\nINTERRUPTS in whole cores: measuring {1}, not measuring {2}\r\n", sb,
                engine.MeasuringInterrupts.ToString("0.00"), engine.IdleInterrupts.ToString("0.00"));
        }

        private static string TextOf(Temperature value) => value == null ? "?" : value.Text;

        private string TemperatureReport()
        {
            var sb = new System.Text.StringBuilder(T("\r\nTEMPERATURES:"));
            for (int i = 0; i < engine.Cpu.SocketMasks.Count; i++)
                sb.Append("\r\n  CPU" + i + ": " + (i < hardware.Last.CpuTemperatures.Count ? TextOf(hardware.Last.CpuTemperatures[i]) : "?"));
            sb.Insert(0, "\r\nMAP: " + map.SpeedReport + ", window update " + refreshMs.ToString("0.0") + " ms");
            sb.Append("\r\n  RAM: " + TextOf(hardware.Last.HottestModule(-1)) + " (" + PawnIo.Status + "; CPU-Z: " + cpuZSensors.Status + ")");
            foreach (var modules in hardware.Last.ModuleTemperatures)
                sb.Append("\r\n    " + string.Join(", ", modules.ConvertAll(x => x.Text).ToArray()));
            foreach (var x in hardware.Last.Gpus)
                sb.Append(T("\r\n  card on bus {0}: chip {1}, hottest point {2}, memory {3}", x.Key, TextOf(x.Value.Temperature),
                    TextOf(x.Value.HotspotTemperature), TextOf(x.Value.MemoryTemperature)));
            foreach (var group in machine.Storage)
            {
                foreach (var disk in group.Disks)
                {
                    Temperature value;
                    sb.Append(T("\r\n  disk {0}: {1}", disk.Number, hardware.Last.DiskTemperatures.TryGetValue(disk.Number, out value) ? TextOf(value) : "?"));
                    sb.Append(" (" + disk.TemperatureNote + ")");
                }
            }

            return sb.ToString();
        }

        private void SaveReport()
        {
            reportSavedAt = DateTime.Now;
            try
            {
                File.WriteAllText(Path.Combine(folder, "report.txt"),
                    T("{0}\r\nGRAPHICS CARD: {1}\r\n{2}{3}{4}", engine.Report(), hardware.Last.EngineSample + TemperatureReport(), machine.Report(),
                        CoresReport(), DriversReport()),
                    System.Text.Encoding.UTF8);
                File.WriteAllText(Path.Combine(folder, "logs\\running.txt"), DateTime.Now.ToString("dd/MM HH:mm:ss"));
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }

        // A background error goes to the log and does not close the program.
        private void RunInBackground(Action f)
        {
            ThreadPool.QueueUserWorkItem(x =>
            {
                try
                {
                    f();
                }
                catch (Exception e)
                {
                    isMeasuring = measuring = false;
                    engine.Log.Add(LogKind.Error, e.ToString());
                }
            });
        }

        private void AutoMeasure()
        {
            if (isMeasuring || measuring || autoFailed || !engine.IsActive && engine.CanSplit || !engine.Config.AutoMeasure
                && !drawer.Visible || CurrentPage != Page.Map && CurrentPage != Page.Processes || WindowState == FormWindowState.Minimized || Form.ActiveForm != this
                && lastAutoMeasure > DateTime.MinValue || (DateTime.Now - lastAutoMeasure).TotalSeconds < (drawer.Visible ? 5 : 10))
                return;
            measuring = true;
            lastAutoMeasure = DateTime.Now;
            RunInBackground(() =>
            {
                string error = null;
                Dictionary<uint, int[]> r = null;
                try
                {
                    r = CoreProfiler.Measure(1000, focusPid, out error);
                }
                catch (Exception e)
                {
                    error = e.Message;
                }

                if (r != null)
                    engine.StoreMeasurement(r);
                else
                {
                    autoFailed = true;
                    engine.Log.Add(LogKind.Notice, T("Automatic measurement turned off: {0}", error));
                }

                measuring = false;
                Tick(true);
            });
        }

        private void MeasureNow()
        {
            if (isMeasuring)
                return;
            isMeasuring = true;
            autoFailed = false;
            measureButton.Enabled = false;
            measureButton.Text = T("Measuring for 5 seconds");
            measureButton.Measure();
            LayoutHeader();
            measureTip.ForeColor = Theme.Muted;
            measureTip.Text = "";
            RunInBackground(() =>
            {
                string error = null;
                Dictionary<uint, int[]> r = null;
                try
                {
                    r = CoreProfiler.Measure(5000, focusPid, out error);
                }
                catch (Exception e)
                {
                    error = e.Message;
                }

                string message;
                if (r == null)
                {
                    message = T("Could not measure: {0}", error);
                    engine.Log.Add(LogKind.Error, message);
                }
                else
                {
                    engine.StoreMeasurement(r);
                    int correct = 0, total = 0, jc = 0, jt = 0;
                    foreach (var p in engine.Summarize().Processes)
                    {
                        int[] v;
                        if (p.Role == ProcessRole.System || !r.TryGetValue(p.Pid, out v))
                            continue;
                        int s = engine.TargetSocket(p), good = s == 2 ? v[0] + v[1] : v[s];
                        correct += good;
                        total += v[0] + v[1];
                        if (p.Role == ProcessRole.Game)
                        {
                            jc += good;
                            jt += v[0] + v[1];
                        }
                    }

                    message = T("Measured at {0}: {1}% of the work ran on the right CPU{2}", DateTime.Now.ToString("HH:mm:ss"),
                        (total == 0 ? 0 : Math.Floor(correct * 1000.0 / total) / 10).ToString("0.0"),
                        jt > 0 ? T(" (games: {0}%)", (Math.Floor(jc * 1000.0 / jt) / 10).ToString("0.0")) : "");
                    engine.Log.Add(LogKind.General, message);
                    SaveReport();
                }

                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        isMeasuring = false;
                        measureButton.Enabled = true;
                        measureButton.Text = T("Measure where each one runs");
                        measureButton.Measure();
                        LayoutHeader();
                        measureTip.Text = message;
                        measureTip.ForeColor = r == null ? Theme.Amber : Theme.Text;
                    }));
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }

                Tick(true);
            });
        }
    }
}
