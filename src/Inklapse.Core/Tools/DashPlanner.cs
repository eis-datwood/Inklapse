using Inklapse.Core.Model;

namespace Inklapse.Core.Tools;

/// <summary>One run of a dashed outline: its points, the dash and gap lengths to repeat along it (page units), and whether it is a closed loop.</summary>
public sealed record DashPiece(IReadOnlyList<(double X, double Y)> Points, double[] Intervals, bool Closed);

/// <summary>
/// Splits a dashed or dotted outline at its corners and spaces the marks along each side so a dot or dash sits at every corner and the
/// pattern never leaves a stub. A smooth outline (an ellipse) is one loop with the pattern fitted evenly round it. The screen and the video
/// export both draw the pieces, so they agree.
/// </summary>
public static class DashPlanner
{
    private const double CornerDegrees = 35;
    private const double DotLength = 0.01;
    // A dash is three line widths long with a gap of two.
    private const double DashWidths = 3, GapWidths = 2;

    public static IReadOnlyList<DashPiece> Plan(IReadOnlyList<(double X, double Y)> outline, double width, string dash)
    {
        // Drop repeated points; a stroke that ends where it began is a closed loop.
        var points = new List<(double X, double Y)>();
        foreach (var point in outline)
            if (points.Count == 0 || Distance(points[^1], point) > 1e-6) points.Add(point);
        if (points.Count < 2) return Array.Empty<DashPiece>();
        var closed = points.Count > 3 && Distance(points[0], points[^1]) <= 1e-3;
        if (closed) points.RemoveAt(points.Count - 1);
        if (points.Count < 2) return Array.Empty<DashPiece>();

        var corners = new List<int>();
        for (var i = 0; i < points.Count; i++)
        {
            if (!closed && (i == 0 || i == points.Count - 1)) continue;
            var before = points[(i - 1 + points.Count) % points.Count];
            var after = points[(i + 1) % points.Count];
            if (TurnDegrees(before, points[i], after) > CornerDegrees) corners.Add(i);
        }

        var pieces = new List<DashPiece>();
        if (!closed)
        {
            var cuts = new List<int> { 0 };
            cuts.AddRange(corners);
            cuts.Add(points.Count - 1);
            for (var c = 0; c + 1 < cuts.Count; c++)
                pieces.Add(Fit(points.GetRange(cuts[c], cuts[c + 1] - cuts[c] + 1), width, dash, loop: false, includeEnd: c + 2 == cuts.Count));
            return pieces;
        }
        if (corners.Count == 0)
        {
            var loop = new List<(double X, double Y)>(points) { points[0] };
            return new[] { Fit(loop, width, dash, loop: true, includeEnd: false) };
        }
        for (var c = 0; c < corners.Count; c++)
        {
            var from = corners[c];
            var to = corners[(c + 1) % corners.Count];
            var run = new List<(double X, double Y)>();
            for (var i = from; ; i = (i + 1) % points.Count)
            {
                run.Add(points[i]);
                if (i == to && run.Count > 1) break;
            }
            pieces.Add(Fit(run, width, dash, loop: false, includeEnd: false));
        }
        return pieces;
    }

    /// <summary>Spaces the marks along one run: a dot or dash starts the run, and a whole number of them fits (a loop) or ends it exactly (a side).</summary>
    private static DashPiece Fit(List<(double X, double Y)> run, double width, string dash, bool loop, bool includeEnd)
    {
        var length = 0.0;
        for (var i = 1; i < run.Count; i++) length += Distance(run[i - 1], run[i]);
        length = Math.Max(length, 1e-6);
        if (dash == StrokeDashes.Dotted)
        {
            // Dots one dot-width apart edge to edge, centre to centre two line widths.
            var count = Math.Max(1, (int)Math.Round(length / (width * 2)));
            var spacing = (includeEnd ? length - 0.002 : length) / count;
            return new DashPiece(run, new[] { DotLength, Math.Max(DotLength, spacing - DotLength) }, loop);
        }
        double[] intervals;
        if (loop)
        {
            var count = Math.Max(1, (int)Math.Round(length / (width * (DashWidths + GapWidths))));
            var scale = length / (count * width * (DashWidths + GapWidths));
            intervals = new[] { width * DashWidths * scale, width * GapWidths * scale };
        }
        else
        {
            // n dashes and n-1 gaps fill the side exactly, so the side starts and ends on a dash.
            var count = Math.Max(1, (int)Math.Round((length / width + GapWidths) / (DashWidths + GapWidths)));
            var scale = count == 1 ? length / (width * DashWidths) : length / (width * (count * DashWidths + (count - 1) * GapWidths));
            intervals = count == 1 ? new[] { length, length } : new[] { width * DashWidths * scale, width * GapWidths * scale };
        }
        return new DashPiece(run, intervals, loop);
    }

    private static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static double TurnDegrees((double X, double Y) a, (double X, double Y) corner, (double X, double Y) b)
    {
        var inX = corner.X - a.X; var inY = corner.Y - a.Y;
        var outX = b.X - corner.X; var outY = b.Y - corner.Y;
        var cross = inX * outY - inY * outX;
        var dot = inX * outX + inY * outY;
        return Math.Abs(Math.Atan2(cross, dot)) * 180 / Math.PI;
    }
}
