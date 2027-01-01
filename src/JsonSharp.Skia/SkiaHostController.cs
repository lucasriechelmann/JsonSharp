using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Skia.Platform;
using SkiaSharp;

namespace JsonSharp.Skia;

public enum HostCursor
{
    Arrow,
    Hand,
    IBeam
}

public enum HostKey
{
    Unknown,
    Tab,
    Enter,
    Escape,
    Space,
    Backspace,
    Delete,
    Left,
    Right,
    Up,
    Down,
    Home,
    End,
    A, C, V, X, Y, Z,
    F5
}

/// <summary>
/// Platform-agnostic SkiaSharp host controller shared by embedded hosts (WPF, WinForms),
/// WebAssembly/HTML5 Canvas hosts, and mobile backends—zero Silk.NET/OpenGL dependency required.
/// </summary>
public sealed class SkiaHostController : IDisposable
{
    private readonly UiSession _session;
    private readonly SkiaTextMeasurer _textMeasurer = new();
    private readonly SkiaRenderer _renderer;
    private readonly HitTester _hitTester;
    private readonly Func<string?>? _getClipboard;
    private readonly Action<string>? _setClipboard;

    private bool _needsRepaint = true;
    private double _caretBlinkTimer;
    private bool _caretVisible = true;
    private float _lastMouseX;
    private float _lastMouseY;

    public event Action? RepaintRequested;

    public UiSession Session => _session;
    public HitTester HitTester => _hitTester;
    public bool NeedsRepaint => _needsRepaint || _session.NeedsRedraw || _hitTester.FocusedNode is { IsTextEditable: true };

    public HostCursor PreferredCursor
    {
        get
        {
            var hovered = _hitTester.HoveredNode;
            if (hovered is null)
            {
                var tbl = _hitTester.HoveredTable;
                var overTable = tbl is not null &&
                    ((tbl.HoveredHeaderIndex >= 0 && tbl.HoveredHeaderIndex < tbl.TableColumns.Count && tbl.TableColumns[tbl.HoveredHeaderIndex].Sortable) ||
                     (tbl.HoveredRowIndex >= 0 && (!string.IsNullOrEmpty(tbl.OnRowClick) || tbl.CompiledOnRowClick is not null)));
                return overTable ? HostCursor.Hand : HostCursor.Arrow;
            }
            if (hovered.IsTextEditable) return HostCursor.IBeam;
            if (hovered.IsInteractive) return HostCursor.Hand;
            return HostCursor.Arrow;
        }
    }

    public SkiaHostController(
        UiSession session,
        Func<string?>? getClipboard = null,
        Action<string>? setClipboard = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _session.NativeDialogs ??= NativeFileDialogs.Default;
        _getClipboard = getClipboard;
        _setClipboard = setClipboard;
        _renderer = new SkiaRenderer(_textMeasurer) { BaseDirectory = session.BaseDirectory };
        _hitTester = new HitTester(_textMeasurer);
        _session.SetTextMeasurer(_textMeasurer);
        _session.Invalidated += OnSessionInvalidated;
        _session.FocusChanged += OnSessionFocusChanged;
    }

    public SkiaHostController RegisterWidget(string typeName, ICustomSkiaWidget widget)
    {
        _renderer.RegisterWidget(typeName, widget);
        _session.Components.RegisterBuiltIn(typeName, $"Custom user-drawn Skia widget '{typeName}'.", false, ["style"]);
        return this;
    }

    public SkiaHostController RegisterWidget(string typeName, Action<CustomWidgetRenderContext> draw) =>
        RegisterWidget(typeName, new DelegateSkiaWidget(draw));

    /// <summary>Advances animations/caret blink, reconciles &amp; lays out the tree, and draws onto <paramref name="canvas"/>.</summary>
    public bool RenderToCanvas(SKCanvas canvas, float logicalWidth, float logicalHeight, float dpiScale = 1f, double deltaSeconds = 0.016)
    {
        if (logicalWidth <= 0f || logicalHeight <= 0f)
            return false;

        if (deltaSeconds > 0 && _session.TickAnimations((float)Math.Clamp(deltaSeconds, 0.0, 0.1)))
            _needsRepaint = true;

        var viewport = new Size(logicalWidth, logicalHeight);
        if (_session.Update(viewport))
            _needsRepaint = true;

        if (_hitTester.SyncModalFocus(_session.Root))
            _needsRepaint = true;

        if (_hitTester.FocusedNode is { IsTextEditable: true })
        {
            _caretBlinkTimer += Math.Clamp(deltaSeconds, 0.0, 0.1);
            if (_caretBlinkTimer >= 0.53)
            {
                _caretBlinkTimer = 0;
                _caretVisible = !_caretVisible;
                _needsRepaint = true;
            }
        }
        else
        {
            _caretBlinkTimer = 0;
            _caretVisible = true;
        }

        _needsRepaint = false;

        canvas.Save();
        if (MathF.Abs(dpiScale - 1f) > 0.001f)
            canvas.Scale(dpiScale, dpiScale);

        _renderer.Render(
            canvas,
            _session.Root,
            viewport,
            _session.LastError,
            _caretVisible,
            _session.Toasts.Snapshot(),
            _session.ActiveContextMenu,
            _session.ActiveDrag,
            _session.ActiveTooltip);

        canvas.Restore();
        return true;
    }

    /// <summary>Renders a software pixel buffer in RGBA8888 (for HTML5 Canvas / WebAssembly) or BGRA8888 (for WPF / WinForms).</summary>
    public byte[] RenderPixelBuffer(int pixelWidth, int pixelHeight, SKColorType colorType, float dpiScale = 1f, double deltaSeconds = 0.016)
    {
        pixelWidth = Math.Max(1, pixelWidth);
        pixelHeight = Math.Max(1, pixelHeight);
        dpiScale = MathF.Max(0.25f, dpiScale);

        var info = new SKImageInfo(pixelWidth, pixelHeight, colorType, SKAlphaType.Premul);
        var buffer = new byte[info.BytesSize];
        unsafe
        {
            fixed (byte* ptr = buffer)
            {
                using var surface = SKSurface.Create(info, (nint)ptr, info.RowBytes);
                RenderToCanvas(surface.Canvas, pixelWidth / dpiScale, pixelHeight / dpiScale, dpiScale, deltaSeconds);
                surface.Canvas.Flush();
            }
        }
        return buffer;
    }

    /// <summary>Renders directly into an existing unmanaged pixel pointer (zero-copy for WPF WriteableBitmap / WinForms LockBits).</summary>
    public void RenderToPointer(nint pixels, int pixelWidth, int pixelHeight, int rowBytes, SKColorType colorType, float dpiScale = 1f, double deltaSeconds = 0.016)
    {
        if (pixels == 0 || pixelWidth <= 0 || pixelHeight <= 0)
            return;

        dpiScale = MathF.Max(0.25f, dpiScale);
        var info = new SKImageInfo(pixelWidth, pixelHeight, colorType, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info, pixels, rowBytes);
        if (surface is null) return;
        RenderToCanvas(surface.Canvas, pixelWidth / dpiScale, pixelHeight / dpiScale, dpiScale, deltaSeconds);
        surface.Canvas.Flush();
    }

    public bool OnPointerMove(float x, float y)
    {
        _lastMouseX = x;
        _lastMouseY = y;

        if (_session.ActiveContextMenu is { } menu)
        {
            var nextIdx = HitTester.HitTestContextMenuItem(menu, x, y);
            if (nextIdx != menu.HoveredIndex)
            {
                menu.HoveredIndex = nextIdx;
                RequestRepaint();
                return true;
            }
            return false;
        }

        var res = _hitTester.OnPointerMove(_session.Root, x, y);
        if (res.DraggedSlider is not null)
        {
            if (_session.UpdateSliderValue(res.DraggedSlider, res.SliderRatio))
            {
                RequestRepaint();
                return true;
            }
            return false;
        }

        if (res.PaintDirty || res.LayoutDirty)
        {
            _session.MarkPaintDirty(alsoLayout: res.LayoutDirty);
            RequestRepaint();
            return true;
        }
        return false;
    }

    public bool OnPointerDown(float x, float y, bool rightButton = false)
    {
        _lastMouseX = x;
        _lastMouseY = y;
        _session.ActiveTooltip = null;

        if (rightButton)
        {
            _session.CloseContextMenu();
            var owner = HitTester.HitTestContextMenuOwner(_session.Root, x, y);
            if (owner is not null)
            {
                _session.OpenContextMenu(owner, x, y);
                RequestRepaint();
                return true;
            }
            return false;
        }

        if (_session.ActiveContextMenu is { } menu)
        {
            var idx = HitTester.HitTestContextMenuItem(menu, x, y);
            if (idx >= 0) _session.DispatchContextMenuItem(idx);
            else _session.CloseContextMenu();
            RequestRepaint();
            return true;
        }

        var res = _hitTester.OnPointerDown(_session.Root, x, y);
        ResetCaretBlink();

        if (res.PasswordToggleNode is not null) { _session.TogglePasswordReveal(res.PasswordToggleNode); RequestRepaint(); return true; }
        if (res.NumberStepNode is not null && res.NumberStepDelta != 0) { _session.StepNumberInput(res.NumberStepNode, res.NumberStepDelta); RequestRepaint(); return true; }
        if (res.RadioNode is not null && res.RadioOptionValue is not null) { _session.SelectRadioOption(res.RadioNode, res.RadioOptionValue); RequestRepaint(); return true; }
        if (res.TabNode is not null && res.TabValue is not null) { _session.SelectTab(res.TabNode, res.TabValue); RequestRepaint(); return true; }
        if (res.SelectedDropdown is not null && res.SelectedOptionValue is not null) { _session.SelectDropdownOption(res.SelectedDropdown, res.SelectedOptionValue); RequestRepaint(); return true; }
        if (res.TableSortNode is not null && res.TableSortColumnKey is not null) { _session.DispatchTableSort(res.TableSortNode, res.TableSortColumnKey); RequestRepaint(); return true; }
        if (res.TableRowNode is not null && res.TableRowIndex >= 0) { _session.DispatchTableRowClick(res.TableRowNode, res.TableRowIndex); RequestRepaint(); return true; }
        if (res.DismissedModal is not null) { _session.DispatchCloseModal(res.DismissedModal); RequestRepaint(); return true; }
        if (res.DraggedSlider is not null) { _session.UpdateSliderValue(res.DraggedSlider, res.SliderRatio); RequestRepaint(); return true; }

        if (res.PaintDirty || res.LayoutDirty)
        {
            _session.MarkPaintDirty(alsoLayout: res.LayoutDirty);
            RequestRepaint();
            return true;
        }
        return false;
    }

    public bool OnPointerUp(float x, float y)
    {
        var res = _hitTester.OnPointerUp(_session.Root, x, y);
        if (res.ClickedNode is not null)
        {
            _session.DispatchClick(res.ClickedNode);
            RequestRepaint();
            return true;
        }
        if (res.PaintDirty || res.LayoutDirty)
        {
            _session.MarkPaintDirty(alsoLayout: res.LayoutDirty);
            RequestRepaint();
            return true;
        }
        return false;
    }

    public bool OnWheel(float x, float y, float deltaY)
    {
        var scrollable = HitTester.HitTestScrollable(_session.Root, x, y);
        if (scrollable is null) return false;
        if (_session.ApplyScroll(scrollable, deltaY))
        {
            RequestRepaint();
            return true;
        }
        return false;
    }

    public bool OnKeyChar(char c)
    {
        if (char.IsControl(c))
            return false;

        var focused = _hitTester.FocusedNode;
        if (focused is { IsSelect: true } && focused.Options.Count > 0)
        {
            var ch = c.ToString();
            for (int i = 0; i < focused.Options.Count; i++)
            {
                if (focused.Options[i].Label.StartsWith(ch, StringComparison.OrdinalIgnoreCase))
                {
                    if (focused.IsDropdownOpen)
                    {
                        focused.HoveredOptionIndex = i;
                        _session.MarkPaintDirty();
                    }
                    else
                    {
                        _session.SelectDropdownOption(focused, focused.Options[i].Value);
                    }
                    RequestRepaint();
                    return true;
                }
            }
            return false;
        }

        if (focused is not { IsTextEditable: true })
            return false;

        if (focused.IsNumberInput && !(char.IsDigit(c) || c is '-' or '+' or '.'))
            return false;

        ReplaceSelectionOrInsert(focused, c.ToString());
        return true;
    }

    public bool OnKeyDown(HostKey key, bool ctrl = false, bool shift = false, bool alt = false)
    {
        if (key == HostKey.Escape && _session.CloseContextMenu())
        {
            RequestRepaint();
            return true;
        }

        if (key == HostKey.Tab)
        {
            if (_hitTester.CycleFocus(_session.Root, backwards: shift))
            {
                ResetCaretBlink();
                _session.MarkPaintDirty();
                RequestRepaint();
                return true;
            }
            return false;
        }

        var focused = _hitTester.FocusedNode;
        if (focused is { IsTextEditable: true })
        {
            var current = focused.Text ?? string.Empty;
            var idx = Math.Clamp(focused.CaretIndex, 0, current.Length);

            if (ctrl)
            {
                switch (key)
                {
                    case HostKey.Z:
                        if (shift ? _session.RedoInput(focused) : _session.UndoInput(focused)) { RequestRepaint(); return true; }
                        return false;
                    case HostKey.Y:
                        if (_session.RedoInput(focused)) { RequestRepaint(); return true; }
                        return false;
                    case HostKey.A:
                        focused.SelectionAnchor = 0;
                        focused.CaretIndex = current.Length;
                        ResetCaretBlink();
                        _session.MarkPaintDirty();
                        RequestRepaint();
                        return true;
                    case HostKey.C:
                        if (focused.HasSelection && !focused.IsPasswordInput && _setClipboard is not null)
                            _setClipboard(current.Substring(focused.SelectionStart, focused.SelectionEnd - focused.SelectionStart));
                        return true;
                    case HostKey.X:
                        if (focused.HasSelection && !focused.IsPasswordInput && _setClipboard is not null)
                        {
                            _setClipboard(current.Substring(focused.SelectionStart, focused.SelectionEnd - focused.SelectionStart));
                            ReplaceSelectionOrInsert(focused, string.Empty);
                        }
                        return true;
                    case HostKey.V:
                        var clip = _getClipboard?.Invoke();
                        if (!string.IsNullOrEmpty(clip))
                        {
                            var normalized = focused.IsTextArea
                                ? clip.Replace("\r\n", "\n").Replace('\r', '\n')
                                : clip.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
                            ReplaceSelectionOrInsert(focused, normalized);
                        }
                        return true;
                }
            }

            switch (key)
            {
                case HostKey.Backspace:
                    if (focused.HasSelection) ReplaceSelectionOrInsert(focused, string.Empty);
                    else if (idx > 0)
                    {
                        focused.CaretIndex = idx - 1;
                        focused.SelectionAnchor = idx - 1;
                        ResetCaretBlink();
                        _session.UpdateInputText(focused, current.Remove(idx - 1, 1));
                        RequestRepaint();
                    }
                    return true;
                case HostKey.Delete:
                    if (focused.HasSelection) ReplaceSelectionOrInsert(focused, string.Empty);
                    else if (idx < current.Length)
                    {
                        ResetCaretBlink();
                        _session.UpdateInputText(focused, current.Remove(idx, 1));
                        RequestRepaint();
                    }
                    return true;
                case HostKey.Left:
                    MoveCaret(focused, focused.HasSelection && !shift ? focused.SelectionStart : Math.Max(0, idx - 1), shift);
                    return true;
                case HostKey.Right:
                    MoveCaret(focused, focused.HasSelection && !shift ? focused.SelectionEnd : Math.Min(current.Length, idx + 1), shift);
                    return true;
                case HostKey.Up when focused.IsNumberInput:
                    if (_session.StepNumberInput(focused, 1)) RequestRepaint();
                    return true;
                case HostKey.Down when focused.IsNumberInput:
                    if (_session.StepNumberInput(focused, -1)) RequestRepaint();
                    return true;
                case HostKey.Home:
                    MoveCaret(focused, 0, shift);
                    return true;
                case HostKey.End:
                    MoveCaret(focused, current.Length, shift);
                    return true;
                case HostKey.Enter:
                    if (focused.IsTextArea && !ctrl) { ReplaceSelectionOrInsert(focused, "\n"); return true; }
                    ResetCaretBlink();
                    _session.DispatchSubmit(focused);
                    RequestRepaint();
                    return true;
                case HostKey.Escape:
                    if (_hitTester.ClearFocus()) { _session.MarkPaintDirty(); RequestRepaint(); }
                    return true;
            }
            return false;
        }

        if (focused is not null)
        {
            if (focused.IsSelect && focused.Options.Count > 0)
            {
                if (key == HostKey.Escape && focused.IsDropdownOpen)
                {
                    focused.IsDropdownOpen = false;
                    focused.HoveredOptionIndex = -1;
                    _session.MarkPaintDirty();
                    RequestRepaint();
                    return true;
                }
                if (key is HostKey.Down or HostKey.Up)
                {
                    if (!focused.IsDropdownOpen)
                    {
                        focused.IsDropdownOpen = true;
                        focused.HoveredOptionIndex = 0;
                    }
                    else
                    {
                        var delta = key == HostKey.Down ? 1 : -1;
                        focused.HoveredOptionIndex = (focused.HoveredOptionIndex + delta + focused.Options.Count) % focused.Options.Count;
                    }
                    _session.MarkPaintDirty();
                    RequestRepaint();
                    return true;
                }
                if (key == HostKey.Enter && focused.IsDropdownOpen && focused.HoveredOptionIndex >= 0 && focused.HoveredOptionIndex < focused.Options.Count)
                {
                    _session.SelectDropdownOption(focused, focused.Options[focused.HoveredOptionIndex].Value);
                    RequestRepaint();
                    return true;
                }
            }

            if (focused.IsRadioGroup && focused.Options.Count > 0 && key is HostKey.Left or HostKey.Right or HostKey.Up or HostKey.Down)
            {
                var cur = -1;
                for (int i = 0; i < focused.Options.Count; i++)
                    if (string.Equals(focused.Options[i].Value, focused.Text, StringComparison.OrdinalIgnoreCase)) { cur = i; break; }
                var delta = key is HostKey.Right or HostKey.Down ? 1 : -1;
                var next = cur < 0 ? 0 : (cur + delta + focused.Options.Count) % focused.Options.Count;
                if (_session.SelectRadioOption(focused, focused.Options[next].Value)) RequestRepaint();
                return true;
            }

            if (focused.IsTabs && focused.Options.Count > 0 && key is HostKey.Left or HostKey.Right)
            {
                var cur = -1;
                for (int i = 0; i < focused.Options.Count; i++)
                    if (string.Equals(focused.Options[i].Value, focused.Text, StringComparison.OrdinalIgnoreCase)) { cur = i; break; }
                var delta = key == HostKey.Right ? 1 : -1;
                var next = cur < 0 ? 0 : (cur + delta + focused.Options.Count) % focused.Options.Count;
                if (_session.SelectTab(focused, focused.Options[next].Value)) RequestRepaint();
                return true;
            }

            if (focused.IsSlider && key is HostKey.Left or HostKey.Right)
            {
                var range = MathF.Max(0.0001f, focused.Max - focused.Min);
                var baseStep = focused.Step > 0f ? focused.Step : 1f;
                var step = shift ? baseStep * 10f : baseStep;
                var nextVal = focused.NumericValue + (key == HostKey.Right ? step : -step);
                if (_session.UpdateSliderValue(focused, Math.Clamp((nextVal - focused.Min) / range, 0f, 1f)))
                    RequestRepaint();
                return true;
            }

            if (key is HostKey.Enter or HostKey.Space)
            {
                _session.DispatchClick(focused);
                RequestRepaint();
                return true;
            }
        }

        if (key == HostKey.Escape)
        {
            var modal = HitTester.FindTopmostModal(_session.Root);
            if (modal is not null)
            {
                _session.DispatchCloseModal(modal);
                RequestRepaint();
                return true;
            }
        }
        else if (key == HostKey.F5)
        {
            _session.MarkTreeDirty();
            RequestRepaint();
            return true;
        }

        return false;
    }

    private void ReplaceSelectionOrInsert(UiNode input, string insert)
    {
        var current = input.Text ?? string.Empty;
        string updated;
        int nextCaret;

        if (input.HasSelection)
        {
            var s = Math.Clamp(input.SelectionStart, 0, current.Length);
            var e = Math.Clamp(input.SelectionEnd, 0, current.Length);
            updated = current.Remove(s, e - s).Insert(s, insert);
            nextCaret = s + insert.Length;
        }
        else
        {
            var idx = Math.Clamp(input.CaretIndex, 0, current.Length);
            updated = current.Insert(idx, insert);
            nextCaret = idx + insert.Length;
        }

        input.CaretIndex = nextCaret;
        input.SelectionAnchor = nextCaret;
        ResetCaretBlink();
        _session.UpdateInputText(input, updated);
        RequestRepaint();
    }

    private void MoveCaret(UiNode input, int nextIndex, bool extendSelection)
    {
        input.CaretIndex = nextIndex;
        if (!extendSelection) input.SelectionAnchor = nextIndex;
        ResetCaretBlink();
        _session.MarkPaintDirty();
        RequestRepaint();
    }

    private void ResetCaretBlink()
    {
        _caretBlinkTimer = 0;
        _caretVisible = true;
    }

    private void RequestRepaint()
    {
        _needsRepaint = true;
        RepaintRequested?.Invoke();
    }

    private void OnSessionInvalidated() => RequestRepaint();

    private void OnSessionFocusChanged(UiNode? node)
    {
        _hitTester.SetFocus(node);
        RequestRepaint();
    }

    public void Dispose()
    {
        _session.Invalidated -= OnSessionInvalidated;
        _session.FocusChanged -= OnSessionFocusChanged;
        _renderer.Dispose();
        _textMeasurer.Dispose();
    }
}
