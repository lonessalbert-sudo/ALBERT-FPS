namespace AlbertFpsOptimizer.Models;

public enum SignatureVerificationStatus
{
    NotSelected,
    ValidRobloxCorporation,
    ValidOtherPublisher,
    Unsigned,
    InvalidOrTampered
}

public sealed class RobloxTargetInfo
{
    public string ExecutablePath { get; init; } = string.Empty;
    public string LauncherName { get; init; } = "Não Detectado";
    public string LauncherBaseDir { get; init; } = string.Empty;
    public string VersionFolderName { get; init; } = string.Empty;
    public string FileVersion { get; init; } = "---";
    public double FileSizeMb { get; init; }
    public DateTime LastModified { get; init; }
    public SignatureVerificationStatus SignatureStatus { get; init; } = SignatureVerificationStatus.NotSelected;
    public string SignerName { get; init; } = "---";
    public string SignatureSummary { get; init; } = "Nenhum executável selecionado.";

    public bool IsValidTarget => !string.IsNullOrWhiteSpace(ExecutablePath) && System.IO.File.Exists(ExecutablePath);
    public bool IsTrustedRobloxBinary => SignatureStatus == SignatureVerificationStatus.ValidRobloxCorporation;
}
