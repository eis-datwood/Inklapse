using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Core.Tests;

public class DuplicateRigTests
{
    private static CanvasObject[] Rig()
    {
        var body = Guid.NewGuid();
        return new[]
        {
            new CanvasObject(body, ObjectKinds.Gradient, 100, 100, 40, 80, Name: "Body", Group: "Cat"),
            new CanvasObject(Guid.NewGuid(), ObjectKinds.Gradient, 100, 60, 40, 40, Name: "Head", Group: "Cat", Parent: body, Tweens: new[] { new ObjectTween(TweenProperties.Rotation, KeyframeTrack.TwoKeys(0, 0, 10, 5)) })
        };
    }

    [Fact]
    public void A_plain_copy_has_new_ids_with_parents_following_and_keeps_the_names()
    {
        var parts = Rig();
        var (originals, copies) = CharacterRules.DuplicateRig(parts, "Cat copy", "Cat", swapView: false, dx: 60, dy: 0);
        Assert.Equal(parts, originals);
        Assert.Equal(new[] { "Body", "Head" }, copies.Select(c => c.Name));
        Assert.Equal(copies[0].Id, copies[1].Parent);
        Assert.DoesNotContain(copies, c => parts.Any(p => p.Id == c.Id));
        Assert.All(copies, c => { Assert.Equal("Cat copy", c.Group); Assert.Null(c.Tweens); Assert.Null(c.SwapSet); Assert.Equal(1, c.Opacity); });
        Assert.Equal(160, copies[0].X);
    }

    [Fact]
    public void A_swap_view_sits_on_the_original_hidden_and_shares_its_swap_sets()
    {
        var parts = Rig();
        var (originals, copies) = CharacterRules.DuplicateRig(parts, "Cat view", "Cat", swapView: true, dx: 60, dy: 0);
        Assert.Equal(new[] { "Cat/Body", "Cat/Head" }, originals.Select(o => o.SwapSet));
        Assert.Equal(originals.Select(o => o.SwapSet), copies.Select(c => c.SwapSet));
        Assert.All(copies, c => Assert.Equal(0, c.Opacity));
        Assert.Equal(parts[0].X, copies[0].X);
        Assert.Equal(1, originals[0].Opacity);
    }

    [Fact]
    public void A_swap_view_of_the_same_rig_twice_reuses_the_existing_sets()
    {
        var first = CharacterRules.DuplicateRig(Rig(), "Cat view", "Cat", true, 0, 0);
        var second = CharacterRules.DuplicateRig(first.Originals, "Cat view 2", "Cat", true, 0, 0);
        Assert.Equal(first.Originals.Select(o => o.SwapSet), second.Copies.Select(c => c.SwapSet));
    }
}
