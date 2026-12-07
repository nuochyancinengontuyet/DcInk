using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Ink;
using System.Windows.Media;

namespace DcInk;

public enum PaperStyle
{
    Plain,
    Ruled,
    Grid
}

public interface IHistoryAction
{
    void Undo(StrokeCollection targetStrokes);
    void Redo(StrokeCollection targetStrokes);
}

public sealed record StrokeChange(StrokeCollection Added, StrokeCollection Removed) : IHistoryAction
{
    public void Undo(StrokeCollection targetStrokes)
    {
        if (Added.Count > 0)
        {
            targetStrokes.Remove(Added);
        }

        if (Removed.Count > 0)
        {
            targetStrokes.Add(Removed);
        }
    }

    public void Redo(StrokeCollection targetStrokes)
    {
        if (Removed.Count > 0)
        {
            targetStrokes.Remove(Removed);
        }

        if (Added.Count > 0)
        {
            targetStrokes.Add(Added);
        }
    }
}

public sealed record StrokeTransformChange(
    IReadOnlyList<Stroke> Strokes,
    Matrix ForwardTransform,
    Matrix InverseTransform) : IHistoryAction
{
    public void Undo(StrokeCollection targetStrokes)
    {
        foreach (var stroke in Strokes)
        {
            if (targetStrokes.Contains(stroke))
            {
                stroke.Transform(InverseTransform, applyToStylusTip: false);
            }
        }
    }

    public void Redo(StrokeCollection targetStrokes)
    {
        foreach (var stroke in Strokes)
        {
            if (targetStrokes.Contains(stroke))
            {
                stroke.Transform(ForwardTransform, applyToStylusTip: false);
            }
        }
    }
}

public sealed class NotebookPage : INotifyPropertyChanged
{
    private string _title;
    private int _strokeCount;
    private string? _loadError;
    private PaperStyle _paperStyle;
    private ImageSource? _thumbnail;

    public NotebookPage(
        string id,
        string title,
        StrokeCollection? strokes = null,
        string? loadError = null,
        PaperStyle paperStyle = PaperStyle.Plain)
    {
        Id = id;
        _title = title;
        Strokes = strokes ?? new StrokeCollection();
        _strokeCount = Strokes.Count;
        _loadError = loadError;
        _paperStyle = paperStyle;
    }

    public string Id { get; }

    public string Title
    {
        get => _title;
        set
        {
            if (_title != value)
            {
                _title = value;
                OnPropertyChanged();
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
        _ => "Trơn"
    };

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

    public StrokeCollection Strokes { get; }

    public Stack<IHistoryAction> UndoStack { get; } = new();

    public Stack<IHistoryAction> RedoStack { get; } = new();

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
                OnPropertyChanged(nameof(StrokeCountLabel));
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
                OnPropertyChanged(nameof(StrokeCountLabel));
            }
        }
    }

    public string StrokeCountLabel => HasLoadError ? "Lỗi đọc nét" : $"{StrokeCount} nét";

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
