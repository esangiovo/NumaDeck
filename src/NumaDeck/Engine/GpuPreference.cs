using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// Graphics card preference per program, the same as Settings &gt; Display &gt; Graphics.
    /// </summary>
    internal class GpuPreference
    {
        private const string RegistryPath = @"Software\Microsoft\DirectX\UserGpuPreferences";
        private readonly string filePath;
        private readonly Dictionary<string, string> original = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public GpuPreference(string fileName)
        {
            filePath = fileName;
            if (fileName != null && File.Exists(fileName))
            {
                foreach (var l in File.ReadAllLines(fileName, Encoding.UTF8))
                {
                    int i = l.IndexOf('\t');
                    if (i > 0)
                        original[l.Substring(0, i)] = l.Substring(i + 1);
                }
            }
        }

        public int Count => original.Count;

        // Changes only the card choice and keeps the other options (AutoHDR etc.).
        public static string Compose(string current, string key)
        {
            var sb = new StringBuilder();
            foreach (var t in (current ?? "").Split(';'))
            {
                if (t.Trim() != "" && !t.StartsWith("SpecificAdapter=", StringComparison.OrdinalIgnoreCase)
                    && !t.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase))
                    sb.Append(t).Append(';');
            }

            return sb + "SpecificAdapter=" + key + ";GpuPreference=1073741824;";
        }

        public static bool HasChoice(string v) => v != null && Regex.IsMatch(v, "GpuPreference=[1-9]", RegexOptions.IgnoreCase);

        // Returns true if it changed; a choice the user made for an app is respected.
        public bool Apply(string exe, string key, bool game)
        {
            if (exe == null || key == null)
                return false;
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RegistryPath))
                {
                    string v = k.GetValue(exe) as string, newer = Compose(v, key);
                    if (v == newer)
                        return false;
                    if (!game && HasChoice(v) && !original.ContainsKey(exe))
                        return false;
                    if (!original.ContainsKey(exe))
                    {
                        original[exe] = v ?? "";
                        Write();
                    }

                    k.SetValue(exe, newer, RegistryValueKind.String);
                    return true;
                }
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                return false;
            }
        }

        private void Write()
        {
            var sb = new StringBuilder();
            foreach (var x in original)
                sb.AppendLine(x.Key + "\t" + x.Value);
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        public int Undo()
        {
            int n = 0;
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RegistryPath))
                    foreach (var x in original)
                    {
                        if (x.Value == "")
                            k.DeleteValue(x.Key, false);
                        else
                            k.SetValue(x.Key, x.Value, RegistryValueKind.String);
                        n++;
                    }

                original.Clear();
                if (File.Exists(filePath))
                    File.Delete(filePath);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            return n;
        }
    }
}
