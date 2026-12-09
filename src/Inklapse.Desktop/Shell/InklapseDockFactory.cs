using Avalonia;
using Dock.Model.Avalonia;
using IDockable = Dock.Model.Core.IDockable;
using IDockWindow = Dock.Model.Core.IDockWindow;

namespace Inklapse.Desktop.Shell;

/// <summary>Creates the window a panel gets when it is floated out of the main window, sized and titled per panel.</summary>
internal sealed class InklapseDockFactory(Func<PixelPoint> getMainWindowPosition) : Factory
{
    private static readonly (string Match, string Title, double Width, double Height)[] Panels =
    {
        ("Tools", "Tools", 50, 620),
        ("Timeline", "Timeline", 950, 350),
        ("History", "History", 310, 620),
        ("Brush", "Brush", 680, 720),
    };

    public override IDockWindow? CreateWindowFrom(IDockable dockable)
    {
        var window = base.CreateWindowFrom(dockable);
        if (window is null) return null;

        var origin = getMainWindowPosition();
        var name = dockable.Id ?? dockable.Title ?? "Panel";
        var (_, title, width, height) = Panels.FirstOrDefault(p => name.Contains(p.Match, StringComparison.OrdinalIgnoreCase), ("", "Canvas", 760, 620));

        window.Title = $"Inklapse — {title}";
        window.X = origin.X + 90;
        window.Y = origin.Y + 110;
        window.Width = width;
        window.Height = height;
        window.ShowInTaskbar = false;
        window.OwnerMode = Dock.Model.Core.DockWindowOwnerMode.Default;
        return window;
    }
}
