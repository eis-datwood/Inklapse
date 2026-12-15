namespace Inklapse.Core.Animation;

/// <summary>Names of the built-in speed curves. A Bezier kind carries its own control points.</summary>
public static class EasingKinds
{
    public const string Linear = "Linear";
    public const string EaseIn = "EaseIn";
    public const string EaseOut = "EaseOut";
    public const string EaseInOut = "EaseInOut";
    public const string BounceOut = "BounceOut";
    public const string ElasticOut = "ElasticOut";
    /// <summary>Holds the start value until the next keyframe, then jumps.</summary>
    public const string Hold = "Hold";
    /// <summary>A CSS-style cubic bezier from (0,0) to (1,1) with control points (X1,Y1) and (X2,Y2).</summary>
    public const string Bezier = "Bezier";

    public static readonly string[] All = { Linear, EaseIn, EaseOut, EaseInOut, BounceOut, ElasticOut, Hold, Bezier };
    public static bool IsValid(string kind) => Array.IndexOf(All, kind) >= 0;
}

/// <summary>How the progress between two keyframes maps to the progress of the value. Maps 0..1 to 0..1 (bounce and elastic may overshoot in between).</summary>
public sealed record Easing(string Kind = EasingKinds.Linear, double X1 = 0, double Y1 = 0, double X2 = 1, double Y2 = 1)
{
    public static readonly Easing Linear = new();
    public static readonly Easing EaseIn = new(EasingKinds.EaseIn);
    public static readonly Easing EaseOut = new(EasingKinds.EaseOut);
    public static readonly Easing EaseInOut = new(EasingKinds.EaseInOut);

    public static Easing CubicBezier(double x1, double y1, double x2, double y2) => new(EasingKinds.Bezier, x1, y1, x2, y2);

    /// <summary>True when the curve is well formed: a known kind and, for a bezier, x control points within 0..1 so time stays monotonic.</summary>
    public bool IsValid =>
        EasingKinds.IsValid(Kind)
        && double.IsFinite(X1) && double.IsFinite(Y1) && double.IsFinite(X2) && double.IsFinite(Y2)
        && (Kind != EasingKinds.Bezier || (X1 >= 0 && X1 <= 1 && X2 >= 0 && X2 <= 1));

    /// <summary>Eased progress for linear progress <paramref name="t"/> (clamped to 0..1). 0 at 0 and 1 at 1.</summary>
    public double Apply(double t)
    {
        if (t <= 0) return 0;
        if (t >= 1) return 1;
        return Kind switch
        {
            EasingKinds.EaseIn => t * t * t,
            EasingKinds.EaseOut => 1 - Math.Pow(1 - t, 3),
            EasingKinds.EaseInOut => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2,
            EasingKinds.BounceOut => BounceOut(t),
            EasingKinds.ElasticOut => Math.Pow(2, -10 * t) * Math.Sin((t * 10 - 0.75) * (2 * Math.PI / 3)) + 1,
            EasingKinds.Hold => 0,
            EasingKinds.Bezier => SolveBezier(t),
            _ => t
        };
    }

    private static double BounceOut(double t)
    {
        const double n = 7.5625, d = 2.75;
        if (t < 1 / d) return n * t * t;
        if (t < 2 / d) { t -= 1.5 / d; return n * t * t + 0.75; }
        if (t < 2.5 / d) { t -= 2.25 / d; return n * t * t + 0.9375; }
        t -= 2.625 / d;
        return n * t * t + 0.984375;
    }

    /// <summary>Finds the bezier parameter whose x equals <paramref name="x"/> (bisection; x is monotonic) and returns its y.</summary>
    private double SolveBezier(double x)
    {
        double lo = 0, hi = 1, u = x;
        for (var i = 0; i < 40; i++)
        {
            u = (lo + hi) / 2;
            var current = Cubic(u, X1, X2);
            if (Math.Abs(current - x) < 1e-7) break;
            if (current < x) lo = u; else hi = u;
        }
        return Cubic(u, Y1, Y2);
    }

    private static double Cubic(double u, double p1, double p2)
    {
        var v = 1 - u;
        return 3 * v * v * u * p1 + 3 * v * u * u * p2 + u * u * u;
    }
}
