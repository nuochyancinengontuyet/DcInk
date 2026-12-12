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
            SetBrush(resources, "WindowBackdropTintBrush", "#ED141621");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#FF151720");
            SetGradientBrush(resources, "SurfaceGlassBrush", "#F6242735", "#F6212431");
            SetGradientBrush(resources, "SurfaceSidebarBrush", "#EF20222E", "#E81D1F2B");
            SetGradientBrush(resources, "SurfaceCardBrush", "#FF272A39", "#FF272A39");
            SetGradientBrush(resources, "SurfaceCardSelectedBrush", "#FF343351", "#FF343351");
            SetGradientBrush(resources, "SurfaceControlBrush", "#D8252E44", "#C41A2133");
            SetGradientBrush(resources, "SurfacePopupBrush", "#FF292C39", "#FF262936");
            SetGradientBrush(resources, "GlassRimBorderBrush", "#28FFFFFF", "#20FFFFFF");
            SetBrush(resources, "BorderSubtleBrush", "#36FFFFFF");
            SetBrush(resources, "BorderCardBrush", "#28FFFFFF");
            SetBrush(resources, "TextPrimaryBrush", "#FFF5F7FC");
            SetBrush(resources, "TextSecondaryBrush", "#FFA3B0C6");
            SetBrush(resources, "HoverBrush", "#24FFFFFF");
            SetGradientBrush(resources, "ActiveToolBrush", "#FF766BE7", "#FF5549D1");
            SetBrush(resources, "AccentBrush", "#FF8579FC");
            SetBrush(resources, "AccentSoftBrush", "#426E63DA");
            SetBrush(resources, "AccentBorderBrush", "#FFACA4FF");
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
            SetBrush(resources, "WindowBackdropTintBrush", "#E9F7F8FC");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#FFEDF0F6");
            SetGradientBrush(resources, "SurfaceGlassBrush", "#FCFFFFFF", "#F8FEFEFF");
            SetGradientBrush(resources, "SurfaceSidebarBrush", "#F9FFFFFF", "#F0FAFBFF");
            SetGradientBrush(resources, "SurfaceCardBrush", "#FFFFFFFF", "#FFFFFFFF");
            SetGradientBrush(resources, "SurfaceCardSelectedBrush", "#FFF0EEFF", "#FFEFEDFF");
            SetGradientBrush(resources, "SurfaceControlBrush", "#FFF9FAFE", "#FFF6F7FD");
            SetGradientBrush(resources, "SurfacePopupBrush", "#FFFFFFFF", "#FFFDFDFF");
            SetGradientBrush(resources, "GlassRimBorderBrush", "#200F172A", "#270F172A");
            SetBrush(resources, "BorderSubtleBrush", "#240F172A");
            SetBrush(resources, "BorderCardBrush", "#1E0F172A");
            SetBrush(resources, "TextPrimaryBrush", "#FF202234");
            SetBrush(resources, "TextSecondaryBrush", "#FF63687F");
            SetBrush(resources, "HoverBrush", "#140F172A");
            SetGradientBrush(resources, "ActiveToolBrush", "#FF7362ED", "#FF5845D9");
            SetBrush(resources, "AccentBrush", "#FF5F4ADB");
            SetBrush(resources, "AccentSoftBrush", "#195F4ADB");
            SetBrush(resources, "AccentBorderBrush", "#FF6855DD");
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
