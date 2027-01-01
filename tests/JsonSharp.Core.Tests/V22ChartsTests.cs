using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Skia;
using SkiaSharp;

namespace JsonSharp.Core.Tests;

public sealed class V22ChartsTests
{
    [Fact]
    public void ChartData_ParsesAndRoundTripsLabeledColoredPoints()
    {
        var pts = ChartData.Parse("Core:45:#89B4FA,Skia:30:#CBA6F7,Web:25");
        Assert.Equal(3, pts.Count);
        Assert.Equal("Core", pts[0].Label);
        Assert.Equal(45f, pts[0].Value);
        Assert.NotNull(pts[0].Color);
        Assert.Null(pts[2].Color);

        var serialized = ChartData.Serialize(pts);
        var reparsed = ChartData.Parse(serialized);
        Assert.Equal(3, reparsed.Count);
        Assert.Equal(30f, reparsed[1].Value);
    }

    [Fact]
    public void AllFourChartWidgets_MeasureAndRenderCleanlyOnSkiaSurface()
    {
        ChartPoint[] series = [new("Mon", 12), new("Tue", 24), new("Wed", 18), new("Thu", 31)];

        var root = UI.Column(
            UI.LineChart(series, "Weekly Velocity").Width(320).Height(160),
            UI.BarChart(series, "Daily Output").Width(320).Height(160),
            UI.PieChart(series, "Split").Width(280).Height(160),
            UI.Gauge(74f, 100f, "CPU").Width(150).Height(120)
        ).Gap(10);

        using var session = UiSession.FromBuilder(() => root);
        session.Update(new Size(400, 700));

        Assert.Equal(4, session.Root!.Children.Count);
        Assert.Equal("LineChart", session.Root.Children[0].Type);
        Assert.Equal("BarChart", session.Root.Children[1].Type);
        Assert.Equal("PieChart", session.Root.Children[2].Type);
        Assert.Equal("Gauge", session.Root.Children[3].Type);

        using var measurer = new SkiaTextMeasurer();
        using var renderer = new SkiaRenderer(measurer);
        using var surface = SKSurface.Create(new SKImageInfo(400, 700));
        renderer.Render(surface.Canvas, session.Root, new Size(400, 700), null);
    }
}
