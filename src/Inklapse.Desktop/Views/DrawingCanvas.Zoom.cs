using Avalonia;
using Avalonia.Input;
using Avalonia.Media;

namespace Inklapse.Desktop.Views;

/// <summary>
/// The Zoom tool, like Photoshop's: click to zoom in, Alt+click or right-click to zoom out, drag a box to zoom to that area. The page never
/// shrinks below "fit", since there is nothing outside it, so zooming out stops there.
/// </summary>
public sealed partial class DrawingCanvas
{
    private static readonly double ClickZoomSteps = Math.Log(2) / Math.Log(1.2); // each click doubles (or halves) the zoom

    private IPointer? zoomPointer;
    private Point zoomStart;
    private Point zoomEnd;

    private bool TryZoomOutClick(PointerPressedEventArgs e, Point position, PointerPointProperties properties)
    {
        if (Tool != DrawingTool.Zoom || IsPlaying || !properties.IsRightButtonPressed || !Page.Contains(position)) return false;
        ZoomAt(position, -ClickZoomSteps);
        e.Handled = true;
        return true;
    }

    private void StartZoomDrag(PointerPressedEventArgs e, Point position)
    {
        zoomPointer = e.Pointer;
        zoomStart = zoomEnd = position;
        e.Pointer.Capture(this);
    }

    private bool MoveZoomDrag(PointerEventArgs e)
    {
        if (e.Pointer != zoomPointer) return false;
        zoomEnd = e.GetPosition(this);
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    private bool ReleaseZoomDrag(PointerReleasedEventArgs e)
    {
        if (e.Pointer != zoomPointer) return false;
        zoomPointer = null;
        e.Pointer.Capture(null);
        zoomEnd = e.GetPosition(this);
        var band = RectangleBetween(zoomStart, zoomEnd);
        if (band.Width < 6 && band.Height < 6) ZoomAt(zoomStart, e.KeyModifiers.HasFlag(KeyModifiers.Alt) ? -ClickZoomSteps : ClickZoomSteps);
        else ZoomToArea(new Rect(DocumentPoint(band.TopLeft), DocumentPoint(band.BottomRight)));
        InvalidateVisual();
        e.Handled = true;
        return true;
    }

    /// <summary>Zooms so the given area of the page fills the view, centred.</summary>
    private void ZoomToArea(Rect area)
    {
        if (area.Width < 1 || area.Height < 1 || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var fit = Math.Max(0.0001, Math.Min(Bounds.Width / DocumentWidth, Bounds.Height / DocumentHeight));
        zoomFactor = Math.Clamp(Math.Min(Bounds.Width / (area.Width * fit), Bounds.Height / (area.Height * fit)), 1, 12);
        var centre = area.Center;
        panOffset = new Vector(
            Bounds.Width / 2 - centre.X * Scale - (Bounds.Width - DocumentWidth * Scale) / 2,
            Bounds.Height / 2 - centre.Y * Scale - (Bounds.Height - DocumentHeight * Scale) / 2);
        if (zoomFactor <= 1) panOffset = default; else ClampPan();
        ZoomChanged?.Invoke();
    }

    private void DrawZoomBand(DrawingContext context)
    {
        if (zoomPointer == null) return;
        var band = RectangleBetween(zoomStart, zoomEnd);
        if (band.Width < 6 && band.Height < 6) return;
        context.DrawRectangle(null, new Pen(Brushes.White, 1), band);
        context.DrawRectangle(null, new Pen(Brushes.Black, 1, new DashStyle(new[] { 4.0, 4.0 }, 0)), band);
    }
}
