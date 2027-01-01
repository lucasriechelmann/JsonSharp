using JsonSharp.Core.Layout;
using JsonSharp.Core.Styling;

namespace JsonSharp.Skia;

public readonly record struct PointerUpdateResult(
    bool PaintDirty,
    bool LayoutDirty,
    UiNode? ClickedNode = null,
    UiNode? DraggedSlider = null,
    float SliderRatio = 0f,
    UiNode? DismissedModal = null,
    UiNode? SelectedDropdown = null,
    string? SelectedOptionValue = null,
    UiNode? TableSortNode = null,
    string? TableSortColumnKey = null,
    UiNode? TableRowNode = null,
    int TableRowIndex = -1,
    UiNode? RadioNode = null,
    string? RadioOptionValue = null,
    UiNode? TabNode = null,
    string? TabValue = null,
    UiNode? NumberStepNode = null,
    int NumberStepDelta = 0,
    UiNode? PasswordToggleNode = null);

public sealed class HitTester
{
    private readonly SkiaTextMeasurer? _textMeasurer;
    private UiNode? _hovered;
    private UiNode? _pressed;
    private UiNode? _focused;
    private UiNode? _focusBeforeModal;
    private UiNode? _activeModal;
    private UiNode? _draggingSlider;
    private UiNode? _selectingInput;
    private UiNode? _hoveredTable;
    private DateTime _lastClickUtc;
    private UiNode? _lastClickNode;

    public HitTester(SkiaTextMeasurer? textMeasurer = null)
    {
        _textMeasurer = textMeasurer;
    }

    public UiNode? HoveredNode => _hovered;
    public UiNode? PressedNode => _pressed;
    public UiNode? FocusedNode => _focused;
    public UiNode? DraggingSlider => _draggingSlider;
    public UiNode? HoveredTable => _hoveredTable;

    public static UiNode? HitTestDraggable(UiNode? root, float x, float y) =>
        HitTestPredicate(root, x, y, n => n.IsDraggable && !n.IsDisabled);

    public static UiNode? HitTestDropTarget(UiNode? root, float x, float y, UiNode? excludeSource) =>
        HitTestPredicate(root, x, y, n =>
            !ReferenceEquals(n, excludeSource) &&
            !n.IsDisabled &&
            (!string.IsNullOrEmpty(n.OnDrop) || n.CompiledOnDrop is not null));

    public static UiNode? HitTestContextMenuOwner(UiNode? root, float x, float y) =>
        HitTestPredicate(root, x, y, n => n.ContextMenu.Count > 0 && !n.IsDisabled);

    public static UiNode? HitTestTooltip(UiNode? root, float x, float y) =>
        HitTestPredicate(root, x, y, n => !string.IsNullOrWhiteSpace(n.Tooltip));

    public static int HitTestContextMenuItem(JsonSharp.Core.Markup.ActiveContextMenu menu, float x, float y)
    {
        if (!menu.PopupBounds.Contains(x, y))
            return -1;

        float curY = menu.PopupBounds.Y + 6f;
        for (int i = 0; i < menu.Items.Count; i++)
        {
            var h = menu.Items[i].Separator ? 9f : 32f;
            if (y >= curY && y < curY + h)
                return menu.Items[i].Separator ? -1 : i;
            curY += h;
        }
        return -1;
    }

    private static UiNode? HitTestPredicate(UiNode? root, float x, float y, Func<UiNode, bool> predicate)
    {
        if (root is null) return null;
        var modal = FindTopmostModal(root);
        if (modal is not null && !ReferenceEquals(root, modal))
            return HitTestPredicateRaw(modal, x, y, predicate);
        return HitTestPredicateRaw(root, x, y, predicate);
    }

    private static UiNode? HitTestPredicateRaw(UiNode? node, float x, float y, Func<UiNode, bool> predicate)
    {
        if (node is null || !node.Bounds.Contains(x, y))
            return null;

        var childY = node.IsScrollable && !node.IsTable ? y + node.ScrollOffsetY : y;
        for (int i = node.Children.Count - 1; i >= 0; i--)
        {
            var child = node.Children[i];
            if (child.IsModal) continue;
            var hit = HitTestPredicateRaw(child, x, childY, predicate);
            if (hit is not null)
                return hit;
        }

        return predicate(node) ? node : null;
    }

    public static UiNode? HitTestTable(UiNode? node, float x, float y)
    {
        if (node is null || !node.Bounds.Contains(x, y))
            return null;

        var modal = FindTopmostModal(node);
        if (modal is not null && !ReferenceEquals(node, modal))
            return HitTestTableRaw(modal, x, y);

        return HitTestTableRaw(node, x, y);
    }

    private static UiNode? HitTestTableRaw(UiNode? node, float x, float y)
    {
        if (node is null || !node.Bounds.Contains(x, y))
            return null;
        var childY = node.IsScrollable && !node.IsTable ? y + node.ScrollOffsetY : y;
        for (int i = node.Children.Count - 1; i >= 0; i--)
        {
            var child = node.Children[i];
            if (child.IsModal) continue;
            var hit = HitTestTableRaw(child, x, childY);
            if (hit is not null) return hit;
        }
        return node.IsTable && !node.IsDisabled ? node : null;
    }

    private static (int HeaderCol, int BodyRow) HitTestTableParts(UiNode table, float x, float y)
    {
        var pad = table.Style.Padding ?? Thickness.Zero;
        var innerLeft = table.Bounds.X + pad.Left;
        var innerTop = table.Bounds.Y + pad.Top;
        var innerW = MathF.Max(1f, table.Bounds.Width - pad.Horizontal);
        var headerH = MathF.Max(24f, table.HeaderHeight);
        var rowH = MathF.Max(20f, table.ItemHeight);

        if (y >= innerTop && y < innerTop + headerH)
        {
            var reserve = table.MaxScrollY > 0.5f ? 10f : 0f;
            var widths = JsonSharp.Core.Markup.TableValueAccessor.ComputeColumnWidths(table.TableColumns, MathF.Max(1f, innerW - reserve));
            float cx = innerLeft;
            for (int i = 0; i < widths.Length; i++)
            {
                if (x >= cx && x < cx + widths[i])
                    return (i, -1);
                cx += widths[i];
            }
            return (-1, -1);
        }

        if (y >= innerTop + headerH && y <= table.Bounds.Bottom - pad.Bottom)
        {
            var rowIdx = (int)MathF.Floor((y - (innerTop + headerH) + table.ScrollOffsetY) / rowH);
            if (rowIdx >= 0 && rowIdx < table.TableItems.Count)
                return (-1, rowIdx);
        }

        return (-1, -1);
    }

    public static UiNode? FindOpenDropdown(UiNode? node)
    {
        if (node is null) return null;
        if (node.IsSelect && node.IsDropdownOpen) return node;
        foreach (var child in node.Children)
        {
            var found = FindOpenDropdown(child);
            if (found is not null) return found;
        }
        return null;
    }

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

        if (_selectingInput is not null)
        {
            var idx = ComputeCaretIndex(_selectingInput, x);
            if (idx != _selectingInput.CaretIndex)
            {
                _selectingInput.CaretIndex = idx;
                return new PointerUpdateResult(true, false);
            }
            return default;
        }

        // Hover highlight inside an open Select dropdown popup
        var openDropdown = FindOpenDropdown(root);
        if (openDropdown is not null && openDropdown.DropdownPopupBounds.Contains(x, y))
        {
            var optIdx = (int)((y - openDropdown.DropdownPopupBounds.Y - 4f) / 34f);
            if (optIdx < 0 || optIdx >= openDropdown.Options.Count) optIdx = -1;
            if (optIdx != openDropdown.HoveredOptionIndex)
            {
                openDropdown.HoveredOptionIndex = optIdx;
                return new PointerUpdateResult(true, false);
            }
            return default;
        }

        // Track Table header / row hover state
        bool tableDirty = false;
        var hitTable = HitTestTable(root, x, y);
        if (_hoveredTable is not null && !ReferenceEquals(_hoveredTable, hitTable))
        {
            if (_hoveredTable.HoveredHeaderIndex != -1 || _hoveredTable.HoveredRowIndex != -1)
            {
                _hoveredTable.HoveredHeaderIndex = -1;
                _hoveredTable.HoveredRowIndex = -1;
                tableDirty = true;
            }
            _hoveredTable = null;
        }
        if (hitTable is not null)
        {
            _hoveredTable = hitTable;
            var (hCol, bRow) = HitTestTableParts(hitTable, x, y);
            if (hitTable.HoveredHeaderIndex != hCol || hitTable.HoveredRowIndex != bRow)
            {
                hitTable.HoveredHeaderIndex = hCol;
                hitTable.HoveredRowIndex = bRow;
                tableDirty = true;
            }
        }

        var hit = HitTestInteractive(root, x, y);
        if (ReferenceEquals(hit, _hovered))
            return new PointerUpdateResult(tableDirty, false);

        bool paintDirty = tableDirty;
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
        // Check open Select dropdown popup first (topmost overlay)
        var openDropdown = FindOpenDropdown(root);
        if (openDropdown is not null)
        {
            if (openDropdown.DropdownPopupBounds.Contains(x, y))
            {
                var optIdx = (int)((y - openDropdown.DropdownPopupBounds.Y - 4f) / 34f);
                if (optIdx >= 0 && optIdx < openDropdown.Options.Count)
                {
                    return new PointerUpdateResult(true, false,
                        SelectedDropdown: openDropdown,
                        SelectedOptionValue: openDropdown.Options[optIdx].Value);
                }
            }
            // Clicked outside popup (and not toggling the select box itself) -> close dropdown
            if (!openDropdown.Bounds.Contains(x, y))
            {
                openDropdown.IsDropdownOpen = false;
                openDropdown.HoveredOptionIndex = -1;
                return new PointerUpdateResult(true, false);
            }
        }

        // Check Table header sort / body row click
        var tableHit = HitTestTable(root, x, y);
        if (tableHit is not null)
        {
            var (hCol, bRow) = HitTestTableParts(tableHit, x, y);
            if (hCol >= 0 && hCol < tableHit.TableColumns.Count && tableHit.TableColumns[hCol].Sortable)
            {
                return new PointerUpdateResult(true, false,
                    TableSortNode: tableHit,
                    TableSortColumnKey: tableHit.TableColumns[hCol].Key);
            }
            if (bRow >= 0 && bRow < tableHit.TableItems.Count)
            {
                return new PointerUpdateResult(true, false,
                    TableRowNode: tableHit,
                    TableRowIndex: bRow);
            }
        }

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
                _focused.SelectionAnchor = _focused.CaretIndex;
                var a = _focused.ResolveEffectiveStyle();
                paintDirty = true;
                if (!b.LayoutEquals(a)) layoutDirty = true;
            }

            _focused = nextFocus;

            if (_focused is not null)
            {
                var b = _focused.ResolveEffectiveStyle();
                _focused.IsFocused = true;
                var a = _focused.ResolveEffectiveStyle();
                paintDirty = true;
                if (!b.LayoutEquals(a)) layoutDirty = true;
            }
        }

        if (hit is null)
        {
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

        if (hit.IsPasswordInput && hit.RevealToggle && x >= hit.Bounds.Right - 34f)
        {
            return new PointerUpdateResult(true, layoutDirty, PasswordToggleNode: hit);
        }

        if (hit.IsNumberInput && x >= hit.Bounds.Right - 52f)
        {
            var delta = x >= hit.Bounds.Right - 26f ? 1 : -1;
            return new PointerUpdateResult(true, layoutDirty, NumberStepNode: hit, NumberStepDelta: delta);
        }

        if (hit.IsRadioGroup && hit.Options.Count > 0)
        {
            var optVal = HitTestRadioOption(hit, x, y);
            if (optVal is not null)
                return new PointerUpdateResult(true, layoutDirty, RadioNode: hit, RadioOptionValue: optVal);
        }

        if (hit.IsTabs && hit.Options.Count > 0)
        {
            var tabVal = HitTestTabOption(hit, x);
            if (tabVal is not null)
                return new PointerUpdateResult(true, layoutDirty, TabNode: hit, TabValue: tabVal);
        }

        if (hit.IsTextEditable)
        {
            var now = DateTime.UtcNow;
            var isDoubleClick = ReferenceEquals(hit, _lastClickNode) && (now - _lastClickUtc).TotalMilliseconds < 380;
            _lastClickUtc = now;
            _lastClickNode = hit;

            var idx = hit.IsTextArea ? ComputeTextAreaCaretIndex(hit, x, y) : ComputeCaretIndex(hit, x);
            if (isDoubleClick)
            {
                SelectWordAround(hit, idx);
                _selectingInput = null;
            }
            else
            {
                hit.CaretIndex = idx;
                hit.SelectionAnchor = idx;
                _selectingInput = hit;
            }
            return new PointerUpdateResult(true, layoutDirty);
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
        if (_selectingInput is not null)
        {
            _selectingInput = null;
            return new PointerUpdateResult(true, false);
        }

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

    public bool CycleFocus(UiNode? root, bool backwards)
    {
        if (root is null)
            return false;

        var scopeRoot = FindTopmostModal(root) ?? root;
        var focusables = new List<UiNode>();
        CollectFocusables(scopeRoot, focusables, ignoreModals: !scopeRoot.IsModal);
        if (focusables.Count == 0)
            return false;

        int curIdx = _focused is not null ? focusables.FindIndex(n => ReferenceEquals(n, _focused)) : -1;
        int nextIdx;
        if (curIdx < 0)
            nextIdx = backwards ? focusables.Count - 1 : 0;
        else
            nextIdx = backwards
                ? (curIdx - 1 + focusables.Count) % focusables.Count
                : (curIdx + 1) % focusables.Count;

        var next = focusables[nextIdx];
        if (ReferenceEquals(next, _focused))
            return false;

        if (_focused is not null)
        {
            _focused.IsFocused = false;
            _focused.SelectionAnchor = _focused.CaretIndex;
        }

        _focused = next;
        _focused.IsFocused = true;
        if (_focused.IsTextEditable)
        {
            var len = (_focused.Text ?? string.Empty).Length;
            _focused.SelectionAnchor = 0;
            _focused.CaretIndex = len; // Select-all on Tab into editable inputs (standard desktop UX!)
        }

        return true;
    }

    /// <summary>
    /// Enforces modal focus trapping: saves pre-modal focus when a modal opens and restores it when dismissed.
    /// </summary>
    public bool SyncModalFocus(UiNode? root)
    {
        var modal = FindTopmostModal(root);
        if (ReferenceEquals(modal, _activeModal))
            return false;

        if (modal is not null && _activeModal is null)
        {
            // Entering modal: remember previous focus and move focus inside modal if possible
            _focusBeforeModal = _focused;
            _activeModal = modal;
            var modalFocusables = new List<UiNode>();
            CollectFocusables(modal, modalFocusables, ignoreModals: false);
            return SetFocus(modalFocusables.Count > 0 ? modalFocusables[0] : null);
        }

        if (modal is null && _activeModal is not null)
        {
            // Exiting modal: restore previous focus if still valid
            _activeModal = null;
            var restore = _focusBeforeModal is { IsFocusable: true } ? _focusBeforeModal : null;
            _focusBeforeModal = null;
            return SetFocus(restore);
        }

        _activeModal = modal;
        return false;
    }

    public bool SetFocus(UiNode? target)
    {
        if (ReferenceEquals(_focused, target))
            return false;

        if (_focused is not null)
        {
            _focused.IsFocused = false;
            _focused.SelectionAnchor = _focused.CaretIndex;
        }

        _focused = target;
        if (_focused is not null)
            _focused.IsFocused = true;

        return true;
    }

    public bool ClearFocus()
    {
        if (_focused is null)
            return false;

        _focused.IsFocused = false;
        _focused.SelectionAnchor = _focused.CaretIndex;
        _focused = null;
        return true;
    }

    private static void CollectFocusables(UiNode node, List<UiNode> list, bool ignoreModals)
    {
        if (ignoreModals && node.IsModal)
            return;

        if (node.IsFocusable)
            list.Add(node);

        foreach (var child in node.Children)
            CollectFocusables(child, list, ignoreModals);
    }

    private int ComputeCaretIndex(UiNode input, float pointerX)
    {
        var raw = input.Text ?? string.Empty;
        var text = input.IsPasswordInput && !input.IsPasswordVisible ? new string('•', raw.Length) : raw;
        if (text.Length == 0 || _textMeasurer is null)
            return text.Length;

        var style = input.ResolveRenderStyle();
        var padding = style.Padding ?? new Thickness(10f, 14f);
        var localX = pointerX - (input.Bounds.X + padding.Left) + input.TextScrollX;
        return _textMeasurer.GetCaretIndexAtX(
            text,
            localX,
            style.FontSize ?? 15f,
            style.FontWeight ?? FontWeight.Normal,
            style.FontFamily);
    }

    private int ComputeTextAreaCaretIndex(UiNode area, float pointerX, float pointerY)
    {
        var text = area.Text ?? string.Empty;
        if (text.Length == 0 || _textMeasurer is null)
            return 0;

        var style = area.ResolveRenderStyle();
        var pad = style.Padding ?? new Thickness(10f, 14f);
        var fontSize = style.FontSize ?? 15f;
        var lineH = fontSize * 1.4f;
        var localY = MathF.Max(0f, pointerY - (area.Bounds.Y + pad.Top) + area.ScrollOffsetY);
        var targetLine = (int)(localY / lineH);

        var lines = text.Split('\n');
        targetLine = Math.Clamp(targetLine, 0, lines.Length - 1);

        int offset = 0;
        for (int i = 0; i < targetLine; i++)
            offset += lines[i].Length + 1;

        var localX = MathF.Max(0f, pointerX - (area.Bounds.X + pad.Left));
        var col = _textMeasurer.GetCaretIndexAtX(
            lines[targetLine],
            localX,
            fontSize,
            style.FontWeight ?? FontWeight.Normal,
            style.FontFamily);
        return Math.Clamp(offset + col, 0, text.Length);
    }

    private string? HitTestRadioOption(UiNode node, float x, float y)
    {
        var style = node.ResolveRenderStyle();
        var isRow = string.Equals(node.Direction, "row", StringComparison.OrdinalIgnoreCase);
        var gap = style.Gap ?? (isRow ? 16f : 8f);
        var fontSize = style.FontSize ?? 15f;
        var weight = style.FontWeight ?? FontWeight.Normal;

        float cursorX = node.Bounds.X;
        float cursorY = node.Bounds.Y;
        foreach (var opt in node.Options)
        {
            var sz = _textMeasurer?.MeasureText(opt.Label, fontSize, weight, style.FontFamily, float.PositiveInfinity)
                     ?? new Size(opt.Label.Length * fontSize * 0.55f, fontSize * 1.3f);
            var itemW = 18f + 8f + sz.Width;
            var itemH = MathF.Max(22f, sz.Height);

            if (isRow)
            {
                if (x >= cursorX - 4f && x <= cursorX + itemW + 4f)
                    return opt.Value;
                cursorX += itemW + gap;
            }
            else
            {
                if (y >= cursorY - 2f && y <= cursorY + itemH + 2f)
                    return opt.Value;
                cursorY += itemH + gap;
            }
        }
        return null;
    }

    private string? HitTestTabOption(UiNode node, float x)
    {
        var style = node.ResolveRenderStyle();
        var gap = style.Gap ?? 4f;
        var fontSize = style.FontSize ?? 14f;
        var weight = style.FontWeight ?? FontWeight.Medium;

        float cursorX = node.Bounds.X;
        foreach (var opt in node.Options)
        {
            var sz = _textMeasurer?.MeasureText(opt.Label, fontSize, weight, style.FontFamily, float.PositiveInfinity)
                     ?? new Size(opt.Label.Length * fontSize * 0.55f, fontSize * 1.3f);
            var tabW = sz.Width + 24f;
            if (x >= cursorX && x <= cursorX + tabW)
                return opt.Value;
            cursorX += tabW + gap;
        }
        return null;
    }

    private static void SelectWordAround(UiNode input, int idx)
    {
        var text = input.Text ?? string.Empty;
        if (text.Length == 0)
        {
            input.SelectionAnchor = 0;
            input.CaretIndex = 0;
            return;
        }

        idx = Math.Clamp(idx, 0, text.Length - 1);
        static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
        bool wantWord = IsWordChar(text[idx]);

        int start = idx;
        while (start > 0 && IsWordChar(text[start - 1]) == wantWord) start--;
        int end = idx + 1;
        while (end < text.Length && IsWordChar(text[end]) == wantWord) end++;

        input.SelectionAnchor = start;
        input.CaretIndex = end;
    }

    private static float ComputeSliderRatio(UiNode slider, float x)
    {
        const float thumbR = 9f;
        var left = slider.Bounds.X + thumbR;
        var usable = MathF.Max(1f, slider.Bounds.Width - thumbR * 2f);
        return Math.Clamp((x - left) / usable, 0f, 1f);
    }
}
