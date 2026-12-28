using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using AlbertFpsOptimizer.Models;
using AlbertFpsOptimizer.Services;

namespace AlbertFpsOptimizer.Views;

public partial class SplashWindow : Window
{
    private const double TotalTrackWidth = 560.0;

    public SplashWindow()
    {
        InitializeComponent();
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        ContentRendered += OnContentRendered;
    }

    private async void OnContentRendered(object? sender, EventArgs e)
    {
        var hwService = new HardwareDetectionService();
        var validator = new ExecutableValidatorService();
        var cacheCleaner = new CacheCleanerService();
        var backupService = new BackupManagerService();
        var auditScanner = new AuditScannerService(cacheCleaner);

        // Etapa 1: Privilégios UAC & Hardware
        UpdateProgress(22, "Verificando privilégios de Administrador e aceleração DirectX 3D...");
        await Task.Delay(180);
        SystemHardwareInfo hwInfo = await Task.Run(() => hwService.DetectSystemHardware());

        // Etapa 2: Busca automática do Roblox / Corestrap / Bloxstrap / Fishstrap
        UpdateProgress(52, "Localizando instalações do Roblox, Corestrap, Bloxstrap e Fishstrap...");
        await Task.Delay(180);
        List<string> discoveredPaths = await Task.Run(() => hwService.DiscoverAllRobloxExecutables());

        // Etapa 3: Validação Authenticode & Metadados
        UpdateProgress(78, "Validando assinatura digital Authenticode (WinVerifyTrust)...");
        RobloxTargetInfo? initialTarget = null;
        if (discoveredPaths.Count > 0)
        {
            initialTarget = await Task.Run(() => validator.InspectAndValidate(discoveredPaths[0]));
        }
        await Task.Delay(180);

        // Etapa 4: Auditoria do Sistema & Backup
        UpdateProgress(95, "Lendo estado atual do Registro, Planos de Energia e Backup...");
        _ = backupService.GetCurrentSnapshot();
        List<AuditItem> initialAudit = await Task.Run(() => auditScanner.RunSystemAudit(initialTarget, hwInfo));

        UpdateProgress(100, "Tudo pronto! Iniciando Dashboard ALBERT FPS...");
        await Task.Delay(260);

        var mainWindow = new MainWindow(
            hwService,
            validator,
            cacheCleaner,
            backupService,
            auditScanner,
            hwInfo,
            discoveredPaths,
            initialTarget,
            initialAudit);

        Application.Current.MainWindow = mainWindow;
        Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;
        mainWindow.Show();
        Close();
    }

    private void UpdateProgress(int percent, string message)
    {
        StatusTextBlock.Text = message;
        PercentTextBlock.Text = $"{percent}%";

        double targetWidth = Math.Clamp(percent / 100.0, 0.0, 1.0) * TotalTrackWidth;
        var anim = new DoubleAnimation
        {
            To = targetWidth,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        ProgressFillBorder.BeginAnimation(WidthProperty, anim);
    }
}
