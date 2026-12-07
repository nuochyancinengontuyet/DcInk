using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DcInk;

public static class PdfExporter
{
    private const double RenderDpi = 192.0; // 2x crisp rendering for 96-DPI WPF logical units

    public static RenderTargetBitmap RenderPageToBitmap(
        NotebookPage page,
        int pageWidth,
        int pageHeight,
        double dpi = RenderDpi)
    {
        var scale = dpi / 96.0;
        var pixelWidth = Math.Max(1, (int)Math.Ceiling(pageWidth * scale));
        var pixelHeight = Math.Max(1, (int)Math.Ceiling(pageHeight * scale));

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            PaperRenderer.DrawPaper(dc, pageWidth, pageHeight, page.PaperStyle);
            // Render visible layers from bottom (last index) to top (index 0)
            for (var i = page.Layers.Count - 1; i >= 0; i--)
            {
                var layer = page.Layers[i];
                if (!layer.IsVisible || layer.Strokes.Count == 0)
                {
                    continue;
                }

                dc.PushOpacity(layer.Opacity);
                layer.Strokes.Draw(dc);
                dc.Pop();
            }
        }

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    public static RenderTargetBitmap RenderPageToBitmap(
        StrokeCollection strokes,
        PaperStyle paperStyle,
        int pageWidth,
        int pageHeight,
        double dpi = RenderDpi)
    {
        var tempPage = new NotebookPage("tmp", "tmp", strokes, paperStyle: paperStyle);
        return RenderPageToBitmap(tempPage, pageWidth, pageHeight, dpi);
    }

    public static ImageSource RenderThumbnail(
        NotebookPage page,
        int pageWidth,
        int pageHeight,
        int thumbWidth = 232,
        int thumbHeight = 162)
    {
        var scaleX = (double)thumbWidth / pageWidth;
        var scaleY = (double)thumbHeight / pageHeight;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(scaleX, scaleY));
            PaperRenderer.DrawPaper(dc, pageWidth, pageHeight, page.PaperStyle);
            for (var i = page.Layers.Count - 1; i >= 0; i--)
            {
                var layer = page.Layers[i];
                if (!layer.IsVisible || layer.Strokes.Count == 0)
                {
                    continue;
                }

                dc.PushOpacity(layer.Opacity);
                layer.Strokes.Draw(dc);
                dc.Pop();
            }
            dc.Pop();
        }

        var bitmap = new RenderTargetBitmap(thumbWidth, thumbHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    public static ImageSource RenderLayerThumbnail(
        StrokeCollection strokes,
        int pageWidth,
        int pageHeight,
        int thumbWidth = 84,
        int thumbHeight = 58)
    {
        var scaleX = (double)thumbWidth / pageWidth;
        var scaleY = (double)thumbHeight / pageHeight;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(scaleX, scaleY));
            var bg = new SolidColorBrush(Color.FromArgb(220, 255, 253, 249));
            bg.Freeze();
            dc.DrawRectangle(bg, null, new Rect(0, 0, pageWidth, pageHeight));
            strokes.Draw(dc);
            dc.Pop();
        }

        var bitmap = new RenderTargetBitmap(thumbWidth, thumbHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    public static ImageSource RenderThumbnail(
        StrokeCollection strokes,
        PaperStyle paperStyle,
        int pageWidth,
        int pageHeight,
        int thumbWidth = 232,
        int thumbHeight = 162)
    {
        var tempPage = new NotebookPage("tmp", "tmp", strokes, paperStyle: paperStyle);
        return RenderThumbnail(tempPage, pageWidth, pageHeight, thumbWidth, thumbHeight);
    }

    public static void ExportNotebook(
        IReadOnlyList<NotebookPage> pages,
        string outputPath,
        int pageWidth,
        int pageHeight)
    {
        if (pages.Count == 0)
        {
            throw new InvalidOperationException("Không có trang nào để xuất PDF.");
        }

        // Exact 1200:840 aspect ratio in PDF points (11.67 x 8.17 inches, close to A4 landscape)
        var pdfWidthPt = pageWidth * 0.7;
        var pdfHeightPt = pageHeight * 0.7;

        var encodedPages = new List<(byte[] JpegBytes, int PixelWidth, int PixelHeight)>(pages.Count);
        foreach (var page in pages)
        {
            var bitmap = RenderPageToBitmap(page, pageWidth, pageHeight, RenderDpi);
            var encoder = new JpegBitmapEncoder { QualityLevel = 92 };
            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            using var jpegStream = new MemoryStream();
            encoder.Save(jpegStream);
            encodedPages.Add((jpegStream.ToArray(), bitmap.PixelWidth, bitmap.PixelHeight));
        }

        WritePdfDocument(outputPath, encodedPages, pdfWidthPt, pdfHeightPt);
    }

    private static void WritePdfDocument(
        string outputPath,
        IReadOnlyList<(byte[] JpegBytes, int PixelWidth, int PixelHeight)> pages,
        double pdfWidthPt,
        double pdfHeightPt)
    {
        var totalObjects = 2 + pages.Count * 3;
        var offsets = new long[totalObjects + 1];

        using var stream = File.Create(outputPath);

        // PDF 1.4 header with binary comment marker
        WriteAscii(stream, "%PDF-1.4\n");
        stream.Write([0x25, 0xE2, 0xE3, 0xCF, 0xD3, 0x0A]);

        // Object 1: Catalog
        offsets[1] = stream.Position;
        WriteAscii(stream, "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        // Object 2: Pages root
        offsets[2] = stream.Position;
        var kidsBuilder = new StringBuilder();
        for (var i = 0; i < pages.Count; i++)
        {
            var pageObjId = 5 + i * 3;
            if (i > 0)
            {
                kidsBuilder.Append(' ');
            }

            kidsBuilder.Append(pageObjId).Append(" 0 R");
        }

        WriteAscii(stream, $"2 0 obj\n<< /Type /Pages /Kids [{kidsBuilder}] /Count {pages.Count} >>\nendobj\n");

        var widthStr = pdfWidthPt.ToString("0.##", CultureInfo.InvariantCulture);
        var heightStr = pdfHeightPt.ToString("0.##", CultureInfo.InvariantCulture);

        // Page objects (Image XObject, Content Stream, Page)
        for (var i = 0; i < pages.Count; i++)
        {
            var (jpegBytes, pixelWidth, pixelHeight) = pages[i];
            var imgObjId = 3 + i * 3;
            var contentObjId = 4 + i * 3;
            var pageObjId = 5 + i * 3;

            offsets[imgObjId] = stream.Position;
            WriteAscii(
                stream,
                $"{imgObjId} 0 obj\n" +
                $"<< /Type /XObject /Subtype /Image /Width {pixelWidth} /Height {pixelHeight} " +
                $"/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpegBytes.Length} >>\n" +
                "stream\n");
            stream.Write(jpegBytes, 0, jpegBytes.Length);
            WriteAscii(stream, "\nendstream\nendobj\n");

            var contentBytes = Encoding.ASCII.GetBytes($"q {widthStr} 0 0 {heightStr} 0 0 cm /Im0 Do Q\n");
            offsets[contentObjId] = stream.Position;
            WriteAscii(
                stream,
                $"{contentObjId} 0 obj\n" +
                $"<< /Length {contentBytes.Length} >>\n" +
                "stream\n");
            stream.Write(contentBytes, 0, contentBytes.Length);
            WriteAscii(stream, "endstream\nendobj\n");

            offsets[pageObjId] = stream.Position;
            WriteAscii(
                stream,
                $"{pageObjId} 0 obj\n" +
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {widthStr} {heightStr}] " +
                $"/Resources << /XObject << /Im0 {imgObjId} 0 R >> >> /Contents {contentObjId} 0 R >>\n" +
                "endobj\n");
        }

        // Cross-reference table
        var xrefOffset = stream.Position;
        WriteAscii(stream, $"xref\n0 {totalObjects + 1}\n");
        WriteAscii(stream, "0000000000 65535 f \n");
        for (var objId = 1; objId <= totalObjects; objId++)
        {
            WriteAscii(stream, $"{offsets[objId]:D10} 00000 n \n");
        }

        // Trailer
        WriteAscii(
            stream,
            $"trailer\n<< /Size {totalObjects + 1} /Root 1 0 R >>\n" +
            $"startxref\n{xrefOffset}\n%%EOF\n");
    }

    private static void WriteAscii(Stream stream, string text)
    {
        var bytes = Encoding.ASCII.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }
}
