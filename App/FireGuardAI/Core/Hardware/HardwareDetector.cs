using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using FireGuardAI.Core.Models;

namespace FireGuardAI.Core.Hardware;

public static class HardwareDetector
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;        // 0 = Offline (Battery), 1 = Online (AC), 255 = Unknown
        public byte BatteryFlag;         // Bit 7 (128) = No system battery, 255 = Unknown
        public byte BatteryLifePercent;  // 0..100, 255 = Unknown
        public byte SystemStatusFlag;    // 0 = Battery saver off, 1 = on
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    public static HardwareProfile Detect()
    {
        var sw = Stopwatch.StartNew();
        var profile = new HardwareProfile
        {
            CpuThreadCount = Environment.ProcessorCount,
            CpuCoreCount = Math.Max(1, Environment.ProcessorCount / 2),
            OsVersion = $"Windows {Environment.OSVersion.Version.Major}.{Environment.OSVersion.Version.Minor} (Build {Environment.OSVersion.Version.Build})"
        };

        DetectGpus(profile);
        DetectCpu(profile);
        DetectRam(profile);
        DetectPowerStatus(profile);
        DetectRuntimes(profile);
        ComputeRecommendations(profile);

        sw.Stop();
        profile.ProbeElapsedMs = Math.Max(1, sw.ElapsedMilliseconds);
        return profile;
    }

    private static void DetectGpus(HardwareProfile profile)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, AdapterRAM, AdapterCompatibility, DriverVersion FROM Win32_VideoController");

            var candidates = new List<(string Name, long VramMb, GpuVendor Vendor, string DriverVersion, bool IsDedicated, bool IsVirtual, int Priority)>();

            foreach (ManagementObject obj in searcher.Get())
            {
                var name = obj["Name"]?.ToString()?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name)) continue;
                profile.AllGpus.Add(name);

                long vramBytes = 0;
                if (obj["AdapterRAM"] != null)
                {
                    ulong.TryParse(obj["AdapterRAM"].ToString(), out ulong uBytes);
                    vramBytes = (long)uBytes;
                }
                long vramMb = vramBytes > 0 ? vramBytes / (1024 * 1024) : 0;

                var compat = obj["AdapterCompatibility"]?.ToString() ?? string.Empty;
                var driver = obj["DriverVersion"]?.ToString()?.Trim() ?? "Unknown";
                var vendor = ParseVendor(name + " " + compat);

                bool isVirtual = IsVirtualDisplayAdapter(name);
                bool isDedicated = !isVirtual && IsLikelyDedicatedGpu(name, vendor, vramMb);

                int priority;
                if (isVirtual)
                {
                    priority = 1;
                }
                else if (isDedicated)
                {
                    priority = vendor switch
                    {
                        GpuVendor.Nvidia => 400,
                        GpuVendor.Amd => 350,
                        GpuVendor.Intel => 300,
                        _ => 250
                    };
                }
                else
                {
                    priority = vendor switch
                    {
                        GpuVendor.Intel => 120,
                        GpuVendor.Amd => 115,
                        GpuVendor.Nvidia => 110,
                        _ => 20
                    };
                }

                candidates.Add((name, vramMb, vendor, driver, isDedicated, isVirtual, priority));
            }

            if (candidates.Count > 0)
            {
                var bestDedicated = candidates
                    .Where(c => c.IsDedicated)
                    .OrderByDescending(c => c.Priority)
                    .ThenByDescending(c => c.VramMb)
                    .FirstOrDefault();

                var bestIntegrated = candidates
                    .Where(c => !c.IsDedicated && !c.IsVirtual)
                    .OrderByDescending(c => c.Priority)
                    .ThenByDescending(c => c.VramMb)
                    .FirstOrDefault();

                if (!string.IsNullOrWhiteSpace(bestDedicated.Name))
                {
                    profile.HasDedicatedGpu = true;
                    profile.DedicatedGpuName = bestDedicated.Name;
                }

                if (!string.IsNullOrWhiteSpace(bestIntegrated.Name))
                {
                    profile.IntegratedGpuName = bestIntegrated.Name;
                }

                var best = candidates
                    .OrderByDescending(c => c.Priority)
                    .ThenByDescending(c => c.VramMb)
                    .First();

                profile.GpuName = best.Name;
                profile.GpuVendor = best.Vendor;
                profile.GpuDriverVersion = string.IsNullOrWhiteSpace(best.DriverVersion) ? "Unknown" : best.DriverVersion;

                if (best.Vendor == GpuVendor.Nvidia)
                {
                    // Win32_VideoController.AdapterRAM is uint32 (caps at 4095 MB); query nvidia-smi for exact VRAM + clean driver
                    var (exactVramMb, nvidiaDriver) = TryQueryNvidiaSmi(best.VramMb);
                    profile.GpuVramMb = exactVramMb;
                    if (!string.IsNullOrWhiteSpace(nvidiaDriver))
                    {
                        profile.GpuDriverVersion = nvidiaDriver;
                    }
                }
                else
                {
                    profile.GpuVramMb = best.VramMb;
                }
            }
        }
        catch
        {
            // Keep safe defaults on WMI failure.
        }
    }

    private static bool IsVirtualDisplayAdapter(string name)
    {
        return name.Contains("Basic Display", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Parsec", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Remote", StringComparison.OrdinalIgnoreCase)
            || name.Contains("RDP", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Citrix", StringComparison.OrdinalIgnoreCase)
            || name.Contains("VMware", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Meta ", StringComparison.OrdinalIgnoreCase)
            || name.Contains("IddSample", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLikelyDedicatedGpu(string name, GpuVendor vendor, long vramMb)
    {
        if (vendor == GpuVendor.Nvidia)
        {
            return true;
        }

        if (vendor == GpuVendor.Intel)
        {
            // Intel Arc discrete GPUs (A-series, B-series, Pro) vs integrated UHD/Iris/HD
            return name.Contains("Arc", StringComparison.OrdinalIgnoreCase)
                && !name.Contains("Graphics", StringComparison.OrdinalIgnoreCase);
        }

        if (vendor == GpuVendor.Amd)
        {
            // Integrated AMD APUs typically report "Radeon(TM) Graphics", "Radeon Graphics", or "Vega 3/6/7/8/10/11"
            bool looksIntegrated =
                name.Equals("AMD Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase)
                || name.Equals("AMD Radeon Graphics", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 3", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 6", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 7", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 8", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 9", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 10", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 11", StringComparison.OrdinalIgnoreCase)
                || name.Contains("610M", StringComparison.OrdinalIgnoreCase)
                || name.Contains("660M", StringComparison.OrdinalIgnoreCase)
                || name.Contains("680M", StringComparison.OrdinalIgnoreCase)
                || name.Contains("740M", StringComparison.OrdinalIgnoreCase)
                || name.Contains("760M", StringComparison.OrdinalIgnoreCase)
                || name.Contains("780M", StringComparison.OrdinalIgnoreCase)
                || name.Contains("880M", StringComparison.OrdinalIgnoreCase)
                || name.Contains("890M", StringComparison.OrdinalIgnoreCase);

            if (looksIntegrated) return false;

            return name.Contains("RX ", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Radeon Pro", StringComparison.OrdinalIgnoreCase)
                || name.Contains("FirePro", StringComparison.OrdinalIgnoreCase)
                || name.Contains("R9 ", StringComparison.OrdinalIgnoreCase)
                || name.Contains("R7 ", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 56", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Vega 64", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Radeon VII", StringComparison.OrdinalIgnoreCase)
                || vramMb >= 2048;
        }

        return vramMb >= 2048;
    }

    private static (long VramMb, string? DriverVersion) TryQueryNvidiaSmi(long fallbackVramMb)
    {
        try
        {
            var psi = new ProcessStartInfo("nvidia-smi", "--query-gpu=memory.total,driver_version --format=csv,noheader,nounits")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc == null) return (fallbackVramMb, null);
            var output = proc.StandardOutput.ReadToEnd().Trim();
            proc.WaitForExit(1500);

            var firstLine = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(firstLine))
            {
                var parts = firstLine.Split(',', StringSplitOptions.TrimEntries);
                long vram = fallbackVramMb;
                string? drv = null;
                if (parts.Length >= 1 && long.TryParse(parts[0], out var exactMb) && exactMb > 0)
                {
                    vram = exactMb;
                }
                if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    drv = parts[1];
                }
                return (vram, drv);
            }
        }
        catch
        {
            // Ignore nvidia-smi errors.
        }
        return (fallbackVramMb, null);
    }

    private static void DetectCpu(HardwareProfile profile)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
            foreach (ManagementObject obj in searcher.Get())
            {
                var name = obj["Name"]?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(name))
                {
                    profile.CpuName = name;
                    profile.CpuVendor = ParseVendor(name);
                }
                if (int.TryParse(obj["NumberOfCores"]?.ToString(), out var phys) && phys > 0)
                    profile.CpuCoreCount = phys;
                if (int.TryParse(obj["NumberOfLogicalProcessors"]?.ToString(), out var log) && log > 0)
                    profile.CpuThreadCount = log;
                break;
            }
        }
        catch
        {
            // Ignore WMI error.
        }
    }

    private static void DetectRam(HardwareProfile profile)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
            foreach (ManagementObject obj in searcher.Get())
            {
                if (ulong.TryParse(obj["TotalPhysicalMemory"]?.ToString(), out var bytes))
                {
                    profile.TotalRamGb = Math.Round(bytes / (1024.0 * 1024.0 * 1024.0), 1);
                }
                break;
            }
        }
        catch
        {
            // Ignore WMI error.
        }
    }

    private static void DetectPowerStatus(HardwareProfile profile)
    {
        try
        {
            if (GetSystemPowerStatus(out var status))
            {
                // ACLineStatus: 0 = battery, 1 = AC, 255 = unknown (treat as AC)
                profile.IsOnAcPower = status.ACLineStatus != 0;
                // BatteryFlag bit 7 (128) = no system battery; 255 = unknown
                profile.HasBattery = (status.BatteryFlag & 128) == 0 && status.BatteryFlag != 255;
                profile.BatteryPercent = status.BatteryLifePercent <= 100
                    ? status.BatteryLifePercent
                    : (profile.HasBattery ? 0 : 100);
                return;
            }
        }
        catch
        {
            // Fall through to safe desktop AC defaults.
        }

        profile.IsOnAcPower = true;
        profile.HasBattery = false;
        profile.BatteryPercent = 100;
    }

    private static void DetectRuntimes(HardwareProfile profile)
    {
        // DirectML ships natively with Windows 10/11 DX12 + Microsoft.ML.OnnxRuntime.DirectML
        profile.HasDirectMl = File.Exists(Path.Combine(AppContext.BaseDirectory, "DirectML.dll"))
                              || File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native", "DirectML.dll"))
                              || File.Exists(Path.Combine(Environment.SystemDirectory, "DirectML.dll"))
                              || OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362);

        // OpenVINO runtime check
        profile.HasOpenVino = File.Exists(Path.Combine(AppContext.BaseDirectory, "openvino_c.dll"))
                              || File.Exists(Path.Combine(AppContext.BaseDirectory, "openvino.dll"))
                              || File.Exists(Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native", "openvino_c.dll"));

        // CUDA Toolkit check
        var cudaPath = Environment.GetEnvironmentVariable("CUDA_PATH");
        if (!string.IsNullOrWhiteSpace(cudaPath) && Directory.Exists(cudaPath))
        {
            profile.HasCuda = true;
            profile.CudaVersion = Path.GetFileName(cudaPath.TrimEnd(Path.DirectorySeparatorChar)).TrimStart('v', 'V');
        }
        else
        {
            const string cudaBase = @"C:\Program Files\NVIDIA GPU Computing Toolkit\CUDA";
            if (Directory.Exists(cudaBase))
            {
                var latest = Directory.GetDirectories(cudaBase).OrderByDescending(d => d).FirstOrDefault();
                if (latest != null)
                {
                    profile.HasCuda = true;
                    profile.CudaVersion = Path.GetFileName(latest).TrimStart('v', 'V');
                }
            }
        }

        // TensorRT runtime check (looks in app folder, backends/tensorrt, or PATH)
        string[] trtDllNames =
        {
            "nvinfer_11.dll",
            "nvinfer_10.dll",
            "nvinfer.dll",
            "onnxruntime_providers_tensorrt.dll"
        };
        profile.HasTensorRt = trtDllNames.Any(IsLibraryAvailable);
    }

    private static bool IsLibraryAvailable(string dllName)
    {
        var searchDirs = new List<string>
        {
            AppContext.BaseDirectory,
            Path.Combine(AppContext.BaseDirectory, "backends", "tensorrt"),
            Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native"),
            Environment.SystemDirectory
        };
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            searchDirs.AddRange(pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries));
        }
        return searchDirs.Any(dir =>
        {
            try { return File.Exists(Path.Combine(dir.Trim(), dllName)); }
            catch { return false; }
        });
    }

    private static void ComputeRecommendations(HardwareProfile profile)
    {
        if (profile.GpuVendor == GpuVendor.Nvidia)
        {
            profile.RecommendedTheme = PlatformTheme.NvidiaGreen;
            profile.RecommendedBackend = profile.HasTensorRt ? BackendType.TensorRt : BackendType.DirectML;
        }
        else if (profile.GpuVendor == GpuVendor.Amd)
        {
            profile.RecommendedTheme = PlatformTheme.AmdRed;
            profile.RecommendedBackend = BackendType.DirectML;
        }
        else if (profile.GpuVendor == GpuVendor.Intel)
        {
            profile.RecommendedTheme = PlatformTheme.IntelBlue;
            profile.RecommendedBackend = profile.HasOpenVino ? BackendType.OpenVino : BackendType.DirectML;
        }
        else
        {
            profile.RecommendedTheme = profile.CpuVendor switch
            {
                GpuVendor.Amd => PlatformTheme.AmdRed,
                GpuVendor.Intel => PlatformTheme.IntelBlue,
                _ => PlatformTheme.NvidiaGreen
            };
            profile.RecommendedBackend = profile.HasOpenVino ? BackendType.OpenVino : BackendType.Cpu;
        }
    }

    private static GpuVendor ParseVendor(string text)
    {
        if (text.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
            || text.Contains("GeForce", StringComparison.OrdinalIgnoreCase)
            || text.Contains("RTX", StringComparison.OrdinalIgnoreCase)
            || text.Contains("GTX", StringComparison.OrdinalIgnoreCase))
            return GpuVendor.Nvidia;

        if (text.Contains("AMD", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Radeon", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Ryzen", StringComparison.OrdinalIgnoreCase))
            return GpuVendor.Amd;

        if (text.Contains("Intel", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Iris", StringComparison.OrdinalIgnoreCase)
            || text.Contains("UHD", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Arc", StringComparison.OrdinalIgnoreCase))
            return GpuVendor.Intel;

        return GpuVendor.Unknown;
    }
}
