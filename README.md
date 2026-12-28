# ⚡ ALBERT FPS Optimizer v4.0 — Roblox & Strap Pro

Utilitário nativo em **C# (.NET 8 / WPF)** de código aberto, 100% auditável e defensivo, projetado para maximizar o **FPS**, estabilizar o **frame-time (1% Low)** e reduzir o **input lag** no **Roblox** (cliente oficial, **Corestrap**, **Bloxstrap** e **Fishstrap**) em computadores Windows 10 e Windows 11.

![Licença MIT](https://img.shields.io/badge/Licen%C3%A7a-MIT-9333EA)
![Plataforma](https://img.shields.io/badge/Windows-10%20%7C%2011%20(x64)-8B5CF6)
![Stack](https://img.shields.io/badge/.NET%208-WPF%20DirectX%203D-22C55E)
![Anti-Ban](https://img.shields.io/badge/Seguran%C3%A7a-100%25%20Zero%20Ban%20Risk-22C55E)

---

## 🎯 O que o ALBERT FPS Optimizer FAZ

Todas as otimizações atuam estritamente nas camadas legítimas e documentadas do **Sistema Operacional Windows**, **DirectX** e **limpeza seletiva de caches**:

1. **Pipeline Gráfico DirectX & Redução de Input Lag (`GraphicsOptimizerService`)**
   - Vincula o `RobloxPlayerBeta.exe` selecionado à **GPU de Alto Desempenho** (`GpuPreference=2;`).
   - Desativa as **Otimizações de Tela Cheia (FSO)** e habilita `HIGHDPIAWARE` para eliminar latência adicional de composição do DWM.
   - Ativa o **Modo de Jogo do Windows** e desativa gravações ocultas em segundo plano do **Xbox GameDVR / AppCapture** (liberando VRAM e reduzindo micro-stutters).
   - Detecta suporte a **HAGS** (*Hardware-Accelerated GPU Scheduling*) com opção transparente e reversível.

2. **Agendador de CPU, Memória e Energia (`SystemOptimizerService`)**
   - Configura prioridade de CPU e I/O em nível **Alto (`3`)** via `PerfOptions` (mantendo periféricos e áudio 100% estáveis).
   - Prioriza o agendador multimídia **MMCSS (`Tasks\Games`)** (`GPU Priority=8`, `Priority=6`, `Scheduling Category=High`).
   - Ativa o plano de energia **Alto Desempenho** preservando o GUID exato do plano anterior do usuário e exibindo alerta inteligente em notebooks operando na bateria.
   - Libera memória RAM em espera (*Standby List*) via chamada segura de kernel sem fechar nenhum processo do Windows.

3. **Limpeza Segura de Cache e Shaders (`CacheCleanerService`)**
   - Calcula e exibe quantos MB foram liberados em `%TEMP%\Roblox`, logs/downloads temporários do Roblox/Corestrap/Bloxstrap/Fishstrap e caches de shaders `D3DSCache`, `NVIDIA DXCache/GLCache` e `AMD DxCache`.
   - Solicita confirmação antes de encerrar graciosamente o Roblox caso esteja aberto.

4. **Estabilidade de Rede e Latência (`NetworkOptimizerService`)**
   - Desativa o limitador multimídia de pacotes (`NetworkThrottlingIndex = 0xffffffff`) e ajusta `SystemResponsiveness = 10` (seguro para Discord e áudio).
   - Executa `ipconfig /flushdns` e mede a latência real (ms e jitter) com os servidores do Roblox antes e depois.

5. **Validação Criptográfica & Terminal CLI 3D Animado**
   - Mantém a tela Welcome/Splash 3D animada e abre um **Terminal CLI 3D** inspirado no clássico `Roblox.bat` (com navegação instantânea por teclas `[0-9]`, setas ou clique, barras de progresso ASCII neon, scanner colorido `[OTIMIZADO]`/`[PENDENTE]` e prompt `albert@optimizer >> █`).
   - Verifica a assinatura digital **Authenticode (`WinVerifyTrust` + Certificado X.509)** do `RobloxPlayerBeta.exe`, confirmando se o binário é assinado pela **Roblox Corporation**.
   - Aceleração `Viewport3D` (cristal 3D + grade cyber em perspectiva) que acelera durante otimizações e **pausa 100% das animações e timers automaticamente** ao minimizar ou focar no jogo (**0,0% de uso de CPU/GPU** durante a partida).

---

## 🛡️ O que o aplicativo NÃO FAZ (Política Estrita Anti-Ban & Segurança)

Para garantir risco **ZERO** à sua conta do Roblox e à integridade do seu Windows, este software **JAMAIS**:
- ❌ Modifica bytes do `RobloxPlayerBeta.exe`, injeta DLLs ou lê/escreve na memória do jogo.
- ❌ Interfere no anti-cheat oficial **Hyperion / Byfron**.
- ❌ Injeta *Fast Flags (FFlags)* ilegais ou que concedam vantagem competitiva desleal (hitbox, wallhack, remoção de neblina de gameplay, etc.).
- ❌ Desativa Windows Defender, Firewall, Windows Update, UAC ou serviços essenciais do sistema.
- ❌ Define prioridade de CPU como `Realtime` (que causa travamentos de mouse, teclado e áudio).
- ❌ Apaga suas pastas `Versions`, `LocalStorage`, `Settings.json`, `Mods`, ícones personalizados ou sessões de login.
- ❌ Usa empacotadores "Bat-to-Exe" (que geram falsos positivos em antivírus).

---

## 💻 Requisitos do Sistema

- **Sistema Operacional:** Windows 10 (64-bit, versão 1903+) ou Windows 11 (64-bit).
- **Permissão:** Administrador via prompt oficial UAC do Windows (necessário para configurar MMCSS, `PerfOptions`, planos de energia e ponto de restauração).
- **Runtime:**
  - *Versão Compacta (`Framework-Dependent`):* [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0).
  - *Versão Completa (`Self-Contained`):* Nenhum pré-requisito adicional — basta abrir o `ALBERT_FPS_Optimizer.exe`.

---

## ⏪ Como Funciona o Backup Automático e a Reversão 100% Fiel

Antes de modificar **qualquer** chave de registro ou plano de energia pela primeira vez, o `BackupManagerService` grava um snapshot completo em:

```text
%LOCALAPPDATA%\AlbertFPSOptimizer\Backups\
 ├── original_state.json   (Valores, tipos e estado prévio exato + GUID original do plano de energia)
 ├── RegExports\*.reg      (Exportações legíveis .reg de redundância)
 └── History\              (Histórico auditável de reversões anteriores)
```

- **Ponto de Restauração do Windows:** Opcional com 1 clique (ativado por padrão antes da primeira otimização completa), com fallback seguro caso a Proteção do Sistema esteja desativada no disco.
- **Reverter Tudo (1 Clique):** Ao clicar em **"↺ Reverter Tudo / Restaurar Backup"**, o aplicativo lê `original_state.json`, devolve cada chave ao seu valor original exato (removendo chaves que não existiam antes) e restaura o seu plano de energia original.

---

## 🛠️ Como Compilar a partir do Código-Fonte (Auditoria Pública)

Qualquer usuário ou pesquisador de segurança pode inspecionar o código C# em `src/AlbertFpsOptimizer/` e gerar seu próprio executável verificável:

### Pré-requisito de compilação
- [.NET 8 SDK (8.0+)](https://dotnet.microsoft.com/download/dotnet/8.0)

### Opção 1: Inicializador Rápido ou Script Oficial de Release
Para abrir o aplicativo (compilando automaticamente caso necessário), execute:

```bat
Iniciar_ALBERT_FPS.bat
:: Opcional — criar atalho na Área de Trabalho com o ícone oficial ALBERT FPS.ico:
Iniciar_ALBERT_FPS.bat --shortcut
```

Para gerar o pacote de release + `SHA256SUMS.txt` via PowerShell:
```powershell
.\build_release.ps1
# Para gerar também a edição standalone (Self-Contained sem precisar instalar .NET):
.\build_release.ps1 -IncludeSelfContained
```

### Opção 2: Compilação manual via CLI do .NET
```powershell
dotnet build .\AlbertFpsOptimizer.sln -c Release

dotnet publish .\src\AlbertFpsOptimizer\AlbertFpsOptimizer.csproj `
  -c Release `
  -r win-x64 `
  --self-contained false `
  /p:PublishSingleFile=true `
  -o .\release\win-x64-slim
```

---

## 📄 Licença

Distribuído sob a **Licença MIT** — Copyright (c) 2026 **Albert de Jesus Lima**. Consulte o arquivo [LICENSE](./LICENSE) para mais detalhes.
