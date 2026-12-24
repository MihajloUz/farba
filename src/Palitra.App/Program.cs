using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;

namespace Palitra.App;

public static class AppInfo
{
    public const string Name = "Palitra";
    public const string Version = "1.1";
}

public sealed class App : Application
{
    public override void Initialize() => Palette.Apply(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args = desktop.Args ?? [];
            var recent = new RecentFiles(RecentFiles.DefaultFolder);
            if (recent.Theme is { } theme) RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
            if (args.Contains("--light")) RequestedThemeVariant = ThemeVariant.Light;
            if (args.Contains("--dark")) RequestedThemeVariant = ThemeVariant.Dark;

            MainWindow window = null!;
            window = new MainWindow(
                new Engine(),
                new Dialogs(() => window),
                new SystemClipboard(() => window.Clipboard),
                recent);
            desktop.MainWindow = window;
            if (args.Contains("--demo")) window.ShowSample(Demo.Create());
            foreach (var path in args.Where(a => !a.StartsWith("--"))) window.OpenWhenShown(path);
        }
        base.OnFrameworkInitializationCompleted();
    }
}

public static class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect();
}
