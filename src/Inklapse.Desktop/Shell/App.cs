using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Dock.Avalonia.Themes.Fluent;

namespace Inklapse.Desktop.Shell;

public sealed class App : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
        Styles.Add(new DockFluentTheme());
        AppStyles.AddTo(Styles);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        CrashLog.Install();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow(Program.StartupProjectPath);
        base.OnFrameworkInitializationCompleted();
    }
}
