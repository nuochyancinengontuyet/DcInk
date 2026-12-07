using System.Windows;

namespace DcInk;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ThemeManager.ApplyTheme(AppThemePreference.System);
    }
}
