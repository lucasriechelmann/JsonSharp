using JsonSharp.Core.Layout;
using JsonSharp.Core.Styling;
using SkiaSharp;

namespace JsonSharp.Skia;

public readonly record struct CustomWidgetRenderContext(
    SKCanvas Canvas,
    UiNode Node,
    SKRect Bounds,
    UiStyle Style,
    float Opacity,
    SkiaTextMeasurer TextMeasurer);

/// <summary>
/// Extension point allowing applications to render custom GPU-accelerated SkiaSharp visuals
/// (charts, gauges, waveforms, maps) directly inside declarative .jui.json trees.
/// </summary>
public interface ICustomSkiaWidget
{
    void Render(CustomWidgetRenderContext context);
}

public sealed class DelegateSkiaWidget(Action<CustomWidgetRenderContext> draw) : ICustomSkiaWidget
{
    public void Render(CustomWidgetRenderContext context) => draw(context);
}
