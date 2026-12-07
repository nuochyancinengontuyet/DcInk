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
            SetBrush(resources, "WindowBackdropTintBrush", "#5A0E131F");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#240B101A");
            SetBrush(resources, "SurfaceGlassBrush", "#A8192030");
            SetBrush(resources, "SurfaceSidebarBrush", "#94151B29");
            SetBrush(resources, "SurfaceCardBrush", "#B020283B");
            SetBrush(resources, "SurfaceCardSelectedBrush", "#D8283457");
            SetBrush(resources, "SurfaceControlBrush", "#EE1C2333");
            SetBrush(resources, "SurfacePopupBrush", "#F41A2131");
            SetBrush(resources, "BorderSubtleBrush", "#2EFFFFFF");
            SetBrush(resources, "BorderCardBrush", "#24FFFFFF");
            SetBrush(resources, "TextPrimaryBrush", "#FFF3F6FC");
            SetBrush(resources, "TextSecondaryBrush", "#FF9CA8BC");
            SetBrush(resources, "HoverBrush", "#24FFFFFF");
            SetBrush(resources, "AccentBrush", "#FF6366F1");
            SetBrush(resources, "AccentSoftBrush", "#386366F1");
            SetBrush(resources, "AccentBorderBrush", "#FF818CF8");
            SetBrush(resources, "ActiveToolBrush", "#FF6366F1");
            SetBrush(resources, "ActiveToolForegroundBrush", "#FFFFFFFF");
            SetBrush(resources, "DividerBrush", "#26FFFFFF");
            SetBrush(resources, "SliderTrackBrush", "#3BFFFFFF");
            SetBrush(resources, "SliderThumbBrush", "#FFE2E8F0");
            SetBrush(resources, "SaveOkBrush", "#FF4ADE80");
            SetBrush(resources, "SaveWarnBrush", "#FFFBBF24");
            SetBrush(resources, "SaveErrorBrush", "#FFF87171");
        }
        else
        {
            SetBrush(resources, "WindowBackdropTintBrush", "#58EBF0F7");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#26DCE4F0");
            SetBrush(resources, "SurfaceGlassBrush", "#B8FFFFFF");
            SetBrush(resources, "SurfaceSidebarBrush", "#A6F8FAFC");
            SetBrush(resources, "SurfaceCardBrush", "#D4FFFFFF");
            SetBrush(resources, "SurfaceCardSelectedBrush", "#EBF0F3FF");
            SetBrush(resources, "SurfaceControlBrush", "#F2FFFFFF");
            SetBrush(resources, "SurfacePopupBrush", "#F8FFFFFF");
            SetBrush(resources, "BorderSubtleBrush", "#240F172A");
            SetBrush(resources, "BorderCardBrush", "#1E0F172A");
            SetBrush(resources, "TextPrimaryBrush", "#FF161C27");
            SetBrush(resources, "TextSecondaryBrush", "#FF5B6678");
            SetBrush(resources, "HoverBrush", "#120F172A");
            SetBrush(resources, "AccentBrush", "#FF4F46E5");
            SetBrush(resources, "AccentSoftBrush", "#1F4F46E5");
            SetBrush(resources, "AccentBorderBrush", "#FF6366F1");
            SetBrush(resources, "ActiveToolBrush", "#FF4F46E5");
            SetBrush(resources, "ActiveToolForegroundBrush", "#FFFFFFFF");
            SetBrush(resources, "DividerBrush", "#1D0F172A");
            SetBrush(resources, "SliderTrackBrush", "#2E0F172A");
            SetBrush(resources, "SliderThumbBrush", "#FF4F46E5");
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
}
