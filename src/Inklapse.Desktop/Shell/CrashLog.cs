using Avalonia.Threading;

namespace Inklapse.Desktop.Shell;

/// <summary>Writes unhandled exceptions to <c>%AppData%\Inklapse\crash.log</c> so a crash can be diagnosed afterwards.</summary>
internal static class CrashLog
{
    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Inklapse", "crash.log");

    /// <summary>Hooks every place an exception can escape from: any thread, background tasks and the UI thread.</summary>
    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write("Unhandled exception", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => Write("Unobserved task exception", e.Exception);
        Dispatcher.UIThread.UnhandledException += (_, e) => Write("UI thread exception", e.Exception);
    }

    public static void Write(string kind, Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.AppendAllText(FilePath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {kind}\n{exception}\n\n");
        }
        catch (Exception)
        {
            // Logging must never throw while the app is already failing.
        }
    }
}
