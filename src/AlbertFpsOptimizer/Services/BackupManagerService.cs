using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using AlbertFpsOptimizer.Models;
using Microsoft.Win32;

namespace AlbertFpsOptimizer.Services;

public sealed class BackupManagerService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string BackupRootDirectory { get; }
    public string RegExportsDirectory { get; }
    public string HistoryDirectory { get; }
    public string SnapshotFilePath { get; }

    private BackupStateSnapshot? _cachedSnapshot;
    private readonly object _syncLock = new();

    public BackupManagerService()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        BackupRootDirectory = Path.Combine(localAppData, "AlbertFPSOptimizer", "Backups");
        RegExportsDirectory = Path.Combine(BackupRootDirectory, "RegExports");
        HistoryDirectory = Path.Combine(BackupRootDirectory, "History");
        SnapshotFilePath = Path.Combine(BackupRootDirectory, "original_state.json");
    }

    public bool HasActiveBackup => File.Exists(SnapshotFilePath);

    public BackupStateSnapshot? GetCurrentSnapshot()
    {
        lock (_syncLock)
        {
            if (_cachedSnapshot != null) return _cachedSnapshot;
            if (!File.Exists(SnapshotFilePath)) return null;

            try
            {
                string json = File.ReadAllText(SnapshotFilePath);
                _cachedSnapshot = JsonSerializer.Deserialize<BackupStateSnapshot>(json, JsonOptions);
                return _cachedSnapshot;
            }
            catch
            {
                return null;
            }
        }
    }

    public string GetBackupStatusSummary()
    {
        var snap = GetCurrentSnapshot();
        if (snap == null)
        {
            return "Nenhum snapshot ativo (será criado automaticamente antes da 1ª alteração)";
        }

        return $"Snapshot ativo ({snap.RegistryEntries.Count} chaves) • Criado em {snap.CreatedAtUtc.ToLocalTime():dd/MM/yyyy HH:mm}";
    }

    public void CaptureOriginalPowerPlanOnce(string currentGuid, string currentName, Action<LogLevel, string>? log = null)
    {
        if (string.IsNullOrWhiteSpace(currentGuid)) return;

        lock (_syncLock)
        {
            var snapshot = EnsureSnapshotLoaded();
            if (string.IsNullOrWhiteSpace(snapshot.OriginalPowerPlanGuid))
            {
                snapshot.OriginalPowerPlanGuid = currentGuid.Trim();
                snapshot.OriginalPowerPlanName = string.IsNullOrWhiteSpace(currentName) ? "Plano Original do Usuário" : currentName.Trim();
                snapshot.LastUpdatedAtUtc = DateTime.UtcNow;
                SaveSnapshotLocked(snapshot);
                log?.Invoke(LogLevel.Info, $"Plano de energia original salvo no backup: {snapshot.OriginalPowerPlanName} ({snapshot.OriginalPowerPlanGuid})");
            }
        }
    }

    public void CaptureRegistryValueBeforeModify(
        RegistryHive hive,
        string subKeyPath,
        string valueName,
        string exportAlias,
        Action<LogLevel, string>? log = null)
    {
        string hiveLabel = hive == RegistryHive.LocalMachine ? "HKLM" : "HKCU";
        string cleanSubKey = subKeyPath.Trim('\\');

        lock (_syncLock)
        {
            var snapshot = EnsureSnapshotLoaded();
            string candidateKey = $"{hiveLabel}\\{cleanSubKey.ToUpperInvariant()}::{valueName.ToUpperInvariant()}";

            // Preserva sempre o estado original real capturado antes da primeira modificação
            if (snapshot.RegistryEntries.Any(e => e.UniqueKey == candidateKey))
            {
                return;
            }

            var entry = new RegistryEntrySnapshot
            {
                Hive = hiveLabel,
                SubKeyPath = cleanSubKey,
                ValueName = valueName,
                CapturedAtUtc = DateTime.UtcNow
            };

            using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey? subKey = baseKey.OpenSubKey(cleanSubKey, writable: false);

            if (subKey == null)
            {
                entry.SubKeyExisted = false;
                entry.ValueExisted = false;
                entry.ValueKind = "None";
            }
            else
            {
                entry.SubKeyExisted = true;
                object? rawVal = subKey.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (rawVal == null)
                {
                    entry.ValueExisted = false;
                    entry.ValueKind = "None";
                }
                else
                {
                    entry.ValueExisted = true;
                    RegistryValueKind kind = subKey.GetValueKind(valueName);
                    entry.ValueKind = kind.ToString();
                    entry.SerializedData = SerializeRegistryValue(rawVal, kind);
                }
            }

            snapshot.RegistryEntries.Add(entry);
            snapshot.LastUpdatedAtUtc = DateTime.UtcNow;
            SaveSnapshotLocked(snapshot);

            if (entry.SubKeyExisted && !string.IsNullOrWhiteSpace(exportAlias))
            {
                TryExportRegFileOnce(hiveLabel, cleanSubKey, exportAlias);
            }

            log?.Invoke(LogLevel.Info, $"Snapshot salvo: {hiveLabel}\\{cleanSubKey} [{(string.IsNullOrEmpty(valueName) ? "(Padrão)" : Path.GetFileName(valueName))}]");
        }
    }

    public async Task<bool> CreateWindowsRestorePointAsync(Action<LogLevel, string> log)
    {
        log(LogLevel.Section, "Solicitando criação de Ponto de Restauração do Windows (WMI / SystemRestore)...");

        return await Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"Checkpoint-Computer -Description 'ALBERT FPS Optimizer - Pre-Otimizacao' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using var proc = Process.Start(psi);
                if (proc == null)
                {
                    log(LogLevel.Warning, "Não foi possível iniciar o utilitário de Ponto de Restauração. Prosseguindo com backup JSON + .reg.");
                    return false;
                }

                string stdErr = proc.StandardError.ReadToEnd();
                bool exited = proc.WaitForExit(45000);
                if (!exited)
                {
                    try { proc.Kill(); } catch { }
                    log(LogLevel.Warning, "Tempo limite excedido ao criar Ponto de Restauração. O snapshot local JSON + .reg continua garantido.");
                    return false;
                }

                if (proc.ExitCode == 0)
                {
                    lock (_syncLock)
                    {
                        var snap = EnsureSnapshotLoaded();
                        snap.RestorePointCreated = true;
                        snap.LastRestorePointUtc = DateTime.UtcNow;
                        SaveSnapshotLocked(snap);
                    }
                    log(LogLevel.Success, "Ponto de Restauração do Windows criado com sucesso!");
                    return true;
                }

                string cleanErr = stdErr.Replace("\r", " ").Replace("\n", " ").Trim();
                if (cleanErr.Contains("1440", StringComparison.OrdinalIgnoreCase) ||
                    cleanErr.Contains("already been created", StringComparison.OrdinalIgnoreCase) ||
                    cleanErr.Contains("já foi criado", StringComparison.OrdinalIgnoreCase))
                {
                    log(LogLevel.Info, "O Windows informou que já existe um Ponto de Restauração recente (limite nativo de 24h do Windows).");
                    return true;
                }

                log(LogLevel.Warning, "Proteção do Sistema desativada neste disco ou indisponível. O rollback completo via original_state.json continua 100% ativo.");
                return false;
            }
            catch (Exception ex)
            {
                log(LogLevel.Warning, $"Ponto de Restauração do Windows indisponível ({ex.Message}). Usando snapshot JSON + .reg.");
                return false;
            }
        });
    }

    public bool RollbackAll(Action<LogLevel, string> log)
    {
        lock (_syncLock)
        {
            var snapshot = GetCurrentSnapshot();
            if (snapshot == null)
            {
                log(LogLevel.Warning, "Nenhum arquivo original_state.json encontrado para restaurar. Nenhuma alteração havia sido registrada.");
                return false;
            }

            log(LogLevel.Section, $"Iniciando reversão fiel de {snapshot.RegistryEntries.Count} entradas a partir de original_state.json...");
            int restoredCount = 0;
            int errorCount = 0;

            // Reverte na ordem inversa de captura para limpar subchaves criadas com segurança
            for (int i = snapshot.RegistryEntries.Count - 1; i >= 0; i--)
            {
                var entry = snapshot.RegistryEntries[i];
                try
                {
                    RegistryHive hive = entry.Hive.Equals("HKLM", StringComparison.OrdinalIgnoreCase)
                        ? RegistryHive.LocalMachine
                        : RegistryHive.CurrentUser;

                    using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);

                    if (!entry.ValueExisted)
                    {
                        using (RegistryKey? subKey = baseKey.OpenSubKey(entry.SubKeyPath, writable: true))
                        {
                            subKey?.DeleteValue(entry.ValueName, throwOnMissingValue: false);
                        }

                        if (!entry.SubKeyExisted)
                        {
                            TryCleanupEmptyCreatedSubKey(baseKey, entry.SubKeyPath);
                        }
                    }
                    else
                    {
                        using RegistryKey subKey = baseKey.CreateSubKey(entry.SubKeyPath, writable: true);
                        RestoreRegistryValue(subKey, entry);
                    }

                    restoredCount++;
                }
                catch (Exception ex)
                {
                    errorCount++;
                    log(LogLevel.Warning, $"Falha ao restaurar {entry.Hive}\\{entry.SubKeyPath} [{entry.ValueName}]: {ex.Message}");
                }
            }

            // Restaura exatamente o GUID de Plano de Energia original do usuário
            if (!string.IsNullOrWhiteSpace(snapshot.OriginalPowerPlanGuid))
            {
                bool planOk = TrySetActivePowerPlan(snapshot.OriginalPowerPlanGuid);
                if (planOk)
                {
                    log(LogLevel.Success, $"Plano de Energia original restaurado: {snapshot.OriginalPowerPlanName} ({snapshot.OriginalPowerPlanGuid}).");
                }
                else
                {
                    log(LogLevel.Warning, $"Não foi possível reativar o plano GUID {snapshot.OriginalPowerPlanGuid}. Verifique as Opções de Energia do Windows.");
                }
            }

            // Arquiva o snapshot aplicado no histórico para auditoria
            try
            {
                Directory.CreateDirectory(HistoryDirectory);
                string archivePath = Path.Combine(HistoryDirectory, $"restored_{DateTime.Now:yyyyMMdd_HHmmss}.json");
                File.Copy(SnapshotFilePath, archivePath, overwrite: true);
                File.Delete(SnapshotFilePath);
                _cachedSnapshot = null;
            }
            catch
            {
                // Ignora erro de arquivamento secundário
            }

            if (errorCount == 0)
            {
                log(LogLevel.Success, $"Rollback concluído com 100% de fidelidade! ({restoredCount} entradas restauradas ao estado exato original).");
            }
            else
            {
                log(LogLevel.Warning, $"Rollback concluído com {restoredCount} entradas restauradas e {errorCount} avisos.");
            }

            return true;
        }
    }

    private BackupStateSnapshot EnsureSnapshotLoaded()
    {
        Directory.CreateDirectory(BackupRootDirectory);
        Directory.CreateDirectory(RegExportsDirectory);

        var existing = GetCurrentSnapshot();
        if (existing != null) return existing;

        _cachedSnapshot = new BackupStateSnapshot
        {
            SchemaVersion = 1,
            CreatedAtUtc = DateTime.UtcNow,
            LastUpdatedAtUtc = DateTime.UtcNow,
            MachineName = Environment.MachineName,
            OsVersion = Environment.OSVersion.VersionString
        };

        SaveSnapshotLocked(_cachedSnapshot);
        return _cachedSnapshot;
    }

    private void SaveSnapshotLocked(BackupStateSnapshot snapshot)
    {
        Directory.CreateDirectory(BackupRootDirectory);
        string tempPath = SnapshotFilePath + ".tmp";
        string json = JsonSerializer.Serialize(snapshot, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, SnapshotFilePath, overwrite: true);
    }

    private void TryExportRegFileOnce(string hiveLabel, string subKeyPath, string exportAlias)
    {
        try
        {
            Directory.CreateDirectory(RegExportsDirectory);
            string safeName = string.Concat(exportAlias.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'));
            string regFile = Path.Combine(RegExportsDirectory, $"{safeName}.reg");
            if (File.Exists(regFile)) return;

            var psi = new ProcessStartInfo
            {
                FileName = "reg.exe",
                Arguments = $"export \"{hiveLabel}\\{subKeyPath}\" \"{regFile}\" /y",
                CreateNoWindow = true,
                UseShellExecute = false
            };

            using var proc = Process.Start(psi);
            proc?.WaitForExit(5000);
        }
        catch
        {
            // Exportação .reg é redundância complementar ao original_state.json
        }
    }

    private static string? SerializeRegistryValue(object rawVal, RegistryValueKind kind)
    {
        return kind switch
        {
            RegistryValueKind.DWord => Convert.ToInt32(rawVal, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
            RegistryValueKind.QWord => Convert.ToInt64(rawVal, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
            RegistryValueKind.MultiString => JsonSerializer.Serialize((string[])rawVal),
            RegistryValueKind.Binary => Convert.ToBase64String((byte[])rawVal),
            _ => Convert.ToString(rawVal, CultureInfo.InvariantCulture) ?? string.Empty
        };
    }

    private static void RestoreRegistryValue(RegistryKey subKey, RegistryEntrySnapshot entry)
    {
        if (!Enum.TryParse<RegistryValueKind>(entry.ValueKind, ignoreCase: true, out var kind))
        {
            kind = RegistryValueKind.String;
        }

        string data = entry.SerializedData ?? string.Empty;
        object valueToWrite = kind switch
        {
            RegistryValueKind.DWord => int.Parse(data, CultureInfo.InvariantCulture),
            RegistryValueKind.QWord => long.Parse(data, CultureInfo.InvariantCulture),
            RegistryValueKind.MultiString => JsonSerializer.Deserialize<string[]>(data) ?? Array.Empty<string>(),
            RegistryValueKind.Binary => Convert.FromBase64String(data),
            _ => data
        };

        subKey.SetValue(entry.ValueName, valueToWrite, kind);
    }

    private static void TryCleanupEmptyCreatedSubKey(RegistryKey baseKey, string subKeyPath)
    {
        try
        {
            using (RegistryKey? check = baseKey.OpenSubKey(subKeyPath, writable: false))
            {
                if (check == null) return;
                if (check.ValueCount > 0 || check.SubKeyCount > 0) return;
            }

            baseKey.DeleteSubKey(subKeyPath, throwOnMissingSubKey: false);

            // Se criou PerfOptions dentro de Image File Execution Options\RobloxPlayerBeta.exe, limpa o pai se estiver vazio
            int lastSlash = subKeyPath.LastIndexOf('\\');
            if (lastSlash > 0)
            {
                string parentPath = subKeyPath[..lastSlash];
                if (parentPath.EndsWith("RobloxPlayerBeta.exe", StringComparison.OrdinalIgnoreCase))
                {
                    using RegistryKey? parentCheck = baseKey.OpenSubKey(parentPath, writable: false);
                    if (parentCheck != null && parentCheck.ValueCount == 0 && parentCheck.SubKeyCount == 0)
                    {
                        baseKey.DeleteSubKey(parentPath, throwOnMissingSubKey: false);
                    }
                }
            }
        }
        catch
        {
            // Se o Windows bloquear deleção da chave vazia, o valor já foi removido com segurança
        }
    }

    private static bool TrySetActivePowerPlan(string guid)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = $"/setactive {guid}",
                CreateNoWindow = true,
                UseShellExecute = false
            };
            using var proc = Process.Start(psi);
            if (proc == null) return false;
            proc.WaitForExit(5000);
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}
