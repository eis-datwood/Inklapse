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
        var problems = new List<string>();
        foreach (var set in FaceParts.Sets)
            foreach (var variant in set.Variants)
            {
                var (left, top, right, bottom) = BezierShapes.Bounds(variant.Nodes, variant.Closed, variant.StrokeWidth);
                if (!(left >= -1 && top >= -1 && right <= set.Width + 1 && bottom <= set.Height + 1))
                    problems.Add($"{set.Style} {set.Name} {variant.Name}: {left:0.0},{top:0.0},{right:0.0},{bottom:0.0} (box {set.Width}x{set.Height})");
                foreach (var layer in variant.Layers ?? Array.Empty<ShapeLayer>())
                {
                    var (l, t, r, b) = BezierShapes.Bounds(layer.Nodes, layer.Closed, layer.Stroke == null ? 0 : layer.StrokeWidth);
                    if (!(l >= -2 && t >= -2 && r <= set.Width + 2 && b <= set.Height + 2))
                        problems.Add($"{set.Style} {set.Name} {variant.Name} layer {l:0.0},{t:0.0},{r:0.0},{b:0.0} (box {set.Width}x{set.Height})");
                }
            }
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }

    [Fact]
    public void A_pair_makes_two_mirrored_swap_sets_with_one_drawing_showing()
    {
        var parts = FaceParts.Place(FaceParts.Find("Eye")!, 100, 100, 200, 200, Guid.NewGuid(), "Cat");
        var count = FaceParts.Find("Eye")!.Variants.Length;
        Assert.Equal(count * 2 + 1, parts.Length);
        var anchor = parts.Single(p => p.Hidden);
        Assert.Equal("Eyes", anchor.Name);
        Assert.All(parts.Where(p => !p.Hidden), p => Assert.Equal(anchor.Id, p.Parent));
        Assert.Equal(new[] { "Eye L", "Eye R" }, parts.Select(p => p.SwapSet).Where(s => s != null).Distinct());
        Assert.Equal(2, parts.Count(p => p.Opacity == 1 && !p.Hidden));
        Assert.Equal(parts.Length, parts.Select(p => p.Name).Distinct().Count());
        Assert.True(parts.Where(p => p.SwapSet == "Eye L").All(p => p.X + p.Width / 2 < 200));
        Assert.True(parts.Where(p => p.SwapSet == "Eye R").All(p => p.X + p.Width / 2 > 200));
        Assert.All(parts, p => Assert.Equal("Cat", p.Group));
    }

    [Fact]
    public void Clicking_the_right_side_mirrors_to_the_left()
    {
        var parts = FaceParts.PlaceAt(FaceParts.Find("Brow")!, 40, 260, 100, 200, null, null);
        var left = parts.Where(p => p.SwapSet == "Brow L").Select(p => p.X + p.Width / 2).Distinct().Single();
        var right = parts.Where(p => p.SwapSet == "Brow R").Select(p => p.X + p.Width / 2).Distinct().Single();
        Assert.Equal(140, left, 3);
        Assert.Equal(260, right, 3);
    }

    [Fact]
    public void A_single_feature_sits_on_the_centre_line()
    {
        var parts = FaceParts.Place(FaceParts.Find("Mouth")!, 0, 0, 300, 300, null, null);
        Assert.All(parts, p => Assert.Equal(150, p.X + p.Width / 2, 3));
        Assert.Single(parts.Select(p => p.SwapSet).Distinct());
    }

    [Fact]
    public void Styles_cover_the_common_looks_and_animals_share_mouths()
    {
        Assert.Contains("Human", FaceParts.Styles);
        Assert.Contains("Anime", FaceParts.Styles);
        Assert.DoesNotContain("Animal", FaceParts.Styles);
        foreach (var style in new[] { "Cartoon", "Human", "Anime", "Cat", "Dog" })
        {
            Assert.True(FaceParts.Has("Eye", style), style);
            Assert.True(FaceParts.Has("Mouth", style), style);
        }
        Assert.Equal("Animal", FaceParts.Find("Mouth", "Cat")!.Style);
        Assert.Equal("Human", FaceParts.Find("Eye", "Human")!.Style);
    }

    [Fact]
    public void Drawing_names_are_unique_within_each_set()
    {
        foreach (var set in FaceParts.Sets)
            Assert.Equal(set.Variants.Length, set.Variants.Select(v => v.Name).Distinct().Count());
    }

    [Fact]
    public void Head_shapes_are_closed_outlines_inside_their_box()
    {
        Assert.True(HeadShapes.All.Count >= 4);
        foreach (var head in HeadShapes.All)
        {
            Assert.True(head.Nodes.Length >= 4, head.Name);
            var (left, top, right, bottom) = Inklapse.Core.Tools.BezierShapes.Bounds(head.Nodes, true, 0);
            Assert.True(left >= -3 && top >= -3 && right <= 103 && bottom <= 103, $"{head.Name}: {left:0},{top:0},{right:0},{bottom:0}");
            Assert.True(right - left > 80 && bottom - top > 80, head.Name);
        }
        Assert.Equal(HeadShapes.All[0].Name, HeadShapes.Find("nonsense").Name);
    }

    [Fact]
    public void Expressions_pick_the_best_available_drawing_for_each_feature()
    {
        var mouths = new[] { "Smile", "Open", "Frown", "Smirk" };
        Assert.Equal("Frown", Expressions.Choose(mouths, new[] { "Fang", "Grimace", "Frown" }));
        Assert.Equal("Smile", Expressions.Choose(mouths, new[] { "Grin", "Smile" }));
        Assert.Equal("Smile", Expressions.Choose(mouths, Array.Empty<string>()));
        Assert.Null(Expressions.Choose(mouths, new[] { "Oh" }));
        Assert.Equal("Small open", Expressions.Choose(new[] { "Small open" }, new[] { "open" }));
        Assert.All(Expressions.All, expression => Assert.NotEmpty(expression.Parts));
    }

    [Fact]
    public void Placed_parts_are_big_enough_to_save()
    {
        // Saved projects need every object to be at least 10 x 10, including the thin anchor line of a pair.
        foreach (var set in FaceParts.Sets)
            foreach (var width in new[] { 20.0, 60.0, 300.0 })
            {
                var parts = FaceParts.PlaceAt(set, width, 640, 360, 640, Guid.NewGuid(), null);
                Assert.All(parts, part => Assert.True(part.Width >= 10 && part.Height >= 10, $"{set.Style} {set.Name} {part.Name}: {part.Width:0.0}x{part.Height:0.0}"));
            }
    }
    [Fact]
    public void Turned_views_place_valid_parts_and_heads()
    {
        foreach (var view in FaceViews.All)
        {
            foreach (var set in FaceParts.Sets.Select(set => FaceViews.Apply(set, view)))
                foreach (var width in new[] { 20.0, 60.0, 300.0 })
                {
                    var parts = FaceParts.PlaceAt(set, width, 640, 360, 640, Guid.NewGuid(), null);
                    Assert.All(parts, part => Assert.True(part.Width >= 10 && part.Height >= 10 && double.IsFinite(part.X), $"{view} {set.Style} {set.Name} {part.Name}: {part.Width:0.0}x{part.Height:0.0}"));
                }
            Assert.NotEmpty(HeadShapes.ForView(view));
            Assert.All(HeadShapes.ForView(view), head => Assert.Equal(head.Name, HeadShapes.Find(head.Name).Name));
        }
    }

    [Fact]
    public void Side_views_show_one_eye_and_turned_views_mirror()
    {
        var eye = FaceParts.Find("Eye", "Detailed Anime")!;
        Assert.False(FaceViews.Apply(eye, "Side Left").Pair);
        Assert.True(FaceViews.Apply(eye, "3/4 Left").Pair);
        var left = FaceViews.Apply(eye, "3/4 Left");
        var right = FaceViews.Apply(eye, "3/4 Right");
        Assert.Equal(-right.Shift, left.Shift);
        Assert.NotEqual(left.FarIsLeft, right.FarIsLeft);
        Assert.Equal("Detailed Anime", FaceViews.Apply(FaceParts.Find("Nose", "Detailed Anime")!, "Side Right").Style);
    }
    [Fact]
    public void Heads_are_recognised_by_their_outline_in_every_view()
    {
        foreach (var view in FaceViews.All)
            foreach (var shape in HeadShapes.ForView(view))
                Assert.Equal(shape.Name, HeadShapes.Recognise(shape.Nodes, shape.Aspect)?.Name);
        Assert.Equal("Female", HeadShapes.Family(HeadShapes.Find("Female 3/4 Left")));
        Assert.Equal("Male", HeadShapes.Family(HeadShapes.Find("Male")));
    }

    [Fact]
    public void Female_and_male_builds_have_the_same_drawings_as_Detailed_Anime()
    {
        foreach (var style in new[] { "Detailed Anime Female", "Detailed Anime Male" })
        {
            Assert.Contains(style, FaceParts.Styles);
            foreach (var feature in new[] { "Eye", "Brow", "Nose", "Mouth" })
                Assert.Equal(FaceParts.Find(feature, "Detailed Anime")!.Variants.Select(v => v.Name), FaceParts.Find(feature, style)!.Variants.Select(v => v.Name));
        }
    }
}
