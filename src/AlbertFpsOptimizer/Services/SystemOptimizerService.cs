using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using AlbertFpsOptimizer.Models;
using Microsoft.Win32;

namespace AlbertFpsOptimizer.Services;

public sealed partial class SystemOptimizerService
{
    public const string RobloxPerfOptionsSubKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\RobloxPlayerBeta.exe\PerfOptions";
    public const string MmcssGamesSubKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";
    public const string HighPerformancePlanGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    public void ApplySafeHighCpuAndIoPriority(
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        // REGRA DE SEGURANÇA: CpuPriorityClass = 3 (Alta), NUNCA 4 (Realtime, que trava input/áudio)
        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, RobloxPerfOptionsSubKey, "CpuPriorityClass", "ifeo_roblox_perfoptions", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, RobloxPerfOptionsSubKey, "IoPriority", "ifeo_roblox_perfoptions", log);

        using RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey perfKey = hklm.CreateSubKey(RobloxPerfOptionsSubKey, writable: true);
        perfKey.SetValue("CpuPriorityClass", 3, RegistryValueKind.DWord);
        perfKey.SetValue("IoPriority", 3, RegistryValueKind.DWord);

        log(LogLevel.Success, "Agendador configurado: Prioridade de CPU e I/O definidas como ALTA (nível 3 seguro, sem risco de travar periféricos).");
    }

    public void ApplyMmcssGamingScheduler(
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, MmcssGamesSubKey, "GPU Priority", "mmcss_tasks_games", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, MmcssGamesSubKey, "Priority", "mmcss_tasks_games", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, MmcssGamesSubKey, "Scheduling Category", "mmcss_tasks_games", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, MmcssGamesSubKey, "SFIO Priority", "mmcss_tasks_games", log);

        using RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey gamesKey = hklm.CreateSubKey(MmcssGamesSubKey, writable: true);
        gamesKey.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
        gamesKey.SetValue("Priority", 6, RegistryValueKind.DWord);
        gamesKey.SetValue("Scheduling Category", "High", RegistryValueKind.String);
        gamesKey.SetValue("SFIO Priority", "High", RegistryValueKind.String);

        log(LogLevel.Success, "Perfil multimídia MMCSS (Tasks\\Games) priorizado para estabilidade de frame-time (GPU Priority=8, Priority=6, High).");
    }

    public void ActivateHighPerformancePowerPlan(
        SystemHardwareInfo hwInfo,
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        (string currentGuid, string currentName) = HardwareDetectionService.GetActivePowerPlan();
        if (!string.IsNullOrWhiteSpace(currentGuid))
        {
            backup.CaptureOriginalPowerPlanOnce(currentGuid, currentName, log);
        }

        if (hwInfo.HasBattery && hwInfo.IsOnBattery)
        {
            log(LogLevel.Warning, "Notebook na bateria detectado: o plano Alto Desempenho evita quedas de clock, mas consome mais energia. Conecte o carregador durante sessões longas.");
        }

        if (string.Equals(currentGuid, HighPerformancePlanGuid, StringComparison.OrdinalIgnoreCase))
        {
            log(LogLevel.Success, "Plano de Energia 'Alto Desempenho' já está ativo.");
            return;
        }

        if (RunPowerCfg($"/setactive {HighPerformancePlanGuid}", out _))
        {
            log(LogLevel.Success, "Plano de Energia alterado para Alto Desempenho (GUID original preservado para restauração exata).");
            return;
        }

        // Em PCs com Modern Standby, tenta habilitar o esquema padrão de Alto Desempenho da Microsoft
        if (RunPowerCfg($"-duplicatescheme {HighPerformancePlanGuid}", out string dupOutput))
        {
            Match match = GuidRegex().Match(dupOutput);
            string targetGuid = match.Success ? match.Value : HighPerformancePlanGuid;
            if (RunPowerCfg($"/setactive {targetGuid}", out _))
            {
                log(LogLevel.Success, "Plano de Energia Alto Desempenho habilitado e ativado com segurança.");
                return;
            }
        }

        log(LogLevel.Info, $"Este dispositivo utiliza gerenciamento de energia Modern Standby bloqueado pelo fabricante (mantido plano '{currentName}').");
    }

    public void PurgeStandbyMemorySafely(Action<LogLevel, string> log)
    {
        (_, double beforeAvailGb) = HardwareDetectionService.DetectMemoryGb();

        try
        {
            if (!EnableCurrentProcessPrivilege("SeProfileSingleProcessPrivilege"))
            {
                log(LogLevel.Warning, "Privilégio de limpeza de lista Standby não concedido pelo token atual. Nenhum processo do sistema foi afetado.");
                return;
            }

            // SystemMemoryListInformation = 80, MemoryPurgeStandbyList = 4
            int command = 4;
            int ntStatus = NtSetSystemInformation(80, ref command, sizeof(int));
            if (ntStatus == 0)
            {
                (_, double afterAvailGb) = HardwareDetectionService.DetectMemoryGb();
                double deltaMb = Math.Max(0, (afterAvailGb - beforeAvailGb) * 1024.0);
                log(LogLevel.Success, deltaMb >= 16
                    ? $"Memória em espera (Standby List) liberada com segurança: +{deltaMb:F0} MB livres (Disponível agora: {afterAvailGb:F1} GB)."
                    : $"Lista de memória em espera otimizada com segurança (Disponível agora: {afterAvailGb:F1} GB).");
            }
            else
            {
                log(LogLevel.Info, $"Memória do sistema já estava enxuta ou gerenciada pelo kernel (status 0x{ntStatus:X8}).");
            }
        }
        catch (Exception ex)
        {
            log(LogLevel.Warning, $"Limpeza de memória Standby ignorada com segurança: {ex.Message}");
        }
    }

    private static bool RunPowerCfg(string arguments, out string stdOut)
    {
        stdOut = string.Empty;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi);
            if (proc == null) return false;
            stdOut = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(5000);
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool EnableCurrentProcessPrivilege(string privilegeName)
    {
        const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        const uint TOKEN_QUERY = 0x0008;
        const uint SE_PRIVILEGE_ENABLED = 0x00000002;

        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out IntPtr tokenHandle))
        {
            return false;
        }

        try
        {
            if (!LookupPrivilegeValue(null, privilegeName, out LUID luid))
            {
                return false;
            }

            var tp = new TOKEN_PRIVILEGES
            {
                PrivilegeCount = 1,
                Luid = luid,
                Attributes = SE_PRIVILEGE_ENABLED
            };

            bool ok = AdjustTokenPrivileges(tokenHandle, disableAllPrivileges: false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            int lastErr = Marshal.GetLastWin32Error();
            return ok && lastErr == 0;
        }
        finally
        {
            CloseHandle(tokenHandle);
        }
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-([0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}")]
    private static partial Regex GuidRegex();

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public LUID Luid;
        public uint Attributes;
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out LUID lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AdjustTokenPrivileges(
        IntPtr tokenHandle,
        [MarshalAs(UnmanagedType.Bool)] bool disableAllPrivileges,
        ref TOKEN_PRIVILEGES newState,
        uint bufferLength,
        IntPtr previousState,
        IntPtr returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("ntdll.dll")]
    private static extern int NtSetSystemInformation(int systemInformationClass, ref int systemInformation, int systemInformationLength);
}
