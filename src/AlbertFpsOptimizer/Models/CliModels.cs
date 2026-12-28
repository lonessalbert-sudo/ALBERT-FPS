using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace AlbertFpsOptimizer.Models;

public sealed class CliMenuOption : INotifyPropertyChanged
{
    private bool _isSelected;

    public string KeyCode { get; init; } = string.Empty;
    public string KeyDisplay => $"[{KeyCode}]";
    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public Brush KeyBrush { get; init; } = Brushes.Cyan;
    public Brush SubtitleBrush { get; init; } = Brushes.Gray;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class CliOutputLine
{
    public string PrefixText { get; init; } = string.Empty;
    public Brush PrefixBrush { get; init; } = new SolidColorBrush(Color.FromRgb(100, 116, 139));

    public string BadgeText { get; init; } = string.Empty;
    public Brush BadgeBrush { get; init; } = new SolidColorBrush(Color.FromRgb(192, 132, 252));

    public string MainText { get; init; } = string.Empty;
    public Brush MainBrush { get; init; } = new SolidColorBrush(Color.FromRgb(248, 250, 252));

    public string TrailingText { get; init; } = string.Empty;
    public Brush TrailingBrush { get; init; } = new SolidColorBrush(Color.FromRgb(148, 163, 184));

    public string PlainLine => $"{PrefixText}{BadgeText}{MainText}{TrailingText}".TrimEnd();
}
