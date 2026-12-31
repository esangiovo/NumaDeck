using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    internal partial class MachineInfo
    {
        /// <summary>Text of a CPU-Z report and when it was made.</summary>
        public event Action<string, DateTime> ReportRead;

        private void ParseSlots(string t)
        {
            var d = new Dictionary<int, int[]>();
            var slotRegex = new Regex("^Location\\s+bus (\\d+).*?device (\\d+).*?function (\\d+)", RegexOptions.IgnoreCase);
            var width = new Regex("^\\s+Link width\\s+(\\d+)x \\(max (\\d+)x\\)", RegexOptions.IgnoreCase);
            var speed = new Regex("^\\s+Link speed\\s+([\\d.]+) GT/s \\(max ([\\d.]+)", RegexOptions.IgnoreCase);
            int k = -1;
            int[] a = null;
            foreach (var l in t.Split('\n'))
            {
                if (l.StartsWith("Location", StringComparison.Ordinal))
                {
                    var m = slotRegex.Match(l);
                    k = m.Success ? int.Parse(m.Groups[1].Value) << 8 | (int.Parse(m.Groups[2].Value) & 31) << 3 | int.Parse(m.Groups[3].Value) & 7
                        : -1;
                    a = null;
                    continue;
                }

                if (k < 0 || l.IndexOf("Link ", StringComparison.Ordinal) < 0)
                    continue;
                var w = width.Match(l);
                if (w.Success)
                {
                    a = new[]
                    {
                        -1,
                        int.Parse(w.Groups[1].Value),
                        -1,
                        int.Parse(w.Groups[2].Value)
                    };
                    d[k] = a;
                    continue;
                }

                var v = speed.Match(l);
                if (v.Success && a != null)
                {
                    a[0] = GenerationOf(v.Groups[1].Value);
                    a[2] = GenerationOf(v.Groups[2].Value);
                }
            }

            linkByAddress = d;
            lanesReadAt = DateTime.MinValue;
        }

        public static string FindCpuZ()
        {
            foreach (var v in new[]
            {
                "ProgramW6432",
                "ProgramFiles",
                "ProgramFiles(x86)"
            }

            )
            {
                string r = Environment.GetEnvironmentVariable(v);
                if (r == null)
                    continue;
                r = Path.Combine(r, "CPUID");
                try
                {
                    if (!Directory.Exists(r))
                        continue;
                    var l = new List<string>(Directory.GetFiles(r, "cpuz*.exe", SearchOption.AllDirectories));
                    l.Sort((a, b) => b.Contains("64").CompareTo(a.Contains("64")));
                    if (l.Count > 0)
                        return l[0];
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }
            }

            return null;
        }

        public bool ShouldRead()
        {
            if (attempted || IsReading || (DateTime.Now - startedAt).TotalSeconds < 20)
                return false;
            attempted = true;
            if (IsCurrent || FindCpuZ() == null)
                return false;
            IsReading = true;
            return true;
        }

        // Installs CPU-Z with the official Windows installer (winget), only when the user asks.
        public void InstallCpuZ()
        {
            IsReading = true;
            CpuZError = null;
            try
            {
                using (var p = Process.Start(new ProcessStartInfo("winget",
                    "install --id CPUID.CPU-Z -e --silent --accept-package-agreements --accept-source-agreements") { UseShellExecute = false,
                    CreateNoWindow = true }))
                    if (!p.WaitForExit(300000))
                    {
                        CpuZError = T("The installation took too long.");
                        return;
                    }

                if (FindCpuZ() == null)
                    CpuZError = T("winget could not install CPU-Z. Download it from cpuid.com.");
                else
                    RunCpuZ();
            }
            catch (Exception)
            {
                CpuZError = T("winget is not on this Windows. Download CPU-Z from cpuid.com.");
            }
            finally
            {
                IsReading = false;
            }
        }

        public void RunCpuZ()
        {
            string exe = FindCpuZ();
            CpuZError = null;
            if (exe == null)
            {
                CpuZError = T("CPU-Z is not installed.");
                return;
            }

            IsReading = true;
            var trace = new StringBuilder();
            try
            {
                // CPU-Z does not accept quotes in the path. ProgramData never has spaces in its name.
                string outputFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "NumaDeck");
                if (outputFolder.IndexOf(' ') >= 0 || outputFolder.Length < 12)
                    outputFolder = folder;
                Directory.CreateDirectory(outputFolder);
                string found = null;
                var start = DateTime.Now.AddSeconds(-2);
                foreach (var arg in new[]
                {
                    "-txt=" + Path.Combine(outputFolder, "cpuz"),
                    "-txt=numadeck"
                }

                )
                {
                    using (var p = Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = false,
                        WorkingDirectory = outputFolder }))
                    {
                        if (!p.WaitForExit(120000))
                        {
                            CpuZError = T("CPU-Z took more than 2 minutes.");
                            try
                            {
                                p.Kill();
                            }
                            catch (Exception ignored)
                            {
                                Suppressed.Note(ignored);
                            }

                            return;
                        }

                        trace.Append(T(" {0} exited with {1};", arg, p.ExitCode));
                    }

                    found = FindRecent(start, outputFolder, Path.GetDirectoryName(exe), folder, Environment.CurrentDirectory,
                        Path.GetTempPath(), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
                    if (found != null)
                        break;
                }

                if (found == null)
                {
                    CpuZError = T("CPU-Z closed without writing the report ({0},{1}).", exe, trace);
                    return;
                }

                File.Copy(found, ReportPath, true);
                File.SetLastWriteTime(ReportPath, DateTime.Now);
                try
                {
                    File.Delete(found);
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }

                ParseCpuZReport();
                if (CurrentTimings == null)
                    CpuZError = T("CPU-Z wrote the report, but without the timings.");
            }
            catch (Exception e)
            {
                CpuZError = e.Message + trace;
            }
            finally
            {
                IsReading = false;
            }
        }

        private static string FindRecent(DateTime since, params string[] where)
        {
            foreach (var d in where)
            {
                try
                {
                    if (string.IsNullOrEmpty(d) || !Directory.Exists(d))
                        continue;
                    foreach (var f in Directory.GetFiles(d, "*.*"))
                    {
                        string n = Path.GetFileName(f).ToLowerInvariant();
                        if (n != "cpuz.txt" && n != "cpuz" && n != "numadeck.txt" && n != "numadeck")
                            continue;
                        if (File.GetLastWriteTime(f) >= since)
                            return f;
                    }
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }
            }

            return null;
        }

        private static string ReadField(string t, string name)
        {
            var m = Regex.Match(t, "^\\s*" + Regex.Escape(name) + "[ \\t]+(.+?)[ \\t]*\\r?$",
                RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        private static double ParseNumber(string s)
        {
            double v;
            var m = Regex.Match(s ?? "", "\\d+(\\.\\d+)?");
            return m.Success && double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        private static string TrimDecimals(string s) => Regex.Replace(s, "\\.0(?=-)", "");

        private void ParseCpuZReport()
        {
            if (!File.Exists(ReportPath))
                return;
            string t = File.ReadAllText(ReportPath, Encoding.Default);
            CpuZReadAt = File.GetLastWriteTime(ReportPath);
            ParseSlots(t);
            if (ReportRead != null)
                ReportRead(t, CpuZReadAt);
            string cl = ReadField(t, "CAS# latency (CL)"), rcd = ReadField(t, "RAS# to CAS# delay (tRCD)"),
                rp = ReadField(t, "RAS# Precharge (tRP)"), ras = ReadField(t, "Cycle Time (tRAS)");
            if (cl != null && rcd != null && rp != null)
                CurrentTimings = ParseNumber(cl) + "-" + ParseNumber(rcd) + "-" + ParseNumber(rp)
                    + (ras == null ? "" : "-" + ParseNumber(ras));
            CommandLine = ReadField(t, "Command Rate (CR)");
            double f = ParseNumber(ReadField(t, "Memory Frequency"));
            CpuZFrequency = f > 0 ? Math.Round(f * 2).ToString() : null;
            Jedec.Clear();
            Xmp.Clear();
            double target = f > 0 ? f : CurrentSpeed(Modules) / 2.0, bestFrequency = 0, bestCl = 99;
            SpdTimings = null;
            foreach (Match m in Regex.Matches(t,
                "^\\s*(JEDEC|XMP|EXPO)[- ]?#?\\S*\\s+([\\d.]+(?:-[\\d.a-z/]+){3,6})\\s*@\\s*(\\d+)\\s*MHz(.*?)\\r?$",
                RegexOptions.Multiline | RegexOptions.IgnoreCase))
            {
                double q = ParseNumber(m.Groups[3].Value), c = ParseNumber(m.Groups[2].Value);
                bool j = m.Groups[1].Value.ToUpperInvariant() == "JEDEC";
                string[] v = TrimDecimals(m.Groups[2].Value).Split('-');
                string fourValues = v[0] + "-" + v[1] + "-" + v[2] + "-" + v[3], line = "DDR-" + Math.Round(q * 2) + ": " + fourValues;
                var l = j ? Jedec : Xmp;
                if (!l.Contains(line))
                    l.Add(line);
                if (j && (target <= 0 || q <= target + 8) && (q > bestFrequency || q == bestFrequency && c < bestCl))
                {
                    bestFrequency = q;
                    bestCl = c;
                    SpdTimings = T("{0} at {1}", fourValues, Math.Round(q * 2));
                }
            }
        }
    }
}
