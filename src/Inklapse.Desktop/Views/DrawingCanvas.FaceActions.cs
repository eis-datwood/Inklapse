using Inklapse.Core.Animation;
using Inklapse.Core.Model;

namespace Inklapse.Desktop.Views;

/// <summary>The drawings one feature (Eye, Mouth...) can switch between, in the faces being worked on.</summary>
public sealed record FaceFeatureInfo(string Feature, string[] Drawings);

/// <summary>
/// Face actions: switching a feature to another drawing at the playhead (once, or held for a few ticks and then returned), whole-face expressions,
/// and a talking cycle for the mouth. They work on the selected head (or the selected parts), or on every face when nothing relevant is selected.
/// </summary>
public sealed partial class DrawingCanvas
{
    private sealed record FaceSetInfo(string Feature, string Name, IReadOnlyList<CanvasObject> Members, IReadOnlyList<string> Labels);

    private static string? FeatureOf(string swapName) =>
        FaceParts.Features.OrderByDescending(feature => feature.Length).FirstOrDefault(feature => swapName == feature || swapName.StartsWith(feature + " ", StringComparison.OrdinalIgnoreCase));

    /// <summary>The words every drawing of a set shares at the start ("Eye L Detailed Anime") are dropped, leaving the drawing's own name ("Closed").</summary>
    internal static IReadOnlyList<string> DrawingLabels(IReadOnlyList<CanvasObject> members)
    {
        var tokens = members.Select(member => (member.Name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToList();
        var common = 0;
        if (tokens.Count > 1)
            while (tokens.All(t => t.Length > common + 1) && tokens.All(t => t[common] == tokens[0][common])) common++;
        return tokens.Select(t => string.Join(' ', t.Skip(common))).ToList();
    }

    /// <summary>The swap sets in scope: those of the selected parts (and the other side of a pair, and everything under a selected head), or all of them.</summary>
    private List<FaceSetInfo> ScopedFaceSets(bool includeSingles = false)
    {
        var swapped = RiggableObjects.Where(item => item.SwapSet != null).ToList();
        var names = new HashSet<string>();
        foreach (var part in SelectedObjectList)
        {
            if (part.SwapSet != null)
            {
                names.Add(part.SwapSet);
                foreach (var other in swapped.Where(item => part.Parent != null && item.Parent == part.Parent && FeatureOf(item.SwapSet!) == FeatureOf(part.SwapSet))) names.Add(other.SwapSet!);
            }
            else foreach (var item in swapped.Where(item => IsDescendantOf(item.Id, part.Id))) names.Add(item.SwapSet!);
        }
        if (names.Count == 0) foreach (var item in swapped) names.Add(item.SwapSet!);
        var result = new List<FaceSetInfo>();
        foreach (var name in names)
        {
            var feature = FeatureOf(name);
            if (feature == null) continue;
            var members = swapped.Where(item => item.SwapSet == name).ToList();
            if (members.Count > 1 || includeSingles) result.Add(new FaceSetInfo(feature, name, members, DrawingLabels(members)));
        }
        return result;
    }

    /// <summary>How fast the animation plays, so quick actions can think in seconds. The window supplies it.</summary>
    public Func<double> FramesPerSecond { get; set; } = () => 12;

    /// <summary>Makes the animation at least <paramref name="ticks"/> long by lengthening the selected frame. Returns true when it did.</summary>
    private bool EnsureLength(int ticks)
    {
        var total = PlaybackTiming.TotalTicks(Exposures);
        if (total >= ticks) return false;
        SetExposureDuration(SelectedExposure, GetExposure(SelectedExposure).Duration + (ticks - total));
        return PlaybackTiming.TotalTicks(Exposures) >= ticks;
    }

    /// <summary>One click: the eyes blink about every three seconds through the whole animation. Lengthens a very short frame to fit.</summary>
    public string QuickBlink()
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        var fps = Math.Max(1, FramesPerSecond());
        var every = Math.Max(4, (int)Math.Round(3.2 * fps));
        var closed = Math.Clamp((int)Math.Round(0.18 * fps), 1, 12);
        var extended = EnsureLength(every * 2 + closed + 2);
        var result = AddBlinks(closed, every, from: Math.Max(1, every / 2));
        return result.StartsWith("Added") || result.StartsWith("Blinked") ? result + (extended ? " The frame was lengthened to fit." : "") + " Press Play to watch." : result;
    }

    /// <summary>One click: the mouth talks for about four seconds from the playhead (or from the start). Lengthens a very short frame to fit.</summary>
    public string QuickTalk()
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        var fps = Math.Max(1, FramesPerSecond());
        var length = Math.Max(8, (int)Math.Round(4 * fps));
        var beat = Math.Clamp((int)Math.Round(0.16 * fps), 1, 12);
        var extended = EnsureLength(CurrentTick + length + 2);
        var result = Talk(length, beat);
        return result.StartsWith("Talking") ? result + (extended ? " The frame was lengthened to fit." : "") + " Press Play to watch." : result;
    }

    /// <summary>The features present in the faces in scope, each with the drawings it can switch to.</summary>
    public IReadOnlyList<FaceFeatureInfo> FaceFeaturesInScope()
    {
        var order = FaceParts.Features.ToList();
        return ScopedFaceSets().GroupBy(set => set.Feature).OrderBy(group => order.IndexOf(group.Key))
            .Select(group => new FaceFeatureInfo(group.Key, group.SelectMany(set => set.Labels).Distinct().ToArray())).ToList();
    }

    private static Guid? ShownAt(FaceSetInfo set, Dictionary<Guid, double> posed) =>
        set.Members.FirstOrDefault(item => posed.GetValueOrDefault(item.Id, item.Opacity) > 0.5)?.Id;

    /// <summary>Pupils and glints go with the eyes: when an eye closes they are hidden too. Returns their sets for the heads the given sets hang from.</summary>
    private List<(IReadOnlyList<CanvasObject> Members, Guid? Shown)> CoversFor(IEnumerable<FaceSetInfo> eyes, Dictionary<Guid, double> posed)
    {
        var heads = eyes.SelectMany(set => set.Members).Select(HeadOf).Where(head => head != null).ToHashSet();
        return RiggableObjects.Where(item => item.SwapSet != null && IsCoverSet(item.SwapSet) && HeadOf(item) is { } head && heads.Contains(head)).GroupBy(item => item.SwapSet!)
            .Select(group => ((IReadOnlyList<CanvasObject>)group.ToList(), (Guid?)group.FirstOrDefault(item => posed.GetValueOrDefault(item.Id, item.Opacity) > 0.5)?.Id)).ToList();
    }

    private static bool IsClosedLabel(string label) => label.Contains("Closed", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Switches every swap set of <paramref name="feature"/> in scope to the drawing called <paramref name="drawing"/> at the playhead. With <paramref name="hold"/> above zero
    /// the previous drawing comes back that many ticks later. Returns what happened.
    /// </summary>
    public string SwitchFeature(string feature, string drawing, int hold) => ApplyDrawings(new[] { (feature, drawing) }, hold, $"{feature}: {drawing}");

    private static readonly string[] ExpressionFeatures = { "Eye", "Brow", "Nose", "Mouth", "Pupil", "Glint" };

    /// <summary>The look of the faces in scope at the playhead (which drawing each expression feature shows) as an expression to save, or null when there is none.</summary>
    public Expression? CaptureExpression(string name)
    {
        var scoped = ScopedFaceSets().Where(set => ExpressionFeatures.Contains(set.Feature)).ToList();
        if (scoped.Count == 0 || string.IsNullOrWhiteSpace(name)) return null;
        var posed = ObjectAnimator.Pose(currentObjects, CurrentTick).ToDictionary(item => item.Id, item => item.Opacity);
        var parts = new List<ExpressionPart>();
        foreach (var group in scoped.GroupBy(set => set.Feature))
        {
            var set = group.First();
            var shown = ShownAt(set, posed);
            var index = shown == null ? -1 : set.Members.ToList().FindIndex(item => item.Id == shown);
            if (index >= 0) parts.Add(new ExpressionPart(group.Key, new[] { set.Labels[index] }));
        }
        var expression = new Expression(name.Trim(), parts.ToArray());
        return ExpressionLibrary.IsValid(expression) ? expression : null;
    }

    /// <summary>Applies a whole expression at the playhead, optionally returning to the previous look after <paramref name="hold"/> ticks.</summary>
    public string ApplyExpression(Expression expression, int hold)
    {
        var scoped = ScopedFaceSets();
        var picks = new List<(string Feature, string Drawing)>();
        foreach (var part in expression.Parts)
        {
            var drawings = scoped.Where(set => set.Feature == part.Feature).SelectMany(set => set.Labels).Distinct().ToList();
            if (Expressions.Choose(drawings, part.Prefer) is { } choice) picks.Add((part.Feature, choice));
        }
        return picks.Count == 0 ? $"Nothing in this face matches {expression.Name}." : ApplyDrawings(picks, hold, expression.Name);
    }

    private string ApplyDrawings(IReadOnlyList<(string Feature, string Drawing)> picks, int hold, string label)
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        var scoped = ScopedFaceSets();
        var start = CurrentTick;
        var total = PlaybackTiming.TotalTicks(Exposures);
        if (start >= total) return "Move the playhead onto the frame first.";
        hold = Math.Clamp(hold, 0, 400);
        var posed = ObjectAnimator.Pose(currentObjects, start).ToDictionary(item => item.Id, item => item.Opacity);
        var changes = new List<(FaceSetInfo Set, Guid To, Guid? From)>();
        foreach (var (feature, drawing) in picks)
            foreach (var set in scoped.Where(set => set.Feature == feature))
            {
                var index = set.Labels.ToList().FindIndex(l => l.Equals(drawing, StringComparison.OrdinalIgnoreCase));
                if (index >= 0) changes.Add((set, set.Members[index].Id, ShownAt(set, posed)));
            }
        if (changes.Count == 0) return "Those parts do not have that drawing.";
        var closingEyes = picks.Any(p => p.Feature == "Eye" && IsClosedLabel(p.Drawing));
        var covers = closingEyes ? CoversFor(changes.Where(c => c.Set.Feature == "Eye").Select(c => c.Set), posed) : new();
        var returnAt = hold > 0 && start + hold < total ? start + hold : -1;

        FinishStroke();
        foreach (var change in changes) KeySwapShown(change.Set.Members, change.To, start);
        foreach (var cover in covers) KeySwapShown(cover.Members, null, start);
        if (returnAt >= 0)
        {
            foreach (var change in changes) KeySwapShown(change.Set.Members, change.From, returnAt);
            foreach (var cover in covers) KeySwapShown(cover.Members, cover.Shown, returnAt);
        }
        history.Record($"Face: {label}", Capture());
        Changed();
        return returnAt >= 0 ? $"{label} at tick {start}, back after {hold} ticks." : $"{label} from tick {start}.";
    }

    /// <summary>
    /// Makes the mouth talk from the playhead: it flaps between one of its open shapes and its resting drawing every <paramref name="beat"/> ticks for <paramref name="length"/> ticks,
    /// picking a different open shape now and then so it does not look mechanical.
    /// </summary>
    public string Talk(int length, int beat, int? from = null)
    {
        if (!CanEditItems || IsPlaying) return "Stop playback first.";
        var mouths = ScopedFaceSets().Where(set => set.Feature == "Mouth").ToList();
        if (mouths.Count == 0) return "There is no mouth to animate. Add one from Face parts first.";
        var start = from ?? CurrentTick;
        var total = PlaybackTiming.TotalTicks(Exposures);
        beat = Math.Clamp(beat, 1, 12);
        length = Math.Clamp(length, beat * 2, 400);
        var end = Math.Min(start + length, total - 1);
        if (end - start < beat * 2) return "Make the frame longer (Hold) or move the playhead earlier: there is no room to talk here.";
        var posed = ObjectAnimator.Pose(currentObjects, start).ToDictionary(item => item.Id, item => item.Opacity);
        var random = new Random(5);

        FinishStroke();
        var flaps = 0;
        foreach (var set in mouths)
        {
            var rest = ShownAt(set, posed);
            var opens = set.Labels.Select((label, index) => (Label: label, Id: set.Members[index].Id)).Where(pair => Expressions.OpenMouths.Any(name => pair.Label.Equals(name, StringComparison.OrdinalIgnoreCase))).ToList();
            if (opens.Count == 0 || rest == null) continue;
            var open = true;
            for (var t = start; t <= end; t += beat)
            {
                var shown = open && t + beat <= end ? opens[random.Next(opens.Count)].Id : rest;
                KeySwapShown(set.Members, shown, t);
                if (open) flaps++;
                open = !open;
            }
            KeySwapShown(set.Members, rest, end);
        }
        if (flaps == 0) return "These mouths have no open drawing to talk with.";
        history.Record("Talk", Capture());
        Changed();
        return $"Talking from tick {start} to {end}.";
    }
}
