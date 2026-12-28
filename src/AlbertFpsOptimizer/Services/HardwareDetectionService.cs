using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Windows.Media;
using AlbertFpsOptimizer.Models;
using Microsoft.Win32;

namespace AlbertFpsOptimizer.Services;

public sealed partial class HardwareDetectionService
{
    public static readonly string[] SupportedLauncherFolders = ["Corestrap", "Bloxstrap", "Fishstrap", "Roblox"];

    public bool IsRunningAsAdministrator()
    {
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public SystemHardwareInfo DetectSystemHardware()
    {
        bool isAdmin = IsRunningAsAdministrator();
        string cpuName = DetectCpuName();
        string gpuName = DetectPrimaryGpuName();
        (double totalRamGb, double availRamGb) = DetectMemoryGb();
        (string osCaption, int osBuild) = DetectOsVersion();
        (bool hasBattery, bool isOnBattery) = DetectPowerStatus();
        (bool hagsSupported, bool hagsEnabled) = DetectHagsState(osBuild);
        (string planGuid, string planName) = GetActivePowerPlan();
        int renderTier = RenderCapability.Tier >> 16;

        return new SystemHardwareInfo
        {
            CpuName = cpuName,
            LogicalCores = Environment.ProcessorCount,
            GpuName = gpuName,
            TotalRamGb = totalRamGb,
            AvailableRamGb = availRamGb,
            OsCaption = osCaption,
            OsBuild = osBuild,
            IsAdministrator = isAdmin,
            HasBattery = hasBattery,
            IsOnBattery = isOnBattery,
            WpfRenderTier = renderTier,
            HagsSupported = hagsSupported,
            HagsEnabled = hagsEnabled,
            ActivePowerPlanGuid = planGuid,
            ActivePowerPlanName = planName
        };
    }

    public List<string> DiscoverAllRobloxExecutables()
    {
        var discovered = new List<FileInfo>();
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

        var rootsToCheck = new List<string>();
        foreach (string folder in SupportedLauncherFolders)
        {
            rootsToCheck.Add(Path.Combine(localAppData, folder, "Versions"));
        }
        rootsToCheck.Add(Path.Combine(programFilesX86, "Roblox", "Versions"));
        rootsToCheck.Add(Path.Combine(programFiles, "Roblox", "Versions"));

        foreach (string versionsDir in rootsToCheck)
        {
            if (!Directory.Exists(versionsDir)) continue;

            try
            {
                string directCandidate = Path.Combine(versionsDir, ExecutableValidatorService.AllowedExecutableName);
                if (File.Exists(directCandidate))
                {
                    discovered.Add(new FileInfo(directCandidate));
                }

                foreach (string subDir in Directory.EnumerateDirectories(versionsDir))
                {
                    string exePath = Path.Combine(subDir, ExecutableValidatorService.AllowedExecutableName);
                    if (File.Exists(exePath))
                    {
                        discovered.Add(new FileInfo(exePath));
                    }
                }
            }
            catch
            {
                // Ignora pastas sem permissão de leitura
            }
        }

        return discovered
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Select(f => f.FullName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public string GetInitialVersionsDirectory(string? currentTargetPath = null)
    {
        if (!string.IsNullOrWhiteSpace(currentTargetPath))
        {
            string? dir = Path.GetDirectoryName(currentTargetPath);
            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
            {
                return dir;
            }
        }

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach (string folder in SupportedLauncherFolders)
        {
            string versionsDir = Path.Combine(localAppData, folder, "Versions");
            if (Directory.Exists(versionsDir))
            {
                return versionsDir;
            }
        }

        return localAppData;
    }

    public static (string Guid, string Name) GetActivePowerPlan()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = "/getactivescheme",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true
            };

            using var proc = Process.Start(psi);
            if (proc == null) return (string.Empty, "Padrão");

            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(4000);

            Match guidMatch = GuidRegex().Match(output);
            if (!guidMatch.Success) return (string.Empty, "Padrão");

            string guid = guidMatch.Value.ToLowerInvariant();
            string name = "Plano Atual";
            int openParen = output.LastIndexOf('(');
            int closeParen = output.LastIndexOf(')');
            if (openParen >= 0 && closeParen > openParen + 1)
            {
                name = output.Substring(openParen + 1, closeParen - openParen - 1).Trim();
            }

            return (guid, name);
        }
        catch
        {
            return (string.Empty, "Padrão");
        }
    }

    public static (double TotalGb, double AvailableGb) DetectMemoryGb()
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem))
        {
            double total = Math.Round(mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0), 1);
            double avail = Math.Round(mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0), 1);
            return (total, avail);
        }

        return (0, 0);
    }

    private static string DetectCpuName()
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            string? name = key?.GetValue("ProcessorNameString")?.ToString()?.Trim();
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        catch { }

        return $"CPU ({Environment.ProcessorCount} threads)";
    }

    private static string DetectPrimaryGpuName()
    {
        var adapters = new List<string>();
        try
        {
            using RegistryKey? videoClass = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (videoClass != null)
            {
                foreach (string subName in videoClass.GetSubKeyNames())
                {
                    if (subName.Length != 4 || !char.IsDigit(subName[0])) continue;
                    using RegistryKey? sub = videoClass.OpenSubKey(subName);
                    string? desc = sub?.GetValue("DriverDesc")?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(desc) &&
                        !desc.Contains("Basic Render", StringComparison.OrdinalIgnoreCase) &&
                        !desc.Contains("Remote", StringComparison.OrdinalIgnoreCase) &&
                        !desc.Contains("Virtual", StringComparison.OrdinalIgnoreCase))
                    {
                        adapters.Add(desc);
                    }
                }
            }
        }
        catch { }

        // Prioriza GPU dedicada NVIDIA / AMD / Arc caso haja vídeo integrado + dedicado
        string? discrete = adapters.FirstOrDefault(a =>
            a.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
            a.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ||
            a.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
            a.Contains("GTX", StringComparison.OrdinalIgnoreCase) ||
            a.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
            a.Contains("Arc ", StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(discrete)) return discrete;
        if (adapters.Count > 0) return adapters[0];

        return "GPU Compatível DirectX";
    }

    private static (string OsCaption, int BuildNumber) DetectOsVersion()
    {
        int build = Environment.OSVersion.Version.Build;
        string displayVer = string.Empty;

        try
        {
            using RegistryKey? ntKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (ntKey != null)
            {
                if (int.TryParse(ntKey.GetValue("CurrentBuildNumber")?.ToString(), out int parsedBuild))
                {
                    build = parsedBuild;
                }
                displayVer = ntKey.GetValue("DisplayVersion")?.ToString() ?? string.Empty;
            }
        }
        catch { }

        string winLabel = build >= 22000 ? "Windows 11" : "Windows 10";
        string full = string.IsNullOrWhiteSpace(displayVer)
            ? $"{winLabel} (Build {build})"
            : $"{winLabel} {displayVer} (Build {build})";

        return (full, build);
    }

    private static (bool HasBattery, bool IsOnBattery) DetectPowerStatus()
    {
        if (GetSystemPowerStatus(out SYSTEM_POWER_STATUS status))
        {
            // BatteryFlag 128 = No system battery; 255 = Unknown
            bool hasBattery = status.BatteryFlag != 128 && status.BatteryFlag != 255;
            bool onBattery = hasBattery && status.ACLineStatus == 0;
            return (hasBattery, onBattery);
        }

        return (false, false);
    }

    public static (bool Supported, bool Enabled) DetectHagsState(int osBuild)
    {
        if (osBuild < 19041) return (false, false);

        try
        {
            using RegistryKey? gfxKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
            if (gfxKey == null) return (false, false);

            object? rawCap = gfxKey.GetValue("HwSchMode");
            if (rawCap != null && int.TryParse(rawCap.ToString(), out int mode))
            {
                // No Windows 10/11, HwSchMode presente indica suporte do driver WDDM 2.7+; 2 = Ativado, 1 = Desativado
                return (true, mode == 2);
            }

            // Verifica se algum adaptador expõe suporte WDDM >= 2.7 (DriverVersion/FeatureScore) ou HwSch
            return (osBuild >= 19041, false);
        }
        catch
        {
            return (false, false);
        }
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-([0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}")]
    private static partial Regex GuidRegex();

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);
}
