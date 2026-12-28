namespace AlbertFpsOptimizer.Models;

public sealed class RegistryEntrySnapshot
{
    public string Hive { get; set; } = "HKCU";
    public string SubKeyPath { get; set; } = string.Empty;
    public string ValueName { get; set; } = string.Empty;
    public bool SubKeyExisted { get; set; }
    public bool ValueExisted { get; set; }
    public string ValueKind { get; set; } = "None";
    public string? SerializedData { get; set; }
    public DateTime CapturedAtUtc { get; set; } = DateTime.UtcNow;

    public string UniqueKey => $"{Hive.ToUpperInvariant()}\\{SubKeyPath.Trim('\\').ToUpperInvariant()}::{ValueName.ToUpperInvariant()}";
}

public sealed class BackupStateSnapshot
{
    public int SchemaVersion { get; set; } = 1;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastUpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string MachineName { get; set; } = Environment.MachineName;
    public string OsVersion { get; set; } = Environment.OSVersion.VersionString;
    public string? OriginalPowerPlanGuid { get; set; }
    public string? OriginalPowerPlanName { get; set; }
    public bool RestorePointCreated { get; set; }
    public DateTime? LastRestorePointUtc { get; set; }
    public List<RegistryEntrySnapshot> RegistryEntries { get; set; } = [];
}
