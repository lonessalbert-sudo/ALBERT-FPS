using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using AlbertFpsOptimizer.Models;

namespace AlbertFpsOptimizer.Services;

public sealed class ExecutableValidatorService
{
    public const string AllowedExecutableName = "RobloxPlayerBeta.exe";

    private static readonly Guid WinTrustActionGenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint TRUST_E_NOSIGNATURE = 0x800B0100;
    private const uint TRUST_E_EXPLICIT_DISTRUST = 0x800B0111;
    private const uint TRUST_E_SUBJECT_NOT_TRUSTED = 0x800B0004;
    private const uint CRYPT_E_SECURITY_SETTINGS = 0x80092026;

    public bool IsAllowedFileName(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return false;
        return string.Equals(Path.GetFileName(filePath), AllowedExecutableName, StringComparison.OrdinalIgnoreCase);
    }

    public RobloxTargetInfo InspectAndValidate(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new RobloxTargetInfo
            {
                SignatureStatus = SignatureVerificationStatus.NotSelected,
                SignatureSummary = "Arquivo não encontrado."
            };
        }

        var fileInfo = new FileInfo(filePath);
        string version = "---";
        try
        {
            var verInfo = FileVersionInfo.GetVersionInfo(filePath);
            if (!string.IsNullOrWhiteSpace(verInfo.FileVersion))
            {
                version = verInfo.FileVersion;
            }
        }
        catch
        {
            version = "Desconhecida";
        }

        (string launcherName, string launcherBaseDir, string versionFolder) = DetectLauncherOrigin(filePath);
        (SignatureVerificationStatus sigStatus, string signerName, string sigSummary) = VerifyAuthenticodeSignature(filePath);

        return new RobloxTargetInfo
        {
            ExecutablePath = fileInfo.FullName,
            LauncherName = launcherName,
            LauncherBaseDir = launcherBaseDir,
            VersionFolderName = versionFolder,
            FileVersion = version,
            FileSizeMb = Math.Round(fileInfo.Length / (1024.0 * 1024.0), 2),
            LastModified = fileInfo.LastWriteTime,
            SignatureStatus = sigStatus,
            SignerName = signerName,
            SignatureSummary = sigSummary
        };
    }

    private static (string LauncherName, string BaseDir, string VersionFolder) DetectLauncherOrigin(string fullPath)
    {
        string normalized = fullPath.Replace('/', '\\');
        string versionFolder = Path.GetFileName(Path.GetDirectoryName(normalized) ?? string.Empty);
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        string[] knownLaunchers = ["Corestrap", "Bloxstrap", "Fishstrap", "Roblox"];
        foreach (string name in knownLaunchers)
        {
            string candidateBase = Path.Combine(localAppData, name);
            if (normalized.StartsWith(candidateBase, StringComparison.OrdinalIgnoreCase))
            {
                string label = name.Equals("Roblox", StringComparison.OrdinalIgnoreCase) ? "Roblox Oficial" : name;
                return (label, candidateBase, versionFolder);
            }
        }

        if (normalized.Contains("\\Corestrap\\", StringComparison.OrdinalIgnoreCase))
            return ("Corestrap", Path.GetDirectoryName(normalized) ?? string.Empty, versionFolder);
        if (normalized.Contains("\\Bloxstrap\\", StringComparison.OrdinalIgnoreCase))
            return ("Bloxstrap", Path.GetDirectoryName(normalized) ?? string.Empty, versionFolder);
        if (normalized.Contains("\\Fishstrap\\", StringComparison.OrdinalIgnoreCase))
            return ("Fishstrap", Path.GetDirectoryName(normalized) ?? string.Empty, versionFolder);
        if (normalized.Contains("\\Roblox\\", StringComparison.OrdinalIgnoreCase))
            return ("Roblox Oficial", Path.GetDirectoryName(normalized) ?? string.Empty, versionFolder);

        return ("Seleção Manual", Path.GetDirectoryName(normalized) ?? string.Empty, versionFolder);
    }

    private static (SignatureVerificationStatus Status, string SignerName, string Summary) VerifyAuthenticodeSignature(string filePath)
    {
        uint trustResult = RunWinVerifyTrust(filePath);
        string signerSimpleName = string.Empty;
        string fullSubject = string.Empty;

        try
        {
            using X509Certificate rawCert = X509Certificate.CreateFromSignedFile(filePath);
            using var cert2 = new X509Certificate2(rawCert);
            signerSimpleName = cert2.GetNameInfo(X509NameType.SimpleName, forIssuer: false) ?? string.Empty;
            fullSubject = cert2.Subject ?? string.Empty;
        }
        catch
        {
            // Arquivo não possui certificado X509 embutido
        }

        if (trustResult == TRUST_E_NOSIGNATURE || (trustResult != 0 && string.IsNullOrWhiteSpace(fullSubject)))
        {
            return (
                SignatureVerificationStatus.Unsigned,
                "Não Assinado",
                "ALERTA: Binário sem assinatura Authenticode! Verifique se o Roblox foi baixado de fonte oficial."
            );
        }

        bool isRobloxCorp =
            signerSimpleName.Contains("Roblox Corporation", StringComparison.OrdinalIgnoreCase) ||
            fullSubject.Contains("O=Roblox Corporation", StringComparison.OrdinalIgnoreCase) ||
            fullSubject.Contains("CN=Roblox Corporation", StringComparison.OrdinalIgnoreCase);

        if (trustResult == 0)
        {
            if (isRobloxCorp)
            {
                return (
                    SignatureVerificationStatus.ValidRobloxCorporation,
                    "Roblox Corporation",
                    "Assinatura Authenticode VÁLIDA • Assinado oficialmente por Roblox Corporation"
                );
            }

            string publisher = string.IsNullOrWhiteSpace(signerSimpleName) ? fullSubject : signerSimpleName;
            return (
                SignatureVerificationStatus.ValidOtherPublisher,
                publisher,
                $"AVISO: Assinatura válida, porém emitida para '{publisher}' (esperado: Roblox Corporation)."
            );
        }

        if (trustResult is TRUST_E_EXPLICIT_DISTRUST or TRUST_E_SUBJECT_NOT_TRUSTED or CRYPT_E_SECURITY_SETTINGS)
        {
            return (
                SignatureVerificationStatus.InvalidOrTampered,
                string.IsNullOrWhiteSpace(signerSimpleName) ? "Desconhecido" : signerSimpleName,
                "ALERTA CRÍTICO: Certificado não confiável ou assinatura corrompida!"
            );
        }

        return (
            SignatureVerificationStatus.InvalidOrTampered,
            string.IsNullOrWhiteSpace(signerSimpleName) ? "Inválida" : signerSimpleName,
            $"ALERTA: Falha na validação criptográfica Authenticode (0x{trustResult:X8})."
        );
    }

    private static uint RunWinVerifyTrust(string filePath)
    {
        IntPtr filePathPtr = Marshal.StringToCoTaskMemUni(filePath);
        IntPtr fileInfoPtr = IntPtr.Zero;

        try
        {
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                pcwszFilePath = filePathPtr,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };

            fileInfoPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf<WINTRUST_FILE_INFO>());
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, fDeleteOld: false);

            var trustData = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                pPolicyCallbackData = IntPtr.Zero,
                pSIPClientData = IntPtr.Zero,
                dwUIChoice = 2,          // WTD_UI_NONE
                fdwRevocationChecks = 0, // WTD_REVOKE_NONE (evita travamento offline mantendo checagem criptográfica local)
                dwUnionChoice = 1,       // WTD_CHOICE_FILE
                pFile = fileInfoPtr,
                dwStateAction = 1,       // WTD_STATEACTION_VERIFY
                hWVTStateData = IntPtr.Zero,
                pwszURLReference = IntPtr.Zero,
                dwProvFlags = 0x00000010 | 0x00000080, // WTD_CACHE_ONLY_URL_RETRIEVAL | WTD_REVOCATION_CHECK_NONE
                dwUIContext = 0
            };

            Guid actionGuid = WinTrustActionGenericVerifyV2;
            uint result = WinVerifyTrust(IntPtr.Zero, ref actionGuid, ref trustData);

            // Libera handle interno de estado do WinVerifyTrust
            trustData.dwStateAction = 2; // WTD_STATEACTION_CLOSE
            WinVerifyTrust(IntPtr.Zero, ref actionGuid, ref trustData);

            return result;
        }
        finally
        {
            if (fileInfoPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(fileInfoPtr);
            if (filePathPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(filePathPtr);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        public IntPtr pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    private static extern uint WinVerifyTrust(IntPtr hwnd, [In] ref Guid pgActionID, [In, Out] ref WINTRUST_DATA pWVTData);
}
