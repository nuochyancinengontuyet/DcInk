using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Ink;
using System.Windows.Media;

namespace DcInk;

public enum PaperStyle
{
    Plain,
    Ruled,
    Grid,
    Dotted,
    Cornell
}

public interface IHistoryAction
{
    PageLayer TargetLayer { get; }
    void Undo();
    void Redo();
}

public sealed record StrokeChange(
    PageLayer TargetLayer,
    StrokeCollection Added,
    StrokeCollection Removed) : IHistoryAction
{
    public void Undo()
    {
        if (Added.Count > 0)
        {
            TargetLayer.Strokes.Remove(Added);
        }

        if (Removed.Count > 0)
        {
            TargetLayer.Strokes.Add(Removed);
        }
    }

    public void Redo()
    {
        if (Removed.Count > 0)
        {
            TargetLayer.Strokes.Remove(Removed);
        }

        if (Added.Count > 0)
        {
            TargetLayer.Strokes.Add(Added);
        }
    }
}

public sealed record StrokeTransformChange(
    PageLayer TargetLayer,
    IReadOnlyList<Stroke> Strokes,
    Matrix ForwardTransform,
    Matrix InverseTransform) : IHistoryAction
{
    public void Undo()
    {
        foreach (var stroke in Strokes)
        {
            if (TargetLayer.Strokes.Contains(stroke))
            {
                stroke.Transform(InverseTransform, applyToStylusTip: false);
            }
        }
    }

    public void Redo()
    {
        foreach (var stroke in Strokes)
        {
            if (TargetLayer.Strokes.Contains(stroke))
            {
                stroke.Transform(ForwardTransform, applyToStylusTip: false);
            }
        }
    }
}

public sealed class NotebookPage : INotifyPropertyChanged
{
    private string _title;
    private int _number;
    private bool _isFavorite;
    private PaperStyle _paperStyle;
    private PageLayer _activeLayer;
    private ImageSource? _thumbnail;

    public NotebookPage(
        string id,
        string title,
        StrokeCollection? strokes = null,
        string? loadError = null,
        PaperStyle paperStyle = PaperStyle.Plain,
        IEnumerable<PageLayer>? layers = null,
        string? activeLayerId = null)
    {
        Id = id;
        _title = title;
        _paperStyle = paperStyle;

        Layers = new ObservableCollection<PageLayer>();
        if (layers is not null)
        {
            foreach (var layer in layers)
            {
                Layers.Add(layer);
            }
        }

        if (Layers.Count == 0)
        {
            Layers.Add(new PageLayer(
                NotebookStorage.CreateId(),
                "Lớp 1",
                strokes ?? new StrokeCollection(),
                loadError: loadError));
        }

        _activeLayer = Layers.FirstOrDefault(l => l.Id == activeLayerId) ?? Layers[0];
    }

    public string Id { get; }

    public int Number
    {
        get => _number;
        internal set
        {
            if (_number == value) return;
            _number = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayTitle));
        }
    }

    public string DisplayTitle => Title == $"Trang {Number}" ? string.Empty : Title;

    internal bool NeedsLayerMigration { get; set; }

    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (_isFavorite != value)
            {
                _isFavorite = value;
                OnPropertyChanged();
            }
        }
    }

    public string Title
    {
        get => _title;
        set
        {
            if (_title != value)
            {
                _title = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }
    }

    public PaperStyle PaperStyle
    {
        get => _paperStyle;
        set
        {
            if (_paperStyle != value)
            {
                _paperStyle = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PaperStyleLabel));
            }
        }
    }

    public string PaperStyleLabel => PaperStyle switch
    {
        PaperStyle.Ruled => "Kẻ dòng",
        PaperStyle.Grid => "Ô ly",
        PaperStyle.Dotted => "Chấm",
        PaperStyle.Cornell => "Cornell",
        _ => "Trơn"
    };

    /// <summary>
    /// Layers ordered top-to-bottom for the Layers panel (index 0 is top-most).
    /// </summary>
    public ObservableCollection<PageLayer> Layers { get; }

    public PageLayer ActiveLayer
    {
        get => _activeLayer;
        set
        {
            if (!ReferenceEquals(_activeLayer, value) && Layers.Contains(value))
            {
                _activeLayer = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Strokes));
            }
        }
    }

    public StrokeCollection Strokes => ActiveLayer.Strokes;

    public Stack<IHistoryAction> UndoStack { get; } = new();

    public Stack<IHistoryAction> RedoStack { get; } = new();

    public int StrokeCount => Layers.Sum(l => l.Strokes.Count);

    public bool HasLoadError => Layers.Any(l => l.HasLoadError);

    public string StrokeCountLabel => HasLoadError ? "Lỗi đọc nét" : $"{StrokeCount} nét";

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
        foreach (var layer in Layers)
        {
            layer.RefreshStrokeCount();
        }

        OnPropertyChanged(nameof(StrokeCount));
        OnPropertyChanged(nameof(HasLoadError));
        OnPropertyChanged(nameof(StrokeCountLabel));
    }

    public void ClearLoadError()
    {
        foreach (var layer in Layers)
        {
            layer.ClearLoadError();
        }

        OnPropertyChanged(nameof(HasLoadError));
        OnPropertyChanged(nameof(StrokeCountLabel));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
