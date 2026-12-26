using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Changes the Windows power plan when a game opens and restores the previous one when it closes. The original plan
    /// is kept in original-power-plan.txt: if the program crashes, the next start restores it.
    /// </summary>
    internal class PowerPlanManager
    {
        [DllImport("powrprof")]
        private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr id);
        [DllImport("powrprof")]
        private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid id);
        [DllImport("powrprof")]
        private static extern uint PowerEnumerate(IntPtr root, IntPtr plan, IntPtr group, uint kind, uint index, byte[] output,
            ref uint size);
        [DllImport("powrprof")]
        private static extern uint PowerReadFriendlyName(IntPtr root, ref Guid plan, IntPtr group, IntPtr setting, byte[] output,
            ref uint size);
        [DllImport("kernel32")]
        private static extern IntPtr LocalFree(IntPtr p);
        private static readonly Guid Ultimate = new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61"),
            HighPerformance = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        private readonly string filePath;
        private readonly ActivityLog log;
        private Guid original, applied;
        private DateTime lastGameSeen = DateTime.MinValue;
        private bool idlePlan, warned;
        private int reason; // Reason: 1 game, 2 idle PC.
        private static readonly Guid Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        public bool IsChanged => applied != Guid.Empty;

        public PowerPlanManager(string fileName, ActivityLog l)
        {
            filePath = fileName;
            log = l;
            try
            {
                if (!File.Exists(fileName))
                    return;
                var c = File.ReadAllText(fileName).Trim().Split('|');
                original = new Guid(c[0]);
                applied = new Guid(c[1]);
                Restore(); // Left over from a crash.
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                original = applied = Guid.Empty;
            }
        }

        public static Guid GetActive()
        {
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0 || p == IntPtr.Zero)
                return Guid.Empty;
            var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid));
            LocalFree(p);
            return g;
        }

        public static string GetName(Guid g)
        {
            var b = new byte[1024];
            uint n = 1024;
            if (g == Guid.Empty || PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref n) != 0)
                return T("unknown");
            return Encoding.Unicode.GetString(b, 0, (int)Math.Min(n, 1024)).TrimEnd(new[] { '\0' });
        }

        public static List<PowerPlan> GetPlans()
        {
            var l = new List<PowerPlan>();
            for (uint i = 0; i < 64; i++)
            {
                var b = new byte[16];
                uint n = 16;
                if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, b, ref n) != 0)
                    break;
                var g = new Guid(b);
                l.Add(new PowerPlan { Id = g, Name = GetName(g) });
            }

            return l;
        }

        private static bool Exists(string s, params string[] v)
        {
            foreach (var x in v)
            {
                if (s.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static bool IsHighPerformance(PowerPlan p)
            => p.Id == Ultimate || p.Id == HighPerformance
                || Exists(p.Name, "Desempenho M\u00e1ximo", "Ultimate Performance", "Alto desempenho", "High performance",
                    "Highest Performance");

        // auto: if the current plan is already high performance, keep it.
        public static Guid ChooseForGames(string config, List<PowerPlan> l, Guid current)
        {
            if (config == "off")
                return Guid.Empty;
            if (config != "auto")
            {
                var e = l.Find(p => p.Id.ToString() == config);
                return e == null ? Guid.Empty : e.Id;
            }

            var a = l.Find(p => p.Id == current);
            if (a != null && IsHighPerformance(a))
                return a.Id;
            var m = l.Find(p => p.Id == Ultimate)
                ?? l.Find(p => Exists(p.Name, "Desempenho M\u00e1ximo", "Ultimate Performance"))
                ?? l.Find(p => p.Id == HighPerformance)
                ?? l.Find(IsHighPerformance);
            return m == null ? Guid.Empty : m.Id;
        }

        private static bool SetActive(Guid g) => PowerSetActiveScheme(IntPtr.Zero, ref g) == 0 && GetActive() == g;

        public void Step(bool game, string config, bool idle)
        {
            if (game)
                lastGameSeen = DateTime.MinValue;
            else if (lastGameSeen == DateTime.MinValue)
                lastGameSeen = DateTime.Now;
            int previousIndex = reason;
            reason = game || IsChanged && previousIndex == 1 && (DateTime.Now - lastGameSeen).TotalSeconds < 20
                ? 1
                : idle
                ? 2
                : 0; // 20 s: avoids switching back and forth when a game just restarts.
            if (reason != previousIndex)
            {
                idlePlan = warned = false;
                if (IsChanged)
                    Restore();
            }

            if (reason == 0)
                return;
            string when = reason == 1 ? T("during the game") : T("while the PC is idle");
            if (idlePlan)
                return;
            Guid now = GetActive();
            if (now == Guid.Empty)
                return;
            if (IsChanged && now != applied)
            {
                log.Add(LogKind.Notice, T("The power plan was changed elsewhere to \"{0}\". Leaving it alone for now.", GetName(now)));
                ClearSaved();
                idlePlan = true;
                return;
            }

            var plans = GetPlans();
            Guid wanted = reason == 2
                ? (plans.Exists(p => p.Id == Balanced) ? Balanced : Guid.Empty)
                : ChooseForGames(config, plans, IsChanged ? original : now);
            if (wanted == Guid.Empty || wanted == original && IsChanged)
            {
                if (IsChanged)
                    Restore();
                if (!warned && reason == 1 && config != "off" && wanted == Guid.Empty)
                    log.Add(LogKind.Notice, T("No high performance plan found on this Windows. Staying on \"{0}\".", GetName(now)));
                warned = true;
                return;
            }

            if (wanted == now)
            {
                if (!warned && !IsChanged && reason == 1)
                    log.Add(LogKind.General, T("The power plan is already \"{0}\"", GetName(now)));
                warned = true;
                return;
            }

            if (!IsChanged)
                original = now;
            try
            {
                File.WriteAllText(filePath, original + "|" + wanted);
            }
            catch (Exception e)
            {
                log.Add(LogKind.Error, T("Power plan not changed, because the current one could not be saved: {0}", e.Message));
                if (!IsChanged)
                    original = Guid.Empty;
                idlePlan = true;
                return;
            }

            if (SetActive(wanted))
            {
                applied = wanted;
                log.Add(LogKind.General, T("Power plan: from \"{0}\" to \"{1}\" {2}", GetName(now), GetName(wanted), when));
            }
            else
            {
                log.Add(LogKind.Notice, T("Windows did not accept the power plan \"{0}\"", GetName(wanted)));
                if (!IsChanged)
                    ClearSaved();
                else
                {
                    try
                    {
                        File.WriteAllText(filePath, original + "|" + applied);
                    }
                    catch (Exception ignored)
                    {
                        Suppressed.Note(ignored);
                    }
                }

                idlePlan = true;
            }
        }

        private void ClearSaved()
        {
            original = applied = Guid.Empty;
            try
            {
                File.Delete(filePath);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }

        // Restores only if the plan in use is still the one this program set.
        public void Restore()
        {
            if (!IsChanged)
                return;
            if (GetActive() == applied)
            {
                if (SetActive(original))
                    log.Add(LogKind.General, T("Power plan restored: \"{0}\"", GetName(original)));
                else
                {
                    log.Add(LogKind.Error, T("Could not restore the power plan \"{0}\"", GetName(original)));
                    return;
                }
            }

            ClearSaved();
        }
    }
}
