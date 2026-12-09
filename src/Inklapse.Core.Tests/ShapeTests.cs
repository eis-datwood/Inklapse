namespace Inklapse.Core.Tests;

public class ShapeGeometryTests
{
    private static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(12)]
    public void PolygonIsClosedWithOneVertexPerSide(int sides)
    {
        var outline = ShapeGeometry.RegularPolygon((100, 100), 50, 0, sides);
        Assert.Equal(sides + 1, outline.Count);
        Assert.Equal(outline[0], outline[^1]);
        Assert.All(outline, p => Assert.Equal(50, Distance(p, (100, 100)), 6));
    }

    [Fact]
    public void RotationMovesTheFirstVertex()
    {
        var outline = ShapeGeometry.RegularPolygon((0, 0), 10, Math.PI / 2, 4);
        Assert.Equal(0, outline[0].X, 6);
        Assert.Equal(10, outline[0].Y, 6);
    }

    [Fact]
    public void SidesAreClamped() =>
        Assert.Equal(4, ShapeGeometry.RegularPolygon((0, 0), 10, 0, 1).Count);

    [Fact]
    public void StarDoublesTheVerticesAndPullsInnerOnesIn()
    {
        var outline = ShapeGeometry.RegularPolygon((0, 0), 100, 0, 5, 0, 60);
        Assert.Equal(11, outline.Count);
        Assert.Equal(100, Distance(outline[0], (0, 0)), 6);
        Assert.Equal(40, Distance(outline[1], (0, 0)), 6);
    }

    [Fact]
    public void RoundedCornersAddPointsAndStayInsideThePolygon()
    {
        var sharp = ShapeGeometry.RegularPolygon((0, 0), 100, 0, 4);
        var rounded = ShapeGeometry.RegularPolygon((0, 0), 100, 0, 4, 20);
        Assert.True(rounded.Count > sharp.Count);
        Assert.All(rounded, p => Assert.True(Distance(p, (0, 0)) <= 100.0001));
        Assert.Equal(rounded[0], rounded[^1]);
    }

    [Fact]
    public void CornerRoundingNeverExceedsHalfAnEdge()
    {
        var outline = ShapeGeometry.RegularPolygon((0, 0), 10, 0, 3, 1000);
        Assert.All(outline, p => Assert.True(double.IsFinite(p.X) && double.IsFinite(p.Y)));
    }
}

public class CustomShapesTests
{
    [Fact]
    public void HasAtLeastTenShapesIncludingTheDefault()
    {
        Assert.True(CustomShapes.Names.Count >= 10);
        Assert.Contains(CustomShapes.Default, CustomShapes.Names);
    }

    [Fact]
    public void EveryShapeFitsTheUnitBox()
    {
        foreach (var name in CustomShapes.Names)
        {
            var outline = CustomShapes.Outline(name);
            Assert.True(outline.Count >= 3, name);
            Assert.All(outline, p => Assert.True(Math.Abs(p.X) <= 1.0001 && Math.Abs(p.Y) <= 1.0001, $"{name} ({p.X:0.00}, {p.Y:0.00})"));
        }
    }

    [Fact]
    public void UnknownNamesFallBackToTheDefault() =>
        Assert.Equal(CustomShapes.Outline(CustomShapes.Default), CustomShapes.Outline("nope"));

    [Fact]
    public void FitStretchesToTheDraggedBox()
    {
        var outline = CustomShapes.Fit("Diamond", (0, 0), (200, 100));
        Assert.Equal((100.0, 0.0), outline[0]);
        Assert.Equal((200.0, 50.0), outline[1]);
    }

    [Fact]
    public void DraggingBackwardsMirrorsTheShape()
    {
        var forward = CustomShapes.Fit("Arrow", (0, 0), (100, 100));
        var backward = CustomShapes.Fit("Arrow", (100, 100), (0, 0));
        Assert.Equal(forward.Select(p => 100 - p.X), backward.Select(p => p.X));
    }
}
