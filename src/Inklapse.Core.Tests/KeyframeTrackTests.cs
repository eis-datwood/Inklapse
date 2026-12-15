using Inklapse.Core.Animation;

namespace Inklapse.Core.Tests;

public class KeyframeTrackTests
{
    [Theory]
    [InlineData(EasingKinds.Linear)]
    [InlineData(EasingKinds.EaseIn)]
    [InlineData(EasingKinds.EaseOut)]
    [InlineData(EasingKinds.EaseInOut)]
    [InlineData(EasingKinds.BounceOut)]
    [InlineData(EasingKinds.ElasticOut)]
    [InlineData(EasingKinds.Bezier)]
    public void Every_curve_starts_at_zero_and_ends_at_one(string kind)
    {
        var easing = new Easing(kind, 0.25, 0.1, 0.25, 1);
        Assert.Equal(0, easing.Apply(0), 6);
        Assert.Equal(1, easing.Apply(1), 6);
        Assert.Equal(0, easing.Apply(-5), 6);
        Assert.Equal(1, easing.Apply(5), 6);
    }

    [Fact]
    public void Ease_in_starts_slow_and_ease_out_starts_fast()
    {
        Assert.True(Easing.EaseIn.Apply(0.25) < 0.25);
        Assert.True(Easing.EaseOut.Apply(0.25) > 0.25);
        Assert.Equal(0.5, Easing.EaseInOut.Apply(0.5), 6);
    }

    [Fact]
    public void A_bezier_with_straight_controls_is_linear()
    {
        var line = Easing.CubicBezier(1.0 / 3, 1.0 / 3, 2.0 / 3, 2.0 / 3);
        for (var t = 0.1; t < 1; t += 0.1) Assert.Equal(t, line.Apply(t), 4);
    }

    [Fact]
    public void Hold_keeps_the_start_value_until_the_next_key()
    {
        var keys = new[] { new Keyframe(0, 10, new Easing(EasingKinds.Hold)), new Keyframe(10, 20) };
        Assert.Equal(10, KeyframeTrack.Evaluate(keys, 9.9));
        Assert.Equal(20, KeyframeTrack.Evaluate(keys, 10));
    }

    [Fact]
    public void Values_interpolate_and_hold_outside_the_keys()
    {
        var keys = KeyframeTrack.TwoKeys(10, 100, 20, 200);
        Assert.Equal(100, KeyframeTrack.Evaluate(keys, 0));
        Assert.Equal(150, KeyframeTrack.Evaluate(keys, 15));
        Assert.Equal(200, KeyframeTrack.Evaluate(keys, 99));
        Assert.Equal(7, KeyframeTrack.Evaluate(Array.Empty<Keyframe>(), 3, 7));
    }

    [Fact]
    public void Each_segment_uses_the_easing_of_the_key_that_starts_it()
    {
        var keys = new[] { new Keyframe(0, 0, Easing.EaseIn), new Keyframe(10, 100, Easing.Linear), new Keyframe(20, 200) };
        Assert.True(KeyframeTrack.Evaluate(keys, 5) < 50);
        Assert.Equal(150, KeyframeTrack.Evaluate(keys, 15), 6);
    }

    [Fact]
    public void Setting_a_key_replaces_one_at_the_same_time_and_keeps_order()
    {
        var keys = KeyframeTrack.TwoKeys(0, 0, 10, 10);
        keys = KeyframeTrack.SetKey(keys, new Keyframe(5, 50));
        keys = KeyframeTrack.SetKey(keys, new Keyframe(10, 99));
        Assert.Equal(new[] { 0.0, 5.0, 10.0 }, keys.Select(k => k.Time));
        Assert.Equal(99, keys[^1].Value);
        Assert.Equal(2, KeyframeTrack.RemoveKey(keys, 5).Length);
    }

    [Fact]
    public void Validation_rejects_bad_order_values_and_curves()
    {
        Assert.True(KeyframeTrack.IsValid(KeyframeTrack.TwoKeys(0, 0, 5, 5)));
        Assert.False(KeyframeTrack.IsValid(new[] { new Keyframe(5, 0), new Keyframe(5, 1) }));
        Assert.False(KeyframeTrack.IsValid(new[] { new Keyframe(0, double.NaN) }));
        Assert.False(KeyframeTrack.IsValid(new[] { new Keyframe(0, 0, Easing.CubicBezier(2, 0, 0.5, 1)) }));
        Assert.False(KeyframeTrack.IsValid(new[] { new Keyframe(0, 0, new Easing("Wobble")) }));
    }
}
