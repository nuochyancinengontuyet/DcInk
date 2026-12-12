using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DcInk.Smoke;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var temp = Directory.CreateTempSubdirectory("DcInk-SMOKE-");
        try
        {
            CheckGeometry();
            CheckLegacy(Path.Combine(temp.FullName, "legacy"));
            var pages = RoundTrip(temp.FullName);
            CheckRendering(temp.FullName, pages);
            CheckCorruptLayer(temp.FullName);
            Console.WriteLine("PASS: shapes, legacy ink, notebook, thumbnails, layer visibility and PDF");
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static void CheckGeometry()
    {
        foreach (var shape in new[] { ShapeKind.Ellipse, ShapeKind.Triangle })
        {
            foreach (var end in new[] { new Point(290, 250), new Point(110, 150) })
            {
                var points = ShapeStrokeBuilder.BuildPoints(shape, new Point(200, 200), end, constrain: true);
                Check(points.Count > 3 && points[0] == points[^1], $"Open shape: {shape}");
                var width = points.Max(p => p.X) - points.Min(p => p.X);
                var height = points.Max(p => p.Y) - points.Min(p => p.Y);
                var ratio = shape == ShapeKind.Ellipse ? 1.0 : Math.Sqrt(3) / 2;
                Check(Math.Abs(height / width - ratio) < 0.0001, $"Shift constraint: {shape}");
                var bounds = new Rect(0, 0, 300, 210);
                var clipped = ShapeStrokeBuilder.BuildPoints(shape, new Point(200, 200), end, true, bounds);
                Check(clipped.All(point => bounds.Contains(point)), $"Outside sheet: {shape}");
            }
        }
    }

    private static StrokeCollection Ink(ShapeKind shape) =>
        new() { ShapeStrokeBuilder.CreateStroke(shape, new Point(50, 40), new Point(250, 175), Colors.Teal, 8) };

    private static void CheckLegacy(string folder)
    {
        InkStorage.Save(Ink(ShapeKind.Line), Path.Combine(folder, "pages", "old.isf"));
        File.WriteAllText(Path.Combine(folder, "notebook.json"), """
            {"ActivePageId":"old","Pages":[{"Id":"old","Title":"Ghi chú","PaperStyle":"Ruled"}]}
            """);
        var state = NotebookStorage.Load(folder);
        var page = state.Pages.Single();
        Check(state.LoadErrors.Count == 0 && page.StrokeCount == 1 && !page.IsFavorite
            && page.PaperStyle == PaperStyle.Ruled, "Legacy page or defaults");
        page.IsFavorite = true;
        NotebookStorage.SaveManifest(state.Pages, page.Id, folder);
        Check(NotebookStorage.Load(folder).Pages.Single() is { IsFavorite: true, StrokeCount: 1 },
            "Metadata-only change lost legacy ink");
    }

    private static void CheckCorruptLayer(string folder)
    {
        var file = Path.Combine(folder, "pages", "a_upper.isf");
        File.WriteAllBytes(file, Array.Empty<byte>());
        var state = NotebookStorage.Load(folder);
        var page = state.Pages[1];
        Check(state.LoadErrors.Count == 1 && page.Layers[0].HasLoadError, "Corrupt layer went unnoticed");
        page.ActiveLayer.Strokes.Add(Ink(ShapeKind.Line));
        NotebookStorage.SavePageStrokes(page, folder);
        Check(new FileInfo(file).Length == 0 && NotebookStorage.Load(folder).Pages[1].StrokeCount == 2,
            "An edit should save healthy layers and preserve unreadable files");
    }

    private static List<NotebookPage> RoundTrip(string folder)
    {
        var upper = new PageLayer("upper", "Ẩn", Ink(ShapeKind.Ellipse), isVisible: false, isLocked: true);
        var lower = new PageLayer("lower", "Bài tập", Ink(ShapeKind.Triangle), opacity: 0.6);
        var first = new NotebookPage("a", "Hình học", paperStyle: PaperStyle.Dotted,
            layers: [upper, lower], activeLayerId: lower.Id) { IsFavorite = true };
        var second = new NotebookPage("b", "Ghi nhớ", paperStyle: PaperStyle.Cornell);

        NotebookStorage.SaveAll([second, first], first.Id, folder);
        var state = NotebookStorage.Load(folder);
        Check(state.LoadErrors.Count == 0 && state.ActivePageId == first.Id, "Loading or active page");
        Check(state.Pages is [{ Id: "b", PaperStyle: PaperStyle.Cornell, IsFavorite: false },
            { Id: "a", Title: "Hình học", PaperStyle: PaperStyle.Dotted, IsFavorite: true }], "Page metadata/order");
        var page = state.Pages[1];
        Check(page.Layers is [{ Id: "upper", IsVisible: false, IsLocked: true, StrokeCount: 1 },
            { Id: "lower", Name: "Bài tập", Opacity: 0.6, StrokeCount: 1 }], "Layer settings or ink");
        Check(page.ActiveLayer == page.Layers[1] && page.Strokes[0].DrawingAttributes.Color == Colors.Teal,
            "Active layer or ink color");
        return state.Pages;
    }

    private static byte[] Pixels(ImageSource source)
    {
        var image = (BitmapSource)source;
        var stride = image.PixelWidth * 4;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    private static void CheckRendering(string folder, List<NotebookPage> pages)
    {
        static byte[] Preview(PaperStyle style) =>
            Pixels(PdfExporter.RenderThumbnail(new StrokeCollection(), style, 1200, 840));
        var plain = Preview(PaperStyle.Plain);
        var dotted = Preview(PaperStyle.Dotted);
        var cornell = Preview(PaperStyle.Cornell);
        Check(!plain.SequenceEqual(dotted) && !plain.SequenceEqual(cornell) && !dotted.SequenceEqual(cornell),
            "Missing or identical paper patterns");

        var page = pages[1];
        var hidden = Pixels(PdfExporter.RenderPageToBitmap(page, 300, 210, 96));
        page.Layers[0].IsVisible = true;
        var shown = Pixels(PdfExporter.RenderPageToBitmap(page, 300, 210, 96));
        Check(!hidden.SequenceEqual(shown), "Hidden layer affects export incorrectly");

        var path = Path.Combine(folder, "notebook.pdf");
        PdfExporter.ExportNotebook(pages, path, 1200, 840);
        var pdf = File.ReadAllText(path, Encoding.Latin1);
        Check(pdf.StartsWith("%PDF-", StringComparison.Ordinal) && pdf.Contains("/Count 2 ")
            && pdf.TrimEnd().EndsWith("%%EOF", StringComparison.Ordinal), "Incomplete multi-page PDF");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
