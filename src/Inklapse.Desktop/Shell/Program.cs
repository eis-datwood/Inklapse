using Avalonia;

namespace Inklapse.Desktop.Shell;

internal static class Program
{
    /// <summary>A project path passed on the command line (for example by double-clicking a .inklapse file).</summary>
    internal static string? StartupProjectPath { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        StartupProjectPath = args.FirstOrDefault();
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}
