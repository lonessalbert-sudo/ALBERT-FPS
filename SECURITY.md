# 🛡️ Política de Segurança e Transparência (`SECURITY.md`)

O **ALBERT FPS Optimizer** foi projetado seguindo princípios de **Segurança Defensiva**, **Mínimo Privilégio Necessário** e **Auditabilidade Total**. Este documento detalha por que permissões administrativas são solicitadas, quais recursos do Windows são acessados e como validar a autenticidade do executável.

---

## 1. Por que o Windows solicita confirmação UAC (`requireAdministrator`)?

O aplicativo inclui um manifesto nativo padrão da Microsoft (`src/AlbertFpsOptimizer/app.manifest`) com:

```xml
<requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
```

Essa elevação oficial via **UAC (User Account Control)** é estritamente necessária para realizar quatro operações legítimas do Windows que residem em `HKEY_LOCAL_MACHINE` (`HKLM`) ou APIs administrativas:

1. **Agendador Multimídia MMCSS (`HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile`)**: Priorização da fila `Tasks\Games`, ajuste de `SystemResponsiveness` (`10`) e desativação do `NetworkThrottlingIndex`.
2. **Prioridade Alta Segura de Processo (`HKLM\...\Image File Execution Options\RobloxPlayerBeta.exe\PerfOptions`)**: Configuração de `CpuPriorityClass=3` (Alta, nunca `Realtime`) e `IoPriority=3`.
3. **Política do Xbox GameDVR e HAGS Opcional**: Leitura/escrita controlada em `HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR` e `GraphicsDrivers\HwSchMode`.
4. **Ponto de Restauração do Windows e Memória Standby**: Execução opcional de `Checkpoint-Computer` e purga segura da lista de páginas em espera (`SeProfileSingleProcessPrivilege`) sem encerrar processos do sistema.

> **Garantia de Isolamento:** O atributo `uiAccess="false"` garante que o aplicativo não intercepta janelas privilegiadas do Windows nem injeta ganchos de teclado/mouse.

---

## 2. Escopo Exato de Alterações e Dados Intocados

| Recurso | Ação Realizada | Backup / Reversão |
| :--- | :--- | :--- |
| `HKCU\Software\Microsoft\DirectX\UserGpuPreferences` | Define `GpuPreference=2;` para o `RobloxPlayerBeta.exe` | Salvo em `original_state.json` + `.reg` |
| `HKCU\...\AppCompatFlags\Layers` | Define `~ DISABLEDXMAXIMIZEDWINDOWEDMODE HIGHDPIAWARE` | Salvo em `original_state.json` + `.reg` |
| `HKCU\Software\Microsoft\GameBar` e `GameConfigStore` | Ativa Game Mode e desativa captura de fundo GameDVR | Salvo em `original_state.json` + `.reg` |
| `HKLM\...\Image File Execution Options\RobloxPlayerBeta.exe\PerfOptions` | Define prioridade Alta (`3`) de CPU e I/O | Salvo e removido caso não existisse |
| `HKLM\...\Multimedia\SystemProfile` e `Tasks\Games` | Prioriza threads de jogos e remove throttling multimídia | Salvo em `original_state.json` + `.reg` |
| Planos de Energia (`powercfg`) | Ativa Alto Desempenho salvando o GUID original | Restaura o GUID exato original |
| Caches Temporários (`%TEMP%\Roblox`, `logs`, `http`, Shaders) | Remove apenas arquivos temporários/shaders antigos | Logins, `Versions`, `Settings.json` e `Mods` intocados |

**Nenhum dado pessoal, cookie de sessão (`.ROBLOSECURITY`), telemetria ou informação da máquina é transmitido para servidores externos.** O único tráfego de rede realizado pelo app é o teste local de latência (ping ICMP / handshake TCP na porta 443) diretamente contra `apis.roblox.com` para medir seu ping.

---

## 3. Validação Authenticode do `RobloxPlayerBeta.exe`

Ao detectar ou selecionar manualmente o executável do jogo, o serviço `ExecutableValidatorService` executa duas verificações nativas:
1. **Filtro de Nome Estrito:** Recusa qualquer executável cujo nome não seja `RobloxPlayerBeta.exe`.
2. **Cadeia Criptográfica Win32 (`WinVerifyTrust` + `X509Certificate2`):** Valida a assinatura digital Authenticode do binário e verifica se o certificado foi emitido para **`Roblox Corporation`**, alertando imediatamente caso o binário não esteja assinado ou tenha sido adulterado.

---

## 4. Como Verificar a Integridade (Hash SHA-256) do Executável

Todo pacote gerado pelo script `build_release.ps1` / `build_release.bat` produz um arquivo `SHA256SUMS.txt`. Antes de executar uma release baixada do GitHub, confira o hash SHA-256 no PowerShell:

```powershell
Get-FileHash .\ALBERT_FPS_Optimizer.exe -Algorithm SHA256
```

Ou no Prompt de Comando (`cmd.exe`):

```bat
certutil -hashfile ALBERT_FPS_Optimizer.exe SHA256
```

Compare o valor `Hash` exibido no terminal com a linha correspondente em `SHA256SUMS.txt`. Os dois códigos hexadecimais devem ser **idênticos**.

---

## 5. Reportando Vulnerabilidades

Caso encontre qualquer bug ou vulnerabilidade de segurança, abra uma *Issue* detalhada no repositório oficial ou entre em contato diretamente com o mantenedor (**Albert de Jesus Lima**) descrevendo os passos para reprodução e a versão do Windows utilizada.
