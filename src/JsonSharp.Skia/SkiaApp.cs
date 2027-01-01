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
    private readonly HitTester _hitTester = new();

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

    public SkiaApp(UiSession session, SkiaWindowOptions? options = null)
    {
        _session = session;
        _options = options ?? new SkiaWindowOptions();
        _renderer = new SkiaRenderer(_textMeasurer) { BaseDirectory = session.BaseDirectory };
        _session.SetTextMeasurer(_textMeasurer);
        _session.Invalidated += () => _forceRepaint = true;
    }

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

        if (animating)
            _forceRepaint = true;

        if (_hitTester.FocusedNode is not null)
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

        if (!sessionUpdated && !_forceRepaint)
            return;

        _forceRepaint = false;

        var canvas = _surface.Canvas;
        canvas.Save();
        var scaleX = fbSize.X / (float)winSize.X;
        var scaleY = fbSize.Y / (float)winSize.Y;
        canvas.Scale(scaleX, scaleY);

        _renderer.Render(canvas, _session.Root, logicalViewport, _session.LastError, _caretVisible);

        canvas.Restore();
        canvas.Flush();
        _grContext.Flush();
        _window.SwapBuffers();
    }

    private void OnMouseMove(IMouse mouse, Vector2 position)
    {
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
        if (button != MouseButton.Left) return;
        var res = _hitTester.OnPointerDown(_session.Root, mouse.Position.X, mouse.Position.Y);
        ResetCaretBlink();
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

    private static void UpdateCursor(IMouse mouse, UiNode? hovered)
    {
        try
        {
            if (hovered is null)
                mouse.Cursor.StandardCursor = StandardCursor.Arrow;
            else if (hovered.IsFocusable)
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
        if (focused is null || char.IsControl(c))
            return;

        var current = focused.Text ?? string.Empty;
        var idx = Math.Clamp(focused.CaretIndex, 0, current.Length);
        var updated = current.Insert(idx, c.ToString());
        focused.CaretIndex = idx + 1;
        ResetCaretBlink();
        _session.UpdateInputText(focused, updated);
        _forceRepaint = true;
    }

    private void OnKeyDown(IKeyboard keyboard, Key key, int scancode)
    {
        var focused = _hitTester.FocusedNode;
        if (focused is not null)
        {
            var current = focused.Text ?? string.Empty;
            var idx = Math.Clamp(focused.CaretIndex, 0, current.Length);

            switch (key)
            {
                case Key.Backspace when idx > 0:
                    focused.CaretIndex = idx - 1;
                    ResetCaretBlink();
                    _session.UpdateInputText(focused, current.Remove(idx - 1, 1));
                    _forceRepaint = true;
                    return;

                case Key.Delete when idx < current.Length:
                    ResetCaretBlink();
                    _session.UpdateInputText(focused, current.Remove(idx, 1));
                    _forceRepaint = true;
                    return;

                case Key.Left:
                    focused.CaretIndex = Math.Max(0, idx - 1);
                    ResetCaretBlink();
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                    return;

                case Key.Right:
                    focused.CaretIndex = Math.Min(current.Length, idx + 1);
                    ResetCaretBlink();
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                    return;

                case Key.Home:
                    focused.CaretIndex = 0;
                    ResetCaretBlink();
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
                    return;

                case Key.End:
                    focused.CaretIndex = current.Length;
                    ResetCaretBlink();
                    _session.MarkPaintDirty();
                    _forceRepaint = true;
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
