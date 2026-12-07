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
        public string? PaperStyle { get; set; }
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
                        var pagePath = Path.Combine(pagesDir, $"{entry.Id}.isf");
                        var result = InkStorage.LoadWithStatus(pagePath);
                        if (result.HasError)
                        {
                            loadErrors.Add($"Trang \"{title}\": {result.ErrorMessage}");
                        }

                        pages.Add(new NotebookPage(entry.Id, title, result.Strokes, result.ErrorMessage, paperStyle));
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

        var firstPage = new NotebookPage(CreatePageId(), "Trang 1", initialStrokes, legacyError);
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
                Title = p.Title,
                PaperStyle = p.PaperStyle.ToString()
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
                // Ignore best-effort cleanup failure after manifest has already been updated.
            }
        }
    }

    public static string CreatePageId() => Guid.NewGuid().ToString("N")[..10];
}
