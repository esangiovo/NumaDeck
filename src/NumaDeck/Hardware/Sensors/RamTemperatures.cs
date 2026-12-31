using System;
using System.Collections.Generic;

namespace NumaDeck
{
    /// <summary>
    /// Temperature of the memory modules that have a sensor: all DDR5 and part of the DDR4, mostly the ones for servers. Only reads.
    /// </summary>
    internal sealed class RamTemperatures : IDisposable
    {
        private const int Slots = 8, WordTransfer = 3, Read = 1, MostTries = 3;

        // Sensor of DDR3 and DDR4 modules (JC-42.4).
        private const int SensorAddress = 0x18, SensorTemperature = 5, SensorMaker = 6;

        // Hub of DDR5 modules (SPD5118).
        private const int HubAddress = 0x50, HubKind = 0, HubTemperature = 0x31, HubSignature = 0x1851;

        /// <summary>Above this the memory refreshes twice as often and gets slower.</summary>
        private const double UsualLimit = 85;

        private readonly List<int> addresses = new List<int>();
        private readonly bool isAmd, isSkylakeServer;
        private readonly bool isDdr5, hasSensors;
        private PawnIo module;
        private int bus, tries;

        /// <param name="kind">Such as "DDR4".</param>
        /// <param name="isSkylakeServer">On these the modules are attached to the processor itself.</param>
        public RamTemperatures(string vendor, string kind, bool isSkylakeServer)
        {
            isAmd = vendor == "AuthenticAMD";
            this.isSkylakeServer = isSkylakeServer;
            isDdr5 = kind == "DDR5";
            hasSensors = isDdr5 || kind == "DDR4" || kind == "DDR3";
        }

        /// <summary>The hottest module, or null if none says.</summary>
        public Temperature Step()
        {
            if (!hasSensors || tries >= MostTries)
                return null;
            if (module == null && !Find())
            {
                tries++;
                return null;
            }

            Temperature hottest = null;
            HardwareLock.Run(HardwareLock.Smbus, () =>
            {
                foreach (int address in addresses)
                {
                    var value = ReadModule(address);
                    if (value != null && (hottest == null || value.Celsius > hottest.Celsius))
                        hottest = value;
                }
            });
            return hottest;
        }

        /// <summary>Looks for modules on the buses of this PC and keeps the first bus where one answers.</summary>
        private bool Find()
        {
            foreach (string name in isAmd ? new[] { "SmbusPIIX4", "SmbusNCT6793" } : isSkylakeServer ? new[] { "SmbusIntelSkylakeIMC", "SmbusI801" }
                : new[] { "SmbusI801", "SmbusNCT6793" })
            {
                module = PawnIo.Load(name);
                if (module == null)
                    continue;
                int buses = name == "SmbusIntelSkylakeIMC" ? 2 : 1;
                for (bus = 0; bus < buses && addresses.Count == 0; bus++)
                {
                    HardwareLock.Run(HardwareLock.Smbus, () =>
                    {
                        if (buses > 1)
                            module.Run("ioctl_smbus_index", 0, bus);
                        for (int i = 0; i < Slots; i++)
                        {
                            int address = (isDdr5 ? HubAddress : SensorAddress) + i;
                            if (IsSensor(address) && ReadModule(address) != null)
                                addresses.Add(address);
                        }
                    });
                }

                if (addresses.Count > 0)
                    return true;
                Dispose();
            }

            return false;
        }

        private bool IsSensor(int address)
        {
            int value = ReadWord(address, isDdr5 ? HubKind : SensorMaker);
            return isDdr5 ? value == HubSignature : value > 0 && value < 0xFFFF;
        }

        private Temperature ReadModule(int address)
        {
            int value = ReadWord(address, isDdr5 ? HubTemperature : SensorTemperature);
            return value < 0 ? null : Decode(value, isDdr5);
        }

        /// <summary>-1 if nothing answers at this address.</summary>
        private int ReadWord(int address, int register)
        {
            var value = module.Run("ioctl_smbus_xfer", 5, address, Read, register, WordTransfer, 0, 0, 0, 0, 0);
            return value == null ? -1 : (int)(value[0] & 0xFFFF);
        }

        /// <summary>Both kinds use 13 bits with sign, in sixteenths of a degree. The older one sends the high part first.</summary>
        internal static Temperature Decode(int word, bool isDdr5)
        {
            int value = (isDdr5 ? word : word >> 8 | (word & 0xFF) << 8) & 0x1FFF;
            if (value >= 0x1000)
                value -= 0x2000;
            return Temperature.Create(value / 16.0, 0, UsualLimit);
        }

        public void Dispose()
        {
            if (module != null)
                module.Dispose();
            module = null;
        }
    }
}
