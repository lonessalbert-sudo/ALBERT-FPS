# 📜 Changelog — ALBERT FPS Optimizer

Todas as alterações notáveis deste projeto são documentadas neste arquivo em ordem cronológica reversa.  
O formato baseia-se em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/) e o projeto adota [Versionamento Semântico](https://semver.org/lang/pt-BR/).

---

## [4.2.0] - 2026-12-29

### Adicionado
- **Console Nativo Estilo Minimalista Git Bash (`ConsoleHostInterop.cs`, `AnsiStyle.cs`, `GitBashCliShell.cs`, `Program.cs`):**
  - Conversão integral da interface para aplicação Console nativa do Windows (`<OutputType>Exe</OutputType>`, subsistema PE `WINDOWS_CUI`) com renderização ANSI/VT100 fluida sem flickering, UTF-8 sem BOM e encerramento limpo de estado de cores (`Console.CancelKeyPress` / `ProcessExit`).
  - Fidelidade visual ao terminal Git Bash escuro no Windows 10/11: fundo preto sólido `#000000` (via `SetConsoleScreenBufferInfoEx` em `conhost.exe` e `OSC 11` no Windows Terminal), barra de título escura DWM (`DwmSetWindowAttribute`), título `ALBERT-FPS:/c/Users/<usuario>` e prompt `usuario@HOST ALBERT-FPS ~` seguido por `$ `.
  - Integração nativa do ícone oficial `ALBERT FPS.ico` no cabeçalho PE (`<ApplicationIcon>`) e aplicação dinâmica à janela do console via `ExtractIconExW` + `WM_SETICON`.
  - Seletor nativo de arquivos do Windows Explorer via Win32 `GetOpenFileNameW` (`comdlg32.dll`) em thread STA, eliminando qualquer dependência de frameworks GUI.

### Removido
- Remoção completa da camada gráfica desktop WPF (`UseWPF`, `App.xaml`, `Views/` e modelos exclusivos de data-binding visual), reduzindo drasticamente o tamanho do binário e o consumo de memória.

---

## [4.1.0] - 2026-12-28

### Adicionado
- **Auto-Updater em Tempo Real na CLI (`Tecla [U]` — `GitHubUpdateService.cs`):**
  - Consulta direta à API pública oficial do repositório (`https://api.github.com/repos/lonessalbert-sudo/ALBERT-FPS/releases/latest`) comparando a versão local instalada com a última release publicada.
  - Download em streaming com barra de progresso real na CLI (`MB recebidos / MB totais`) e aceleração visual 3D sincronizada.
  - Validação de segurança pré-aplicação: verificação estrita de origem HTTPS oficial do repositório, checagem do cabeçalho executável Windows PE (`MZ`) e autenticação criptográfica `SHA-256` contra o manifesto `SHA256SUMS.txt`.
  - Substituição atômica segura do executável em uso no Windows (`NTFS In-Use Rename` com rollback imediato em caso de falha e limpeza automática de `.old` na próxima abertura em `App.xaml.cs`), exigindo reiniciar **somente o aplicativo** (com atalho rápido `[R]` na CLI, sem reiniciar o PC).
- **`CHANGELOG.md`:** Criação do histórico cronológico oficial de versões sincronizado com o código e o `README.md`.

### Alterado
- **`MainWindow.xaml` e `MainWindow.xaml.cs`:** Inclusão da opção `[U] Atualizar ALBERT FPS (GitHub Sync)` no Menu Principal da CLI (acessível via tecla `U`, setas + `Enter` ou clique) e sincronização dinâmica da versão `v4.1.0` na barra superior do terminal.
- **`AlbertFpsOptimizer.csproj`, `app.manifest`, `SplashWindow.xaml` e `build_release.ps1`:** Atualização sincronizada dos metadados de versão para `4.1.0` (`4.1.0.0`).
- **`README.md`:** Reformulação visual e técnica da página pública do projeto com demonstração real do Terminal CLI 3D, tabela de módulos de desempenho, guia de atualização em tempo real `[U]` e referências diretas ao `CHANGELOG.md` e `SECURITY.md`.

---

## [4.0.0] - 2026-12-28

### Adicionado
- **Migração Completa para Executável Nativo C# (.NET 8 / WPF 3D CLI):**
  - Tela de boas-vindas animada em 3D (`SplashWindow`) com `Viewport3D` nativo (`Emblem3DControl`), ícone oficial embutido (`ALBERT FPS.ico`), identidade visual (`ALBERT FPS.png`) e manifesto UAC nativo (`app.manifest`).
  - Terminal CLI 3D interativo (`MainWindow` + `CyberGrid3DControl`) inspirado no fluxo clássico por teclado `[0-9]`, com pausa automática de 100% da renderização 3D e timers em segundo plano (`0,0%` de uso de CPU/GPU durante o jogo).
- **Validação Criptográfica Authenticode (`ExecutableValidatorService.cs`):** Verificação via Win32 `WinVerifyTrust` + Certificado X.509 garantindo que o `RobloxPlayerBeta.exe` selecionado pertence à **Roblox Corporation**.
- **Descoberta Dinâmica Multi-Launcher (`HardwareDetectionService.cs`):** Remoção de caminhos fixos e detecção automática em `%LOCALAPPDATA%` para **Roblox Oficial**, **Corestrap**, **Bloxstrap** e **Fishstrap**, além de telemetria de CPU, GPU, RAM, HAGS e bateria em notebooks.
- **Backup & Rollback 100% Fiel (`BackupManagerService.cs`):** Captura automática do estado prévio real em `%LOCALAPPDATA%\AlbertFPSOptimizer\Backups\original_state.json`, exportações redundantes `.reg` e criação opcional de Ponto de Restauração do Windows (`Checkpoint-Computer`).
- **Motores Seguros de Otimização (`Zero Ban Risk`):**
  - `GraphicsOptimizerService.cs` (DirectX `GpuPreference=2;`, FSO desativado + `HIGHDPIAWARE`, Game Mode ativo, Xbox GameDVR/AppCapture desativados e suporte opcional a HAGS).
  - `SystemOptimizerService.cs` (`PerfOptions` CPU/I/O em nível Alto `3` seguro, perfil `MMCSS\Tasks\Games`, Plano Alto Desempenho preservando o GUID original e limpeza segura da *Standby List* de RAM via `NtSetSystemInformation`).
  - `CacheCleanerService.cs` (cálculo real de MB liberados em caches temporários e shaders DirectX/NVIDIA/AMD com preservação estrita de logins, `Versions`, `LocalStorage`, `Settings.json` e `Mods`).
  - `NetworkOptimizerService.cs` (`NetworkThrottlingIndex` off, `SystemResponsiveness=10`, Flush DNS e medição real de ping/jitter contra `apis.roblox.com`).
  - `ClientPresetService.cs` e `AuditScannerService.cs`.
- **Pacote de Distribuição Pública:** Inclusão de `LICENSE` (MIT), `SECURITY.md`, `build_release.ps1` (com geração automática de `SHA256SUMS.txt`), `Iniciar_ALBERT_FPS.bat` e `.gitignore`.

### Removido
- Remoção do script legado `Roblox.bat` (substituído pelo executável nativo auditável `ALBERT_FPS_Optimizer.exe` e inicializador limpo `Iniciar_ALBERT_FPS.bat`).

---

## [3.0.0] - 2026-12-27

### Adicionado
- Versão inicial em script Batch (`Roblox.bat`) com menu CLI ANSI para seleção do `RobloxPlayerBeta.exe`, scanner básico de registro, limpeza de pastas temporárias e ajustes iniciais de GPU/rede.
