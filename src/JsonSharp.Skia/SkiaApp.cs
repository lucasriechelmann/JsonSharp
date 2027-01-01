using System.Numerics;
using System.Runtime.InteropServices;
using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Skia.Platform;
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
    public int? MinWidth { get; init; }
    public int? MinHeight { get; init; }
    public int? MaxWidth { get; init; }
    public int? MaxHeight { get; init; }
    public bool Resizable { get; init; } = true;
    public bool StartMaximized { get; init; }
    public bool CenterOnScreen { get; init; } = true;
    public string? IconPath { get; init; }
    public bool VSync { get; init; } = true;

    /// <summary>Invoked when the user attempts to close the window; return <c>false</c> to cancel closing.</summary>
    public Func<bool>? OnClosing { get; init; }

    /// <summary>Invoked when the logical window size changes.</summary>
    public Action<int, int>? OnResize { get; init; }

    /// <summary>Invoked when the window gains or loses OS focus.</summary>
    public Action<bool>? OnFocusChanged { get; init; }
}

public sealed class SkiaApp : IDisposable, IWindowController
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
    private bool _isWindowFocused = true;
    private double _caretBlinkTimer;
    private bool _caretVisible = true;
    private UiNode? _dragCandidate;
    private float _dragOriginX;
    private float _dragOriginY;
    private UiNode? _tooltipCandidate;
    private double _tooltipDwellSeconds;
    private float _lastMouseX;
    private float _lastMouseY;

    public IWindowController WindowController => this;

    public string Title
    {
        get => _window?.Title ?? _options.Title;
        set { if (_window is not null) _window.Title = value; }
    }

    public int Width => _window?.Size.X ?? _options.Width;
    public int Height => _window?.Size.Y ?? _options.Height;
    public bool IsFocused => _isWindowFocused;

    public void SetSize(int width, int height)
    {
        if (_window is null) return;
        var w = ClampDim(width, _options.MinWidth, _options.MaxWidth);
        var h = ClampDim(height, _options.MinHeight, _options.MaxHeight);
        _window.Size = new Vector2D<int>(w, h);
    }

    public void Minimize() { if (_window is not null) _window.WindowState = WindowState.Minimized; }
    public void Maximize() { if (_window is not null) _window.WindowState = WindowState.Maximized; }
    public void Restore() { if (_window is not null) _window.WindowState = WindowState.Normal; }
    public void Center() { try { _window?.Center(); } catch { } }
    public void Close() => _window?.Close();

    private static int ClampDim(int val, int? min, int? max)
    {
        if (min.HasValue) val = Math.Max(min.Value, val);
        if (max.HasValue) val = Math.Min(max.Value, val);
        return Math.Max(64, val);
    }

    public SkiaApp(UiSession session, SkiaWindowOptions? options = null)
    {
        _session = session;
        _session.NativeDialogs ??= NativeFileDialogs.Default;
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
            var searchDirs = new List<string> { baseDir };
            foreach (var rid in rids)
            {
                var nativeDir = Path.Combine(baseDir, "runtimes", rid, "native");
                if (Directory.Exists(nativeDir))
                    searchDirs.Add(nativeDir);
            }

            foreach (var dir in searchDirs)
            {
                var exact = Path.Combine(dir, name);
                if (File.Exists(exact) && !candidates.Contains(exact))
                    candidates.Add(exact);

                var fileNameOnly = Path.GetFileName(name);
                if (!string.Equals(fileNameOnly, name, StringComparison.Ordinal))
                {
                    var byName = Path.Combine(dir, fileNameOnly);
                    if (File.Exists(byName) && !candidates.Contains(byName))
                        candidates.Add(byName);
                }

                // Handle versioned Linux .so names like "libglfw.so.3.3" -> "libglfw.so.3"
                if (OperatingSystem.IsLinux() && fileNameOnly.Contains(".so", StringComparison.Ordinal))
                {
                    var stem = fileNameOnly[..(fileNameOnly.IndexOf(".so", StringComparison.Ordinal) + 3)];
                    foreach (var file in Directory.EnumerateFiles(dir, stem + "*"))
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
                var searchDirs = new List<string> { baseDir };
                foreach (var rid in rids)
                {
                    var nativeDir = Path.Combine(baseDir, "runtimes", rid, "native");
                    if (Directory.Exists(nativeDir))
                        searchDirs.Add(nativeDir);
                }

                foreach (var dir in searchDirs)
                {
                    var direct = Path.Combine(dir, libraryName);
                    if (File.Exists(direct) && NativeLibrary.TryLoad(direct, out var h1))
                        return h1;

                    if (OperatingSystem.IsLinux())
                    {
                        var prefix = libraryName.StartsWith("lib", StringComparison.Ordinal) ? libraryName : "lib" + libraryName;
                        var soIdx = prefix.IndexOf(".so", StringComparison.Ordinal);
                        var stem = soIdx >= 0 ? prefix[..(soIdx + 3)] : prefix + ".so";
                        foreach (var file in Directory.EnumerateFiles(dir, stem + "*"))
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
        // Explicit registration required for NativeAOT / IL trimming (Silk.NET otherwise scans via reflection)
        Silk.NET.Windowing.Glfw.GlfwWindowing.RegisterPlatform();
        Silk.NET.Input.Glfw.GlfwInput.RegisterPlatform();
        EnsureNativeLibraryResolver();

        var winOptions = WindowOptions.Default;
        winOptions.Title = _options.Title;
        winOptions.Size = new Vector2D<int>(
            ClampDim(_options.Width, _options.MinWidth, _options.MaxWidth),
            ClampDim(_options.Height, _options.MinHeight, _options.MaxHeight));
        winOptions.WindowBorder = _options.Resizable ? WindowBorder.Resizable : WindowBorder.Fixed;
        winOptions.WindowState = _options.StartMaximized ? WindowState.Maximized : WindowState.Normal;
        winOptions.VSync = _options.VSync;
        winOptions.FramesPerSecond = 60;
        winOptions.UpdatesPerSecond = 60;
        winOptions.ShouldSwapAutomatically = false;
        winOptions.PreferredStencilBufferBits = 8;
        winOptions.PreferredBitDepth = new Vector4D<int>(8, 8, 8, 8);

        _window = Window.Create(winOptions);
        _window.Load += OnLoad;
        _window.Resize += OnWindowResize;
        _window.FramebufferResize += OnFramebufferResize;
        _window.FocusChanged += OnWindowFocusChanged;
        _window.Render += OnRender;
        _window.Closing += OnClosing;

        _window.Run();
    }

    private void OnWindowResize(Vector2D<int> newSize)
    {
        if (_window is null || newSize.X <= 0 || newSize.Y <= 0)
            return;

        var clampedW = ClampDim(newSize.X, _options.MinWidth, _options.MaxWidth);
        var clampedH = ClampDim(newSize.Y, _options.MinHeight, _options.MaxHeight);
        if (clampedW != newSize.X || clampedH != newSize.Y)
        {
            _window.Size = new Vector2D<int>(clampedW, clampedH);
            return;
        }

        _options.OnResize?.Invoke(newSize.X, newSize.Y);
    }

    private void OnWindowFocusChanged(bool focused)
    {
        _isWindowFocused = focused;
        _options.OnFocusChanged?.Invoke(focused);
    }

    private void TryApplyWindowIcon()
    {
        if (_window is null || string.IsNullOrWhiteSpace(_options.IconPath))
            return;

        try
        {
            SKBitmap? decoded = null;
            if (File.Exists(_options.IconPath))
            {
                decoded = SKBitmap.Decode(_options.IconPath);
            }
            else
            {
                using var stream = JsonSharp.Core.EmbeddedResources.OpenStream(System.Reflection.Assembly.GetEntryAssembly(), _options.IconPath);
                if (stream is not null)
                    decoded = SKBitmap.Decode(stream);
            }

            if (decoded is null) return;
            using (decoded)
            {
                using var rgba = new SKBitmap(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
                decoded.CopyTo(rgba, SKColorType.Rgba8888);
                var bytes = rgba.GetPixelSpan().ToArray();
                var icon = new Silk.NET.Core.RawImage(rgba.Width, rgba.Height, bytes);
                _window.SetWindowIcon(ref icon);
            }
        }
        catch
        {
            // Ignore invalid or unsupported icon formats
        }
    }

    private void OnLoad()
    {
        if (_window is null) return;

        if (_options.CenterOnScreen && !_options.StartMaximized)
            Center();
        TryApplyWindowIcon();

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
        if (_hitTester.SyncModalFocus(_session.Root))
            _forceRepaint = true;

        if (animating || _session.Toasts.HasActiveToasts)
            _forceRepaint = true;

        if (_hitTester.FocusedNode is { IsTextEditable: true })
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
        if (res.PasswordToggleNode is not null)
        {
            _session.TogglePasswordReveal(res.PasswordToggleNode);
            _forceRepaint = true;
            return;
        }
        if (res.NumberStepNode is not null && res.NumberStepDelta != 0)
        {
            _session.StepNumberInput(res.NumberStepNode, res.NumberStepDelta);
            _forceRepaint = true;
            return;
        }
        if (res.RadioNode is not null && res.RadioOptionValue is not null)
        {
            _session.SelectRadioOption(res.RadioNode, res.RadioOptionValue);
            _forceRepaint = true;
            return;
        }
        if (res.TabNode is not null && res.TabValue is not null)
        {
            _session.SelectTab(res.TabNode, res.TabValue);
            _forceRepaint = true;
            return;
        }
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
            else if (hovered.IsTextEditable)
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
        if (focused is { IsSelect: true } && !char.IsControl(c) && focused.Options.Count > 0)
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
                    _forceRepaint = true;
                    return;
                }
            }
            return;
        }

        if (focused is not { IsTextEditable: true } || char.IsControl(c))
            return;

        if (focused.IsNumberInput && !(char.IsDigit(c) || c is '-' or '+' or '.'))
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

        // Global shortcuts (Ctrl/Alt chords — preserve Ctrl+A/C/V/X/Z/Y inside focused text inputs)
        var isEditingInput = _hitTester.FocusedNode is { IsTextEditable: true };
        var isTextEditChord = isEditingInput && ctrl && !alt && key is Key.A or Key.C or Key.V or Key.X or Key.Z or Key.Y;
        if ((ctrl || alt) && !isTextEditChord)
        {
            var chord = FormatShortcutChord(ctrl, shift, alt, key);
            if (!string.IsNullOrEmpty(chord) && _session.DispatchShortcut(chord))
            {
                _forceRepaint = true;
                return;
            }
        }

        // Keyboard navigation when a right-click ContextMenu is open (Up/Down/Enter/Escape)
        if (_session.ActiveContextMenu is { } openMenu)
        {
            if (key == Key.Escape)
            {
                _session.CloseContextMenu();
                _forceRepaint = true;
                return;
            }
            if (key is Key.Down or Key.Up && openMenu.Items.Count > 0)
            {
                var step = key == Key.Down ? 1 : -1;
                var idx = openMenu.HoveredIndex;
                for (int tries = 0; tries < openMenu.Items.Count; tries++)
                {
                    idx = idx < 0
                        ? (step > 0 ? 0 : openMenu.Items.Count - 1)
                        : (idx + step + openMenu.Items.Count) % openMenu.Items.Count;
                    if (!openMenu.Items[idx].Separator)
                    {
                        openMenu.HoveredIndex = idx;
                        _session.MarkPaintDirty();
                        _forceRepaint = true;
                        break;
                    }
                }
                return;
            }
            if (key is Key.Enter or Key.KeypadEnter or Key.Space && openMenu.HoveredIndex >= 0)
            {
                _session.DispatchContextMenuItem(openMenu.HoveredIndex);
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
        if (focused is { IsTextEditable: true })
        {
            var current = focused.Text ?? string.Empty;
            var idx = Math.Clamp(focused.CaretIndex, 0, current.Length);

            if (ctrl)
            {
                switch (key)
                {
                    case Key.Z:
                        if (shift ? _session.RedoInput(focused) : _session.UndoInput(focused))
                            _forceRepaint = true;
                        return;

                    case Key.Y:
                        if (_session.RedoInput(focused))
                            _forceRepaint = true;
                        return;

                    case Key.A:
                        focused.SelectionAnchor = 0;
                        focused.CaretIndex = current.Length;
                        ResetCaretBlink();
                        _session.MarkPaintDirty();
                        _forceRepaint = true;
                        return;

                    case Key.C:
                        if (focused.HasSelection && !focused.IsPasswordInput)
                        {
                            var s = Math.Clamp(focused.SelectionStart, 0, current.Length);
                            var e = Math.Clamp(focused.SelectionEnd, 0, current.Length);
                            try { keyboard.ClipboardText = current.Substring(s, e - s); } catch { }
                        }
                        return;

                    case Key.X:
                        if (focused.HasSelection && !focused.IsPasswordInput)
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
                                var normalized = focused.IsTextArea
                                    ? clip.Replace("\r\n", "\n").Replace('\r', '\n')
                                    : clip.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
                                ReplaceSelectionOrInsert(focused, normalized);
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

                case Key.Up:
                    if (focused.IsNumberInput)
                    {
                        if (_session.StepNumberInput(focused, 1))
                            _forceRepaint = true;
                        return;
                    }
                    if (focused.IsTextArea)
                    {
                        var prevNl = current.LastIndexOf('\n', Math.Max(0, idx - 1));
                        if (prevNl >= 0)
                        {
                            var col = idx - prevNl - 1;
                            var prevLineStart = prevNl > 0 ? current.LastIndexOf('\n', prevNl - 1) + 1 : 0;
                            var prevLineLen = prevNl - prevLineStart;
                            MoveCaret(focused, prevLineStart + Math.Min(col, prevLineLen), shift);
                        }
                        return;
                    }
                    return;

                case Key.Down:
                    if (focused.IsNumberInput)
                    {
                        if (_session.StepNumberInput(focused, -1))
                            _forceRepaint = true;
                        return;
                    }
                    if (focused.IsTextArea)
                    {
                        var lineStart = idx > 0 ? current.LastIndexOf('\n', idx - 1) + 1 : 0;
                        var col = idx - lineStart;
                        var nextNl = current.IndexOf('\n', idx);
                        if (nextNl >= 0)
                        {
                            var afterNl = current.IndexOf('\n', nextNl + 1);
                            var nextLineEnd = afterNl < 0 ? current.Length : afterNl;
                            var nextLineLen = nextLineEnd - (nextNl + 1);
                            MoveCaret(focused, nextNl + 1 + Math.Min(col, nextLineLen), shift);
                        }
                        return;
                    }
                    return;

                case Key.Home:
                    MoveCaret(focused, 0, shift);
                    return;

                case Key.End:
                    MoveCaret(focused, current.Length, shift);
                    return;

                case Key.Enter:
                case Key.KeypadEnter:
                    if (focused.IsTextArea && !ctrl)
                    {
                        ReplaceSelectionOrInsert(focused, "\n");
                        return;
                    }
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

        // Keyboard activation for Tab-focused non-TextEditable controls (Button, Toggle, Checkbox, Slider, Select, Table, RadioGroup, Tabs)
        if (focused is not null)
        {
            if (focused.IsSelect && focused.Options.Count > 0)
            {
                if (key == Key.Escape && focused.IsDropdownOpen)
                {
                    focused.IsDropdownOpen = false;
                    focused.HoveredOptionIndex = -1;
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                    return;
                }
                if (key is Key.Down or Key.Up)
                {
                    if (!focused.IsDropdownOpen)
                    {
                        focused.IsDropdownOpen = true;
                        var cur = -1;
                        for (int i = 0; i < focused.Options.Count; i++)
                            if (string.Equals(focused.Options[i].Value, focused.Text, StringComparison.OrdinalIgnoreCase)) { cur = i; break; }
                        focused.HoveredOptionIndex = cur >= 0 ? cur : 0;
                    }
                    else
                    {
                        var delta = key == Key.Down ? 1 : -1;
                        var idx = focused.HoveredOptionIndex < 0 ? 0 : (focused.HoveredOptionIndex + delta + focused.Options.Count) % focused.Options.Count;
                        focused.HoveredOptionIndex = idx;
                    }
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                    return;
                }
                if (key is Key.Enter or Key.KeypadEnter && focused.IsDropdownOpen && focused.HoveredOptionIndex >= 0 && focused.HoveredOptionIndex < focused.Options.Count)
                {
                    _session.SelectDropdownOption(focused, focused.Options[focused.HoveredOptionIndex].Value);
                    _forceRepaint = true;
                    return;
                }
            }

            if (focused.IsTable && focused.TableItems.Count > 0)
            {
                if (key is Key.Down or Key.Up or Key.Home or Key.End)
                {
                    var count = focused.TableItems.Count;
                    var nextRow = key switch
                    {
                        Key.Home => 0,
                        Key.End => count - 1,
                        Key.Down => focused.HoveredRowIndex < 0 ? 0 : Math.Min(count - 1, focused.HoveredRowIndex + 1),
                        _ => focused.HoveredRowIndex <= 0 ? 0 : focused.HoveredRowIndex - 1
                    };
                    focused.HoveredRowIndex = nextRow;
                    var rowTop = nextRow * focused.ItemHeight;
                    var viewH = MathF.Max(1f, focused.Bounds.Height - focused.HeaderHeight);
                    if (rowTop < focused.ScrollOffsetY)
                        focused.ScrollOffsetY = rowTop;
                    else if (rowTop + focused.ItemHeight > focused.ScrollOffsetY + viewH)
                        focused.ScrollOffsetY = Math.Clamp(rowTop + focused.ItemHeight - viewH, 0f, focused.MaxScrollY);
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                    return;
                }
                if (key is Key.Enter or Key.KeypadEnter && focused.HoveredRowIndex >= 0 && focused.HoveredRowIndex < focused.TableItems.Count)
                {
                    _session.DispatchTableRowClick(focused, focused.HoveredRowIndex);
                    _forceRepaint = true;
                    return;
                }
            }

            if (focused.IsRadioGroup && focused.Options.Count > 0 && key is Key.Left or Key.Right or Key.Up or Key.Down)
            {
                var curIdx = -1;
                for (int i = 0; i < focused.Options.Count; i++)
                    if (string.Equals(focused.Options[i].Value, focused.Text, StringComparison.OrdinalIgnoreCase)) { curIdx = i; break; }
                var delta = key is Key.Right or Key.Down ? 1 : -1;
                var nextIdx = (curIdx < 0 ? 0 : (curIdx + delta + focused.Options.Count) % focused.Options.Count);
                if (_session.SelectRadioOption(focused, focused.Options[nextIdx].Value))
                    _forceRepaint = true;
                return;
            }

            if (focused.IsTabs && focused.Options.Count > 0 && key is Key.Left or Key.Right)
            {
                var curIdx = -1;
                for (int i = 0; i < focused.Options.Count; i++)
                    if (string.Equals(focused.Options[i].Value, focused.Text, StringComparison.OrdinalIgnoreCase)) { curIdx = i; break; }
                var delta = key == Key.Right ? 1 : -1;
                var nextIdx = (curIdx < 0 ? 0 : (curIdx + delta + focused.Options.Count) % focused.Options.Count);
                if (_session.SelectTab(focused, focused.Options[nextIdx].Value))
                    _forceRepaint = true;
                return;
            }

            if (focused.IsSelect && focused.Options.Count > 0)
            {
                if (key is Key.Down or Key.Up)
                {
                    if (!focused.IsDropdownOpen)
                    {
                        focused.IsDropdownOpen = true;
                        focused.HoveredOptionIndex = 0;
                        for (int i = 0; i < focused.Options.Count; i++)
                        {
                            if (string.Equals(focused.Options[i].Value, focused.Text, StringComparison.OrdinalIgnoreCase))
                            {
                                focused.HoveredOptionIndex = i;
                                break;
                            }
                        }
                    }
                    else
                    {
                        var delta = key == Key.Down ? 1 : -1;
                        focused.HoveredOptionIndex = focused.HoveredOptionIndex < 0
                            ? 0
                            : (focused.HoveredOptionIndex + delta + focused.Options.Count) % focused.Options.Count;
                    }
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                    return;
                }
                if (key is Key.Enter or Key.KeypadEnter or Key.Space && focused.IsDropdownOpen &&
                    focused.HoveredOptionIndex >= 0 && focused.HoveredOptionIndex < focused.Options.Count)
                {
                    _session.SelectDropdownOption(focused, focused.Options[focused.HoveredOptionIndex].Value);
                    _forceRepaint = true;
                    return;
                }
                if (key == Key.Escape && focused.IsDropdownOpen)
                {
                    focused.IsDropdownOpen = false;
                    focused.HoveredOptionIndex = -1;
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                    return;
                }
            }

            if (focused.IsSlider && key is Key.Left or Key.Right)
            {
                var range = MathF.Max(0.0001f, focused.Max - focused.Min);
                var baseStep = focused.Step > 0f ? focused.Step : 1f;
                var step = shift ? baseStep * 10f : baseStep;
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
        if (_options.OnClosing is not null && !_options.OnClosing())
        {
            if (_window is not null)
                _window.IsClosing = false;
            return;
        }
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
