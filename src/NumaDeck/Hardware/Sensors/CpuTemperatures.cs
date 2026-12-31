using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// Temperature of each processor, from its own sensor.
    /// </summary>
    internal sealed class CpuTemperatures : IDisposable
    {
        [DllImport("kernel32")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32")]
        private static extern IntPtr GetCurrentThread();

        [DllImport("kernel32", SetLastError = true)]
        private static extern UIntPtr SetThreadAffinityMask(IntPtr thread, UIntPtr mask);

        [DllImport("kernel32", SetLastError = true)]
        private static extern bool GetProcessAffinityMask(IntPtr process, out UIntPtr mask, out UIntPtr systemMask);

        // Registers of Intel processors (MSR).
        private const long PackageStatus = 0x1B1, CoreStatus = 0x19C, Target = 0x1A2;

        /// <summary>Register THM_TCON_CUR_TMP of AMD processors.</summary>
        private const long AmdSensor = 0x59800;

        /// <summary>It is already too hot this many degrees before the processor slows down.</summary>
        private const double Margin = 8;

        /// <summary>The same reading on the processors before Ryzen, which are families 10h to 16h.</summary>
        private const long OldAmdSensor = 0xA4, OldAmdPowerUnit = 0xD8200CA4;
        private const int FirstRyzen = 0x17;

        private const double UsualAmdLimit = 95, UsualOldAmdLimit = 70;

        private readonly CpuTopology cpu;
        private readonly bool isAmd;
        private readonly double amdOffset;
        private readonly int family, model;
        private PawnIo module;

        public CpuTemperatures(CpuTopology topology, string vendor, string name, string identifier)
        {
            cpu = topology;
            isAmd = vendor == "AuthenticAMD";
            amdOffset = OffsetOf(name);
            var m = Regex.Match(identifier ?? "", @"Family (\d+) Model (\d+)");
            family = m.Success ? int.Parse(m.Groups[1].Value) : 0;
            model = m.Success ? int.Parse(m.Groups[2].Value) : 0;
        }

        public bool Open()
        {
            if (module == null)
                module = PawnIo.Load(!isAmd ? "IntelMSR" : family < FirstRyzen ? "AMDFamily10" : "AMDFamily17");
            return module != null;
        }

        /// <summary>One for each processor; null for the ones that do not answer.</summary>
        public List<Temperature> Read()
        {
            var r = new List<Temperature>();
            for (int i = 0; i < cpu.SocketMasks.Count; i++)
                r.Add(module == null ? null : !isAmd ? ReadIntel(i) : family < FirstRyzen ? ReadOldAmd(i) : i == 0 ? ReadAmd() : null); // The driver only reaches the first AMD.
            return r;
        }

        private Temperature ReadAmd()
        {
            long[] value = null;
            HardwareLock.Run(HardwareLock.Pci, () => value = module.Run("ioctl_read_smn", 1, AmdSensor));
            return value == null ? null : DecodeAmd(value[0], amdOffset);
        }

        private Temperature ReadOldAmd(int socket)
        {
            bool isInPowerUnit = IsInPowerUnit(family, model);
            long[] value = null;
            HardwareLock.Run(HardwareLock.Pci, () => value = !isInPowerUnit ? module.Run("ioctl_read_miscctl", 1, socket, OldAmdSensor)
                : socket == 0 ? module.Run("ioctl_read_smu", 1, OldAmdPowerUnit) : null);
            return value == null ? null : DecodeOldAmd(value[0], family, model);
        }

        private static bool IsInPowerUnit(int family, int model) => family == 0x15 && model >= 0x60 && model <= 0x7F;

        /// <summary>In eighths of a degree. Some use a second scale, which starts at 49 below zero.</summary>
        internal static Temperature DecodeOldAmd(long value, int family, int model)
        {
            const long Selection = 0x30000;
            bool isSecondScale = family >= 0x15 && (value & Selection) == Selection;
            if (IsInPowerUnit(family, model) && (value & Selection) != 0)
                return null;
            long eighths = value >> 21 & 0x7FF;
            if (isSecondScale && family == 0x15 && model < 0x10)
                eighths &= 0x7FC;
            return Temperature.Create(eighths / 8.0 - (isSecondScale ? 49 : 0), 0, UsualOldAmdLimit);
        }

        /// <summary>The registers belong to the core that asks, so the question has to be made from the right processor.</summary>
        private Temperature ReadIntel(int socket)
        {
            Temperature r = null;
            ulong mask = cpu.SocketMasks[socket];
            RunOn(mask & (~mask + 1), () => r = DecodeIntel(Register(PackageStatus), Register(Target)));
            if (r != null)
                return r;
            // Older processors only have the sensors of the cores.
            foreach (ulong core in cpu.Cores.FindAll(x => (x & mask) != 0))
            {
                Temperature one = null;
                RunOn(core & (~core + 1), () => one = DecodeIntel(Register(CoreStatus), Register(Target)));
                if (one != null && (r == null || one.Celsius > r.Celsius))
                    r = one;
            }

            return r;
        }

        private long Register(long number)
        {
            var value = module.Run("ioctl_read_msr", 1, number);
            return value == null ? 0 : value[0];
        }

        /// <summary>NumaDeck keeps itself on the processor of the apps, so it has to widen its own limit for an instant.</summary>
        private static void RunOn(ulong thread, Action action)
        {
            UIntPtr own, system;
            IntPtr process = GetCurrentProcess();
            if (!GetProcessAffinityMask(process, out own, out system))
                return;
            bool isOutside = (own.ToUInt64() & thread) == 0;
            if (isOutside && !NativeMethods.SetProcessAffinityMask(process, system))
                return;
            try
            {
                var before = SetThreadAffinityMask(GetCurrentThread(), new UIntPtr(thread));
                if (before == UIntPtr.Zero)
                    return;
                try
                {
                    action();
                }
                finally
                {
                    SetThreadAffinityMask(GetCurrentThread(), before);
                }
            }
            finally
            {
                if (isOutside)
                    NativeMethods.SetProcessAffinityMask(process, own);
            }
        }

        /// <summary>The sensor counts how many degrees are left until the processor slows down.</summary>
        internal static Temperature DecodeIntel(long status, long target)
        {
            const long IsValid = 0x80000000;
            const int UsualTarget = 100;
            if ((status & IsValid) == 0)
                return null;
            int limit = (int)(target >> 16 & 0xFF);
            if (limit < 60 || limit > 125)
                limit = UsualTarget;
            return Temperature.Create(limit - (status >> 16 & 0x7F), limit, limit, Margin);
        }

        internal static Temperature DecodeAmd(long value, double offset)
        {
            const long WideRange = 0x80000, OtherSelection = 0x30000;
            double celsius = (value >> 21 & 0x7FF) * 0.125;
            if ((value & WideRange) != 0 || (value & OtherSelection) == OtherSelection)
                celsius -= 49;
            return Temperature.Create(celsius + offset, 0, UsualAmdLimit - Margin);
        }

        /// <summary>The first Ryzen declare more than they have, to make the fan spin sooner.</summary>
        internal static double OffsetOf(string name)
            => Regex.IsMatch(name ?? "", @"Ryzen \d 1[678]00X") ? -20 : Regex.IsMatch(name ?? "", @"Threadripper (19|29)\d\d") ? -27
                : Regex.IsMatch(name ?? "", @"Ryzen 7 2700X") ? -10 : 0;

        public void Dispose()
        {
            if (module != null)
                module.Dispose();
            module = null;
        }
    }
}
