using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using AlbertFpsOptimizer.Models;
using Microsoft.Win32;

namespace AlbertFpsOptimizer.Services;

public sealed class NetworkOptimizerService
{
    public const string MultimediaSystemProfileSubKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
    private const string RobloxLatencyHost = "apis.roblox.com";

    public record LatencyMeasurement(bool IsReachable, double AverageMs, double JitterMs, string MethodLabel);

    public async Task<LatencyMeasurement> MeasureRobloxLatencyAsync()
    {
        // Resolve DNS previamente para medir apenas a latência real de transporte até a borda do Roblox
        IPAddress? resolvedIp = null;
        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(RobloxLatencyHost);
            resolvedIp = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses.FirstOrDefault();
        }
        catch
        {
            return new LatencyMeasurement(false, 0, 0, "Sem conexão DNS");
        }

        if (resolvedIp == null)
        {
            return new LatencyMeasurement(false, 0, 0, "Host indisponível");
        }

        var samples = new List<double>();

        // 1. Tenta ICMP Ping direto
        try
        {
            using var ping = new Ping();
            for (int i = 0; i < 3; i++)
            {
                PingReply reply = await ping.SendPingAsync(resolvedIp, 1000);
                if (reply.Status == IPStatus.Success && reply.RoundtripTime > 0)
                {
                    samples.Add(reply.RoundtripTime);
                }
            }

            if (samples.Count >= 2)
            {
                return BuildStats(samples, $"ICMP ({RobloxLatencyHost})");
            }
        }
        catch { }

        // 2. Fallback TCP SYN-ACK na porta 443 (funciona mesmo quando roteadores filtram pacotes ICMP)
        samples.Clear();
        for (int i = 0; i < 4; i++)
        {
            try
            {
                using var tcp = new TcpClient();
                using var cts = new CancellationTokenSource(1800);
                var sw = Stopwatch.StartNew();
                await tcp.ConnectAsync(resolvedIp, 443, cts.Token);
                sw.Stop();

                // Descarta a 1ª amostra de aquecimento ARP/rota se houver amostras suficientes
                if (i > 0 || samples.Count == 0)
                {
                    samples.Add(sw.Elapsed.TotalMilliseconds);
                }
            }
            catch { }
        }

        if (samples.Count > 1)
        {
            // Usa as últimas amostras aquecidas
            var warmSamples = samples.Count > 2 ? samples.Skip(1).ToList() : samples;
            return BuildStats(warmSamples, $"TCP 443 ({RobloxLatencyHost})");
        }

        if (samples.Count == 1)
        {
            return new LatencyMeasurement(true, Math.Round(samples[0], 1), 0, $"TCP 443 ({RobloxLatencyHost})");
        }

        return new LatencyMeasurement(false, 0, 0, "Offline / Firewall bloqueando");
    }

    public async Task ApplyNetworkOptimizationsAsync(
        BackupManagerService backup,
        Action<LogLevel, string> log)
    {
        log(LogLevel.Info, "Medindo latência atual com os servidores do Roblox antes da otimização...");
        LatencyMeasurement before = await MeasureRobloxLatencyAsync();
        if (before.IsReachable)
        {
            log(LogLevel.Info, $"Latência ANTES: {before.AverageMs:F1} ms (Jitter: ±{before.JitterMs:F1} ms) via {before.MethodLabel}");
        }

        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, MultimediaSystemProfileSubKey, "NetworkThrottlingIndex", "mmcss_systemprofile", log);
        backup.CaptureRegistryValueBeforeModify(RegistryHive.LocalMachine, MultimediaSystemProfileSubKey, "SystemResponsiveness", "mmcss_systemprofile", log);

        using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
        using (RegistryKey profile = hklm.CreateSubKey(MultimediaSystemProfileSubKey, writable: true))
        {
            // 0xFFFFFFFF (-1 em complemento de dois de 32 bits) desativa o throttling de pacotes em jogos multimídia
            profile.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);
            // SystemResponsiveness = 10 reserva margem segura de 10% sem prejudicar áudio ou Discord
            profile.SetValue("SystemResponsiveness", 10, RegistryValueKind.DWord);
        }

        log(LogLevel.Success, "NetworkThrottlingIndex desativado (0xFFFFFFFF) e SystemResponsiveness ajustado para 10 (estável para áudio e rede).");

        bool dnsFlushed = await RunFlushDnsAsync();
        if (dnsFlushed)
        {
            log(LogLevel.Success, "Cache de resolução DNS limpo e renovado (ipconfig /flushdns).");
        }

        LatencyMeasurement after = await MeasureRobloxLatencyAsync();
        if (after.IsReachable)
        {
            string comparison = before.IsReachable
                ? $" (Antes: {before.AverageMs:F1} ms -> Agora: {after.AverageMs:F1} ms | Jitter: ±{after.JitterMs:F1} ms)"
                : $" ({after.AverageMs:F1} ms | Jitter: ±{after.JitterMs:F1} ms)";
            log(LogLevel.Success, $"Teste de latência Roblox concluído{comparison}.");
        }
    }

    public async Task<bool> RunFlushDnsAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "ipconfig.exe",
                    Arguments = "/flushdns",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true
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
        });
    }

    private static LatencyMeasurement BuildStats(List<double> samples, string label)
    {
        double avg = samples.Average();
        double jitter = samples.Count > 1 ? samples.Max() - samples.Min() : 0;
        return new LatencyMeasurement(true, Math.Round(avg, 1), Math.Round(jitter, 1), label);
    }
}
