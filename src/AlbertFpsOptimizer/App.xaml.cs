using System.Windows;
using System.Windows.Threading;
using AlbertFpsOptimizer.Services;
using AlbertFpsOptimizer.Views;

namespace AlbertFpsOptimizer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        GitHubUpdateService.CleanupPreviousUpdateBackups();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var splash = new SplashWindow();
        splash.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"Ocorreu um erro inesperado na aplicação:\n\n{e.Exception.Message}",
            "ALBERT FPS Optimizer — Aviso de Segurança",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }
}
