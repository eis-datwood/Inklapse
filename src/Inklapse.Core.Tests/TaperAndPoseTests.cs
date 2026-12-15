using Inklapse.Core.Animation;
using Inklapse.Core.Model;
using Inklapse.Core.Tools;

namespace Inklapse.Core.Tests;

public class TaperAndPoseTests
{
    [Fact]
    public void A_tapered_stroke_narrows_from_one_end_to_the_other()
    {
        var nodes = new[] { new PathNode(0, 0), new PathNode(100, 0) };
        var polygon = BezierShapes.TaperedStroke(nodes, 20, 1, 0.1);
        Assert.True(polygon.Count >= 4);
        double HeightAt(double x)
        {
            var near = polygon.Where(p => Math.Abs(p.X - x) < 1.5).Select(p => p.Y).ToList();
            return near.Count == 0 ? 0 : near.Max() - near.Min();
        }
        Assert.True(HeightAt(10) > HeightAt(90));
        Assert.Equal(20, HeightAt(0.5), 0);
    }

    [Fact]
    public void Only_open_stroke_only_shapes_taper()
    {
        var open = new CanvasObject(Guid.NewGuid(), ObjectKinds.Shape, 0, 0, 100, 20, Nodes: new[] { new PathNode(0, 0), new PathNode(100, 0) }, StrokeColor: "#000000", StrokeWidth: 6, TaperEnd: 0.2);
        Assert.True(BezierShapes.IsTapered(open));
        Assert.False(BezierShapes.IsTapered(open with { PathClosed = true }));
        Assert.False(BezierShapes.IsTapered(open with { TaperEnd = 1 }));
        Assert.False(BezierShapes.IsTapered(open with { StrokeColor = null }));
    }

    [Fact]
    public void A_pose_captures_offsets_from_rest_and_lays_back_onto_the_parts()
    {
        var arm = new CanvasObject(Guid.NewGuid(), ObjectKinds.Gradient, 100, 100, 20, 60, Name: "Arm",
            Tweens: new[] { new ObjectTween(TweenProperties.Rotation, KeyframeTrack.TwoKeys(0, 10, 20, 70)), new ObjectTween(TweenProperties.X, KeyframeTrack.TwoKeys(0, 100, 20, 120)) });
        var still = new CanvasObject(Guid.NewGuid(), ObjectKinds.Gradient, 0, 0, 20, 20, Name: "Body");
        var pose = ClipOps.CapturePose(new[] { arm, still }, "Raised", 20)!;
        Assert.Equal(1, pose.Length);
        Assert.Equal(60, pose.Parts["Arm"].First(t => t.Property == TweenProperties.Rotation).Keys[0].Value, 6);
        Assert.Equal(20, pose.Parts["Arm"].First(t => t.Property == TweenProperties.X).Keys[0].Value, 6);
        Assert.False(pose.Parts.ContainsKey("Body"));
        var target = new CanvasObject(Guid.NewGuid(), ObjectKinds.Gradient, 300, 100, 20, 60, Name: "Arm", Rotation: 5);
        var laid = ClipOps.Apply(new[] { target }, pose, 50)[0];
        Assert.Equal(65, ObjectAnimator.At(laid, 50).Rotation, 4);
        Assert.Equal(320, ObjectAnimator.At(laid, 50).X, 4);
        Assert.Null(ClipOps.CapturePose(new[] { still }, "Rest", 0));
    }
}
