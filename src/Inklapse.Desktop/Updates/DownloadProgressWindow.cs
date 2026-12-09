using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Inklapse.Desktop.Updates;

/// <summary>A small modal window with a progress bar and a Cancel button, shown while the installer downloads.</summary>
public sealed class DownloadProgressWindow : Window
{
    private readonly ProgressBar bar = new() { Minimum = 0, Maximum = 1, Height = 12 };
    private readonly CancellationTokenSource cancel = new();

    public DownloadProgressWindow(string title)
    {
        Title = title;
        Width = 440;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush.Parse("#20232B");
        var cancelButton = new Button { Content = "Cancel", HorizontalAlignment = HorizontalAlignment.Right };
        cancelButton.Click += (_, _) => { cancel.Cancel(); Close(); };
        Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 18,
            Children = { new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.SemiBold }, bar, cancelButton }
        };
    }

    public CancellationToken Token => cancel.Token;

    /// <summary>Progress from 0 to 1. Safe to call from any thread.</summary>
    public IProgress<double> Progress => new Progress<double>(value => bar.Value = value);
}
