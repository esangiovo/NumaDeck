using System;
using System.Collections.Generic;
using System.IO;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Everything that is read and checked before the main window opens.
    /// </summary>
    internal class StartupSequence
    {
        private const int UpdateTimeoutMs = 4000;

        private readonly string folder;
        private readonly AppConfig config;
        private readonly ActivityLog log;
        private readonly bool isQuiet;
        private CpuTopology cpu;
        private List<GpuDevice> gpus = new List<GpuDevice>();

        public readonly List<StartupStep> Steps = new List<StartupStep>();
        public Engine Engine { get; private set; }
        public ReleaseInfo Update { get; private set; }

        /// <summary>Raised on the working thread every time a step changes.</summary>
        public event Action Changed;

        /// <param name="quiet">True when starting in the tray: the update check is left for later.</param>
        public StartupSequence(string appFolder, AppConfig settings, ActivityLog activityLog, bool quiet)
        {
            folder = appFolder;
            config = settings;
            log = activityLog;
            isQuiet = quiet;
        }

        public void Run()
        {
            var actions = new List<KeyValuePair<StartupStep, Func<StartupStep, StepState>>>();
            Action<string, Func<StartupStep, StepState>> add = (name, action) =>
            {
                var step = new StartupStep(name);
                Steps.Add(step);
                actions.Add(new KeyValuePair<StartupStep, Func<StartupStep, StepState>>(step, action));
            };
            add(T("Processors"), ReadProcessors);
            add(T("Memory"), ReadMemory);
            add(T("Graphics cards"), ReadGraphicsCards);
            add(T("Your settings"), PrepareEngine);
            add(T("Last session"), CheckLastSession);
            if (!isQuiet)
                add(T("New version"), CheckUpdate);
            foreach (var x in actions)
            {
                x.Key.State = StepState.Running;
                Notify();
                x.Key.State = x.Value(x.Key);
                Notify();
            }
        }

        private void Notify()
        {
            var changed = Changed;
            if (changed != null)
                changed();
        }

        private StepState ReadProcessors(StartupStep step)
        {
            cpu = CpuTopology.Read();
            int count = cpu.SocketMasks.Count;
            step.Detail = (count > 1 ? count + " x " : "") + HardwareMonitor.CpuName();
            return StepState.Good;
        }

        private StepState ReadMemory(StartupStep step)
        {
            if (cpu.SocketMasks.Count < 2)
            {
                step.Detail = T("Single processor, a single pool");
                return StepState.Good;
            }

            step.Detail = cpu.IsNumaEnabled ? T("NUMA on, each CPU has its own RAM") : T("NUMA off in the BIOS");
            return cpu.IsNumaEnabled ? StepState.Good : StepState.Attention;
        }

        private StepState ReadGraphicsCards(StartupStep step)
        {
            gpus = GpuDevice.FindAll(cpu);
            step.Detail = gpus.Count == 0 ? T("No card found") : string.Join(", ", gpus.ConvertAll(g => g.Name));
            return gpus.Count == 0 ? StepState.Attention : StepState.Good;
        }

        private StepState PrepareEngine(StartupStep step)
        {
            Engine = new Engine(cpu, config, log)
            {
                Gpus = gpus,
                GpuPreferences = new GpuPreference(Path.Combine(folder, "original-gpu-preferences.txt")),
                Guard = new RuleGuard(log),
                Power = new PowerPlanManager(Path.Combine(folder, "original-power-plan.txt"), log)
            };
            step.Detail = Engine.CanSplit
                ? T("Games on CPU{0}, everything else on CPU{1}", Engine.GameSocket, Engine.AppSocket)
                : T("Observing only, nothing is changed");
            log.Add(LogKind.General,
                T("NumaDeck {2} started. Games on CPU{0}{1}.", Engine.GameSocket,
                    Engine.GamesGpu != null ? T(", where the {0} is", Engine.GamesGpu.Name) : "", AppInfo.VersionText));
            return StepState.Good;
        }

        private StepState CheckLastSession(StartupStep step)
        {
            string sensorSteps = SensorTrace.Start(folder);
            string lastSign = RunningMarker.Start(folder);
            if (lastSign == null)
            {
                step.Detail = T("Closed normally");
                return StepState.Good;
            }

            log.Add(LogKind.Notice, T("Last time the program stopped without being closed. Last sign of life: {0}", lastSign));
            if (RunningMarker.LastSeen != null && PowerLoss.HappenedAfter(RunningMarker.LastSeen.Value))
                StopSensors(sensorSteps);
            step.Detail = T("Stopped without being closed");
            return StepState.Attention;
        }

        /// <summary>The whole PC stopped, which only a driver can cause. It may have been a power cut, but it is not worth the risk.</summary>
        private void StopSensors(string steps)
        {
            log.Add(LogKind.Error, T("The PC stopped while NumaDeck was open. The temperatures by driver were turned off, to be safe.")
                + (steps.Length > 0 ? "\r\n" + steps.TrimEnd() : ""));
            if (!config.ReadSensors || !PawnIoDriver.IsInstalled)
                return;
            config.ReadSensors = false;
            config.ReadUntestedSensors = false;
            config.SensorsStopped = true;
            config.Save();
        }

        private StepState CheckUpdate(StartupStep step)
        {
            if (!config.CheckUpdates || !AppInfo.HasRepository)
            {
                step.Detail = T("Check turned off");
                return StepState.Good;
            }

            try
            {
                Update = Updater.Check(UpdateTimeoutMs);
                step.Detail = Update == null ? T("You have the latest one") : T("NumaDeck {0} is available", Update.Version);
                return StepState.Good;
            }
            catch (Exception e) when (Updater.IsExpected(e))
            {
                log.Add(LogKind.General, T("Could not check for a new version: {0}", e.Message));
                step.Detail = T("Could not check now");
                return StepState.Attention;
            }
        }
    }
}
