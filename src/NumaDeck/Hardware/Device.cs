using System;
using System.Collections.Generic;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// A hardware device, with its driver, parents, children and interrupt lines.
    /// </summary>
    internal class Device
    {
        public string Id, Name, Service, Vendor, Location, Key;
        public bool IsStarted;
        public int ProblemCode;
        public uint NodeId, Parent;
        public List<int> IrqLines = new List<int>();
        public bool UsesMsi;
        public List<Device> Children = new List<Device>(), SharedWith = new List<Device>();
        public string State => IsStarted ? T("Active") : ProblemCode == 22 ? T("Disabled") : ProblemCode == 14 ? T("Restart needed")
            : ProblemCode != 0 ? T("Has a problem (code {0})", ProblemCode) : T("Stopped");
        public bool IsHub => Service != null && Service.IndexOf("hub", StringComparison.OrdinalIgnoreCase) >= 0;

        // What is attached to it, not counting hubs.
        public void CollectAttached(List<string> l)
        {
            foreach (var f in Children)
            {
                if (!f.IsHub)
                {
                    if (!l.Contains(f.Name))
                        l.Add(f.Name);
                }
                else
                    f.CollectAttached(l);
            }
        }

        public bool HasHub => Children.Exists(f => f.IsHub);
    }
}
