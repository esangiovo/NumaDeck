using System;
using System.IO;

namespace NumaDeck.Tests
{
    /// <summary>A PC with two 14-core processors: 0-27 on CPU0, 28-55 on CPU1.</summary>
    internal static class TestData
    {
        public const ulong Socket0 = 0x000000000FFFFFFFUL, Socket1 = 0x00FFFFFFF0000000UL;

        public static CpuTopology DualXeon()
        {
            var cpu = new CpuTopology { AllCores = Socket0 | Socket1, FirstThreads = 0x55555555555555UL, SecondThreads = 0xAAAAAAAAAAAAAAUL };
            cpu.SocketMasks.Add(Socket0);
            cpu.SocketMasks.Add(Socket1);
            return cpu;
        }

        public static GpuDevice Card(CpuTopology cpu, string id, int bus)
        {
            var card = new GpuDevice { Id = id, Bus = bus };
            card.ResolveCpus(cpu, false, 0);
            return card;
        }

        /// <summary>New folder, removed at the end of the test.</summary>
        public sealed class Folder : IDisposable
        {
            public readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NumaDeck-" + Guid.NewGuid().ToString("N"));

            public Folder()
            {
                Directory.CreateDirectory(Path);
            }

            public string File(string name) => System.IO.Path.Combine(Path, name);

            public void Dispose()
            {
                Directory.Delete(Path, true);
            }
        }
    }
}
