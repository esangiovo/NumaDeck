using System;
using System.Runtime.InteropServices;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// Windows functions used across the program.
    /// </summary>
    internal static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int L, T, R, B;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint Low;
            public int High;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TOKEN_PRIVILEGES
        {
            public int Count;
            public LUID Luid;
            public int Attr;
        }

        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")]
        public static extern uint PrivateExtractIcons(string file, int index, int width, int height, IntPtr[] icons, uint[] ids, uint count,
            uint flags);
        [DllImport("user32")]
        public static extern bool DestroyIcon(IntPtr icon);
        [DllImport("kernel32", SetLastError = true)]
        public static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")]
        public static extern bool Process32First(IntPtr h, ref PROCESSENTRY32 e);
        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")]
        public static extern bool Process32Next(IntPtr h, ref PROCESSENTRY32 e);
        [DllImport("kernel32", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32")]
        public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
        public static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder sb, ref uint size);
        [DllImport("kernel32")]
        public static extern bool GetProcessTimes(IntPtr h, out long create, out long exit, out long kernel, out long user);
        [DllImport("kernel32", SetLastError = true)]
        public static extern bool GetProcessAffinityMask(IntPtr h, out UIntPtr proc, out UIntPtr sys);
        [DllImport("kernel32", SetLastError = true)]
        public static extern bool SetProcessAffinityMask(IntPtr h, UIntPtr mask);
        [DllImport("kernel32", SetLastError = true)]
        public static extern bool SetProcessDefaultCpuSets(IntPtr h, uint[] ids, uint count);
        [DllImport("kernel32", SetLastError = true)]
        public static extern bool GetSystemCpuSetInformation(IntPtr buf, uint len, out uint ret, IntPtr proc, uint flags);
        [DllImport("kernel32", SetLastError = true)]
        public static extern bool GetLogicalProcessorInformationEx(int rel, IntPtr buf, ref uint len);
        [DllImport("kernel32")]
        public static extern bool GetNumaHighestNodeNumber(out uint n);
        [DllImport("kernel32")]
        public static extern bool ProcessIdToSessionId(uint pid, out uint s);
        [DllImport("kernel32")]
        public static extern IntPtr GetCurrentProcess();
        [DllImport("advapi32", SetLastError = true)]
        public static extern bool OpenProcessToken(IntPtr p, uint acc, out IntPtr tok);
        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "LookupPrivilegeValueW")]
        public static extern bool LookupPrivilegeValue(string sys, string name, out LUID luid);
        [DllImport("advapi32", SetLastError = true)]
        public static extern bool AdjustTokenPrivileges(IntPtr tok, bool all, ref TOKEN_PRIVILEGES st, int len, IntPtr prev, IntPtr ret);
        [DllImport("user32")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")]
        public static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
        public delegate bool EnumWindowsCallback(IntPtr w, IntPtr x);
        [DllImport("user32")]
        public static extern bool EnumWindows(EnumWindowsCallback f, IntPtr x);
        [DllImport("user32")]
        public static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32")]
        public static extern bool IsIconic(IntPtr w);
        [DllImport("user32")]
        public static extern bool GetWindowRect(IntPtr w, out RECT r);
        [DllImport("user32", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
        public static extern int GetClassName(IntPtr w, StringBuilder sb, int n);
        [DllImport("user32")]
        public static extern bool SetProcessDPIAware();
        [DllImport("dwmapi")]
        public static extern int DwmSetWindowAttribute(IntPtr w, int attr, ref int val, int size);
        public const uint QUERY = 0x1000, SET_INFO = 0x0200, SET_LIMITED = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        public struct THREADENTRY32
        {
            public uint dwSize, cntUsage, tid, pid;
            public int bas, delta;
            public uint flags;
        }

        [DllImport("kernel32")]
        public static extern bool Thread32First(IntPtr h, ref THREADENTRY32 e);
        [DllImport("kernel32")]
        public static extern bool Thread32Next(IntPtr h, ref THREADENTRY32 e);
        [DllImport("kernel32", SetLastError = true)]
        public static extern bool GetProcessDefaultCpuSets(IntPtr h, uint[] ids, uint count, out uint need);
        [DllImport("kernel32")]
        public static extern bool K32EnumProcesses([Out] uint[] pids, int bytes, out int usados);
        [DllImport("ntdll")]
        public static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int ret);
        [DllImport("uxtheme", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr h, string a, string b);

        public static void EnablePrivilege(string nome)
        {
            try
            {
                IntPtr tok;
                LUID id;
                if (!OpenProcessToken(GetCurrentProcess(), 0x28, out tok))
                    return;
                if (LookupPrivilegeValue(null, nome, out id))
                {
                    var tp = new TOKEN_PRIVILEGES
                    {
                        Count = 1,
                        Luid = id,
                        Attr = 2
                    };
                    AdjustTokenPrivileges(tok, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
                }

                CloseHandle(tok);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }
        }
    }
}
