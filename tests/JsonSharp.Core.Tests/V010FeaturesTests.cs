using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;
using JsonSharp.Skia;
using SkiaSharp;

namespace JsonSharp.Core.Tests;

public sealed class V010FeaturesTests
{
    [Fact]
    public void KeyframeAnimation_ParsesShorthandAndObject_AndInterpolatesSpinAndScaleIn()
    {
        Assert.True(KeyframeAnimation.TryParse("spin 1000ms loop", out var spin));
        Assert.NotNull(spin);
        Assert.Equal("spin", spin!.Name);
        Assert.Equal(1000f, spin.DurationMs);
        Assert.True(spin.Loop);

        var midSpin = spin.ApplyAt(UiStyle.Empty, 0.5f);
        Assert.Equal(180f, midSpin.Rotate ?? 0f, 1);

        Assert.True(KeyframeAnimation.TryParse("scaleIn 200ms", out var scaleIn));
        var startScale = scaleIn!.ApplyAt(UiStyle.Empty, 0f);
        var endScale = scaleIn.ApplyAt(UiStyle.Empty, 1f);
        Assert.Equal(0f, startScale.Opacity ?? -1f, 2);
        Assert.Equal(0.92f, startScale.Scale ?? 0f, 2);
        Assert.Equal(1f, endScale.Opacity ?? 0f, 2);
        Assert.Equal(1f, endScale.Scale ?? 0f, 2);
    }

    [Fact]
    public void UiSession_TicksKeyframeAnimations_AndComputesAnimatedTransforms()
    {
        const string markup = """
        {
          "type": "Box",
          "id": "spinner",
          "style": {
            "width": 32,
            "height": 32,
            "animation": { "name": "spin", "duration": 1000, "loop": true }
          }
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(markup));
        session.Update(new Size(200, 200));

        Assert.True(session.TickAnimations(0.25f));
        var rot = session.Root!.ResolveRenderStyle().Rotate ?? 0f;
        Assert.InRange(rot, 85f, 95f);
    }

    [Fact]
    public void SvgWidget_ParsesProperties_AndRendersWithoutErrorOnSkiaCanvas()
    {
        const string markup = """
        {
          "type": "Svg",
          "path": "M12 2L15 8L22 9L17 14L18 21L12 18L6 21L7 14L2 9L9 8Z",
          "viewBox": "0 0 24 24",
          "strokeWidth": 1.5,
          "fill": true,
          "style": { "width": 32, "height": 32, "color": "#CBA6F7", "rotate": 15, "scale": 1.1 }
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(markup));
        session.Update(new Size(100, 100));

        var node = session.Root!;
        Assert.Equal("Svg", node.Type);
        Assert.Equal("0 0 24 24", node.ViewBox);
        Assert.Equal(1.5f, node.StrokeWidth);
        Assert.True(node.FillSvg);

        using var measurer = new SkiaTextMeasurer();
        using var renderer = new SkiaRenderer(measurer);
        using var surface = SKSurface.Create(new SKImageInfo(100, 100));
        renderer.Render(surface.Canvas, node, new Size(100, 100), null);
    }

    [Fact]
    public void CustomSkiaWidget_InvokesRegisteredCallbackWithResolvedBounds()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            {
              "type": "Gauge",
              "text": "75",
              "style": { "width": 120, "height": 60, "color": "#A6E3A1" }
            }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(markup));
        session.Update(new Size(200, 200));

        bool invoked = false;
        string? capturedText = null;
        SKRect capturedBounds = default;

        using var measurer = new SkiaTextMeasurer();
        using var renderer = new SkiaRenderer(measurer);
        renderer.RegisterWidget("Gauge", ctx =>
        {
            invoked = true;
            capturedText = ctx.Node.Text;
            capturedBounds = ctx.Bounds;
        });

        using var surface = SKSurface.Create(new SKImageInfo(200, 200));
        renderer.Render(surface.Canvas, session.Root, new Size(200, 200), null);

        Assert.True(invoked);
        Assert.Equal("75", capturedText);
        Assert.Equal(120f, capturedBounds.Width);
        Assert.Equal(60f, capturedBounds.Height);
    }
}
