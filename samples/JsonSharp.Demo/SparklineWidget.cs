using System.Globalization;
using JsonSharp.Skia;
using SkiaSharp;

namespace JsonSharp.Demo;

/// <summary>
/// Example user-drawn custom SkiaSharp widget registered via SkiaApp.RegisterWidget("Sparkline", ...).
/// Renders a smooth area sparkline chart from comma-separated numeric values in node.Text.
/// </summary>
public sealed class SparklineWidget : ICustomSkiaWidget
{
    public void Render(CustomWidgetRenderContext ctx)
    {
        var rect = ctx.Bounds;
        if (rect.Width < 12f || rect.Height < 8f)
            return;

        var values = ParseValues(ctx.Node.Text);
        if (values.Count < 2)
            values = [4f, 7f, 6f, 10f, 9f, 13f, 15f];

        float min = values.Min();
        float max = values.Max();
        float span = MathF.Max(1f, max - min);

        const float padX = 4f;
        const float padY = 4f;
        var w = MathF.Max(1f, rect.Width - padX * 2f);
        var h = MathF.Max(1f, rect.Height - padY * 2f);

        var accent = ctx.Style.Color ?? new Core.Styling.UiColor(137, 180, 250);
        var skAccent = new SKColor(accent.R, accent.G, accent.B, (byte)MathF.Round(accent.A * ctx.Opacity));
        var skFillTop = new SKColor(accent.R, accent.G, accent.B, (byte)MathF.Round(70 * ctx.Opacity));
        var skFillBot = new SKColor(accent.R, accent.G, accent.B, 0);

        var pts = new SKPoint[values.Count];
        for (int i = 0; i < values.Count; i++)
        {
            var x = rect.Left + padX + w * (i / (float)(values.Count - 1));
            var norm = (values[i] - min) / span;
            var y = rect.Bottom - padY - norm * h;
            pts[i] = new SKPoint(x, y);
        }

        using var lineBuilder = new SKPathBuilder();
        using var areaBuilder = new SKPathBuilder();
        lineBuilder.MoveTo(pts[0]);
        areaBuilder.MoveTo(pts[0].X, rect.Bottom - padY);
        areaBuilder.LineTo(pts[0]);

        for (int i = 1; i < pts.Length; i++)
        {
            var midX = (pts[i - 1].X + pts[i].X) / 2f;
            lineBuilder.CubicTo(midX, pts[i - 1].Y, midX, pts[i].Y, pts[i].X, pts[i].Y);
            areaBuilder.CubicTo(midX, pts[i - 1].Y, midX, pts[i].Y, pts[i].X, pts[i].Y);
        }
        areaBuilder.LineTo(pts[^1].X, rect.Bottom - padY);
        areaBuilder.Close();

        using var linePath = lineBuilder.Detach();
        using var areaPath = areaBuilder.Detach();

        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(rect.Left, rect.Top),
            new SKPoint(rect.Left, rect.Bottom),
            [skFillTop, skFillBot],
            SKShaderTileMode.Clamp);
        using var areaPaint = new SKPaint { Shader = shader, Style = SKPaintStyle.Fill, IsAntialias = true };
        ctx.Canvas.DrawPath(areaPath, areaPaint);

        using var linePaint = new SKPaint
        {
            Color = skAccent,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2f,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true
        };
        ctx.Canvas.DrawPath(linePath, linePaint);

        // Highlight latest data point
        using var dotPaint = new SKPaint { Color = skAccent, Style = SKPaintStyle.Fill, IsAntialias = true };
        ctx.Canvas.DrawCircle(pts[^1], 3.2f, dotPaint);
    }

    private static List<float> ParseValues(string? raw)
    {
        var list = new List<float>();
        if (string.IsNullOrWhiteSpace(raw)) return list;
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
                list.Add(f);
        }
        return list;
    }
}
