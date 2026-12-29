namespace AlbertFpsOptimizer.Models;

public enum LogLevel
{
    Info,
    Success,
    Warning,
    Error,
    Section
}

public sealed class LogEntry
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public LogLevel Level { get; init; } = LogLevel.Info;
    public string Message { get; init; } = string.Empty;

    public string TimeText => Timestamp.ToString("HH:mm:ss");

    public string TagText => Level switch
    {
        LogLevel.Success => "[OK]   ",
        LogLevel.Warning => "[AVISO]",
        LogLevel.Error   => "[ERRO] ",
        LogLevel.Section => "[ETAPA]",
        _                => "[INFO] "
    };

    public string FormattedLine => $"[{TimeText}] {TagText} {Message}";
}
