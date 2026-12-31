using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace NumaDeck
{
    /// <summary>
    /// Asks CPU-Z now and then for the temperature of the memory, on the processors where only it reaches the sensors. It is a copy with
    /// almost everything turned off, so that it takes about ten seconds.
    /// </summary>
    internal sealed class CpuZSensors
    {
        private const int SecondsBetweenReadings = 300, MinutesToForget = 12, LongestMs = 60000, MostFailures = 3;

        private const string Settings = "[CPU-Z]\r\nPCI=1\r\nMaxPCIBus=256\r\nChipset=1\r\nACPI=0\r\nDMI=0\r\nSensor=0\r\nSMBus=0\r\nSPD=0\r\n"
            + "Display=0\r\nUseDisplayAPI=0\r\nBusClock=0\r\nCheckUpdates=0\r\n";

        private readonly string folder;
        private int isBusy, failures;
        private DateTime startedAt = DateTime.MinValue, readAt = DateTime.MinValue;
        private volatile List<List<Temperature>> values = new List<List<Temperature>>();

        /// <summary>For the report.</summary>
        public string Status { get; private set; } = "";

        /// <param name="appFolder">Of the program: a folder that ordinary programs cannot change if it was installed.</param>
        public CpuZSensors(string appFolder)
        {
            folder = Path.Combine(appFolder, "cpu-z");
        }

        /// <summary>One list for each processor; empty if there is no recent reading.</summary>
        public List<List<Temperature>> Values
            => (DateTime.Now - readAt).TotalMinutes < MinutesToForget ? values : new List<List<Temperature>>();

        public DateTime ReadAt => readAt;

        /// <summary>Uses the report that the timings came from.</summary>
        public void Take(string report, DateTime when)
        {
            var found = MemoryControllers.Parse(report);
            if (found.Count == 0 || when <= readAt)
                return;
            values = found;
            readAt = when;
        }

        /// <summary>Starts a reading in the background if it is time.</summary>
        /// <param name="program">Path of CPU-Z.</param>
        public void Step(string program)
        {
            if (program == null || failures >= MostFailures || (DateTime.Now - startedAt).TotalSeconds < SecondsBetweenReadings
                || Interlocked.Exchange(ref isBusy, 1) == 1)
                return;
            startedAt = DateTime.Now;
            ThreadPool.QueueUserWorkItem(x =>
            {
                try
                {
                    failures = Read(program) ? 0 : failures + 1;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is Win32Exception)
                {
                    failures++;
                    Status = e.Message;
                }
                finally
                {
                    isBusy = 0;
                }
            });
        }

        private bool Read(string program)
        {
            string copy = Path.Combine(folder, "cpuz.exe"), report = Path.Combine(folder, "ram.txt");
            Prepare(program, copy);
            File.Delete(report);
            var clock = Stopwatch.StartNew();
            using (var p = Process.Start(new ProcessStartInfo(copy, "-txt=ram") { UseShellExecute = false, WorkingDirectory = folder }))
            {
                try
                {
                    p.PriorityClass = ProcessPriorityClass.BelowNormal;
                }
                catch (InvalidOperationException e) // It already ended.
                {
                    Suppressed.Note(e);
                }

                if (!p.WaitForExit(LongestMs))
                {
                    p.Kill();
                    Status = "took too long";
                    return false;
                }
            }

            string time = (clock.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s";
            if (!File.Exists(report))
            {
                Status = "no report, " + time;
                return false;
            }

            var before = readAt;
            Take(File.ReadAllText(report, Encoding.Default), DateTime.Now);
            Status = (readAt > before ? "ok, " : "no sensors, ") + time;
            return readAt > before;
        }

        /// <summary>CPU-Z only reads the settings that are next to it, and the ones of the user stay as they are.</summary>
        private void Prepare(string program, string copy)
        {
            Directory.CreateDirectory(folder);
            var original = new FileInfo(program);
            var existing = new FileInfo(copy);
            if (!existing.Exists || existing.Length != original.Length || existing.LastWriteTimeUtc != original.LastWriteTimeUtc)
                File.Copy(program, copy, true);
            File.WriteAllText(Path.Combine(folder, "cpuz.ini"), Settings);
        }
    }
}
