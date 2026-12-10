namespace Inklapse.Core.Tests;

public sealed class ProjectLayerTests
{
    private static readonly InkStyle Ink = new("#161923", 3);

    private static LayerContent Empty() => new(Array.Empty<InkPoint[]>(), Array.Empty<InkStyle>(), Array.Empty<CanvasObject>());

    private static LayerContent OneStroke() =>
        new(new[] { TestProjects.Stroke((10, 10), (20, 20)) }, new[] { Ink }, Array.Empty<CanvasObject>());

    private static ProjectFile Layered(int frames, params ProjectLayer[] layers) =>
        new(ProjectLayers.CurrentVersion, 1280, 720, 6, Enumerable.Range(0, frames).Select(_ => Array.Empty<InkPoint[]>()).ToArray(), Layers: layers);

    private static ProjectLayer PerFrame(int frames, string name = "Layer", double opacity = 1) =>
        new(name, true, false, opacity, false, Enumerable.Range(0, frames).Select(_ => OneStroke()).ToArray());

    private static ProjectLayer Shared(string name = "Background") => new(name, true, false, 1, true, new[] { Empty() });

    private static bool IsValid(ProjectFile project)
    {
        try { ProjectStorage.Validate(project); return true; }
        catch (InvalidDataException) { return false; }
    }

    [Fact]
    public void A_version_1_project_becomes_a_shared_background_under_one_drawing_layer()
    {
        var old = new ProjectFile(1, 1280, 720, 6, new[] { new[] { TestProjects.Stroke((1, 1), (5, 5)) }, Array.Empty<InkPoint[]>() },
            Background: new[] { TestProjects.Stroke((2, 2), (8, 8)) }, BackgroundStyles: new[] { Ink });
        var layers = ProjectLayers.Of(old);
        Assert.Equal(2, layers.Count);
        Assert.True(layers[0].Shared);
        Assert.Equal("Background", layers[0].Name);
        Assert.Single(layers[0].Content[0].Strokes);
        Assert.False(layers[1].Shared);
        Assert.Equal(2, layers[1].Content.Length);
        Assert.Single(layers[1].Content[0].Strokes);
        Assert.Empty(layers[1].Content[1].Strokes);
    }

    [Fact]
    public void Content_at_a_frame_is_the_shared_content_or_the_frames_own()
    {
        var shared = Shared();
        var perFrame = PerFrame(3);
        Assert.Same(shared.Content[0], ProjectLayers.ContentAt(shared, 2));
        Assert.Same(perFrame.Content[2], ProjectLayers.ContentAt(perFrame, 2));
    }

    [Fact]
    public void A_well_formed_layered_project_is_valid() => Assert.True(IsValid(Layered(3, Shared(), PerFrame(3), PerFrame(3, "Ink"))));

    [Fact]
    public void A_layer_needs_one_content_per_frame_unless_it_is_shared()
    {
        Assert.False(IsValid(Layered(3, PerFrame(2))));
        Assert.False(IsValid(Layered(3, new ProjectLayer("Bad", true, false, 1, true, new[] { Empty(), Empty() }))));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    [InlineData(double.NaN)]
    public void Opacity_must_be_between_zero_and_one(double opacity) => Assert.False(IsValid(Layered(1, PerFrame(1, opacity: opacity))));

    [Fact]
    public void A_project_needs_at_least_one_layer() => Assert.False(IsValid(Layered(1)));

    [Fact]
    public void Version_2_without_layers_and_layers_in_version_1_are_both_rejected()
    {
        Assert.False(IsValid(new ProjectFile(2, 1280, 720, 6, new[] { Array.Empty<InkPoint[]>() })));
        Assert.False(IsValid(Layered(1, PerFrame(1)) with { Version = 1 }));
    }

    [Fact]
    public void Old_style_drawing_data_cannot_hide_inside_a_layered_project()
    {
        var sneaky = Layered(1, PerFrame(1)) with { Background = new[] { TestProjects.Stroke((1, 1), (2, 2)) }, BackgroundStyles = new[] { Ink } };
        Assert.False(IsValid(sneaky));
    }

    [Fact]
    public void Strokes_outside_the_canvas_are_rejected_in_any_layer()
    {
        var outside = new LayerContent(new[] { TestProjects.Stroke((10, 10), (5000, 20)) }, new[] { Ink }, Array.Empty<CanvasObject>());
        Assert.False(IsValid(Layered(1, new ProjectLayer("Bad", true, false, 1, false, new[] { outside }))));
    }

    [Fact]
    public void Object_ids_must_be_unique_across_layers()
    {
        var id = Guid.NewGuid();
        LayerContent WithText() => new(Array.Empty<InkPoint[]>(), Array.Empty<InkStyle>(), new[] { TestProjects.Text(id) });
        var project = Layered(1, new ProjectLayer("A", true, false, 1, false, new[] { WithText() }), new ProjectLayer("B", true, false, 1, false, new[] { WithText() }));
        Assert.False(IsValid(project));
    }

    [Fact]
    public async Task A_layered_project_survives_saving_and_loading()
    {
        var path = Path.Combine(Path.GetTempPath(), "inklapse-layers-" + Guid.NewGuid().ToString("N") + ".inklapse");
        try
        {
            var project = Layered(2, Shared(), PerFrame(2, "Ink", 0.5));
            await ProjectStorage.SaveAsync(path, project);
            var loaded = await ProjectStorage.LoadAsync(path);
            Assert.Equal(2, loaded.Layers!.Length);
            Assert.Equal("Ink", loaded.Layers[1].Name);
            Assert.Equal(0.5, loaded.Layers[1].Opacity);
            Assert.True(loaded.Layers[0].Shared);
            Assert.Equal(2, loaded.Layers[1].Content.Length);
        }
        finally { File.Delete(path); }
    }

    private static CanvasObject MaskMark(double radius = 40, bool reveal = false) =>
        new(Guid.NewGuid(), ObjectKinds.Mask, 0, 0, 1280, 720, EraseRadius: radius, EraseHardness: 1, ErasePoints: ErasePath.Encode(new[] { (100.0, 100.0) }), MaskReveal: reveal);

    [Fact]
    public void A_layer_can_use_any_known_blend_mode_but_not_an_unknown_one()
    {
        foreach (var mode in BlendModes.All)
            Assert.True(IsValid(Layered(1, PerFrame(1) with { BlendMode = mode })), mode);
        Assert.False(IsValid(Layered(1, PerFrame(1) with { BlendMode = "Sparkle" })));
    }

    [Fact]
    public void A_layer_with_a_mask_is_valid_and_a_huge_mask_brush_is_allowed_only_for_masks()
    {
        var masked = new LayerContent(Array.Empty<InkPoint[]>(), Array.Empty<InkStyle>(), new[] { MaskMark(), MaskMark(1500, reveal: true) });
        Assert.True(IsValid(Layered(1, new ProjectLayer("L", true, false, 1, false, new[] { masked }))));
        var tooBig = new LayerContent(Array.Empty<InkPoint[]>(), Array.Empty<InkStyle>(), new[] { MaskMark(5000) });
        Assert.False(IsValid(Layered(1, new ProjectLayer("L", true, false, 1, false, new[] { tooBig }))));
    }

    [Fact]
    public void Blend_mode_and_mask_survive_a_save_and_load()
    {
        var content = new LayerContent(Array.Empty<InkPoint[]>(), Array.Empty<InkStyle>(), new[] { MaskMark(reveal: true) });
        var project = Layered(1, new ProjectLayer("L", true, false, 0.5, false, new[] { content }, "Multiply"));
        var round = System.Text.Json.JsonSerializer.Deserialize<ProjectFile>(System.Text.Json.JsonSerializer.Serialize(project))!;
        Assert.Equal("Multiply", round.Layers![0].BlendMode);
        Assert.True(round.Layers[0].Content[0].Objects[0].MaskReveal);
    }

    [Fact]
    public void Item_names_and_groups_are_kept_and_must_be_short()
    {
        var named = Ink with { Name = "Head", Group = "Group 1" };
        var content = new LayerContent(new[] { TestProjects.Stroke((10, 10), (20, 20)) }, new[] { named },
            new[] { new CanvasObject(Guid.NewGuid(), ObjectKinds.Text, 10, 10, 100, 50, "Hi", Name: "Title", Group: "Group 1") });
        var project = Layered(1, new ProjectLayer("Layer", true, false, 1, false, new[] { content }));
        Assert.True(IsValid(project));

        var loaded = System.Text.Json.JsonSerializer.Deserialize<ProjectFile>(System.Text.Json.JsonSerializer.Serialize(project))!;
        Assert.Equal("Head", loaded.Layers![0].Content[0].Styles[0].Name);
        Assert.Equal("Group 1", loaded.Layers[0].Content[0].Objects[0].Group);

        var longName = new string('x', 101);
        var badStyle = content with { Styles = new[] { Ink with { Group = longName } } };
        Assert.False(IsValid(Layered(1, new ProjectLayer("Layer", true, false, 1, false, new[] { badStyle }))));
        var badObject = content with { Objects = new[] { content.Objects[0] with { Name = longName } } };
        Assert.False(IsValid(Layered(1, new ProjectLayer("Layer", true, false, 1, false, new[] { badObject }))));
    }
}
