using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace NumaDeck
{
    /// <summary>
    /// One module loaded in the PawnIO driver. Windows does not let programs read these sensors, and the driver only runs signed modules.
    /// </summary>
    internal sealed class PawnIo : IDisposable
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags,
            IntPtr template);

        [DllImport("kernel32", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output,
            int outputSize, out int returned, IntPtr overlapped);

        private const string Device = @"\\?\GLOBALROOT\Device\PawnIO";
        private const uint ReadWriteAccess = 0xC0000000, ShareReadWrite = 3, OpenExisting = 3;
        private const uint DeviceType = 41394u << 16, LoadModule = DeviceType | 0x821 << 2, RunFunction = DeviceType | 0x841 << 2;
        private const int NameLength = 32;

        private readonly SafeFileHandle device;
        private string name;

        /// <summary>What went wrong last, for the report.</summary>
        public static string Status = "";

        private PawnIo(SafeFileHandle handle)
        {
            device = handle;
        }

        /// <summary>Returns null if the driver is not installed or the module is not for this PC.</summary>
        public static PawnIo Load(string module)
        {
            var handle = CreateFile(Device, ReadWriteAccess, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                Status = "PawnIO: " + Marshal.GetLastWin32Error();
                handle.Dispose();
                return null;
            }

            SensorTrace.Note("loading " + module);
            var content = ReadModule(module);
            int returned;
            if (DeviceIoControl(handle, LoadModule, content, content.Length, null, 0, out returned, IntPtr.Zero))
            {
                Status = module + ": ok";
                SensorTrace.Note("loaded " + module);
                return new PawnIo(handle) { name = module };
            }

            Status = module + ": " + Marshal.GetLastWin32Error();
            handle.Dispose();
            return null;
        }

        internal static byte[] ReadModule(string name)
        {
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("NumaDeck.Sensors." + name + ".bin"))
            using (var output = new MemoryStream())
            {
                input.CopyTo(output);
                return output.ToArray();
            }
        }

        /// <summary>Runs a function of the module. Returns null if it refused or failed.</summary>
        /// <param name="results">How many numbers the function gives back.</param>
        public long[] Run(string function, int results, params long[] arguments)
        {
            var input = new byte[NameLength + arguments.Length * sizeof(long)];
            Encoding.ASCII.GetBytes(function, 0, Math.Min(function.Length, NameLength - 1), input, 0);
            Buffer.BlockCopy(arguments, 0, input, NameLength, arguments.Length * sizeof(long));
            var output = new byte[results * sizeof(long)];
            int returned;
            string step = name + " " + function + " " + string.Join(" ", Array.ConvertAll(arguments, x => x.ToString("X")));
            SensorTrace.Note("asking " + step);
            if (!DeviceIoControl(device, RunFunction, input, input.Length, output, output.Length, out returned, IntPtr.Zero))
            {
                SensorTrace.Note("refused " + step);
                return null;
            }

            SensorTrace.Note("answered " + step);
            var values = new long[results];
            Buffer.BlockCopy(output, 0, values, 0, Math.Min(returned, output.Length));
            return values;
        }

        public void Dispose() => device.Dispose();
    }
}
