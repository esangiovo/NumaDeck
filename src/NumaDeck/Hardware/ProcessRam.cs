using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;

namespace NumaDeck
{
    /// <summary>
    /// Reads how much RAM each process uses, counting only what belongs to it, like Task Manager.
    /// </summary>
    internal class ProcessRam : IDisposable
    {
        private PdhQuery query;
        private IntPtr counter;
        private bool isOpen;

        /// <summary>Bytes by number of the process.</summary>
        public Dictionary<uint, long> Read()
        {
            if (!isOpen)
            {
                isOpen = true;
                query = PdhQuery.Open();
                // "Process V2" names each instance as "name:pid". It exists from Windows 11 on.
                if (query != null)
                    counter = query.Add(@"\Process V2(*)\Working Set - Private");
            }

            var ram = new Dictionary<uint, long>();
            if (query != null && query.Collect())
            {
                foreach (var x in PdhQuery.Read(counter))
                {
                    uint pid;
                    int colon = x.Key.LastIndexOf(':');
                    if (colon >= 0 && uint.TryParse(x.Key.Substring(colon + 1), out pid))
                        ram[pid] = (long)x.Value;
                }
            }

            return ram.Count > 0 ? ram : WorkingSets();
        }

        /// <summary>For Windows 10. Slightly larger, because it also counts libraries shared with other programs.</summary>
        private static Dictionary<uint, long> WorkingSets()
        {
            var ram = new Dictionary<uint, long>();
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        ram[(uint)p.Id] = p.WorkingSet64;
                    }
                    catch (Exception e) when (e is InvalidOperationException || e is Win32Exception)
                    {
                        // It closed in the meantime.
                    }
                }
            }

            return ram;
        }

        public void Dispose()
        {
            if (query != null)
                query.Dispose();
            query = null;
            isOpen = false;
        }
    }
}
