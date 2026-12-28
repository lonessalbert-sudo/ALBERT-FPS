using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace AlbertFpsOptimizer.Models;

public sealed class AuditItem : INotifyPropertyChanged
{
    private bool _isOptimized;
    private string _detailText = string.Empty;
    private bool _isInformational;

    public string Id { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string ImpactBadge { get; init; } = string.Empty;

    public bool IsInformational
    {
        get => _isInformational;
        set
        {
            if (_isInformational != value)
            {
                _isInformational = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusLabel));
                OnPropertyChanged(nameof(StatusForeground));
                OnPropertyChanged(nameof(StatusBackground));
            }
        }
    }

    public bool IsOptimized
    {
        get => _isOptimized;
        set
        {
            if (_isOptimized != value)
            {
                _isOptimized = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusLabel));
                OnPropertyChanged(nameof(StatusForeground));
                OnPropertyChanged(nameof(StatusBackground));
            }
        }
    }

    public string DetailText
    {
        get => _detailText;
        set
        {
            if (_detailText != value)
            {
                _detailText = value;
                OnPropertyChanged();
            }
        }
    }

    public string StatusLabel => IsInformational
        ? "[INFO]"
        : (IsOptimized ? "[OTIMIZADO]" : "[PENDENTE]");

    public Brush StatusForeground => IsInformational
        ? new SolidColorBrush(Color.FromRgb(192, 132, 252))
        : (IsOptimized
            ? new SolidColorBrush(Color.FromRgb(34, 197, 94))
            : new SolidColorBrush(Color.FromRgb(245, 158, 11)));

    public Brush StatusBackground => IsInformational
        ? new SolidColorBrush(Color.FromArgb(34, 147, 51, 234))
        : (IsOptimized
            ? new SolidColorBrush(Color.FromArgb(34, 34, 197, 94))
            : new SolidColorBrush(Color.FromArgb(34, 245, 158, 11)));

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
