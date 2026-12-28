using AlbertFpsOptimizer.Models;
using Microsoft.Win32;

namespace AlbertFpsOptimizer.Services;

public sealed class GraphicsOptimizerService
{
    public const string DirectXGpuSubKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
    public const string AppCompatLayersSubKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
    public const string GameBarSubKey = @"Software\Microsoft\GameBar";
    public const string GameConfigStoreSubKey = @"System\GameConfigStore";
    public const string GameDvrUserSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR";
    public const string GameDvrPolicySubKey = @"SOFTWARE\Policies\Microsoft\Windows\GameDVR";
    public const string GraphicsDriversSubKey = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";

    public void ApplyHighPerformanceGpuPreference(
        string targetExePath,
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        backup.CaptureRegistryValueBeforeModify(
            RegistryHive.CurrentUser,
            DirectXGpuSubKey,
            targetExePath,
            "directx_gpu_preferences",
            log);

        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        using RegistryKey key = baseKey.CreateSubKey(DirectXGpuSubKey, writable: true);
        key.SetValue(targetExePath, "GpuPreference=2;", RegistryValueKind.String);

        log(LogLevel.Success, "Preferência DirectX configurada para GPU de Alto Desempenho (GpuPreference=2;) no executável alvo.");
    }

    public void ApplyFullscreenAndHighDpiOptimizations(
        string targetExePath,
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        backup.CaptureRegistryValueBeforeModify(
            RegistryHive.CurrentUser,
            AppCompatLayersSubKey,
            targetExePath,
            "appcompat_layers",
            log);

        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        using RegistryKey key = baseKey.CreateSubKey(AppCompatLayersSubKey, writable: true);
        key.SetValue(targetExePath, "~ DISABLEDXMAXIMIZEDWINDOWEDMODE HIGHDPIAWARE", RegistryValueKind.String);

        log(LogLevel.Success, "Otimizações de Tela Cheia (FSO) desativadas + HIGHDPIAWARE ativado (menor latência do compositor DWM).");
    }

    public void ApplyGameModeAndDisableGameDvr(
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        // 1. Modo de Jogo do Windows Ativo
        backup.CaptureRegistryValueBeforeModify(RegistryHive.CurrentUser, GameBarSubKey, "AllowAutoGameMode", "gamebar_user", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.CurrentUser, GameBarSubKey, "AutoGameModeEnabled", "gamebar_user", log);

        using (RegistryKey hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (RegistryKey gameBar = hkcu.CreateSubKey(GameBarSubKey, writable: true))
        {
            gameBar.SetValue("AllowAutoGameMode", 1, RegistryValueKind.DWord);
            gameBar.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
        }

        // 2. Desativar captura em segundo plano do Xbox GameDVR e AppCapture
        backup.CaptureRegistryValueBeforeModify(RegistryHive.CurrentUser, GameConfigStoreSubKey, "GameDVR_Enabled", "gameconfigstore", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.CurrentUser, GameConfigStoreSubKey, "GameDVR_FSEBehaviorMode", "gameconfigstore", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.CurrentUser, GameConfigStoreSubKey, "GameDVR_HonorUserFSEBehaviorMode", "gameconfigstore", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.CurrentUser, GameConfigStoreSubKey, "GameDVR_DXGIHonorFSEWindowsCompatible", "gameconfigstore", log);

        using (RegistryKey hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (RegistryKey store = hkcu.CreateSubKey(GameConfigStoreSubKey, writable: true))
        {
            store.SetValue("GameDVR_Enabled", 0, RegistryValueKind.DWord);
            store.SetValue("GameDVR_FSEBehaviorMode", 2, RegistryValueKind.DWord);
            store.SetValue("GameDVR_HonorUserFSEBehaviorMode", 1, RegistryValueKind.DWord);
            store.SetValue("GameDVR_DXGIHonorFSEWindowsCompatible", 1, RegistryValueKind.DWord);
        }

        backup.CaptureRegistryValueBeforeModify(RegistryHive.CurrentUser, GameDvrUserSubKey, "AppCaptureEnabled", "gamedvr_user", log);
        using (RegistryKey hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (RegistryKey dvrUser = hkcu.CreateSubKey(GameDvrUserSubKey, writable: true))
        {
            dvrUser.SetValue("AppCaptureEnabled", 0, RegistryValueKind.DWord);
        }

        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, GameDvrPolicySubKey, "AllowGameDVR", "gamedvr_policy", log);
        using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
        using (RegistryKey dvrPolicy = hklm.CreateSubKey(GameDvrPolicySubKey, writable: true))
        {
            dvrPolicy.SetValue("AllowGameDVR", 0, RegistryValueKind.DWord);
        }

        log(LogLevel.Success, "Windows Game Mode ativado e gravação em segundo plano Xbox GameDVR/AppCapture desativada.");
    }

    public void ConfigureHags(
        bool enable,
        SystemHardwareInfo hwInfo,
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        if (!hwInfo.HagsSupported)
        {
            log(LogLevel.Warning, "HAGS (Agendamento de GPU Acelerado por Hardware) não é suportado por esta versão de driver/SO.");
            return;
        }

        backup.CaptureRegistryValueBeforeModify(
            RegistryHive.LocalMachine,
            GraphicsDriversSubKey,
            "HwSchMode",
            "graphicsdrivers_hags",
            log);

        using RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey gfx = hklm.CreateSubKey(GraphicsDriversSubKey, writable: true);
        gfx.SetValue("HwSchMode", enable ? 2 : 1, RegistryValueKind.DWord);

        log(LogLevel.Success, enable
            ? "HAGS (Hardware-Accelerated GPU Scheduling) ativado com segurança (requer reinicialização do Windows)."
            : "HAGS revertido para desativado (requer reinicialização do Windows).");
    }
}
