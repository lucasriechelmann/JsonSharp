using JsonSharp.Core.Layout;
using JsonSharp.Core.Styling;
using SkiaSharp;

namespace JsonSharp.Skia;

public sealed class SkiaRenderer
{
    private readonly SkiaTextMeasurer _textMeasurer;

    public SkiaRenderer(SkiaTextMeasurer textMeasurer)
    {
        _textMeasurer = textMeasurer;
    }

    public void Render(SKCanvas canvas, UiNode? root, Size viewport, string? errorOverlay, bool caretVisible = true)
    {
        canvas.Clear(new SKColor(24, 24, 37, 255));

        if (root is not null)
        {
            RenderNode(canvas, root, parentOpacity: 1f, caretVisible);
        }

        if (!string.IsNullOrWhiteSpace(errorOverlay))
        {
            RenderErrorOverlay(canvas, viewport, errorOverlay);
        }
    }

    private void RenderNode(SKCanvas canvas, UiNode node, float parentOpacity, bool caretVisible)
    {
        var style = node.ResolveEffectiveStyle();
        var opacity = Math.Clamp(parentOpacity * (style.Opacity ?? 1f), 0f, 1f);
        if (opacity <= 0.001f)
            return;

        var type = node.Type.ToLowerInvariant();
        var bounds = node.Bounds;
        var rect = new SKRect(bounds.X, bounds.Y, bounds.Right, bounds.Bottom);
        var radius = style.BorderRadius ?? (type is "button" or "textinput" ? 8f : 0f);

        // Background fill
        var bg = style.Background;
        if (bg is null && type == "button")
        {
            bg = node.IsPressed
                ? new UiColor(88, 91, 112)
                : node.IsHovered
                    ? new UiColor(69, 71, 90)
                    : new UiColor(49, 50, 68);
        }
        else if (bg is null && type == "textinput")
        {
            bg = new UiColor(17, 17, 27);
        }

        if (bg.HasValue && bg.Value.A > 0)
        {
            using var fillPaint = new SKPaint
            {
                Color = ToSkColor(bg.Value, opacity),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };

            if (radius > 0f)
                canvas.DrawRoundRect(rect, radius, radius, fillPaint);
            else
                canvas.DrawRect(rect, fillPaint);
        }

        // Border stroke
        var borderColor = style.BorderColor;
        var borderWidth = style.BorderWidth ?? 0f;
        if (type == "textinput" && borderColor is null)
        {
            borderColor = node.IsFocused
                ? new UiColor(137, 180, 250)
                : node.IsHovered
                    ? new UiColor(88, 91, 112)
                    : new UiColor(69, 71, 90);
            borderWidth = node.IsFocused ? 2f : 1f;
        }

        if (borderColor.HasValue && borderWidth > 0f)
        {
            using var borderPaint = new SKPaint
            {
                Color = ToSkColor(borderColor.Value, opacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = borderWidth,
                IsAntialias = true
            };

            var inset = borderWidth / 2f;
            var strokeRect = new SKRect(rect.Left + inset, rect.Top + inset, rect.Right - inset, rect.Bottom - inset);
            if (radius > 0f)
                canvas.DrawRoundRect(strokeRect, MathF.Max(0, radius - inset), MathF.Max(0, radius - inset), borderPaint);
            else
                canvas.DrawRect(strokeRect, borderPaint);
        }

        if (type == "text")
        {
            DrawTextBlock(canvas, node.Text ?? string.Empty, rect, style, opacity, defaultColor: UiColor.White, centerVertically: false);
            return;
        }

        if (type == "textinput")
        {
            DrawTextInput(canvas, node, rect, style, opacity, caretVisible);
            return;
        }

        if (type == "button" && node.Children.Count == 0)
        {
            var label = node.Label ?? node.Text ?? string.Empty;
            var padding = style.Padding ?? new Thickness(10f, 18f);
            var inner = new SKRect(
                rect.Left + padding.Left,
                rect.Top + padding.Top,
                rect.Right - padding.Right,
                rect.Bottom - padding.Bottom);
            var buttonStyle = style with { TextAlign = style.TextAlign ?? TextAlign.Center };
            DrawTextBlock(canvas, label, inner, buttonStyle, opacity, defaultColor: UiColor.White, centerVertically: true);
            return;
        }

        if (type == "scrollview")
        {
            RenderScrollView(canvas, node, rect, radius, opacity, caretVisible);
            return;
        }

        if (node.Children.Count > 0)
        {
            int saveCount = canvas.Save();
            if (radius > 0f)
            {
                using var rrect = new SKRoundRect(rect, radius);
                canvas.ClipRoundRect(rrect, antialias: true);
            }

            foreach (var child in node.Children)
                RenderNode(canvas, child, opacity, caretVisible);

            canvas.RestoreToCount(saveCount);
        }
    }

    private void RenderScrollView(SKCanvas canvas, UiNode node, SKRect rect, float radius, float opacity, bool caretVisible)
    {
        int saveCount = canvas.Save();
        if (radius > 0f)
        {
            using var rrect = new SKRoundRect(rect, radius);
            canvas.ClipRoundRect(rrect, antialias: true);
        }
        else
        {
            canvas.ClipRect(rect);
        }

        canvas.Translate(0f, -node.ScrollOffsetY);
        foreach (var child in node.Children)
        {
            // Cull children completely outside the scroll viewport
            var childTop = child.Bounds.Y - node.ScrollOffsetY;
            var childBottom = child.Bounds.Bottom - node.ScrollOffsetY;
            if (childBottom < rect.Top - 20f || childTop > rect.Bottom + 20f)
                continue;

            RenderNode(canvas, child, opacity, caretVisible);
        }

        canvas.RestoreToCount(saveCount);

        // Draw subtle scrollbar when content overflows
        if (node.MaxScrollY > 0.5f && node.ScrollContentHeight > 0f)
        {
            const float barW = 6f;
            const float margin = 4f;
            var trackH = MathF.Max(20f, rect.Height - margin * 2f);
            var visibleRatio = Math.Clamp(rect.Height / node.ScrollContentHeight, 0.12f, 1f);
            var thumbH = MathF.Max(28f, trackH * visibleRatio);
            var scrollFrac = node.ScrollOffsetY / node.MaxScrollY;
            var thumbY = rect.Top + margin + (trackH - thumbH) * scrollFrac;
            var thumbX = rect.Right - barW - margin;

            using var trackPaint = new SKPaint
            {
                Color = new SKColor(255, 255, 255, (byte)(20 * opacity)),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            canvas.DrawRoundRect(new SKRect(thumbX, rect.Top + margin, thumbX + barW, rect.Bottom - margin), 3f, 3f, trackPaint);

            using var thumbPaint = new SKPaint
            {
                Color = new SKColor(166, 173, 200, (byte)(145 * opacity)),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            canvas.DrawRoundRect(new SKRect(thumbX, thumbY, thumbX + barW, thumbY + thumbH), 3f, 3f, thumbPaint);
        }
    }

    private void DrawTextInput(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity, bool caretVisible)
    {
        var padding = style.Padding ?? new Thickness(10f, 14f);
        var inner = new SKRect(
            rect.Left + padding.Left,
            rect.Top + padding.Top,
            MathF.Max(rect.Left + padding.Left + 1f, rect.Right - padding.Right),
            MathF.Max(rect.Top + padding.Top + 1f, rect.Bottom - padding.Bottom));

        var fontSize = style.FontSize ?? 15f;
        var weight = style.FontWeight ?? FontWeight.Normal;
        using var font = _textMeasurer.CreateFont(fontSize, weight, style.FontFamily);

        var text = node.Text ?? string.Empty;
        var showPlaceholder = text.Length == 0 && !string.IsNullOrEmpty(node.Placeholder);
        var display = showPlaceholder ? node.Placeholder! : text;
        var color = showPlaceholder
            ? new UiColor(108, 112, 134)
            : (style.Color ?? new UiColor(205, 214, 244));

        var metrics = font.Metrics;
        var lineHeight = SkiaTextMeasurer.GetLineHeight(font, fontSize);
        var baseline = inner.Top + (inner.Height - lineHeight) / 2f - metrics.Ascent + (lineHeight - (metrics.Descent - metrics.Ascent)) / 2f;

        var caretIndex = Math.Clamp(node.CaretIndex, 0, text.Length);
        var caretOffset = caretIndex > 0 ? font.MeasureText(text[..caretIndex]) : 0f;
        var scrollX = caretOffset > inner.Width - 4f ? caretOffset - (inner.Width - 4f) : 0f;

        int saveCount = canvas.Save();
        canvas.ClipRect(inner);

        if (!string.IsNullOrEmpty(display))
        {
            using var paint = new SKPaint
            {
                Color = ToSkColor(color, opacity),
                IsAntialias = true
            };
            canvas.DrawText(display, inner.Left - scrollX, baseline, SKTextAlign.Left, font, paint);
        }

        if (node.IsFocused && caretVisible)
        {
            var cx = inner.Left + caretOffset - scrollX;
            var caretTop = inner.Top + (inner.Height - fontSize * 1.15f) / 2f;
            var caretBot = caretTop + fontSize * 1.15f;
            using var caretPaint = new SKPaint
            {
                Color = ToSkColor(new UiColor(137, 180, 250), opacity),
                StrokeWidth = 2f,
                IsAntialias = true
            };
            canvas.DrawLine(cx, caretTop, cx, caretBot, caretPaint);
        }

        canvas.RestoreToCount(saveCount);
    }

    private void DrawTextBlock(
        SKCanvas canvas,
        string text,
        SKRect rect,
        UiStyle style,
        float opacity,
        UiColor defaultColor,
        bool centerVertically)
    {
        if (string.IsNullOrEmpty(text))
            return;

        var fontSize = style.FontSize ?? 16f;
        var weight = style.FontWeight ?? FontWeight.Normal;
        using var font = _textMeasurer.CreateFont(fontSize, weight, style.FontFamily, text);
        using var paint = new SKPaint
        {
            Color = ToSkColor(style.Color ?? defaultColor, opacity),
            IsAntialias = true
        };

        var lines = SkiaTextMeasurer.WrapLines(text, font, MathF.Max(1f, rect.Width));
        var lineHeight = SkiaTextMeasurer.GetLineHeight(font, fontSize);
        var metrics = font.Metrics;
        var totalTextH = lines.Count * lineHeight;

        float startY = centerVertically
            ? rect.Top + (rect.Height - totalTextH) / 2f
            : rect.Top;

        var baselineOffset = -metrics.Ascent + (lineHeight - (metrics.Descent - metrics.Ascent)) / 2f;
        var align = style.TextAlign ?? TextAlign.Left;

        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var lineW = font.MeasureText(line);
            float x = align switch
            {
                TextAlign.Center => rect.Left + (rect.Width - lineW) / 2f,
                TextAlign.Right => rect.Right - lineW,
                _ => rect.Left
            };
            float y = startY + i * lineHeight + baselineOffset;
            canvas.DrawText(line, x, y, SKTextAlign.Left, font, paint);
        }
    }

    private void RenderErrorOverlay(SKCanvas canvas, Size viewport, string errorMessage)
    {
        const float margin = 16f;
        const float padding = 14f;
        var bannerW = MathF.Max(200f, viewport.Width - margin * 2f);

        using var titleFont = _textMeasurer.CreateFont(15f, FontWeight.Bold, null);
        using var bodyFont = _textMeasurer.CreateFont(13f, FontWeight.Normal, null);

        var bodyLines = SkiaTextMeasurer.WrapLines(errorMessage, bodyFont, bannerW - padding * 2f);
        var lineH = SkiaTextMeasurer.GetLineHeight(bodyFont, 13f);
        var bannerH = padding * 2f + 22f + bodyLines.Count * lineH;

        var rect = new SKRect(margin, margin, margin + bannerW, margin + bannerH);

        using var bgPaint = new SKPaint
        {
            Color = new SKColor(69, 10, 10, 240),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        using var borderPaint = new SKPaint
        {
            Color = new SKColor(248, 113, 113, 255),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2f,
            IsAntialias = true
        };
        using var titlePaint = new SKPaint { Color = new SKColor(254, 202, 202, 255), IsAntialias = true };
        using var bodyPaint = new SKPaint { Color = new SKColor(255, 255, 255, 240), IsAntialias = true };

        canvas.DrawRoundRect(rect, 10f, 10f, bgPaint);
        canvas.DrawRoundRect(rect, 10f, 10f, borderPaint);

        canvas.DrawText("JsonSharp Hot-Reload Error (fix & save to recover)", rect.Left + padding, rect.Top + padding + 14f, SKTextAlign.Left, titleFont, titlePaint);

        float y = rect.Top + padding + 36f;
        foreach (var line in bodyLines)
        {
            canvas.DrawText(line, rect.Left + padding, y, SKTextAlign.Left, bodyFont, bodyPaint);
            y += lineH;
        }
    }

    private static SKColor ToSkColor(UiColor c, float opacity)
    {
        var a = (byte)MathF.Round(c.A * opacity);
        return new SKColor(c.R, c.G, c.B, a);
    }
}
