using System.Collections.Generic;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Describes the whole PC for the About page. Everything comes from Windows and from the BIOS, without other programs.
    /// </summary>
    internal static class PcSummary
    {
        public static DetailsList Build(Engine engine, MachineInfo machine)
        {
            var list = new DetailsList();
            AddWindows(list);
            AddBoard(list, machine);
            AddProcessors(list, engine.Cpu);
            AddMemory(list, engine.Cpu, machine);
            AddCards(list, engine.Gpus);
            AddDisks(list);
            return list;
        }

        /// <summary>The capabilities of a processor, for this page and for the details of the processor on the map.</summary>
        public static void AddFeatures(DetailsList list, ProcessorInfo cpu)
        {
            list.Heading(T("Processor features"), T("dimmed = it does not have it"));
            list.ChipsOf(cpu.Features);
            if (cpu.FamilyFeatures.Count == 0)
                return;
            list.Heading(T("Common to this processor family"), T("not confirmed by Windows"));
            list.ChipsOf(cpu.FamilyFeatures);
        }

        private static void AddWindows(DetailsList list)
        {
            var windows = WindowsState.Read();
            list.Heading(T("Operating system"));
            list.Pair("Windows", windows.Name + (windows.Release == null ? "" : " " + windows.Release));
            list.Pair(T("Build"), windows.Build);
            list.Pair(T("Startup"), windows.IsUefi == null ? null : windows.IsUefi.Value ? "UEFI" : T("Legacy BIOS"));
            AddSwitch(list, "Secure Boot", windows.HasSecureBoot);
            list.Pair("TPM", windows.TpmVersion == "" ? T("Not found: none, or off in the BIOS") : windows.TpmVersion);
            AddSwitch(list, T("Memory integrity (HVCI)"), windows.HasMemoryIntegrity);
            AddSwitch(list, T("GPU scheduling (HAGS)"), windows.HasGpuScheduling);
            list.Paragraph(T("Some online games only open with TPM 2.0 and Secure Boot. Memory integrity protects Windows and can cost some performance in games."));
        }

        private static void AddSwitch(DetailsList list, string name, bool? isOn)
        {
            if (isOn != null)
                list.Pair(name, isOn.Value ? T("On") : T("Off"), isOn.Value ? Theme.GameColor : Theme.Text);
        }

        private static void AddBoard(DetailsList list, MachineInfo machine)
        {
            var board = Motherboard.Read();
            list.Heading(T("Motherboard"));
            list.Pair(T("Model"), Join(" ", board.Maker, board.Model));
            list.Pair("Chipset", machine.Chipset);
            list.Pair("BIOS", Join(", ", Join(" ", board.BiosMaker, board.BiosVersion), board.BiosDate));
        }

        private static void AddProcessors(DetailsList list, CpuTopology topology)
        {
            int count = topology.SocketMasks.Count;
            list.Heading(count > 1 ? T("Processors") : T("Processor"));
            ProcessorInfo cpu = null;
            for (int i = 0; i < count; i++)
            {
                cpu = ProcessorInfo.Read(topology, i);
                list.Pair(count > 1 ? "CPU" + i : T("Model"), cpu.Name);
            }

            if (cpu == null)
                return;
            // Boards with two processors only accept equal ones, so the last one speaks for both.
            list.Pair(T("Code name"), Join(", ", cpu.Codename, cpu.Process));
            list.Pair(T("Microcode"), cpu.Microcode);
            if (count > 1)
                list.Pair("NUMA", topology.IsNumaEnabled ? T("On") : T("Off"));
            AddFeatures(list, cpu);
        }

        private static void AddMemory(DetailsList list, CpuTopology topology, MachineInfo machine)
        {
            list.Heading(T("Memory"));
            list.Pair(T("Total"), SizeFormat.Format(SystemMemory.Read().Total));
            var counts = new Dictionary<string, int>();
            foreach (var m in machine.Modules)
            {
                if (!m.IsPopulated)
                    continue;
                string name = (SizeFormat.Format((long)m.Megabytes << 20) + " " + m.Kind).Trim() + (m.RatedSpeed > 0 ? "-" + m.RatedSpeed : "")
                    + (m.HasEcc ? " ECC" : "") + (m.IsRegistered ? " RDIMM" : "") + (m.Brand == null ? "" : ", " + m.Brand);
                int before;
                counts.TryGetValue(name, out before);
                counts[name] = before + 1;
            }

            foreach (var x in counts)
                list.Pair(T("Modules"), x.Value + " \u00d7 " + x.Key);
            double installed = 0;
            machine.Modules.ForEach(m => installed += m.Megabytes / 1024.0);
            double visible = SystemMemory.Read().Total / 1073741824.0;
            if (topology.SocketMasks.Count > 1 && MachineInfo.IsMemoryMissing(installed, visible))
                list.Pair(T("Out of use"), T("The modules add up to {0} GB, but Windows only sees {1} GB. In the BIOS, check whether memory mirroring is on and whether every module is detected.",
                    installed.ToString("0"), visible.ToString("0")), Theme.Amber);
            int used = machine.Modules.FindAll(m => m.IsPopulated).Count;
            list.Pair(T("Slots"), used == 0 ? null : T("{0} of {1} in use", used, machine.Modules.Count));
        }

        private static void AddCards(DetailsList list, List<GpuDevice> cards)
        {
            foreach (var card in cards)
            {
                list.Heading(cards.Count > 1 ? T("Graphics card on bus {0}", card.Bus) : T("Graphics card"));
                list.Pair(T("Model"), card.Name);
                list.Pair(T("Brand"), GpuMaker.OfBoard(card.Id));
                list.Pair(T("Memory"), card.Memory > 0 ? SizeFormat.Format((long)card.Memory) : null);
                list.Pair("Driver", Join(", ", card.DriverVersion, card.DriverDate));
            }
        }

        private static void AddDisks(DetailsList list)
        {
            var disks = PhysicalDisk.FindAll();
            if (disks.Count == 0)
                return;
            list.Heading(T("Disks"));
            foreach (var disk in disks)
                list.Pair(disk.Kind == "" ? T("Disk {0}", disk.Number) : disk.Kind,
                    Join(", ", disk.Model, disk.Size > 0 ? SizeFormat.Format(disk.Size) : null));
        }

        /// <summary>Joins only what is known.</summary>
        private static string Join(string separator, params string[] parts)
            => string.Join(separator, System.Array.FindAll(parts, x => !string.IsNullOrEmpty(x)));
    }
}
