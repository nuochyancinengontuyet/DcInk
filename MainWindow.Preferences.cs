using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace DcInk;

public partial class MainWindow
{
    // Keep optional workspace settings independent from the notebook and ink files.
    private sealed record Preferences(
        AppThemePreference Theme, bool ShowPages, bool ShowLayers,
        int PenColor, int MarkerColor, double PenSize, double MarkerSize, double EraserSize,
        bool Continuous = true, bool AutoAppend = true);

    private static string PreferencesFile => Path.Combine(NotebookStorage.DefaultDataDirectory, "workspace.json");

    private static int Rgb(Color c) => (c.R << 16) | (c.G << 8) | c.B;

    private static Color FromRgb(int rgb) =>
        Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private void LoadWorkspacePreferences()
    {
        if (!File.Exists(PreferencesFile)) return;
        try
        {
            var preferences = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(PreferencesFile));
            if (preferences is not
                {
                    PenSize: >= 1 and <= 36, MarkerSize: >= 1 and <= 36, EraserSize: >= 1 and <= 36,
                    PenColor: >= 0 and <= 0xFFFFFF, MarkerColor: >= 0 and <= 0xFFFFFF
                } || !Enum.IsDefined(preferences.Theme)) return;

            ThemeManager.ApplyTheme(preferences.Theme);
            SidebarToggleButton.IsChecked = preferences.ShowPages;
            LayerPanelToggleButton.IsChecked = preferences.ShowLayers;
            _penColor = FromRgb(preferences.PenColor);
            _highlighterColor = FromRgb(preferences.MarkerColor);
            _penSize = preferences.PenSize;
            _highlighterSize = preferences.MarkerSize;
            _eraserSize = preferences.EraserSize;
            _continuous = preferences.Continuous;
            AutoAppend.IsChecked = preferences.AutoAppend;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Optional settings must never prevent a notebook from opening.
            System.Diagnostics.Trace.WriteLine(e.Message);
        }
    }

    private void SaveWorkspacePreferences()
    {
        var focused = FocusButton.IsChecked == true;
        var preferences = new Preferences(
            ThemeManager.CurrentPreference,
            focused ? _restorePages : SidebarToggleButton.IsChecked == true,
            focused ? _restoreLayers : LayerPanelToggleButton.IsChecked == true,
            Rgb(_penColor), Rgb(_highlighterColor), _penSize, _highlighterSize, _eraserSize,
            _continuous, AutoAppend.IsChecked == true);
        try
        {
            Directory.CreateDirectory(NotebookStorage.DefaultDataDirectory);
            var temporary = PreferencesFile + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(preferences));
            File.Move(temporary, PreferencesFile, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine(e.Message);
        }
    }
}
