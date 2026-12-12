using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace DcInk;

public enum AppThemePreference
{
    System,
    Light,
    Dark
}

public static class ThemeManager
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaSystemBackdropType = 38;
    private const int DwmWcpRound = 2;
    private const int DwmSbtMainWindowMica = 2;
    private const int DwmSbtTransientAcrylic = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref Margins pMarInset);

    public static AppThemePreference CurrentPreference { get; private set; } = AppThemePreference.System;
    public static bool IsDarkActive { get; private set; }

    // Shared by button, swatch and scrollbar templates. Keyboard and pointer
    // feedback stays visible even when Windows turns off animated transitions.
    public static Duration HoverDuration => Transition(115);
    public static Duration PressDuration => Transition(65);

    private static Duration Transition(int milliseconds) =>
        new(TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? milliseconds : 0));

    public static bool DetectWindowsDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            if (value is int intVal)
            {
                return intVal == 0;
            }
        }
        catch
        {
            // Default to light theme if registry cannot be read.
        }

        return false;
    }

    public static void ApplyTheme(AppThemePreference preference, Window? window = null)
    {
        CurrentPreference = preference;
        IsDarkActive = preference switch
        {
            AppThemePreference.Dark => true,
            AppThemePreference.Light => false,
            _ => DetectWindowsDarkMode()
        };

        ApplyPaletteResources(IsDarkActive);

        if (window is not null)
        {
            ApplyWindowBackdrop(window, IsDarkActive);
        }
    }

    public static void ApplyWindowBackdrop(Window window, bool isDark)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            var darkFlag = isDark ? 1 : 0;
            _ = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref darkFlag, sizeof(int));

            var cornerPref = DwmWcpRound;
            _ = DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref cornerPref, sizeof(int));

            // A standard dialog already has a native frame. Keep its client area opaque,
            // especially for color swatches and the search results over white paper.
            if (window is not MainWindow) return;
            var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            _ = DwmExtendFrameIntoClientArea(handle, ref margins);

            // Prefer frosted-glass Acrylic on Windows 11, fall back to Mica if unsupported.
            var backdrop = DwmSbtTransientAcrylic;
            var hr = DwmSetWindowAttribute(handle, DwmwaSystemBackdropType, ref backdrop, sizeof(int));
            if (hr != 0)
            {
                backdrop = DwmSbtMainWindowMica;
                _ = DwmSetWindowAttribute(handle, DwmwaSystemBackdropType, ref backdrop, sizeof(int));
            }
        }
        catch
        {
            // Older Windows builds gracefully fall back to translucent XAML surfaces.
        }
    }

    private static void ApplyPaletteResources(bool isDark)
    {
        var resources = Application.Current?.Resources;
        if (resources is null)
        {
            return;
        }

        if (isDark)
        {
            SetBrush(resources, "WindowBackdropTintBrush", "#F3131421");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#FF141621");
            SetGradientBrush(resources, "SurfaceGlassBrush", "#FC242633", "#FB212330");
            SetGradientBrush(resources, "SurfaceSidebarBrush", "#F3202230", "#F21D1F2C");
            SetBrush(resources, "SurfaceCardBrush", "#FF292C3C");
            SetBrush(resources, "SurfaceCardSelectedBrush", "#FF363455");
            SetBrush(resources, "SurfaceControlBrush", "#FF252938");
            SetBrush(resources, "SurfacePopupBrush", "#FF282B3A");
            SetGradientBrush(resources, "GlassRimBorderBrush", "#28FFFFFF", "#20FFFFFF");
            SetBrush(resources, "BorderSubtleBrush", "#36FFFFFF");
            SetBrush(resources, "BorderCardBrush", "#28FFFFFF");
            SetBrush(resources, "TextPrimaryBrush", "#FFF5F7FC");
            SetBrush(resources, "TextSecondaryBrush", "#FFB6BCD2");
            SetBrush(resources, "HoverBrush", "#2BBEBBFF");
            SetGradientBrush(resources, "ActiveToolBrush", "#FF7063E5", "#FF584ACA");
            SetBrush(resources, "AccentBrush", "#FF978EFF");
            SetBrush(resources, "AccentSoftBrush", "#406E63DA");
            SetBrush(resources, "AccentBorderBrush", "#FFB8B1FF");
            SetBrush(resources, "ActiveToolForegroundBrush", "#FFFFFFFF");
            SetBrush(resources, "DividerBrush", "#26FFFFFF");
            SetBrush(resources, "SliderTrackBrush", "#38FFFFFF");
            SetBrush(resources, "SliderThumbBrush", "#FFF1F5F9");
            SetBrush(resources, "SaveOkBrush", "#FF4ADE80");
            SetBrush(resources, "SaveWarnBrush", "#FFFBBF24");
            SetBrush(resources, "SaveErrorBrush", "#FFF87171");
        }
        else
        {
            SetBrush(resources, "WindowBackdropTintBrush", "#F3F9FAFF");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#FFECEFF6");
            SetBrush(resources, "SurfaceGlassBrush", "#FCFFFFFF");
            SetGradientBrush(resources, "SurfaceSidebarBrush", "#F9FCFDFF", "#F5F6F7FD");
            SetBrush(resources, "SurfaceCardBrush", "#FFFFFFFF");
            SetBrush(resources, "SurfaceCardSelectedBrush", "#FFEDEBFF");
            SetBrush(resources, "SurfaceControlBrush", "#FFF5F6FC");
            SetBrush(resources, "SurfacePopupBrush", "#FFFFFFFF");
            SetGradientBrush(resources, "GlassRimBorderBrush", "#200F172A", "#270F172A");
            SetBrush(resources, "BorderSubtleBrush", "#240F172A");
            SetBrush(resources, "BorderCardBrush", "#1E0F172A");
            SetBrush(resources, "TextPrimaryBrush", "#FF202234");
            SetBrush(resources, "TextSecondaryBrush", "#FF596079");
            SetBrush(resources, "HoverBrush", "#226154DF");
            SetGradientBrush(resources, "ActiveToolBrush", "#FF6B5FE6", "#FF5548D1");
            SetBrush(resources, "AccentBrush", "#FF6154DF");
            SetBrush(resources, "AccentSoftBrush", "#196154DF");
            SetBrush(resources, "AccentBorderBrush", "#FF574ACC");
            SetBrush(resources, "ActiveToolForegroundBrush", "#FFFFFFFF");
            SetBrush(resources, "DividerBrush", "#1D0F172A");
            SetBrush(resources, "SliderTrackBrush", "#270F172A");
            SetBrush(resources, "SliderThumbBrush", "#FFFFFFFF");
            SetBrush(resources, "SaveOkBrush", "#FF157756");
            SetBrush(resources, "SaveWarnBrush", "#FFAC5C04");
            SetBrush(resources, "SaveErrorBrush", "#FFDC2626");
        }
    }

    private static void SetBrush(ResourceDictionary resources, string key, string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        resources[key] = brush;
    }

    private static void SetGradientBrush(ResourceDictionary resources, string key, string topHex, string bottomHex)
    {
        var brush = new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString(topHex),
            (Color)ColorConverter.ConvertFromString(bottomHex),
            new Point(0, 0),
            new Point(0, 1));
        brush.Freeze();
        resources[key] = brush;
    }
}
