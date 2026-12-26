using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Everything Windows tells about one process.
    /// </summary>
    internal class ProcessDetails
    {
        [DllImport("ntdll")]
        private static extern int NtQueryInformationProcess(IntPtr h, int c, IntPtr v, int t, out int r);
        [DllImport("ntdll")]
        private static extern int NtQueryInformationProcess(IntPtr h, int c, ref int v, int t, out int r);
        [DllImport("kernel32")]
        private static extern uint GetPriorityClass(IntPtr h);
        [DllImport("kernel32")]
        private static extern bool GetProcessInformation(IntPtr h, int className, int[] v, int size);
        [DllImport("kernel32")]
        private static extern bool K32GetProcessMemoryInfo(IntPtr h, long[] v, int size);
        [DllImport("kernel32")]
        private static extern bool GetProcessIoCounters(IntPtr h, ulong[] v);
        [DllImport("kernel32")]
        private static extern bool GetProcessHandleCount(IntPtr h, out uint n);
        [DllImport("kernel32")]
        private static extern IntPtr OpenThread(uint a, bool i, uint tid);
        [DllImport("kernel32")]
        private static extern int GetThreadDescription(IntPtr h, out IntPtr s);
        [DllImport("kernel32")]
        private static extern IntPtr LocalFree(IntPtr p);
        [DllImport("advapi32")]
        private static extern bool GetTokenInformation(IntPtr t, int c, out int v, int n, out int r);
        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "OpenSCManagerW")]
        private static extern IntPtr OpenSCManager(string m, string d, uint a);
        [DllImport("advapi32")]
        private static extern bool CloseServiceHandle(IntPtr h);
        [DllImport("advapi32", EntryPoint = "EnumServicesStatusExW")]
        private static extern bool EnumServicesStatusEx(IntPtr h, int level, int kind, int state, IntPtr b, int size, out int missing,
            out int n, ref int counters, IntPtr g);
        [DllImport("iphlpapi")]
        private static extern uint GetExtendedTcpTable(IntPtr b, ref int size, bool order, int family, int className, int r);
        public uint Pid;
        public DateTime ReadAt = DateTime.Now;
        public bool IsAlive;
        public string CommandLine, Company, Product, Version, Parent, User, Services, Priority, Disk, Memory;
        public bool IsElevated;
        public DateTime StartedAt;
        public TimeSpan CpuTime;
        public double Ram, PeakRam, PrivateMemory, ReadRate = -1, WriteRate = -1, TotalRead, TotalWritten;
        public uint Handles;
        public int Threads, Network = -1;
        public Dictionary<uint, string> ThreadNames = new Dictionary<uint, string>();
        private long readBytes, writtenBytes;

        private static string PriorityName(uint c)
            => c == 0x40 ? T("Low") : c == 0x4000 ? T("Below normal") : c == 0x20 ? T("Normal") : c == 0x8000 ? T("Above normal")
                : c == 0x80 ? T("High") : c == 0x100 ? T("Real time") : T("Not reported");

        private static T Try<T>(Func<T> f, T p)
        {
            try
            {
                return f();
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                return p;
            }
        }

        public static ProcessDetails Read(uint pid, string path, ProcessDetails before, IEnumerable<uint> threads)
        {
            var f = new ProcessDetails
            {
                Pid = pid
            };
            uint parent = 0;
            string parentName = null;
            var names = new Dictionary<uint, string>();
            IntPtr s = NativeMethods.CreateToolhelp32Snapshot(2, 0);
            parent = ReadParentAndNames(pid, f, parent, names, s);

            if (!f.IsAlive)
                return f;
            IntPtr h = NativeMethods.OpenProcess(0x0400, false, pid);
            if (h == IntPtr.Zero)
                h = NativeMethods.OpenProcess(NativeMethods.QUERY, false, pid);
            long created = 0;
            if (h != IntPtr.Zero)
            {
                try
                {
                    created = ReadCounters(pid, before, f, h);
                }
                finally
                {
                    NativeMethods.CloseHandle(h);
                }
            }

            // The parent id may have been reused by another program: check which one started first.
            if (parent != 0 && names.TryGetValue(parent, out parentName))
            {
                IntPtr hp = NativeMethods.OpenProcess(NativeMethods.QUERY, false, parent);
                long c, x, k, u;
                bool ok = hp != IntPtr.Zero && NativeMethods.GetProcessTimes(hp, out c, out x, out k, out u) && c <= created;
                if (hp != IntPtr.Zero)
                    NativeMethods.CloseHandle(hp);
                f.Parent = ok ? parentName + " (PID " + parent + ")" : null;
            }

            if (f.Parent == null)
                f.Parent = T("Already closed");
            ReadFileDescription(pid, path, before, f);

            f.Network = Try(() => CountConnections(pid), -1);
            ReadThreadNames(threads, f);

            return f;
        }

        private static uint ReadParentAndNames(uint pid, ProcessDetails f, uint parent, Dictionary<uint, string> names, IntPtr s)
        {
            if (s != new IntPtr(-1))
            {
                var e = new NativeMethods.PROCESSENTRY32();
                e.dwSize = (uint)Marshal.SizeOf(e);
                if (NativeMethods.Process32First(s, ref e))
                {
                    do
                    {
                        names[e.th32ProcessID] = e.szExeFile;
                        if (e.th32ProcessID == pid)
                        {
                            f.IsAlive = true;
                            f.Threads = (int)e.cntThreads;
                            parent = e.th32ParentProcessID;
                        }
                    }
                    while (NativeMethods.Process32Next(s, ref e));
                }

                NativeMethods.CloseHandle(s);
            }

            return parent;
        }

        private static long ReadCounters(uint pid, ProcessDetails before, ProcessDetails f, IntPtr h)
        {
            long created;
            long x, k, u;
            if (NativeMethods.GetProcessTimes(h, out created, out x, out k, out u))
            {
                f.CpuTime = TimeSpan.FromTicks(k + u);
                if (created > 0)
                    f.StartedAt = DateTime.FromFileTime(created);
            }

            var m = new long[10];
            m[0] = 80;
            if (K32GetProcessMemoryInfo(h, m, 80))
            {
                f.PeakRam = m[1] / 1048576.0;
                f.Ram = m[2] / 1048576.0;
                f.PrivateMemory = m[9] / 1048576.0;
            }

            var io = new ulong[6];
            if (GetProcessIoCounters(h, io))
            {
                f.readBytes = (long)io[3];
                f.writtenBytes = (long)io[4];
                f.TotalRead = io[3] / 1048576.0;
                f.TotalWritten = io[4] / 1048576.0;
                if (before != null && before.Pid == pid)
                {
                    double t = (f.ReadAt - before.ReadAt).TotalSeconds;
                    if (t > 0.5)
                    {
                        f.ReadRate = Math.Max(0, (f.readBytes - before.readBytes) / 1048576.0 / t);
                        f.WriteRate = Math.Max(0, (f.writtenBytes - before.writtenBytes) / 1048576.0 / t);
                    }
                }
            }

            GetProcessHandleCount(h, out f.Handles);
            f.Priority = PriorityName(GetPriorityClass(h));
            int v = -1, r;
            if (NtQueryInformationProcess(h, 33, ref v, 4, out r) == 0)
                f.Disk = v == 0 ? T("Very low") : v == 1 ? T("Low") : v == 2 ? T("Normal") : T("High");
            var mp = new int[1];
            if (GetProcessInformation(h, 0, mp, 4) && mp[0] >= 1 && mp[0] <= 5)
                f.Memory = char.ToUpper(ProcessRule.MemoryNames[mp[0]][0]) + ProcessRule.MemoryNames[mp[0]].Substring(1);
            f.CommandLine = Try(() => ReadCommandLine(h), null);
            IntPtr tk;
            if (NativeMethods.OpenProcessToken(h, 8, out tk))
            {
                f.User = Try(() =>
                {
                    using (var w = new WindowsIdentity(tk))
                        return w.Name;
                }, null);
                int el, z;
                f.IsElevated = GetTokenInformation(tk, 20, out el, 4, out z) && el != 0;
                NativeMethods.CloseHandle(tk);
            }

            return created;
        }

        private static void ReadFileDescription(uint pid, string path, ProcessDetails before, ProcessDetails f)
        {
            if (before != null && before.Pid == pid && before.Version != null)
            {
                f.Company = before.Company;
                f.Product = before.Product;
                f.Version = before.Version;
                f.Services = before.Services;
            }
            else
            {
                if (path != null)
                    Try(() =>
                    {
                        var i = FileVersionInfo.GetVersionInfo(path);
                        f.Company = i.CompanyName;
                        f.Product = i.ProductName;
                        f.Version = i.FileVersion ?? "";
                        return 0;
                    }, 0);
                f.Services = Try(() => ReadServices(pid), null);
            }
        }

        private static void ReadThreadNames(IEnumerable<uint> threads, ProcessDetails f)
        {
            foreach (var t in threads)
            {
                IntPtr ht = OpenThread(0x0800, false, t);
                if (ht == IntPtr.Zero)
                    continue;
                try
                {
                    IntPtr p;
                    if (GetThreadDescription(ht, out p) >= 0 && p != IntPtr.Zero)
                    {
                        string n = Marshal.PtrToStringUni(p);
                        LocalFree(p);
                        if (!string.IsNullOrEmpty(n))
                            f.ThreadNames[t] = n;
                    }
                }
                catch (EntryPointNotFoundException)
                {
                }
                finally
                {
                    NativeMethods.CloseHandle(ht);
                }
            }
        }

        private static string ReadCommandLine(IntPtr h)
        {
            int n;
            NtQueryInformationProcess(h, 60, IntPtr.Zero, 0, out n);
            if (n <= 0 || n > 200000)
                return null;
            IntPtr b = Marshal.AllocHGlobal(n);
            try
            {
                if (NtQueryInformationProcess(h, 60, b, n, out n) != 0)
                    return null;
                int t = Marshal.ReadInt16(b) & 0xFFFF;
                IntPtr p = Marshal.ReadIntPtr(b, 8);
                return p == IntPtr.Zero ? null : Marshal.PtrToStringUni(p, t / 2);
            }
            finally
            {
                Marshal.FreeHGlobal(b);
            }
        }

        private static string ReadServices(uint pid)
        {
            IntPtr sc = OpenSCManager(null, null, 4);
            if (sc == IntPtr.Zero)
                return null;
            var l = new List<string>();
            int size = 1 << 18, missing, n, counters = 0;
            IntPtr b = Marshal.AllocHGlobal(size);
            try
            {
                bool more;
                do
                {
                    more = !EnumServicesStatusEx(sc, 0, 0x30, 1, b, size, out missing, out n, ref counters, IntPtr.Zero) && counters != 0;
                    for (int i = 0; i < n; i++)
                    {
                        IntPtr p = new IntPtr(b.ToInt64() + i * 56);
                        if ((uint)Marshal.ReadInt32(p, 16 + 28) == pid)
                            l.Add(Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, 8)) + " (" + Marshal.PtrToStringUni(Marshal.ReadIntPtr(p))
                                + ")");
                    }
                }
                while (more);
            }
            finally
            {
                Marshal.FreeHGlobal(b);
                CloseServiceHandle(sc);
            }

            return l.Count == 0 ? null : string.Join(", ", l.ToArray());
        }

        private static int CountConnections(uint pid)
        {
            int total = 0;
            foreach (int family in new[]
            {
                2,
                23
            }

            )
            {
                int size = 0;
                GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, 5, 0);
                if (size == 0)
                    continue;
                size += 4096;
                IntPtr b = Marshal.AllocHGlobal(size);
                try
                {
                    if (GetExtendedTcpTable(b, ref size, false, family, 5, 0) != 0)
                        continue;
                    int n = Marshal.ReadInt32(b), line = family == 2 ? 24 : 56;
                    for (int i = 0; i < n; i++)
                    {
                        int o = 4 + i * line;
                        int connectionState = Marshal.ReadInt32(b, family == 2 ? o : o + 48);
                        if (connectionState == 5 && (uint)Marshal.ReadInt32(b, o + line - 4) == pid)
                            total++;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(b);
                }
            }

            return total;
        }

        private static readonly Dictionary<string, string> driverDescriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Description of a driver, taken from its own file.
        public static string DescribeDriver(string n)
        {
            string d;
            if (driverDescriptions.TryGetValue(n, out d))
                return d;
            bool ok;
            string isSystem = Environment.GetFolderPath(Environment.SpecialFolder.System);
            foreach (var p in new[]
            {
                DriverDetails.FindPath(n, out ok),
                isSystem + "\\drivers\\" + n,
                isSystem + "\\" + n
            }

            )
            {
                try
                {
                    if (!System.IO.File.Exists(p))
                        continue;
                    var i = FileVersionInfo.GetVersionInfo(p);
                    d = i.FileDescription;
                    if (!string.IsNullOrEmpty(i.CompanyName)
                        && (d == null || d.IndexOf(i.CompanyName, StringComparison.OrdinalIgnoreCase) < 0))
                        d = (string.IsNullOrEmpty(d) ? n : d) + ", " + i.CompanyName;
                    break;
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }
            }

            return driverDescriptions[n] = string.IsNullOrEmpty(d) ? n : d;
        }
    }
}
