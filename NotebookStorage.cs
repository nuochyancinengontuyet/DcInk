using System.IO;
using System.Text.Json;
using System.Windows.Ink;

namespace DcInk;

public sealed record NotebookState(
    List<NotebookPage> Pages,
    string ActivePageId,
    List<string> LoadErrors);

public static class NotebookStorage
{
    private sealed class NotebookManifest
    {
        public string ActivePageId { get; set; } = string.Empty;
        public List<PageManifestEntry> Pages { get; set; } = [];
    }

    private sealed class PageManifestEntry
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public bool IsFavorite { get; set; }
        public string? PaperStyle { get; set; }
        public string? ActiveLayerId { get; set; }
        public List<LayerManifestEntry>? Layers { get; set; }
    }

    private sealed class LayerManifestEntry
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsVisible { get; set; } = true;
        public bool IsLocked { get; set; }
        public double Opacity { get; set; } = 1.0;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string DefaultDataDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DcInk");

    public static NotebookState Load(string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        var manifestPath = Path.Combine(root, "notebook.json");
        var pagesDir = Path.Combine(root, "pages");
        var loadErrors = new List<string>();

        if (File.Exists(manifestPath))
        {
            try
            {
                var json = File.ReadAllText(manifestPath);
                var manifest = JsonSerializer.Deserialize<NotebookManifest>(json, JsonOptions);
                if (manifest is { Pages.Count: > 0 })
                {
                    var pages = new List<NotebookPage>();
                    foreach (var entry in manifest.Pages)
                    {
                        if (string.IsNullOrWhiteSpace(entry.Id))
                        {
                            continue;
                        }

                        var title = string.IsNullOrWhiteSpace(entry.Title) ? "Trang mới" : entry.Title.Trim();
                        var paperStyle = Enum.TryParse<PaperStyle>(entry.PaperStyle, ignoreCase: true, out var parsedStyle)
                            ? parsedStyle
                            : PaperStyle.Plain;

                        if (entry.Layers is { Count: > 0 })
                        {
                            var loadedLayers = new List<PageLayer>();
                            foreach (var layerEntry in entry.Layers)
                            {
                                if (string.IsNullOrWhiteSpace(layerEntry.Id))
                                {
                                    continue;
                                }

                                var layerName = string.IsNullOrWhiteSpace(layerEntry.Name)
                                    ? $"Lớp {loadedLayers.Count + 1}"
                                    : layerEntry.Name.Trim();
                                var layerPath = GetLayerPath(root, entry.Id, layerEntry.Id);
                                var result = InkStorage.LoadWithStatus(layerPath);
                                if (result.HasError)
                                {
                                    loadErrors.Add($"Trang \"{title}\" / {layerName}: {result.ErrorMessage}");
                                }

                                loadedLayers.Add(new PageLayer(
                                    layerEntry.Id,
                                    layerName,
                                    result.Strokes,
                                    layerEntry.IsVisible,
                                    layerEntry.IsLocked,
                                    layerEntry.Opacity <= 0 ? 1.0 : layerEntry.Opacity,
                                    result.ErrorMessage));
                            }

                            if (loadedLayers.Count > 0)
                            {
                                pages.Add(new NotebookPage(
                                    entry.Id,
                                    title,
                                    paperStyle: paperStyle,
                                    layers: loadedLayers,
                                    activeLayerId: entry.ActiveLayerId)
                                {
                                    IsFavorite = entry.IsFavorite
                                });
                                continue;
                            }
                        }

                        // Legacy single-layer page file (<pageId>.isf)
                        var legacyPagePath = Path.Combine(pagesDir, $"{entry.Id}.isf");
                        var legacyResult = InkStorage.LoadWithStatus(legacyPagePath);
                        if (legacyResult.HasError)
                        {
                            loadErrors.Add($"Trang \"{title}\": {legacyResult.ErrorMessage}");
                        }

                        pages.Add(new NotebookPage(
                            entry.Id,
                            title,
                            legacyResult.Strokes,
                            legacyResult.ErrorMessage,
                            paperStyle)
                        {
                            IsFavorite = entry.IsFavorite,
                            NeedsLayerMigration = true
                        });
                    }

                    if (pages.Count > 0)
                    {
                        var activeId = pages.Any(p => p.Id == manifest.ActivePageId)
                            ? manifest.ActivePageId
                            : pages[0].Id;
                        return new NotebookState(pages, activeId, loadErrors);
                    }
                }
                else
                {
                    loadErrors.Add("File danh sách trang (notebook.json) rỗng hoặc không hợp lệ.");
                }
            }
            catch (Exception ex)
            {
                loadErrors.Add($"Không thể đọc file danh sách trang (notebook.json): {ex.Message}");
            }
        }

        // Migrate legacy single-page autosave.isf if present
        var legacyPath = Path.Combine(root, "autosave.isf");
        StrokeCollection initialStrokes;
        string? legacyError = null;
        if (File.Exists(legacyPath))
        {
            var legacyResult = InkStorage.LoadWithStatus(legacyPath);
            initialStrokes = legacyResult.Strokes;
            if (legacyResult.HasError)
            {
                legacyError = legacyResult.ErrorMessage;
                loadErrors.Add($"Trang 1 (dữ liệu cũ): {legacyResult.ErrorMessage}");
            }
        }
        else
        {
            initialStrokes = new StrokeCollection();
        }

        var firstPage = new NotebookPage(CreatePageId(), "Trang 1", initialStrokes, legacyError)
        {
            NeedsLayerMigration = File.Exists(legacyPath)
        };
        return new NotebookState([firstPage], firstPage.Id, loadErrors);
    }

    public static bool ManifestExists(string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        return File.Exists(Path.Combine(root, "notebook.json"));
    }

    public static void SaveAll(IEnumerable<NotebookPage> pages, string activePageId, string? dataDirectory = null)
    {
        var pageList = pages.ToList();
        var root = dataDirectory ?? DefaultDataDirectory;
        var pagesDir = Path.Combine(root, "pages");
        Directory.CreateDirectory(pagesDir);

        foreach (var page in pageList)
        {
            SavePageStrokes(page, root);
        }

        SaveManifest(pageList, activePageId, root);
    }

    public static void SavePageStrokes(NotebookPage page, string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        foreach (var layer in page.Layers)
        {
            if (!layer.HasLoadError)
            {
                SaveLayerStrokes(page.Id, layer, root);
            }
        }

        page.NeedsLayerMigration = page.NeedsLayerMigration && page.HasLoadError;
    }

    public static void SaveLayerStrokes(string pageId, PageLayer layer, string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        var pagesDir = Path.Combine(root, "pages");
        Directory.CreateDirectory(pagesDir);

        var layerPath = GetLayerPath(root, pageId, layer.Id);
        InkStorage.Save(layer.Strokes, layerPath);
    }

    public static void SaveManifest(IEnumerable<NotebookPage> pages, string activePageId, string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        Directory.CreateDirectory(root);

        // A title, order or favorite change can be saved before any ink is edited.
        // Copy legacy ink first so the new manifest never points at missing layers.
        var pageList = pages.ToList();
        foreach (var page in pageList.Where(p => p.NeedsLayerMigration))
        {
            if (page.HasLoadError)
            {
                throw new InvalidDataException($"Không thể chuyển trang “{page.Title}” sang định dạng mới vì lỗi đọc nét.");
            }

            SavePageStrokes(page, root);
        }

        var manifest = new NotebookManifest
        {
            ActivePageId = activePageId,
            Pages = pageList.Select(p => new PageManifestEntry
            {
                Id = p.Id,
                Title = p.Title,
                IsFavorite = p.IsFavorite,
                PaperStyle = p.PaperStyle.ToString(),
                ActiveLayerId = p.ActiveLayer.Id,
                Layers = p.Layers.Select(l => new LayerManifestEntry
                {
                    Id = l.Id,
                    Name = l.Name,
                    IsVisible = l.IsVisible,
                    IsLocked = l.IsLocked,
                    Opacity = l.Opacity
                }).ToList()
            }).ToList()
        };

        var manifestPath = Path.Combine(root, "notebook.json");
        var tempPath = manifestPath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(manifest, JsonOptions));
        File.Move(tempPath, manifestPath, overwrite: true);
    }

    public static void DeletePageFiles(NotebookPage page, string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        DeleteFileQuietly(Path.Combine(root, "pages", $"{page.Id}.isf"));
        foreach (var layer in page.Layers)
        {
            DeleteLayerFile(page.Id, layer.Id, root);
        }
    }

    public static void DeleteLayerFile(string pageId, string layerId, string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        DeleteFileQuietly(GetLayerPath(root, pageId, layerId));
    }

    private static string GetLayerPath(string root, string pageId, string layerId) =>
        Path.Combine(root, "pages", $"{pageId}_{layerId}.isf");

    private static void DeleteFileQuietly(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch
        {
            // Ignore best-effort cleanup failure after manifest has already been updated.
        }
    }

    public static string CreatePageId() => CreateId();

    public static string CreateId() => Guid.NewGuid().ToString("N")[..10];
}
