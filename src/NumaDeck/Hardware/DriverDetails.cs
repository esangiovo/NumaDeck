using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Everything Windows tells about one driver and the devices it serves. Read only.
    /// </summary>
    internal class DriverDetails
    {
        public string Name, Path, Description, Company, Product, Version, Service, ServiceName, StartMode, PackageVersion, PackageDate,
            Provider;
        public DateTime FileDate;
        public long Size;
        public DateTime When = DateTime.Now;
        public List<Device> Devices = new List<Device>();
        public bool IsLoaded;
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_List_SizeW")]
        private static extern int ListaTam(out uint n, string filter, uint f);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_ListW")]
        private static extern int Lista(string filter, [Out] char[] b, uint n, uint f);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")]
        private static extern int Localizar(out uint node, string id, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Get_Parent")]
        private static extern int PaiDe(out uint parent, uint node, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Get_DevNode_Status")]
        private static extern int Estado(out uint st, out uint problemCode, uint node, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Get_DevNode_Registry_PropertyW")]
        private static extern int Prop(uint node, uint which, out uint kind, byte[] b, ref uint n, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Get_First_Log_Conf")]
        private static extern int Conf(out IntPtr c, uint node, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Get_Next_Res_Des")]
        private static extern int Proximo(out IntPtr r, IntPtr de, uint kind, IntPtr rid, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Get_Res_Des_Data_Size")]
        private static extern int DadosTam(out uint n, IntPtr r, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Get_Res_Des_Data")]
        private static extern int Dados(IntPtr r, byte[] b, uint n, uint f);
        [DllImport("cfgmgr32", EntryPoint = "CM_Free_Res_Des_Handle")]
        private static extern int SoltarRes(IntPtr r);
        [DllImport("cfgmgr32", EntryPoint = "CM_Free_Log_Conf_Handle")]
        private static extern int SoltarConf(IntPtr c);

        private static string ReadText(uint node, uint which)
        {
            var b = new byte[1024];
            uint n = 1024, t;
            if (Prop(node, which, out t, b, ref n, 0) != 0 || t != 1 && t != 2 || n < 2)
                return null;
            string s = Encoding.Unicode.GetString(b, 0, (int)n);
            int z = s.IndexOf('\0');
            if (z >= 0)
                s = s.Substring(0, z);
            return s.Trim() == "" ? null : s.Trim();
        }

        private static string ShortenName(string s)
        {
            string t = s.Replace("(R)", "").Replace("(TM)", "").Replace(" series", "").Replace(" chipset", "").Replace("  ", " ").Trim();
            return t == "" ? s : t;
        }

        private static void ReadInterrupts(Device a)
        {
            IntPtr c;
            if (Conf(out c, a.NodeId, 2) != 0)
                return;
            IntPtr r = c;
            bool first = true;
            try
            {
                for (int i = 0; i < 64; i++)
                {
                    IntPtr q;
                    int e = Proximo(out q, r, 4, IntPtr.Zero, 0);
                    if (!first)
                        SoltarRes(r);
                    first = true;
                    if (e != 0)
                        break;
                    r = q;
                    first = false;
                    uint n;
                    if (DadosTam(out n, r, 0) != 0 || n < 16)
                        continue;
                    var b = new byte[n];
                    if (Dados(r, b, n, 0) != 0)
                        continue;
                    int line = BitConverter.ToInt32(b, 12);
                    if (line < 0)
                        a.UsesMsi = true;
                    else if (!a.IrqLines.Contains(line))
                        a.IrqLines.Add(line); // Negative number: message-signaled interrupt (MSI), which is never shared.
                }

                if (!first)
                    SoltarRes(r);
            }
            finally
            {
                SoltarConf(c);
            }
        }

        // Every present device, with parents, children and interrupt lines.
        public static List<Device> ReadAllDevices()
        {
            var l = new List<Device>();
            uint n;
            if (ListaTam(out n, null, 0x100) != 0 || n < 2)
                return l;
            n += 2048;
            var b = new char[n];
            if (Lista(null, b, n, 0x100) != 0)
                return l;
            var info = new Dictionary<uint, Device>();
            foreach (var id in new string (b).Split('\0'))
            {
                if (id == "")
                    continue;
                uint node;
                if (Localizar(out node, id, 0) != 0 || info.ContainsKey(node))
                    continue;
                var a = new Device
                {
                    Id = id,
                    NodeId = node
                };
                uint st, pr;
                if (Estado(out st, out pr, node, 0) == 0)
                {
                    a.IsStarted = (st & 8) != 0;
                    a.ProblemCode = (st & 0x400) != 0 ? (int)pr : 0;
                }

                a.Name = ShortenName(ReadText(node, 0xD) ?? ReadText(node, 1) ?? id);
                a.Service = ReadText(node, 5);
                a.Vendor = ReadText(node, 0xC);
                a.Location = ReadText(node, 0xE);
                a.Key = ReadText(node, 0xA);
                PaiDe(out a.Parent, node, 0);
                if (a.IsStarted)
                    ReadInterrupts(a);
                info[node] = a;
                l.Add(a);
            }

            foreach (var a in l)
            {
                Device p;
                if (a.Parent != a.NodeId && info.TryGetValue(a.Parent, out p))
                    p.Children.Add(a);
                foreach (var o in l)
                {
                    if (o != a && o.IrqLines.Exists(x => a.IrqLines.Contains(x)))
                        a.SharedWith.Add(o);
                }
            }

            return l;
        }

        // Path of each loaded driver, as Windows reports it.
        private static Dictionary<string, string> paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static DateTime pathsReadAt = DateTime.MinValue;

        private static Dictionary<string, string> GetLoadedPaths()
        {
            lock (pathsLock)
            {
                if ((DateTime.Now - pathsReadAt).TotalSeconds < 5)
                    return paths;
                pathsReadAt = DateTime.Now;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string windowsPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                int n = 1 << 20, returned;
                IntPtr p = Marshal.AllocHGlobal(n);
                try
                {
                    if (NativeMethods.NtQuerySystemInformation(11, p, n, out returned) != 0)
                        return paths;
                    int q = Marshal.ReadInt32(p);
                    for (int i = 0; i < q && 8 + (i + 1) * 296 <= n; i++)
                    {
                        IntPtr m = new IntPtr(p.ToInt64() + 8 + i * 296);
                        string s = Marshal.PtrToStringAnsi(new IntPtr(m.ToInt64() + 40)) ?? "";
                        int o = Marshal.ReadInt16(m, 38);
                        string name = o > 0 && o < s.Length ? s.Substring(o) : s;
                        if (s.StartsWith("\\SystemRoot\\", StringComparison.OrdinalIgnoreCase))
                            s = windowsPath + s.Substring(11);
                        else if (s.StartsWith("\\??\\"))
                            s = s.Substring(4);
                        else if (s.StartsWith("\\Windows\\", StringComparison.OrdinalIgnoreCase))
                            s = windowsPath + s.Substring(8);
                        d[name] = s;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(p);
                }

                return paths = d;
            }
        }

        private static readonly object pathsLock = new object ();

        public static string FindPath(string n, out bool isLoaded)
        {
            string c;
            isLoaded = GetLoadedPaths().TryGetValue(n, out c);
            if (!isLoaded)
            {
                c = Environment.GetFolderPath(Environment.SpecialFolder.System) + "\\drivers\\" + n;
            }

            return c;
        }

        // What the most common ones do, in one sentence.
        private static readonly string[, ] KnownPurposes =
        {
            {
                "usbehci.sys",
                T("Runs the motherboard's USB 2.0 ports.")
            },
            {
                "usbuhci.sys",
                T("Runs old USB 1.1 ports.")
            },
            {
                "usbohci.sys",
                T("Runs old USB 1.1 ports.")
            },
            {
                "usbport.sys",
                T("Shared part of the USB 1.1 and 2.0 drivers. Works together with usbehci.sys.")
            },
            {
                "usbxhci.sys",
                T("Runs USB 3.0 and newer ports.")
            },
            {
                "usbhub.sys",
                T("Runs USB 2.0 hubs.")
            },
            {
                "usbhub3.sys",
                T("Runs USB 3.0 hubs.")
            },
            {
                "ucx01000.sys",
                T("Shared part of the USB 3.0 controllers.")
            },
            {
                "usbccgp.sys",
                T("Runs USB devices that have several functions.")
            },
            {
                "amdkmdag.sys",
                T("Main driver of AMD graphics cards.")
            },
            {
                "nvlddmkm.sys",
                T("Main driver of NVIDIA graphics cards.")
            },
            {
                "dxgkrnl.sys",
                T("The part of DirectX that talks to the graphics card.")
            },
            {
                "dxgmms2.sys",
                T("Schedules the work and the memory of the graphics card.")
            },
            {
                "win32kfull.sys",
                T("Windows' own windows, mouse and keyboard.")
            },
            {
                "win32kbase.sys",
                T("Windows' own windows, mouse and keyboard.")
            },
            {
                "win32k.sys",
                T("Windows' own windows, mouse and keyboard.")
            },
            {
                "ndis.sys",
                T("Foundation of every network adapter.")
            },
            {
                "tcpip.sys",
                T("Internet and local network.")
            },
            {
                "rtwlanu.sys",
                T("Realtek USB Wi-Fi adapter.")
            },
            {
                "afd.sys",
                T("Connects programs to the network.")
            },
            {
                "netio.sys",
                T("Shared part of Windows networking.")
            },
            {
                "vwififlt.sys",
                T("Windows Wi-Fi filter.")
            },
            {
                "stornvme.sys",
                T("NVMe SSDs.")
            },
            {
                "storport.sys",
                T("Foundation of the disk and SSD drivers.")
            },
            {
                "storahci.sys",
                T("SATA disks and SSDs.")
            },
            {
                "ntfs.sys",
                T("Files on NTFS disks.")
            },
            {
                "fltmgr.sys",
                T("File filters, used by antivirus and backup tools.")
            },
            {
                "wdfilter.sys",
                T("Windows antivirus scanning files.")
            },
            {
                "classpnp.sys",
                T("Shared part of the disk drivers.")
            },
            {
                "hdaudbus.sys",
                T("Sound link of the motherboard and the graphics card.")
            },
            {
                "portcls.sys",
                T("Foundation of the sound drivers.")
            },
            {
                "bthport.sys",
                T("Foundation of Bluetooth.")
            },
            {
                "bthusb.sys",
                T("USB Bluetooth adapter.")
            },
            {
                "wdf01000.sys",
                T("Foundation used by many other drivers.")
            },
            {
                "acpi.sys",
                T("Power and resources of the motherboard.")
            },
            {
                "pci.sys",
                T("Finds and sets up PCI Express cards.")
            },
            {
                "hidclass.sys",
                T("Keyboards, mice and controllers.")
            },
            {
                "wpprecorder.sys",
                T("Internal log used by other drivers.")
            }
        };

        public static string PurposeOf(string n)
        {
            for (int i = 0; i < KnownPurposes.GetLength(0); i++)
            {
                if (KnownPurposes[i, 0].Equals(n, StringComparison.OrdinalIgnoreCase))
                    return KnownPurposes[i, 1];
            }

            return null;
        }

        private static string ReadValue(RegistryKey k, string n)
        {
            var v = k == null ? null : k.GetValue(n);
            string s = v as string;
            if (s == null)
                return null;
            int q = s.StartsWith("@") ? s.LastIndexOf(';') : -1;
            if (q >= 0)
                s = s.Substring(q + 1);
            return s.Trim() == "" || s.StartsWith("@") ? null : s.Trim();
        }

        private static List<string> FindServices(string fileName)
        {
            var l = new List<string>();
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services"))
                {
                    if (k == null)
                        return l;
                    foreach (var n in k.GetSubKeyNames())
                    {
                        try
                        {
                            using (var s = k.OpenSubKey(n))
                            {
                                string i = s == null ? null : s.GetValue("ImagePath") as string;
                                if (i != null ? i.EndsWith("\\" + fileName, StringComparison.OrdinalIgnoreCase)
                                    : (n + ".sys").Equals(fileName, StringComparison.OrdinalIgnoreCase))
                                    l.Add(n);
                            }
                        }
                        catch (Exception ignored)
                        {
                            Suppressed.Note(ignored);
                        }
                    }
                }
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            return l;
        }

        public static DriverDetails Read(string name, DriverDetails before)
        {
            var f = new DriverDetails
            {
                Name = name
            };
            f.Path = FindPath(name, out f.IsLoaded);
            if (before != null && before.Name != name)
                before = null;
            List<string> sv;
            try
            {
                if (File.Exists(f.Path))
                {
                    var i = FileVersionInfo.GetVersionInfo(f.Path);
                    f.Description = i.FileDescription;
                    f.Company = i.CompanyName;
                    f.Product = i.ProductName;
                    f.Version = i.FileVersion;
                    var a = new FileInfo(f.Path);
                    f.FileDate = a.LastWriteTime;
                    f.Size = a.Length;
                }
                else
                    f.Path = null;
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
            }

            sv = before != null ? before.services : FindServices(name);
            f.services = sv;
            if (sv.Count > 0)
            {
                f.Service = string.Join(", ", sv.ToArray());
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\" + sv[0]))
                    {
                        f.ServiceName = ReadValue(k, "DisplayName");
                        object st = k == null ? null : k.GetValue("Start");
                        if (st is int)
                            f.StartMode = (int)st == 0 ? T("With Windows, right at the beginning") : (int)st == 1 ? T("With Windows")
                                : (int)st == 2 ? T("Automatic") : (int)st == 3 ? T("When a device needs it") : T("Disabled");
                    }
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }
            }

            if (sv.Count > 0)
                f.Devices = ReadAllDevices().FindAll(a => a.Service != null
                    && sv.Exists(s => s.Equals(a.Service, StringComparison.OrdinalIgnoreCase)));
            f.Devices.Sort((a, b) => a.IsStarted != b.IsStarted
                ? b.IsStarted.CompareTo(a.IsStarted)
                : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            var with = f.Devices.Find(a => a.Key != null);
            if (with != null)
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Control\\Class\\" + with.Key))
                    {
                        f.PackageVersion = ReadValue(k, "DriverVersion");
                        f.PackageDate = ReadValue(k, "DriverDate");
                        f.Provider = ReadValue(k, "ProviderName");
                        DateTime d;
                        if (f.PackageDate != null
                            && DateTime.TryParse(f.PackageDate, System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.None, out d))
                            f.PackageDate = d.ToString("dd/MM/yyyy");
                    }
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }
            }

            f.When = DateTime.Now;
            return f;
        }

        private List<string> services = new List<string>();
        public bool IsLegacyUsb
            => Name.Equals("usbehci.sys", StringComparison.OrdinalIgnoreCase)
                || Name.Equals("usbuhci.sys", StringComparison.OrdinalIgnoreCase)
                || Name.Equals("usbohci.sys", StringComparison.OrdinalIgnoreCase);

        public static string DescribeInterrupt(Device a)
        {
            if (!a.IsStarted)
                return null;
            if (a.IrqLines.Count == 0)
                return a.UsesMsi ? T("Its own, not shared") : null;
            var n = a.SharedWith.ConvertAll(x => x.Name);
            return T("Line {0}{1}", string.Join(", ", a.IrqLines.ConvertAll(x => x.ToString()).ToArray()),
                n.Count == 0 ? T(", its own") : T(", shared with {0}", string.Join(T(" and "), n.ToArray())));
        }

        // For the report.
        public string ToReport()
        {
            var s = new StringBuilder(T("DEVICES OF {0}:\r\n", Name));
            foreach (var a in Devices)
            {
                var l = new List<string>();
                a.CollectAttached(l);
                s.Append(T("  {0} | {1} | {2} | connected to it: {3}\r\n", a.State, a.Name, DescribeInterrupt(a) ?? "-",
                    l.Count == 0 ? T("nothing") : string.Join(", ", l.ToArray())));
            }

            if (Devices.Count == 0)
                s.Append(T("  none\r\n"));
            return s.ToString();
        }
    }
}
