using Inklapse.Core.Model;
using Inklapse.Core.Projects;
using Inklapse.Core.Tools;

namespace Inklapse.Core.Tests;

public class DrawingObjectTests
{
    private static readonly InkStyle Style = new("#112233", 10);

    private static CanvasObject Lifted() =>
        DrawingObjects.Lift(new[] { new[] { new InkPoint(100, 100), new InkPoint(200, 100) }, new[] { new InkPoint(150, 100), new InkPoint(150, 180) } },
            new[] { Style, Style }, Guid.NewGuid(), 1280, 720)!;

    [Fact]
    public void Lifting_makes_a_box_around_the_strokes_with_room_for_thick_lines()
    {
        var item = Lifted();
        Assert.Equal(94, item.X, 6);
        Assert.Equal(94, item.Y, 6);
        Assert.Equal(112, item.Width, 6);
        Assert.Equal(92, item.Height, 6);
        Assert.Equal(item.Width, item.SourceWidth);
        Assert.Equal(6, item.Strokes![0][0].X, 6);
        Assert.Null(DrawingObjects.Lift(Array.Empty<InkPoint[]>(), Array.Empty<InkStyle>(), Guid.NewGuid(), 1280, 720));
    }

    [Fact]
    public void Lowering_an_unchanged_object_returns_the_original_strokes()
    {
        var (strokes, styles) = DrawingObjects.ToStrokes(Lifted());
        Assert.Equal(100, strokes[0][0].X, 6);
        Assert.Equal(180, strokes[1][1].Y, 6);
        Assert.Equal(10, styles[0].Width, 6);
    }

    [Fact]
    public void Scaling_and_turning_move_the_points_and_widths_with_the_box()
    {
        var item = Lifted() with { Width = 224, Height = 184 };
        var (strokes, styles) = DrawingObjects.ToStrokes(item);
        Assert.Equal(94 + 6 * 2, strokes[0][0].X, 6);
        Assert.Equal(20, styles[0].Width, 6);
        var turned = Lifted() with { Rotation = 90 };
        var centre = (turned.X + turned.Width / 2, turned.Y + turned.Height / 2);
        var (x, y) = DrawingObjects.ToPage(turned, turned.SourceWidth / 2, turned.SourceHeight / 2);
        Assert.Equal(centre.Item1, x, 6);
        Assert.Equal(centre.Item2, y, 6);
    }

    [Fact]
    public void A_page_point_maps_into_the_object_and_back()
    {
        var item = Lifted() with { Width = 200, Height = 150, Rotation = 33 };
        var (px, py) = DrawingObjects.ToPage(item, 40, 25);
        var (lx, ly) = DrawingObjects.ToLocal(item, px, py);
        Assert.Equal(40, lx, 6);
        Assert.Equal(25, ly, 6);
    }

    private static ProjectFile ProjectWith(CanvasObject item) =>
        new(1, 1280, 720, 12, new[] { Array.Empty<InkPoint[]>() }, FrameObjects: new[] { new[] { item } });

    [Fact]
    public void A_drawing_object_validates_and_bad_ones_are_rejected()
    {
        ProjectValidator.Validate(ProjectWith(Lifted()));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(Lifted() with { Strokes = null })));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(Lifted() with { SourceWidth = 0 })));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(Lifted() with { Styles = new[] { Style } })));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(Lifted() with { Strokes = new[] { new[] { new InkPoint(double.NaN, 0) }, new[] { new InkPoint(1, 1) } } })));
    }
}
