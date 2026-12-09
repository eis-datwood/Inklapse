namespace Inklapse.Core.Brushes;

/// <summary>
/// Turns a stroke path plus brush options into dabs. Shared by the canvas, the settings preview and video export.
/// Output is deterministic: the random sequence is seeded from the first point of the stroke.
/// </summary>
public static class BrushEngine
{
    private const int MaxDabsPerStroke = 20_000;

    /// <summary>Opacity applied to the whole stroke. Build-up instead folds it into each dab so overlaps get darker.</summary>
    public static double GroupOpacity(InkStyle style) => style.Brush is { BuildUp: true } ? 1 : style.Opacity;

    public static List<Stamp> Generate(IReadOnlyList<(double X, double Y)> points, InkStyle style)
    {
        var stamps = new List<Stamp>();
        if (points.Count == 0 || style.Brush is not { } options) return stamps;

        var path = Smooth(points, options.Smoothing);
        var generator = new DabGenerator(options, style, new Random(SeedFrom(path[0])), stamps);
        generator.Walk(path);
        if (options.DualBrush) stamps.AddRange(Generate(points, DualBrushStyle(style, options)));
        return stamps;
    }

    /// <summary>The secondary tip of a Dual Brush: a smaller brush scattered along the same path.</summary>
    private static InkStyle DualBrushStyle(InkStyle style, BrushOptions o) => style with
    {
        Width = Math.Max(0.5, style.Width * o.DualSize),
        Brush = o with
        {
            DualBrush = false, Spacing = o.DualSpacing, Scattering = true, Scatter = o.DualScatter, Count = o.DualCount,
            ShapeDynamics = false, Texture = false
        }
    };

    private static int SeedFrom((double X, double Y) first) => unchecked((int)(first.X * 7) * 73856093 ^ (int)(first.Y * 7) * 19349663);

    private static IReadOnlyList<(double X, double Y)> Smooth(IReadOnlyList<(double X, double Y)> points, double smoothing)
    {
        var path = points;
        if (smoothing > 0 && points.Count > 2)
            for (var pass = 0; pass < (int)Math.Ceiling(smoothing * 3); pass++) path = Chaikin(path);
        return path;
    }

    /// <summary>One round of Chaikin corner cutting.</summary>
    private static List<(double X, double Y)> Chaikin(IReadOnlyList<(double X, double Y)> points)
    {
        var result = new List<(double X, double Y)> { points[0] };
        for (var i = 0; i < points.Count - 1; i++)
        {
            var (p, q) = (points[i], points[i + 1]);
            result.Add((0.75 * p.X + 0.25 * q.X, 0.75 * p.Y + 0.25 * q.Y));
            result.Add((0.25 * p.X + 0.75 * q.X, 0.25 * p.Y + 0.75 * q.Y));
        }
        result.Add(points[^1]);
        return result;
    }

    /// <summary>Walks a path at the brush spacing and emits one or more dabs per step.</summary>
    private sealed class DabGenerator(BrushOptions options, InkStyle style, Random random, List<Stamp> output)
    {
        private readonly (byte R, byte G, byte B) baseColor = HexColor.Parse(style.Color);
        private readonly byte shape = (byte)Math.Max(0, Array.IndexOf(BrushCatalog.Tips, options.Tip));

        public void Walk(IReadOnlyList<(double X, double Y)> path)
        {
            if (path.Count == 1) { Emit(path[0].X, path[0].Y, 0); return; }
            var step = StepFor(path);
            var next = 0.0;
            var travelled = 0.0;
            for (var i = 1; i < path.Count; i++)
            {
                var (from, to) = (path[i - 1], path[i]);
                var segment = Distance(from, to);
                if (segment <= 0) continue;
                var direction = Math.Atan2(to.Y - from.Y, to.X - from.X);
                while (next <= travelled + segment)
                {
                    var t = (next - travelled) / segment;
                    Emit(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t, direction);
                    next += step;
                }
                travelled += segment;
            }
        }

        private double StepFor(IReadOnlyList<(double X, double Y)> path)
        {
            var length = 0.0;
            for (var i = 1; i < path.Count; i++) length += Distance(path[i - 1], path[i]);
            var step = Math.Max(0.5, style.Width * options.Spacing);
            return length / step > MaxDabsPerStroke ? length / MaxDabsPerStroke : step;
        }

        private void Emit(double x, double y, double direction)
        {
            var dabs = options.Scattering ? options.Count : 1;
            for (var k = 0; k < dabs; k++) output.Add(NextDab(x, y, direction));
        }

        private Stamp NextDab(double x, double y, double direction)
        {
            var diameter = style.Width;
            var angle = options.Angle;
            var roundness = options.Roundness;
            if (options.ShapeDynamics)
            {
                diameter *= 1 - options.SizeJitter * random.NextDouble() * (1 - options.MinDiameter);
                angle += options.AngleJitter * 180 * (random.NextDouble() * 2 - 1);
                if (options.FollowDirection) angle += direction * 180 / Math.PI;
                roundness *= 1 - options.RoundnessJitter * random.NextDouble() * 0.9;
            }

            var (offsetX, offsetY) = (0.0, 0.0);
            if (options.Scattering)
            {
                var offset = (random.NextDouble() * 2 - 1) * options.Scatter * style.Width;
                (offsetX, offsetY) = (-Math.Sin(direction) * offset, Math.Cos(direction) * offset);
            }

            var alpha = options.Transfer ? 1 - options.OpacityJitter * random.NextDouble() : 1.0;
            if (options.BuildUp) alpha *= style.Opacity;

            var (r, g, b) = baseColor;
            if (options.ColorDynamics && options.HueJitter > 0)
                (r, g, b) = ColorMath.ShiftHue(baseColor, (random.NextDouble() * 2 - 1) * options.HueJitter * 180);

            return new Stamp(x + offsetX, y + offsetY, Math.Max(0.5, diameter), angle, Math.Max(0.05, roundness), alpha, r, g, b, shape);
        }

        private static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }
}
