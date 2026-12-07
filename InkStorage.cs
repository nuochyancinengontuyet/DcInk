using System.IO;
using System.Windows.Ink;

namespace DcInk;

public sealed record InkLoadResult(StrokeCollection Strokes, string? ErrorMessage)
{
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
}

public static class InkStorage
{
    public static string DefaultAutoSavePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DcInk",
            "autosave.isf");

    public static void Save(StrokeCollection strokes, string? path = null)
    {
        var targetPath = path ?? DefaultAutoSavePath;
        var directory = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = targetPath + ".tmp";
        using (var stream = File.Create(tempPath))
        {
            strokes.Save(stream, compress: true);
        }

        File.Move(tempPath, targetPath, overwrite: true);
    }

    public static InkLoadResult LoadWithStatus(string? path = null)
    {
        var targetPath = path ?? DefaultAutoSavePath;
        if (!File.Exists(targetPath))
        {
            return new InkLoadResult(new StrokeCollection(), null);
        }

        try
        {
            using var stream = File.OpenRead(targetPath);
            if (stream.Length == 0)
            {
                return new InkLoadResult(
                    new StrokeCollection(),
                    $"File nét vẽ bị rỗng hoặc hỏng ({Path.GetFileName(targetPath)}).");
            }

            return new InkLoadResult(new StrokeCollection(stream), null);
        }
        catch (Exception ex)
        {
            return new InkLoadResult(
                new StrokeCollection(),
                $"Không thể đọc file nét vẽ ({Path.GetFileName(targetPath)}): {ex.Message}");
        }
    }

    public static StrokeCollection Load(string? path = null) => LoadWithStatus(path).Strokes;
}
