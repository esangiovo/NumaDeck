using System;
using System.Security.AccessControl;
using System.Threading;

namespace NumaDeck
{
    /// <summary>
    /// Locks that monitoring programs share by agreement, so that two of them never use the same bus at once.
    /// </summary>
    internal static class HardwareLock
    {
        public const string Pci = @"Global\Access_PCI", Smbus = @"Global\Access_SMBUS.HTP.Method";
        private const int WaitMs = 100;

        /// <summary>Runs the action with the bus reserved. Returns false if another program kept it busy.</summary>
        public static bool Run(string name, Action action)
        {
            Mutex mutex;
            try
            {
                mutex = Open(name);
            }
            catch (Exception e) when (e is UnauthorizedAccessException || e is WaitHandleCannotBeOpenedException)
            {
                Suppressed.Note(e);
                return false;
            }

            using (mutex)
            {
                bool isMine;
                try
                {
                    isMine = mutex.WaitOne(WaitMs);
                }
                catch (AbandonedMutexException)
                {
                    isMine = true; // The other program closed without letting go.
                }

                if (!isMine)
                    return false;
                try
                {
                    action();
                }
                finally
                {
                    mutex.ReleaseMutex();
                }

                return true;
            }
        }

        private static Mutex Open(string name)
        {
            Mutex existing;
            const MutexRights Needed = MutexRights.Synchronize | MutexRights.Modify;
            if (Mutex.TryOpenExisting(name, Needed, out existing))
                return existing;
            // Programs without administrator rights take part in the agreement too.
            var security = new MutexSecurity();
            security.AddAccessRule(new MutexAccessRule(new System.Security.Principal.SecurityIdentifier(
                System.Security.Principal.WellKnownSidType.WorldSid, null), MutexRights.FullControl, AccessControlType.Allow));
            bool isNew;
            return new Mutex(false, name, out isNew, security);
        }
    }
}
