<div align="center">

<img src="./ALBERT%20FPS.png" alt="ALBERT FPS Optimizer Official Emblem" width="148" />

# ⚡ ALBERT FPS Optimizer `v4.1.0`

**Terminal CLI 3D Acelerado por GPU para Otimização Segura de FPS, Frame-Time e Input Lag no Roblox**  
Compatível com **Roblox Oficial**, **Corestrap**, **Bloxstrap** e **Fishstrap** no **Windows 10 & Windows 11 (x64)**

[![Versão Atual](https://img.shields.io/badge/Vers%C3%A3o-v4.1.0-9333EA?style=for-the-badge)](https://github.com/lonessalbert-sudo/ALBERT-FPS/releases)
[![Plataforma](https://img.shields.io/badge/Windows-10%20%7C%2011%20(x64)-8B5CF6?style=for-the-badge)](https://github.com/lonessalbert-sudo/ALBERT-FPS)
[![Engine](https://img.shields.io/badge/.NET%208-WPF%203D%20CLI-22D3EE?style=for-the-badge)](./src/AlbertFpsOptimizer)
[![Segurança](https://img.shields.io/badge/Anti--Ban-100%25%20Zero%20Risk-22C55E?style=for-the-badge)](./SECURITY.md)
[![Licença MIT](https://img.shields.io/badge/Licen%C3%A7a-MIT-C084FC?style=for-the-badge)](./LICENSE)

[📥 Baixar Executável Oficial (Releases)](https://github.com/lonessalbert-sudo/ALBERT-FPS/releases/latest) • [📜 Histórico de Versões (`CHANGELOG.md`)](./CHANGELOG.md) • [🛡️ Segurança & Hash (`SECURITY.md`)](./SECURITY.md)

</div>

---

## 🖥️ Visão Geral & Demonstração Visual da Interface CLI 3D

O **ALBERT FPS Optimizer** combina a agilidade de um **Terminal CLI controlado por teclado (`[0-9]` / `[U]`) e mouse** com uma cena **DirectX 3D nativa (`Viewport3D`)** — incluindo tela de carregamento *Splash 3D* com emblema oficial, cristal octaédrico facetado e grade wireframe em perspectiva que **pausa 100% da renderização e dos timers (`0,0% de CPU/GPU`)** automaticamente quando minimizado ou durante a partida.

```text
>_ ALBERT PRO OPTIMIZER // ROBLOX & STRAP 3D CLI v4.1.0         [MODO ADMIN ATIVO] [3D: ATIVO] [PING: 18 ms]
┌──────────────────────────────────────────────────────────────────────────────────────────────────────────┐
│   █████╗  ██╗      ██████╗  ███████╗ ██████╗  ████████╗   :: TELEMETRIA DO SISTEMA ::                    │
│  ██╔══██╗ ██║      ██╔══██╗ ██╔════╝ ██╔══██╗ ╚══██╔══╝   CPU : Processador Detectado                    │
│  ███████║ ██║      ██████╔╝ █████╗   ██████╔╝    ██║      GPU : GPU Dedicada DirectX                     │
│  ██╔══██║ ██║      ██╔══██╗ ██╔══╝   ██╔══██╗    ██║      RAM : Livres / Total GB                        │
│  ██║  ██║ ███████╗ ██████╔╝ ███████╗ ██║  ██║    ██║      SO  : 8/8 Otimiz. | Snapshot Ativo             │
│  ╚═╝  ╚═╝ ╚══════╝ ╚═════╝  ╚══════╝ ╚═╝  ╚═╝    ╚═╝                                                     │
│  Arquivo Alvo : [Corestrap] C:\Users\...\Versions\version-xxxx\RobloxPlayerBeta.exe                      │
│  Integridade  : [SEGURO] Assinatura Authenticode Valida (Roblox Corporation)                             │
└──────────────────────────────────────────────────────────────────────────────────────────────────────────┘
+-------------------------------- MENU PRINCIPAL CLI (USE TECLAS [0-9 / U], SETAS OU CLIQUE) --------------+
  [1]  Selecionar Arquivo do Roblox       (Abrir Explorador / Trocar Cliente + Escanear Alvo)
  [2]  Escanear & Auditar Alvo Atual      (Checar GPU, FSO, CPU, MMCSS, DVR, Rede, HAGS e Cache)
› [3]  Otimizacao Completa Competitiva    (Recomendado: Max FPS + Baixo Input Lag + Backup Auto)
  [4]  Otimizacao Equilibrada Segura      (Uso Diario: Cache + GPU + Sem FSO + Game Mode/DVR Off)
  [5]  Limpeza Segura de Cache & Shaders  (Logs, HTTP, Temp, DirectX/NVIDIA/AMD - Preserva Login)
  [6]  Otimizacao de Rede & Latencia      (Flush DNS + Sem Network Throttling + Ping Antes/Depois)
  [7]  Turbo Memoria RAM & Energia        (Liberar RAM Standby via Kernel + Plano Alto Desempenho)
  [8]  Configuracoes Avancadas CLI        (HAGS GPU, Ponto de Restauracao, Preset Oficial e Backup)
  [9]  Reverter Tudo (Rollback 100% Fiel) (Restaurar Snapshot Exato original_state.json + Energia)
  [U]  Atualizar ALBERT FPS (GitHub Sync) (Buscar & Baixar Nova Versao Oficial em Tempo Real)
  [0]  Sair                               (Encerrar Terminal ALBERT FPS Optimizer)
+----------------------------------------------------------------------------------------------------------+
albert@optimizer [MENU] >> Escolha uma opcao [0-9 / U] (ou Setas + Enter): █
```

> **Nota sobre ativos visuais:** A identidade oficial em alta resolução está incluída na raiz do repositório em [`ALBERT FPS.png`](./ALBERT%20FPS.png) e [`ALBERT FPS.ico`](./ALBERT%20FPS.ico).

---

## 🔄 Atualização Sincronizada em Tempo Real (`Tecla [U]`)

Não é necessário desinstalar ou baixar instaladores manualmente a cada nova versão:

1. No menu principal da CLI, pressione a tecla **`U`** (ou clique em `[U] Atualizar ALBERT FPS (GitHub Sync)`).
2. O aplicativo consulta em tempo real a API pública oficial (`lonessalbert-sudo/ALBERT-FPS/releases/latest`) e compara sua versão local com a última versão publicada.
3. Havendo atualização disponível:
   - Exibe barra de progresso real em streaming (`MB baixados / MB totais`).
   - Verifica o cabeçalho binário Windows PE (`MZ`) e valida o hash criptográfico **`SHA-256`** contra o manifesto oficial `SHA256SUMS.txt` antes de tocar no seu arquivo atual.
   - Realiza a **substituição atômica segura** do executável em uso no Windows (mantendo seus backups e configurações 100% intactos).
4. Ao finalizar, basta **fechar e abrir novamente apenas o aplicativo** (ou pressionar **`[R]`** na própria CLI) para iniciar já na nova versão — **sem precisar reiniciar o computador**.

---

## 🚀 Principais Módulos de Desempenho (100% Seguros)

| Módulo | O que faz na prática | Impacto Real |
| :--- | :--- | :--- |
| **Pipeline DirectX & DWM** (`GraphicsOptimizerService`) | Força `GpuPreference=2;` (Alto Desempenho), desativa *Fullscreen Optimizations (FSO)* + `HIGHDPIAWARE`, ativa *Windows Game Mode* e desativa gravação oculta *Xbox GameDVR / AppCapture*. | **+FPS / -Input Lag / -Micro-Stutters** |
| **Agendador CPU, MMCSS & RAM** (`SystemOptimizerService`) | Configura prioridade Alta segura (`CpuPriorityClass=3` e `IoPriority=3`), prioriza `MMCSS\Tasks\Games` (`GPU Priority=8`), ativa plano *Alto Desempenho* (com aviso de bateria em notebooks) e purga a *Standby List* de RAM via kernel. | **Estabilidade de 1% Low FPS** |
| **Limpeza Seletiva de Cache** (`CacheCleanerService`) | Calcula os MB liberados em `%TEMP%\Roblox`, logs/downloads temporários de Roblox/Corestrap/Bloxstrap/Fishstrap e caches de shaders `D3DSCache`, `NVIDIA DXCache/GLCache` e `AMD DxCache`. | **Carregamento Limpo sem Travamentos** |
| **Rede & Estabilidade de Ping** (`NetworkOptimizerService`) | Desativa `NetworkThrottlingIndex` (`0xffffffff`), ajusta `SystemResponsiveness=10`, executa `ipconfig /flushdns` e mede latência/jitter real contra `apis.roblox.com` antes e depois. | **Menor Jitter de Rede** |
| **Validador Authenticode** (`ExecutableValidatorService`) | Verifica via Win32 `WinVerifyTrust` + Certificado X.509 se o `RobloxPlayerBeta.exe` selecionado é assinado oficialmente pela **Roblox Corporation**. | **Proteção Antimalware** |

---

## 🛡️ Política Estrita Anti-Ban & Integridade do Windows

Para garantir risco **ZERO** à sua conta do Roblox e ao seu sistema operacional, o **ALBERT FPS Optimizer JAMAIS**:
- ❌ Modifica bytes do `RobloxPlayerBeta.exe`, injeta DLLs ou lê/escreve na memória do processo do jogo.
- ❌ Interfere no anti-cheat oficial **Hyperion / Byfron** ou aplica *Fast Flags (FFlags)* de vantagem competitiva ilegal.
- ❌ Desativa Windows Defender, Firewall, Windows Update, UAC ou serviços críticos do Windows.
- ❌ Usa prioridade `Realtime` (que trava mouse/teclado/áudio) ou apaga logins, `Versions`, `LocalStorage`, `Settings.json` e `Mods`.

---

## ⏪ Backup Automático (`original_state.json`) e Rollback 100% Fiel

Antes de alterar qualquer chave pela primeira vez, o `BackupManagerService` cria um snapshot completo em `%LOCALAPPDATA%\AlbertFPSOptimizer\Backups\`:
- **`original_state.json` + exportações `.reg`:** Registra o estado prévio exato de todas as chaves de Registro e o GUID original do Plano de Energia do usuário.
- **Ponto de Restauração do Windows:** Opcional com 1 clique antes da primeira otimização completa.
- **Tecla `[9]` (Reverter Tudo):** Restaura cada chave ao seu valor original exato (removendo chaves que não existiam antes) e devolve o seu plano de energia original.

---

## 💻 Requisitos & Como Usar

- **Sistema:** Windows 10 (64-bit, 1903+) ou Windows 11 (64-bit) com confirmação UAC de Administrador.
- **Execução Direta (Recomendado):**
  1. Baixe `ALBERT_FPS_Optimizer.exe` na aba [**Releases Oficiais**](https://github.com/lonessalbert-sudo/ALBERT-FPS/releases/latest) (caso utilize a edição compacta *Framework-Dependent*, tenha o [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/8.0) instalado).
  2. Execute `ALBERT_FPS_Optimizer.exe` (ou `Iniciar_ALBERT_FPS.bat` se baixou o repositório completo).

### Compilando a partir do Código-Fonte (Auditoria Independente)
Com o [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) instalado:

```powershell
# Compilar solução completa (0 erros / 0 avisos)
dotnet build .\AlbertFpsOptimizer.sln -c Release

# Gerar executável oficial em release\win-x64\ALBERT_FPS_Optimizer.exe + SHA256SUMS.txt
.\build_release.ps1
```

---

## 📜 Histórico de Versões e Documentação Complementar

- **[`CHANGELOG.md`](./CHANGELOG.md):** Registro cronológico detalhado de todas as versões e melhorias do projeto.
- **[`SECURITY.md`](./SECURITY.md):** Detalhamento das chaves de Registro, motivo do UAC e instruções de verificação de integridade `SHA-256`.
- **[`LICENSE`](./LICENSE):** Distribuído sob a **Licença MIT** — Copyright (c) 2026 **Albert de Jesus Lima**.
