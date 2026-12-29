using AlbertFpsOptimizer.Cli;
using AlbertFpsOptimizer.Services;

namespace AlbertFpsOptimizer;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        GitHubUpdateService.CleanupPreviousUpdateBackups();

        if (args.Any(a => a.Equals("--version", StringComparison.OrdinalIgnoreCase) ||
                          a.Equals("-v", StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine($"ALBERT FPS Optimizer v{GitHubUpdateService.GetLocalVersionString()} (Windows x64 Native CLI)");
            return 0;
        }

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = false;
            ConsoleHostInterop.ResetAndCleanupConsole();
        };

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            ConsoleHostInterop.ResetAndCleanupConsole();
        };

        try
        {
            var shell = new GitBashCliShell();
            return await shell.RunAsync();
        }
        catch (Exception ex)
        {
            ConsoleHostInterop.ResetAndCleanupConsole();
            Console.Error.WriteLine($"[ERRO] {ex.Message}");
            return 1;
        }
        finally
        {
            ConsoleHostInterop.ResetAndCleanupConsole();
        }
    }
}
