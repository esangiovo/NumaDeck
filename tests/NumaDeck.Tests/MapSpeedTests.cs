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
            RunInWindowThread(() =>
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
            });
            // It took more than 400 ms when each text copied the whole picture. The build machine is slow, so there is a lot of room.
            Assert.True(drawing + flow < 150, "drawing " + drawing.ToString("0.0") + " ms, movement " + flow.ToString("0.0") + " ms, same scene again " + hovering.ToString("0.0") + " ms");
        }

        [Fact]
        public void PaintsTheMapOnTheWindow()
        {
            int bright = 0, background = 0, total = 0;
            RunInWindowThread(() =>
            {
                using (var map = new HardwareMap(false) { Size = new Size(1300, 800) })
                using (var picture = new Bitmap(1300, 800))
                {
                    map.SetScene(BusyScene());
                    map.DrawToBitmap(picture, new Rectangle(0, 0, 1300, 800));
                    for (int y = 0; y < 800; y += 2)
                    {
                        for (int x = 0; x < 1300; x += 2)
                        {
                            var color = picture.GetPixel(x, y);
                            total++;
                            if (Math.Min(color.R, Math.Min(color.G, color.B)) > 170)
                                bright++;
                            if (color.ToArgb() == Theme.Background.ToArgb())
                                background++;
                        }
                    }
                }
            });
            // The texts are the only thing almost white, and between the parts there is only the background.
            Assert.InRange(bright, 300, total / 20);
            Assert.InRange(background, total / 5, total * 9 / 10);
        }

        private static void RunInWindowThread(Action action)
        {
            Exception problem = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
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
        }
    }
}
