using Inklapse.Core.Animation;
using Inklapse.Core.Model;
using Inklapse.Core.Tools;

namespace Inklapse.Desktop.Views;

/// <summary>
/// Turning drawn strokes into a single drawing object and back. Strokes are raw points on a layer; as an object they can be moved, scaled,
/// turned, faded, keyframed and made part of a rig, while staying vector.
/// </summary>
public sealed partial class DrawingCanvas
{
    public int SelectedStrokeCount => selectedStrokes.Count;

    public bool CanMakeDrawingObject => selectedStrokes.Count > 0 && CanEditItems && !IsPlaying;

    public bool CanReleaseDrawingObject => SelectedObject is { Kind: ObjectKinds.Drawing } && CanEditItems && !IsPlaying;

    /// <summary>Replaces the selected strokes with one drawing object that sits where the lowest of them was.</summary>
    public void MakeDrawingObject()
    {
        if (!CanMakeDrawingObject) return;
        FinishStroke();
        var indices = Enumerable.Range(0, strokes.Count).Where(i => selectedStrokes.Contains(strokes[i])).ToList();
        if (indices.Count == 0) return;
        var names = indices.Select(i => currentStyles[i].Group).Distinct().ToList();
        var name = names.Count == 1 && !string.IsNullOrEmpty(names[0]) ? names[0] : null;
        var lifted = DrawingObjects.Lift(
            indices.Select(i => strokes[i].Select(p => new InkPoint(p.X, p.Y)).ToArray()).ToList(),
            indices.Select(i => currentStyles[i] with { Group = null }).ToList(),
            Guid.NewGuid(), DocumentWidth, DocumentHeight, name ?? "Drawing");
        if (lifted == null) return;
        for (var n = indices.Count - 1; n >= 0; n--)
        {
            strokes.RemoveAt(indices[n]);
            currentStyles.RemoveAt(indices[n]);
            ShiftErasures(indices[n], -1);
        }
        // The strokes beneath the lowest lifted one are untouched, so the object sits just above them.
        var item = lifted with { StackAfter = indices[0] };
        currentObjects.Add(item);
        strokeGeometryCache.Clear(); stampCache.Clear();
        selectedStrokes.Clear();
        selectedObjects.Clear();
        selectedObjects.Add(item.Id);
        SelectedObjectId = item.Id;
        history.Record("Make drawing object", Capture());
        Changed();
    }

    /// <summary>Puts the selected drawing object's strokes back on the layer as ordinary strokes (as it looks at the playhead) and removes the object.</summary>
    public void ReleaseDrawingObject()
    {
        if (!CanReleaseDrawingObject || SelectedObject is not { Kind: ObjectKinds.Drawing } item) return;
        FinishStroke();
        var posed = ObjectAnimator.At(item, CurrentTick);
        var (points, styles) = DrawingObjects.ToStrokes(posed);
        var at = Math.Clamp(item.StackAfter ?? strokes.Count, 0, strokes.Count);
        currentObjects.RemoveAll(o => o.Id == item.Id);
        selectedStrokes.Clear();
        selectedObjects.Clear();
        for (var n = 0; n < points.Length; n++)
        {
            var stroke = points[n].Select(p => new Avalonia.Point(Math.Clamp(p.X, 0, DocumentWidth), Math.Clamp(p.Y, 0, DocumentHeight))).ToList();
            strokes.Insert(at + n, stroke);
            currentStyles.Insert(at + n, styles[n]);
            ShiftErasures(at + n, 1);
            selectedStrokes.Add(stroke);
        }
        SelectedObjectId = null;
        strokeGeometryCache.Clear(); stampCache.Clear();
        history.Record("Release drawing object", Capture());
        Changed();
    }
}
