using System.Numerics;
using System.Runtime.InteropServices;
using JsonSharp.Core;
using JsonSharp.Core.Layout;
using Silk.NET.Core.Loader;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using SkiaSharp;

namespace JsonSharp.Skia;

public sealed class SkiaWindowOptions
{
    public string Title { get; init; } = "JsonSharp";
    public int Width { get; init; } = 900;
    public int Height { get; init; } = 640;
    public bool VSync { get; init; } = true;
}

public sealed class SkiaApp : IDisposable
{
    private readonly UiSession _session;
    private readonly SkiaWindowOptions _options;
    private readonly SkiaTextMeasurer _textMeasurer = new();
    private readonly SkiaRenderer _renderer;
    private readonly HitTester _hitTester;

    private IWindow? _window;
    private GL? _gl;
    private IInputContext? _input;
    private GRGlInterface? _glInterface;
    private GRContext? _grContext;
    private GRBackendRenderTarget? _renderTarget;
    private SKSurface? _surface;
    private bool _forceRepaint = true;
    private double _caretBlinkTimer;
    private bool _caretVisible = true;
    private UiNode? _dragCandidate;
    private float _dragOriginX;
    private float _dragOriginY;
    private UiNode? _tooltipCandidate;
    private double _tooltipDwellSeconds;
    private float _lastMouseX;
    private float _lastMouseY;

    public SkiaApp(UiSession session, SkiaWindowOptions? options = null)
    {
        _session = session;
        _options = options ?? new SkiaWindowOptions();
        _renderer = new SkiaRenderer(_textMeasurer) { BaseDirectory = session.BaseDirectory };
        _hitTester = new HitTester(_textMeasurer);
        _session.SetTextMeasurer(_textMeasurer);
        _session.Invalidated += () => _forceRepaint = true;
        _session.FocusChanged += node =>
        {
            _hitTester.SetFocus(node);
            _forceRepaint = true;
        };
    }

    public SkiaApp RegisterWidget(string typeName, ICustomSkiaWidget widget)
    {
        _renderer.RegisterWidget(typeName, widget);
        _session.Components.RegisterBuiltIn(typeName, $"Custom user-drawn Skia widget '{typeName}'.", false, ["style"]);
        return this;
    }

    public SkiaApp RegisterWidget(string typeName, Action<CustomWidgetRenderContext> draw) =>
        RegisterWidget(typeName, new DelegateSkiaWidget(draw));

    private static bool _nativeResolverRegistered;

    private static void EnsureNativeLibraryResolver()
    {
        if (_nativeResolverRegistered) return;
        _nativeResolverRegistered = true;

        if (PathResolver.Default is not DefaultPathResolver resolver)
            return;

        var arch = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            _ => "x64"
        };

        var rids = new List<string>();
        if (OperatingSystem.IsLinux())
            rids.AddRange([$"linux-{arch}", "linux", "unix"]);
        else if (OperatingSystem.IsWindows())
            rids.AddRange([$"win-{arch}", "win"]);
        else if (OperatingSystem.IsMacOS())
            rids.AddRange([$"osx-{arch}", "osx"]);

        resolver.Resolvers.Insert(0, name =>
        {
            var candidates = new List<string>();
            var baseDir = AppContext.BaseDirectory;
            foreach (var rid in rids)
            {
                var nativeDir = Path.Combine(baseDir, "runtimes", rid, "native");
                if (!Directory.Exists(nativeDir))
                    continue;

                var exact = Path.Combine(nativeDir, name);
                if (File.Exists(exact))
                    candidates.Add(exact);

                var fileNameOnly = Path.GetFileName(name);
                if (!string.Equals(fileNameOnly, name, StringComparison.Ordinal))
                {
                    var byName = Path.Combine(nativeDir, fileNameOnly);
                    if (File.Exists(byName))
                        candidates.Add(byName);
                }

                // Handle versioned Linux .so names like "libglfw.so.3.3" -> "libglfw.so.3"
                if (OperatingSystem.IsLinux() && fileNameOnly.Contains(".so", StringComparison.Ordinal))
                {
                    var stem = fileNameOnly[..(fileNameOnly.IndexOf(".so", StringComparison.Ordinal) + 3)];
                    foreach (var file in Directory.EnumerateFiles(nativeDir, stem + "*"))
                    {
                        if (!candidates.Contains(file))
                            candidates.Add(file);
                    }
                }
            }
            return candidates;
        });

        // Also register DllImportResolver for Silk.NET assemblies in case P/Invoke bypasses PathResolver.
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (asm.GetName().Name?.StartsWith("Silk.NET", StringComparison.OrdinalIgnoreCase) == true)
            {
                TryRegisterDllImportResolver(asm, rids);
            }
        }
    }

    private static void TryRegisterDllImportResolver(System.Reflection.Assembly asm, List<string> rids)
    {
        try
        {
            NativeLibrary.SetDllImportResolver(asm, (libraryName, _, _) =>
            {
                var baseDir = AppContext.BaseDirectory;
                foreach (var rid in rids)
                {
                    var nativeDir = Path.Combine(baseDir, "runtimes", rid, "native");
                    if (!Directory.Exists(nativeDir))
                        continue;

                    var direct = Path.Combine(nativeDir, libraryName);
                    if (File.Exists(direct) && NativeLibrary.TryLoad(direct, out var h1))
                        return h1;

                    if (OperatingSystem.IsLinux())
                    {
                        var prefix = libraryName.StartsWith("lib", StringComparison.Ordinal) ? libraryName : "lib" + libraryName;
                        var soIdx = prefix.IndexOf(".so", StringComparison.Ordinal);
                        var stem = soIdx >= 0 ? prefix[..(soIdx + 3)] : prefix + ".so";
                        foreach (var file in Directory.EnumerateFiles(nativeDir, stem + "*"))
                        {
                            if (NativeLibrary.TryLoad(file, out var h2))
                                return h2;
                        }
                    }
                }
                return IntPtr.Zero;
            });
        }
        catch (InvalidOperationException)
        {
            // Resolver already registered for this assembly
        }
    }

    public void Run()
    {
        EnsureNativeLibraryResolver();

        var winOptions = WindowOptions.Default;
        winOptions.Title = _options.Title;
        winOptions.Size = new Vector2D<int>(_options.Width, _options.Height);
        winOptions.VSync = _options.VSync;
        winOptions.FramesPerSecond = 60;
        winOptions.UpdatesPerSecond = 60;
        winOptions.ShouldSwapAutomatically = false;
        winOptions.PreferredStencilBufferBits = 8;
        winOptions.PreferredBitDepth = new Vector4D<int>(8, 8, 8, 8);

        _window = Window.Create(winOptions);
        _window.Load += OnLoad;
        _window.FramebufferResize += OnFramebufferResize;
        _window.Render += OnRender;
        _window.Closing += OnClosing;

        _window.Run();
    }

    private void OnLoad()
    {
        if (_window is null) return;

        _gl = GL.GetApi(_window);
        _glInterface = GRGlInterface.Create(name =>
            _window.GLContext is not null && _window.GLContext.TryGetProcAddress(name, out var addr)
                ? addr
                : IntPtr.Zero);

        if (_glInterface is null)
            throw new InvalidOperationException("Failed to create SkiaSharp GRGlInterface from Silk.NET OpenGL context.");

        _grContext = GRContext.CreateGl(_glInterface)
            ?? throw new InvalidOperationException("Failed to create SkiaSharp GRContext.");

        RecreateSurface(_window.FramebufferSize);

        _input = _window.CreateInput();
        foreach (var mouse in _input.Mice)
        {
            mouse.MouseMove += OnMouseMove;
            mouse.MouseDown += OnMouseDown;
            mouse.MouseUp += OnMouseUp;
            mouse.Scroll += OnMouseScroll;
        }

        foreach (var kb in _input.Keyboards)
        {
            kb.KeyDown += OnKeyDown;
            kb.KeyChar += OnKeyChar;
        }

        _forceRepaint = true;
    }

    private void OnFramebufferResize(Vector2D<int> newSize)
    {
        if (newSize.X <= 0 || newSize.Y <= 0)
            return;

        RecreateSurface(newSize);
        _session.MarkPaintDirty(alsoLayout: true);
        _forceRepaint = true;
    }

    private void RecreateSurface(Vector2D<int> fbSize)
    {
        _surface?.Dispose();
        _renderTarget?.Dispose();

        if (_gl is null || _grContext is null || fbSize.X <= 0 || fbSize.Y <= 0)
            return;

        _gl.Viewport(0, 0, (uint)fbSize.X, (uint)fbSize.Y);
        _gl.GetInteger(GLEnum.FramebufferBinding, out int framebuffer);
        _gl.GetInteger(GLEnum.Samples, out int samples);
        const int stencilBits = 8;

        var glInfo = new GRGlFramebufferInfo((uint)framebuffer, (uint)SizedInternalFormat.Rgba8);
        _renderTarget = new GRBackendRenderTarget(fbSize.X, fbSize.Y, samples, stencilBits, glInfo);
        _surface = SKSurface.Create(_grContext, _renderTarget, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888);
    }

    private void OnRender(double delta)
    {
        if (_window is null || _surface is null || _grContext is null)
            return;

        var winSize = _window.Size;
        var fbSize = _window.FramebufferSize;
        if (winSize.X <= 0 || winSize.Y <= 0 || fbSize.X <= 0 || fbSize.Y <= 0)
            return;

        var logicalViewport = new Size(winSize.X, winSize.Y);
        var animating = _session.TickAnimations((float)Math.Clamp(delta, 0.0, 0.1));
        var sessionUpdated = _session.Update(logicalViewport);

        if (animating || _session.Toasts.HasActiveToasts)
            _forceRepaint = true;

        if (_hitTester.FocusedNode is { IsTextInput: true })
        {
            _caretBlinkTimer += delta;
            if (_caretBlinkTimer >= 0.53)
            {
                _caretBlinkTimer = 0;
                _caretVisible = !_caretVisible;
                _forceRepaint = true;
            }
        }
        else
        {
            _caretBlinkTimer = 0;
            _caretVisible = true;
        }

        if (_tooltipCandidate is not null && _session.ActiveDrag is null && _session.ActiveContextMenu is null)
        {
            _tooltipDwellSeconds += delta;
            if (_tooltipDwellSeconds >= 0.42 && _session.ActiveTooltip is null && !string.IsNullOrWhiteSpace(_tooltipCandidate.Tooltip))
            {
                _session.ActiveTooltip = new JsonSharp.Core.Markup.ActiveTooltipState
                {
                    Text = _tooltipCandidate.Tooltip!,
                    AnchorX = _lastMouseX,
                    AnchorY = _lastMouseY
                };
                _forceRepaint = true;
            }
        }

        if (!sessionUpdated && !_forceRepaint)
            return;

        _forceRepaint = false;

        var canvas = _surface.Canvas;
        canvas.Save();
        var scaleX = fbSize.X / (float)winSize.X;
        var scaleY = fbSize.Y / (float)winSize.Y;
        canvas.Scale(scaleX, scaleY);

        _renderer.Render(
            canvas,
            _session.Root,
            logicalViewport,
            _session.LastError,
            _caretVisible,
            _session.Toasts.Snapshot(),
            _session.ActiveContextMenu,
            _session.ActiveDrag,
            _session.ActiveTooltip);

        canvas.Restore();
        canvas.Flush();
        _grContext.Flush();
        _window.SwapBuffers();
    }

    private void OnMouseMove(IMouse mouse, Vector2 position)
    {
        _lastMouseX = position.X;
        _lastMouseY = position.Y;

        // Context menu hover takes priority when open
        if (_session.ActiveContextMenu is { } menu)
        {
            var nextIdx = HitTester.HitTestContextMenuItem(menu, position.X, position.Y);
            if (nextIdx != menu.HoveredIndex)
            {
                menu.HoveredIndex = nextIdx;
                _forceRepaint = true;
            }
            return;
        }

        // Drag-and-drop initiation & tracking
        if (_dragCandidate is not null)
        {
            var dx = position.X - _dragOriginX;
            var dy = position.Y - _dragOriginY;
            if (_session.ActiveDrag is null && (dx * dx + dy * dy) > 36f)
            {
                _session.ActiveDrag = new JsonSharp.Core.Markup.ActiveDragState
                {
                    SourceNode = _dragCandidate,
                    Payload = _dragCandidate.DragData ?? _dragCandidate.Key ?? _dragCandidate.NodeId,
                    PreviewLabel = ExtractDragLabel(_dragCandidate),
                    CursorX = position.X,
                    CursorY = position.Y
                };
                _session.ActiveTooltip = null;
                _tooltipCandidate = null;
            }

            if (_session.ActiveDrag is { } drag)
            {
                drag.CursorX = position.X;
                drag.CursorY = position.Y;
                var nextTarget = HitTester.HitTestDropTarget(_session.Root, position.X, position.Y, drag.SourceNode);
                if (!ReferenceEquals(drag.HoveredDropTarget, nextTarget))
                {
                    if (drag.HoveredDropTarget is not null)
                        drag.HoveredDropTarget.IsDropHovered = false;
                    drag.HoveredDropTarget = nextTarget;
                    if (drag.HoveredDropTarget is not null)
                        drag.HoveredDropTarget.IsDropHovered = true;
                }
                _forceRepaint = true;
                return;
            }
        }

        // Tooltip hover candidate tracking
        var tipNode = HitTester.HitTestTooltip(_session.Root, position.X, position.Y);
        if (!ReferenceEquals(tipNode, _tooltipCandidate))
        {
            _tooltipCandidate = tipNode;
            _tooltipDwellSeconds = 0;
            if (_session.ActiveTooltip is not null)
            {
                _session.ActiveTooltip = null;
                _forceRepaint = true;
            }
        }
        else if (_session.ActiveTooltip is not null)
        {
            _session.ActiveTooltip = null;
            _tooltipDwellSeconds = 0;
            _forceRepaint = true;
        }

        var res = _hitTester.OnPointerMove(_session.Root, position.X, position.Y);
        if (res.DraggedSlider is not null)
        {
            if (_session.UpdateSliderValue(res.DraggedSlider, res.SliderRatio))
                _forceRepaint = true;
            return;
        }

        UpdateCursor(mouse, _hitTester.HoveredNode);

        if (res.PaintDirty || res.LayoutDirty)
        {
            _session.MarkPaintDirty(alsoLayout: res.LayoutDirty);
            _forceRepaint = true;
        }
    }

    private void OnMouseDown(IMouse mouse, MouseButton button)
    {
        _session.ActiveTooltip = null;
        _tooltipDwellSeconds = 0;

        if (button == MouseButton.Right)
        {
            _session.CloseContextMenu();
            var owner = HitTester.HitTestContextMenuOwner(_session.Root, mouse.Position.X, mouse.Position.Y);
            if (owner is not null)
            {
                _session.OpenContextMenu(owner, mouse.Position.X, mouse.Position.Y);
                _forceRepaint = true;
            }
            return;
        }

        if (button != MouseButton.Left) return;

        if (_session.ActiveContextMenu is { } menu)
        {
            var idx = HitTester.HitTestContextMenuItem(menu, mouse.Position.X, mouse.Position.Y);
            if (idx >= 0)
                _session.DispatchContextMenuItem(idx);
            else
                _session.CloseContextMenu();
            _forceRepaint = true;
            return;
        }

        _dragCandidate = HitTester.HitTestDraggable(_session.Root, mouse.Position.X, mouse.Position.Y);
        _dragOriginX = mouse.Position.X;
        _dragOriginY = mouse.Position.Y;

        var res = _hitTester.OnPointerDown(_session.Root, mouse.Position.X, mouse.Position.Y);
        ResetCaretBlink();
        if (res.SelectedDropdown is not null && res.SelectedOptionValue is not null)
        {
            _session.SelectDropdownOption(res.SelectedDropdown, res.SelectedOptionValue);
            _forceRepaint = true;
            return;
        }
        if (res.TableSortNode is not null && res.TableSortColumnKey is not null)
        {
            _session.DispatchTableSort(res.TableSortNode, res.TableSortColumnKey);
            _forceRepaint = true;
            return;
        }
        if (res.TableRowNode is not null && res.TableRowIndex >= 0)
        {
            _session.DispatchTableRowClick(res.TableRowNode, res.TableRowIndex);
            _forceRepaint = true;
            return;
        }
        if (res.DismissedModal is not null)
        {
            _session.DispatchCloseModal(res.DismissedModal);
            _forceRepaint = true;
            return;
        }
        if (res.DraggedSlider is not null)
        {
            _session.UpdateSliderValue(res.DraggedSlider, res.SliderRatio);
            _forceRepaint = true;
            return;
        }
        if (res.PaintDirty || res.LayoutDirty)
        {
            _session.MarkPaintDirty(alsoLayout: res.LayoutDirty);
            _forceRepaint = true;
        }
    }

    private void UpdateCursor(IMouse mouse, UiNode? hovered)
    {
        try
        {
            if (hovered is null)
            {
                var tbl = _hitTester.HoveredTable;
                var overInteractiveTable = tbl is not null &&
                    ((tbl.HoveredHeaderIndex >= 0 && tbl.HoveredHeaderIndex < tbl.TableColumns.Count && tbl.TableColumns[tbl.HoveredHeaderIndex].Sortable) ||
                     (tbl.HoveredRowIndex >= 0 && (!string.IsNullOrEmpty(tbl.OnRowClick) || tbl.CompiledOnRowClick is not null)));
                mouse.Cursor.StandardCursor = overInteractiveTable ? StandardCursor.Hand : StandardCursor.Arrow;
            }
            else if (hovered.IsTextInput)
                mouse.Cursor.StandardCursor = StandardCursor.IBeam;
            else if (hovered.IsInteractive)
                mouse.Cursor.StandardCursor = StandardCursor.Hand;
            else
                mouse.Cursor.StandardCursor = StandardCursor.Arrow;
        }
        catch
        {
            // Ignore on platforms where cursor switching is unsupported
        }
    }

    private void OnMouseUp(IMouse mouse, MouseButton button)
    {
        if (button != MouseButton.Left) return;

        if (_session.ActiveDrag is { } drag)
        {
            var target = drag.HoveredDropTarget;
            if (target is not null)
                target.IsDropHovered = false;
            _session.ActiveDrag = null;
            _dragCandidate = null;
            if (target is not null)
                _session.DispatchDrop(target, drag.Payload);
            _forceRepaint = true;
            return;
        }
        _dragCandidate = null;

        var res = _hitTester.OnPointerUp(_session.Root, mouse.Position.X, mouse.Position.Y);
        if (res.ClickedNode is not null)
        {
            _session.DispatchClick(res.ClickedNode);
            _forceRepaint = true;
        }
        else if (res.PaintDirty || res.LayoutDirty)
        {
            _session.MarkPaintDirty(alsoLayout: res.LayoutDirty);
            _forceRepaint = true;
        }
    }

    private void OnMouseScroll(IMouse mouse, ScrollWheel wheel)
    {
        var scrollable = HitTester.HitTestScrollable(_session.Root, mouse.Position.X, mouse.Position.Y);
        if (scrollable is null) return;

        if (_session.ApplyScroll(scrollable, -wheel.Y * 42f))
            _forceRepaint = true;
    }

    private void OnKeyChar(IKeyboard keyboard, char c)
    {
        var focused = _hitTester.FocusedNode;
        if (focused is not { IsTextInput: true } || char.IsControl(c))
            return;

        ReplaceSelectionOrInsert(focused, c.ToString());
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
        _forceRepaint = true;
    }

    private void OnKeyDown(IKeyboard keyboard, Key key, int scancode)
    {
        var shift = keyboard.IsKeyPressed(Key.ShiftLeft) || keyboard.IsKeyPressed(Key.ShiftRight);
        var alt = keyboard.IsKeyPressed(Key.AltLeft) || keyboard.IsKeyPressed(Key.AltRight);
        var ctrl = keyboard.IsKeyPressed(Key.ControlLeft) || keyboard.IsKeyPressed(Key.ControlRight) ||
                   keyboard.IsKeyPressed(Key.SuperLeft) || keyboard.IsKeyPressed(Key.SuperRight);

        if (key == Key.Escape && _session.CloseContextMenu())
        {
            _forceRepaint = true;
            return;
        }

        // Global shortcuts (Ctrl/Alt chords — preserve Ctrl+A/C/V/X inside focused TextInput)
        var isEditingInput = _hitTester.FocusedNode is { IsTextInput: true };
        var isTextEditChord = isEditingInput && ctrl && !shift && !alt && key is Key.A or Key.C or Key.V or Key.X;
        if ((ctrl || alt) && !isTextEditChord)
        {
            var chord = FormatShortcutChord(ctrl, shift, alt, key);
            if (!string.IsNullOrEmpty(chord) && _session.DispatchShortcut(chord))
            {
                _forceRepaint = true;
                return;
            }
        }

        // Global Tab / Shift+Tab focus cycling across all interactive controls
        if (key == Key.Tab)
        {
            if (_hitTester.CycleFocus(_session.Root, backwards: shift))
            {
                ResetCaretBlink();
                _session.MarkPaintDirty();
                _forceRepaint = true;
            }
            return;
        }

        var focused = _hitTester.FocusedNode;
        if (focused is { IsTextInput: true })
        {
            var current = focused.Text ?? string.Empty;
            var idx = Math.Clamp(focused.CaretIndex, 0, current.Length);

            if (ctrl)
            {
                switch (key)
                {
                    case Key.A:
                        focused.SelectionAnchor = 0;
                        focused.CaretIndex = current.Length;
                        ResetCaretBlink();
                        _session.MarkPaintDirty();
                        _forceRepaint = true;
                        return;

                    case Key.C:
                        if (focused.HasSelection)
                        {
                            var s = Math.Clamp(focused.SelectionStart, 0, current.Length);
                            var e = Math.Clamp(focused.SelectionEnd, 0, current.Length);
                            try { keyboard.ClipboardText = current.Substring(s, e - s); } catch { }
                        }
                        return;

                    case Key.X:
                        if (focused.HasSelection)
                        {
                            var s = Math.Clamp(focused.SelectionStart, 0, current.Length);
                            var e = Math.Clamp(focused.SelectionEnd, 0, current.Length);
                            try { keyboard.ClipboardText = current.Substring(s, e - s); } catch { }
                            ReplaceSelectionOrInsert(focused, string.Empty);
                        }
                        return;

                    case Key.V:
                        try
                        {
                            var clip = keyboard.ClipboardText;
                            if (!string.IsNullOrEmpty(clip))
                            {
                                var singleLine = clip.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
                                ReplaceSelectionOrInsert(focused, singleLine);
                            }
                        }
                        catch { }
                        return;
                }
            }

            switch (key)
            {
                case Key.Backspace:
                    if (focused.HasSelection)
                    {
                        ReplaceSelectionOrInsert(focused, string.Empty);
                    }
                    else if (idx > 0)
                    {
                        focused.CaretIndex = idx - 1;
                        focused.SelectionAnchor = idx - 1;
                        ResetCaretBlink();
                        _session.UpdateInputText(focused, current.Remove(idx - 1, 1));
                        _forceRepaint = true;
                    }
                    return;

                case Key.Delete:
                    if (focused.HasSelection)
                    {
                        ReplaceSelectionOrInsert(focused, string.Empty);
                    }
                    else if (idx < current.Length)
                    {
                        ResetCaretBlink();
                        _session.UpdateInputText(focused, current.Remove(idx, 1));
                        _forceRepaint = true;
                    }
                    return;

                case Key.Left:
                    MoveCaret(focused, focused.HasSelection && !shift ? focused.SelectionStart : Math.Max(0, idx - 1), shift);
                    return;

                case Key.Right:
                    MoveCaret(focused, focused.HasSelection && !shift ? focused.SelectionEnd : Math.Min(current.Length, idx + 1), shift);
                    return;

                case Key.Home:
                    MoveCaret(focused, 0, shift);
                    return;

                case Key.End:
                    MoveCaret(focused, current.Length, shift);
                    return;

                case Key.Enter:
                case Key.KeypadEnter:
                    ResetCaretBlink();
                    _session.DispatchSubmit(focused);
                    _forceRepaint = true;
                    return;

                case Key.Escape:
                    if (_hitTester.ClearFocus())
                    {
                        _session.MarkPaintDirty();
                        _forceRepaint = true;
                    }
                    return;
            }
            return;
        }

        // Keyboard activation for Tab-focused non-TextInput controls (Button, Toggle, Slider)
        if (focused is not null)
        {
            if (focused.IsSlider && key is Key.Left or Key.Right)
            {
                var range = MathF.Max(0.0001f, focused.Max - focused.Min);
                var step = focused.Step > 0f ? focused.Step : 1f;
                var nextVal = focused.NumericValue + (key == Key.Right ? step : -step);
                var ratio = Math.Clamp((nextVal - focused.Min) / range, 0f, 1f);
                if (_session.UpdateSliderValue(focused, ratio))
                    _forceRepaint = true;
                return;
            }

            if (key is Key.Enter or Key.KeypadEnter or Key.Space)
            {
                _session.DispatchClick(focused);
                _forceRepaint = true;
                return;
            }

            if (key == Key.Escape)
            {
                if (_hitTester.ClearFocus())
                {
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                }
                return;
            }
        }

        if (key == Key.Escape)
        {
            var modal = HitTester.FindTopmostModal(_session.Root);
            if (modal is not null)
            {
                _session.DispatchCloseModal(modal);
                _forceRepaint = true;
                return;
            }
            _window?.Close();
        }
        else if (key == Key.F5)
        {
            _session.MarkTreeDirty();
            _forceRepaint = true;
        }
    }

    private static string ExtractDragLabel(UiNode node)
    {
        if (!string.IsNullOrWhiteSpace(node.AriaLabel)) return node.AriaLabel!;
        if (!string.IsNullOrWhiteSpace(node.Label)) return node.Label!;
        if (!string.IsNullOrWhiteSpace(node.Text)) return node.Text!;
        foreach (var child in node.Children)
        {
            if (child.Type.Equals("Text", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(child.Text))
                return child.Text!;
        }
        return node.DragData ?? "Item";
    }

    private static string FormatShortcutChord(bool ctrl, bool shift, bool alt, Key key)
    {
        string? k = key switch
        {
            >= Key.A and <= Key.Z => key.ToString(),
            >= Key.Number0 and <= Key.Number9 => ((int)(key - Key.Number0)).ToString(),
            >= Key.F1 and <= Key.F12 => key.ToString(),
            Key.Slash => "/",
            Key.Space => "Space",
            Key.Enter or Key.KeypadEnter => "Enter",
            Key.Escape => "Escape",
            Key.Backspace => "Backspace",
            Key.Delete => "Delete",
            _ => null
        };
        if (k is null) return string.Empty;

        var parts = new List<string>(4);
        if (ctrl) parts.Add("Ctrl");
        if (shift) parts.Add("Shift");
        if (alt) parts.Add("Alt");
        parts.Add(k);
        return string.Join('+', parts);
    }

    private void MoveCaret(UiNode input, int nextIndex, bool extendSelection)
    {
        input.CaretIndex = nextIndex;
        if (!extendSelection)
            input.SelectionAnchor = nextIndex;
        ResetCaretBlink();
        _session.MarkPaintDirty();
        _forceRepaint = true;
    }

    private void ResetCaretBlink()
    {
        _caretBlinkTimer = 0;
        _caretVisible = true;
    }

    private void OnClosing()
    {
        Dispose();
    }

    public void Dispose()
    {
        _surface?.Dispose();
        _surface = null;
        _renderTarget?.Dispose();
        _renderTarget = null;
        _grContext?.Dispose();
        _grContext = null;
        _glInterface?.Dispose();
        _glInterface = null;
        _input?.Dispose();
        _input = null;
        _gl?.Dispose();
        _gl = null;
        _renderer.Dispose();
        _textMeasurer.Dispose();
    }
}
