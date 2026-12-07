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
            // Extend glass frame across the entire window (title bar + borders + client area)
            var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            _ = DwmExtendFrameIntoClientArea(handle, ref margins);

            var darkFlag = isDark ? 1 : 0;
            _ = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref darkFlag, sizeof(int));

            var cornerPref = DwmWcpRound;
            _ = DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref cornerPref, sizeof(int));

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
            SetBrush(resources, "WindowBackdropTintBrush", "#3A0D1220");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#180A0F1A");
            SetGradientBrush(resources, "SurfaceGlassBrush", "#B8222B3F", "#94141A29");
            SetGradientBrush(resources, "SurfaceSidebarBrush", "#A61C2436", "#88121724");
            SetGradientBrush(resources, "SurfaceCardBrush", "#B8242D42", "#9A1B2233");
            SetGradientBrush(resources, "SurfaceCardSelectedBrush", "#DC2F3D66", "#C8222C4D");
            SetGradientBrush(resources, "SurfaceControlBrush", "#D8252E44", "#C41A2133");
            SetGradientBrush(resources, "SurfacePopupBrush", "#EB1E2638", "#E4141A28");
            SetGradientBrush(resources, "GlassRimBorderBrush", "#54FFFFFF", "#18FFFFFF");
            SetBrush(resources, "BorderSubtleBrush", "#36FFFFFF");
            SetBrush(resources, "BorderCardBrush", "#28FFFFFF");
            SetBrush(resources, "TextPrimaryBrush", "#FFF5F7FC");
            SetBrush(resources, "TextSecondaryBrush", "#FFA3B0C6");
            SetBrush(resources, "HoverBrush", "#24FFFFFF");
            SetGradientBrush(resources, "ActiveToolBrush", "#E67578FF", "#E64F46E5");
            SetBrush(resources, "AccentBrush", "#FF6366F1");
            SetBrush(resources, "AccentSoftBrush", "#3A6366F1");
            SetBrush(resources, "AccentBorderBrush", "#FF9396FF");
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
            SetBrush(resources, "WindowBackdropTintBrush", "#3CEBF0F8");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#1ADCE4F2");
            SetGradientBrush(resources, "SurfaceGlassBrush", "#D4FFFFFF", "#A8EEF3FC");
            SetGradientBrush(resources, "SurfaceSidebarBrush", "#C2FFFFFF", "#9CEAF0FA");
            SetGradientBrush(resources, "SurfaceCardBrush", "#DCFFFFFF", "#B8F4F7FD");
            SetGradientBrush(resources, "SurfaceCardSelectedBrush", "#EEEDF0FF", "#DCE2E7FF");
            SetGradientBrush(resources, "SurfaceControlBrush", "#E6FFFFFF", "#CCF1F5FC");
            SetGradientBrush(resources, "SurfacePopupBrush", "#F5FFFFFF", "#EBF3F6FC");
            SetGradientBrush(resources, "GlassRimBorderBrush", "#CCFFFFFF", "#2E0F172A");
            SetBrush(resources, "BorderSubtleBrush", "#240F172A");
            SetBrush(resources, "BorderCardBrush", "#1E0F172A");
            SetBrush(resources, "TextPrimaryBrush", "#FF161C27");
            SetBrush(resources, "TextSecondaryBrush", "#FF5B6678");
            SetBrush(resources, "HoverBrush", "#140F172A");
            SetGradientBrush(resources, "ActiveToolBrush", "#F06366F1", "#F04338CA");
            SetBrush(resources, "AccentBrush", "#FF4F46E5");
            SetBrush(resources, "AccentSoftBrush", "#224F46E5");
            SetBrush(resources, "AccentBorderBrush", "#FF6366F1");
            SetBrush(resources, "ActiveToolForegroundBrush", "#FFFFFFFF");
            SetBrush(resources, "DividerBrush", "#1D0F172A");
            SetBrush(resources, "SliderTrackBrush", "#2E0F172A");
            SetBrush(resources, "SliderThumbBrush", "#FFFFFFFF");
            SetBrush(resources, "SaveOkBrush", "#FF16A34A");
            SetBrush(resources, "SaveWarnBrush", "#FFD97706");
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
