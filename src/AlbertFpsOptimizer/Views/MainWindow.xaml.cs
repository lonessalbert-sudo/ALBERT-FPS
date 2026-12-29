using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AlbertFpsOptimizer.Models;
using AlbertFpsOptimizer.Services;
using Microsoft.Win32;

namespace AlbertFpsOptimizer.Views;

public partial class MainWindow : Window
{
    private enum CliScreenMode
    {
        MainMenu,
        SelectTarget,
        ScanAudit,
        AdvancedMenu,
        BusyExecuting,
        AwaitingYesNo,
        DoneWait
    }

    private static readonly Brush CyanBrush = FreezeBrush(Color.FromRgb(34, 211, 238));
    private static readonly Brush PurpleBrush = FreezeBrush(Color.FromRgb(192, 132, 252));
    private static readonly Brush NeonPurpleBrush = FreezeBrush(Color.FromRgb(168, 85, 247));
    private static readonly Brush GreenBrush = FreezeBrush(Color.FromRgb(34, 197, 94));
    private static readonly Brush AmberBrush = FreezeBrush(Color.FromRgb(245, 158, 11));
    private static readonly Brush RedBrush = FreezeBrush(Color.FromRgb(248, 113, 113));
    private static readonly Brush WhiteBrush = FreezeBrush(Color.FromRgb(248, 250, 252));
    private static readonly Brush SlateBrush = FreezeBrush(Color.FromRgb(148, 163, 184));
    private static readonly Brush DimGrayBrush = FreezeBrush(Color.FromRgb(100, 116, 139));
    private static readonly Brush CursorDimBrush = FreezeBrush(Color.FromArgb(38, 192, 132, 252));

    private readonly HardwareDetectionService _hwService;
    private readonly ExecutableValidatorService _validator;
    private readonly CacheCleanerService _cacheCleaner;
    private readonly BackupManagerService _backupService;
    private readonly AuditScannerService _auditScanner;
    private readonly GraphicsOptimizerService _graphicsOptimizer = new();
    private readonly SystemOptimizerService _systemOptimizer = new();
    private readonly NetworkOptimizerService _networkOptimizer = new();
    private readonly ClientPresetService _clientPresetService = new();
    private readonly GitHubUpdateService _updateService = new();

    private SystemHardwareInfo _hwInfo;
    private List<string> _discoveredPaths;
    private RobloxTargetInfo? _currentTarget;
    private List<AuditItem> _latestAudit;

    private CliScreenMode _mode = CliScreenMode.MainMenu;
    private int _selectedMenuIndex;
    private bool _createRestorePointOnFirstRun = true;
    private bool _restartAvailableAfterUpdate;
    private string _updatedExePathForRestart = string.Empty;
    private TaskCompletionSource<bool>? _yesNoTcs;
    private readonly DispatcherTimer _cursorBlinkTimer;
    private bool _cursorVisible = true;

    public ObservableCollection<CliMenuOption> MenuOptions { get; } = [];
    public ObservableCollection<CliOutputLine> TerminalLines { get; } = [];

    public MainWindow(
        HardwareDetectionService hwService,
        ExecutableValidatorService validator,
        CacheCleanerService cacheCleaner,
        BackupManagerService backupService,
        AuditScannerService auditScanner,
        SystemHardwareInfo hwInfo,
        List<string> discoveredPaths,
        RobloxTargetInfo? initialTarget,
        List<AuditItem> initialAudit)
    {
        InitializeComponent();

        _hwService = hwService;
        _validator = validator;
        _cacheCleaner = cacheCleaner;
        _backupService = backupService;
        _auditScanner = auditScanner;
        _hwInfo = hwInfo;
        _discoveredPaths = discoveredPaths;
        _currentTarget = initialTarget;
        _latestAudit = initialAudit;

        if (_backupService.GetCurrentSnapshot()?.RestorePointCreated == true)
        {
            _createRestorePointOnFirstRun = false;
        }

        BuildCliMenuOptions();
        CliMenuItemsControl.ItemsSource = MenuOptions;
        TerminalOutputListBox.ItemsSource = TerminalLines;
        TitleBarVersionText.Text = $">_ ALBERT PRO OPTIMIZER // ROBLOX & STRAP 3D CLI v{GitHubUpdateService.GetLocalVersionString()}";

        HeaderEmblem3D.PauseStateChanged += isPaused =>
        {
            Dispatcher.InvokeAsync(() =>
            {
                Render3DCliBadge.Text = isPaused ? "[3D: PAUSADO 0%]" : "[3D: ATIVO]";
                Render3DCliBadge.Foreground = isPaused ? DimGrayBrush : PurpleBrush;
            });
        };

        _cursorBlinkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(520) };
        _cursorBlinkTimer.Tick += (_, _) =>
        {
            _cursorVisible = !_cursorVisible;
            PromptCursorRun.Foreground = _cursorVisible ? PurpleBrush : CursorDimBrush;
        };
        _cursorBlinkTimer.Start();

        RefreshHeaderTelemetry();
        SetMode(CliScreenMode.MainMenu);

        Loaded += async (_, _) =>
        {
            Focus();
            await RefreshLatencyBadgeAsync();
        };
    }

    private void BuildCliMenuOptions()
    {
        MenuOptions.Clear();
        MenuOptions.Add(new CliMenuOption { KeyCode = "1", Title = "Selecionar Arquivo do Roblox", Subtitle = "(Abrir Explorador / Trocar Cliente + Escanear Alvo)", KeyBrush = CyanBrush, SubtitleBrush = GreenBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "2", Title = "Escanear & Auditar Alvo Atual", Subtitle = "(Checar GPU, FSO, CPU, MMCSS, DVR, Rede, HAGS e Cache)", KeyBrush = CyanBrush, SubtitleBrush = SlateBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "3", Title = "Otimizacao Completa Competitiva", Subtitle = "(Recomendado: Max FPS + Baixo Input Lag + Backup Auto)", KeyBrush = CyanBrush, SubtitleBrush = GreenBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "4", Title = "Otimizacao Equilibrada Segura", Subtitle = "(Uso Diario: Cache + GPU + Sem FSO + Game Mode/DVR Off)", KeyBrush = CyanBrush, SubtitleBrush = SlateBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "5", Title = "Limpeza Segura de Cache & Shaders", Subtitle = "(Logs, HTTP, Temp, DirectX/NVIDIA/AMD - Preserva Login)", KeyBrush = CyanBrush, SubtitleBrush = SlateBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "6", Title = "Otimizacao de Rede & Latencia", Subtitle = "(Flush DNS + Sem Network Throttling + Ping Antes/Depois)", KeyBrush = CyanBrush, SubtitleBrush = SlateBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "7", Title = "Turbo Memoria RAM & Energia", Subtitle = "(Liberar RAM Standby via Kernel + Plano Alto Desempenho)", KeyBrush = CyanBrush, SubtitleBrush = SlateBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "8", Title = "Configuracoes Avancadas CLI", Subtitle = "(HAGS GPU, Ponto de Restauracao, Preset Oficial e Backup)", KeyBrush = PurpleBrush, SubtitleBrush = SlateBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "9", Title = "Reverter Tudo (Rollback 100% Fiel)", Subtitle = "(Restaurar Snapshot Exato original_state.json + Energia)", KeyBrush = AmberBrush, SubtitleBrush = AmberBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "U", Title = "Atualizar ALBERT FPS (GitHub Sync)", Subtitle = "(Buscar & Baixar Nova Versao Oficial em Tempo Real)", KeyBrush = GreenBrush, SubtitleBrush = PurpleBrush });
        MenuOptions.Add(new CliMenuOption { KeyCode = "0", Title = "Sair", Subtitle = "(Encerrar Terminal ALBERT FPS Optimizer)", KeyBrush = RedBrush, SubtitleBrush = DimGrayBrush });

        SelectMenuIndex(2); // Destaca [3] Otimizacao Completa Competitiva por padrão
    }

    private void SelectMenuIndex(int index)
    {
        if (MenuOptions.Count == 0) return;
        _selectedMenuIndex = (index % MenuOptions.Count + MenuOptions.Count) % MenuOptions.Count;
        for (int i = 0; i < MenuOptions.Count; i++)
        {
            MenuOptions[i].IsSelected = (i == _selectedMenuIndex);
        }
    }

    private void RefreshHeaderTelemetry()
    {
        AdminCliBadge.Text = _hwInfo.IsAdministrator ? "[MODO ADMIN ATIVO]" : "[SEM ADMIN]";
        AdminCliBadge.Foreground = _hwInfo.IsAdministrator ? GreenBrush : AmberBrush;

        HwCpuCliText.Text = $"CPU : {_hwInfo.CpuName}";
        HwGpuCliText.Text = $"GPU : {_hwInfo.GpuName}";
        HwRamCliText.Text = $"RAM : {_hwInfo.AvailableRamGb:F1} GB livres / {_hwInfo.TotalRamGb:F1} GB";

        int totalAct = _latestAudit.Count(a => !a.IsInformational);
        int doneAct = _latestAudit.Count(a => !a.IsInformational && a.IsOptimized);
        string bkpTag = _backupService.HasActiveBackup ? "Snapshot Ativo" : "Backup Pronto";
        AuditBackupCliText.Text = $"SO  : {doneAct}/{totalAct} Otimiz. | {bkpTag}";
        AuditBackupCliText.Foreground = doneAct == totalAct && totalAct > 0 ? GreenBrush : PurpleBrush;

        BatteryCliWarnText.Visibility = (_hwInfo.HasBattery && _hwInfo.IsOnBattery)
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (_currentTarget == null || !_currentTarget.IsValidTarget)
        {
            TargetCliPathRun.Text = "Nenhum arquivo selecionado ainda. Pressione [1] no menu abaixo.";
            TargetCliPathRun.Foreground = AmberBrush;
            TargetCliSigRun.Text = "[PENDENTE] Selecione o RobloxPlayerBeta.exe";
            TargetCliSigRun.Foreground = AmberBrush;
            TargetCliMetaRun.Text = string.Empty;
        }
        else
        {
            TargetCliPathRun.Text = $"[{_currentTarget.LauncherName}] {_currentTarget.ExecutablePath}";
            TargetCliPathRun.Foreground = WhiteBrush;

            if (_currentTarget.IsTrustedRobloxBinary)
            {
                TargetCliSigRun.Text = "[SEGURO] Assinatura Authenticode Valida (Roblox Corporation)";
                TargetCliSigRun.Foreground = GreenBrush;
            }
            else
            {
                TargetCliSigRun.Text = $"[AVISO] {_currentTarget.SignerName}";
                TargetCliSigRun.Foreground = AmberBrush;
            }

            TargetCliMetaRun.Text = $"  |  v{_currentTarget.FileVersion}  |  {_currentTarget.FileSizeMb:F1} MB";
        }
    }

    private async Task RefreshSystemStateAsync()
    {
        _hwInfo = await Task.Run(() => _hwService.DetectSystemHardware());
        if (_currentTarget is { IsValidTarget: true })
        {
            _currentTarget = await Task.Run(() => _validator.InspectAndValidate(_currentTarget.ExecutablePath));
        }
        _latestAudit = await Task.Run(() => _auditScanner.RunSystemAudit(_currentTarget, _hwInfo));
        RefreshHeaderTelemetry();
    }

    private async Task RefreshLatencyBadgeAsync()
    {
        var ping = await _networkOptimizer.MeasureRobloxLatencyAsync();
        PingCliBadge.Text = ping.IsReachable
            ? $"[PING: {ping.AverageMs:F0} ms]"
            : "[PING: OFFLINE]";
        PingCliBadge.Foreground = ping.IsReachable ? CyanBrush : AmberBrush;
    }

    private void Set3DTurboState(bool turbo)
    {
        double mult = turbo ? 2.9 : 1.0;
        HeaderEmblem3D.SpeedMultiplier = mult;
        FloorCyberGrid3D.SpeedMultiplier = mult;
    }

    private void SetMode(CliScreenMode newMode, string? headerTitle = null, string? promptInstruction = null, string? footerHint = null)
    {
        _mode = newMode;
        PromptTypedBufferRun.Text = string.Empty;

        if (newMode == CliScreenMode.MainMenu)
        {
            Set3DTurboState(false);
            CliProgressPanel.Visibility = Visibility.Collapsed;
            TerminalViewContainer.Visibility = Visibility.Collapsed;
            MenuViewContainer.Visibility = Visibility.Visible;
            AnimateMenuEntrance();

            PromptModeTagRun.Text = " [MENU]";
            PromptInstructionRun.Text = "Escolha uma opcao [0-9 / U] (ou Setas + Enter): ";
        }
        else
        {
            MenuViewContainer.Visibility = Visibility.Collapsed;
            TerminalViewContainer.Visibility = Visibility.Visible;

            if (!string.IsNullOrWhiteSpace(headerTitle))
            {
                TerminalHeaderTitle.Text = headerTitle;
            }

            BackToMenuCliButton.IsEnabled = newMode is not (CliScreenMode.BusyExecuting or CliScreenMode.AwaitingYesNo);

            PromptModeTagRun.Text = newMode switch
            {
                CliScreenMode.ScanAudit => " [SCANNER]",
                CliScreenMode.SelectTarget => " [ALVO]",
                CliScreenMode.AdvancedMenu => " [AVANCADO]",
                CliScreenMode.BusyExecuting => " [EXECUTANDO]",
                CliScreenMode.AwaitingYesNo => " [CONFIRMAR]",
                CliScreenMode.DoneWait => " [CONCLUIDO]",
                _ => " [CLI]"
            };

            if (promptInstruction != null)
            {
                PromptInstructionRun.Text = promptInstruction;
            }

            if (footerHint != null)
            {
                TerminalContextHintText.Text = footerHint;
            }
        }
    }

    private void AnimateMenuEntrance()
    {
        MenuViewContainer.Opacity = 0.0;
        MenuSlideTransform.Y = 8;

        var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140));
        var slide = new DoubleAnimation(8.0, 0.0, TimeSpan.FromMilliseconds(150))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        MenuViewContainer.BeginAnimation(OpacityProperty, fade);
        MenuSlideTransform.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    private void UpdateCliProgress(int percent, string statusText)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => UpdateCliProgress(percent, statusText));
            return;
        }

        CliProgressPanel.Visibility = Visibility.Visible;
        int clamped = Math.Clamp(percent, 0, 100);
        const int barLen = 28;
        int filled = (int)Math.Round(clamped / 100.0 * barLen);
        int empty = barLen - filled;

        CliProgressPercentRun.Text = $"[{clamped,3}% ] ";
        CliProgressPercentRun.Foreground = clamped >= 100 ? GreenBrush : CyanBrush;
        CliProgressFilledRun.Text = new string('█', filled);
        CliProgressFilledRun.Foreground = clamped >= 100 ? GreenBrush : NeonPurpleBrush;
        CliProgressEmptyRun.Text = new string('░', empty);
        CliProgressStatusRun.Text = statusText;
    }

    private void AddCliLine(string badge, Brush badgeBrush, string mainText, Brush? mainBrush = null, string trailing = "", Brush? trailingBrush = null, bool withTimestamp = false)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() => AddCliLine(badge, badgeBrush, mainText, mainBrush, trailing, trailingBrush, withTimestamp));
            return;
        }

        string prefix = withTimestamp ? $"  [{DateTime.Now:HH:mm:ss}] " : "  ";
        var line = new CliOutputLine
        {
            PrefixText = prefix,
            PrefixBrush = DimGrayBrush,
            BadgeText = string.IsNullOrEmpty(badge) ? string.Empty : $"{badge} ",
            BadgeBrush = badgeBrush,
            MainText = mainText,
            MainBrush = mainBrush ?? WhiteBrush,
            TrailingText = trailing,
            TrailingBrush = trailingBrush ?? SlateBrush
        };

        TerminalLines.Add(line);
        TerminalOutputListBox.ScrollIntoView(line);
    }

    private void AddServiceLogLine(LogLevel level, string message)
    {
        (string tag, Brush tagBrush, Brush msgBrush) = level switch
        {
            LogLevel.Success => ("[OK]   ", GreenBrush, WhiteBrush),
            LogLevel.Warning => ("[AVISO]", AmberBrush, AmberBrush),
            LogLevel.Error   => ("[ERRO] ", RedBrush, RedBrush),
            LogLevel.Section => ("[ETAPA]", PurpleBrush, CyanBrush),
            _                => ("[INFO] ", SlateBrush, SlateBrush)
        };

        AddCliLine(tag, tagBrush, message, msgBrush, withTimestamp: true);
    }

    private async Task<bool> AskCliYesNoAsync(string questionPrompt)
    {
        CliScreenMode previousMode = _mode;
        string prevInstruction = PromptInstructionRun.Text;
        string prevHint = TerminalContextHintText.Text;

        AddCliLine("[?]", CyanBrush, questionPrompt, AmberBrush);
        _yesNoTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        SetMode(
            CliScreenMode.AwaitingYesNo,
            promptInstruction: "Responda [S] para SIM ou [N] para NAO: ",
            footerHint: ">> Aguardando confirmacao: pressione [S] para Confirmar ou [N / ESC] para Cancelar");

        bool answer = await _yesNoTcs.Task;
        _yesNoTcs = null;

        AddCliLine("   >>", PurpleBrush, answer ? "Confirmado pelo usuario [SIM]" : "Cancelado pelo usuario [NAO]", answer ? GreenBrush : SlateBrush);

        _mode = previousMode;
        PromptInstructionRun.Text = prevInstruction;
        TerminalContextHintText.Text = prevHint;
        return answer;
    }

    // ==================== TECLADO & CLIQUE NO CLI ====================

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_mode == CliScreenMode.BusyExecuting)
        {
            e.Handled = true;
            return;
        }

        if (_mode == CliScreenMode.AwaitingYesNo)
        {
            if (e.Key == Key.S || e.Key == Key.Y)
            {
                PromptTypedBufferRun.Text = "S";
                _yesNoTcs?.TrySetResult(true);
                e.Handled = true;
            }
            else if (e.Key is Key.N or Key.Escape)
            {
                PromptTypedBufferRun.Text = "N";
                _yesNoTcs?.TrySetResult(false);
                e.Handled = true;
            }
            return;
        }

        if (_mode == CliScreenMode.MainMenu)
        {
            if (e.Key == Key.Up)
            {
                SelectMenuIndex(_selectedMenuIndex - 1);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Down)
            {
                SelectMenuIndex(_selectedMenuIndex + 1);
                e.Handled = true;
                return;
            }
            if (e.Key is Key.Enter or Key.Space)
            {
                ExecuteMainMenuCommand(MenuOptions[_selectedMenuIndex].KeyCode);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.U)
            {
                PromptTypedBufferRun.Text = "U";
                ExecuteMainMenuCommand("U");
                e.Handled = true;
                return;
            }

            string? digit = TryGetDigitFromKey(e.Key);
            if (digit != null)
            {
                PromptTypedBufferRun.Text = digit;
                ExecuteMainMenuCommand(digit);
                e.Handled = true;
            }
            return;
        }

        if (_mode == CliScreenMode.ScanAudit)
        {
            if (e.Key == Key.S)
            {
                e.Handled = true;
                _ = RunFullOptimizationCliAsync(competitive: true);
            }
            else if (e.Key == Key.E)
            {
                e.Handled = true;
                _ = RunFullOptimizationCliAsync(competitive: false);
            }
            else if (e.Key == Key.C)
            {
                e.Handled = true;
                CopyCurrentTerminalOutput();
            }
            else if (e.Key is Key.N or Key.Escape or Key.Enter or Key.D0 or Key.NumPad0)
            {
                e.Handled = true;
                SetMode(CliScreenMode.MainMenu);
            }
            return;
        }

        if (_mode == CliScreenMode.SelectTarget)
        {
            if (e.Key == Key.E)
            {
                e.Handled = true;
                _ = OpenExplorerPickerAndScanAsync();
                return;
            }
            if (e.Key == Key.A)
            {
                e.Handled = true;
                _ = RunAutoDetectCliAsync();
                return;
            }
            if (e.Key is Key.Escape or Key.V or Key.D0 or Key.NumPad0)
            {
                e.Handled = true;
                SetMode(CliScreenMode.MainMenu);
                return;
            }

            if (e.Key == Key.U)
            {
                PromptTypedBufferRun.Text = "U";
                ExecuteMainMenuCommand("U");
                e.Handled = true;
                return;
            }

            string? digit = TryGetDigitFromKey(e.Key);
            if (digit != null && int.TryParse(digit, out int idx) && idx >= 1 && idx <= _discoveredPaths.Count)
            {
                e.Handled = true;
                _ = SelectDiscoveredTargetByIndexAsync(idx - 1);
            }
            return;
        }

        if (_mode == CliScreenMode.AdvancedMenu)
        {
            if (e.Key is Key.Escape or Key.V or Key.D0 or Key.NumPad0 or Key.Enter)
            {
                e.Handled = true;
                SetMode(CliScreenMode.MainMenu);
                return;
            }

            if (e.Key == Key.U)
            {
                PromptTypedBufferRun.Text = "U";
                ExecuteMainMenuCommand("U");
                e.Handled = true;
                return;
            }

            string? digit = TryGetDigitFromKey(e.Key);
            if (digit != null)
            {
                e.Handled = true;
                _ = HandleAdvancedOptionKeyAsync(digit);
            }
            return;
        }

        if (_mode == CliScreenMode.DoneWait)
        {
            if (_restartAvailableAfterUpdate && e.Key == Key.R)
            {
                e.Handled = true;
                RestartApplicationAfterUpdate();
                return;
            }
            if (e.Key == Key.C)
            {
                e.Handled = true;
                CopyCurrentTerminalOutput();
            }
            else if (e.Key is Key.Enter or Key.Space or Key.Escape or Key.M or Key.D0 or Key.NumPad0)
            {
                e.Handled = true;
                SetMode(CliScreenMode.MainMenu);
            }
        }
    }

    private void OnWindowTextInput(object sender, TextCompositionEventArgs e)
    {
        // Tratado diretamente em PreviewKeyDown para resposta instantânea sem delay
    }

    private static string? TryGetDigitFromKey(Key key) => key switch
    {
        Key.D0 or Key.NumPad0 => "0",
        Key.D1 or Key.NumPad1 => "1",
        Key.D2 or Key.NumPad2 => "2",
        Key.D3 or Key.NumPad3 => "3",
        Key.D4 or Key.NumPad4 => "4",
        Key.D5 or Key.NumPad5 => "5",
        Key.D6 or Key.NumPad6 => "6",
        Key.D7 or Key.NumPad7 => "7",
        Key.D8 or Key.NumPad8 => "8",
        Key.D9 or Key.NumPad9 => "9",
        _ => null
    };

    private void OnMenuRowMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CliMenuOption opt })
        {
            int idx = MenuOptions.IndexOf(opt);
            if (idx >= 0) SelectMenuIndex(idx);
        }
    }

    private void OnMenuRowClick(object sender, MouseButtonEventArgs e)
    {
        if (_mode != CliScreenMode.MainMenu) return;
        if (sender is FrameworkElement { DataContext: CliMenuOption opt })
        {
            ExecuteMainMenuCommand(opt.KeyCode);
        }
    }

    private void ExecuteMainMenuCommand(string code)
    {
        int matchIdx = MenuOptions.ToList().FindIndex(m => m.KeyCode == code);
        if (matchIdx >= 0) SelectMenuIndex(matchIdx);

        switch (code)
        {
            case "1":
                _ = ShowSelectTargetCliAsync();
                break;
            case "2":
                _ = ShowScanAuditCliAsync();
                break;
            case "3":
                _ = RunFullOptimizationCliAsync(competitive: true);
                break;
            case "4":
                _ = RunFullOptimizationCliAsync(competitive: false);
                break;
            case "5":
                _ = RunCleanCacheOnlyCliAsync();
                break;
            case "6":
                _ = RunNetworkOptimizationCliAsync();
                break;
            case "7":
                _ = RunRamAndPowerCliAsync();
                break;
            case "8":
                ShowAdvancedCliSubmenu();
                break;
            case "9":
                _ = RunRollbackCliAsync();
                break;
            case "U":
                _ = RunGitHubUpdateCliAsync();
                break;
            case "0":
                Close();
                break;
        }
    }

    // ==================== [1] SELECIONAR EXECUTÁVEL DO ROBLOX ====================

    private async Task ShowSelectTargetCliAsync()
    {
        TerminalLines.Clear();
        SetMode(
            CliScreenMode.SelectTarget,
            headerTitle: "SELECIONAR EXECUTAVEL DO ROBLOX (VALIDADOR AUTHENTICODE)",
            promptInstruction: "Escolha [1..N] cliente detectado, [E] Explorer ou [ESC] Menu: ",
            footerHint: ">> [E] Abrir Windows Explorer  |  [A] Re-detectar Automaticamente  |  [ESC] Voltar ao Menu");

        AddCliLine("[*]", CyanBrush, "Clientes Roblox / Straps detectados automaticamente em %LOCALAPPDATA%:", WhiteBrush);
        AddCliLine("", PurpleBrush, "--------------------------------------------------------------------------------------------------------", NeonPurpleBrush);

        _discoveredPaths = await Task.Run(() => _hwService.DiscoverAllRobloxExecutables());

        if (_discoveredPaths.Count == 0)
        {
            AddCliLine("[!]", AmberBrush, "Nenhuma instalacao padrao detectada automaticamente.", AmberBrush);
            AddCliLine("[E]", CyanBrush, "Abrindo janela do Windows Explorer para selecionar RobloxPlayerBeta.exe...", SlateBrush);
            await Task.Delay(180);
            await OpenExplorerPickerAndScanAsync();
            return;
        }

        for (int i = 0; i < _discoveredPaths.Count && i < 9; i++)
        {
            RobloxTargetInfo info = await Task.Run(() => _validator.InspectAndValidate(_discoveredPaths[i]));
            bool isCurrent = string.Equals(_currentTarget?.ExecutablePath, info.ExecutablePath, StringComparison.OrdinalIgnoreCase);
            string activeMark = isCurrent ? "  <-- [ALVO ATUAL]" : string.Empty;

            AddCliLine(
                $"[{i + 1}]",
                CyanBrush,
                $"{info.LauncherName,-15} | {info.VersionFolderName,-24} | {info.LastModified:dd/MM/yyyy HH:mm}",
                isCurrent ? GreenBrush : WhiteBrush,
                activeMark,
                GreenBrush);
            AddCliLine("   ", DimGrayBrush, info.ExecutablePath, SlateBrush);
        }

        AddCliLine("", PurpleBrush, "--------------------------------------------------------------------------------------------------------", NeonPurpleBrush);
        AddCliLine("[E]", GreenBrush, "Abrir Windows Explorer para selecionar outro RobloxPlayerBeta.exe manualmente", WhiteBrush);
        AddCliLine("[A]", CyanBrush, "Executar nova varredura automatica (Roblox, Corestrap, Bloxstrap, Fishstrap)", SlateBrush);
        AddCliLine("[0]", RedBrush, "Voltar ao Menu Principal", DimGrayBrush);
    }

    private async Task SelectDiscoveredTargetByIndexAsync(int index)
    {
        if (index < 0 || index >= _discoveredPaths.Count) return;
        string chosen = _discoveredPaths[index];
        _currentTarget = await Task.Run(() => _validator.InspectAndValidate(chosen));
        await RefreshSystemStateAsync();
        await ShowScanAuditCliAsync();
    }

    private async Task RunAutoDetectCliAsync()
    {
        _discoveredPaths = await Task.Run(() => _hwService.DiscoverAllRobloxExecutables());
        if (_discoveredPaths.Count > 0)
        {
            _currentTarget = await Task.Run(() => _validator.InspectAndValidate(_discoveredPaths[0]));
            await RefreshSystemStateAsync();
        }
        await ShowSelectTargetCliAsync();
    }

    private async Task OpenExplorerPickerAndScanAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "ALBERT OPTIMIZER — Selecione o RobloxPlayerBeta.exe oficial",
            Filter = "Roblox Client (RobloxPlayerBeta.exe)|RobloxPlayerBeta.exe|Executaveis (*.exe)|*.exe",
            InitialDirectory = _hwService.GetInitialVersionsDirectory(_currentTarget?.ExecutablePath),
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
        {
            AddCliLine("[!]", AmberBrush, "Selecao cancelada. Mantendo alvo anterior.", AmberBrush);
            if (_discoveredPaths.Count == 0)
            {
                await Task.Delay(700);
                SetMode(CliScreenMode.MainMenu);
            }
            return;
        }

        string picked = dialog.FileName;
        if (!_validator.IsAllowedFileName(picked))
        {
            string wrongName = Path.GetFileName(picked);
            AddCliLine("[BLOQUEIO DE SEGURANCA]", RedBrush, $"Voce selecionou '{wrongName}'.", WhiteBrush);
            AddCliLine("   ", DimGrayBrush, "Por seguranca estrita, este otimizador aceita apenas o arquivo oficial 'RobloxPlayerBeta.exe'.", AmberBrush);
            return;
        }

        _currentTarget = await Task.Run(() => _validator.InspectAndValidate(picked));
        await RefreshSystemStateAsync();
        await ShowScanAuditCliAsync();
    }

    // ==================== [2] SCANNER E AUDITORIA REAL (:SCAN_VIEW) ====================

    private async Task ShowScanAuditCliAsync()
    {
        TerminalLines.Clear();
        SetMode(
            CliScreenMode.BusyExecuting,
            headerTitle: "SCANNER DE SEGURANCA & AUDITORIA DE DESEMPENHO",
            promptInstruction: "Escaneando registro, energia, rede e assinatura Authenticode...",
            footerHint: ">> Executando auditoria em tempo real...");

        Set3DTurboState(true);
        await RefreshSystemStateAsync();
        await RefreshLatencyBadgeAsync();
        Set3DTurboState(false);

        if (_currentTarget == null || !_currentTarget.IsValidTarget)
        {
            AddCliLine("[!]", AmberBrush, "Nenhum arquivo RobloxPlayerBeta.exe selecionado.", AmberBrush);
            AddCliLine("   ", DimGrayBrush, "Volte ao menu e pressione [1] para escolher o executavel do Roblox/Strap.", SlateBrush);
            FinishToDoneScreen();
            return;
        }

        AddCliLine("[ALVO ESCANEADO]", CyanBrush, $"[{_currentTarget.LauncherName}]", PurpleBrush);
        AddCliLine("Caminho    :", DimGrayBrush, _currentTarget.ExecutablePath, WhiteBrush);
        AddCliLine("Versao     :", DimGrayBrush, $"{_currentTarget.FileVersion}   |   Tamanho: {_currentTarget.FileSizeMb:F2} MB", WhiteBrush);
        AddCliLine(
            "Assinatura :",
            DimGrayBrush,
            _currentTarget.SignatureSummary,
            _currentTarget.IsTrustedRobloxBinary ? GreenBrush : RedBrush);

        AddCliLine("", DimGrayBrush, string.Empty);
        AddCliLine("[DIAGNOSTICO ATUAL DO SISTEMA PARA ESTE EXECUTAVEL]", CyanBrush, string.Empty);
        AddCliLine("", NeonPurpleBrush, "--------------------------------------------------------------------------------------------------------", NeonPurpleBrush);

        foreach (AuditItem item in _latestAudit)
        {
            await Task.Delay(22); // Cascata suave estilo CLI moderno sem travar
            string tag = item.IsInformational
                ? "[INFO     ]"
                : (item.IsOptimized ? "[OTIMIZADO]" : "[PENDENTE ]");
            Brush tagColor = item.IsInformational
                ? PurpleBrush
                : (item.IsOptimized ? GreenBrush : AmberBrush);

            AddCliLine(
                tag,
                tagColor,
                $"{item.Title,-48}",
                WhiteBrush,
                $" | {item.DetailText}",
                SlateBrush);
        }

        AddCliLine("", NeonPurpleBrush, "--------------------------------------------------------------------------------------------------------", NeonPurpleBrush);

        SetMode(
            CliScreenMode.ScanAudit,
            headerTitle: "SCANNER DE SEGURANCA & AUDITORIA DE DESEMPENHO",
            promptInstruction: "Aplicar otimizacoes agora? [S] Competitiva | [E] Equilibrada | [N] Menu: ",
            footerHint: ">> [S] Aplicar Otimizacao Completa  |  [E] Aplicar Equilibrada  |  [C] Copiar Diagnostico  |  [N / ESC] Menu");
    }

    // ==================== [3] & [4] OTIMIZAÇÃO COMPLETA / EQUILIBRADA ====================

    private async Task RunFullOptimizationCliAsync(bool competitive)
    {
        string modeLabel = competitive
            ? "APLICANDO OTIMIZACAO COMPLETA COMPETITIVA (MAX FPS & BAIXO INPUT LAG)"
            : "APLICANDO OTIMIZACAO EQUILIBRADA SEGURA (USO DIARIO)";

        TerminalLines.Clear();
        SetMode(
            CliScreenMode.BusyExecuting,
            headerTitle: modeLabel,
            promptInstruction: "Executando pipeline seguro de otimizacao...",
            footerHint: ">> Aguarde a conclusao de todas as etapas...");

        if (_currentTarget == null || !_currentTarget.IsValidTarget)
        {
            AddCliLine("[!]", AmberBrush, "Nenhum RobloxPlayerBeta.exe selecionado. Abrindo seletor primeiro...", AmberBrush);
            await Task.Delay(350);
            await OpenExplorerPickerAndScanAsync();
            return;
        }

        if (!_currentTarget.IsTrustedRobloxBinary)
        {
            bool proceed = await AskCliYesNoAsync($"ATENCAO: O alvo nao possui assinatura valida da Roblox Corporation ({_currentTarget.SignerName}). Prosseguir mesmo assim?");
            if (!proceed)
            {
                SetMode(CliScreenMode.MainMenu);
                return;
            }
            SetMode(CliScreenMode.BusyExecuting, headerTitle: modeLabel);
        }

        bool cleanCache = true;
        if (_cacheCleaner.IsRobloxCurrentlyRunning(out List<string> activeProcs))
        {
            bool closeIt = await AskCliYesNoAsync($"Roblox/Strap em execucao ({string.Join(", ", activeProcs)}). Encerrar graciosamente para limpar caches e shaders?");
            if (!closeIt)
            {
                cleanCache = false;
                AddServiceLogLine(LogLevel.Info, "Jogo mantido aberto: limpeza de cache ignorada nesta execucao.");
            }
            SetMode(CliScreenMode.BusyExecuting, headerTitle: modeLabel);
        }

        Set3DTurboState(true);
        try
        {
            // Etapa 1: Backup & Ponto de Restauração
            UpdateCliProgress(12, "Preparando snapshot de seguranca original_state.json...");
            if (_createRestorePointOnFirstRun && _backupService.GetCurrentSnapshot()?.RestorePointCreated != true)
            {
                await _backupService.CreateWindowsRestorePointAsync(AddServiceLogLine);
                _createRestorePointOnFirstRun = false;
            }

            // Etapa 2: Cache & Shaders
            if (cleanCache)
            {
                UpdateCliProgress(30, "Limpando caches temporarios e shaders DirectX / NVIDIA / AMD...");
                if (_cacheCleaner.IsRobloxCurrentlyRunning(out _))
                {
                    await _cacheCleaner.CloseRunningInstancesGracefullyAsync(AddServiceLogLine);
                }
                await _cacheCleaner.CleanSafeCachesAsync(AddServiceLogLine);
            }

            // Etapa 3: Pipeline Gráfico DirectX, FSO e GameDVR
            UpdateCliProgress(55, "Configurando GPU Alto Desempenho, FSO Off e GameDVR Off...");
            string targetExe = _currentTarget.ExecutablePath;
            await Task.Run(() =>
            {
                _graphicsOptimizer.ApplyHighPerformanceGpuPreference(targetExe, _backupService, AddServiceLogLine);
                _graphicsOptimizer.ApplyFullscreenAndHighDpiOptimizations(targetExe, _backupService, AddServiceLogLine);
                _graphicsOptimizer.ApplyGameModeAndDisableGameDvr(_backupService, AddServiceLogLine);
            });

            if (competitive)
            {
                // Etapa 4: CPU/IO Alta (3), MMCSS, Energia e Memória Standby
                UpdateCliProgress(78, "Otimizando Agendador CPU/IO, MMCSS Games, Energia e RAM Standby...");
                await Task.Run(() =>
                {
                    _systemOptimizer.ApplySafeHighCpuAndIoPriority(_backupService, AddServiceLogLine);
                    _systemOptimizer.ApplyMmcssGamingScheduler(_backupService, AddServiceLogLine);
                    _systemOptimizer.ActivateHighPerformancePowerPlan(_hwInfo, _backupService, AddServiceLogLine);
                    _systemOptimizer.PurgeStandbyMemorySafely(AddServiceLogLine);
                });

                // Etapa 5: Rede & Latência
                UpdateCliProgress(92, "Otimizando latencia de rede, Flush DNS e medindo ping...");
                await _networkOptimizer.ApplyNetworkOptimizationsAsync(_backupService, AddServiceLogLine);
            }

            UpdateCliProgress(100, "Concluido! Todos os ajustes seguros foram aplicados e auditados.");
            await RefreshSystemStateAsync();
            await RefreshLatencyBadgeAsync();
        }
        catch (Exception ex)
        {
            AddServiceLogLine(LogLevel.Error, $"Falha durante a otimizacao: {ex.Message}");
        }
        finally
        {
            Set3DTurboState(false);
        }

        FinishToDoneScreen("CONCLUIDO, ALBERT! Reinicie o Windows uma vez caso tenha aplicado chaves pela 1a vez.");
    }

    // ==================== [5] LIMPEZA SEGURA DE CACHE ====================

    private async Task RunCleanCacheOnlyCliAsync()
    {
        TerminalLines.Clear();
        SetMode(
            CliScreenMode.BusyExecuting,
            headerTitle: "LIMPEZA SEGURA DE CACHE & SHADERS (PRESERVA LOGIN, SETTINGS E MODS)");

        if (_cacheCleaner.IsRobloxCurrentlyRunning(out List<string> activeProcs))
        {
            bool closeIt = await AskCliYesNoAsync($"Detectado {string.Join(", ", activeProcs)} aberto. Fechar graciosamente agora para limpar o cache?");
            if (!closeIt)
            {
                SetMode(CliScreenMode.MainMenu);
                return;
            }
            SetMode(CliScreenMode.BusyExecuting, headerTitle: "LIMPEZA SEGURA DE CACHE & SHADERS");
            UpdateCliProgress(25, "Encerrando processos do Roblox com seguranca...");
            await _cacheCleaner.CloseRunningInstancesGracefullyAsync(AddServiceLogLine);
        }

        Set3DTurboState(true);
        UpdateCliProgress(60, "Varrendo e removendo caches temporarios e shaders antigos...");
        await _cacheCleaner.CleanSafeCachesAsync(AddServiceLogLine);
        UpdateCliProgress(100, "Limpeza seletiva concluida com seguranca!");
        await RefreshSystemStateAsync();
        Set3DTurboState(false);

        FinishToDoneScreen("LIMPEZA CONCLUIDA! Seus logins, LocalStorage, Versions, Settings.json e Mods estao intactos.");
    }

    // ==================== [6] OTIMIZAÇÃO DE REDE & PING ====================

    private async Task RunNetworkOptimizationCliAsync()
    {
        TerminalLines.Clear();
        SetMode(
            CliScreenMode.BusyExecuting,
            headerTitle: "OTIMIZACAO DE REDE, ESTABILIDADE DE PING & FLUSH DNS");

        Set3DTurboState(true);
        UpdateCliProgress(35, "Medindo latencia inicial e configurando perfil de rede...");
        await _networkOptimizer.ApplyNetworkOptimizationsAsync(_backupService, AddServiceLogLine);
        UpdateCliProgress(100, "Pilha de rede e cache DNS otimizados!");
        await RefreshSystemStateAsync();
        await RefreshLatencyBadgeAsync();
        Set3DTurboState(false);

        FinishToDoneScreen("REDE OTIMIZADA! Network Throttling desativado e DNS renovado.");
    }

    // ==================== [7] TURBO RAM STANDBY & ENERGIA ====================

    private async Task RunRamAndPowerCliAsync()
    {
        TerminalLines.Clear();
        SetMode(
            CliScreenMode.BusyExecuting,
            headerTitle: "TURBO MEMORIA RAM (STANDBY PURGE) & PLANO DE ENERGIA");

        Set3DTurboState(true);
        UpdateCliProgress(40, "Ativando plano de Alto Desempenho (preservando GUID original)...");
        await Task.Run(() =>
        {
            _systemOptimizer.ActivateHighPerformancePowerPlan(_hwInfo, _backupService, AddServiceLogLine);
        });

        UpdateCliProgress(75, "Liberando lista de memoria em espera (Standby List) via kernel...");
        await Task.Run(() =>
        {
            _systemOptimizer.PurgeStandbyMemorySafely(AddServiceLogLine);
        });

        UpdateCliProgress(100, "Memoria RAM e perfil de energia otimizados!");
        await RefreshSystemStateAsync();
        Set3DTurboState(false);

        FinishToDoneScreen("MEMORIA & ENERGIA OTIMIZADAS! Nenhum processo do sistema foi interrompido.");
    }

    // ==================== [8] SUBMENU DE CONFIGURAÇÕES AVANÇADAS CLI ====================

    private void ShowAdvancedCliSubmenu()
    {
        TerminalLines.Clear();
        CliProgressPanel.Visibility = Visibility.Collapsed;

        SetMode(
            CliScreenMode.AdvancedMenu,
            headerTitle: "CONFIGURACOES AVANCADAS CLI, HAGS, PRESETS & BACKUPS",
            promptInstruction: "Digite uma opcao avancada [1-5] ou [0/ESC] para voltar: ",
            footerHint: ">> [1] Toggle Ponto Restauracao  |  [2] Toggle HAGS  |  [3] Preset Grafico Oficial  |  [4] Criar Ponto Agora  |  [5] Pasta Backups");

        string rpState = _createRestorePointOnFirstRun ? "[ATIVADO]" : "[DESATIVADO]";
        Brush rpBrush = _createRestorePointOnFirstRun ? GreenBrush : AmberBrush;

        string hagsState = !_hwInfo.HagsSupported
            ? "[NAO SUPORTADO PELA GPU/SO]"
            : (_hwInfo.HagsEnabled ? "[ATIVADO NO WINDOWS]" : "[DESATIVADO NO WINDOWS]");
        Brush hagsBrush = !_hwInfo.HagsSupported ? DimGrayBrush : (_hwInfo.HagsEnabled ? GreenBrush : AmberBrush);

        AddCliLine("[1]", CyanBrush, $"Criar Ponto de Restauracao antes da 1a otimizacao : ", WhiteBrush, rpState, rpBrush);
        AddCliLine("[2]", CyanBrush, $"Alternar HAGS (Hardware GPU Scheduling)           : ", WhiteBrush, hagsState, hagsBrush);
        AddCliLine("[3]", CyanBrush, "Aplicar Preset Grafico Oficial Conservador        : ", WhiteBrush, "(Qualidade 3/10 com backup .bak, zero FFlags ilegais)", SlateBrush);
        AddCliLine("[4]", CyanBrush, "Criar Ponto de Restauracao do Windows Agora       : ", WhiteBrush, "(Executar Checkpoint-Computer imediatamente)", SlateBrush);
        AddCliLine("[5]", CyanBrush, "Abrir Pasta de Backups no Windows Explorer        : ", WhiteBrush, _backupService.BackupRootDirectory, PurpleBrush);
        AddCliLine("[0]", RedBrush,  "Voltar ao Menu Principal", SlateBrush);
        AddCliLine("", NeonPurpleBrush, "--------------------------------------------------------------------------------------------------------", NeonPurpleBrush);
        AddCliLine("[BACKUP]", PurpleBrush, _backupService.GetBackupStatusSummary(), GreenBrush);
    }

    private async Task HandleAdvancedOptionKeyAsync(string digit)
    {
        switch (digit)
        {
            case "1":
                _createRestorePointOnFirstRun = !_createRestorePointOnFirstRun;
                ShowAdvancedCliSubmenu();
                break;

            case "2":
                if (!_hwInfo.HagsSupported)
                {
                    AddCliLine("[AVISO]", AmberBrush, "Sua GPU ou versao do Windows nao expoe suporte ao HAGS.", AmberBrush);
                    return;
                }
                bool targetHags = !_hwInfo.HagsEnabled;
                bool confirmHags = await AskCliYesNoAsync($"Deseja {(targetHags ? "ATIVAR" : "DESATIVAR")} o HAGS (HwSchMode={(targetHags ? 2 : 1)}) com backup automatico? (Requer reiniciar o PC)");
                if (confirmHags)
                {
                    await Task.Run(() => _graphicsOptimizer.ConfigureHags(targetHags, _hwInfo, _backupService, AddServiceLogLine));
                    await RefreshSystemStateAsync();
                }
                ShowAdvancedCliSubmenu();
                break;

            case "3":
                var cfg = _clientPresetService.DetectClientConfiguration(_currentTarget);
                bool confirmPreset = await AskCliYesNoAsync(
                    $"Criar backup .bak de GlobalBasicSettings_13.xml e ajustar Qualidade Oficial para 3/10? (Settings.json de {cfg.ClientLabel} permanece 100% intocado e sem FFlags de trapaca)");
                if (confirmPreset)
                {
                    _clientPresetService.ApplyConservativeOfficialGraphicsPreset(_backupService, AddServiceLogLine);
                }
                break;

            case "4":
                SetMode(CliScreenMode.BusyExecuting, headerTitle: "CRIANDO PONTO DE RESTAURACAO DO WINDOWS (WMI)");
                Set3DTurboState(true);
                UpdateCliProgress(50, "Executando Checkpoint-Computer no Windows...");
                await _backupService.CreateWindowsRestorePointAsync(AddServiceLogLine);
                UpdateCliProgress(100, "Operacao finalizada.");
                Set3DTurboState(false);
                FinishToDoneScreen();
                break;

            case "5":
                try
                {
                    Directory.CreateDirectory(_backupService.BackupRootDirectory);
                    Process.Start(new ProcessStartInfo { FileName = _backupService.BackupRootDirectory, UseShellExecute = true });
                    AddCliLine("[OK]", GreenBrush, $"Pasta aberta no Explorer: {_backupService.BackupRootDirectory}", GreenBrush);
                }
                catch (Exception ex)
                {
                    AddCliLine("[ERRO]", RedBrush, ex.Message, RedBrush);
                }
                break;
        }
    }

    // ==================== [9] REVERTER TUDO (ROLLBACK 100% FIEL) ====================

    private async Task RunRollbackCliAsync()
    {
        TerminalLines.Clear();
        CliProgressPanel.Visibility = Visibility.Collapsed;
        SetMode(
            CliScreenMode.BusyExecuting,
            headerTitle: "REVERSAO TOTAL (ROLLBACK 100% FIEL VIA ORIGINAL_STATE.JSON)");

        BackupStateSnapshot? snap = _backupService.GetCurrentSnapshot();
        if (snap == null)
        {
            AddCliLine("[AVISO]", AmberBrush, "Nenhum snapshot original_state.json ativo foi encontrado.", AmberBrush);
            AddCliLine("       ", DimGrayBrush, "Isso significa que nenhuma alteracao pendente foi aplicada desde o estado original.", SlateBrush);
            FinishToDoneScreen();
            return;
        }

        string planInfo = string.IsNullOrWhiteSpace(snap.OriginalPowerPlanGuid)
            ? "Nao alterado"
            : $"{snap.OriginalPowerPlanName} ({snap.OriginalPowerPlanGuid})";

        AddCliLine("[SNAPSHOT ENCONTRADO]", CyanBrush, $"Criado em {snap.CreatedAtUtc.ToLocalTime():dd/MM/yyyy HH:mm:ss}", WhiteBrush);
        AddCliLine("  • Entradas de Registro :", DimGrayBrush, $"{snap.RegistryEntries.Count} chaves rastreadas com estado original exato", GreenBrush);
        AddCliLine("  • Plano de Energia     :", DimGrayBrush, planInfo, PurpleBrush);
        AddCliLine("", NeonPurpleBrush, "--------------------------------------------------------------------------------------------------------", NeonPurpleBrush);

        bool confirm = await AskCliYesNoAsync("Confirmar reversao 100% fiel de todas as chaves e plano de energia ao estado original do seu PC?");
        if (!confirm)
        {
            SetMode(CliScreenMode.MainMenu);
            return;
        }

        SetMode(CliScreenMode.BusyExecuting, headerTitle: "RESTAURANDO SNAPSHOT ORIGINAL DO SISTEMA");
        Set3DTurboState(true);
        UpdateCliProgress(45, "Restaurando valores originais do Registro e removendo chaves criadas...");
        await Task.Run(() => _backupService.RollbackAll(AddServiceLogLine));
        UpdateCliProgress(100, "Sistema 100% restaurado ao estado original!");
        await RefreshSystemStateAsync();
        Set3DTurboState(false);

        FinishToDoneScreen("TUDO RESTAURADO COM 100% DE FIDELIDADE! Seu Windows voltou ao estado exato pré-otimizacao.");
    }

    // ==================== [U] ATUALIZAÇÃO EM TEMPO REAL VIA GITHUB ====================

    private async Task RunGitHubUpdateCliAsync()
    {
        _restartAvailableAfterUpdate = false;
        _updatedExePathForRestart = string.Empty;
        TerminalLines.Clear();

        SetMode(
            CliScreenMode.BusyExecuting,
            headerTitle: "ATUALIZACAO SINCRONIZADA EM TEMPO REAL // GITHUB RELEASES",
            promptInstruction: "Consultando repositorio publico lonessalbert-sudo/ALBERT-FPS...",
            footerHint: ">> Verificando integridade e versoes oficiais no GitHub...");

        string localVer = GitHubUpdateService.GetLocalVersionString();
        AddCliLine("[REPOSITORIO]", CyanBrush, "https://github.com/lonessalbert-sudo/ALBERT-FPS", WhiteBrush);
        AddCliLine("[VERSAO ATUAL]", PurpleBrush, $"v{localVer}", GreenBrush);
        AddCliLine("", NeonPurpleBrush, "--------------------------------------------------------------------------------------------------------", NeonPurpleBrush);

        Set3DTurboState(true);
        try
        {
            UpdateCliProgress(12, "Consultando ultima versao disponivel no GitHub Releases...");
            GitHubReleaseCheckResult check = await _updateService.CheckForUpdatesAsync();

            if (!check.IsSuccess)
            {
                CliProgressPanel.Visibility = Visibility.Collapsed;
                AddServiceLogLine(LogLevel.Warning, check.Message);
                AddServiceLogLine(LogLevel.Info, "Nenhuma alteracao foi feita. Seu executavel atual continua 100% funcional.");
                FinishToDoneScreen("VERIFICACAO FINALIZADA SEM ALTERACOES. Retorne ao menu com seguranca.");
                return;
            }

            if (!check.IsUpdateAvailable)
            {
                UpdateCliProgress(100, $"Sistema sincronizado — v{localVer} e a versao mais recente!");
                AddServiceLogLine(LogLevel.Success, check.Message);
                FinishToDoneScreen($"VOCE JA ESTA NA VERSAO MAIS RECENTE (v{localVer})!");
                return;
            }

            double sizeMb = check.ExeSizeBytes > 0 ? check.ExeSizeBytes / (1024.0 * 1024.0) : 0;
            string sizeLabel = sizeMb > 0 ? $" ({sizeMb:F2} MB)" : string.Empty;
            AddServiceLogLine(LogLevel.Section, $"Nova versao detectada: v{check.RemoteVersion}{sizeLabel} — {check.ReleaseTitle}");

            GitHubUpdateApplyResult apply = await _updateService.DownloadAndApplyUpdateAsync(
                check,
                UpdateCliProgress,
                AddServiceLogLine);

            if (!apply.IsSuccess)
            {
                CliProgressPanel.Visibility = Visibility.Collapsed;
                AddServiceLogLine(LogLevel.Error, apply.Message);
                FinishToDoneScreen("ATUALIZACAO INTERROMPIDA COM SEGURANCA. O executavel atual permanece intacto.");
                return;
            }

            _restartAvailableAfterUpdate = true;
            _updatedExePathForRestart = apply.UpdatedExecutablePath;

            AddCliLine("", NeonPurpleBrush, "--------------------------------------------------------------------------------------------------------", NeonPurpleBrush);
            AddCliLine("[NOVA VERSAO]", GreenBrush, $"{apply.NewVersionText} instalada e autenticada via SHA-256!", GreenBrush);
            AddCliLine("[INSTRUCAO  ]", AmberBrush, "Reinicie SOMENTE este aplicativo/script para carregar a nova versao (NAO precisa reiniciar o PC).", AmberBrush);
            AddCliLine("", NeonPurpleBrush, "========================================================================================================", NeonPurpleBrush);

            SetMode(
                CliScreenMode.DoneWait,
                promptInstruction: "Pressione [R] para Reiniciar o App agora, ou [ENTER/ESC] para voltar ao Menu: ",
                footerHint: ">> [R] Reiniciar Somente o Aplicativo Agora (Carregar Nova Versao)  |  [ENTER / ESC] Menu  |  [C] Copiar Log");
        }
        finally
        {
            Set3DTurboState(false);
        }
    }

    private void RestartApplicationAfterUpdate()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_updatedExePathForRestart) && File.Exists(_updatedExePathForRestart))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _updatedExePathForRestart,
                    WorkingDirectory = Path.GetDirectoryName(_updatedExePathForRestart) ?? AppContext.BaseDirectory,
                    UseShellExecute = true
                });
                Close();
            }
        }
        catch (Exception ex)
        {
            AddServiceLogLine(LogLevel.Warning, $"Nao foi possivel reiniciar automaticamente ({ex.Message}). Feche e abra o executavel manualmente.");
        }
    }

    private void FinishToDoneScreen(string? bannerMessage = null)
    {
        AddCliLine("", NeonPurpleBrush, "========================================================================================================", NeonPurpleBrush);
        AddCliLine(
            "[CONCLUIDO]",
            GreenBrush,
            bannerMessage ?? "Operacao finalizada com seguranca.",
            GreenBrush);
        AddCliLine("", NeonPurpleBrush, "========================================================================================================", NeonPurpleBrush);

        SetMode(
            CliScreenMode.DoneWait,
            promptInstruction: "Pressione [ENTER / ESC] para voltar ao Menu Principal ou [C] Copiar Log: ",
            footerHint: ">> Pressione [ENTER], [ESPACO] ou [ESC] para voltar ao Menu Principal  |  [C] Copiar Log");
    }

    private void CopyCurrentTerminalOutput()
    {
        var sb = new StringBuilder();
        foreach (CliOutputLine line in TerminalLines)
        {
            sb.AppendLine(line.PlainLine);
        }
        Clipboard.SetText(sb.ToString());
        AddCliLine("[CLIPBOARD]", CyanBrush, "Saida do terminal copiada para a area de transferencia!", GreenBrush);
    }

    // ==================== EVENTOS DE JANELA & ECONOMIA 0% EM 2º PLANO ====================

    private void OnWindowActivatedChanged(object? sender, EventArgs e)
    {
        bool active = IsActive && WindowState != WindowState.Minimized;
        if (active)
        {
            if (!_cursorBlinkTimer.IsEnabled) _cursorBlinkTimer.Start();
        }
        else
        {
            // Pausa até o timer do cursor quando sem foco/minimizado para 0.0% absoluto de uso de CPU
            _cursorBlinkTimer.Stop();
            PromptCursorRun.Foreground = CursorDimBrush;
        }
    }

    private void OnTitleBarMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            OnMaximizeRestoreClick(sender, e);
            return;
        }
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        OnWindowActivatedChanged(sender, e);
        if (WindowState == WindowState.Maximized)
        {
            OuterChromeBorder.CornerRadius = new CornerRadius(0);
            OuterChromeBorder.Margin = new Thickness(7);
            MaxRestoreGlyph.Text = "❐";
        }
        else
        {
            OuterChromeBorder.CornerRadius = new CornerRadius(10);
            OuterChromeBorder.Margin = new Thickness(0);
            MaxRestoreGlyph.Text = "▢";
        }
    }

    private void OnBackToMenuClick(object sender, RoutedEventArgs e)
    {
        if (_mode is CliScreenMode.BusyExecuting or CliScreenMode.AwaitingYesNo) return;
        SetMode(CliScreenMode.MainMenu);
    }

    private void OnCopyTerminalClick(object sender, RoutedEventArgs e) => CopyCurrentTerminalOutput();

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private static SolidColorBrush FreezeBrush(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }
}
