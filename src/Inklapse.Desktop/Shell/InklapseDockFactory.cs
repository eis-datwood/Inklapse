using Avalonia;
using Dock.Model.Avalonia;
using IDockable = Dock.Model.Core.IDockable;
using IDockWindow = Dock.Model.Core.IDockWindow;

namespace Inklapse.Desktop.Shell;

/// <summary>Where the main window is on screen: its client area in pixels, and the pixels-per-unit scale.</summary>
internal readonly record struct WindowFrame(PixelRect Bounds, double Scale);

/// <summary>Creates the window a panel gets when it is floated out of the main window, sized and titled per panel.</summary>
internal sealed class InklapseDockFactory(Func<WindowFrame> getMainWindowFrame) : Factory
{
    private static readonly (string Match, string Title, double Width, double Height)[] Panels =
    {
        ("Tools", "Tools", 50, 620),
        ("Timeline", "Timeline", 950, 350),
        ("History", "History", 310, 620),
        ("Layers", "Layers", 330, 520),
        ("Brush", "Brush", 680, 720),
    };

    public override IDockWindow? CreateWindowFrom(IDockable dockable)
    {
        var window = base.CreateWindowFrom(dockable);
        if (window is null) return null;

        var name = dockable.Id ?? dockable.Title ?? "Panel";
        var (_, title, width, height) = Panels.FirstOrDefault(p => name.Contains(p.Match, StringComparison.OrdinalIgnoreCase), ("", "Canvas", 760, 620));

        window.Title = $"Inklapse — {title}";
        window.ShowInTaskbar = false;
        window.OwnerMode = Dock.Model.Core.DockWindowOwnerMode.Default;
        Center(window, width, height);
        return window;
    }

    /// <summary>
    /// Puts a floating panel in the middle of the main window, shrunk if that window is smaller than the panel, so it is never off screen.
    /// Also moves the live window, because a panel that was floated before can come back at its old, possibly off-screen, position.
    /// </summary>
    public void Center(IDockWindow window, double width, double height)
    {
        var frame = getMainWindowFrame();
        width = Math.Min(width, Math.Max(300, frame.Bounds.Width / frame.Scale - 40));
        height = Math.Min(height, Math.Max(300, frame.Bounds.Height / frame.Scale - 40));
        window.X = frame.Bounds.X + (int)((frame.Bounds.Width - width * frame.Scale) / 2);
        window.Y = frame.Bounds.Y + (int)((frame.Bounds.Height - height * frame.Scale) / 2);
        window.Width = width;
        window.Height = height;
        window.Host?.SetPosition(window.X, window.Y);
        window.Host?.SetSize(width, height);
    }
}
