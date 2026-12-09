namespace Inklapse.Core.Projects;

/// <summary>Reads a project's layers, turning a version 1 project (one drawing per frame plus a background) into the layers it implies.</summary>
public static class ProjectLayers
{
    public const int CurrentVersion = 2;
    public const string BackgroundName = "Background";
    public const string FirstLayerName = "Layer 1";
    private static readonly InkStyle DefaultStyle = new("#161923", 3);

    /// <summary>The layers bottom to top. A version 1 project becomes a shared Background layer under a single drawing layer.</summary>
    public static IReadOnlyList<ProjectLayer> Of(ProjectFile project)
    {
        if (project.Layers != null) return project.Layers;
        var background = new LayerContent(project.Background ?? Array.Empty<InkPoint[]>(), project.BackgroundStyles ?? Array.Empty<InkStyle>(),
            project.BackgroundObjects ?? Array.Empty<CanvasObject>());
        var frames = Enumerable.Range(0, project.Frames.Length).Select(frame => new LayerContent(
            project.Frames[frame],
            project.StrokeStyles?[frame] ?? project.Frames[frame].Select(_ => DefaultStyle).ToArray(),
            project.FrameObjects?[frame] ?? Array.Empty<CanvasObject>())).ToArray();
        return new[]
        {
            new ProjectLayer(BackgroundName, true, false, 1, true, new[] { background }),
            new ProjectLayer(FirstLayerName, true, false, 1, false, frames)
        };
    }

    /// <summary>The content a layer shows at a frame: the single shared content, or that frame's own.</summary>
    public static LayerContent ContentAt(ProjectLayer layer, int frame) => layer.Content[layer.Shared ? 0 : frame];
}
