namespace AlbertFpsOptimizer.Models;

public sealed class SystemHardwareInfo
{
    public string CpuName { get; init; } = "Processador Desconhecido";
    public int LogicalCores { get; init; } = Environment.ProcessorCount;
    public string GpuName { get; init; } = "Adaptador Gráfico Padrão";
    public double TotalRamGb { get; init; }
    public double AvailableRamGb { get; init; }
    public string OsCaption { get; init; } = "Windows 10/11";
    public int OsBuild { get; init; }
    public bool IsAdministrator { get; init; }
    public bool HasBattery { get; init; }
    public bool IsOnBattery { get; init; }
    public int WpfRenderTier { get; init; }
    public bool HagsSupported { get; init; }
    public bool HagsEnabled { get; init; }
    public string ActivePowerPlanGuid { get; set; } = string.Empty;
    public string ActivePowerPlanName { get; set; } = "Padrão";

    public string PowerSourceSummary
    {
        get
        {
            if (!HasBattery) return "Desktop (Energia AC)";
            return IsOnBattery ? "Notebook (Na Bateria)" : "Notebook (Conectado na Tomada)";
        }
    }

    public string RamSummary => $"{AvailableRamGb:F1} GB livres / {TotalRamGb:F1} GB";
    public string RenderTierSummary => WpfRenderTier >= 2 ? "Tier 2 (GPU DirectX 3D)" : $"Tier {WpfRenderTier}";
}
