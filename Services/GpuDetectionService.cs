using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ShaderPurge.Services
{
    public class GpuInfo
    {
        public string Name { get; set; } = "Generic Display Adapter";
        public string Vendor { get; set; } = "Unknown";
        public string DriverVersion { get; set; } = string.Empty;
        public ulong AdapterRam { get; set; }

        public string VendorColorHex => Vendor switch
        {
            "AMD" => "#FF4655",       // Radeon Crimson
            "NVIDIA" => "#76B900",    // GeForce Neon Green
            "Intel" => "#0071C5",     // Intel Arc Blue
            _ => "#60CDFF"            // Generic Cyan
        };

        public string VendorSecondaryColorHex => Vendor switch
        {
            "AMD" => "#FF7A85",
            "NVIDIA" => "#A6F01A",
            "Intel" => "#40B4FF",
            _ => "#99E5FF"
        };

        public string RamFormatted
        {
            get
            {
                if (AdapterRam == 0) return string.Empty;
                double gb = AdapterRam / (1024.0 * 1024.0 * 1024.0);
                double roundedGb = Math.Round(gb);

                // If within 0.25 GB of a standard whole number (e.g., 15.92 GB -> 16 GB, 7.95 GB -> 8 GB)
                if (Math.Abs(gb - roundedGb) < 0.25)
                {
                    return $"{roundedGb:0} GB VRAM";
                }

                return $"{gb:0.#} GB VRAM";
            }
        }
    }

    public class GpuDetectionService
    {
        public List<GpuInfo> DetectGpus()
        {
            var gpus = new List<GpuInfo>();

            // 1. Primary Strategy: Query Windows Display Driver Registry for 64-bit QWORD VRAM
            try
            {
                var regGpus = QueryRegistryGpus();
                if (regGpus.Count > 0)
                {
                    gpus.AddRange(regGpus);
                }
            }
            catch
            {
                // Ignore and proceed to DXGI / WMI
            }

            // 2. Secondary Strategy: Query DXGI Adapter (DirectX Graphics Infrastructure)
            try
            {
                var dxgiGpus = QueryDxgiGpus();
                if (dxgiGpus.Count > 0)
                {
                    if (gpus.Count == 0)
                    {
                        gpus.AddRange(dxgiGpus);
                    }
                    else
                    {
                        // Supplement any missing VRAM sizes
                        foreach (var gpu in gpus)
                        {
                            if (gpu.AdapterRam == 0)
                            {
                                var match = dxgiGpus.FirstOrDefault(d =>
                                    d.Name.Equals(gpu.Name, StringComparison.OrdinalIgnoreCase) ||
                                    d.Vendor.Equals(gpu.Vendor, StringComparison.OrdinalIgnoreCase));
                                if (match != null && match.AdapterRam > 0)
                                {
                                    gpu.AdapterRam = match.AdapterRam;
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore DXGI errors
            }

            // 3. Fallback / Correlation Strategy: WMI Win32_VideoController
            if (gpus.Count == 0)
            {
                try
                {
                    var wmiGpus = QueryWmiGpus();
                    gpus.AddRange(wmiGpus);
                }
                catch
                {
                    // Ignore WMI errors
                }
            }

            if (gpus.Count == 0)
            {
                gpus.Add(new GpuInfo
                {
                    Name = "DirectX Display Adapter",
                    Vendor = "Generic"
                });
            }

            // Order so dedicated high-VRAM GPUs (NVIDIA, AMD, Intel Arc) appear first
            return gpus.OrderByDescending(g => g.AdapterRam).ToList();
        }

        private static List<GpuInfo> QueryRegistryGpus()
        {
            var results = new List<GpuInfo>();
            const string classKeyPath = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

            using var classKey = Registry.LocalMachine.OpenSubKey(classKeyPath);
            if (classKey == null) return results;

            foreach (var subKeyName in classKey.GetSubKeyNames())
            {
                // Subkeys are 0000, 0001, 0002, etc.
                if (!int.TryParse(subKeyName, out _)) continue;

                using var subKey = classKey.OpenSubKey(subKeyName);
                if (subKey == null) continue;

                var driverDesc = subKey.GetValue("DriverDesc")?.ToString();
                if (string.IsNullOrWhiteSpace(driverDesc)) continue;

                // Skip generic remote desktop adapters or basic renderers if real GPU is present
                if (driverDesc.Contains("Basic Display Adapter", StringComparison.OrdinalIgnoreCase) ||
                    driverDesc.Contains("Remote Display", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var driverVer = subKey.GetValue("DriverVersion")?.ToString() ?? string.Empty;

                // Query 64-bit QWORD VRAM (HardwareInformation.qwMemorySize)
                ulong vram = 0;
                var qwMem = subKey.GetValue("HardwareInformation.qwMemorySize");
                if (qwMem != null)
                {
                    vram = ParseQwordValue(qwMem);
                }

                // Fallback to 32-bit DWORD if qwMemorySize is not present
                if (vram == 0)
                {
                    var dwordMem = subKey.GetValue("HardwareInformation.MemorySize");
                    if (dwordMem != null)
                    {
                        vram = ParseQwordValue(dwordMem);
                    }
                }

                string vendor = DetectVendor(driverDesc);
                results.Add(new GpuInfo
                {
                    Name = driverDesc,
                    Vendor = vendor,
                    DriverVersion = driverVer,
                    AdapterRam = vram
                });
            }

            return results;
        }

        private static List<GpuInfo> QueryDxgiGpus()
        {
            var results = new List<GpuInfo>();

            try
            {
                var factoryGuid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
                if (CreateDXGIFactory1(ref factoryGuid, out IntPtr pFactory) == 0 && pFactory != IntPtr.Zero)
                {
                    try
                    {
                        var factory = (IDXGIFactory1)Marshal.GetObjectForIUnknown(pFactory);
                        uint adapterIndex = 0;

                        while (factory.EnumAdapters1(adapterIndex, out IntPtr pAdapter) == 0)
                        {
                            try
                            {
                                var adapter = (IDXGIAdapter1)Marshal.GetObjectForIUnknown(pAdapter);
                                adapter.GetDesc1(out DXGI_ADAPTER_DESC1 desc);

                                string descName = desc.Description.Trim();
                                if (!string.IsNullOrWhiteSpace(descName) &&
                                    !descName.Contains("Basic Render Driver", StringComparison.OrdinalIgnoreCase) &&
                                    !descName.Contains("Software Adapter", StringComparison.OrdinalIgnoreCase))
                                {
                                    results.Add(new GpuInfo
                                    {
                                        Name = descName,
                                        Vendor = DetectVendor(descName),
                                        AdapterRam = (ulong)desc.DedicatedVideoMemory.ToInt64()
                                    });
                                }

                                Marshal.Release(pAdapter);
                            }
                            catch
                            {
                                if (pAdapter != IntPtr.Zero) Marshal.Release(pAdapter);
                            }

                            adapterIndex++;
                        }
                    }
                    finally
                    {
                        Marshal.Release(pFactory);
                    }
                }
            }
            catch
            {
                // Fallback gracefully
            }

            return results;
        }

        private static List<GpuInfo> QueryWmiGpus()
        {
            var results = new List<GpuInfo>();

            using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_VideoController");
            foreach (ManagementObject mo in searcher.Get())
            {
                var name = mo["Name"]?.ToString() ?? string.Empty;
                var driverVersion = mo["DriverVersion"]?.ToString() ?? string.Empty;
                ulong ram = 0;

                if (mo["AdapterRAM"] != null && ulong.TryParse(mo["AdapterRAM"].ToString(), out var parsedRam))
                {
                    ram = parsedRam;
                }

                if (!string.IsNullOrWhiteSpace(name))
                {
                    string vendor = DetectVendor(name);
                    results.Add(new GpuInfo
                    {
                        Name = name,
                        Vendor = vendor,
                        DriverVersion = driverVersion,
                        AdapterRam = ram
                    });
                }
            }

            return results;
        }

        private static ulong ParseQwordValue(object value)
        {
            if (value is long l) return (ulong)Math.Max(0, l);
            if (value is ulong ul) return ul;
            if (value is int i) return (ulong)Math.Max(0, i);
            if (value is uint ui) return ui;
            if (value is byte[] bytes)
            {
                if (bytes.Length >= 8) return BitConverter.ToUInt64(bytes, 0);
                if (bytes.Length >= 4) return BitConverter.ToUInt32(bytes, 0);
            }
            if (ulong.TryParse(value.ToString(), out var parsed))
            {
                return parsed;
            }
            return 0;
        }

        public static string DetectVendor(string name)
        {
            var upper = name.ToUpperInvariant();
            if (upper.Contains("NVIDIA") || upper.Contains("GEFORCE") || upper.Contains("RTX") || upper.Contains("GTX") || upper.Contains("QUADRO"))
            {
                return "NVIDIA";
            }
            if (upper.Contains("AMD") || upper.Contains("RADEON") || upper.Contains("ATI") || upper.Contains("RYZEN"))
            {
                return "AMD";
            }
            if (upper.Contains("INTEL") || upper.Contains("ARC") || upper.Contains("IRIS") || upper.Contains("UHD") || upper.Contains("HD GRAPHICS"))
            {
                return "Intel";
            }
            return "Generic";
        }

        #region DXGI Interop
        [DllImport("dxgi.dll", SetLastError = true)]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr ppFactory);

        [ComImport]
        [Guid("770aae78-f26f-4dba-a829-253c83d1b387")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIFactory1
        {
            [PreserveSig]
            int SetPrivateData();
            [PreserveSig]
            int SetPrivateDataInterface();
            [PreserveSig]
            int GetPrivateData();
            [PreserveSig]
            int GetParent();
            [PreserveSig]
            int EnumAdapters();
            [PreserveSig]
            int MakeWindowAssociation();
            [PreserveSig]
            int GetWindowAssociation();
            [PreserveSig]
            int CreateSwapChain();
            [PreserveSig]
            int CreateSoftwareAdapter();
            [PreserveSig]
            int EnumAdapters1(uint adapter, out IntPtr ppAdapter);
            [PreserveSig]
            bool IsCurrent();
        }

        [ComImport]
        [Guid("29038f61-3839-4626-91fd-086879011a05")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIAdapter1
        {
            [PreserveSig]
            int SetPrivateData();
            [PreserveSig]
            int SetPrivateDataInterface();
            [PreserveSig]
            int GetPrivateData();
            [PreserveSig]
            int GetParent();
            [PreserveSig]
            int GetDesc();
            [PreserveSig]
            int CheckInterfaceSupport();
            [PreserveSig]
            int GetDesc1(out DXGI_ADAPTER_DESC1 pDesc);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_ADAPTER_DESC1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public IntPtr DedicatedVideoMemory;
            public IntPtr DedicatedSystemMemory;
            public IntPtr SharedSystemMemory;
            public LUID AdapterLuid;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }
        #endregion
    }
}
