using Inklapse.Core.Model;
using Inklapse.Core.Projects;
using Inklapse.Core.Tools;

namespace Inklapse.Core.Tests;

public class BezierShapeTests
{
    private static PathNode[] Square() => new[] { new PathNode(100, 100), new PathNode(200, 100), new PathNode(200, 200), new PathNode(100, 200) };

    // A circle needs a handle length of about 0.5523 of its radius.
    private static PathNode[] Circle(double cx, double cy, double r)
    {
        var k = 0.5523 * r;
        return new[]
        {
            new PathNode(cx, cy - r, -k, 0, k, 0), new PathNode(cx + r, cy, 0, -k, 0, k),
            new PathNode(cx, cy + r, k, 0, -k, 0), new PathNode(cx - r, cy, 0, k, 0, -k)
        };
    }

    [Fact]
    public void A_curved_path_flattens_close_to_the_true_curve()
    {
        var points = BezierShapes.Flatten(Circle(300, 300, 100), closed: true);
        Assert.All(points, p => Assert.InRange(Math.Sqrt((p.X - 300) * (p.X - 300) + (p.Y - 300) * (p.Y - 300)), 99, 101));
        Assert.Equal(points[0], points[^1]);
        Assert.Equal(5, BezierShapes.Flatten(Square(), closed: true).Count);
        Assert.Equal(4, BezierShapes.Flatten(Square(), closed: false).Count);
    }

    [Fact]
    public void Lifting_boxes_the_path_with_room_for_the_outline_and_keeps_it_in_the_object_space()
    {
        var shape = BezierShapes.Lift(Circle(300, 300, 100), true, "#FF0000", "#000000", 10, Guid.NewGuid(), 1280, 720, "Head")!;
        Assert.Equal(194, shape.X, 0);
        Assert.Equal(212, shape.Width, 0);
        Assert.Equal(shape.Width / 2, shape.Nodes![0].X, 0);
        Assert.Equal(ObjectKinds.Shape, shape.Kind);
        Assert.Null(BezierShapes.Lift(Circle(300, 300, 100), true, null, null, 3, Guid.NewGuid(), 1280, 720));
        Assert.Null(BezierShapes.Lift(new[] { new PathNode(1, 1) }, false, "#000000", null, 0, Guid.NewGuid(), 1280, 720));
    }

    [Fact]
    public void Inserting_a_node_keeps_the_curve_where_it_was()
    {
        var circle = Circle(300, 300, 100);
        var split = BezierShapes.InsertNode(circle, true, 0, 0.5);
        Assert.Equal(5, split.Length);
        Assert.All(BezierShapes.Flatten(split, true), p =>
        {
            var nearest = Math.Abs(Math.Sqrt((p.X - 300) * (p.X - 300) + (p.Y - 300) * (p.Y - 300)) - 100);
            Assert.True(nearest < 0.5, $"{p} is {nearest} from the original curve");
        });
        // Splitting the closing segment puts the new node last.
        var closing = BezierShapes.InsertNode(circle, true, 3, 0.5);
        Assert.Equal(5, closing.Length);
        Assert.True(closing[4].X < 300 && closing[4].Y < 300);
    }

    [Fact]
    public void Nodes_can_be_removed_and_smoothed_or_cornered()
    {
        Assert.Equal(3, BezierShapes.RemoveNode(Square(), true, 1).Length);
        Assert.Equal(3, BezierShapes.RemoveNode(new[] { new PathNode(0, 0), new PathNode(1, 1), new PathNode(2, 0) }, true, 1).Length);
        Assert.Equal(2, BezierShapes.RemoveNode(new[] { new PathNode(0, 0), new PathNode(1, 1) }, false, 0).Length);
        var smooth = BezierShapes.SetSmooth(Square(), true, 1, true);
        Assert.NotEqual(0, smooth[1].OutX + smooth[1].OutY);
        Assert.Equal(-smooth[1].InX / Math.Max(1e-9, smooth[1].OutX), -smooth[1].InY / Math.Max(1e-9, smooth[1].OutY), 3);
        var corner = BezierShapes.SetSmooth(smooth, true, 1, false);
        Assert.Equal(0, corner[1].OutX);
    }

    [Fact]
    public void The_nearest_point_and_inside_test_work()
    {
        var (segment, t, distance) = BezierShapes.Nearest(Square(), true, 150, 90);
        Assert.Equal(0, segment);
        Assert.Equal(0.5, t, 1);
        Assert.Equal(10, distance, 1);
        Assert.True(BezierShapes.Contains(Square(), 150, 150));
        Assert.False(BezierShapes.Contains(Square(), 250, 150));
    }

    private static ProjectFile ProjectWith(CanvasObject item) =>
        new(1, 1280, 720, 12, new[] { Array.Empty<InkPoint[]>() }, FrameObjects: new[] { new[] { item } });

    [Fact]
    public void A_shape_validates_and_bad_ones_are_rejected()
    {
        var shape = BezierShapes.Lift(Circle(300, 300, 100), true, "#FFAA00", "#222222", 6, Guid.NewGuid(), 1280, 720)!;
        ProjectValidator.Validate(ProjectWith(shape));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(shape with { Nodes = shape.Nodes!.Take(1).ToArray() })));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(shape with { FillColor = null, StrokeColor = null })));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(shape with { FillColor = "red" })));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(shape with { StrokeWidth = 0 })));
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(ProjectWith(shape with { Nodes = new[] { new PathNode(double.NaN, 0), new PathNode(1, 1) } })));
    }
}
