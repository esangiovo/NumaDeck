using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using Xunit;

namespace NumaDeck.Tests
{
    public class MapSpeedTests
    {
        /// <summary>A dual Xeon with a busy desktop, like the ones the program is made for.</summary>
        internal static Scene BusyScene()
        {
            var scene = new Scene { GameCpu = 1 };
            for (int cpu = 0; cpu < 2; cpu++)
            {
                var view = new CpuView { Name = "CPU" + cpu, Subtitle = "Xeon E5-2680 v4", SubtitleExtra = "14 cores, 28 threads", Load = 40,
                    IsGameCpu = cpu == 1, Temperature = Temperature.Create(48, 90, 90) };
                for (int core = 0; core < 14; core++)
                {
                    view.Cores.Add(new double[] { core * 7, 90 - core * 6 });
                    view.FreeCores.Add(new[] { true, true });
                    view.Lines.Add(new[] { core * 2, core * 2 + 1 });
                    view.Tips.Add("core");
                }

                scene.Cpus.Add(view);
                scene.Ram.Add(new NodeMemory { Cpu = cpu, Total = 128, Used = 40 });
                scene.Modules[cpu] = new RamView { Line1 = "4 channels, DDR4-2400", Line2 = "Timings 15-16-16-36", Tip = "RAM", Channels = 4,
                    MaxChannels = 4, Speed = 2400, Modules = new List<bool> { true, true, true, true } };
                var disk = new StorageCard { Cpu = 0, Lanes = 4, LinkText = "PCIe 3.0 x4", Tip = "Disk" };
                disk.Disks.Add(new DiskRow { Number = cpu, Name = "NVMe SSD 1TB", Detail = "C: 50% used of 931 GB", UsedPercent = 50 });
                scene.Storage.Add(disk);
            }

            scene.Gpus.Add(new GpuView { Name = "Radeon RX 7900 XT", Cpu = 1, Load = 74, Vram = 9, Total = 20, Lanes = 16, LanesMax = 16,
                LinkText = "PCIe 3.0 x16", LinkTip = "Link", Maker = "AMD" });
            for (int i = 0; i < 30; i++)
            {
                bool isGame = i == 0;
                scene.Programs.Add(new ProgramCard { Name = "program" + i + ".exe", Title = "Program " + i, Situation = "Confirmed", Reason = "Reason",
                    Instances = 1 + i % 4, Target = isGame ? 1 : 0, IsGame = isGame, IsMeasured = true, Ram = 300, WorkOnCpu0 = isGame ? 0 : 50,
                    WorkOnCpu1 = isGame ? 50 : 0, Cpu = new[] { isGame ? 0 : 25.0 / (i + 1), isGame ? 30 : 0 },
                    GpuPercent = new double[] { isGame ? 70 : 0 }, Memory = new double[] { 100 } });
            }

            return scene;
        }

        [Fact]
        public void DrawsALargeMapWithoutHoldingTheWindowBack()
        {
            double drawing = 0, flow = 0, hovering = 0;
            Exception problem = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var map = new HardwareMap(true) { Size = new Size(2900, 1200) })
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            map.SetScene(BusyScene());
                            if (i == 0)
                                continue; // The first one also prepares the code.
                            drawing += map.DrawingMs / 5;
                            flow += map.FlowMs / 5;
                        }

                        map.SetScene(BusyScene());
                        hovering = map.FlowMs;
                    }
                }
                catch (Exception e)
                {
                    problem = e;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(problem);
            // It took more than 400 ms when each text copied the whole picture. The build machine is slow, so there is a lot of room.
            Assert.True(drawing + flow < 150, "drawing " + drawing.ToString("0.0") + " ms, movement " + flow.ToString("0.0") + " ms, same scene again " + hovering.ToString("0.0") + " ms");
        }
    }
}
