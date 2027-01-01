using System.Collections.Concurrent;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;
using SkiaSharp;

namespace JsonSharp.Skia;

public sealed class SkiaRenderer : IDisposable
{
    private readonly SkiaTextMeasurer _textMeasurer;
    private readonly ConcurrentDictionary<string, SKImage?> _imageCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SKPath?> _svgCache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ICustomSkiaWidget> _customWidgets = new(StringComparer.OrdinalIgnoreCase);

    public string? BaseDirectory { get; set; }
    public System.Reflection.Assembly? ResourceAssembly { get; set; } = System.Reflection.Assembly.GetEntryAssembly();

    public SkiaRenderer(SkiaTextMeasurer textMeasurer)
    {
        _textMeasurer = textMeasurer;
    }

    public void RegisterWidget(string typeName, ICustomSkiaWidget widget)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeName);
        ArgumentNullException.ThrowIfNull(widget);
        _customWidgets[typeName] = widget;
    }

    public void RegisterWidget(string typeName, Action<CustomWidgetRenderContext> draw) =>
        RegisterWidget(typeName, new DelegateSkiaWidget(draw));

    public bool HasCustomWidget(string typeName) => _customWidgets.ContainsKey(typeName);

    public void Render(
        SKCanvas canvas,
        UiNode? root,
        Size viewport,
        string? errorOverlay,
        bool caretVisible = true,
        IReadOnlyList<ToastMessage>? toasts = null,
        ActiveContextMenu? contextMenu = null,
        ActiveDragState? activeDrag = null,
        ActiveTooltipState? tooltip = null)
    {
        canvas.Clear(new SKColor(24, 24, 37, 255));

        if (root is not null)
        {
            var deferredModals = new List<UiNode>();
            var deferredDropdowns = new List<UiNode>();
            var deferredErrors = new List<UiNode>();
            RenderNode(canvas, root, parentOpacity: 1f, caretVisible, deferredModals, deferredDropdowns, deferredErrors);

            foreach (var errNode in deferredErrors)
                RenderValidationErrorBadge(canvas, errNode, viewport);

            foreach (var modal in deferredModals)
                RenderModal(canvas, modal, caretVisible, deferredDropdowns);

            foreach (var dd in deferredDropdowns)
                RenderDropdownPopup(canvas, dd, viewport);
        }

        if (contextMenu is not null)
            RenderContextMenu(canvas, viewport, contextMenu);

        if (activeDrag is not null)
            RenderDragGhost(canvas, activeDrag);

        if (tooltip is not null)
            RenderTooltip(canvas, viewport, tooltip);

        if (toasts is { Count: > 0 })
        {
            RenderToasts(canvas, viewport, toasts);
        }

        if (!string.IsNullOrWhiteSpace(errorOverlay))
        {
            RenderErrorOverlay(canvas, viewport, errorOverlay);
        }
    }

    private void RenderModal(SKCanvas canvas, UiNode modal, bool caretVisible, List<UiNode> deferredDropdowns)
    {
        var style = modal.ResolveRenderStyle();
        var backdrop = style.Background ?? new UiColor(0, 0, 0, 155);
        var rect = new SKRect(modal.Bounds.X, modal.Bounds.Y, modal.Bounds.Right, modal.Bounds.Bottom);

        using var bgPaint = new SKPaint
        {
            Color = ToSkColor(backdrop, style.Opacity ?? 1f),
            Style = SKPaintStyle.Fill
        };
        canvas.DrawRect(rect, bgPaint);

        var nestedModals = new List<UiNode>();
        var modalErrors = new List<UiNode>();
        foreach (var child in modal.Children)
            RenderNode(canvas, child, parentOpacity: style.Opacity ?? 1f, caretVisible, nestedModals, deferredDropdowns, modalErrors);

        foreach (var errNode in modalErrors)
            RenderValidationErrorBadge(canvas, errNode, new Size(modal.Bounds.Width, modal.Bounds.Height));

        foreach (var nested in nestedModals)
            RenderModal(canvas, nested, caretVisible, deferredDropdowns);
    }

    private void RenderNode(
        SKCanvas canvas,
        UiNode node,
        float parentOpacity,
        bool caretVisible,
        List<UiNode> deferredModals,
        List<UiNode> deferredDropdowns,
        List<UiNode> deferredErrors)
    {
        if (node.IsModal)
        {
            deferredModals.Add(node);
            return;
        }

        var style = node.ResolveRenderStyle();
        var disabledFactor = node.IsDisabled || node.IsBusy ? 0.58f : 1f;
        var opacity = Math.Clamp(parentOpacity * (style.Opacity ?? 1f) * disabledFactor, 0f, 1f);
        if (opacity <= 0.001f)
            return;

        var type = node.Type.ToLowerInvariant();
        var bounds = node.Bounds;
        var rect = new SKRect(bounds.X, bounds.Y, bounds.Right, bounds.Bottom);
        var radius = style.BorderRadius ?? (type is "button" or "textinput" or "textarea" or "passwordinput" or "numberinput" ? 8f : 0f);

        var scale = style.Scale ?? 1f;
        var rotate = style.Rotate ?? 0f;
        var tx = style.TranslateX ?? 0f;
        var ty = style.TranslateY ?? 0f;
        var hasTransform = MathF.Abs(scale - 1f) > 0.0005f || MathF.Abs(rotate) > 0.01f || MathF.Abs(tx) > 0.01f || MathF.Abs(ty) > 0.01f;
        int transformSave = hasTransform ? canvas.Save() : 0;
        if (hasTransform)
        {
            canvas.Translate(rect.MidX + tx, rect.MidY + ty);
            if (MathF.Abs(rotate) > 0.01f)
                canvas.RotateDegrees(rotate);
            if (MathF.Abs(scale - 1f) > 0.0005f)
                canvas.Scale(scale, scale);
            canvas.Translate(-rect.MidX, -rect.MidY);
        }

        try
        {
            RenderNodeCore(canvas, node, type, rect, style, radius, opacity, caretVisible, deferredModals, deferredDropdowns, deferredErrors);
        }
        finally
        {
            if (hasTransform)
                canvas.RestoreToCount(transformSave);
        }
    }

    private void RenderNodeCore(
        SKCanvas canvas,
        UiNode node,
        string type,
        SKRect rect,
        UiStyle style,
        float radius,
        float opacity,
        bool caretVisible,
        List<UiNode> deferredModals,
        List<UiNode> deferredDropdowns,
        List<UiNode> deferredErrors)
    {
        if (_customWidgets.TryGetValue(node.Type, out var customWidget))
        {
            customWidget.Render(new CustomWidgetRenderContext(canvas, node, rect, style, opacity, _textMeasurer));
            return;
        }

        if (type == "svg")
        {
            DrawSvg(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "toggle")
        {
            DrawToggle(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "checkbox")
        {
            DrawCheckbox(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "radiogroup")
        {
            DrawRadioGroup(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "progressbar")
        {
            DrawProgressBar(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "spinner")
        {
            DrawSpinner(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "tabs")
        {
            DrawTabs(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "divider")
        {
            DrawDivider(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "slider")
        {
            DrawSlider(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "image")
        {
            DrawImage(canvas, node, rect, radius, opacity);
            return;
        }

        if (type == "select")
        {
            DrawSelectBox(canvas, node, rect, style, radius, opacity);
            if (!node.IsValid)
                deferredErrors.Add(node);
            if (node.IsDropdownOpen)
                deferredDropdowns.Add(node);
            return;
        }

        // Drop shadow (GPU Gaussian blur)
        if (style.Shadow.HasValue && style.Shadow.Value.Color.A > 0)
        {
            var sh = style.Shadow.Value;
            var sigma = MathF.Max(0.5f, sh.Blur / 2f);
            using var filter = SKImageFilter.CreateDropShadowOnly(sh.OffsetX, sh.OffsetY, sigma, sigma, ToSkColor(sh.Color, opacity));
            using var shadowPaint = new SKPaint
            {
                Color = ToSkColor(sh.Color, opacity),
                Style = SKPaintStyle.Fill,
                IsAntialias = true,
                ImageFilter = filter
            };
            if (radius > 0f)
                canvas.DrawRoundRect(rect, radius, radius, shadowPaint);
            else
                canvas.DrawRect(rect, shadowPaint);
        }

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
        else if (bg is null && type is "textinput" or "textarea" or "passwordinput" or "numberinput")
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
        if (type is "textinput" or "textarea" or "passwordinput" or "numberinput")
        {
            if (!node.IsValid)
            {
                borderColor = new UiColor(243, 139, 168);
                borderWidth = 2f;
            }
            else if (borderColor is null)
            {
                borderColor = node.IsFocused
                    ? new UiColor(137, 180, 250)
                    : node.IsHovered
                        ? new UiColor(88, 91, 112)
                        : new UiColor(69, 71, 90);
                borderWidth = node.IsFocused ? 2f : 1f;
            }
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

        if (type == "markdown")
        {
            DrawMarkdown(canvas, node, rect, style, opacity);
            return;
        }

        if (type == "linechart")
        {
            SkiaChartRenderer.DrawLineChart(canvas, node, rect, style, opacity, _textMeasurer);
            return;
        }

        if (type == "barchart")
        {
            SkiaChartRenderer.DrawBarChart(canvas, node, rect, style, opacity, _textMeasurer);
            return;
        }

        if (type == "piechart")
        {
            SkiaChartRenderer.DrawPieChart(canvas, node, rect, style, opacity, _textMeasurer);
            return;
        }

        if (type == "gauge")
        {
            SkiaChartRenderer.DrawGauge(canvas, node, rect, style, opacity, _textMeasurer);
            return;
        }

        if (type is "textinput" or "passwordinput" or "numberinput")
        {
            DrawTextInput(canvas, node, rect, style, opacity, caretVisible);
            if (!node.IsValid)
                deferredErrors.Add(node);
            return;
        }

        if (type == "textarea")
        {
            DrawTextArea(canvas, node, rect, style, opacity, caretVisible);
            if (!node.IsValid)
                deferredErrors.Add(node);
            return;
        }

        if (type == "button" && node.Children.Count == 0)
        {
            var label = node.Label ?? node.Text ?? string.Empty;
            if (node.IsBusy && !label.EndsWith("...", StringComparison.Ordinal))
                label += " ...";
            var padding = style.Padding ?? new Thickness(10f, 18f);
            var inner = new SKRect(
                rect.Left + padding.Left,
                rect.Top + padding.Top,
                rect.Right - padding.Right,
                rect.Bottom - padding.Bottom);
            var buttonStyle = style with { TextAlign = style.TextAlign ?? TextAlign.Center };
            DrawTextBlock(canvas, label, inner, buttonStyle, opacity, defaultColor: UiColor.White, centerVertically: true);
            if (node.IsFocused)
                DrawFocusRing(canvas, rect, radius, opacity);
            return;
        }

        if (type is "scrollview" or "virtuallist")
        {
            RenderScrollView(canvas, node, rect, radius, opacity, caretVisible, deferredModals, deferredDropdowns, deferredErrors);
            return;
        }

        if (type == "table")
        {
            DrawTable(canvas, node, rect, style, radius, opacity);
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
                RenderNode(canvas, child, opacity, caretVisible, deferredModals, deferredDropdowns, deferredErrors);

            canvas.RestoreToCount(saveCount);
        }

        if (node.IsDropHovered)
        {
            using var dropBorder = new SKPaint
            {
                Color = new SKColor(137, 180, 250, 235),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2f,
                IsAntialias = true
            };
            var r = MathF.Max(4f, radius);
            canvas.DrawRoundRect(rect, r, r, dropBorder);

            using var barPaint = new SKPaint
            {
                Color = new SKColor(137, 180, 250, 255),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            canvas.DrawRoundRect(new SKRect(rect.Left + 4f, rect.Top - 2f, rect.Right - 4f, rect.Top + 2f), 2f, 2f, barPaint);
        }
    }

    private void RenderScrollView(
        SKCanvas canvas,
        UiNode node,
        SKRect rect,
        float radius,
        float opacity,
        bool caretVisible,
        List<UiNode> deferredModals,
        List<UiNode> deferredDropdowns,
        List<UiNode> deferredErrors)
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
            if (child.IsModal)
            {
                deferredModals.Add(child);
                continue;
            }
            // Cull children completely outside the scroll viewport
            var childTop = child.Bounds.Y - node.ScrollOffsetY;
            var childBottom = child.Bounds.Bottom - node.ScrollOffsetY;
            if (childBottom < rect.Top - 20f || childTop > rect.Bottom + 20f)
                continue;

            RenderNode(canvas, child, opacity, caretVisible, deferredModals, deferredDropdowns, deferredErrors);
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

    private void DrawTable(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float radius, float opacity)
    {
        var cols = node.TableColumns;
        if (cols.Count == 0 || rect.Width <= 2f || rect.Height <= 2f)
            return;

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

        var pad = style.Padding ?? Thickness.Zero;
        var innerLeft = rect.Left + pad.Left;
        var innerTop = rect.Top + pad.Top;
        var innerW = MathF.Max(1f, rect.Width - pad.Horizontal);
        var innerH = MathF.Max(1f, rect.Height - pad.Vertical);
        var headerH = MathF.Max(24f, node.HeaderHeight);
        var rowH = MathF.Max(20f, node.ItemHeight);
        var scrollbarReserve = node.MaxScrollY > 0.5f ? 10f : 0f;
        var colWidths = JsonSharp.Core.Markup.TableValueAccessor.ComputeColumnWidths(cols, MathF.Max(1f, innerW - scrollbarReserve));

        var textColor = style.Color ?? new UiColor(205, 214, 244);
        var borderColor = style.BorderColor ?? new UiColor(49, 50, 68);
        var isLightBg = style.Background.HasValue && (style.Background.Value.R + style.Background.Value.G + style.Background.Value.B) > 420;
        var headerBg = isLightBg ? new UiColor(230, 233, 239) : new UiColor(24, 24, 37);
        var stripeBg = isLightBg ? new UiColor(244, 246, 250) : new UiColor(255, 255, 255, 7);
        var hoverBg = isLightBg ? new UiColor(220, 224, 236) : new UiColor(137, 180, 250, 26);
        var selectedBg = isLightBg ? new UiColor(30, 102, 245, 32) : new UiColor(137, 180, 250, 48);
        var accentColor = isLightBg ? new UiColor(30, 102, 245) : new UiColor(137, 180, 250);
        var mutedColor = isLightBg ? new UiColor(108, 111, 133) : new UiColor(166, 173, 200);

        // 1. Virtualized Body (only iterates visible rows!)
        var bodyTop = innerTop + headerH;
        var bodyBottom = innerTop + innerH;
        var bodyH = MathF.Max(0f, bodyBottom - bodyTop);

        if (bodyH > 0f)
        {
            int bodySave = canvas.Save();
            canvas.ClipRect(new SKRect(innerLeft, bodyTop, innerLeft + innerW, bodyBottom));

            var items = node.TableItems;
            if (items.Count == 0)
            {
                var emptyRect = new SKRect(innerLeft + 16f, bodyTop + 16f, innerLeft + innerW - 16f, bodyTop + 46f);
                DrawTextBlock(canvas, "No matching rows.", emptyRect, style with { Color = mutedColor, FontSize = 13f }, opacity, mutedColor, centerVertically: true);
            }
            else
            {
                var firstRow = Math.Max(0, (int)MathF.Floor(node.ScrollOffsetY / rowH));
                var lastRow = Math.Min(items.Count - 1, (int)MathF.Ceiling((node.ScrollOffsetY + bodyH) / rowH));

                var cellFontSize = style.FontSize ?? 13.5f;
                using var cellFont = _textMeasurer.CreateFont(cellFontSize, FontWeight.Normal, style.FontFamily);
                using var cellTextPaint = new SKPaint { Color = ToSkColor(textColor, opacity), IsAntialias = true };
                using var linePaint = new SKPaint { Color = ToSkColor(borderColor, opacity * 0.55f), StrokeWidth = 1f };
                var metrics = cellFont.Metrics;
                var cellBaselineOffset = (rowH - (metrics.Ascent + metrics.Descent)) / 2f;

                for (int r = firstRow; r <= lastRow; r++)
                {
                    var rowY = bodyTop + r * rowH - node.ScrollOffsetY;
                    var rowRect = new SKRect(innerLeft, rowY, innerLeft + innerW, rowY + rowH);
                    var item = items[r];

                    bool isSelected = false;
                    if (!string.IsNullOrEmpty(node.SelectedRowKey) && !string.IsNullOrEmpty(node.RowKey))
                    {
                        var rk = JsonSharp.Core.Markup.TableValueAccessor.GetCellText(item, node.RowKey);
                        isSelected = string.Equals(rk, node.SelectedRowKey, StringComparison.OrdinalIgnoreCase);
                    }

                    if (isSelected)
                    {
                        using var selPaint = new SKPaint { Color = ToSkColor(selectedBg, opacity), Style = SKPaintStyle.Fill };
                        canvas.DrawRect(rowRect, selPaint);
                        using var barPaint = new SKPaint { Color = ToSkColor(accentColor, opacity), Style = SKPaintStyle.Fill };
                        canvas.DrawRect(new SKRect(innerLeft, rowY, innerLeft + 3f, rowY + rowH), barPaint);
                    }
                    else if (r == node.HoveredRowIndex)
                    {
                        using var hovPaint = new SKPaint { Color = ToSkColor(hoverBg, opacity), Style = SKPaintStyle.Fill };
                        canvas.DrawRect(rowRect, hovPaint);
                    }
                    else if ((r & 1) == 1)
                    {
                        using var stPaint = new SKPaint { Color = ToSkColor(stripeBg, opacity), Style = SKPaintStyle.Fill };
                        canvas.DrawRect(rowRect, stPaint);
                    }

                    canvas.DrawLine(innerLeft, rowY + rowH - 0.5f, innerLeft + innerW, rowY + rowH - 0.5f, linePaint);

                    float colX = innerLeft;
                    for (int c = 0; c < cols.Count; c++)
                    {
                        var col = cols[c];
                        var cw = colWidths[c];
                        var cellText = JsonSharp.Core.Markup.TableValueAccessor.GetCellText(item, col.Key);
                        if (!string.IsNullOrEmpty(cellText))
                        {
                            const float cellPad = 12f;
                            var availW = MathF.Max(1f, cw - cellPad * 2f);
                            int cellSave = canvas.Save();
                            canvas.ClipRect(new SKRect(colX + cellPad, rowY, colX + cw - cellPad, rowY + rowH));
                            var tw = cellFont.MeasureText(cellText);
                            float tx = col.Align switch
                            {
                                TextAlign.Center => colX + (cw - tw) / 2f,
                                TextAlign.Right => colX + cw - cellPad - tw,
                                _ => colX + cellPad
                            };
                            canvas.DrawText(cellText, tx, rowY + cellBaselineOffset, SKTextAlign.Left, cellFont, cellTextPaint);
                            canvas.RestoreToCount(cellSave);
                        }
                        colX += cw;
                    }
                }
            }

            canvas.RestoreToCount(bodySave);
        }

        // 2. Sticky Header Bar
        var headerRect = new SKRect(innerLeft, innerTop, innerLeft + innerW, innerTop + headerH);
        using (var hBgPaint = new SKPaint { Color = ToSkColor(headerBg, opacity), Style = SKPaintStyle.Fill })
            canvas.DrawRect(headerRect, hBgPaint);
        using (var hLinePaint = new SKPaint { Color = ToSkColor(borderColor, opacity), StrokeWidth = 1f })
            canvas.DrawLine(headerRect.Left, headerRect.Bottom - 0.5f, headerRect.Right, headerRect.Bottom - 0.5f, hLinePaint);

        using (var hdrFont = _textMeasurer.CreateFont(12.5f, FontWeight.SemiBold, style.FontFamily))
        {
            var hm = hdrFont.Metrics;
            var hdrBaseline = innerTop + (headerH - (hm.Ascent + hm.Descent)) / 2f;
            float colX = innerLeft;

            for (int c = 0; c < cols.Count; c++)
            {
                var col = cols[c];
                var cw = colWidths[c];
                var isSorted = !string.IsNullOrEmpty(node.SortBy) && col.Key.Equals(node.SortBy, StringComparison.OrdinalIgnoreCase);

                if (c == node.HoveredHeaderIndex && col.Sortable)
                {
                    using var hhPaint = new SKPaint { Color = ToSkColor(hoverBg, opacity), Style = SKPaintStyle.Fill };
                    canvas.DrawRect(new SKRect(colX, innerTop, colX + cw, innerTop + headerH - 1f), hhPaint);
                }

                var label = col.Header;
                const float cellPad = 12f;
                const float arrowSpace = 14f;
                int hSave = canvas.Save();
                canvas.ClipRect(new SKRect(colX + cellPad, innerTop, colX + cw - cellPad, innerTop + headerH));
                using var hTxtPaint = new SKPaint { Color = ToSkColor(isSorted ? accentColor : mutedColor, opacity), IsAntialias = true };
                var tw = hdrFont.MeasureText(label);
                var totalW = isSorted ? tw + arrowSpace : tw;
                float tx = col.Align switch
                {
                    TextAlign.Center => colX + (cw - totalW) / 2f,
                    TextAlign.Right => colX + cw - cellPad - totalW,
                    _ => colX + cellPad
                };
                canvas.DrawText(label, tx, hdrBaseline, SKTextAlign.Left, hdrFont, hTxtPaint);

                if (isSorted)
                {
                    var desc = string.Equals(node.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
                    var ax = tx + tw + 8f;
                    var ay = innerTop + headerH / 2f;
                    using var arrowPaint = new SKPaint
                    {
                        Color = ToSkColor(accentColor, opacity),
                        Style = SKPaintStyle.Stroke,
                        StrokeWidth = 1.7f,
                        StrokeCap = SKStrokeCap.Round,
                        IsAntialias = true
                    };
                    if (desc)
                    {
                        canvas.DrawLine(ax - 3.5f, ay - 1.5f, ax, ay + 2f, arrowPaint);
                        canvas.DrawLine(ax, ay + 2f, ax + 3.5f, ay - 1.5f, arrowPaint);
                    }
                    else
                    {
                        canvas.DrawLine(ax - 3.5f, ay + 1.5f, ax, ay - 2f, arrowPaint);
                        canvas.DrawLine(ax, ay - 2f, ax + 3.5f, ay + 1.5f, arrowPaint);
                    }
                }
                canvas.RestoreToCount(hSave);

                colX += cw;
            }
        }

        // 3. Body Scrollbar
        if (node.MaxScrollY > 0.5f && node.ScrollContentHeight > 0f && bodyH > 20f)
        {
            const float barW = 6f;
            const float margin = 3f;
            var trackH = MathF.Max(20f, bodyH - margin * 2f);
            var visibleRatio = Math.Clamp(bodyH / node.ScrollContentHeight, 0.08f, 1f);
            var thumbH = MathF.Max(26f, trackH * visibleRatio);
            var scrollFrac = node.ScrollOffsetY / node.MaxScrollY;
            var thumbY = bodyTop + margin + (trackH - thumbH) * scrollFrac;
            var thumbX = innerLeft + innerW - barW - margin;

            using var trackPaint = new SKPaint { Color = new SKColor(255, 255, 255, (byte)(18 * opacity)), Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawRoundRect(new SKRect(thumbX, bodyTop + margin, thumbX + barW, bodyBottom - margin), 3f, 3f, trackPaint);

            using var thumbPaint = new SKPaint { Color = new SKColor(166, 173, 200, (byte)(145 * opacity)), Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawRoundRect(new SKRect(thumbX, thumbY, thumbX + barW, thumbY + thumbH), 3f, 3f, thumbPaint);
        }

        canvas.RestoreToCount(saveCount);

        if (style.BorderColor.HasValue && (style.BorderWidth ?? 0f) > 0f)
        {
            var bw = style.BorderWidth!.Value;
            using var outerBorder = new SKPaint
            {
                Color = ToSkColor(style.BorderColor.Value, opacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = bw,
                IsAntialias = true
            };
            var inset = bw / 2f;
            var strokeRect = new SKRect(rect.Left + inset, rect.Top + inset, rect.Right - inset, rect.Bottom - inset);
            if (radius > 0f)
                canvas.DrawRoundRect(strokeRect, MathF.Max(0, radius - inset), MathF.Max(0, radius - inset), outerBorder);
            else
                canvas.DrawRect(strokeRect, outerBorder);
        }
    }

    private void DrawTextInput(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity, bool caretVisible)
    {
        var padding = style.Padding ?? new Thickness(10f, 14f);
        var rightReserve = node.IsNumberInput ? 54f : (node.IsPasswordInput && node.RevealToggle ? 32f : 0f);
        var inner = new SKRect(
            rect.Left + padding.Left,
            rect.Top + padding.Top,
            MathF.Max(rect.Left + padding.Left + 1f, rect.Right - padding.Right - rightReserve),
            MathF.Max(rect.Top + padding.Top + 1f, rect.Bottom - padding.Bottom));

        var fontSize = style.FontSize ?? 15f;
        var weight = style.FontWeight ?? FontWeight.Normal;
        var rawText = node.Text ?? string.Empty;
        var text = node.IsPasswordInput && !node.IsPasswordVisible ? new string('•', rawText.Length) : rawText;
        var showPlaceholder = text.Length == 0 && !string.IsNullOrEmpty(node.Placeholder);
        var display = showPlaceholder ? node.Placeholder! : text;
        var color = showPlaceholder
            ? new UiColor(108, 112, 134)
            : (style.Color ?? new UiColor(205, 214, 244));

        using var font = _textMeasurer.CreateFont(fontSize, weight, style.FontFamily, display);
        var metrics = font.Metrics;
        var lineHeight = SkiaTextMeasurer.GetLineHeight(font, fontSize);
        var baseline = inner.Top + (inner.Height - lineHeight) / 2f - metrics.Ascent + (lineHeight - (metrics.Descent - metrics.Ascent)) / 2f;

        var caretIndex = Math.Clamp(node.CaretIndex, 0, text.Length);
        var caretOffset = caretIndex > 0 ? font.MeasureText(text[..caretIndex]) : 0f;
        var scrollX = caretOffset > inner.Width - 4f ? caretOffset - (inner.Width - 4f) : 0f;
        node.TextScrollX = scrollX;

        int saveCount = canvas.Save();
        canvas.ClipRect(inner);

        // Selection highlight rectangle
        if (node.IsFocused && node.HasSelection && text.Length > 0)
        {
            var selStart = Math.Clamp(node.SelectionStart, 0, text.Length);
            var selEnd = Math.Clamp(node.SelectionEnd, 0, text.Length);
            var x1 = inner.Left + (selStart > 0 ? font.MeasureText(text[..selStart]) : 0f) - scrollX;
            var x2 = inner.Left + font.MeasureText(text[..selEnd]) - scrollX;
            var selTop = inner.Top + (inner.Height - fontSize * 1.25f) / 2f;
            var selBot = selTop + fontSize * 1.25f;

            using var selPaint = new SKPaint
            {
                Color = new SKColor(137, 180, 250, (byte)(95 * opacity)),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            canvas.DrawRoundRect(new SKRect(x1, selTop, x2, selBot), 3f, 3f, selPaint);
        }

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

        if (node.IsPasswordInput && node.RevealToggle)
        {
            var cx = rect.Right - 18f;
            var cy = rect.MidY;
            using var eyePaint = new SKPaint
            {
                Color = ToSkColor(node.IsPasswordVisible ? new UiColor(137, 180, 250) : new UiColor(166, 173, 200), opacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.6f,
                IsAntialias = true
            };
            using var eyeBuilder = new SKPathBuilder();
            eyeBuilder.MoveTo(cx - 8f, cy);
            eyeBuilder.QuadTo(cx, cy - 6.5f, cx + 8f, cy);
            eyeBuilder.QuadTo(cx, cy + 6.5f, cx - 8f, cy);
            using var eyePath = eyeBuilder.Detach();
            canvas.DrawPath(eyePath, eyePaint);
            using var pupilPaint = new SKPaint { Color = eyePaint.Color, Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawCircle(cx, cy, 2.3f, pupilPaint);
            if (!node.IsPasswordVisible)
                canvas.DrawLine(cx - 7f, cy + 5.5f, cx + 7f, cy - 5.5f, eyePaint);
        }
        else if (node.IsNumberInput)
        {
            var divX = rect.Right - 52f;
            var midX = rect.Right - 26f;
            using var sepPaint = new SKPaint
            {
                Color = ToSkColor(style.BorderColor ?? new UiColor(69, 71, 90), opacity * 0.7f),
                StrokeWidth = 1f
            };
            canvas.DrawLine(divX, rect.Top + 4f, divX, rect.Bottom - 4f, sepPaint);
            canvas.DrawLine(midX, rect.Top + 4f, midX, rect.Bottom - 4f, sepPaint);

            using var symPaint = new SKPaint
            {
                Color = ToSkColor(style.Color ?? new UiColor(205, 214, 244), opacity),
                StrokeWidth = 1.8f,
                StrokeCap = SKStrokeCap.Round,
                IsAntialias = true
            };
            var cy = rect.MidY;
            var minusCx = divX + 13f;
            canvas.DrawLine(minusCx - 4.5f, cy, minusCx + 4.5f, cy, symPaint);

            var plusCx = midX + 13f;
            canvas.DrawLine(plusCx - 4.5f, cy, plusCx + 4.5f, cy, symPaint);
            canvas.DrawLine(plusCx, cy - 4.5f, plusCx, cy + 4.5f, symPaint);
        }
    }

    private void DrawTextArea(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity, bool caretVisible)
    {
        var pad = style.Padding ?? new Thickness(10f, 14f);
        var inner = new SKRect(
            rect.Left + pad.Left,
            rect.Top + pad.Top,
            MathF.Max(rect.Left + pad.Left + 4f, rect.Right - pad.Right),
            MathF.Max(rect.Top + pad.Top + 4f, rect.Bottom - pad.Bottom));

        var fontSize = style.FontSize ?? 15f;
        var weight = style.FontWeight ?? FontWeight.Normal;
        var text = node.Text ?? string.Empty;
        var isPlaceholder = text.Length == 0 && !string.IsNullOrEmpty(node.Placeholder);
        var display = isPlaceholder ? node.Placeholder! : text;
        var color = isPlaceholder ? new UiColor(127, 132, 156) : (style.Color ?? UiColor.White);

        using var font = _textMeasurer.CreateFont(fontSize, weight, style.FontFamily, display);
        var lineH = fontSize * 1.4f;
        var metrics = font.Metrics;
        var baselineOffset = -metrics.Ascent + (lineH - (metrics.Descent - metrics.Ascent)) / 2f;

        var lines = display.Split('\n');
        node.ScrollContentHeight = MathF.Max(lineH, lines.Length * lineH);
        node.ScrollOffsetY = Math.Clamp(node.ScrollOffsetY, 0f, node.MaxScrollY);

        int saveCount = canvas.Save();
        canvas.ClipRect(inner);

        using var textPaint = new SKPaint { Color = ToSkColor(color, opacity), IsAntialias = true };
        using var selPaint = new SKPaint { Color = new SKColor(137, 180, 250, (byte)(95 * opacity)), Style = SKPaintStyle.Fill, IsAntialias = true };

        var selStart = node.SelectionStart;
        var selEnd = node.SelectionEnd;
        var caretIdx = Math.Clamp(node.CaretIndex, 0, text.Length);

        int lineCharStart = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var y = inner.Top + i * lineH - node.ScrollOffsetY;
            var lineCharEnd = lineCharStart + line.Length;

            if (y + lineH >= inner.Top - 2f && y <= inner.Bottom + 2f)
            {
                if (!isPlaceholder && node.IsFocused && node.HasSelection && selEnd > lineCharStart && selStart <= lineCharEnd)
                {
                    var sCol = Math.Clamp(selStart - lineCharStart, 0, line.Length);
                    var eCol = Math.Clamp(selEnd - lineCharStart, 0, line.Length);
                    var x1 = inner.Left + (sCol > 0 ? font.MeasureText(line[..sCol]) : 0f);
                    var x2 = inner.Left + (eCol > 0 ? font.MeasureText(line[..eCol]) : 4f);
                    canvas.DrawRoundRect(new SKRect(x1, y + 1f, MathF.Max(x1 + 4f, x2), y + lineH - 1f), 3f, 3f, selPaint);
                }

                if (line.Length > 0)
                    canvas.DrawText(line, inner.Left, y + baselineOffset, SKTextAlign.Left, font, textPaint);

                if (!isPlaceholder && node.IsFocused && caretVisible && caretIdx >= lineCharStart && caretIdx <= lineCharEnd)
                {
                    var col = caretIdx - lineCharStart;
                    var cx = inner.Left + (col > 0 ? font.MeasureText(line[..col]) : 0f);
                    using var caretPaint = new SKPaint
                    {
                        Color = ToSkColor(new UiColor(137, 180, 250), opacity),
                        StrokeWidth = 2f,
                        IsAntialias = true
                    };
                    canvas.DrawLine(cx, y + 2f, cx, y + lineH - 2f, caretPaint);
                }
            }

            lineCharStart = lineCharEnd + 1;
        }

        if (isPlaceholder && node.IsFocused && caretVisible)
        {
            using var caretPaint = new SKPaint
            {
                Color = ToSkColor(new UiColor(137, 180, 250), opacity),
                StrokeWidth = 2f,
                IsAntialias = true
            };
            canvas.DrawLine(inner.Left, inner.Top + 2f, inner.Left, inner.Top + lineH - 2f, caretPaint);
        }

        canvas.RestoreToCount(saveCount);

        if (node.MaxScrollY > 0.5f && node.ScrollContentHeight > 0f)
        {
            const float barW = 5f;
            var trackH = MathF.Max(16f, rect.Height - 8f);
            var ratio = Math.Clamp(inner.Height / node.ScrollContentHeight, 0.15f, 1f);
            var thumbH = MathF.Max(20f, trackH * ratio);
            var frac = node.ScrollOffsetY / node.MaxScrollY;
            var thumbY = rect.Top + 4f + (trackH - thumbH) * frac;
            using var thumbPaint = new SKPaint { Color = new SKColor(166, 173, 200, (byte)(130 * opacity)), Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawRoundRect(new SKRect(rect.Right - barW - 3f, thumbY, rect.Right - 3f, thumbY + thumbH), 2.5f, 2.5f, thumbPaint);
        }
    }

    private void DrawCheckbox(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        const float boxSize = 18f;
        var boxY = rect.Top + (rect.Height - boxSize) / 2f;
        var boxRect = new SKRect(rect.Left, boxY, rect.Left + boxSize, boxY + boxSize);
        var active = node.IsChecked || node.IsIndeterminate;
        var accent = style.Background ?? new UiColor(137, 180, 250);
        var borderCol = active ? accent : (style.BorderColor ?? new UiColor(88, 91, 112));

        using var fillPaint = new SKPaint
        {
            Color = ToSkColor(active ? accent : new UiColor(24, 24, 37), opacity),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        canvas.DrawRoundRect(boxRect, 4.5f, 4.5f, fillPaint);

        using var strokePaint = new SKPaint
        {
            Color = ToSkColor(borderCol, opacity),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.6f,
            IsAntialias = true
        };
        canvas.DrawRoundRect(boxRect, 4.5f, 4.5f, strokePaint);

        if (node.IsIndeterminate)
        {
            using var markPaint = new SKPaint
            {
                Color = ToSkColor(new UiColor(17, 17, 27), opacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2.2f,
                StrokeCap = SKStrokeCap.Round,
                IsAntialias = true
            };
            canvas.DrawLine(boxRect.Left + 4.5f, boxRect.MidY, boxRect.Right - 4.5f, boxRect.MidY, markPaint);
        }
        else if (node.IsChecked)
        {
            using var markPaint = new SKPaint
            {
                Color = ToSkColor(new UiColor(17, 17, 27), opacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 2.2f,
                StrokeCap = SKStrokeCap.Round,
                StrokeJoin = SKStrokeJoin.Round,
                IsAntialias = true
            };
            using var checkBuilder = new SKPathBuilder();
            checkBuilder.MoveTo(boxRect.Left + 4f, boxRect.MidY + 0.5f);
            checkBuilder.LineTo(boxRect.Left + 7.5f, boxRect.Bottom - 4.5f);
            checkBuilder.LineTo(boxRect.Right - 3.8f, boxRect.Top + 4.5f);
            using var check = checkBuilder.Detach();
            canvas.DrawPath(check, markPaint);
        }

        if (!string.IsNullOrEmpty(node.Label))
        {
            var labelRect = new SKRect(boxRect.Right + 9f, rect.Top, rect.Right, rect.Bottom);
            DrawTextBlock(canvas, node.Label, labelRect, style, opacity, defaultColor: UiColor.White, centerVertically: true);
        }

        if (node.IsFocused)
            DrawFocusRing(canvas, boxRect, 4.5f, opacity);
    }

    private void DrawRadioGroup(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        var isRow = string.Equals(node.Direction, "row", StringComparison.OrdinalIgnoreCase);
        var gap = style.Gap ?? (isRow ? 16f : 8f);
        var fontSize = style.FontSize ?? 15f;
        var weight = style.FontWeight ?? FontWeight.Normal;
        var accent = style.Background ?? new UiColor(137, 180, 250);
        var ringCol = style.BorderColor ?? new UiColor(88, 91, 112);

        float cursorX = rect.Left;
        float cursorY = rect.Top;

        foreach (var opt in node.Options)
        {
            var isSelected = string.Equals(node.Text, opt.Value, StringComparison.OrdinalIgnoreCase);
            var sz = _textMeasurer.MeasureText(opt.Label, fontSize, weight, style.FontFamily, float.PositiveInfinity);
            var itemW = 18f + 8f + sz.Width;
            var itemH = MathF.Max(22f, sz.Height);

            var cx = cursorX + 9f;
            var cy = cursorY + itemH / 2f;

            using var outerPaint = new SKPaint
            {
                Color = ToSkColor(isSelected ? accent : ringCol, opacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.8f,
                IsAntialias = true
            };
            canvas.DrawCircle(cx, cy, 8f, outerPaint);

            if (isSelected)
            {
                using var innerPaint = new SKPaint
                {
                    Color = ToSkColor(accent, opacity),
                    Style = SKPaintStyle.Fill,
                    IsAntialias = true
                };
                canvas.DrawCircle(cx, cy, 4.2f, innerPaint);
            }

            var lblRect = new SKRect(cursorX + 26f, cursorY, cursorX + itemW + 4f, cursorY + itemH);
            DrawTextBlock(canvas, opt.Label, lblRect, style, opacity, defaultColor: UiColor.White, centerVertically: true);

            if (isRow) cursorX += itemW + gap;
            else cursorY += itemH + gap;
        }

        if (node.IsFocused)
            DrawFocusRing(canvas, rect, 6f, opacity);
    }

    private void DrawProgressBar(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        var trackH = node.ShowLabel ? MathF.Min(10f, rect.Height * 0.55f) : MathF.Max(4f, rect.Height);
        var labelReserve = node.ShowLabel ? 44f : 0f;
        var trackW = MathF.Max(12f, rect.Width - labelReserve);
        var trackY = rect.Top + (rect.Height - trackH) / 2f;
        var trackRect = new SKRect(rect.Left, trackY, rect.Left + trackW, trackY + trackH);
        var r = style.BorderRadius ?? (trackH / 2f);

        var trackColor = style.BorderColor ?? new UiColor(49, 50, 68);
        var fillColor = style.Background ?? new UiColor(137, 180, 250);

        using var trackPaint = new SKPaint { Color = ToSkColor(trackColor, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(trackRect, r, r, trackPaint);

        int save = canvas.Save();
        using (var clipRRect = new SKRoundRect(trackRect, r))
            canvas.ClipRoundRect(clipRRect, antialias: true);

        using var fillPaint = new SKPaint { Color = ToSkColor(fillColor, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
        if (node.IsIndeterminate)
        {
            var barW = trackW * 0.35f;
            var x = trackRect.Left - barW + (trackW + barW) * node.AnimationPhase;
            canvas.DrawRoundRect(new SKRect(x, trackRect.Top, x + barW, trackRect.Bottom), r, r, fillPaint);
        }
        else
        {
            var maxVal = MathF.Max(0.0001f, node.Max);
            var ratio = Math.Clamp(node.NumericValue / maxVal, 0f, 1f);
            if (ratio > 0f)
                canvas.DrawRoundRect(new SKRect(trackRect.Left, trackRect.Top, trackRect.Left + trackW * ratio, trackRect.Bottom), r, r, fillPaint);
        }
        canvas.RestoreToCount(save);

        if (node.ShowLabel && !node.IsIndeterminate)
        {
            var pct = (int)MathF.Round(Math.Clamp(node.NumericValue / MathF.Max(0.0001f, node.Max), 0f, 1f) * 100f);
            var lblRect = new SKRect(trackRect.Right + 8f, rect.Top, rect.Right, rect.Bottom);
            DrawTextBlock(canvas, $"{pct}%", lblRect, style with { FontSize = style.FontSize ?? 12f, TextAlign = TextAlign.Right }, opacity, new UiColor(205, 214, 244), centerVertically: true);
        }
    }

    private void DrawSpinner(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        var diameter = MathF.Min(rect.Width, rect.Height);
        var strokeW = node.StrokeWidth ?? MathF.Max(2f, diameter * 0.12f);
        var r = MathF.Max(2f, (diameter - strokeW) / 2f);
        var cx = rect.MidX;
        var cy = rect.MidY;
        var arcRect = new SKRect(cx - r, cy - r, cx + r, cy + r);

        var accent = style.Color ?? style.Background ?? new UiColor(137, 180, 250);

        using var trackPaint = new SKPaint
        {
            Color = ToSkColor(accent, opacity * 0.22f),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = strokeW,
            IsAntialias = true
        };
        canvas.DrawCircle(cx, cy, r, trackPaint);

        using var arcPaint = new SKPaint
        {
            Color = ToSkColor(accent, opacity),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = strokeW,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true
        };
        var startAngle = node.AnimationPhase * 360f - 90f;
        using var arcBuilder = new SKPathBuilder();
        arcBuilder.AddArc(arcRect, startAngle, 265f);
        using var arcPath = arcBuilder.Detach();
        canvas.DrawPath(arcPath, arcPaint);
    }

    private void DrawTabs(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        var isPill = string.Equals(node.Variant, "pill", StringComparison.OrdinalIgnoreCase);
        var gap = style.Gap ?? 4f;
        var fontSize = style.FontSize ?? 14f;
        var weight = style.FontWeight ?? FontWeight.Medium;
        var accent = style.Background ?? new UiColor(137, 180, 250);
        var muted = new UiColor(166, 173, 200);
        var borderCol = style.BorderColor ?? new UiColor(49, 50, 68);

        if (!isPill)
        {
            using var baseLine = new SKPaint { Color = ToSkColor(borderCol, opacity), StrokeWidth = 1f };
            canvas.DrawLine(rect.Left, rect.Bottom - 0.5f, rect.Right, rect.Bottom - 0.5f, baseLine);
        }

        float cursorX = rect.Left;
        foreach (var opt in node.Options)
        {
            var isSelected = string.Equals(node.Text, opt.Value, StringComparison.OrdinalIgnoreCase);
            var sz = _textMeasurer.MeasureText(opt.Label, fontSize, weight, style.FontFamily, float.PositiveInfinity);
            var tabW = sz.Width + 24f;
            var tabRect = new SKRect(cursorX, rect.Top, cursorX + tabW, rect.Bottom);

            if (isPill && isSelected)
            {
                using var pillPaint = new SKPaint { Color = ToSkColor(accent, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
                canvas.DrawRoundRect(tabRect, style.BorderRadius ?? 8f, style.BorderRadius ?? 8f, pillPaint);
            }
            else if (!isPill && isSelected)
            {
                using var barPaint = new SKPaint { Color = ToSkColor(accent, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
                canvas.DrawRoundRect(new SKRect(tabRect.Left + 4f, tabRect.Bottom - 2.5f, tabRect.Right - 4f, tabRect.Bottom), 1.5f, 1.5f, barPaint);
            }

            var txtColor = isSelected
                ? (isPill ? new UiColor(17, 17, 27) : (style.Color ?? UiColor.White))
                : muted;
            DrawTextBlock(canvas, opt.Label, tabRect, style with { FontSize = fontSize, FontWeight = isSelected ? FontWeight.SemiBold : weight, Color = txtColor, TextAlign = TextAlign.Center }, opacity, txtColor, centerVertically: true);
            cursorX += tabW + gap;
        }

        if (node.IsFocused)
            DrawFocusRing(canvas, rect, 6f, opacity);
    }

    private void DrawDivider(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        var lineColor = style.BorderColor ?? style.Color ?? new UiColor(69, 71, 90);
        var strokeW = style.BorderWidth ?? 1f;
        using var paint = new SKPaint { Color = ToSkColor(lineColor, opacity), StrokeWidth = strokeW, IsAntialias = true };

        var isVert = string.Equals(node.Orientation, "vertical", StringComparison.OrdinalIgnoreCase);
        if (isVert)
        {
            canvas.DrawLine(rect.MidX, rect.Top, rect.MidX, rect.Bottom, paint);
            return;
        }

        if (string.IsNullOrEmpty(node.Label))
        {
            canvas.DrawLine(rect.Left, rect.MidY, rect.Right, rect.MidY, paint);
            return;
        }

        var fontSize = style.FontSize ?? 12f;
        var sz = _textMeasurer.MeasureText(node.Label, fontSize, FontWeight.Medium, style.FontFamily, float.PositiveInfinity);
        var pad = 10f;
        var textLeft = rect.MidX - sz.Width / 2f;
        var textRight = rect.MidX + sz.Width / 2f;

        if (textLeft - pad > rect.Left)
            canvas.DrawLine(rect.Left, rect.MidY, textLeft - pad, rect.MidY, paint);
        if (textRight + pad < rect.Right)
            canvas.DrawLine(textRight + pad, rect.MidY, rect.Right, rect.MidY, paint);

        var lblRect = new SKRect(textLeft - 2f, rect.Top, textRight + 2f, rect.Bottom);
        DrawTextBlock(canvas, node.Label, lblRect, style with { FontSize = fontSize, Color = style.Color ?? new UiColor(166, 173, 200), TextAlign = TextAlign.Center }, opacity, new UiColor(166, 173, 200), centerVertically: true);
    }

    private void DrawToggle(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        const float trackW = 46f;
        const float trackH = 24f;
        const float knobR = 9f;

        var t = Math.Clamp(node.ToggleProgress, 0f, 1f);
        var trackY = rect.Top + (rect.Height - trackH) / 2f;
        var trackRect = new SKRect(rect.Left, trackY, rect.Left + trackW, trackY + trackH);

        var onColor = style.Background ?? new UiColor(137, 180, 250);
        var offColor = style.BorderColor ?? new UiColor(69, 71, 90);
        var trackColor = new UiColor(
            (byte)(offColor.R + (onColor.R - offColor.R) * t),
            (byte)(offColor.G + (onColor.G - offColor.G) * t),
            (byte)(offColor.B + (onColor.B - offColor.B) * t),
            255);

        using var trackPaint = new SKPaint
        {
            Color = ToSkColor(trackColor, opacity),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        canvas.DrawRoundRect(trackRect, trackH / 2f, trackH / 2f, trackPaint);

        var knobCx = trackRect.Left + 3f + knobR + (trackW - 6f - knobR * 2f) * t;
        var knobCy = trackRect.MidY;
        using var knobPaint = new SKPaint
        {
            Color = ToSkColor(UiColor.White, opacity),
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };
        canvas.DrawCircle(knobCx, knobCy, knobR, knobPaint);

        if (!string.IsNullOrEmpty(node.Label))
        {
            var labelRect = new SKRect(trackRect.Right + 10f, rect.Top, rect.Right, rect.Bottom);
            DrawTextBlock(canvas, node.Label, labelRect, style, opacity, defaultColor: UiColor.White, centerVertically: true);
        }

        if (node.IsFocused)
            DrawFocusRing(canvas, trackRect, trackH / 2f, opacity);
    }

    private void DrawSlider(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        const float thumbR = 9f;
        const float trackH = 6f;

        var left = rect.Left + thumbR;
        var right = MathF.Max(left + 1f, rect.Right - thumbR);
        var midY = rect.MidY;
        var range = MathF.Max(0.0001f, node.Max - node.Min);
        var ratio = Math.Clamp((node.NumericValue - node.Min) / range, 0f, 1f);
        var thumbX = left + (right - left) * ratio;

        var trackBg = style.BorderColor ?? new UiColor(49, 50, 68);
        var accent = style.Background ?? new UiColor(137, 180, 250);

        using var trackPaint = new SKPaint { Color = ToSkColor(trackBg, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(new SKRect(left, midY - trackH / 2f, right, midY + trackH / 2f), trackH / 2f, trackH / 2f, trackPaint);

        using var fillPaint = new SKPaint { Color = ToSkColor(accent, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(new SKRect(left, midY - trackH / 2f, thumbX, midY + trackH / 2f), trackH / 2f, trackH / 2f, fillPaint);

        using var shadowFilter = SKImageFilter.CreateDropShadowOnly(0, 2, 3, 3, new SKColor(0, 0, 0, (byte)(110 * opacity)));
        using var shadowPaint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true, ImageFilter = shadowFilter };
        canvas.DrawCircle(thumbX, midY, node.IsPressed ? thumbR + 1.5f : thumbR, shadowPaint);

        using var thumbPaint = new SKPaint { Color = ToSkColor(UiColor.White, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawCircle(thumbX, midY, node.IsPressed ? thumbR + 1.5f : thumbR, thumbPaint);

        if (node.IsFocused)
            DrawFocusRing(canvas, new SKRect(thumbX - thumbR - 2f, midY - thumbR - 2f, thumbX + thumbR + 2f, midY + thumbR + 2f), thumbR + 2f, opacity);
    }

    private static void DrawFocusRing(SKCanvas canvas, SKRect rect, float radius, float opacity)
    {
        var ring = new SKRect(rect.Left - 2f, rect.Top - 2f, rect.Right + 2f, rect.Bottom + 2f);
        using var ringPaint = new SKPaint
        {
            Color = new SKColor(137, 180, 250, (byte)(220 * opacity)),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2f,
            IsAntialias = true
        };
        canvas.DrawRoundRect(ring, radius + 2f, radius + 2f, ringPaint);
    }

    private void DrawMarkdown(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        var blocks = MarkdownParser.Parse(node.Text);
        if (blocks.Count == 0)
            return;

        var pad = style.Padding ?? Thickness.Zero;
        var innerLeft = rect.Left + pad.Left;
        var innerRight = MathF.Max(innerLeft + 10f, rect.Right - pad.Right);
        var innerW = innerRight - innerLeft;
        var baseSize = style.FontSize ?? 14f;
        var baseColor = style.Color ?? new UiColor(205, 214, 244);
        var isLight = (baseColor.R + baseColor.G + baseColor.B) < 360;
        var accentColor = isLight ? new UiColor(30, 102, 245) : new UiColor(137, 180, 250);
        var headingColor = isLight ? new UiColor(136, 57, 239) : new UiColor(203, 166, 247);
        var codeBg = isLight ? new UiColor(230, 233, 239) : new UiColor(17, 17, 27);
        var codeBorder = isLight ? new UiColor(204, 208, 218) : new UiColor(49, 50, 68);
        var codeText = isLight ? new UiColor(210, 15, 57) : new UiColor(166, 227, 161);
        var mutedColor = isLight ? new UiColor(108, 111, 133) : new UiColor(166, 173, 200);

        float curY = rect.Top + pad.Top;

        for (int bi = 0; bi < blocks.Count; bi++)
        {
            var b = blocks[bi];
            if (bi > 0) curY += 8f;

            switch (b.Kind)
            {
                case MarkdownBlockKind.HorizontalRule:
                {
                    using var hrPaint = new SKPaint { Color = ToSkColor(codeBorder, opacity), StrokeWidth = 1f };
                    canvas.DrawLine(innerLeft, curY + 5f, innerRight, curY + 5f, hrPaint);
                    curY += 10f;
                    break;
                }

                case MarkdownBlockKind.Heading:
                {
                    var fs = b.Level switch { 1 => baseSize * 1.55f, 2 => baseSize * 1.3f, _ => baseSize * 1.12f };
                    var h = DrawMarkdownSpans(canvas, b.Spans, innerLeft, curY, innerW, fs, FontWeight.Bold, headingColor, accentColor, codeBg, codeText, style.FontFamily, opacity);
                    curY += h;
                    if (b.Level <= 2)
                    {
                        using var linePaint = new SKPaint { Color = ToSkColor(codeBorder, opacity * 0.7f), StrokeWidth = 1f };
                        canvas.DrawLine(innerLeft, curY + 3f, innerRight, curY + 3f, linePaint);
                        curY += 6f;
                    }
                    else curY += 2f;
                    break;
                }

                case MarkdownBlockKind.CodeBlock:
                {
                    var code = b.Spans.Count > 0 ? b.Spans[0].Text : string.Empty;
                    var lines = code.Split('\n');
                    var fs = baseSize * 0.88f;
                    using var codeFont = _textMeasurer.CreateFont(fs, FontWeight.Normal, "monospace");
                    var lineH = SkiaTextMeasurer.GetLineHeight(codeFont, fs);
                    var blockH = Math.Max(1, lines.Length) * lineH + 20f;
                    var boxRect = new SKRect(innerLeft, curY, innerRight, curY + blockH);

                    using var bgP = new SKPaint { Color = ToSkColor(codeBg, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
                    using var brP = new SKPaint { Color = ToSkColor(codeBorder, opacity), Style = SKPaintStyle.Stroke, StrokeWidth = 1f, IsAntialias = true };
                    canvas.DrawRoundRect(boxRect, 8f, 8f, bgP);
                    canvas.DrawRoundRect(boxRect, 8f, 8f, brP);

                    if (!string.IsNullOrWhiteSpace(b.Meta))
                    {
                        using var langFont = _textMeasurer.CreateFont(10f, FontWeight.SemiBold, null);
                        using var langPaint = new SKPaint { Color = ToSkColor(mutedColor, opacity * 0.85f), IsAntialias = true };
                        var lw = langFont.MeasureText(b.Meta);
                        canvas.DrawText(b.Meta, boxRect.Right - lw - 10f, boxRect.Top + 14f, SKTextAlign.Left, langFont, langPaint);
                    }

                    using var txtPaint = new SKPaint { Color = ToSkColor(codeText, opacity), IsAntialias = true };
                    var baseline = -codeFont.Metrics.Ascent;
                    int save = canvas.Save();
                    canvas.ClipRect(new SKRect(boxRect.Left + 10f, boxRect.Top + 4f, boxRect.Right - 10f, boxRect.Bottom - 4f));
                    for (int li = 0; li < lines.Length; li++)
                    {
                        canvas.DrawText(lines[li], boxRect.Left + 12f, boxRect.Top + 10f + li * lineH + baseline, SKTextAlign.Left, codeFont, txtPaint);
                    }
                    canvas.RestoreToCount(save);
                    curY += blockH;
                    break;
                }

                case MarkdownBlockKind.BlockQuote:
                {
                    var qH = DrawMarkdownSpans(canvas, b.Spans, innerLeft + 16f, curY + 4f, MathF.Max(40f, innerW - 20f), baseSize, FontWeight.Normal, mutedColor, accentColor, codeBg, codeText, style.FontFamily, opacity);
                    using var barPaint = new SKPaint { Color = ToSkColor(accentColor, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
                    canvas.DrawRoundRect(new SKRect(innerLeft + 2f, curY + 2f, innerLeft + 5.5f, curY + qH + 6f), 2f, 2f, barPaint);
                    curY += qH + 8f;
                    break;
                }

                case MarkdownBlockKind.BulletItem:
                case MarkdownBlockKind.NumberedItem:
                {
                    if (b.Kind == MarkdownBlockKind.BulletItem)
                    {
                        using var dotPaint = new SKPaint { Color = ToSkColor(accentColor, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
                        canvas.DrawCircle(innerLeft + 8f, curY + baseSize * 0.62f, 2.8f, dotPaint);
                    }
                    else
                    {
                        using var numFont = _textMeasurer.CreateFont(baseSize * 0.92f, FontWeight.SemiBold, style.FontFamily);
                        using var numPaint = new SKPaint { Color = ToSkColor(accentColor, opacity), IsAntialias = true };
                        canvas.DrawText((b.Meta ?? "1") + ".", innerLeft + 2f, curY - numFont.Metrics.Ascent, SKTextAlign.Left, numFont, numPaint);
                    }
                    var itemH = DrawMarkdownSpans(canvas, b.Spans, innerLeft + 20f, curY, MathF.Max(40f, innerW - 20f), baseSize, FontWeight.Normal, baseColor, accentColor, codeBg, codeText, style.FontFamily, opacity);
                    curY += itemH + 2f;
                    break;
                }

                default:
                {
                    var pH = DrawMarkdownSpans(canvas, b.Spans, innerLeft, curY, innerW, baseSize, FontWeight.Normal, baseColor, accentColor, codeBg, codeText, style.FontFamily, opacity);
                    curY += pH;
                    break;
                }
            }
        }
    }

    private float DrawMarkdownSpans(
        SKCanvas canvas,
        IReadOnlyList<MarkdownSpan> spans,
        float x,
        float y,
        float maxWidth,
        float fontSize,
        FontWeight defaultWeight,
        UiColor baseColor,
        UiColor accentColor,
        UiColor codeBg,
        UiColor codeText,
        string? fontFamily,
        float opacity)
    {
        if (spans.Count == 0)
            return 0f;

        using var baseFont = _textMeasurer.CreateFont(fontSize, defaultWeight, fontFamily);
        var lineH = SkiaTextMeasurer.GetLineHeight(baseFont, fontSize);
        var baseline = -baseFont.Metrics.Ascent + (lineH - (baseFont.Metrics.Descent - baseFont.Metrics.Ascent)) / 2f;

        float cursorX = x;
        float cursorY = y;

        foreach (var span in spans)
        {
            var weight = span.Bold ? FontWeight.Bold : defaultWeight;
            var fam = span.Code ? "monospace" : fontFamily;
            var fs = span.Code ? fontSize * 0.9f : fontSize;
            using var font = _textMeasurer.CreateFont(fs, weight, fam, span.Text);
            if (span.Italic) font.SkewX = -0.22f;

            var color = span.Code ? codeText : (span.LinkUrl is not null ? accentColor : baseColor);
            using var paint = new SKPaint { Color = ToSkColor(color, opacity), IsAntialias = true };

            if (span.Code)
            {
                var w = font.MeasureText(span.Text) + 10f;
                if (cursorX > x && cursorX + w > x + maxWidth)
                {
                    cursorX = x;
                    cursorY += lineH;
                }
                var pill = new SKRect(cursorX, cursorY + 1f, cursorX + w, cursorY + lineH - 2f);
                using var pillBg = new SKPaint { Color = ToSkColor(codeBg, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
                canvas.DrawRoundRect(pill, 4f, 4f, pillBg);
                canvas.DrawText(span.Text, cursorX + 5f, cursorY + baseline, SKTextAlign.Left, font, paint);
                cursorX += w + 2f;
                continue;
            }

            // Word-wrap regular/bold/italic/link spans cleanly
            var words = span.Text.Split(' ');
            for (int wi = 0; wi < words.Length; wi++)
            {
                var token = wi < words.Length - 1 ? words[wi] + " " : words[wi];
                if (token.Length == 0) continue;
                var tw = font.MeasureText(token);
                if (cursorX > x && cursorX + tw > x + maxWidth)
                {
                    cursorX = x;
                    cursorY += lineH;
                }
                canvas.DrawText(token, cursorX, cursorY + baseline, SKTextAlign.Left, font, paint);
                if (span.LinkUrl is not null)
                {
                    using var ul = new SKPaint { Color = ToSkColor(accentColor, opacity * 0.7f), StrokeWidth = 1f };
                    canvas.DrawLine(cursorX, cursorY + baseline + 2f, cursorX + tw, cursorY + baseline + 2f, ul);
                }
                cursorX += tw;
            }
        }

        return (cursorY - y) + lineH;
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

    private void DrawSelectBox(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float radius, float opacity)
    {
        var bg = style.Background ?? new UiColor(30, 30, 46);
        var borderCol = !node.IsValid
            ? new UiColor(243, 139, 168)
            : (style.BorderColor ?? (node.IsFocused || node.IsDropdownOpen ? new UiColor(137, 180, 250) : new UiColor(69, 71, 90)));
        var bw = !node.IsValid ? 2f : (style.BorderWidth ?? (node.IsFocused || node.IsDropdownOpen ? 2f : 1f));
        var r = radius > 0f ? radius : 8f;

        using var fill = new SKPaint { Color = ToSkColor(bg, opacity), Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(rect, r, r, fill);

        using var border = new SKPaint { Color = ToSkColor(borderCol, opacity), Style = SKPaintStyle.Stroke, StrokeWidth = bw, IsAntialias = true };
        canvas.DrawRoundRect(rect, r, r, border);

        var pad = style.Padding ?? new Thickness(10f, 14f);
        var currentVal = node.Text ?? string.Empty;
        string display = currentVal;
        foreach (var opt in node.Options)
        {
            if (opt.Value.Equals(currentVal, StringComparison.OrdinalIgnoreCase))
            {
                display = opt.Label;
                break;
            }
        }
        if (string.IsNullOrEmpty(display))
            display = node.Placeholder ?? "Select...";

        var textRect = new SKRect(rect.Left + pad.Left, rect.Top + pad.Top, rect.Right - 28f, rect.Bottom - pad.Bottom);
        DrawTextBlock(canvas, display, textRect, style, opacity, defaultColor: UiColor.White, centerVertically: true);

        // Draw crisp chevron indicator
        var chevX = rect.Right - 16f;
        var chevY = rect.MidY;
        using var chevPaint = new SKPaint
        {
            Color = ToSkColor(style.Color ?? new UiColor(166, 173, 200), opacity),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.8f,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
            IsAntialias = true
        };
        if (node.IsDropdownOpen)
        {
            canvas.DrawLine(chevX - 4f, chevY + 2f, chevX, chevY - 2f, chevPaint);
            canvas.DrawLine(chevX, chevY - 2f, chevX + 4f, chevY + 2f, chevPaint);
        }
        else
        {
            canvas.DrawLine(chevX - 4f, chevY - 2f, chevX, chevY + 2f, chevPaint);
            canvas.DrawLine(chevX, chevY + 2f, chevX + 4f, chevY - 2f, chevPaint);
        }
    }

    private void RenderValidationErrorBadge(SKCanvas canvas, UiNode node, Size viewport)
    {
        var msg = node.EffectiveError;
        if (string.IsNullOrWhiteSpace(msg))
            return;

        var label = "! " + msg;
        using var font = _textMeasurer.CreateFont(11f, FontWeight.Medium, null, label);
        var textW = font.MeasureText(label);
        const float padX = 8f;
        const float badgeH = 20f;
        var badgeW = MathF.Min(textW + padX * 2f, MathF.Max(140f, viewport.Width - 16f));
        var x = Math.Clamp(node.Bounds.Right - badgeW - 10f, 8f, MathF.Max(8f, viewport.Width - badgeW - 8f));
        var y = Math.Clamp(node.Bounds.Bottom - 9f, 8f, MathF.Max(8f, viewport.Height - badgeH - 8f));

        var rect = new SKRect(x, y, x + badgeW, y + badgeH);
        using var shadow = SKImageFilter.CreateDropShadowOnly(0, 2, 4, 4, new SKColor(0, 0, 0, 120));
        using var shPaint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true, ImageFilter = shadow };
        canvas.DrawRoundRect(rect, 6f, 6f, shPaint);

        using var bgPaint = new SKPaint { Color = new SKColor(48, 22, 32, 250), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var borderPaint = new SKPaint { Color = new SKColor(243, 139, 168, 240), Style = SKPaintStyle.Stroke, StrokeWidth = 1f, IsAntialias = true };
        canvas.DrawRoundRect(rect, 6f, 6f, bgPaint);
        canvas.DrawRoundRect(rect, 6f, 6f, borderPaint);

        var metrics = font.Metrics;
        var baseline = rect.MidY - (metrics.Ascent + metrics.Descent) / 2f;
        using var txtPaint = new SKPaint { Color = new SKColor(250, 194, 210, 255), IsAntialias = true };
        canvas.DrawText(label, rect.Left + padX, baseline, SKTextAlign.Left, font, txtPaint);
    }

    private void RenderToasts(SKCanvas canvas, Size viewport, IReadOnlyList<ToastMessage> toasts)
    {
        const float margin = 18f;
        const float gap = 10f;
        const float padX = 14f;
        const float padY = 11f;
        var maxToastW = MathF.Min(340f, MathF.Max(200f, viewport.Width - margin * 2f));
        float cursorBottom = viewport.Height - margin;

        using var font = _textMeasurer.CreateFont(13f, FontWeight.Medium, null);
        var lineH = SkiaTextMeasurer.GetLineHeight(font, 13f);
        var metrics = font.Metrics;

        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            var t = toasts[i];
            var op = t.Opacity;
            if (op <= 0.01f)
                continue;

            var accent = t.Severity switch
            {
                ToastSeverity.Success => new UiColor(166, 227, 161),
                ToastSeverity.Warning => new UiColor(249, 226, 175),
                ToastSeverity.Error => new UiColor(243, 139, 168),
                _ => new UiColor(137, 180, 250)
            };
            var icon = t.Severity switch
            {
                ToastSeverity.Success => "✓",
                ToastSeverity.Warning => "!",
                ToastSeverity.Error => "×",
                _ => "i"
            };

            var lines = SkiaTextMeasurer.WrapLines(t.Message, font, maxToastW - padX * 2f - 28f);
            var h = padY * 2f + MathF.Max(1, lines.Count) * lineH;
            var slideOffset = (1f - Math.Clamp(t.EnterProgress, 0f, 1f)) * 18f;
            var top = cursorBottom - h + slideOffset;
            var left = viewport.Width - margin - maxToastW;
            var rect = new SKRect(left, top, left + maxToastW, top + h);

            using var shadow = SKImageFilter.CreateDropShadowOnly(0, 6, 10, 10, new SKColor(0, 0, 0, (byte)(140 * op)));
            using var shadowPaint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true, ImageFilter = shadow };
            canvas.DrawRoundRect(rect, 10f, 10f, shadowPaint);

            using var bgPaint = new SKPaint { Color = ToSkColor(new UiColor(30, 30, 46, 248), op), Style = SKPaintStyle.Fill, IsAntialias = true };
            using var borderPaint = new SKPaint { Color = ToSkColor(accent, op * 0.55f), Style = SKPaintStyle.Stroke, StrokeWidth = 1.2f, IsAntialias = true };
            canvas.DrawRoundRect(rect, 10f, 10f, bgPaint);
            canvas.DrawRoundRect(rect, 10f, 10f, borderPaint);

            // Severity left pill bar
            var barRect = new SKRect(rect.Left + 4f, rect.Top + 6f, rect.Left + 8f, rect.Bottom - 6f);
            using var barPaint = new SKPaint { Color = ToSkColor(accent, op), Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawRoundRect(barRect, 2f, 2f, barPaint);

            // Circular icon badge
            var cx = rect.Left + 24f;
            var cy = rect.MidY;
            using var badgeBg = new SKPaint { Color = ToSkColor(accent, op * 0.2f), Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawCircle(cx, cy, 9.5f, badgeBg);
            using var iconFont = _textMeasurer.CreateFont(11.5f, FontWeight.Bold, null, icon);
            using var iconPaint = new SKPaint { Color = ToSkColor(accent, op), IsAntialias = true };
            var iconW = iconFont.MeasureText(icon);
            var iconBase = cy - (iconFont.Metrics.Ascent + iconFont.Metrics.Descent) / 2f;
            canvas.DrawText(icon, cx - iconW / 2f, iconBase, SKTextAlign.Left, iconFont, iconPaint);

            // Toast message lines
            using var textPaint = new SKPaint { Color = ToSkColor(new UiColor(205, 214, 244), op), IsAntialias = true };
            var totalH = lines.Count * lineH;
            var startY = rect.Top + (rect.Height - totalH) / 2f - metrics.Ascent + (lineH - (metrics.Descent - metrics.Ascent)) / 2f;
            for (int li = 0; li < lines.Count; li++)
            {
                canvas.DrawText(lines[li], rect.Left + 42f, startY + li * lineH, SKTextAlign.Left, font, textPaint);
            }

            cursorBottom -= (h + gap);
        }
    }

    private void RenderContextMenu(SKCanvas canvas, Size viewport, ActiveContextMenu menu)
    {
        if (menu.Items.Count == 0)
            return;

        const float padY = 6f;
        const float itemH = 32f;
        const float sepH = 9f;
        const float minW = 175f;

        using var font = _textMeasurer.CreateFont(13f, FontWeight.Medium, null);
        float maxTextW = 0f;
        float totalH = padY * 2f;
        foreach (var item in menu.Items)
        {
            totalH += item.Separator ? sepH : itemH;
            if (!item.Separator)
                maxTextW = MathF.Max(maxTextW, font.MeasureText(item.Label));
        }

        var w = MathF.Max(minW, maxTextW + 36f);
        var x = Math.Clamp(menu.AnchorX, 8f, MathF.Max(8f, viewport.Width - w - 8f));
        var y = Math.Clamp(menu.AnchorY, 8f, MathF.Max(8f, viewport.Height - totalH - 8f));
        menu.PopupBounds = new Rect(x, y, w, totalH);
        var rect = new SKRect(x, y, x + w, y + totalH);

        using var shadow = SKImageFilter.CreateDropShadowOnly(0, 8, 12, 12, new SKColor(0, 0, 0, 155));
        using var shPaint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true, ImageFilter = shadow };
        canvas.DrawRoundRect(rect, 10f, 10f, shPaint);

        using var bgPaint = new SKPaint { Color = new SKColor(30, 30, 46, 252), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var borderPaint = new SKPaint { Color = new SKColor(69, 71, 90, 255), Style = SKPaintStyle.Stroke, StrokeWidth = 1f, IsAntialias = true };
        canvas.DrawRoundRect(rect, 10f, 10f, bgPaint);
        canvas.DrawRoundRect(rect, 10f, 10f, borderPaint);

        float curY = y + padY;
        var metrics = font.Metrics;
        for (int i = 0; i < menu.Items.Count; i++)
        {
            var item = menu.Items[i];
            if (item.Separator)
            {
                using var sepPaint = new SKPaint { Color = new SKColor(69, 71, 90, 160), StrokeWidth = 1f };
                canvas.DrawLine(x + 10f, curY + sepH / 2f, x + w - 10f, curY + sepH / 2f, sepPaint);
                curY += sepH;
                continue;
            }

            var rowRect = new SKRect(x + 5f, curY, x + w - 5f, curY + itemH);
            if (i == menu.HoveredIndex)
            {
                var hiColor = item.Danger ? new SKColor(243, 139, 168, 42) : new SKColor(137, 180, 250, 42);
                using var hiPaint = new SKPaint { Color = hiColor, Style = SKPaintStyle.Fill, IsAntialias = true };
                canvas.DrawRoundRect(rowRect, 6f, 6f, hiPaint);
            }

            var txtColor = item.Danger ? new SKColor(243, 139, 168, 255) : new SKColor(205, 214, 244, 255);
            using var txtPaint = new SKPaint { Color = txtColor, IsAntialias = true };
            var baseline = rowRect.MidY - (metrics.Ascent + metrics.Descent) / 2f;
            canvas.DrawText(item.Label, rowRect.Left + 11f, baseline, SKTextAlign.Left, font, txtPaint);
            curY += itemH;
        }
    }

    private void RenderDragGhost(SKCanvas canvas, ActiveDragState drag)
    {
        var label = string.IsNullOrWhiteSpace(drag.PreviewLabel) ? "Moving item..." : drag.PreviewLabel;
        using var font = _textMeasurer.CreateFont(13f, FontWeight.SemiBold, null, label);
        var tw = MathF.Min(260f, font.MeasureText(label));
        const float padX = 14f;
        const float h = 34f;
        var w = tw + padX * 2f;
        var rect = new SKRect(drag.CursorX + 12f, drag.CursorY + 12f, drag.CursorX + 12f + w, drag.CursorY + 12f + h);

        using var shadow = SKImageFilter.CreateDropShadowOnly(0, 8, 12, 12, new SKColor(0, 0, 0, 150));
        using var shPaint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true, ImageFilter = shadow };
        canvas.DrawRoundRect(rect, 9f, 9f, shPaint);

        using var bgPaint = new SKPaint { Color = new SKColor(30, 30, 46, 232), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var borderPaint = new SKPaint { Color = new SKColor(137, 180, 250, 235), Style = SKPaintStyle.Stroke, StrokeWidth = 1.6f, IsAntialias = true };
        canvas.DrawRoundRect(rect, 9f, 9f, bgPaint);
        canvas.DrawRoundRect(rect, 9f, 9f, borderPaint);

        int save = canvas.Save();
        canvas.ClipRect(new SKRect(rect.Left + padX, rect.Top, rect.Right - padX, rect.Bottom));
        var metrics = font.Metrics;
        var baseline = rect.MidY - (metrics.Ascent + metrics.Descent) / 2f;
        using var txtPaint = new SKPaint { Color = new SKColor(205, 214, 244, 245), IsAntialias = true };
        canvas.DrawText(label, rect.Left + padX, baseline, SKTextAlign.Left, font, txtPaint);
        canvas.RestoreToCount(save);
    }

    private void RenderTooltip(SKCanvas canvas, Size viewport, ActiveTooltipState tooltip)
    {
        if (string.IsNullOrWhiteSpace(tooltip.Text))
            return;

        using var font = _textMeasurer.CreateFont(12f, FontWeight.Medium, null, tooltip.Text);
        const float padX = 10f;
        var tw = font.MeasureText(tooltip.Text);
        var w = MathF.Min(tw + padX * 2f, MathF.Max(140f, viewport.Width - 16f));
        var h = 26f;
        var x = Math.Clamp(tooltip.AnchorX + 10f, 8f, MathF.Max(8f, viewport.Width - w - 8f));
        var y = tooltip.AnchorY + 18f;
        if (y + h > viewport.Height - 8f)
            y = MathF.Max(8f, tooltip.AnchorY - h - 10f);

        var rect = new SKRect(x, y, x + w, y + h);
        using var shadow = SKImageFilter.CreateDropShadowOnly(0, 4, 8, 8, new SKColor(0, 0, 0, 140));
        using var shPaint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true, ImageFilter = shadow };
        canvas.DrawRoundRect(rect, 7f, 7f, shPaint);

        using var bgPaint = new SKPaint { Color = new SKColor(17, 17, 27, 248), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var borderPaint = new SKPaint { Color = new SKColor(88, 91, 112, 220), Style = SKPaintStyle.Stroke, StrokeWidth = 1f, IsAntialias = true };
        canvas.DrawRoundRect(rect, 7f, 7f, bgPaint);
        canvas.DrawRoundRect(rect, 7f, 7f, borderPaint);

        var metrics = font.Metrics;
        var baseline = rect.MidY - (metrics.Ascent + metrics.Descent) / 2f;
        using var txtPaint = new SKPaint { Color = new SKColor(205, 214, 244, 255), IsAntialias = true };
        canvas.DrawText(tooltip.Text, rect.Left + padX, baseline, SKTextAlign.Left, font, txtPaint);
    }

    private void RenderDropdownPopup(SKCanvas canvas, UiNode node, Size viewport)
    {
        if (node.Options.Count == 0)
            return;

        const float itemH = 34f;
        const float padY = 4f;
        var style = node.ResolveRenderStyle();
        var popupW = MathF.Max(node.Bounds.Width, 140f);
        var popupH = node.Options.Count * itemH + padY * 2f;
        var popupX = node.Bounds.X;
        var popupY = node.Bounds.Bottom + 4f;

        if (popupY + popupH > viewport.Height - 8f)
            popupY = MathF.Max(8f, node.Bounds.Y - popupH - 4f);

        node.DropdownPopupBounds = new Rect(popupX, popupY, popupW, popupH);
        var popupRect = new SKRect(popupX, popupY, popupX + popupW, popupY + popupH);

        using var shadowFilter = SKImageFilter.CreateDropShadowOnly(0, 6, 8, 8, new SKColor(0, 0, 0, 140));
        using var shadowPaint = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true, ImageFilter = shadowFilter };
        canvas.DrawRoundRect(popupRect, 10f, 10f, shadowPaint);

        var bg = style.Background ?? new UiColor(30, 30, 46);
        var borderCol = style.BorderColor ?? new UiColor(69, 71, 90);
        using var bgPaint = new SKPaint { Color = ToSkColor(bg, 1f), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var borderPaint = new SKPaint { Color = ToSkColor(borderCol, 1f), Style = SKPaintStyle.Stroke, StrokeWidth = 1f, IsAntialias = true };
        canvas.DrawRoundRect(popupRect, 10f, 10f, bgPaint);
        canvas.DrawRoundRect(popupRect, 10f, 10f, borderPaint);

        for (int i = 0; i < node.Options.Count; i++)
        {
            var opt = node.Options[i];
            var rowRect = new SKRect(popupX + 4f, popupY + padY + i * itemH, popupX + popupW - 4f, popupY + padY + (i + 1) * itemH);
            var isSelected = opt.Value.Equals(node.Text, StringComparison.OrdinalIgnoreCase);

            if (i == node.HoveredOptionIndex || isSelected)
            {
                var hi = isSelected ? new SKColor(137, 180, 250, 55) : new SKColor(255, 255, 255, 22);
                using var hiPaint = new SKPaint { Color = hi, Style = SKPaintStyle.Fill, IsAntialias = true };
                canvas.DrawRoundRect(rowRect, 6f, 6f, hiPaint);
            }

            var textRect = new SKRect(rowRect.Left + 10f, rowRect.Top, rowRect.Right - 10f, rowRect.Bottom);
            var itemStyle = style with { FontWeight = isSelected ? FontWeight.SemiBold : FontWeight.Normal };
            DrawTextBlock(canvas, opt.Label, textRect, itemStyle, 1f, defaultColor: UiColor.White, centerVertically: true);
        }
    }

    private void DrawSvg(SKCanvas canvas, UiNode node, SKRect rect, UiStyle style, float opacity)
    {
        if (string.IsNullOrWhiteSpace(node.SvgPath) || rect.Width <= 0.5f || rect.Height <= 0.5f)
            return;

        var path = _svgCache.GetOrAdd(node.SvgPath!, static d =>
        {
            try { return SKPath.ParseSvgPathData(d); }
            catch { return null; }
        });
        if (path is null)
            return;

        var vb = ParseViewBox(node.ViewBox, path.TightBounds);
        if (vb.Width <= 0.001f || vb.Height <= 0.001f)
            return;

        var scale = MathF.Min(rect.Width / vb.Width, rect.Height / vb.Height);
        var drawW = vb.Width * scale;
        var drawH = vb.Height * scale;
        var offsetX = rect.Left + (rect.Width - drawW) / 2f;
        var offsetY = rect.Top + (rect.Height - drawH) / 2f;

        var col = style.Color ?? UiColor.White;
        var useFill = node.FillSvg ?? !node.StrokeWidth.HasValue;

        int save = canvas.Save();
        canvas.Translate(offsetX, offsetY);
        canvas.Scale(scale, scale);
        canvas.Translate(-vb.Left, -vb.Top);

        if (useFill)
        {
            using var fillPaint = new SKPaint
            {
                Color = ToSkColor(col, opacity),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            canvas.DrawPath(path, fillPaint);
        }

        if (node.StrokeWidth.HasValue && node.StrokeWidth.Value > 0f)
        {
            using var strokePaint = new SKPaint
            {
                Color = ToSkColor(col, opacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = node.StrokeWidth.Value,
                StrokeCap = SKStrokeCap.Round,
                StrokeJoin = SKStrokeJoin.Round,
                IsAntialias = true
            };
            canvas.DrawPath(path, strokePaint);
        }

        canvas.RestoreToCount(save);
    }

    private static SKRect ParseViewBox(string? viewBox, SKRect fallback)
    {
        if (!string.IsNullOrWhiteSpace(viewBox))
        {
            var parts = viewBox.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 4 &&
                float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) &&
                float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y) &&
                float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var w) &&
                float.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var h) &&
                w > 0f && h > 0f)
            {
                return new SKRect(x, y, x + w, y + h);
            }
        }
        return fallback.Width > 0.001f && fallback.Height > 0.001f ? fallback : new SKRect(0, 0, 24, 24);
    }

    private void DrawImage(SKCanvas canvas, UiNode node, SKRect rect, float radius, float opacity)
    {
        var img = LoadImage(node.Src);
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

        if (img is null)
        {
            using var phPaint = new SKPaint { Color = new SKColor(49, 50, 68, (byte)(200 * opacity)), Style = SKPaintStyle.Fill };
            canvas.DrawRect(rect, phPaint);
            canvas.RestoreToCount(saveCount);
            return;
        }

        var fit = (node.Fit ?? "contain").ToLowerInvariant();
        SKRect dest = rect;
        if (fit != "fill" && img.Width > 0 && img.Height > 0 && rect.Width > 0 && rect.Height > 0)
        {
            var scaleX = rect.Width / img.Width;
            var scaleY = rect.Height / img.Height;
            var scale = fit == "cover" ? MathF.Max(scaleX, scaleY) : MathF.Min(scaleX, scaleY);
            var w = img.Width * scale;
            var h = img.Height * scale;
            dest = new SKRect(
                rect.Left + (rect.Width - w) / 2f,
                rect.Top + (rect.Height - h) / 2f,
                rect.Left + (rect.Width + w) / 2f,
                rect.Top + (rect.Height + h) / 2f);
        }

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(255, 255, 255, (byte)(255 * opacity))
        };
        canvas.DrawImage(img, dest, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);
        canvas.RestoreToCount(saveCount);
    }

    private SKImage? LoadImage(string? src)
    {
        if (string.IsNullOrWhiteSpace(src))
            return null;

        string? resolved = null;
        if (Path.IsPathRooted(src) && File.Exists(src))
        {
            resolved = src;
        }
        else
        {
            string[] bases = [BaseDirectory ?? string.Empty, AppContext.BaseDirectory, Directory.GetCurrentDirectory()];
            foreach (var b in bases)
            {
                if (string.IsNullOrEmpty(b)) continue;
                var candidate = Path.Combine(b, src);
                if (File.Exists(candidate))
                {
                    resolved = Path.GetFullPath(candidate);
                    break;
                }
            }
        }

        if (resolved is not null)
        {
            return _imageCache.GetOrAdd(resolved, static path =>
            {
                try
                {
                    using var data = SKData.Create(path);
                    return data is not null ? SKImage.FromEncodedData(data) : null;
                }
                catch
                {
                    return null;
                }
            });
        }

        // Fallback: load embedded resource from executable (zero external Views/ folder in Release / NativeAOT!)
        var cacheKey = "res://" + src;
        return _imageCache.GetOrAdd(cacheKey, _ =>
        {
            try
            {
                using var stream = JsonSharp.Core.EmbeddedResources.OpenStream(ResourceAssembly, src);
                if (stream is null) return null;
                using var data = SKData.Create(stream);
                return data is not null ? SKImage.FromEncodedData(data) : null;
            }
            catch
            {
                return null;
            }
        });
    }

    public void Dispose()
    {
        foreach (var img in _imageCache.Values)
            img?.Dispose();
        _imageCache.Clear();
        foreach (var path in _svgCache.Values)
            path?.Dispose();
        _svgCache.Clear();
    }

    private static SKColor ToSkColor(UiColor c, float opacity)
    {
        var a = (byte)MathF.Round(c.A * opacity);
        return new SKColor(c.R, c.G, c.B, a);
    }
}
