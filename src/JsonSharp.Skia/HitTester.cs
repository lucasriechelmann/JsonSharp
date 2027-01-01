using JsonSharp.Core.Layout;

namespace JsonSharp.Skia;

public readonly record struct PointerUpdateResult(
    bool PaintDirty,
    bool LayoutDirty,
    UiNode? ClickedNode = null,
    UiNode? DraggedSlider = null,
    float SliderRatio = 0f,
    UiNode? DismissedModal = null);

public sealed class HitTester
{
    private UiNode? _hovered;
    private UiNode? _pressed;
    private UiNode? _focused;
    private UiNode? _draggingSlider;

    public UiNode? HoveredNode => _hovered;
    public UiNode? PressedNode => _pressed;
    public UiNode? FocusedNode => _focused;
    public UiNode? DraggingSlider => _draggingSlider;

    public static UiNode? FindTopmostModal(UiNode? node)
    {
        if (node is null) return null;
        UiNode? found = node.IsModal ? node : null;
        foreach (var child in node.Children)
        {
            var deeper = FindTopmostModal(child);
            if (deeper is not null)
                found = deeper;
        }
        return found;
    }

    public static UiNode? HitTestInteractive(UiNode? node, float x, float y)
    {
        if (node is null) return null;

        // If a Modal is open, isolate pointer hit-testing to the topmost modal layer
        var modal = FindTopmostModal(node);
        if (modal is not null && !ReferenceEquals(node, modal))
            return HitTestInteractiveRaw(modal, x, y);

        return HitTestInteractiveRaw(node, x, y);
    }

    private static UiNode? HitTestInteractiveRaw(UiNode? node, float x, float y)
    {
        if (node is null || !node.Bounds.Contains(x, y))
            return null;

        var childY = node.IsScrollable ? y + node.ScrollOffsetY : y;

        for (int i = node.Children.Count - 1; i >= 0; i--)
        {
            var child = node.Children[i];
            if (child.IsModal) continue;
            var hit = HitTestInteractiveRaw(child, x, childY);
            if (hit is not null)
                return hit;
        }

        return node.IsInteractive ? node : null;
    }

    public static UiNode? HitTestScrollable(UiNode? node, float x, float y)
    {
        if (node is null || !node.Bounds.Contains(x, y))
            return null;

        var childY = node.IsScrollable ? y + node.ScrollOffsetY : y;

        for (int i = node.Children.Count - 1; i >= 0; i--)
        {
            var hit = HitTestScrollable(node.Children[i], x, childY);
            if (hit is not null)
                return hit;
        }

        return node.IsScrollable ? node : null;
    }

    public PointerUpdateResult OnPointerMove(UiNode? root, float x, float y)
    {
        if (_draggingSlider is not null)
        {
            var ratio = ComputeSliderRatio(_draggingSlider, x);
            return new PointerUpdateResult(true, false, DraggedSlider: _draggingSlider, SliderRatio: ratio);
        }

        var hit = HitTestInteractive(root, x, y);
        if (ReferenceEquals(hit, _hovered))
            return default;

        bool paintDirty = false;
        bool layoutDirty = false;

        if (_hovered is not null)
        {
            var before = _hovered.ResolveEffectiveStyle();
            _hovered.IsHovered = false;
            var after = _hovered.ResolveEffectiveStyle();
            if (before != after)
            {
                paintDirty = true;
                if (!before.LayoutEquals(after)) layoutDirty = true;
            }
        }

        _hovered = hit;

        if (_hovered is not null)
        {
            var before = _hovered.ResolveEffectiveStyle();
            _hovered.IsHovered = true;
            var after = _hovered.ResolveEffectiveStyle();
            if (before != after)
            {
                paintDirty = true;
                if (!before.LayoutEquals(after)) layoutDirty = true;
            }
        }

        return new PointerUpdateResult(paintDirty, layoutDirty);
    }

    public PointerUpdateResult OnPointerDown(UiNode? root, float x, float y)
    {
        var hit = HitTestInteractive(root, x, y);
        bool paintDirty = false;
        bool layoutDirty = false;

        // Update focus state
        var nextFocus = hit is { IsFocusable: true } ? hit : null;
        if (!ReferenceEquals(nextFocus, _focused))
        {
            if (_focused is not null)
            {
                var b = _focused.ResolveEffectiveStyle();
                _focused.IsFocused = false;
                var a = _focused.ResolveEffectiveStyle();
                paintDirty = true;
                if (!b.LayoutEquals(a)) layoutDirty = true;
            }

            _focused = nextFocus;

            if (_focused is not null)
            {
                var b = _focused.ResolveEffectiveStyle();
                _focused.IsFocused = true;
                _focused.CaretIndex = (_focused.Text ?? string.Empty).Length;
                var a = _focused.ResolveEffectiveStyle();
                paintDirty = true;
                if (!b.LayoutEquals(a)) layoutDirty = true;
            }
        }
        else if (_focused is not null)
        {
            _focused.CaretIndex = (_focused.Text ?? string.Empty).Length;
            paintDirty = true;
        }

        if (hit is null)
        {
            // Check if clicking outside a Modal dialog (on its backdrop) to dismiss it
            var modal = FindTopmostModal(root);
            if (modal is not null)
            {
                bool insideDialog = false;
                foreach (var child in modal.Children)
                {
                    if (child.Bounds.Contains(x, y)) { insideDialog = true; break; }
                }
                if (!insideDialog)
                    return new PointerUpdateResult(true, layoutDirty, DismissedModal: modal);
            }
            return new PointerUpdateResult(paintDirty, layoutDirty);
        }

        if (hit.IsSlider)
        {
            _draggingSlider = hit;
            _pressed = hit;
            hit.IsPressed = true;
            var ratio = ComputeSliderRatio(hit, x);
            return new PointerUpdateResult(true, layoutDirty, DraggedSlider: hit, SliderRatio: ratio);
        }

        var before = hit.ResolveEffectiveStyle();
        hit.IsPressed = true;
        _pressed = hit;
        var after = hit.ResolveEffectiveStyle();

        if (before != after)
        {
            paintDirty = true;
            if (!before.LayoutEquals(after)) layoutDirty = true;
        }

        return new PointerUpdateResult(paintDirty, layoutDirty);
    }

    public PointerUpdateResult OnPointerUp(UiNode? root, float x, float y)
    {
        if (_draggingSlider is not null)
        {
            _draggingSlider.IsPressed = false;
            _draggingSlider = null;
            _pressed = null;
            return new PointerUpdateResult(true, false);
        }

        if (_pressed is null)
            return default;

        var prevPressed = _pressed;
        _pressed = null;

        var before = prevPressed.ResolveEffectiveStyle();
        prevPressed.IsPressed = false;
        var after = prevPressed.ResolveEffectiveStyle();

        var hit = HitTestInteractive(root, x, y);
        var clicked = ReferenceEquals(hit, prevPressed) ? prevPressed : null;

        var paintDirty = before != after;
        var layoutDirty = paintDirty && !before.LayoutEquals(after);
        return new PointerUpdateResult(paintDirty, layoutDirty, clicked);
    }

    private static float ComputeSliderRatio(UiNode slider, float x)
    {
        const float thumbR = 9f;
        var left = slider.Bounds.X + thumbR;
        var usable = MathF.Max(1f, slider.Bounds.Width - thumbR * 2f);
        return Math.Clamp((x - left) / usable, 0f, 1f);
    }

    public bool ClearFocus()
    {
        if (_focused is null)
            return false;

        _focused.IsFocused = false;
        _focused = null;
        return true;
    }
}
