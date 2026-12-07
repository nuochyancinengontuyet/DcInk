using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Ink;

namespace DcInk;

public sealed record StrokeChange(StrokeCollection Added, StrokeCollection Removed);

public sealed class NotebookPage : INotifyPropertyChanged
{
    private string _title;
    private int _strokeCount;

    public NotebookPage(string id, string title, StrokeCollection? strokes = null)
    {
        Id = id;
        _title = title;
        Strokes = strokes ?? new StrokeCollection();
        _strokeCount = Strokes.Count;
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

    public StrokeCollection Strokes { get; }

    public Stack<StrokeChange> UndoStack { get; } = new();

    public Stack<StrokeChange> RedoStack { get; } = new();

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

    public string StrokeCountLabel => $"{StrokeCount} nét";

    public void RefreshStrokeCount()
    {
        StrokeCount = Strokes.Count;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
