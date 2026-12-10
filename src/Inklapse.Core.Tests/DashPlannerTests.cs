using Inklapse.Core.Model;
using Inklapse.Core.Tools;

namespace Inklapse.Core.Tests;

public class DashPlannerTests
{
    private static readonly (double X, double Y)[] Box = { (100, 100), (480, 100), (480, 350), (100, 350), (100, 100) };

    [Fact]
    public void A_rectangle_is_split_into_its_four_sides()
    {
        Assert.Equal(4, DashPlanner.Plan(Box, 30, StrokeDashes.Dotted).Count);
        Assert.All(DashPlanner.Plan(Box, 30, StrokeDashes.Dashed), piece => Assert.False(piece.Closed));
    }

    [Fact]
    public void Dots_fit_each_side_whole_so_one_sits_on_every_corner()
    {
        foreach (var piece in DashPlanner.Plan(Box, 30, StrokeDashes.Dotted))
        {
            var length = Math.Abs(piece.Points[^1].X - piece.Points[0].X) + Math.Abs(piece.Points[^1].Y - piece.Points[0].Y);
            var period = piece.Intervals[0] + piece.Intervals[1];
            Assert.Equal(Math.Round(length / period), length / period, 6);
            Assert.InRange(period, 45, 75); // close to two line widths apart
        }
    }

    [Fact]
    public void Dashes_start_and_end_on_a_dash_at_every_side()
    {
        foreach (var piece in DashPlanner.Plan(Box, 20, StrokeDashes.Dashed))
        {
            var length = Math.Abs(piece.Points[^1].X - piece.Points[0].X) + Math.Abs(piece.Points[^1].Y - piece.Points[0].Y);
            var dash = piece.Intervals[0];
            var gap = piece.Intervals[1];
            var count = Math.Round((length + gap) / (dash + gap));
            Assert.Equal(length, count * dash + (count - 1) * gap, 6);
        }
    }

    [Fact]
    public void A_smooth_loop_is_one_closed_piece_fitted_round()
    {
        var circle = Enumerable.Range(0, 65).Select(i => (500 + 100 * Math.Cos(i * Math.Tau / 64), 300 + 100 * Math.Sin(i * Math.Tau / 64))).ToList();
        var pieces = DashPlanner.Plan(circle, 10, StrokeDashes.Dashed);
        var piece = Assert.Single(pieces);
        Assert.True(piece.Closed);
        var perimeter = Enumerable.Range(0, 64).Sum(i => Math.Sqrt(Math.Pow(circle[i + 1].Item1 - circle[i].Item1, 2) + Math.Pow(circle[i + 1].Item2 - circle[i].Item2, 2)));
        var count = perimeter / (piece.Intervals[0] + piece.Intervals[1]);
        Assert.Equal(Math.Round(count), count, 6);
    }

    [Fact]
    public void A_plain_line_is_a_single_open_piece()
    {
        var piece = Assert.Single(DashPlanner.Plan(new[] { (10.0, 10.0), (300.0, 40.0) }, 6, StrokeDashes.Dashed));
        Assert.False(piece.Closed);
    }
}
