using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace NumaDeck
{
    /// <summary>
    /// Version of Windows, how it started and which protections are on. A null means that Windows did not say.
    /// </summary>
    internal class WindowsState
    {
        private const string VersionKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        private const string SecureBootKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State";
        private const string GraphicsKey = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
        private const int FirstWindows11Build = 22000, CodeIntegrityClass = 103, MemoryIntegrityOn = 0x400;
        private const uint TpmNotFound = 0x8028400F;

        [StructLayout(LayoutKind.Sequential)]
        private struct TPM_DEVICE_INFO
        {
            public uint StructVersion, TpmVersion, InterfaceType, Revision;
        }

        [DllImport("kernel32")]
        private static extern bool GetFirmwareType(out uint type);

        [DllImport("tbs")]
        private static extern uint Tbsi_GetDeviceInfo(uint size, out TPM_DEVICE_INFO info);

        /// <summary>Such as "Windows 11 Pro".</summary>
        public string Name;

        /// <summary>Such as "24H2".</summary>
        public string Release;

        /// <summary>Such as "26100.9711".</summary>
        public string Build;

        public bool? IsUefi, HasSecureBoot, HasMemoryIntegrity, HasGpuScheduling;

        /// <summary>"2.0", "1.2", "" if there is none or null if unknown.</summary>
        public string TpmVersion;

        public static WindowsState Read()
        {
            var state = new WindowsState();
            int build = Environment.OSVersion.Version.Build;
            state.Name = NameOf(ReadValue(VersionKey, "ProductName") as string, build);
            state.Release = ReadValue(VersionKey, "DisplayVersion") as string;
            state.Build = build + (ReadValue(VersionKey, "UBR") is int ? "." + ReadValue(VersionKey, "UBR") : "");
            state.IsUefi = ReadFirmware();
            state.HasSecureBoot = IsOn(SecureBootKey, "UEFISecureBootEnabled", 1);
            state.HasMemoryIntegrity = ReadMemoryIntegrity();
            state.HasGpuScheduling = IsOn(GraphicsKey, "HwSchMode", 2);
            state.TpmVersion = ReadTpm();
            return state;
        }

        /// <summary>Windows 11 still calls itself Windows 10 in the registry.</summary>
        internal static string NameOf(string productName, int build)
            => productName == null ? "Windows"
                : build >= FirstWindows11Build ? productName.Replace("Windows 10", "Windows 11") : productName;

        private static object ReadValue(string key, string name)
        {
            try
            {
                return Registry.GetValue(key, name, null);
            }
            catch (Exception e) when (e is SecurityException || e is IOException)
            {
                Suppressed.Note(e);
                return null;
            }
        }

        private static bool? IsOn(string key, string name, int on)
        {
            var value = ReadValue(key, name);
            return value is int ? (int)value == on : (bool?)null;
        }

        private static bool? ReadFirmware()
        {
            uint type;
            return GetFirmwareType(out type) && (type == 1 || type == 2) ? type == 2 : (bool?)null;
        }

        private static string ReadTpm()
        {
            TPM_DEVICE_INFO info;
            uint result = Tbsi_GetDeviceInfo((uint)Marshal.SizeOf(typeof(TPM_DEVICE_INFO)), out info);
            if (result == TpmNotFound)
                return "";
            return result != 0 ? null : info.TpmVersion == 2 ? "2.0" : info.TpmVersion == 1 ? "1.2" : null;
        }

        private static bool? ReadMemoryIntegrity()
        {
            // SYSTEM_CODEINTEGRITY_INFORMATION: size and options.
            IntPtr buffer = Marshal.AllocHGlobal(8);
            try
            {
                Marshal.WriteInt32(buffer, 0, 8);
                Marshal.WriteInt32(buffer, 4, 0);
                int returned;
                if (NativeMethods.NtQuerySystemInformation(CodeIntegrityClass, buffer, 8, out returned) != 0)
                    return null;
                return (Marshal.ReadInt32(buffer, 4) & MemoryIntegrityOn) != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }
}
