using System.IO;
using System.Text.Json;
using System.Windows.Ink;

namespace DcInk;

public sealed record NotebookState(List<NotebookPage> Pages, string ActivePageId);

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
                        var pagePath = Path.Combine(pagesDir, $"{entry.Id}.isf");
                        var strokes = InkStorage.Load(pagePath);
                        pages.Add(new NotebookPage(entry.Id, title, strokes));
                    }

                    if (pages.Count > 0)
                    {
                        var activeId = pages.Any(p => p.Id == manifest.ActivePageId)
                            ? manifest.ActivePageId
                            : pages[0].Id;
                        return new NotebookState(pages, activeId);
                    }
                }
            }
            catch
            {
                // Fall back to legacy autosave or fresh notebook if manifest is corrupted.
            }
        }

        // Migrate legacy single-page autosave.isf if present
        var legacyPath = Path.Combine(root, "autosave.isf");
        var initialStrokes = File.Exists(legacyPath)
            ? InkStorage.Load(legacyPath)
            : new StrokeCollection();

        var firstPage = new NotebookPage(CreatePageId(), "Trang 1", initialStrokes);
        return new NotebookState([firstPage], firstPage.Id);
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
        var pagesDir = Path.Combine(root, "pages");
        Directory.CreateDirectory(pagesDir);

        var pagePath = Path.Combine(pagesDir, $"{page.Id}.isf");
        InkStorage.Save(page.Strokes, pagePath);
    }

    public static void SaveManifest(IEnumerable<NotebookPage> pages, string activePageId, string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        Directory.CreateDirectory(root);

        var manifest = new NotebookManifest
        {
            ActivePageId = activePageId,
            Pages = pages.Select(p => new PageManifestEntry
            {
                Id = p.Id,
                Title = p.Title
            }).ToList()
        };

        var manifestPath = Path.Combine(root, "notebook.json");
        var tempPath = manifestPath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(manifest, JsonOptions));
        File.Move(tempPath, manifestPath, overwrite: true);
    }

    public static void DeletePageFile(string pageId, string? dataDirectory = null)
    {
        var root = dataDirectory ?? DefaultDataDirectory;
        var pagePath = Path.Combine(root, "pages", $"{pageId}.isf");
        if (File.Exists(pagePath))
        {
            try
            {
                File.Delete(pagePath);
            }
            catch
            {
                // Ignore best-effort cleanup failure.
            }
        }
    }

    public static string CreatePageId() => Guid.NewGuid().ToString("N")[..10];
}
