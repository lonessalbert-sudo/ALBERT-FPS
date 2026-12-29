namespace AlbertFpsOptimizer.Models;

public sealed class AuditItem
{
    public string Id { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string ImpactBadge { get; init; } = string.Empty;
    public bool IsInformational { get; init; }
    public bool IsOptimized { get; init; }
    public string DetailText { get; init; } = string.Empty;

    public string StatusLabel => IsInformational
        ? "[INFO     ]"
        : (IsOptimized ? "[OTIMIZADO]" : "[PENDENTE ]");
}
