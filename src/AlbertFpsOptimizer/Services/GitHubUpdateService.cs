using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using AlbertFpsOptimizer.Models;

namespace AlbertFpsOptimizer.Services;

public sealed class GitHubReleaseCheckResult
{
    public bool IsSuccess { get; init; }
    public bool IsUpdateAvailable { get; init; }
    public Version LocalVersion { get; init; } = new(4, 1, 0);
    public Version? RemoteVersion { get; init; }
    public string RemoteTag { get; init; } = string.Empty;
    public string ReleaseTitle { get; init; } = string.Empty;
    public string ExeDownloadUrl { get; init; } = string.Empty;
    public long ExeSizeBytes { get; init; }
    public string? AssetDigestSha256 { get; init; }
    public string? ChecksumsDownloadUrl { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class GitHubUpdateApplyResult
{
    public bool IsSuccess { get; init; }
    public string NewVersionText { get; init; } = string.Empty;
    public string VerifiedSha256 { get; init; } = string.Empty;
    public string UpdatedExecutablePath { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}

public sealed class GitHubUpdateService
{
    public const string OfficialRepoSlug = "lonessalbert-sudo/ALBERT-FPS";
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/lonessalbert-sudo/ALBERT-FPS/releases/latest";
    private const string LatestReleaseWebUrl = "https://github.com/lonessalbert-sudo/ALBERT-FPS/releases/latest";
    private const string ReleaseTagPathMarker = "/lonessalbert-sudo/ALBERT-FPS/releases/tag/";
    private const string AllowedDownloadPrefix = "https://github.com/lonessalbert-sudo/ALBERT-FPS/releases/download/";
    private const string TargetAssetFileName = "ALBERT_FPS_Optimizer.exe";
    private const string ChecksumAssetFileName = "SHA256SUMS.txt";

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };

        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ALBERT-FPS-Optimizer", GetLocalVersionString()));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return client;
    }

    public static Version GetLocalVersion()
    {
        Version? asmVer = Assembly.GetExecutingAssembly().GetName().Version;
        if (asmVer == null) return new Version(4, 1, 0);
        return NormalizeVersion(asmVer);
    }

    public static string GetLocalVersionString()
    {
        Version v = GetLocalVersion();
        return $"{v.Major}.{v.Minor}.{v.Build}";
    }

    public static void CleanupPreviousUpdateBackups()
    {
        try
        {
            string? processPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(processPath)) return;

            string? dir = Path.GetDirectoryName(processPath);
            string fileName = Path.GetFileName(processPath);
            if (string.IsNullOrWhiteSpace(dir) || fileName.Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            foreach (string candidate in Directory.EnumerateFiles(dir, $"{fileName}.old*"))
            {
                try
                {
                    File.SetAttributes(candidate, FileAttributes.Normal);
                    File.Delete(candidate);
                }
                catch
                {
                    // Ignora se ainda estiver bloqueado temporariamente
                }
            }

            string staleTemp = processPath + ".update_tmp";
            if (File.Exists(staleTemp))
            {
                try { File.Delete(staleTemp); } catch { }
            }
        }
        catch
        {
            // Limpeza silenciosa de inicialização
        }
    }

    public async Task<GitHubReleaseCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        Version localVer = GetLocalVersion();

        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(20));

            using HttpResponseMessage response = await SharedHttpClient.GetAsync(
                LatestReleaseApiUrl,
                HttpCompletionOption.ResponseContentRead,
                timeoutCts.Token);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new GitHubReleaseCheckResult
                {
                    IsSuccess = true,
                    IsUpdateAvailable = false,
                    LocalVersion = localVer,
                    Message = $"Voce ja utiliza a versao local mais recente (v{localVer}). Nenhuma release superior publicada."
                };
            }

            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                // Fallback oficial via redirecionamento HTTPS de github.com/releases/latest (imune ao rate-limit de 60 req/h em IPs CGNAT)
                return await CheckViaDirectReleaseRedirectAsync(localVer, timeoutCts.Token);
            }

            if (!response.IsSuccessStatusCode)
            {
                return new GitHubReleaseCheckResult
                {
                    IsSuccess = false,
                    LocalVersion = localVer,
                    Message = $"Servidor do GitHub retornou HTTP {(int)response.StatusCode} ({response.ReasonPhrase})."
                };
            }

            string json = await response.Content.ReadAsStringAsync(timeoutCts.Token);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            string tagName = root.TryGetProperty("tag_name", out JsonElement tagEl)
                ? (tagEl.GetString() ?? string.Empty).Trim()
                : string.Empty;

            string releaseTitle = root.TryGetProperty("name", out JsonElement nameEl)
                ? (nameEl.GetString() ?? tagName).Trim()
                : tagName;

            if (!TryParseVersionTag(tagName, out Version remoteVer))
            {
                return new GitHubReleaseCheckResult
                {
                    IsSuccess = false,
                    LocalVersion = localVer,
                    Message = $"Tag de versao remota invalida ou nao reconhecida no GitHub ('{tagName}')."
                };
            }

            string exeUrl = string.Empty;
            long exeSize = 0;
            string? exeDigest = null;
            string? sumsUrl = null;

            if (root.TryGetProperty("assets", out JsonElement assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement asset in assetsEl.EnumerateArray())
                {
                    string assetName = asset.TryGetProperty("name", out JsonElement aName) ? (aName.GetString() ?? string.Empty) : string.Empty;
                    string downloadUrl = asset.TryGetProperty("browser_download_url", out JsonElement aUrl) ? (aUrl.GetString() ?? string.Empty) : string.Empty;

                    if (!IsTrustedGitHubReleaseUrl(downloadUrl))
                    {
                        continue;
                    }

                    if (assetName.Equals(TargetAssetFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        exeUrl = downloadUrl;
                        if (asset.TryGetProperty("size", out JsonElement sizeEl) && sizeEl.TryGetInt64(out long parsedSize))
                        {
                            exeSize = parsedSize;
                        }
                        if (asset.TryGetProperty("digest", out JsonElement digestEl))
                        {
                            string? rawDigest = digestEl.GetString();
                            if (!string.IsNullOrWhiteSpace(rawDigest) && rawDigest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                            {
                                exeDigest = rawDigest["sha256:".Length..].Trim().ToLowerInvariant();
                            }
                        }
                    }
                    else if (assetName.Equals(ChecksumAssetFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        sumsUrl = downloadUrl;
                    }
                }
            }

            if (remoteVer <= localVer)
            {
                return new GitHubReleaseCheckResult
                {
                    IsSuccess = true,
                    IsUpdateAvailable = false,
                    LocalVersion = localVer,
                    RemoteVersion = remoteVer,
                    RemoteTag = tagName,
                    ReleaseTitle = releaseTitle,
                    Message = $"Seu ALBERT FPS Optimizer ja esta atualizado na ultima versao oficial (v{localVer})."
                };
            }

            if (string.IsNullOrWhiteSpace(exeUrl))
            {
                return new GitHubReleaseCheckResult
                {
                    IsSuccess = false,
                    LocalVersion = localVer,
                    RemoteVersion = remoteVer,
                    RemoteTag = tagName,
                    Message = $"Nova versao {tagName} encontrada, porem o binário '{TargetAssetFileName}' ainda nao foi anexado na Release."
                };
            }

            return new GitHubReleaseCheckResult
            {
                IsSuccess = true,
                IsUpdateAvailable = true,
                LocalVersion = localVer,
                RemoteVersion = remoteVer,
                RemoteTag = tagName,
                ReleaseTitle = releaseTitle,
                ExeDownloadUrl = exeUrl,
                ExeSizeBytes = exeSize,
                AssetDigestSha256 = exeDigest,
                ChecksumsDownloadUrl = sumsUrl,
                Message = $"Nova atualizacao oficial disponivel: v{remoteVer} ({releaseTitle})!"
            };
        }
        catch (TaskCanceledException)
        {
            return new GitHubReleaseCheckResult
            {
                IsSuccess = false,
                LocalVersion = localVer,
                Message = "Tempo limite esgotado ao consultar o GitHub. Verifique sua conexao com a internet."
            };
        }
        catch (HttpRequestException ex)
        {
            return new GitHubReleaseCheckResult
            {
                IsSuccess = false,
                LocalVersion = localVer,
                Message = $"Falha de conexao com o repositorio GitHub: {ex.Message}"
            };
        }
        catch (Exception ex)
        {
            return new GitHubReleaseCheckResult
            {
                IsSuccess = false,
                LocalVersion = localVer,
                Message = $"Erro ao verificar atualizacoes: {ex.Message}"
            };
        }
    }

    public async Task<GitHubUpdateApplyResult> DownloadAndApplyUpdateAsync(
        GitHubReleaseCheckResult releaseInfo,
        Action<int, string> onProgress,
        Action<LogLevel, string> log,
        CancellationToken ct = default)
    {
        if (!releaseInfo.IsUpdateAvailable || !IsTrustedGitHubReleaseUrl(releaseInfo.ExeDownloadUrl))
        {
            return new GitHubUpdateApplyResult
            {
                IsSuccess = false,
                Message = "URL de atualizacao ausente ou fora do repositorio oficial."
            };
        }

        string targetExePath = ResolveCurrentExecutablePath();
        if (string.IsNullOrWhiteSpace(targetExePath) || !File.Exists(targetExePath))
        {
            return new GitHubUpdateApplyResult
            {
                IsSuccess = false,
                Message = "Nao foi possivel localizar o caminho real do executavel atual para substituicao segura."
            };
        }

        string stagingPath = targetExePath + ".update_tmp";
        string versionLabel = releaseInfo.RemoteVersion != null
            ? $"v{releaseInfo.RemoteVersion.Major}.{releaseInfo.RemoteVersion.Minor}.{releaseInfo.RemoteVersion.Build}"
            : releaseInfo.RemoteTag;

        try
        {
            if (File.Exists(stagingPath))
            {
                File.Delete(stagingPath);
            }

            // 1. Obtem hash esperado via SHA256SUMS.txt (e/ou digest nativo da API do GitHub)
            onProgress(5, $"Obtendo manifesto criptografico SHA-256 de {versionLabel}...");
            string? expectedSha256 = await FetchExpectedSha256Async(releaseInfo, log, ct);

            // 2. Download em streaming com barra de progresso real e cálculo simultâneo de SHA-256
            log(LogLevel.Info, $"Iniciando download seguro de {TargetAssetFileName} ({versionLabel}) a partir de GitHub Releases...");
            using HttpResponseMessage response = await SharedHttpClient.GetAsync(
                releaseInfo.ExeDownloadUrl,
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            if (!response.IsSuccessStatusCode)
            {
                return new GitHubUpdateApplyResult
                {
                    IsSuccess = false,
                    Message = $"Falha no download do executavel (HTTP {(int)response.StatusCode}). O arquivo atual permanece intacto."
                };
            }

            long totalBytes = response.Content.Headers.ContentLength ?? releaseInfo.ExeSizeBytes;
            long downloadedBytes = 0;

            using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (Stream netStream = await response.Content.ReadAsStreamAsync(ct))
            await using (var fileStream = new FileStream(stagingPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
            {
                byte[] buffer = new byte[65536];
                var progressWatch = Stopwatch.StartNew();
                int bytesRead;

                while ((bytesRead = await netStream.ReadAsync(buffer, ct)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                    sha256.AppendData(buffer, 0, bytesRead);
                    downloadedBytes += bytesRead;

                    if (progressWatch.ElapsedMilliseconds >= 45 || downloadedBytes == totalBytes)
                    {
                        progressWatch.Restart();
                        double dlMb = downloadedBytes / (1024.0 * 1024.0);
                        if (totalBytes > 0)
                        {
                            double totMb = totalBytes / (1024.0 * 1024.0);
                            int pct = Math.Clamp(10 + (int)Math.Round((downloadedBytes / (double)totalBytes) * 78.0), 10, 88);
                            onProgress(pct, $"Baixando {versionLabel} ({dlMb:F2} MB / {totMb:F2} MB)...");
                        }
                        else
                        {
                            onProgress(50, $"Baixando {versionLabel} ({dlMb:F2} MB recebidos)...");
                        }
                    }
                }

                await fileStream.FlushAsync(ct);
            }

            // 3. Validação estrita do binário baixado ANTES de tocar no executável atual
            onProgress(92, "Validando cabecalho PE e integridade criptografica SHA-256...");

            if (downloadedBytes < 512 * 1024)
            {
                SafeDeleteFile(stagingPath);
                return new GitHubUpdateApplyResult
                {
                    IsSuccess = false,
                    Message = "Download incompleto ou arquivo muito pequeno. Atualizacao abortada com seguranca."
                };
            }

            if (totalBytes > 0 && downloadedBytes != totalBytes)
            {
                SafeDeleteFile(stagingPath);
                return new GitHubUpdateApplyResult
                {
                    IsSuccess = false,
                    Message = $"Tamanho recebido ({downloadedBytes} bytes) difere do esperado ({totalBytes} bytes). Atualizacao abortada."
                };
            }

            if (!HasValidWindowsPeHeader(stagingPath))
            {
                SafeDeleteFile(stagingPath);
                return new GitHubUpdateApplyResult
                {
                    IsSuccess = false,
                    Message = "O arquivo baixado nao possui assinatura de executavel Windows PE (MZ) valida. Atualizacao bloqueada."
                };
            }

            string actualSha256 = Convert.ToHexString(sha256.GetHashAndReset()).ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(expectedSha256))
            {
                if (!string.Equals(actualSha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    SafeDeleteFile(stagingPath);
                    return new GitHubUpdateApplyResult
                    {
                        IsSuccess = false,
                        Message = $"Falha na verificacao SHA-256! Esperado: {expectedSha256[..16]}... Recebido: {actualSha256[..16]}... Arquivo descartado."
                    };
                }
                log(LogLevel.Success, $"Hash SHA-256 autenticado com sucesso ({actualSha256}).");
            }
            else
            {
                log(LogLevel.Info, $"Cabeçalho PE validado • Hash SHA-256 calculado: {actualSha256}");
            }

            // 4. Substituição Atômica Segura do Executável em Uso no Windows (NTFS In-Use Rename + Rollback Automático)
            onProgress(97, "Aplicando substituicao atomica segura do executavel no Windows...");
            string backupOldPath = targetExePath + ".old";
            if (File.Exists(backupOldPath))
            {
                if (!SafeDeleteFile(backupOldPath))
                {
                    backupOldPath = $"{targetExePath}.old.{Environment.ProcessId}";
                }
            }

            File.Move(targetExePath, backupOldPath);
            try
            {
                File.Move(stagingPath, targetExePath);
            }
            catch
            {
                // Rollback imediato para nunca deixar o usuário sem o executável funcional
                if (!File.Exists(targetExePath) && File.Exists(backupOldPath))
                {
                    File.Move(backupOldPath, targetExePath);
                }
                throw;
            }

            onProgress(100, $"Atualizado com sucesso para {versionLabel}!");
            log(LogLevel.Success, $"Executavel substituido com seguranca por {versionLabel} em: {targetExePath}");

            return new GitHubUpdateApplyResult
            {
                IsSuccess = true,
                NewVersionText = versionLabel,
                VerifiedSha256 = actualSha256,
                UpdatedExecutablePath = targetExePath,
                Message = $"Atualizacao para {versionLabel} concluida com sucesso! Feche e abra novamente apenas o ALBERT FPS Optimizer (nao e necessario reiniciar o computador)."
            };
        }
        catch (Exception ex)
        {
            SafeDeleteFile(stagingPath);
            return new GitHubUpdateApplyResult
            {
                IsSuccess = false,
                Message = $"Nao foi possivel concluir a atualizacao ({ex.Message}). Seu executavel atual permanece 100% integro."
            };
        }
    }

    private static async Task<GitHubReleaseCheckResult> CheckViaDirectReleaseRedirectAsync(Version localVer, CancellationToken ct)
    {
        using var headReq = new HttpRequestMessage(HttpMethod.Head, LatestReleaseWebUrl);
        using HttpResponseMessage resp = await SharedHttpClient.SendAsync(headReq, HttpCompletionOption.ResponseHeadersRead, ct);

        Uri? finalUri = resp.RequestMessage?.RequestUri;
        string finalPath = finalUri?.AbsolutePath ?? string.Empty;

        int markerIdx = finalPath.IndexOf(ReleaseTagPathMarker, StringComparison.OrdinalIgnoreCase);
        if (!resp.IsSuccessStatusCode || markerIdx < 0)
        {
            return new GitHubReleaseCheckResult
            {
                IsSuccess = true,
                IsUpdateAvailable = false,
                LocalVersion = localVer,
                Message = $"Voce ja utiliza a versao local mais recente (v{localVer})."
            };
        }

        string tagName = Uri.UnescapeDataString(finalPath[(markerIdx + ReleaseTagPathMarker.Length)..]).Trim('/');
        if (!TryParseVersionTag(tagName, out Version remoteVer))
        {
            return new GitHubReleaseCheckResult
            {
                IsSuccess = false,
                LocalVersion = localVer,
                Message = $"Nao foi possivel interpretar a tag de versao remota ('{tagName}')."
            };
        }

        if (remoteVer <= localVer)
        {
            return new GitHubReleaseCheckResult
            {
                IsSuccess = true,
                IsUpdateAvailable = false,
                LocalVersion = localVer,
                RemoteVersion = remoteVer,
                RemoteTag = tagName,
                ReleaseTitle = $"ALBERT FPS Optimizer {tagName}",
                Message = $"Seu ALBERT FPS Optimizer ja esta atualizado na ultima versao oficial (v{localVer})."
            };
        }

        string escapedTag = Uri.EscapeDataString(tagName);
        string exeUrl = $"{AllowedDownloadPrefix}{escapedTag}/{TargetAssetFileName}";
        string sumsUrl = $"{AllowedDownloadPrefix}{escapedTag}/{ChecksumAssetFileName}";

        // Confirma via HEAD que o asset ALBERT_FPS_Optimizer.exe existe na Release oficial antes de sinalizar atualização
        using var assetHead = new HttpRequestMessage(HttpMethod.Head, exeUrl);
        using HttpResponseMessage assetResp = await SharedHttpClient.SendAsync(assetHead, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!assetResp.IsSuccessStatusCode)
        {
            return new GitHubReleaseCheckResult
            {
                IsSuccess = false,
                LocalVersion = localVer,
                RemoteVersion = remoteVer,
                RemoteTag = tagName,
                Message = $"Nova versao {tagName} detectada, porem o executavel '{TargetAssetFileName}' ainda nao esta disponivel para download."
            };
        }

        long exeSize = assetResp.Content.Headers.ContentLength ?? 0;
        return new GitHubReleaseCheckResult
        {
            IsSuccess = true,
            IsUpdateAvailable = true,
            LocalVersion = localVer,
            RemoteVersion = remoteVer,
            RemoteTag = tagName,
            ReleaseTitle = $"ALBERT FPS Optimizer {tagName}",
            ExeDownloadUrl = exeUrl,
            ExeSizeBytes = exeSize,
            ChecksumsDownloadUrl = sumsUrl,
            Message = $"Nova atualizacao oficial disponivel: v{remoteVer}!"
        };
    }

    private static async Task<string?> FetchExpectedSha256Async(
        GitHubReleaseCheckResult releaseInfo,
        Action<LogLevel, string> log,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(releaseInfo.ChecksumsDownloadUrl) &&
            IsTrustedGitHubReleaseUrl(releaseInfo.ChecksumsDownloadUrl))
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(15));
                string sumsContent = await SharedHttpClient.GetStringAsync(releaseInfo.ChecksumsDownloadUrl, cts.Token);
                string? parsed = ParseSha256FromSumsText(sumsContent, TargetAssetFileName);
                if (!string.IsNullOrWhiteSpace(parsed))
                {
                    log(LogLevel.Info, $"Manifesto SHA256SUMS.txt carregado ({parsed[..16]}...).");
                    return parsed;
                }
            }
            catch (Exception ex)
            {
                log(LogLevel.Warning, $"Aviso ao ler SHA256SUMS.txt ({ex.Message}). Verificando digest da API...");
            }
        }

        if (!string.IsNullOrWhiteSpace(releaseInfo.AssetDigestSha256) && releaseInfo.AssetDigestSha256.Length == 64)
        {
            return releaseInfo.AssetDigestSha256;
        }

        return null;
    }

    private static string? ParseSha256FromSumsText(string sumsText, string exeFileName)
    {
        if (string.IsNullOrWhiteSpace(sumsText)) return null;

        string? fallbackHash = null;
        foreach (string rawLine in sumsText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim().TrimStart('\uFEFF');
            if (line.Length < 64) continue;

            string candidateHash = line[..64];
            if (!candidateHash.All(Uri.IsHexDigit)) continue;

            string remainder = line[64..].Trim().TrimStart('*');
            if (remainder.Equals(exeFileName, StringComparison.OrdinalIgnoreCase) ||
                remainder.EndsWith("/" + exeFileName, StringComparison.OrdinalIgnoreCase) ||
                remainder.EndsWith("\\" + exeFileName, StringComparison.OrdinalIgnoreCase))
            {
                // Prioriza a linha win-x64 padrão caso haja múltiplas variantes
                if (!remainder.Contains("self-contained", StringComparison.OrdinalIgnoreCase))
                {
                    return candidateHash.ToLowerInvariant();
                }
                fallbackHash ??= candidateHash.ToLowerInvariant();
            }
        }

        return fallbackHash;
    }

    private static string ResolveCurrentExecutablePath()
    {
        string? procPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(procPath) &&
            !Path.GetFileName(procPath).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase) &&
            File.Exists(procPath))
        {
            return procPath;
        }

        string candidate = Path.Combine(AppContext.BaseDirectory, TargetAssetFileName);
        return File.Exists(candidate) ? candidate : string.Empty;
    }

    private static bool IsTrustedGitHubReleaseUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        return url.StartsWith(AllowedDownloadPrefix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasValidWindowsPeHeader(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (fs.Length < 64) return false;
            int b0 = fs.ReadByte();
            int b1 = fs.ReadByte();
            return b0 == 0x4D && b1 == 0x5A; // 'M', 'Z'
        }
        catch
        {
            return false;
        }
    }

    private static bool SafeDeleteFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return true;
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryParseVersionTag(string? rawTag, out Version normalizedVersion)
    {
        normalizedVersion = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(rawTag)) return false;

        string clean = rawTag.Trim().TrimStart('v', 'V');
        int dashIdx = clean.IndexOf('-');
        if (dashIdx > 0) clean = clean[..dashIdx];

        if (!Version.TryParse(clean, out Version? parsed) || parsed == null)
        {
            return false;
        }

        normalizedVersion = NormalizeVersion(parsed);
        return true;
    }

    private static Version NormalizeVersion(Version v)
    {
        int build = v.Build < 0 ? 0 : v.Build;
        return new Version(v.Major, v.Minor, build);
    }
}
