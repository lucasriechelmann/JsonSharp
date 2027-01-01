using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Layout;

public sealed class LayoutEngine
{
    private readonly ITextMeasurer _textMeasurer;

    public LayoutEngine(ITextMeasurer? textMeasurer = null)
    {
        _textMeasurer = textMeasurer ?? FallbackTextMeasurer.Instance;
    }

    public void ComputeLayout(UiNode root, Size viewportSize)
    {
        PropagateViewportWidth(root, viewportSize.Width);
        Measure(root, viewportSize);
        Arrange(root, new Rect(0, 0, viewportSize.Width, viewportSize.Height));
        ArrangeModals(root, viewportSize);
    }

    private static void PropagateViewportWidth(UiNode node, float width)
    {
        node.ViewportWidth = width;
        foreach (var child in node.Children)
            PropagateViewportWidth(child, width);
    }

    private void ArrangeModals(UiNode node, Size viewportSize)
    {
        if (node.IsModal)
        {
            node.Bounds = new Rect(0, 0, viewportSize.Width, viewportSize.Height);
            var style = node.ResolveRenderStyle();
            var pad = style.Padding ?? new Thickness(24f);
            var inner = new Rect(
                pad.Left,
                pad.Top,
                MathF.Max(0, viewportSize.Width - pad.Horizontal),
                MathF.Max(0, viewportSize.Height - pad.Vertical));

            foreach (var child in node.Children)
            {
                var desired = Measure(child, new Size(inner.Width, inner.Height));
                var childStyle = child.ResolveRenderStyle();
                var w = ResolveChildDimension(childStyle.Width, inner.Width, desired.Width, stretch: false);
                var h = ResolveChildDimension(childStyle.Height, inner.Height, desired.Height, stretch: false);
                var cx = inner.X + (inner.Width - w) / 2f;
                var cy = inner.Y + (inner.Height - h) / 2f;
                Arrange(child, new Rect(cx, cy, w, h));
            }
            return;
        }

        foreach (var child in node.Children)
            ArrangeModals(child, viewportSize);
    }

    public Size Measure(UiNode node, Size availableSize)
    {
        var style = node.ResolveRenderStyle();
        var margin = style.Margin ?? Thickness.Zero;
        var padding = ResolvePadding(node, style);

        var availW = MathF.Max(0, availableSize.Width - margin.Horizontal);
        var availH = MathF.Max(0, availableSize.Height - margin.Vertical);

        var explicitW = ResolveExplicitLength(style.Width, availW);
        var explicitH = ResolveExplicitLength(style.Height, availH);

        var maxInnerW = MathF.Max(0, (explicitW ?? availW) - padding.Horizontal);
        var maxInnerH = MathF.Max(0, (explicitH ?? availH) - padding.Vertical);

        if (style.MaxWidth.HasValue)
            maxInnerW = MathF.Min(maxInnerW, MathF.Max(0, style.MaxWidth.Value - padding.Horizontal));
        if (style.MaxHeight.HasValue)
            maxInnerH = MathF.Min(maxInnerH, MathF.Max(0, style.MaxHeight.Value - padding.Vertical));

        Size contentSize;
        var type = node.Type.ToLowerInvariant();
        switch (type)
        {
            case "text":
                contentSize = MeasureTextContent(node.Text ?? string.Empty, style, maxInnerW);
                break;

            case "markdown":
                contentSize = MeasureMarkdownContent(node.Text ?? string.Empty, style, maxInnerW);
                break;

            case "textinput":
            case "passwordinput":
            case "numberinput":
                var sample = !string.IsNullOrEmpty(node.Text)
                    ? node.Text
                    : !string.IsNullOrEmpty(node.Placeholder) ? node.Placeholder : "Ag";
                var measuredInput = MeasureTextContent(sample, style, float.PositiveInfinity);
                var extraW = type == "numberinput" ? 56f : (type == "passwordinput" && node.RevealToggle ? 32f : 0f);
                contentSize = new Size(MathF.Max(140f, measuredInput.Width + extraW), measuredInput.Height);
                break;

            case "textarea":
                var taFontSize = style.FontSize ?? 15f;
                var taLineH = taFontSize * 1.4f;
                var taRows = Math.Max(1, node.Rows);
                var taWidth = float.IsFinite(maxInnerW) ? maxInnerW : 280f;
                var taText = node.Text ?? string.Empty;
                var measuredTa = MeasureTextContent(string.IsNullOrEmpty(taText) ? "Ag" : taText, style, node.WrapText ? MathF.Max(40f, taWidth) : float.PositiveInfinity);
                node.ScrollContentHeight = MathF.Max(taLineH, measuredTa.Height);
                contentSize = new Size(MathF.Max(180f, MathF.Min(taWidth, 360f)), taRows * taLineH);
                break;

            case "checkbox":
                const float cbSize = 18f;
                if (!string.IsNullOrEmpty(node.Label))
                {
                    var cbLbl = MeasureTextContent(node.Label, style, float.PositiveInfinity);
                    contentSize = new Size(cbSize + 9f + cbLbl.Width, MathF.Max(cbSize, cbLbl.Height));
                }
                else
                {
                    contentSize = new Size(cbSize, cbSize);
                }
                break;

            case "radiogroup":
                var rgIsRow = string.Equals(node.Direction, "row", StringComparison.OrdinalIgnoreCase);
                var rgGap = style.Gap ?? (rgIsRow ? 16f : 8f);
                float rgW = 0f, rgH = 0f;
                for (int i = 0; i < node.Options.Count; i++)
                {
                    var optLbl = MeasureTextContent(node.Options[i].Label, style, float.PositiveInfinity);
                    var itemW = 18f + 8f + optLbl.Width;
                    var itemH = MathF.Max(22f, optLbl.Height);
                    if (rgIsRow)
                    {
                        rgW += (i > 0 ? rgGap : 0f) + itemW;
                        rgH = MathF.Max(rgH, itemH);
                    }
                    else
                    {
                        rgW = MathF.Max(rgW, itemW);
                        rgH += (i > 0 ? rgGap : 0f) + itemH;
                    }
                }
                contentSize = new Size(MathF.Max(80f, rgW), MathF.Max(22f, rgH));
                break;

            case "progressbar":
                var pbH = node.ShowLabel ? 20f : 10f;
                contentSize = new Size(float.IsFinite(maxInnerW) ? MathF.Min(maxInnerW, 240f) : 200f, pbH);
                break;

            case "spinner":
                var spSize = MathF.Max(12f, node.ControlSize);
                contentSize = new Size(explicitW ?? spSize, explicitH ?? spSize);
                break;

            case "tabs":
                var tabGap = style.Gap ?? 4f;
                float tabsW = 0f, tabsH = 36f;
                for (int i = 0; i < node.Options.Count; i++)
                {
                    var tLbl = MeasureTextContent(node.Options[i].Label, style, float.PositiveInfinity);
                    tabsW += (i > 0 ? tabGap : 0f) + tLbl.Width + 24f;
                    tabsH = MathF.Max(tabsH, tLbl.Height + 14f);
                }
                contentSize = new Size(MathF.Max(120f, tabsW), tabsH);
                break;

            case "divider":
                var isVertDiv = string.Equals(node.Orientation, "vertical", StringComparison.OrdinalIgnoreCase);
                if (isVertDiv)
                {
                    contentSize = new Size(1f, float.IsFinite(maxInnerH) ? MathF.Min(maxInnerH, 24f) : 24f);
                }
                else if (!string.IsNullOrEmpty(node.Label))
                {
                    var divLbl = MeasureTextContent(node.Label, style with { FontSize = style.FontSize ?? 12f }, float.PositiveInfinity);
                    contentSize = new Size(float.IsFinite(maxInnerW) ? maxInnerW : MathF.Max(120f, divLbl.Width + 48f), MathF.Max(16f, divLbl.Height));
                }
                else
                {
                    contentSize = new Size(float.IsFinite(maxInnerW) ? maxInnerW : 160f, 1f);
                }
                break;

            case "toggle":
                var trackW = 46f;
                var trackH = 24f;
                if (!string.IsNullOrEmpty(node.Label))
                {
                    var lblSize = MeasureTextContent(node.Label, style, float.PositiveInfinity);
                    contentSize = new Size(trackW + 10f + lblSize.Width, MathF.Max(trackH, lblSize.Height));
                }
                else
                {
                    contentSize = new Size(trackW, trackH);
                }
                break;

            case "slider":
                contentSize = new Size(160f, 24f);
                break;

            case "select":
                var selLabel = GetSelectedDisplayLabel(node);
                var measuredSel = MeasureTextContent(selLabel, style, float.PositiveInfinity);
                contentSize = new Size(MathF.Max(140f, measuredSel.Width + 28f), MathF.Max(20f, measuredSel.Height));
                break;

            case "grid":
                contentSize = MeasureGrid(node, new Size(maxInnerW, maxInnerH), style.Gap ?? 0f);
                break;

            case "wrap":
                contentSize = MeasureWrap(node, new Size(maxInnerW, maxInnerH), style.Gap ?? 0f);
                break;

            case "image":
                contentSize = new Size(explicitW ?? 64f, explicitH ?? 64f);
                break;

            case "svg":
                contentSize = new Size(explicitW ?? 20f, explicitH ?? 20f);
                break;

            case "linechart":
            case "barchart":
                contentSize = new Size(explicitW ?? 280f, explicitH ?? 160f);
                break;

            case "piechart":
                contentSize = new Size(explicitW ?? 240f, explicitH ?? 160f);
                break;

            case "gauge":
                contentSize = new Size(explicitW ?? 140f, explicitH ?? 115f);
                break;

            case "modal":
                // Modals render as full-viewport overlays in ArrangeModals and take zero flow space.
                node.DesiredSize = Size.Zero;
                return Size.Zero;

            case "scrollview":
                var scrollContent = MeasureStack(node, isRow: false, new Size(maxInnerW, float.PositiveInfinity), style.Gap ?? 0f);
                node.ScrollContentHeight = scrollContent.Height;
                contentSize = new Size(
                    scrollContent.Width,
                    float.IsFinite(maxInnerH) ? MathF.Min(scrollContent.Height, maxInnerH) : scrollContent.Height);
                break;

            case "virtuallist":
                var vlGap = style.Gap ?? 0f;
                var vlRowH = MathF.Max(8f, node.ItemHeight);
                var vlCount = node.VirtualTotalCount > 0 ? node.VirtualTotalCount : node.Children.Count;
                node.ScrollContentHeight = vlCount == 0 ? 0f : vlCount * vlRowH + Math.Max(0, vlCount - 1) * vlGap;
                foreach (var child in node.Children)
                    Measure(child, new Size(maxInnerW, vlRowH));
                contentSize = new Size(
                    float.IsFinite(maxInnerW) ? maxInnerW : 320f,
                    float.IsFinite(maxInnerH) ? MathF.Min(node.ScrollContentHeight, maxInnerH) : MathF.Min(node.ScrollContentHeight, 480f));
                break;

            case "table":
                var tblRowH = MathF.Max(16f, node.ItemHeight);
                var tblHeaderH = MathF.Max(20f, node.HeaderHeight);
                node.ScrollContentHeight = node.TableItems.Count * tblRowH;
                var tblTotalH = tblHeaderH + node.ScrollContentHeight;
                contentSize = new Size(
                    float.IsFinite(maxInnerW) ? maxInnerW : 480f,
                    float.IsFinite(maxInnerH) ? MathF.Min(tblTotalH, maxInnerH) : MathF.Min(tblTotalH, 480f));
                break;

            case "button":
                if (node.Children.Count > 0)
                {
                    contentSize = MeasureStack(node, isRow: true, new Size(maxInnerW, maxInnerH), style.Gap ?? 6f);
                }
                else
                {
                    var label = node.Label ?? node.Text ?? string.Empty;
                    contentSize = MeasureTextContent(label, style, maxInnerW);
                }
                break;

            case "column":
                contentSize = MeasureStack(node, isRow: false, new Size(maxInnerW, maxInnerH), style.Gap ?? 0f);
                break;

            case "row":
                contentSize = MeasureStack(node, isRow: true, new Size(maxInnerW, maxInnerH), style.Gap ?? 0f);
                break;

            case "spacer":
                contentSize = Size.Zero;
                break;

            default: // Box / Card / custom container
                contentSize = MeasureBox(node, new Size(maxInnerW, maxInnerH));
                break;
        }

        var boxW = explicitW ?? (contentSize.Width + padding.Horizontal);
        var boxH = explicitH ?? (contentSize.Height + padding.Vertical);

        if (style.MinWidth.HasValue) boxW = MathF.Max(boxW, style.MinWidth.Value);
        if (style.MinHeight.HasValue) boxH = MathF.Max(boxH, style.MinHeight.Value);
        if (style.MaxWidth.HasValue) boxW = MathF.Min(boxW, style.MaxWidth.Value);
        if (style.MaxHeight.HasValue) boxH = MathF.Min(boxH, style.MaxHeight.Value);

        node.DesiredSize = new Size(
            MathF.Max(0, boxW) + margin.Horizontal,
            MathF.Max(0, boxH) + margin.Vertical);
        return node.DesiredSize;
    }

    public void Arrange(UiNode node, Rect slot)
    {
        var style = node.ResolveRenderStyle();
        var margin = style.Margin ?? Thickness.Zero;
        var padding = ResolvePadding(node, style);

        var x = slot.X + margin.Left;
        var y = slot.Y + margin.Top;
        var w = MathF.Max(0, slot.Width - margin.Horizontal);
        var h = MathF.Max(0, slot.Height - margin.Vertical);

        if (style.MaxWidth.HasValue) w = MathF.Min(w, style.MaxWidth.Value);
        if (style.MaxHeight.HasValue) h = MathF.Min(h, style.MaxHeight.Value);

        node.Bounds = new Rect(x, y, w, h);

        if (node.IsTable)
        {
            node.ScrollOffsetY = Math.Clamp(node.ScrollOffsetY, 0f, node.MaxScrollY);
            return;
        }

        if (node.Children.Count == 0 || node.IsModal)
            return;

        var innerRect = new Rect(
            x + padding.Left,
            y + padding.Top,
            MathF.Max(0, w - padding.Horizontal),
            MathF.Max(0, h - padding.Vertical));

        var type = node.Type.ToLowerInvariant();
        switch (type)
        {
            case "column":
                ArrangeStack(node, isRow: false, innerRect, style);
                break;
            case "scrollview":
                var scrollRect = new Rect(
                    innerRect.X,
                    innerRect.Y,
                    innerRect.Width,
                    MathF.Max(innerRect.Height, node.ScrollContentHeight));
                ArrangeStack(node, isRow: false, scrollRect, style with { Align = style.Align ?? AlignItems.Stretch });
                node.ScrollOffsetY = Math.Clamp(node.ScrollOffsetY, 0f, node.MaxScrollY);
                break;
            case "virtuallist":
                var vlGap = style.Gap ?? 0f;
                var vlRowH = MathF.Max(8f, node.ItemHeight);
                var cursorY = innerRect.Y + node.VirtualTopOffset;
                foreach (var child in node.Children)
                {
                    Arrange(child, new Rect(innerRect.X, cursorY, innerRect.Width, vlRowH));
                    cursorY += vlRowH + vlGap;
                }
                node.ScrollOffsetY = Math.Clamp(node.ScrollOffsetY, 0f, node.MaxScrollY);
                break;
            case "row":
                ArrangeStack(node, isRow: true, innerRect, style);
                break;
            case "grid":
                ArrangeGrid(node, innerRect, style.Gap ?? 0f);
                break;
            case "wrap":
                ArrangeWrap(node, innerRect, style.Gap ?? 0f);
                break;
            case "button":
                ArrangeStack(node, isRow: true, innerRect, style with
                {
                    Align = style.Align ?? AlignItems.Center,
                    Justify = style.Justify ?? JustifyContent.Center,
                    Gap = style.Gap ?? 6f
                });
                break;
            default:
                ArrangeBox(node, innerRect, style);
                break;
        }
    }

    private Size MeasureMarkdownContent(string markdown, UiStyle style, float maxWidth)
    {
        var blocks = Markup.MarkdownParser.Parse(markdown);
        if (blocks.Count == 0)
            return Size.Zero;

        var baseSize = style.FontSize ?? 14f;
        var availW = float.IsFinite(maxWidth) ? MathF.Max(60f, maxWidth) : 480f;
        float totalH = 0f;
        float maxW = 0f;

        for (int i = 0; i < blocks.Count; i++)
        {
            var b = blocks[i];
            if (i > 0) totalH += 8f;

            switch (b.Kind)
            {
                case Markup.MarkdownBlockKind.HorizontalRule:
                    totalH += 10f;
                    maxW = MathF.Max(maxW, availW);
                    break;

                case Markup.MarkdownBlockKind.Heading:
                {
                    var fs = b.Level switch { 1 => baseSize * 1.55f, 2 => baseSize * 1.3f, _ => baseSize * 1.12f };
                    var plain = string.Concat(b.Spans.Select(s => s.Text));
                    var sz = _textMeasurer.MeasureText(plain, fs, FontWeight.Bold, style.FontFamily, availW);
                    totalH += sz.Height + (b.Level <= 2 ? 6f : 2f);
                    maxW = MathF.Max(maxW, sz.Width);
                    break;
                }

                case Markup.MarkdownBlockKind.CodeBlock:
                {
                    var code = b.Spans.Count > 0 ? b.Spans[0].Text : string.Empty;
                    var lineCount = Math.Max(1, code.Split('\n').Length);
                    var codeLineH = (baseSize * 0.88f) * 1.45f;
                    totalH += lineCount * codeLineH + 20f;
                    maxW = MathF.Max(maxW, availW);
                    break;
                }

                case Markup.MarkdownBlockKind.BlockQuote:
                case Markup.MarkdownBlockKind.BulletItem:
                case Markup.MarkdownBlockKind.NumberedItem:
                {
                    var plain = string.Concat(b.Spans.Select(s => s.Text));
                    var sz = _textMeasurer.MeasureText(plain, baseSize, FontWeight.Normal, style.FontFamily, MathF.Max(40f, availW - 22f));
                    totalH += sz.Height + (b.Kind == Markup.MarkdownBlockKind.BlockQuote ? 8f : 2f);
                    maxW = MathF.Max(maxW, sz.Width + 22f);
                    break;
                }

                default:
                {
                    var plain = string.Concat(b.Spans.Select(s => s.Text));
                    var sz = _textMeasurer.MeasureText(plain, baseSize, FontWeight.Normal, style.FontFamily, availW);
                    totalH += sz.Height;
                    maxW = MathF.Max(maxW, sz.Width);
                    break;
                }
            }
        }

        return new Size(MathF.Min(availW, maxW), totalH);
    }

    private Size MeasureTextContent(string text, UiStyle style, float maxWidth)
    {
        var fontSize = style.FontSize ?? 16f;
        var weight = style.FontWeight ?? FontWeight.Normal;
        return _textMeasurer.MeasureText(text, fontSize, weight, style.FontFamily, maxWidth);
    }

    private Size MeasureBox(UiNode node, Size innerAvailable)
    {
        float maxW = 0, maxH = 0;
        foreach (var child in node.Children)
        {
            var sz = Measure(child, innerAvailable);
            maxW = MathF.Max(maxW, sz.Width);
            maxH = MathF.Max(maxH, sz.Height);
        }
        return new Size(maxW, maxH);
    }

    private Size MeasureStack(UiNode node, bool isRow, Size innerAvailable, float gap)
    {
        if (node.Children.Count == 0)
            return Size.Zero;

        float totalMain = 0;
        float maxCross = 0;
        float totalFlex = 0;
        var gapsTotal = gap * Math.Max(0, node.Children.Count - 1);

        // Pass 1: measure non-flex children first
        foreach (var child in node.Children)
        {
            var flex = GetEffectiveFlex(child);
            if (flex > 0)
            {
                totalFlex += flex;
                continue;
            }

            var childAvail = isRow
                ? new Size(MathF.Max(0, innerAvailable.Width - totalMain - gapsTotal), innerAvailable.Height)
                : new Size(innerAvailable.Width, MathF.Max(0, innerAvailable.Height - totalMain - gapsTotal));

            var sz = Measure(child, childAvail);
            totalMain += isRow ? sz.Width : sz.Height;
            maxCross = MathF.Max(maxCross, isRow ? sz.Height : sz.Width);
        }

        // Pass 2: measure flex children with remaining space
        if (totalFlex > 0)
        {
            var mainAvail = isRow ? innerAvailable.Width : innerAvailable.Height;
            var remaining = float.IsFinite(mainAvail)
                ? MathF.Max(0, mainAvail - totalMain - gapsTotal)
                : 0f;

            foreach (var child in node.Children)
            {
                var flex = GetEffectiveFlex(child);
                if (flex <= 0)
                    continue;

                var share = remaining * (flex / totalFlex);
                var childAvail = isRow
                    ? new Size(share, innerAvailable.Height)
                    : new Size(innerAvailable.Width, share);

                var sz = Measure(child, childAvail);
                totalMain += MathF.Max(share, isRow ? sz.Width : sz.Height);
                maxCross = MathF.Max(maxCross, isRow ? sz.Height : sz.Width);
            }
        }

        totalMain += gapsTotal;
        return isRow ? new Size(totalMain, maxCross) : new Size(maxCross, totalMain);
    }

    private void ArrangeBox(UiNode node, Rect innerRect, UiStyle parentStyle)
    {
        var align = parentStyle.Align ?? AlignItems.Start;
        var justify = parentStyle.Justify ?? JustifyContent.Start;

        foreach (var child in node.Children)
        {
            var childStyle = child.ResolveRenderStyle();
            var desired = child.DesiredSize;
            var w = ResolveChildDimension(childStyle.Width, innerRect.Width, desired.Width, align == AlignItems.Stretch);
            var h = ResolveChildDimension(childStyle.Height, innerRect.Height, desired.Height, align == AlignItems.Stretch);

            var cx = justify switch
            {
                JustifyContent.Center => innerRect.X + (innerRect.Width - w) / 2f,
                JustifyContent.End => innerRect.Right - w,
                _ => innerRect.X
            };

            var cy = align switch
            {
                AlignItems.Center => innerRect.Y + (innerRect.Height - h) / 2f,
                AlignItems.End => innerRect.Bottom - h,
                _ => innerRect.Y
            };

            Arrange(child, new Rect(cx, cy, w, h));
        }
    }

    private void ArrangeStack(UiNode node, bool isRow, Rect innerRect, UiStyle parentStyle)
    {
        var count = node.Children.Count;
        if (count == 0)
            return;

        var gap = parentStyle.Gap ?? 0f;
        var align = parentStyle.Align ?? AlignItems.Start;
        var justify = parentStyle.Justify ?? JustifyContent.Start;

        var mainTotal = isRow ? innerRect.Width : innerRect.Height;
        var crossTotal = isRow ? innerRect.Height : innerRect.Width;
        var gapsTotal = gap * Math.Max(0, count - 1);

        float fixedMain = 0;
        float totalFlex = 0;
        var mainSizes = new float[count];

        for (int i = 0; i < count; i++)
        {
            var child = node.Children[i];
            var flex = GetEffectiveFlex(child);
            if (flex > 0)
            {
                totalFlex += flex;
            }
            else
            {
                var childStyle = child.ResolveRenderStyle();
                var desiredMain = isRow ? child.DesiredSize.Width : child.DesiredSize.Height;
                var explicitMain = ResolveExplicitLength(isRow ? childStyle.Width : childStyle.Height, mainTotal);
                var size = explicitMain.HasValue
                    ? explicitMain.Value + (isRow ? (childStyle.Margin?.Horizontal ?? 0f) : (childStyle.Margin?.Vertical ?? 0f))
                    : desiredMain;
                mainSizes[i] = size;
                fixedMain += size;
            }
        }

        var remaining = MathF.Max(0, mainTotal - fixedMain - gapsTotal);
        if (totalFlex > 0)
        {
            for (int i = 0; i < count; i++)
            {
                var flex = GetEffectiveFlex(node.Children[i]);
                if (flex > 0)
                    mainSizes[i] = remaining * (flex / totalFlex);
            }
            remaining = 0;
        }

        float cursor = isRow ? innerRect.X : innerRect.Y;
        float stepGap = gap;

        switch (justify)
        {
            case JustifyContent.Center:
                cursor += remaining / 2f;
                break;
            case JustifyContent.End:
                cursor += remaining;
                break;
            case JustifyContent.SpaceBetween when count > 1:
                stepGap = gap + remaining / (count - 1);
                break;
            case JustifyContent.SpaceAround when count > 0:
                var pad = remaining / count;
                cursor += pad / 2f;
                stepGap = gap + pad;
                break;
            case JustifyContent.SpaceEvenly when count > 0:
                var slot = remaining / (count + 1);
                cursor += slot;
                stepGap = gap + slot;
                break;
        }

        for (int i = 0; i < count; i++)
        {
            var child = node.Children[i];
            var childStyle = child.ResolveRenderStyle();
            var childMain = mainSizes[i];
            var desiredCross = isRow ? child.DesiredSize.Height : child.DesiredSize.Width;
            var crossLength = isRow ? childStyle.Height : childStyle.Width;
            var childCross = ResolveChildDimension(crossLength, crossTotal, desiredCross, align == AlignItems.Stretch);

            var crossStart = isRow ? innerRect.Y : innerRect.X;
            var crossPos = align switch
            {
                AlignItems.Center => crossStart + (crossTotal - childCross) / 2f,
                AlignItems.End => crossStart + (crossTotal - childCross),
                _ => crossStart
            };

            var childRect = isRow
                ? new Rect(cursor, crossPos, childMain, childCross)
                : new Rect(crossPos, cursor, childCross, childMain);

            Arrange(child, childRect);
            cursor += childMain + stepGap;
        }
    }

    private static float GetEffectiveFlex(UiNode node)
    {
        var style = node.ResolveEffectiveStyle();
        if (style.Flex.HasValue)
            return style.Flex.Value;
        if (node.Type.Equals("Spacer", StringComparison.OrdinalIgnoreCase) &&
            style.Width is null && style.Height is null)
            return 1f;
        return 0f;
    }

    private static Thickness ResolvePadding(UiNode node, UiStyle style)
    {
        if (style.Padding.HasValue)
            return style.Padding.Value;
        if (node.Type.Equals("Button", StringComparison.OrdinalIgnoreCase))
            return new Thickness(10f, 18f);
        if (node.Type.Equals("TextInput", StringComparison.OrdinalIgnoreCase) ||
            node.Type.Equals("TextArea", StringComparison.OrdinalIgnoreCase) ||
            node.Type.Equals("PasswordInput", StringComparison.OrdinalIgnoreCase) ||
            node.Type.Equals("NumberInput", StringComparison.OrdinalIgnoreCase) ||
            node.Type.Equals("Select", StringComparison.OrdinalIgnoreCase))
            return new Thickness(10f, 14f);
        return Thickness.Zero;
    }

    private static string GetSelectedDisplayLabel(UiNode node)
    {
        var current = node.Text ?? string.Empty;
        foreach (var opt in node.Options)
        {
            if (opt.Value.Equals(current, StringComparison.OrdinalIgnoreCase))
                return opt.Label;
        }
        return !string.IsNullOrEmpty(current) ? current : (node.Placeholder ?? "Select...");
    }

    private Size MeasureGrid(UiNode node, Size innerAvailable, float gap)
    {
        if (node.Children.Count == 0)
            return Size.Zero;

        var cols = Math.Max(1, node.Columns);
        // Responsive auto-collapse: on narrow viewports (<640px), cap multi-column grids to 1 column
        if (node.ViewportWidth < 640f && cols > 1)
            cols = 1;

        var totalGapX = gap * (cols - 1);
        var colW = float.IsFinite(innerAvailable.Width)
            ? MathF.Max(1f, (innerAvailable.Width - totalGapX) / cols)
            : 200f;

        float totalH = 0f;
        int rows = (int)MathF.Ceiling(node.Children.Count / (float)cols);
        for (int r = 0; r < rows; r++)
        {
            float rowH = 0f;
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                if (idx >= node.Children.Count) break;
                var sz = Measure(node.Children[idx], new Size(colW, float.PositiveInfinity));
                rowH = MathF.Max(rowH, sz.Height);
            }
            totalH += rowH;
            if (r > 0) totalH += gap;
        }

        return new Size(cols * colW + totalGapX, totalH);
    }

    private void ArrangeGrid(UiNode node, Rect innerRect, float gap)
    {
        if (node.Children.Count == 0)
            return;

        var cols = Math.Max(1, node.Columns);
        if (node.ViewportWidth < 640f && cols > 1)
            cols = 1;

        var totalGapX = gap * (cols - 1);
        var colW = MathF.Max(1f, (innerRect.Width - totalGapX) / cols);

        float cursorY = innerRect.Y;
        int rows = (int)MathF.Ceiling(node.Children.Count / (float)cols);
        for (int r = 0; r < rows; r++)
        {
            float rowH = 0f;
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                if (idx >= node.Children.Count) break;
                rowH = MathF.Max(rowH, node.Children[idx].DesiredSize.Height);
            }

            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                if (idx >= node.Children.Count) break;
                var childX = innerRect.X + c * (colW + gap);
                Arrange(node.Children[idx], new Rect(childX, cursorY, colW, rowH));
            }

            cursorY += rowH + gap;
        }
    }

    private Size MeasureWrap(UiNode node, Size innerAvailable, float gap)
    {
        if (node.Children.Count == 0)
            return Size.Zero;

        var maxW = float.IsFinite(innerAvailable.Width) ? innerAvailable.Width : float.PositiveInfinity;
        float lineW = 0f, lineH = 0f, totalW = 0f, totalH = 0f;

        foreach (var child in node.Children)
        {
            var sz = Measure(child, new Size(maxW, innerAvailable.Height));
            if (lineW > 0f && lineW + gap + sz.Width > maxW)
            {
                totalW = MathF.Max(totalW, lineW);
                totalH += lineH + gap;
                lineW = sz.Width;
                lineH = sz.Height;
            }
            else
            {
                lineW = lineW > 0f ? lineW + gap + sz.Width : sz.Width;
                lineH = MathF.Max(lineH, sz.Height);
            }
        }

        totalW = MathF.Max(totalW, lineW);
        totalH += lineH;
        return new Size(totalW, totalH);
    }

    private void ArrangeWrap(UiNode node, Rect innerRect, float gap)
    {
        if (node.Children.Count == 0)
            return;

        float cursorX = innerRect.X;
        float cursorY = innerRect.Y;
        float lineH = 0f;

        foreach (var child in node.Children)
        {
            var sz = child.DesiredSize;
            var w = MathF.Min(sz.Width, innerRect.Width);
            if (cursorX > innerRect.X && cursorX + w > innerRect.Right + 0.5f)
            {
                cursorX = innerRect.X;
                cursorY += lineH + gap;
                lineH = 0f;
            }

            Arrange(child, new Rect(cursorX, cursorY, w, sz.Height));
            cursorX += w + gap;
            lineH = MathF.Max(lineH, sz.Height);
        }
    }

    private static float? ResolveExplicitLength(Length? length, float available)
    {
        if (!length.HasValue || length.Value.IsAuto)
            return null;
        if (length.Value.Unit == LengthUnit.Percent && !float.IsFinite(available))
            return null;
        return length.Value.Resolve(available);
    }

    private static float ResolveChildDimension(Length? explicitLen, float parentInner, float desired, bool stretch)
    {
        if (explicitLen.HasValue && !explicitLen.Value.IsAuto)
            return explicitLen.Value.Resolve(parentInner, desired);
        return stretch ? parentInner : MathF.Min(desired, parentInner);
    }
}
