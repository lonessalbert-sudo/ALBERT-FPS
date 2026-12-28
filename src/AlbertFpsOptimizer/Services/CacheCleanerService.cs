using System.Diagnostics;
using System.IO;
using AlbertFpsOptimizer.Models;

namespace AlbertFpsOptimizer.Services;

public sealed class CacheCleanerService
{
    private static readonly string[] TargetProcessNames =
    [
        "RobloxPlayerBeta",
        "RobloxPlayerLauncher",
        "Corestrap",
        "Bloxstrap",
        "Fishstrap"
    ];

    // Lista explícita de diretórios/arquivos que JAMAIS podem ser tocados
    private static readonly string[] ProtectedTokens =
    [
        "\\Versions",
        "\\LocalStorage",
        "Settings.json",
        "\\Mods",
        "GlobalBasicSettings",
        "AnalysticsSettings",
        "RobloxCookies"
    ];

    public record CacheTargetDirectory(string Label, string FullPath);

    public List<CacheTargetDirectory> GetSafeCacheDirectories()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string tempDir = Path.GetTempPath();

        return
        [
            new("%TEMP%\\Roblox", Path.Combine(tempDir, "Roblox")),
            new("Roblox\\logs", Path.Combine(localAppData, "Roblox", "logs")),
            new("Roblox\\http (Cache Temporário)", Path.Combine(localAppData, "Roblox", "http")),
            new("Roblox\\Downloads", Path.Combine(localAppData, "Roblox", "Downloads")),
            new("Corestrap\\Logs", Path.Combine(localAppData, "Corestrap", "Logs")),
            new("Corestrap\\Downloads", Path.Combine(localAppData, "Corestrap", "Downloads")),
            new("Bloxstrap\\Logs", Path.Combine(localAppData, "Bloxstrap", "Logs")),
            new("Bloxstrap\\Downloads", Path.Combine(localAppData, "Bloxstrap", "Downloads")),
            new("Fishstrap\\Logs", Path.Combine(localAppData, "Fishstrap", "Logs")),
            new("Fishstrap\\Downloads", Path.Combine(localAppData, "Fishstrap", "Downloads")),
            new("DirectX D3DSCache", Path.Combine(localAppData, "D3DSCache")),
            new("NVIDIA DXCache", Path.Combine(localAppData, "NVIDIA", "DXCache")),
            new("NVIDIA GLCache", Path.Combine(localAppData, "NVIDIA", "GLCache")),
            new("AMD DxCache", Path.Combine(localAppData, "AMD", "DxCache")),
            new("AMD DxcCache", Path.Combine(localAppData, "AMD", "DxcCache"))
        ];
    }

    public bool IsRobloxCurrentlyRunning(out List<string> activeProcessNames)
    {
        activeProcessNames = [];
        foreach (string procName in TargetProcessNames)
        {
            Process[] procs = Process.GetProcessesByName(procName);
            if (procs.Length > 0)
            {
                activeProcessNames.Add($"{procName}.exe ({procs.Length})");
            }
            foreach (Process p in procs) p.Dispose();
        }
        return activeProcessNames.Count > 0;
    }

    public async Task CloseRunningInstancesGracefullyAsync(Action<LogLevel, string> log)
    {
        await Task.Run(async () =>
        {
            foreach (string procName in TargetProcessNames)
            {
                Process[] procs = Process.GetProcessesByName(procName);
                foreach (Process proc in procs)
                {
                    try
                    {
                        if (!proc.HasExited)
                        {
                            // Solicita fechamento gracioso da janela antes de encerrar o processo
                            if (proc.MainWindowHandle != IntPtr.Zero)
                            {
                                proc.CloseMainWindow();
                            }
                        }
                    }
                    catch { }
                }

                if (procs.Length > 0)
                {
                    await Task.Delay(1200);
                }

                foreach (Process proc in procs)
                {
                    try
                    {
                        if (!proc.HasExited)
                        {
                            proc.Kill();
                            proc.WaitForExit(2000);
                        }
                        log(LogLevel.Info, $"Instância encerrada com segurança: {procName}.exe");
                    }
                    catch { }
                    finally
                    {
                        proc.Dispose();
                    }
                }
            }
        });
    }

    public double EstimateCleanableMegabytes()
    {
        long totalBytes = 0;
        foreach (var dir in GetSafeCacheDirectories())
        {
            if (!Directory.Exists(dir.FullPath) || IsProtectedPath(dir.FullPath)) continue;

            try
            {
                foreach (string file in Directory.EnumerateFiles(dir.FullPath, "*", SearchOption.AllDirectories))
                {
                    if (IsProtectedPath(file)) continue;
                    try
                    {
                        totalBytes += new FileInfo(file).Length;
                    }
                    catch { }
                }
            }
            catch { }
        }

        return Math.Round(totalBytes / (1024.0 * 1024.0), 2);
    }

    public async Task<(double FreedMegabytes, int FilesDeleted)> CleanSafeCachesAsync(Action<LogLevel, string> log)
    {
        return await Task.Run(() =>
        {
            long freedBytes = 0;
            int filesDeleted = 0;

            foreach (var target in GetSafeCacheDirectories())
            {
                if (!Directory.Exists(target.FullPath)) continue;
                if (IsProtectedPath(target.FullPath)) continue;

                long folderBytes = 0;
                int folderFiles = 0;

                try
                {
                    foreach (string file in Directory.EnumerateFiles(target.FullPath, "*", SearchOption.AllDirectories))
                    {
                        if (IsProtectedPath(file)) continue;

                        try
                        {
                            var fi = new FileInfo(file);
                            long len = fi.Length;
                            fi.Attributes = FileAttributes.Normal;
                            fi.Delete();
                            freedBytes += len;
                            folderBytes += len;
                            filesDeleted++;
                            folderFiles++;
                        }
                        catch
                        {
                            // Silencioso: shaders ativos do driver de vídeo em uso pelo Windows/WPF são pulados sem travar
                        }
                    }

                    // Remove subpastas temporárias vazias mantendo a pasta raiz intacta
                    foreach (string subDir in Directory.EnumerateDirectories(target.FullPath, "*", SearchOption.AllDirectories)
                                 .OrderByDescending(d => d.Length))
                    {
                        if (IsProtectedPath(subDir)) continue;
                        try
                        {
                            if (!Directory.EnumerateFileSystemEntries(subDir).Any())
                            {
                                Directory.Delete(subDir, recursive: false);
                            }
                        }
                        catch { }
                    }
                }
                catch
                {
                    // Ignora pastas protegidas pelo driver
                }

                if (folderFiles > 0)
                {
                    double mb = folderBytes / (1024.0 * 1024.0);
                    log(LogLevel.Success, $"Limpo {target.Label}: {folderFiles} arquivos ({mb:F2} MB liberados).");
                }
            }

            double totalMb = Math.Round(freedBytes / (1024.0 * 1024.0), 2);
            log(LogLevel.Success, $"Limpeza concluída: {totalMb:F2} MB liberados no total (Logins, LocalStorage, Versions, Settings.json e Mods 100% preservados).");
            return (totalMb, filesDeleted);
        });
    }

    private static bool IsProtectedPath(string path)
    {
        foreach (string token in ProtectedTokens)
        {
            if (path.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
