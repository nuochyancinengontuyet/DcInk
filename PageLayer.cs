using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Ink;
using System.Windows.Media;

namespace DcInk;

public sealed class PageLayer : INotifyPropertyChanged
{
    private string _name;
    private bool _isVisible;
    private bool _isLocked;
    private double _opacity;
    private int _strokeCount;
    private string? _loadError;
    private ImageSource? _thumbnail;

    public PageLayer(
        string id,
        string name,
        StrokeCollection? strokes = null,
        bool isVisible = true,
        bool isLocked = false,
        double opacity = 1.0,
        string? loadError = null)
    {
        Id = id;
        _name = name;
        Strokes = strokes ?? new StrokeCollection();
        _isVisible = isVisible;
        _isLocked = isLocked;
        _opacity = Math.Clamp(opacity, 0.05, 1.0);
        _strokeCount = Strokes.Count;
        _loadError = loadError;
    }

    public string Id { get; }

    public string Name
    {
        get => _name;
        set
        {
            if (_name != value)
            {
                _name = value;
                OnPropertyChanged();
            }
        }
    }

    public StrokeCollection Strokes { get; }

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible != value)
            {
                _isVisible = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(VisibilityIcon));
            }
        }
    }

    public bool IsLocked
    {
        get => _isLocked;
        set
        {
            if (_isLocked != value)
            {
                _isLocked = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LockIcon));
            }
        }
    }

    public double Opacity
    {
        get => _opacity;
        set
        {
            var clamped = Math.Clamp(value, 0.05, 1.0);
            if (Math.Abs(_opacity - clamped) > 0.001)
            {
                _opacity = clamped;
                OnPropertyChanged();
                OnPropertyChanged(nameof(OpacityPercentLabel));
            }
        }
    }

    public string VisibilityIcon => IsVisible ? "👁" : "⊘";

    public string LockIcon => IsLocked ? "🔒" : "🔓";

    public string OpacityPercentLabel => $"{Math.Round(Opacity * 100):0}%";

    public string? LoadError
    {
        get => _loadError;
        private set
        {
            if (_loadError != value)
            {
                _loadError = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasLoadError));
                OnPropertyChanged(nameof(StatusLabel));
            }
        }
    }

    public bool HasLoadError => !string.IsNullOrEmpty(_loadError);

    public int StrokeCount
    {
        get => _strokeCount;
        private set
        {
            if (_strokeCount != value)
            {
                _strokeCount = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusLabel));
            }
        }
    }

    public string StatusLabel => HasLoadError ? "Lỗi đọc nét" : $"{StrokeCount} nét · {OpacityPercentLabel}";

    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        set
        {
            if (!ReferenceEquals(_thumbnail, value))
            {
                _thumbnail = value;
                OnPropertyChanged();
            }
        }
    }

    public void RefreshStrokeCount()
    {
        if (HasLoadError && Strokes.Count > 0)
        {
            LoadError = null;
        }

        StrokeCount = Strokes.Count;
    }

    public void ClearLoadError()
    {
        LoadError = null;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
