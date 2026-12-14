using Inklapse.Core.Animation;
using Inklapse.Core.Model;
using Inklapse.Core.Tools;
using Xunit;

namespace Inklapse.Core.Tests;

public class FacePartTests
{
    [Fact]
    public void Every_drawing_stays_inside_its_box()
    {
        foreach (var set in FaceParts.Sets)
            foreach (var variant in set.Variants)
            {
                var (left, top, right, bottom) = BezierShapes.Bounds(variant.Nodes, variant.Closed, variant.StrokeWidth);
                Assert.True(left >= -1 && top >= -1 && right <= set.Width + 1 && bottom <= set.Height + 1, $"{set.Name} {variant.Name}");
            }
    }

    [Fact]
    public void A_pair_makes_two_mirrored_swap_sets_with_one_drawing_showing()
    {
        var parts = FaceParts.Place(FaceParts.Find("Eye")!, 100, 100, 200, 200, Guid.NewGuid(), "Cat");
        var count = FaceParts.Find("Eye")!.Variants.Length;
        Assert.Equal(count * 2, parts.Length);
        Assert.Equal(new[] { "Eye L", "Eye R" }, parts.Select(p => p.SwapSet).Distinct());
        Assert.Equal(2, parts.Count(p => p.Opacity == 1));
        Assert.Equal(parts.Length, parts.Select(p => p.Name).Distinct().Count());
        Assert.True(parts.Where(p => p.SwapSet == "Eye L").All(p => p.X + p.Width / 2 < 200));
        Assert.True(parts.Where(p => p.SwapSet == "Eye R").All(p => p.X + p.Width / 2 > 200));
        Assert.All(parts, p => Assert.Equal("Cat", p.Group));
    }

    [Fact]
    public void A_single_feature_sits_on_the_centre_line()
    {
        var parts = FaceParts.Place(FaceParts.Find("Mouth")!, 0, 0, 300, 300, null, null);
        Assert.All(parts, p => Assert.Equal(150, p.X + p.Width / 2, 3));
        Assert.Single(parts.Select(p => p.SwapSet).Distinct());
    }
}
