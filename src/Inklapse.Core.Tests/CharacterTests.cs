using Inklapse.Core.Animation;
using Inklapse.Core.Model;
using Inklapse.Core.Projects;

namespace Inklapse.Core.Tests;

public class CharacterTests
{
    private static CanvasObject Box(Guid id, double x, double y, Guid? parent = null, ObjectTween[]? tweens = null) =>
        new(id, ObjectKinds.Gradient, x, y, 20, 20, Parent: parent, Tweens: tweens);

    private static ObjectTween Track(string property, double from, double to, double end = 10) =>
        new(property, KeyframeTrack.TwoKeys(0, from, end, to));

    [Fact]
    public void An_object_takes_its_tweened_values_and_keeps_the_rest()
    {
        var item = Box(Guid.NewGuid(), 0, 5, tweens: new[] { Track(TweenProperties.X, 0, 100), Track(TweenProperties.Opacity, 1, 0) });
        var posed = ObjectAnimator.At(item, 5);
        Assert.Equal(50, posed.X, 6);
        Assert.Equal(5, posed.Y);
        Assert.Equal(0.5, posed.Opacity, 6);
    }

    [Fact]
    public void A_child_follows_its_parents_movement_and_turns_about_the_pivot()
    {
        var body = Guid.NewGuid();
        var arm = Guid.NewGuid();
        // The body is 20 wide at 0,0 with its pivot at 0,0 and turns 90 degrees; the arm sits 40 to its right.
        var parts = new[]
        {
            Box(body, 0, 0, tweens: new[] { Track(TweenProperties.Rotation, 0, 90) }) with { PivotX = 0, PivotY = 0 },
            Box(arm, 30, -10, parent: body)
        };
        var posed = ObjectAnimator.Pose(parts, 10);
        // The arm centre (40,0) turns 90 degrees about (0,0) to (0,40).
        Assert.Equal(0, posed[1].X + 10, 4);
        Assert.Equal(40, posed[1].Y + 10, 4);
        Assert.Equal(90, posed[1].Rotation, 4);

        var moving = new[] { Box(body, 0, 0, tweens: new[] { Track(TweenProperties.X, 0, 50) }), Box(arm, 30, 0, parent: body) };
        Assert.Equal(80, ObjectAnimator.Pose(moving, 10)[1].X, 4);
    }

    [Fact]
    public void Parent_loops_and_missing_parents_do_not_hang_or_throw()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var loop = new[] { Box(a, 0, 0, parent: b), Box(b, 5, 5, parent: a) };
        Assert.Equal(2, ObjectAnimator.Pose(loop, 3).Length);
        Assert.Single(ObjectAnimator.Pose(new[] { Box(a, 1, 1, parent: Guid.NewGuid()) }, 3));
    }

    [Fact]
    public void Object_animation_is_validated()
    {
        var id = Guid.NewGuid();
        Assert.True(ObjectAnimator.IsValid(Box(id, 0, 0, tweens: new[] { Track(TweenProperties.X, 0, 1) })));
        Assert.False(ObjectAnimator.IsValid(Box(id, 0, 0, tweens: new[] { new ObjectTween("Colour", Array.Empty<Keyframe>()) })));
        Assert.False(ObjectAnimator.IsValid(Box(id, 0, 0, tweens: new[] { Track(TweenProperties.X, 0, 1), Track(TweenProperties.X, 0, 2) })));
        Assert.False(ObjectAnimator.IsValid(Box(id, 0, 0, parent: id)));
        Assert.False(ObjectAnimator.IsValid(Box(id, 0, 0) with { Opacity = 2 }));
    }

    [Fact]
    public void A_project_with_a_tweened_object_validates_and_a_bad_one_is_rejected()
    {
        CanvasObject[] Frame(params CanvasObject[] items) => items;
        ProjectFile Project(CanvasObject item) => new(1, 1280, 720, 12, new[] { Array.Empty<InkPoint[]>() }, FrameObjects: new[] { Frame(item) });
        var good = Box(Guid.NewGuid(), 10, 10, tweens: new[] { Track(TweenProperties.Y, 0, 9) });
        ProjectValidator.Validate(Project(good));
        var bad = good with { Tweens = new[] { new ObjectTween(TweenProperties.Y, new[] { new Keyframe(5, 0), new Keyframe(5, 1) }) } };
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(Project(bad)));
    }

    private static Character Walker()
    {
        var body = Guid.NewGuid();
        var arm = Guid.NewGuid();
        var clip = new AnimationClip("Wave", 10, new Dictionary<Guid, ObjectTween[]> { [arm] = new[] { Track(TweenProperties.Rotation, 0, 45) } });
        return new Character("Robot", new[] { Box(body, 0, 0), Box(arm, 20, 0, parent: body) }, new[] { clip });
    }

    [Fact]
    public void A_clip_poses_the_character_and_can_loop()
    {
        var robot = Walker();
        var posed = CharacterRules.Pose(robot, robot.Clips[0], 5);
        Assert.Equal(22.5, posed[1].Rotation, 4);
        Assert.Equal(22.5, CharacterRules.Pose(robot, robot.Clips[0], 15, loop: true)[1].Rotation, 4);
        Assert.Equal(45, CharacterRules.Pose(robot, robot.Clips[0], 15)[1].Rotation, 4);
    }

    [Fact]
    public void Fresh_ids_keep_parents_and_clip_tracks_together()
    {
        var copy = CharacterRules.WithFreshIds(Walker());
        Assert.True(CharacterRules.IsValid(copy));
        Assert.Equal(copy.Parts[0].Id, copy.Parts[1].Parent);
        Assert.Contains(copy.Parts[1].Id, copy.Clips[0].Parts.Keys);
        Assert.NotEqual(Walker().Parts[0].Id, copy.Parts[0].Id);
    }

    [Fact]
    public void Characters_are_validated_and_the_library_round_trips()
    {
        var robot = Walker();
        Assert.True(CharacterRules.IsValid(robot));
        Assert.False(CharacterRules.IsValid(robot with { Name = " " }));
        Assert.False(CharacterRules.IsValid(robot with { Clips = new[] { new AnimationClip("Bad", 5, new Dictionary<Guid, ObjectTween[]> { [Guid.NewGuid()] = Array.Empty<ObjectTween>() }) } }));

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "characters.json");
        try
        {
            var library = CharacterLibrary.Upsert(CharacterLibrary.Upsert(Array.Empty<Character>(), robot), robot with { Name = "robot" });
            Assert.Single(library);
            CharacterLibrary.Save(path, library);
            var loaded = CharacterLibrary.Load(path);
            Assert.Single(loaded);
            Assert.Equal(45, CharacterRules.Pose(loaded[0], loaded[0].Clips[0], 10)[1].Rotation, 4);
            Assert.Empty(CharacterLibrary.Remove(loaded, "ROBOT"));
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }
}
