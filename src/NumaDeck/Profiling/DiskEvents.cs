using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace NumaDeck
{
    /// <summary>
    /// Adds up the disk events of a Windows trace. Most writes reach the disk later, from the System process, so the events of the files
    /// tell which program they came from.
    /// </summary>
    internal class DiskEvents
    {
        /// <summary>EVENT_TRACE_FLAG_DISK_IO and EVENT_TRACE_FLAG_FILE_IO_INIT.</summary>
        public const int TraceFlags = 0x100 | 0x04000000;

        private const uint SystemPid = 4;

        // Start of the GUIDs of the classes DiskIo and FileIo of the Windows kernel.
        private const int DiskClass = 0x3d6fa8d4, FileClass = unchecked((int)0x90cbdc39);
        private const int DiskRead = 10, DiskWrite = 11, FileRead = 67, FileWrite = 68;

        // Offsets in EVENT_RECORD.
        private const int ProviderOffset = 24, OpcodeOffset = 45, LengthOffset = 86, DataOffset = 96;

        /// <summary>A transfer still without an owner: bytes for each disk, file and direction.</summary>
        private struct Transfer
        {
            public int Disk;
            public bool IsWrite;
            public uint Thread;
            public long File;
        }

        private readonly Dictionary<Transfer, long> transfers = new Dictionary<Transfer, long>();
        private readonly Dictionary<long, uint> threadByFile = new Dictionary<long, uint>();
        private readonly Dictionary<int, long[]> responses = new Dictionary<int, long[]>(); // Disk -> ticks and count.

        /// <summary>Returns true if the record was a disk or file event.</summary>
        public bool Add(IntPtr record)
        {
            int provider = Marshal.ReadInt32(record, ProviderOffset);
            if (provider != DiskClass && provider != FileClass)
                return false;
            int opcode = Marshal.ReadByte(record, OpcodeOffset), length = (ushort)Marshal.ReadInt16(record, LengthOffset);
            IntPtr data = Marshal.ReadIntPtr(record, DataOffset);
            if (provider == DiskClass && (opcode == DiskRead || opcode == DiskWrite) && length >= 52)
                AddTransfer(data, opcode == DiskWrite);
            else if (provider == FileClass && (opcode == FileRead || opcode == FileWrite) && length >= 40)
                threadByFile[Marshal.ReadInt64(data, 24)] = (uint)Marshal.ReadInt32(data, 32);
            return true;
        }

        /// <summary>DiskIo_TypeGroup1: disk, flags, size, reserved, position, file, request, response time and thread.</summary>
        private void AddTransfer(IntPtr data, bool isWrite)
        {
            var key = new Transfer
            {
                Disk = Marshal.ReadInt32(data),
                IsWrite = isWrite,
                File = Marshal.ReadInt64(data, 24),
                Thread = (uint)Marshal.ReadInt32(data, 48)
            };
            long bytes;
            transfers.TryGetValue(key, out bytes);
            transfers[key] = bytes + (uint)Marshal.ReadInt32(data, 8);
            long[] response;
            if (!responses.TryGetValue(key.Disk, out response))
                responses[key.Disk] = response = new long[2];
            response[0] += Marshal.ReadInt64(data, 40);
            response[1]++;
        }

        public List<DiskUse> ByProcess(Dictionary<uint, uint> processByThread)
        {
            var uses = new Dictionary<string, DiskUse>();
            foreach (var x in transfers)
            {
                uint pid, thread;
                if (!processByThread.TryGetValue(x.Key.Thread, out pid))
                    pid = SystemPid;
                uint owner;
                if (pid == SystemPid && threadByFile.TryGetValue(x.Key.File, out thread) && processByThread.TryGetValue(thread, out owner))
                    pid = owner;
                DiskUse use;
                if (!uses.TryGetValue(x.Key.Disk + " " + pid, out use))
                    uses[x.Key.Disk + " " + pid] = use = new DiskUse { Disk = x.Key.Disk, Pid = pid };
                if (x.Key.IsWrite)
                    use.Written += x.Value;
                else
                    use.Read += x.Value;
            }

            return new List<DiskUse>(uses.Values);
        }

        /// <summary>Writes the lines that <see cref="MeasurementReader"/> reads.</summary>
        public void Print(StringBuilder text, Dictionary<uint, uint> processByThread)
        {
            foreach (var use in ByProcess(processByThread))
                text.Append("d ").Append(use.Disk).Append(' ').Append(use.Pid).Append(' ').Append(use.Read).Append(' ').Append(use.Written)
                    .Append('\n');
            foreach (var x in responses)
                text.Append("w ").Append(x.Key).Append(' ').Append(x.Value[0] * 1000000 / Stopwatch.Frequency / x.Value[1]).Append('\n');
        }
    }
}
