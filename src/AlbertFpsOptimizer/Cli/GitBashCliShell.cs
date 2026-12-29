using System.Diagnostics;
using System.IO;
using System.Text;
using AlbertFpsOptimizer.Models;
using AlbertFpsOptimizer.Services;

namespace AlbertFpsOptimizer.Cli;

public sealed class GitBashCliShell
{
    public const string ProjectPromptTag = "ALBERT-FPS";

    private readonly HardwareDetectionService _hwService = new();
    private readonly ExecutableValidatorService _validator = new();
    private readonly CacheCleanerService _cacheCleaner = new();
    private readonly BackupManagerService _backupService = new();
    private readonly AuditScannerService _auditScanner;
    private readonly GraphicsOptimizerService _graphicsOptimizer = new();
    private readonly SystemOptimizerService _systemOptimizer = new();
    private readonly NetworkOptimizerService _networkOptimizer = new();
    private readonly ClientPresetService _clientPresetService = new();
    private readonly GitHubUpdateService _updateService = new();

    private readonly string _userHost;
    private readonly string _homeWindowTitle;

    private SystemHardwareInfo _hwInfo = new();
    private List<string> _discoveredPaths = [];
    private RobloxTargetInfo? _currentTarget;
    private List<AuditItem> _latestAudit = [];
    private bool _createRestorePointOnFirstRun = true;

    public GitBashCliShell()
    {
        _auditScanner = new AuditScannerService(_cacheCleaner);

        string user = Environment.UserName;
        string host = Environment.MachineName;
        _userHost = $"{user}@{host}";

        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string posixHome = ConsoleHostInterop.FormatGitBashPosixPath(userHome);
        _homeWindowTitle = $"{ProjectPromptTag}:{posixHome}";
    }

    public async Task<int> RunAsync()
    {
        ConsoleHostInterop.InitializeGitBashConsoleTheme(_homeWindowTitle);

        // Inicialização leve e rápida sem animações pesadas nem flickering
        _hwInfo = _hwService.DetectSystemHardware();
        _discoveredPaths = _hwService.DiscoverAllRobloxExecutables();
        if (_discoveredPaths.Count > 0)
        {
            _currentTarget = _validator.InspectAndValidate(_discoveredPaths[0]);
        }

        if (_backupService.GetCurrentSnapshot()?.RestorePointCreated == true)
        {
            _createRestorePointOnFirstRun = false;
        }

        _latestAudit = _auditScanner.RunSystemAudit(_currentTarget, _hwInfo);

        RenderStatusAndCommands(includeHeader: true);

        while (true)
        {
            ConsoleHostInterop.SetWindowTitle(_homeWindowTitle);
            AnsiStyle.WriteGitBashPrompt(_userHost, ProjectPromptTag, "~");

            string? rawInput = Console.ReadLine();
            if (rawInput == null)
            {
                // EOF (Ctrl+Z / pipe fechado)
                Console.WriteLine();
                break;
            }

            string cmd = rawInput.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(cmd))
            {
                continue;
            }

            bool shouldExit = await DispatchCommandAsync(cmd);
            if (shouldExit)
            {
                break;
            }
        }

        return 0;
    }

    private async Task<bool> DispatchCommandAsync(string cmd)
    {
        switch (cmd)
        {
            case "0":
            case "exit":
            case "quit":
            case "q":
                return true;

            case "help":
            case "menu":
            case "?":
            case "ls":
                RefreshAuditSnapshot();
                RenderStatusAndCommands(includeHeader: true);
                return false;

            case "clear":
            case "cls":
                if (AnsiStyle.Vt && !Console.IsOutputRedirected)
                {
                    Console.Out.Write("\x1b[48;2;0;0;0m\x1b[2J\x1b[H");
                }
                else if (!Console.IsOutputRedirected)
                {
                    Console.Clear();
                }
                RenderStatusAndCommands(includeHeader: true);
                return false;

            case "1":
            case "target":
                await HandleSelectTargetAsync();
                return false;

            case "2":
            case "scan":
            case "status":
                await HandleScanAuditAsync();
                return false;

            case "3":
            case "compete":
                await HandleFullOptimizationAsync(competitive: true);
                return false;

            case "4":
            case "balanced":
                await HandleFullOptimizationAsync(competitive: false);
                return false;

            case "5":
            case "clean":
                await HandleCleanCacheAsync();
                return false;

            case "6":
            case "network":
            case "ping":
                await HandleNetworkOptimizationAsync();
                return false;

            case "7":
            case "memory":
            case "power":
                await HandleMemoryAndPowerAsync();
                return false;

            case "8":
            case "advanced":
                await HandleAdvancedMenuAsync();
                return false;

            case "9":
            case "rollback":
            case "revert":
                await HandleRollbackAsync();
                return false;

            case "u":
            case "update":
                return await HandleGitHubUpdateAsync();

            default:
                Console.Out.WriteLine($"  {AnsiStyle.Yellow}albert-fps: comando nao reconhecido '{cmd}'. Digite 'help' para listar as opcoes [0-9 / u].{AnsiStyle.Reset}");
                return false;
        }
    }

    private void RenderStatusAndCommands(bool includeHeader)
    {
        var sb = new StringBuilder(1536);
        string ver = GitHubUpdateService.GetLocalVersionString();

        if (includeHeader)
        {
            string adminTag = _hwInfo.IsAdministrator
                ? $"{AnsiStyle.Green}admin{AnsiStyle.Reset}"
                : $"{AnsiStyle.Yellow}padrao{AnsiStyle.Reset}";

            int totalAct = _latestAudit.Count(a => !a.IsInformational);
            int doneAct = _latestAudit.Count(a => !a.IsInformational && a.IsOptimized);
            string bkpTag = _backupService.HasActiveBackup ? "snapshot-ativo" : "backup-pronto";

            sb.AppendLine($"{AnsiStyle.Purple}ALBERT FPS Optimizer{AnsiStyle.Reset} {AnsiStyle.White}v{ver}{AnsiStyle.Reset} {AnsiStyle.Muted}({ _hwInfo.OsCaption } | modo: {adminTag}{AnsiStyle.Muted} | auditoria: {doneAct}/{totalAct} | {bkpTag}){AnsiStyle.Reset}");

            if (_currentTarget is { IsValidTarget: true })
            {
                string sigTag = _currentTarget.IsTrustedRobloxBinary
                    ? $"{AnsiStyle.Green}Authenticode OK (Roblox Corporation){AnsiStyle.Reset}"
                    : $"{AnsiStyle.Yellow}Aviso: {_currentTarget.SignerName}{AnsiStyle.Reset}";
                sb.AppendLine($"{AnsiStyle.Muted}alvo:{AnsiStyle.Reset} {AnsiStyle.White}[{_currentTarget.LauncherName}]{AnsiStyle.Reset} {AnsiStyle.Muted}{_currentTarget.ExecutablePath}{AnsiStyle.Reset} {AnsiStyle.Muted}|{AnsiStyle.Reset} {sigTag}");
            }
            else
            {
                sb.AppendLine($"{AnsiStyle.Muted}alvo:{AnsiStyle.Reset} {AnsiStyle.Yellow}nenhum RobloxPlayerBeta.exe selecionado (use '1' ou 'target'){AnsiStyle.Reset}");
            }

            if (_hwInfo.HasBattery && _hwInfo.IsOnBattery)
            {
                sb.AppendLine($"{AnsiStyle.Yellow}nota: notebook operando na bateria — conecte na tomada durante partidas para maximo FPS.{AnsiStyle.Reset}");
            }

            sb.AppendLine();
        }

        AppendCommandRow(sb, "1", "target  ", "Selecionar RobloxPlayerBeta.exe (Explorer / Auto-Detect)");
        AppendCommandRow(sb, "2", "scan    ", "Auditar sistema, GPU, FSO, MMCSS, Rede e assinatura digital");
        AppendCommandRow(sb, "3", "compete ", "Otimizacao Completa Competitiva (Max FPS & Baixo Input Lag)");
        AppendCommandRow(sb, "4", "balanced", "Otimizacao Equilibrada Segura (Cache + GPU + FSO + GameDVR Off)");
        AppendCommandRow(sb, "5", "clean   ", "Limpeza segura de cache e shaders (preserva logins/mods)");
        AppendCommandRow(sb, "6", "network ", "Otimizacao de rede, Flush DNS e teste de latencia");
        AppendCommandRow(sb, "7", "memory  ", "Liberar RAM Standby via kernel e Plano Alto Desempenho");
        AppendCommandRow(sb, "8", "advanced", "Opcoes avancadas (HAGS, Ponto de Restauracao, Preset, Backups)");
        AppendCommandRow(sb, "9", "rollback", "Reverter tudo (restaurar snapshot fiel original_state.json)");
        AppendCommandRow(sb, "u", "update  ", "Verificar e baixar nova versao oficial (GitHub Releases)");
        AppendCommandRow(sb, "0", "exit    ", "Encerrar ('clear' limpa a tela | 'help' exibe os comandos)");

        AnsiStyle.WriteBuffered(sb);
    }

    private static void AppendCommandRow(StringBuilder sb, string key, string alias, string description)
    {
        sb.AppendLine($"  {AnsiStyle.Cyan}[{key}]{AnsiStyle.Reset} {AnsiStyle.Purple}{alias}{AnsiStyle.Reset}  {AnsiStyle.White}{description}{AnsiStyle.Reset}");
    }

    private void RefreshAuditSnapshot()
    {
        _hwInfo = _hwService.DetectSystemHardware();
        if (_currentTarget is { IsValidTarget: true })
        {
            _currentTarget = _validator.InspectAndValidate(_currentTarget.ExecutablePath);
        }
        _latestAudit = _auditScanner.RunSystemAudit(_currentTarget, _hwInfo);
    }

    private void PrintServiceLog(LogLevel level, string message)
    {
        AnsiStyle.ClearInlineProgress();
        (string label, string color) = level switch
        {
            LogLevel.Success => ("ok   ", AnsiStyle.Green),
            LogLevel.Warning => ("warn ", AnsiStyle.Yellow),
            LogLevel.Error   => ("error", AnsiStyle.Red),
            LogLevel.Section => ("step ", AnsiStyle.Purple),
            _                => ("info ", AnsiStyle.Muted)
        };

        Console.Out.WriteLine($"  {AnsiStyle.Muted}{DateTime.Now:HH:mm:ss}{AnsiStyle.Reset} {color}[{label}]{AnsiStyle.Reset} {AnsiStyle.White}{message}{AnsiStyle.Reset}");
    }

    private bool PromptYesNo(string question)
    {
        AnsiStyle.ClearInlineProgress();
        Console.Out.Write($"  {AnsiStyle.Yellow}?{AnsiStyle.Reset} {AnsiStyle.White}{question} [s/N]:{AnsiStyle.Reset} ");
        string? resp = Console.ReadLine()?.Trim();
        return string.Equals(resp, "s", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(resp, "sim", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(resp, "y", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(resp, "yes", StringComparison.OrdinalIgnoreCase);
    }

    // ==================== [1] TARGET ====================

    private async Task HandleSelectTargetAsync()
    {
        _discoveredPaths = await Task.Run(() => _hwService.DiscoverAllRobloxExecutables());

        var sb = new StringBuilder();
        sb.AppendLine($"  {AnsiStyle.Purple}:: Selecionar Executavel do Roblox ::{AnsiStyle.Reset}");

        for (int i = 0; i < _discoveredPaths.Count && i < 9; i++)
        {
            RobloxTargetInfo info = _validator.InspectAndValidate(_discoveredPaths[i]);
            bool active = string.Equals(_currentTarget?.ExecutablePath, info.ExecutablePath, StringComparison.OrdinalIgnoreCase);
            string marker = active ? $" {AnsiStyle.Green}(atual){AnsiStyle.Reset}" : string.Empty;
            sb.AppendLine($"  {AnsiStyle.Cyan}[{i + 1}]{AnsiStyle.Reset} {AnsiStyle.White}{info.LauncherName,-14}{AnsiStyle.Reset} {AnsiStyle.Muted}{info.ExecutablePath}{AnsiStyle.Reset}{marker}");
        }

        sb.AppendLine($"  {AnsiStyle.Cyan}[e]{AnsiStyle.Reset} {AnsiStyle.White}Abrir seletor de arquivos do Windows Explorer{AnsiStyle.Reset}");
        sb.AppendLine($"  {AnsiStyle.Cyan}[q]{AnsiStyle.Reset} {AnsiStyle.Muted}Cancelar e manter alvo atual{AnsiStyle.Reset}");
        AnsiStyle.WriteBuffered(sb);

        AnsiStyle.WriteGitBashPrompt(_userHost, ProjectPromptTag, "~/target");
        string choice = (Console.ReadLine() ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(choice) || choice.Equals("q", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string? candidatePath = null;
        if (choice.Equals("e", StringComparison.OrdinalIgnoreCase))
        {
            string initDir = _hwService.GetInitialVersionsDirectory(_currentTarget?.ExecutablePath);
            candidatePath = ConsoleHostInterop.ShowNativeOpenExeDialog(initDir, "ALBERT-FPS - Selecione o RobloxPlayerBeta.exe");
            if (string.IsNullOrWhiteSpace(candidatePath))
            {
                PrintServiceLog(LogLevel.Info, "Selecao cancelada.");
                return;
            }
        }
        else if (int.TryParse(choice, out int idx) && idx >= 1 && idx <= _discoveredPaths.Count)
        {
            candidatePath = _discoveredPaths[idx - 1];
        }
        else if (File.Exists(choice.Trim('"')))
        {
            candidatePath = choice.Trim('"');
        }
        else
        {
            PrintServiceLog(LogLevel.Warning, "Opcao ou caminho invalido.");
            return;
        }

        if (!_validator.IsAllowedFileName(candidatePath))
        {
            PrintServiceLog(LogLevel.Error, $"Bloqueio de seguranca: '{Path.GetFileName(candidatePath)}' recusado. Apenas 'RobloxPlayerBeta.exe' e permitido.");
            return;
        }

        _currentTarget = await Task.Run(() => _validator.InspectAndValidate(candidatePath));
        RefreshAuditSnapshot();

        PrintServiceLog(
            _currentTarget.IsTrustedRobloxBinary ? LogLevel.Success : LogLevel.Warning,
            $"Alvo definido [{_currentTarget.LauncherName}]: {_currentTarget.ExecutablePath} ({_currentTarget.SignatureSummary})");
    }

    // ==================== [2] SCAN ====================

    private async Task HandleScanAuditAsync()
    {
        RefreshAuditSnapshot();
        var pingTask = _networkOptimizer.MeasureRobloxLatencyAsync();

        var sb = new StringBuilder(1536);
        sb.AppendLine($"  {AnsiStyle.Purple}:: Scanner de Seguranca & Auditoria de Sistema ::{AnsiStyle.Reset}");

        if (_currentTarget is { IsValidTarget: true })
        {
            string sigColor = _currentTarget.IsTrustedRobloxBinary ? AnsiStyle.Green : AnsiStyle.Red;
            sb.AppendLine($"  {AnsiStyle.Muted}executavel :{AnsiStyle.Reset} {AnsiStyle.White}{_currentTarget.ExecutablePath}{AnsiStyle.Reset}");
            sb.AppendLine($"  {AnsiStyle.Muted}cliente    :{AnsiStyle.Reset} {AnsiStyle.White}{_currentTarget.LauncherName} (v{_currentTarget.FileVersion}, {_currentTarget.FileSizeMb:F2} MB){AnsiStyle.Reset}");
            sb.AppendLine($"  {AnsiStyle.Muted}assinatura :{AnsiStyle.Reset} {sigColor}{_currentTarget.SignatureSummary}{AnsiStyle.Reset}");
        }
        else
        {
            sb.AppendLine($"  {AnsiStyle.Yellow}nenhum RobloxPlayerBeta.exe selecionado (use '1' para selecionar).{AnsiStyle.Reset}");
        }

        var ping = await pingTask;
        string pingInfo = ping.IsReachable
            ? $"{ping.AverageMs:F1} ms (jitter ±{ping.JitterMs:F1} ms via {ping.MethodLabel})"
            : "indisponivel / offline";
        sb.AppendLine($"  {AnsiStyle.Muted}hardware   :{AnsiStyle.Reset} {AnsiStyle.White}{_hwInfo.CpuName} | {_hwInfo.GpuName} | RAM {_hwInfo.RamSummary}{AnsiStyle.Reset}");
        sb.AppendLine($"  {AnsiStyle.Muted}latencia   :{AnsiStyle.Reset} {AnsiStyle.Cyan}{pingInfo}{AnsiStyle.Reset}");
        sb.AppendLine();

        foreach (AuditItem item in _latestAudit)
        {
            string badgeColor = item.IsInformational
                ? AnsiStyle.Purple
                : (item.IsOptimized ? AnsiStyle.Green : AnsiStyle.Yellow);

            sb.AppendLine($"  {badgeColor}{item.StatusLabel}{AnsiStyle.Reset} {AnsiStyle.White}{item.Title,-48}{AnsiStyle.Reset} {AnsiStyle.Muted}{item.DetailText}{AnsiStyle.Reset}");
        }

        AnsiStyle.WriteBuffered(sb);
    }

    // ==================== [3] & [4] OPTIMIZE ====================

    private async Task HandleFullOptimizationAsync(bool competitive)
    {
        if (_currentTarget == null || !_currentTarget.IsValidTarget)
        {
            PrintServiceLog(LogLevel.Warning, "Nenhum RobloxPlayerBeta.exe selecionado. Selecione o alvo primeiro:");
            await HandleSelectTargetAsync();
            if (_currentTarget == null || !_currentTarget.IsValidTarget) return;
        }

        if (!_currentTarget.IsTrustedRobloxBinary)
        {
            if (!PromptYesNo($"O alvo nao possui assinatura oficial da Roblox Corporation ({_currentTarget.SignerName}). Continuar?"))
            {
                return;
            }
        }

        bool cleanCache = true;
        if (_cacheCleaner.IsRobloxCurrentlyRunning(out List<string> procs))
        {
            if (!PromptYesNo($"Roblox aberto ({string.Join(", ", procs)}). Encerrar graciosamente para limpar cache e shaders?"))
            {
                cleanCache = false;
                PrintServiceLog(LogLevel.Info, "Limpeza de cache ignorada para manter o jogo aberto.");
            }
        }

        string modeName = competitive ? "Competitiva (Max FPS & Baixo Input Lag)" : "Equilibrada Segura";
        PrintServiceLog(LogLevel.Section, $"Iniciando otimizacao {modeName}...");

        if (_createRestorePointOnFirstRun && _backupService.GetCurrentSnapshot()?.RestorePointCreated != true)
        {
            AnsiStyle.WriteInlineProgress(15, "Criando Ponto de Restauracao do Windows...");
            await _backupService.CreateWindowsRestorePointAsync(PrintServiceLog);
            _createRestorePointOnFirstRun = false;
        }

        if (cleanCache)
        {
            AnsiStyle.WriteInlineProgress(32, "Limpando caches temporarios e shaders...");
            if (_cacheCleaner.IsRobloxCurrentlyRunning(out _))
            {
                await _cacheCleaner.CloseRunningInstancesGracefullyAsync(PrintServiceLog);
            }
            await _cacheCleaner.CleanSafeCachesAsync(PrintServiceLog);
        }

        AnsiStyle.WriteInlineProgress(58, "Configurando DirectX GPU, FSO Off e GameDVR Off...");
        string exe = _currentTarget.ExecutablePath;
        await Task.Run(() =>
        {
            _graphicsOptimizer.ApplyHighPerformanceGpuPreference(exe, _backupService, PrintServiceLog);
            _graphicsOptimizer.ApplyFullscreenAndHighDpiOptimizations(exe, _backupService, PrintServiceLog);
            _graphicsOptimizer.ApplyGameModeAndDisableGameDvr(_backupService, PrintServiceLog);
        });

        if (competitive)
        {
            AnsiStyle.WriteInlineProgress(78, "Configurando PerfOptions CPU/IO, MMCSS, Energia e RAM Standby...");
            await Task.Run(() =>
            {
                _systemOptimizer.ApplySafeHighCpuAndIoPriority(_backupService, PrintServiceLog);
                _systemOptimizer.ApplyMmcssGamingScheduler(_backupService, PrintServiceLog);
                _systemOptimizer.ActivateHighPerformancePowerPlan(_hwInfo, _backupService, PrintServiceLog);
                _systemOptimizer.PurgeStandbyMemorySafely(PrintServiceLog);
            });

            AnsiStyle.WriteInlineProgress(92, "Otimizando rede, Flush DNS e testando latencia...");
            await _networkOptimizer.ApplyNetworkOptimizationsAsync(_backupService, PrintServiceLog);
        }

        AnsiStyle.WriteInlineProgress(100, "Otimizacao concluida e snapshot protegido em original_state.json.");
        RefreshAuditSnapshot();
    }

    // ==================== [5] CLEAN CACHE ====================

    private async Task HandleCleanCacheAsync()
    {
        if (_cacheCleaner.IsRobloxCurrentlyRunning(out List<string> procs))
        {
            if (!PromptYesNo($"Roblox aberto ({string.Join(", ", procs)}). Fechar agora para limpar cache?"))
            {
                return;
            }
            await _cacheCleaner.CloseRunningInstancesGracefullyAsync(PrintServiceLog);
        }

        AnsiStyle.WriteInlineProgress(45, "Limpando caches temporarios e shaders DirectX/NVIDIA/AMD...");
        await _cacheCleaner.CleanSafeCachesAsync(PrintServiceLog);
        AnsiStyle.WriteInlineProgress(100, "Limpeza concluida com seguranca.");
        RefreshAuditSnapshot();
    }

    // ==================== [6] NETWORK ====================

    private async Task HandleNetworkOptimizationAsync()
    {
        AnsiStyle.WriteInlineProgress(35, "Executando benchmark de latencia e otimizacao de rede...");
        await _networkOptimizer.ApplyNetworkOptimizationsAsync(_backupService, PrintServiceLog);
        AnsiStyle.WriteInlineProgress(100, "Pilha de rede e cache DNS otimizados.");
        RefreshAuditSnapshot();
    }

    // ==================== [7] MEMORY & POWER ====================

    private async Task HandleMemoryAndPowerAsync()
    {
        AnsiStyle.WriteInlineProgress(40, "Configurando Plano de Energia Alto Desempenho...");
        await Task.Run(() => _systemOptimizer.ActivateHighPerformancePowerPlan(_hwInfo, _backupService, PrintServiceLog));

        AnsiStyle.WriteInlineProgress(80, "Liberando Standby List de memoria RAM via kernel...");
        await Task.Run(() => _systemOptimizer.PurgeStandbyMemorySafely(PrintServiceLog));

        AnsiStyle.WriteInlineProgress(100, "Memoria RAM e Energia otimizadas.");
        RefreshAuditSnapshot();
    }

    // ==================== [8] ADVANCED ====================

    private async Task HandleAdvancedMenuAsync()
    {
        RefreshAuditSnapshot();

        string rpTag = _createRestorePointOnFirstRun ? $"{AnsiStyle.Green}ativado{AnsiStyle.Reset}" : $"{AnsiStyle.Yellow}desativado{AnsiStyle.Reset}";
        string hagsTag = !_hwInfo.HagsSupported
            ? $"{AnsiStyle.Muted}nao suportado{AnsiStyle.Reset}"
            : (_hwInfo.HagsEnabled ? $"{AnsiStyle.Green}ativo no Windows{AnsiStyle.Reset}" : $"{AnsiStyle.Yellow}desativado no Windows{AnsiStyle.Reset}");

        var sb = new StringBuilder();
        sb.AppendLine($"  {AnsiStyle.Purple}:: Opcoes Avancadas & Backups ::{AnsiStyle.Reset}");
        sb.AppendLine($"  {AnsiStyle.Cyan}[1]{AnsiStyle.Reset} {AnsiStyle.White}Ponto de Restauracao automatico na 1a otimizacao :{AnsiStyle.Reset} {rpTag}");
        sb.AppendLine($"  {AnsiStyle.Cyan}[2]{AnsiStyle.Reset} {AnsiStyle.White}Alternar HAGS (Hardware GPU Scheduling)          :{AnsiStyle.Reset} {hagsTag}");
        sb.AppendLine($"  {AnsiStyle.Cyan}[3]{AnsiStyle.Reset} {AnsiStyle.White}Aplicar Preset Grafico Oficial Conservador (Qualidade 3/10 com backup .bak){AnsiStyle.Reset}");
        sb.AppendLine($"  {AnsiStyle.Cyan}[4]{AnsiStyle.Reset} {AnsiStyle.White}Criar Ponto de Restauracao do Windows agora{AnsiStyle.Reset}");
        sb.AppendLine($"  {AnsiStyle.Cyan}[5]{AnsiStyle.Reset} {AnsiStyle.White}Abrir pasta de Backups ({_backupService.BackupRootDirectory}){AnsiStyle.Reset}");
        sb.AppendLine($"  {AnsiStyle.Cyan}[q]{AnsiStyle.Reset} {AnsiStyle.Muted}Voltar{AnsiStyle.Reset}");
        AnsiStyle.WriteBuffered(sb);

        AnsiStyle.WriteGitBashPrompt(_userHost, ProjectPromptTag, "~/advanced");
        string sub = (Console.ReadLine() ?? string.Empty).Trim().ToLowerInvariant();

        switch (sub)
        {
            case "1":
                _createRestorePointOnFirstRun = !_createRestorePointOnFirstRun;
                PrintServiceLog(LogLevel.Info, $"Ponto de Restauracao automatico: {(_createRestorePointOnFirstRun ? "ATIVADO" : "DESATIVADO")}.");
                break;

            case "2":
                if (!_hwInfo.HagsSupported)
                {
                    PrintServiceLog(LogLevel.Warning, "HAGS nao suportado por esta GPU/SO.");
                    break;
                }
                bool nextHags = !_hwInfo.HagsEnabled;
                if (PromptYesNo($"Deseja {(nextHags ? "ATIVAR" : "DESATIVAR")} o HAGS (requer reinicio do Windows)?"))
                {
                    await Task.Run(() => _graphicsOptimizer.ConfigureHags(nextHags, _hwInfo, _backupService, PrintServiceLog));
                    RefreshAuditSnapshot();
                }
                break;

            case "3":
                var cfg = _clientPresetService.DetectClientConfiguration(_currentTarget);
                if (PromptYesNo($"Salvar backup .bak de GlobalBasicSettings_13.xml e aplicar qualidade oficial 3/10 (preservando Settings.json de {cfg.ClientLabel})?"))
                {
                    _clientPresetService.ApplyConservativeOfficialGraphicsPreset(_backupService, PrintServiceLog);
                }
                break;

            case "4":
                await _backupService.CreateWindowsRestorePointAsync(PrintServiceLog);
                break;

            case "5":
                try
                {
                    Directory.CreateDirectory(_backupService.BackupRootDirectory);
                    Process.Start(new ProcessStartInfo { FileName = _backupService.BackupRootDirectory, UseShellExecute = true });
                    PrintServiceLog(LogLevel.Success, $"Pasta aberta: {_backupService.BackupRootDirectory}");
                }
                catch (Exception ex)
                {
                    PrintServiceLog(LogLevel.Error, ex.Message);
                }
                break;
        }
    }

    // ==================== [9] ROLLBACK ====================

    private async Task HandleRollbackAsync()
    {
        BackupStateSnapshot? snap = _backupService.GetCurrentSnapshot();
        if (snap == null)
        {
            PrintServiceLog(LogLevel.Warning, "Nenhum snapshot original_state.json ativo encontrado. Nenhuma alteracao pendente para reverter.");
            return;
        }

        string plan = string.IsNullOrWhiteSpace(snap.OriginalPowerPlanGuid)
            ? "nao alterado"
            : $"{snap.OriginalPowerPlanName} ({snap.OriginalPowerPlanGuid})";

        PrintServiceLog(LogLevel.Info, $"Snapshot de {snap.CreatedAtUtc.ToLocalTime():dd/MM/yyyy HH:mm} ({snap.RegistryEntries.Count} chaves | energia original: {plan}).");
        if (!PromptYesNo("Confirmar reversao 100% fiel ao estado original do seu PC?"))
        {
            return;
        }

        await Task.Run(() => _backupService.RollbackAll(PrintServiceLog));
        RefreshAuditSnapshot();
    }

    // ==================== [U] GITHUB UPDATE ====================

    private async Task<bool> HandleGitHubUpdateAsync()
    {
        string localVer = GitHubUpdateService.GetLocalVersionString();
        PrintServiceLog(LogLevel.Info, $"Consultando repositorio oficial https://github.com/lonessalbert-sudo/ALBERT-FPS (versao local: v{localVer})...");

        AnsiStyle.WriteInlineProgress(15, "Verificando ultima release no GitHub...");
        GitHubReleaseCheckResult check = await _updateService.CheckForUpdatesAsync();
        AnsiStyle.ClearInlineProgress();

        if (!check.IsSuccess)
        {
            PrintServiceLog(LogLevel.Warning, check.Message);
            return false;
        }

        if (!check.IsUpdateAvailable)
        {
            PrintServiceLog(LogLevel.Success, check.Message);
            return false;
        }

        double mb = check.ExeSizeBytes > 0 ? check.ExeSizeBytes / (1024.0 * 1024.0) : 0;
        PrintServiceLog(LogLevel.Section, $"Nova versao disponivel: v{check.RemoteVersion} ({mb:F2} MB) — {check.ReleaseTitle}");

        GitHubUpdateApplyResult apply = await _updateService.DownloadAndApplyUpdateAsync(
            check,
            AnsiStyle.WriteInlineProgress,
            PrintServiceLog);

        AnsiStyle.ClearInlineProgress();

        if (!apply.IsSuccess)
        {
            PrintServiceLog(LogLevel.Error, apply.Message);
            return false;
        }

        PrintServiceLog(LogLevel.Success, $"Atualizado com sucesso para {apply.NewVersionText} (SHA-256 verificado)!");
        PrintServiceLog(LogLevel.Warning, "Reinicie SOMENTE este aplicativo/script para carregar a nova versao (NAO precisa reiniciar o computador).");

        if (PromptYesNo("Deseja reiniciar apenas o aplicativo ALBERT-FPS agora?"))
        {
            try
            {
                if (File.Exists(apply.UpdatedExecutablePath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = apply.UpdatedExecutablePath,
                        WorkingDirectory = Path.GetDirectoryName(apply.UpdatedExecutablePath) ?? AppContext.BaseDirectory,
                        UseShellExecute = true
                    });
                    return true;
                }
            }
            catch (Exception ex)
            {
                PrintServiceLog(LogLevel.Warning, $"Feche e abra o executavel manualmente ({ex.Message}).");
            }
        }

        return false;
    }
}
