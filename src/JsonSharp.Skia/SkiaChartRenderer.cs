using System.Globalization;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;
using SkiaSharp;

namespace JsonSharp.Skia;

/// <summary>
/// GPU-accelerated data visualization renderer for LineChart, BarChart, PieChart, and Gauge widgets.
/// </summary>
internal static class SkiaChartRenderer
{
    private static readonly UiColor[] DefaultPalette =
    [
        new(137, 180, 250), // Blue / Accent
        new(203, 166, 247), // Purple
        new(166, 227, 161), // Green
        new(249, 226, 175), // Yellow
        new(243, 139, 168), // Pink / Red
        new(116, 199, 236), // Cyan
        new(250, 179, 135)  // Peach
    ];

    public static void DrawLineChart(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity, SkiaTextMeasurer measurer)
    {
        var points = ResolvePoints(node);
        var pad = style.Padding ?? new Thickness(12f);
        var titleH = !string.IsNullOrWhiteSpace(node.Label) ? 22f : 0f;
        var plot = new SKRect(rect.Left + pad.Left + 26f, rect.Top + pad.Top + titleH + 6f, rect.Right - pad.Right - 8f, rect.Bottom - pad.Bottom - 20f);
        if (plot.Width < 20f || plot.Height < 20f) return;

        var textColor = new UiColor(205, 214, 244);
        var muted = new UiColor(166, 173, 200);
        var accent = (points.Count > 0 ? points[0].Color : null) ?? style.Color ?? DefaultPalette[0];

        DrawTitle(canvas, node.Label, rect.Left + pad.Left, rect.Top + pad.Top, textColor, opacity, measurer);
        if (points.Count == 0) return;

        float min = MathF.Min(0f, points.Min(p => p.Value));
        float max = MathF.Max(min + 1f, points.Max(p => p.Value));
        float span = max - min;

        // Horizontal gridlines + Y labels
        using var gridPaint = new SKPaint { Color = ToSk(muted, opacity * 0.2f), StrokeWidth = 1f };
        using var lblFont = measurer.CreateFont(10.5f, FontWeight.Normal, style.FontFamily);
        using var lblPaint = new SKPaint { Color = ToSk(muted, opacity * 0.9f), IsAntialias = true };
        for (int g = 0; g <= 3; g++)
        {
            var frac = g / 3f;
            var gy = plot.Bottom - frac * plot.Height;
            canvas.DrawLine(plot.Left, gy, plot.Right, gy, gridPaint);
            var yVal = (min + frac * span).ToString("0.#", CultureInfo.InvariantCulture);
            var yw = lblFont.MeasureText(yVal);
            canvas.DrawText(yVal, plot.Left - yw - 5f, gy + 3.5f, SKTextAlign.Left, lblFont, lblPaint);
        }

        var coords = new SKPoint[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            var x = points.Count == 1 ? plot.MidX : plot.Left + plot.Width * (i / (float)(points.Count - 1));
            var y = plot.Bottom - ((points[i].Value - min) / span) * plot.Height;
            coords[i] = new SKPoint(x, y);
        }

        using var lineB = new SKPathBuilder();
        using var areaB = new SKPathBuilder();
        lineB.MoveTo(coords[0]);
        areaB.MoveTo(coords[0].X, plot.Bottom);
        areaB.LineTo(coords[0]);
        for (int i = 1; i < coords.Length; i++)
        {
            var midX = (coords[i - 1].X + coords[i].X) / 2f;
            lineB.CubicTo(midX, coords[i - 1].Y, midX, coords[i].Y, coords[i].X, coords[i].Y);
            areaB.CubicTo(midX, coords[i - 1].Y, midX, coords[i].Y, coords[i].X, coords[i].Y);
        }
        areaB.LineTo(coords[^1].X, plot.Bottom);
        areaB.Close();

        using var linePath = lineB.Detach();
        using var areaPath = areaB.Detach();

        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(plot.Left, plot.Top),
            new SKPoint(plot.Left, plot.Bottom),
            [ToSk(accent, opacity * 0.32f), ToSk(accent, 0f)],
            SKShaderTileMode.Clamp);
        using var areaPaint = new SKPaint { Shader = shader, Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawPath(areaPath, areaPaint);

        using var linePaint = new SKPaint { Color = ToSk(accent, opacity), Style = SKPaintStyle.Stroke, StrokeWidth = 2.4f, StrokeCap = SKStrokeCap.Round, IsAntialias = true };
        canvas.DrawPath(linePath, linePaint);

        using var dotFill = new SKPaint { Color = ToSk(accent, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var dotStroke = new SKPaint { Color = ToSk(style.Background ?? new UiColor(30, 30, 46), opacity), Style = SKPaintStyle.Stroke, StrokeWidth = 1.6f, IsAntialias = true };
        for (int i = 0; i < coords.Length; i++)
        {
            canvas.DrawCircle(coords[i], 3.8f, dotFill);
            canvas.DrawCircle(coords[i], 3.8f, dotStroke);

            var xl = points[i].Label;
            var xw = lblFont.MeasureText(xl);
            canvas.DrawText(xl, coords[i].X - xw / 2f, plot.Bottom + 14f, SKTextAlign.Left, lblFont, lblPaint);
        }
    }

    public static void DrawBarChart(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity, SkiaTextMeasurer measurer)
    {
        var points = ResolvePoints(node);
        var pad = style.Padding ?? new Thickness(12f);
        var titleH = !string.IsNullOrWhiteSpace(node.Label) ? 22f : 0f;
        var plot = new SKRect(rect.Left + pad.Left + 8f, rect.Top + pad.Top + titleH + 14f, rect.Right - pad.Right - 8f, rect.Bottom - pad.Bottom - 20f);
        if (plot.Width < 20f || plot.Height < 20f) return;

        var textColor = style.Color ?? new UiColor(205, 214, 244);
        var muted = new UiColor(166, 173, 200);
        DrawTitle(canvas, node.Label, rect.Left + pad.Left, rect.Top + pad.Top, textColor, opacity, measurer);
        if (points.Count == 0) return;

        float max = MathF.Max(1f, points.Max(p => MathF.Max(0f, p.Value)));
        using var basePaint = new SKPaint { Color = ToSk(muted, opacity * 0.3f), StrokeWidth = 1f };
        canvas.DrawLine(plot.Left, plot.Bottom, plot.Right, plot.Bottom, basePaint);

        using var lblFont = measurer.CreateFont(10.5f, FontWeight.Medium, style.FontFamily);
        using var lblPaint = new SKPaint { Color = ToSk(muted, opacity), IsAntialias = true };
        using var valPaint = new SKPaint { Color = ToSk(textColor, opacity * 0.9f), IsAntialias = true };

        var slotW = plot.Width / points.Count;
        var barW = MathF.Min(42f, MathF.Max(8f, slotW * 0.58f));

        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            var barH = MathF.Max(2f, (MathF.Max(0f, p.Value) / max) * plot.Height);
            var bx = plot.Left + i * slotW + (slotW - barW) / 2f;
            var by = plot.Bottom - barH;
            var barRect = new SKRect(bx, by, bx + barW, plot.Bottom);
            var col = p.Color ?? DefaultPalette[i % DefaultPalette.Length];

            using var barPaint = new SKPaint { Color = ToSk(col, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawRoundRect(barRect, 5f, 5f, barPaint);

            var vStr = p.Value.ToString("0.#", CultureInfo.InvariantCulture);
            var vw = lblFont.MeasureText(vStr);
            canvas.DrawText(vStr, bx + (barW - vw) / 2f, by - 4f, SKTextAlign.Left, lblFont, valPaint);

            var lw = lblFont.MeasureText(p.Label);
            canvas.DrawText(p.Label, bx + (barW - lw) / 2f, plot.Bottom + 14f, SKTextAlign.Left, lblFont, lblPaint);
        }
    }

    public static void DrawPieChart(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity, SkiaTextMeasurer measurer)
    {
        var points = ResolvePoints(node);
        var pad = style.Padding ?? new Thickness(12f);
        var titleH = !string.IsNullOrWhiteSpace(node.Label) ? 22f : 0f;
        var textColor = style.Color ?? new UiColor(205, 214, 244);
        DrawTitle(canvas, node.Label, rect.Left + pad.Left, rect.Top + pad.Top, textColor, opacity, measurer);
        if (points.Count == 0) return;

        var total = points.Sum(p => MathF.Max(0f, p.Value));
        if (total <= 0.0001f) return;

        var innerTop = rect.Top + pad.Top + titleH + 4f;
        var innerH = MathF.Max(24f, rect.Bottom - pad.Bottom - innerTop);
        var legendW = MathF.Min(120f, rect.Width * 0.44f);
        var pieAreaW = MathF.Max(24f, rect.Width - pad.Horizontal - legendW - 8f);
        var diameter = MathF.Min(pieAreaW, innerH);
        var radius = diameter / 2f;
        var cx = rect.Left + pad.Left + pieAreaW / 2f;
        var cy = innerTop + innerH / 2f;
        var strokeW = MathF.Max(10f, radius * 0.36f);
        var arcRadius = MathF.Max(4f, radius - strokeW / 2f);
        var arcRect = new SKRect(cx - arcRadius, cy - arcRadius, cx + arcRadius, cy + arcRadius);

        float startAngle = -90f;
        for (int i = 0; i < points.Count; i++)
        {
            var sweep = (MathF.Max(0f, points[i].Value) / total) * 360f;
            if (sweep <= 0.2f) continue;
            var col = points[i].Color ?? DefaultPalette[i % DefaultPalette.Length];

            using var arcPaint = new SKPaint
            {
                Color = ToSk(col, opacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = strokeW,
                IsAntialias = true
            };
            using var pb = new SKPathBuilder();
            pb.AddArc(arcRect, startAngle, MathF.Max(0.5f, sweep - 1.2f));
            using var arcPath = pb.Detach();
            canvas.DrawPath(arcPath, arcPaint);
            startAngle += sweep;
        }

        // Right-side legend
        using var font = measurer.CreateFont(11.5f, FontWeight.Medium, style.FontFamily);
        var lx = rect.Left + pad.Left + pieAreaW + 10f;
        var rowH = 18f;
        var ly = innerTop + MathF.Max(0f, (innerH - points.Count * rowH) / 2f);
        for (int i = 0; i < points.Count && ly + rowH <= rect.Bottom; i++)
        {
            var p = points[i];
            var col = p.Color ?? DefaultPalette[i % DefaultPalette.Length];
            var pct = (int)MathF.Round((MathF.Max(0f, p.Value) / total) * 100f);
            using var dotP = new SKPaint { Color = ToSk(col, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawCircle(lx + 4f, ly + 8f, 4f, dotP);
            using var txtP = new SKPaint { Color = ToSk(textColor, opacity), IsAntialias = true };
            canvas.DrawText($"{p.Label} ({pct}%)", lx + 13f, ly + 12f, SKTextAlign.Left, font, txtP);
            ly += rowH;
        }
    }

    public static void DrawGauge(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity, SkiaTextMeasurer measurer)
    {
        var pad = style.Padding ?? new Thickness(10f);
        var w = MathF.Max(24f, rect.Width - pad.Horizontal);
        var h = MathF.Max(24f, rect.Height - pad.Vertical);
        var size = MathF.Min(w, h);
        var strokeW = MathF.Max(7f, size * 0.11f);
        var r = MathF.Max(8f, (size - strokeW) / 2f);
        var cx = rect.MidX;
        var cy = rect.Top + pad.Top + h * 0.56f;
        var arcRect = new SKRect(cx - r, cy - r, cx + r, cy + r);

        var max = node.Max > 0.0001f ? node.Max : 100f;
        var value = node.NumericValue;
        if (MathF.Abs(value) < 0.0001f && !string.IsNullOrWhiteSpace(node.Text) &&
            float.TryParse(node.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedVal))
        {
            value = parsedVal;
        }
        var ratio = Math.Clamp(value / max, 0f, 1f);

        const float startAngle = 140f;
        const float totalSweep = 260f;
        var accent = style.Color ?? DefaultPalette[0];
        var trackColor = style.BorderColor ?? new UiColor(49, 50, 68);

        using var trackPaint = new SKPaint { Color = ToSk(trackColor, opacity), Style = SKPaintStyle.Stroke, StrokeWidth = strokeW, StrokeCap = SKStrokeCap.Round, IsAntialias = true };
        using var tb = new SKPathBuilder();
        tb.AddArc(arcRect, startAngle, totalSweep);
        using var trackPath = tb.Detach();
        canvas.DrawPath(trackPath, trackPaint);

        if (ratio > 0.001f)
        {
            using var valPaint = new SKPaint { Color = ToSk(accent, opacity), Style = SKPaintStyle.Stroke, StrokeWidth = strokeW, StrokeCap = SKStrokeCap.Round, IsAntialias = true };
            using var vb = new SKPathBuilder();
            vb.AddArc(arcRect, startAngle, totalSweep * ratio);
            using var valPath = vb.Detach();
            canvas.DrawPath(valPath, valPaint);
        }

        // Center value & label
        var valText = $"{MathF.Round(ratio * 100f)}%";
        using var valFont = measurer.CreateFont(MathF.Max(14f, size * 0.21f), FontWeight.Bold, style.FontFamily);
        using var valTxtPaint = new SKPaint { Color = ToSk(new UiColor(205, 214, 244), opacity), IsAntialias = true };
        var vw = valFont.MeasureText(valText);
        canvas.DrawText(valText, cx - vw / 2f, cy + 4f, SKTextAlign.Left, valFont, valTxtPaint);

        if (!string.IsNullOrWhiteSpace(node.Label))
        {
            using var lblFont = measurer.CreateFont(11f, FontWeight.Medium, style.FontFamily);
            using var lblPaint = new SKPaint { Color = ToSk(new UiColor(166, 173, 200), opacity), IsAntialias = true };
            var lw = lblFont.MeasureText(node.Label);
            canvas.DrawText(node.Label, cx - lw / 2f, cy + r * 0.65f, SKTextAlign.Left, lblFont, lblPaint);
        }
    }

    private static IReadOnlyList<ChartPoint> ResolvePoints(UiNode node)
    {
        if (!string.IsNullOrWhiteSpace(node.Text))
            return ChartData.Parse(node.Text);
        if (node.Props.TryGetValue("data", out var dataStr) && !string.IsNullOrWhiteSpace(dataStr))
            return ChartData.Parse(dataStr);
        return [];
    }

    private static void DrawTitle(SKCanvas canvas, string? title, float x, float y, UiColor color, float opacity, SkiaTextMeasurer measurer)
    {
        if (string.IsNullOrWhiteSpace(title)) return;
        using var font = measurer.CreateFont(13f, FontWeight.SemiBold, null);
        using var paint = new SKPaint { Color = ToSk(color, opacity), IsAntialias = true };
        canvas.DrawText(title, x, y - font.Metrics.Ascent, SKTextAlign.Left, font, paint);
    }

    private static SKColor ToSk(UiColor c, float opacity) =>
        new(c.R, c.G, c.B, (byte)Math.Clamp(MathF.Round(c.A * opacity), 0, 255));
}
