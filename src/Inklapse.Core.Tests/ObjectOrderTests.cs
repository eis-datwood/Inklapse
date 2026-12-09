namespace Inklapse.Core.Tests;

public sealed class ObjectOrderTests
{
    private static CanvasObject Of(string kind, int? stackAfter = null) =>
        new(Guid.NewGuid(), kind, 0, 0, 100, 100, StackAfter: stackAfter);

    [Theory]
    [InlineData(ObjectKinds.Fill, null, 5, 0)]
    [InlineData(ObjectKinds.Fill, 3, 5, 0)]
    [InlineData(ObjectKinds.Text, null, 5, 5)]
    [InlineData(ObjectKinds.Gradient, null, 5, 0)]
    [InlineData(ObjectKinds.Gradient, 0, 5, 0)]
    [InlineData(ObjectKinds.Gradient, 3, 5, 3)]
    [InlineData(ObjectKinds.Image, 9, 5, 5)]
    [InlineData(ObjectKinds.Image, ObjectKinds.InFront, 5, 5)]
    [InlineData(ObjectKinds.Gradient, -4, 5, 0)]
    public void Objects_sit_among_the_strokes_where_they_were_added(string kind, int? stackAfter, int strokes, int expected) =>
        Assert.Equal(expected, ObjectKinds.StackPosition(Of(kind, stackAfter), strokes));

    [Fact]
    public void A_gradient_added_after_three_strokes_stays_above_them_when_more_are_drawn()
    {
        var gradient = Of(ObjectKinds.Gradient, 3);
        Assert.Equal(3, ObjectKinds.StackPosition(gradient, 3));
        Assert.Equal(3, ObjectKinds.StackPosition(gradient, 8));
    }

    [Fact]
    public void Stacking_survives_a_project_round_trip()
    {
        var stacked = Of(ObjectKinds.Gradient, 2) with { Color = "#000000", EndColor = "#FFFFFF" };
        var json = System.Text.Json.JsonSerializer.Serialize(stacked);
        Assert.Equal(2, System.Text.Json.JsonSerializer.Deserialize<CanvasObject>(json)!.StackAfter);
    }
}
