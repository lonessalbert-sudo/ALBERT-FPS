using System.Windows.Media;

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

    public Brush TagBrush => Level switch
    {
        LogLevel.Success => new SolidColorBrush(Color.FromRgb(34, 197, 94)),
        LogLevel.Warning => new SolidColorBrush(Color.FromRgb(245, 158, 11)),
        LogLevel.Error   => new SolidColorBrush(Color.FromRgb(239, 68, 68)),
        LogLevel.Section => new SolidColorBrush(Color.FromRgb(192, 132, 252)),
        _                => new SolidColorBrush(Color.FromRgb(148, 163, 184))
    };

    public Brush MessageBrush => Level switch
    {
        LogLevel.Error   => new SolidColorBrush(Color.FromRgb(252, 165, 165)),
        LogLevel.Warning => new SolidColorBrush(Color.FromRgb(253, 230, 138)),
        LogLevel.Section => new SolidColorBrush(Color.FromRgb(233, 213, 255)),
        _                => new SolidColorBrush(Color.FromRgb(241, 245, 249))
    };
}
