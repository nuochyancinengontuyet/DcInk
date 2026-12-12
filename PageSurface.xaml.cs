using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;

namespace DcInk;

// A live editor for one sheet. The viewport retains only nearby sheets.
public partial class PageSurface : Grid
{
    public NotebookPage Page { get; }

    public PageSurface(NotebookPage page)
    {
        InitializeComponent();
        Page = page;
        Paper.Background = PaperRenderer.CreatePaperBrush((int)Width, (int)Height, page.PaperStyle);
        SyncLayers();
    }

    public void SyncLayers()
    {
        var active = Page.ActiveLayer;
        if (Ink.Strokes != active.Strokes) Ink.Strokes = active.Strokes;
        Ink.Opacity = active.IsVisible ? active.Opacity : 0;
        Ink.IsHitTestVisible = active.IsVisible && !active.IsLocked;
        Ink.IsEnabled = Ink.IsHitTestVisible;

        ClearPresenters();
        var host = Below;
        for (int i = Page.Layers.Count - 1; i >= 0; i--)
        {
            var layer = Page.Layers[i];
            if (layer == active)
            {
                host = Above;
                continue;
            }
            if (!layer.IsVisible) continue;
            host.Children.Add(new InkPresenter
            {
                Width = Width,
                Height = Height,
                Strokes = layer.Strokes,
                Opacity = layer.Opacity,
                IsHitTestVisible = false
            });
        }
    }

    public void Disconnect()
    {
        Ink.Strokes = new StrokeCollection();
        ClearPresenters();
    }

    private void ClearPresenters()
    {
        // Detach old presenters from long-lived strokes on layer changes as well as scrolling.
        foreach (var host in new[] { Below, Above })
        {
            foreach (InkPresenter presenter in host.Children)
            {
                presenter.Strokes = new StrokeCollection();
            }
            host.Children.Clear();
        }
    }
}
