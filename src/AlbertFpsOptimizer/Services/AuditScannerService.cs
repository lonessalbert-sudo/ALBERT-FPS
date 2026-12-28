using AlbertFpsOptimizer.Models;
using Microsoft.Win32;

namespace AlbertFpsOptimizer.Services;

public sealed class AuditScannerService
{
    private readonly CacheCleanerService _cacheCleaner;

    public AuditScannerService(CacheCleanerService cacheCleaner)
    {
        _cacheCleaner = cacheCleaner;
    }

    public List<AuditItem> RunSystemAudit(RobloxTargetInfo? target, SystemHardwareInfo hwInfo)
    {
        var results = new List<AuditItem>();
        string exePath = target?.ExecutablePath ?? string.Empty;
        bool hasTarget = !string.IsNullOrWhiteSpace(exePath);

        // 1. GPU Alto Desempenho
        bool gpuOpt = hasTarget && CheckRegistryStringContains(
            RegistryHive.CurrentUser,
            GraphicsOptimizerService.DirectXGpuSubKey,
            exePath,
            "GpuPreference=2");

        results.Add(new AuditItem
        {
            Id = "gpu_high_perf",
            Category = "Gráficos DirectX",
            Title = "Preferência de GPU em Alto Desempenho",
            ImpactBadge = "+FPS / GPU Dedicada",
            IsOptimized = gpuOpt,
            DetailText = hasTarget
                ? (gpuOpt ? "DirectX vinculado a GpuPreference=2; no executável atual" : "Windows ainda pode alocar GPU em modo economia")
                : "Selecione o RobloxPlayerBeta.exe para auditar"
        });

        // 2. Fullscreen Optimizations (FSO) & HighDPI
        bool fsoOpt = hasTarget &&
            CheckRegistryStringContains(RegistryHive.CurrentUser, GraphicsOptimizerService.AppCompatLayersSubKey, exePath, "DISABLEDXMAXIMIZEDWINDOWEDMODE") &&
            CheckRegistryStringContains(RegistryHive.CurrentUser, GraphicsOptimizerService.AppCompatLayersSubKey, exePath, "HIGHDPIAWARE");

        results.Add(new AuditItem
        {
            Id = "fso_dpi",
            Category = "Input Lag / DWM",
            Title = "FSO Desativado + High DPI Aware",
            ImpactBadge = "-Input Lag",
            IsOptimized = fsoOpt,
            DetailText = hasTarget
                ? (fsoOpt ? "Bypass de composição extra DWM ativo no alvo" : "Otimizações de Tela Cheia padrão ativas (maior latência)")
                : "Selecione o RobloxPlayerBeta.exe para auditar"
        });

        // 3. Game Mode + GameDVR OFF
        bool gameModeOn = CheckRegistryDword(RegistryHive.CurrentUser, GraphicsOptimizerService.GameBarSubKey, "AutoGameModeEnabled", 1);
        bool gameDvrOff = CheckRegistryDword(RegistryHive.CurrentUser, GraphicsOptimizerService.GameConfigStoreSubKey, "GameDVR_Enabled", 0);
        bool appCaptureOff = CheckRegistryDword(RegistryHive.CurrentUser, GraphicsOptimizerService.GameDvrUserSubKey, "AppCaptureEnabled", 0);
        bool dvrFullOpt = gameModeOn && gameDvrOff && appCaptureOff;

        results.Add(new AuditItem
        {
            Id = "gamemode_dvr",
            Category = "Sistema / VRAM",
            Title = "Game Mode Ativo & Xbox GameDVR Desativado",
            ImpactBadge = "-Micro-Stutter",
            IsOptimized = dvrFullOpt,
            DetailText = dvrFullOpt
                ? "Modo de Jogo ativo e captura de fundo GameDVR/AppCapture desligada"
                : "Captura de vídeo em segundo plano ou Game Mode pendente"
        });

        // 4. Prioridade de CPU & I/O Segura (Nível 3 = Alta)
        bool cpuOpt = CheckRegistryDword(RegistryHive.LocalMachine, SystemOptimizerService.RobloxPerfOptionsSubKey, "CpuPriorityClass", 3);
        bool ioOpt = CheckRegistryDword(RegistryHive.LocalMachine, SystemOptimizerService.RobloxPerfOptionsSubKey, "IoPriority", 3);

        results.Add(new AuditItem
        {
            Id = "cpu_io_priority",
            Category = "Agendador CPU/Disco",
            Title = "Prioridade Alta Segura (CPU & I/O = 3)",
            ImpactBadge = "1% Low FPS",
            IsOptimized = cpuOpt && ioOpt,
            DetailText = (cpuOpt && ioOpt)
                ? "CpuPriorityClass=3 e IoPriority=3 configurados (nunca Realtime)"
                : "Prioridade padrão Normal do Windows"
        });

        // 5. MMCSS Multimedia Gaming Profile
        bool mmcssGpu = CheckRegistryDword(RegistryHive.LocalMachine, SystemOptimizerService.MmcssGamesSubKey, "GPU Priority", 8);
        bool mmcssPrio = CheckRegistryDword(RegistryHive.LocalMachine, SystemOptimizerService.MmcssGamesSubKey, "Priority", 6);
        bool mmcssCat = CheckRegistryStringContains(RegistryHive.LocalMachine, SystemOptimizerService.MmcssGamesSubKey, "Scheduling Category", "High");

        results.Add(new AuditItem
        {
            Id = "mmcss_games",
            Category = "Frame-Time",
            Title = "Agendador Multimídia MMCSS (Tasks\\Games)",
            ImpactBadge = "Estabilidade",
            IsOptimized = mmcssGpu && mmcssPrio && mmcssCat,
            DetailText = (mmcssGpu && mmcssPrio && mmcssCat)
                ? "GPU Priority=8, Priority=6, Categoria High ativos"
                : "Agendador multimídia no perfil padrão"
        });

        // 6. Rede e Latência
        bool netThrottleOff = CheckRegistryDword(
            RegistryHive.LocalMachine,
            NetworkOptimizerService.MultimediaSystemProfileSubKey,
            "NetworkThrottlingIndex",
            unchecked((int)0xFFFFFFFF));
        bool sysRespOpt = CheckRegistryDword(
            RegistryHive.LocalMachine,
            NetworkOptimizerService.MultimediaSystemProfileSubKey,
            "SystemResponsiveness",
            10);

        results.Add(new AuditItem
        {
            Id = "network_latency",
            Category = "Rede / Ping",
            Title = "Sem Network Throttling & Responsividade 10%",
            ImpactBadge = "-Jitter Rede",
            IsOptimized = netThrottleOff && sysRespOpt,
            DetailText = (netThrottleOff && sysRespOpt)
                ? "Throttling multimídia desativado (0xFFFFFFFF) e reserva segura em 10%"
                : "Throttling padrão de pacotes multimídia ativo"
        });

        // 7. Plano de Energia
        (string activeGuid, string activeName) = HardwareDetectionService.GetActivePowerPlan();
        bool highPower = string.Equals(activeGuid, SystemOptimizerService.HighPerformancePlanGuid, StringComparison.OrdinalIgnoreCase) ||
                         activeName.Contains("Alto", StringComparison.OrdinalIgnoreCase) ||
                         activeName.Contains("High", StringComparison.OrdinalIgnoreCase) ||
                         activeName.Contains("Ultimate", StringComparison.OrdinalIgnoreCase) ||
                         activeName.Contains("Máximo", StringComparison.OrdinalIgnoreCase);

        results.Add(new AuditItem
        {
            Id = "power_plan",
            Category = "Energia",
            Title = "Plano de Energia de Alto Desempenho",
            ImpactBadge = "Clock Estável",
            IsOptimized = highPower,
            DetailText = string.IsNullOrWhiteSpace(activeName) ? "Plano padrão" : $"Ativo: {activeName}"
        });

        // 8. HAGS (Informativo + Opcional)
        (bool hagsSupported, bool hagsEnabled) = HardwareDetectionService.DetectHagsState(hwInfo.OsBuild);
        results.Add(new AuditItem
        {
            Id = "hags_status",
            Category = "Driver GPU",
            Title = "Agendamento de GPU Acelerado por Hardware (HAGS)",
            ImpactBadge = "Informativo",
            IsInformational = true,
            IsOptimized = hagsEnabled,
            DetailText = !hagsSupported
                ? "Não suportado por esta combinação de GPU/SO"
                : (hagsEnabled ? "Ativado no Windows (HwSchMode=2)" : "Suportado pela GPU, atualmente Desativado (opcional)")
        });

        // 9. Cache Temporário Acumulado
        double cacheMb = _cacheCleaner.EstimateCleanableMegabytes();
        results.Add(new AuditItem
        {
            Id = "safe_cache",
            Category = "Armazenamento",
            Title = "Caches Temporários & Shaders Antigos",
            ImpactBadge = $"{cacheMb:F1} MB",
            IsOptimized = cacheMb < 25.0,
            DetailText = cacheMb < 25.0
                ? $"Enxuto ({cacheMb:F1} MB em arquivos temporários)"
                : $"{cacheMb:F1} MB acumulados prontos para limpeza segura"
        });

        return results;
    }

    private static bool CheckRegistryStringContains(RegistryHive hive, string subKeyPath, string valueName, string expectedSubstring)
    {
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey? key = baseKey.OpenSubKey(subKeyPath, writable: false);
            string? val = key?.GetValue(valueName)?.ToString();
            return !string.IsNullOrWhiteSpace(val) && val.Contains(expectedSubstring, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool CheckRegistryDword(RegistryHive hive, string subKeyPath, string valueName, int expectedValue)
    {
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey? key = baseKey.OpenSubKey(subKeyPath, writable: false);
            object? raw = key?.GetValue(valueName);
            if (raw == null) return false;
            return Convert.ToInt32(raw) == expectedValue;
        }
        catch
        {
            return false;
        }
    }
}
