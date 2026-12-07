using System.IO;
using System.Windows.Ink;

namespace DcInk;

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

    public static StrokeCollection Load(string? path = null)
    {
        var targetPath = path ?? DefaultAutoSavePath;
        if (!File.Exists(targetPath))
        {
            return new StrokeCollection();
        }

        try
        {
            using var stream = File.OpenRead(targetPath);
            if (stream.Length == 0)
            {
                return new StrokeCollection();
            }

            return new StrokeCollection(stream);
        }
        catch
        {
            return new StrokeCollection();
        }
    }
}
