using Inklapse.Core.Animation;
using Inklapse.Core.Model;
using Inklapse.Core.Projects;

namespace Inklapse.Core.Tests;

public class CharacterTests
{
    private static CanvasObject Box(Guid id, double x, double y, Guid? parent = null, ObjectTween[]? tweens = null, string? name = null) =>
        new(id, ObjectKinds.Gradient, x, y, 20, 20, Parent: parent, Tweens: tweens, Name: name);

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
        Assert.Equal(0, ObjectAnimator.Rest(item).X);
    }

    [Fact]
    public void An_object_turns_about_its_own_pivot()
    {
        // A 20x20 box centred at (10,10) with its pivot at its top-left corner (offset -10,-10) turns 90 degrees: its centre swings to (10,-10)... about (0,0).
        var item = Box(Guid.NewGuid(), 0, 0, tweens: new[] { Track(TweenProperties.Rotation, 0, 90) }) with { PivotX = -10, PivotY = -10 };
        var posed = ObjectAnimator.Pose(new[] { item }, 10)[0];
        Assert.Equal(-10, posed.X + 10, 4);
        Assert.Equal(10, posed.Y + 10, 4);
        Assert.Equal(90, posed.Rotation, 4);
        // Without a pivot it turns about its own centre and stays put.
        var centred = ObjectAnimator.Pose(new[] { item with { PivotX = null, PivotY = null } }, 10)[0];
        Assert.Equal(0, centred.X, 4);
        Assert.Equal(0, centred.Y, 4);
    }

    [Fact]
    public void A_child_follows_its_parents_turn_and_movement()
    {
        var body = Guid.NewGuid();
        var arm = Guid.NewGuid();
        var parts = new[]
        {
            Box(body, 0, 0, tweens: new[] { Track(TweenProperties.Rotation, 0, 90) }) with { PivotX = -10, PivotY = -10 },
            Box(arm, 30, -10, parent: body)
        };
        var posed = ObjectAnimator.Pose(parts, 10);
        // The arm centre (40,0) turns 90 degrees about (0,0) to (0,40), and turns with its parent.
        Assert.Equal(0, posed[1].X + 10, 4);
        Assert.Equal(40, posed[1].Y + 10, 4);
        Assert.Equal(90, posed[1].Rotation, 4);

        var moving = new[] { Box(body, 0, 0, tweens: new[] { Track(TweenProperties.X, 0, 50) }), Box(arm, 30, 0, parent: body) };
        Assert.Equal(80, ObjectAnimator.Pose(moving, 10)[1].X, 4);
    }

    [Fact]
    public void Motion_passes_down_a_chain_of_joints()
    {
        var upper = Guid.NewGuid();
        var lower = Guid.NewGuid();
        var hand = Guid.NewGuid();
        // A straight arm along x: shoulder at (0,0), elbow at (40,0), hand at (80,0). The shoulder turns 90 degrees; the elbow stays straight.
        var parts = new[]
        {
            new CanvasObject(upper, ObjectKinds.Gradient, 0, -5, 40, 10, PivotX: -20, PivotY: 0, Tweens: new[] { Track(TweenProperties.Rotation, 0, 90) }),
            new CanvasObject(lower, ObjectKinds.Gradient, 40, -5, 40, 10, Parent: upper, PivotX: -20, PivotY: 0),
            new CanvasObject(hand, ObjectKinds.Gradient, 80, -5, 10, 10, Parent: lower)
        };
        var posed = ObjectAnimator.Pose(parts, 10);
        // The hand centre (85,0) swings to (0,85).
        Assert.Equal(0, posed[2].X + 5, 3);
        Assert.Equal(85, posed[2].Y + 5, 3);
        Assert.Equal(90, posed[2].Rotation, 3);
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
        ProjectFile Project(CanvasObject item) => new(1, 1280, 720, 12, new[] { Array.Empty<InkPoint[]>() }, FrameObjects: new[] { new[] { item } });
        var good = Box(Guid.NewGuid(), 10, 10, tweens: new[] { Track(TweenProperties.Y, 0, 9) });
        ProjectValidator.Validate(Project(good));
        var bad = good with { Tweens = new[] { new ObjectTween(TweenProperties.Y, new[] { new Keyframe(5, 0), new Keyframe(5, 1) }) } };
        Assert.ThrowsAny<Exception>(() => ProjectValidator.Validate(Project(bad)));
    }

    private static CanvasObject[] Rig()
    {
        var body = Guid.NewGuid();
        var arm = Guid.NewGuid();
        return new[]
        {
            Box(body, 100, 100, name: "Body"),
            Box(arm, 120, 100, parent: body, name: "Arm", tweens: new[] { Track(TweenProperties.Rotation, 0, 45), Track(TweenProperties.X, 120, 130) })
        };
    }

    [Fact]
    public void A_character_is_built_from_objects_with_their_animation_as_a_clip()
    {
        var robot = CharacterRules.FromObjects("Robot", Rig())!;
        Assert.True(CharacterRules.IsValid(robot));
        Assert.All(robot.Parts, part => Assert.Null(part.Tweens));
        Assert.Equal(robot.Parts[0].Id, robot.Parts[1].Parent);
        var clip = Assert.Single(robot.Clips);
        Assert.Equal(10, clip.Length);
        // Position and rotation keys are stored as offsets from rest.
        Assert.Equal(10, clip.Parts["Arm"].First(t => t.Property == TweenProperties.X).Keys[^1].Value, 6);
        Assert.Equal(45, clip.Parts["Arm"].First(t => t.Property == TweenProperties.Rotation).Keys[^1].Value, 6);
    }

    [Fact]
    public void Repeated_and_missing_names_are_made_unique()
    {
        var items = new[] { Box(Guid.NewGuid(), 0, 0, name: "Leg"), Box(Guid.NewGuid(), 30, 0, name: "Leg"), Box(Guid.NewGuid(), 60, 0) };
        var character = CharacterRules.FromObjects("Dog", items)!;
        Assert.Equal(new[] { "Leg", "Leg 2", "Gradient" }, character.Parts.Select(p => p.Name));
        Assert.True(CharacterRules.IsValid(character));
    }

    [Fact]
    public void Instances_get_fresh_ids_are_placed_and_grouped()
    {
        var robot = CharacterRules.FromObjects("Robot", Rig())!;
        var parts = CharacterRules.Instantiate(robot, 640, 360, 1280, 720, "Robot");
        Assert.Equal(parts[0].Id, parts[1].Parent);
        Assert.NotEqual(robot.Parts[0].Id, parts[0].Id);
        Assert.All(parts, part => Assert.Equal("Robot", part.Group));
        var centreX = (parts.Min(p => p.X) + parts.Max(p => p.X + p.Width)) / 2;
        Assert.Equal(640, centreX, 4);
        // Placing near a corner keeps the whole character on the page.
        var corner = CharacterRules.Instantiate(robot, 0, 0, 1280, 720, null);
        Assert.True(corner.All(p => p.X >= 0 && p.Y >= 0));
    }

    [Fact]
    public void A_clip_lays_onto_an_instance_wherever_it_sits_and_at_any_tick_speed_and_repeat()
    {
        var robot = CharacterRules.FromObjects("Robot", Rig())!;
        var parts = CharacterRules.Instantiate(robot, 400, 300, 1280, 720, "Robot");
        var armRest = parts.First(p => p.Name == "Arm");

        var applied = ClipOps.Apply(parts, robot.Clips[0], startTick: 20);
        var arm = applied.First(p => p.Name == "Arm");
        Assert.Equal(armRest.X, ObjectAnimator.At(arm, 20).X, 4);
        Assert.Equal(armRest.X + 10, ObjectAnimator.At(arm, 30).X, 4);
        Assert.Equal(45, ObjectAnimator.At(arm, 30).Rotation, 4);
        Assert.Null(applied.First(p => p.Name == "Body").Tweens);

        // Twice as fast, three times in a row.
        var fast = ClipOps.Apply(parts, robot.Clips[0], 0, speed: 2, repeats: 3).First(p => p.Name == "Arm");
        Assert.Equal(45, ObjectAnimator.At(fast, 5).Rotation, 4);
        Assert.Equal(0, ObjectAnimator.At(fast, 5.001).Rotation, 4);
        Assert.Equal(45, ObjectAnimator.At(fast, 10).Rotation, 4);
        Assert.Equal(15, ClipOps.Duration(robot.Clips[0], 2, 3));

        // Backwards starts where the clip ends.
        var backwards = ClipOps.Apply(parts, robot.Clips[0], 0, reversed: true).First(p => p.Name == "Arm");
        Assert.Equal(45, ObjectAnimator.At(backwards, 0).Rotation, 4);
        Assert.Equal(0, ObjectAnimator.At(backwards, 10).Rotation, 4);
    }

    [Fact]
    public void Applying_a_clip_replaces_only_the_keys_it_covers()
    {
        var robot = CharacterRules.FromObjects("Robot", Rig())!;
        var parts = CharacterRules.Instantiate(robot, 400, 300, 1280, 720, null);
        var once = ClipOps.Apply(parts, robot.Clips[0], 0);
        var twice = ClipOps.Apply(once, robot.Clips[0], 30);
        var rotation = twice.First(p => p.Name == "Arm").Tweens!.First(t => t.Property == TweenProperties.Rotation).Keys;
        Assert.Equal(new[] { 0.0, 10.0, 30.0, 40.0 }, rotation.Select(k => k.Time));
        // Laying it over itself leaves one set of keys.
        var again = ClipOps.Apply(once, robot.Clips[0], 0).First(p => p.Name == "Arm").Tweens!.First(t => t.Property == TweenProperties.Rotation).Keys;
        Assert.Equal(2, again.Length);
    }

    [Fact]
    public void A_stretch_of_animation_can_be_captured_as_a_clip()
    {
        var rig = Rig();
        var clip = ClipOps.Capture(rig, "Half", from: 5, to: 10)!;
        Assert.Equal(5, clip.Length);
        var rotation = clip.Parts["Arm"].First(t => t.Property == TweenProperties.Rotation).Keys;
        Assert.Equal(22.5, rotation[0].Value, 4);
        Assert.Equal(45, rotation[^1].Value, 4);
        Assert.Null(ClipOps.Capture(new[] { rig[0] }, "None"));
    }

    [Fact]
    public void Characters_are_validated_and_the_library_round_trips()
    {
        var robot = CharacterRules.FromObjects("Robot", Rig())!;
        Assert.False(CharacterRules.IsValid(robot with { Name = " " }));
        Assert.False(CharacterRules.IsValid(robot with { Clips = new[] { new AnimationClip("Bad", 5, new Dictionary<string, ObjectTween[]> { ["Nobody"] = Array.Empty<ObjectTween>() }) } }));

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "characters.json");
        try
        {
            var library = CharacterLibrary.Upsert(CharacterLibrary.Upsert(Array.Empty<Character>(), robot), robot with { Name = "robot" });
            Assert.Single(library);
            CharacterLibrary.Save(path, library);
            var loaded = CharacterLibrary.Load(path);
            Assert.Single(loaded);
            var posed = CharacterRules.Pose(loaded[0], loaded[0].Clips[0], 10);
            Assert.Equal(45, posed.First(p => p.Name == "Arm").Rotation, 4);
            Assert.Empty(CharacterLibrary.Remove(loaded, "ROBOT"));
        }
        finally { Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }
}
