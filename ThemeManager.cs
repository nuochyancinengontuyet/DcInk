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
    private const int DwmwaSystemBackdropType = 38;
    private const int DwmSbtMainWindowMica = 2;
    private const int DwmSbtTransientAcrylic = 3;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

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
            // Older Windows builds gracefully fall back to the translucent XAML tint.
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
            SetBrush(resources, "WindowBackdropTintBrush", "#B8121621");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#6610141E");
            SetBrush(resources, "SurfaceGlassBrush", "#CC1B2130");
            SetBrush(resources, "SurfaceSidebarBrush", "#B8171C29");
            SetBrush(resources, "SurfaceCardBrush", "#CC22293A");
            SetBrush(resources, "SurfaceCardSelectedBrush", "#E6283252");
            SetBrush(resources, "SurfaceControlBrush", "#FF242B3D");
            SetBrush(resources, "BorderSubtleBrush", "#33FFFFFF");
            SetBrush(resources, "BorderCardBrush", "#29FFFFFF");
            SetBrush(resources, "TextPrimaryBrush", "#FFF1F5F9");
            SetBrush(resources, "TextSecondaryBrush", "#FF94A3B8");
            SetBrush(resources, "HoverBrush", "#26FFFFFF");
            SetBrush(resources, "AccentBrush", "#FF6366F1");
            SetBrush(resources, "AccentSoftBrush", "#386366F1");
            SetBrush(resources, "AccentBorderBrush", "#FF818CF8");
            SetBrush(resources, "ActiveToolBrush", "#FF6366F1");
            SetBrush(resources, "ActiveToolForegroundBrush", "#FFFFFFFF");
            SetBrush(resources, "DividerBrush", "#2EFFFFFF");
            SetBrush(resources, "SaveOkBrush", "#FF4ADE80");
            SetBrush(resources, "SaveWarnBrush", "#FFFBBF24");
            SetBrush(resources, "SaveErrorBrush", "#FFF87171");
        }
        else
        {
            SetBrush(resources, "WindowBackdropTintBrush", "#B8EEF2F8");
            SetBrush(resources, "WorkspaceCanvasTintBrush", "#55E4EAF3");
            SetBrush(resources, "SurfaceGlassBrush", "#D8FFFFFF");
            SetBrush(resources, "SurfaceSidebarBrush", "#C2F8FAFC");
            SetBrush(resources, "SurfaceCardBrush", "#E8FFFFFF");
            SetBrush(resources, "SurfaceCardSelectedBrush", "#F2EEF2FF");
            SetBrush(resources, "SurfaceControlBrush", "#FFFFFFFF");
            SetBrush(resources, "BorderSubtleBrush", "#260F172A");
            SetBrush(resources, "BorderCardBrush", "#220F172A");
            SetBrush(resources, "TextPrimaryBrush", "#FF181E29");
            SetBrush(resources, "TextSecondaryBrush", "#FF5A6577");
            SetBrush(resources, "HoverBrush", "#140F172A");
            SetBrush(resources, "AccentBrush", "#FF4F46E5");
            SetBrush(resources, "AccentSoftBrush", "#1F4F46E5");
            SetBrush(resources, "AccentBorderBrush", "#FF6366F1");
            SetBrush(resources, "ActiveToolBrush", "#FF4F46E5");
            SetBrush(resources, "ActiveToolForegroundBrush", "#FFFFFFFF");
            SetBrush(resources, "DividerBrush", "#1F0F172A");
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
