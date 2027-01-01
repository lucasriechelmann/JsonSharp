using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using JsonSharp.Core;
using JsonSharp.Skia;
using SkiaSharp;

namespace JsonSharp.Wpf;

/// <summary>
/// Embeddable WPF <see cref="FrameworkElement"/> that hosts any <see cref="UiSession"/>
/// (JSONC <c>.jui.json</c> or pure C# Fluent UI Builder) inside an existing WPF Window or UserControl.
/// </summary>
public sealed class JsonSharpWpfHost : FrameworkElement, IDisposable
{
    public static readonly DependencyProperty SessionProperty = DependencyProperty.Register(
        nameof(Session),
        typeof(UiSession),
        typeof(JsonSharpWpfHost),
        new FrameworkPropertyMetadata(null, OnSessionChanged));

    private SkiaHostController? _controller;
    private WriteableBitmap? _bitmap;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrameSeconds;
    private bool _disposed;

    public UiSession? Session
    {
        get => (UiSession?)GetValue(SessionProperty);
        set => SetValue(SessionProperty, value);
    }

    public JsonSharpWpfHost()
    {
        Focusable = true;
        ClipToBounds = true;
        Loaded += (_, _) => CompositionTarget.Rendering += OnCompositionRendering;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnCompositionRendering;
    }

    public JsonSharpWpfHost RegisterWidget(string typeName, ICustomSkiaWidget widget)
    {
        _controller?.RegisterWidget(typeName, widget);
        return this;
    }

    private static void OnSessionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is JsonSharpWpfHost host)
            host.AttachSession(e.NewValue as UiSession);
    }

    private void AttachSession(UiSession? session)
    {
        _controller?.Dispose();
        _controller = null;

        if (session is null)
            return;

        _controller = new SkiaHostController(
            session,
            getClipboard: () => { try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { return null; } },
            setClipboard: txt => { try { Clipboard.SetText(txt); } catch { } });

        _controller.RepaintRequested += () => Dispatcher.BeginInvoke(InvalidateVisual);
        InvalidateVisual();
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        if (_controller is { NeedsRepaint: true })
            InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (_controller is null || ActualWidth <= 1 || ActualHeight <= 1)
            return;

        var dpi = VisualTreeHelper.GetDpi(this);
        var scaleX = (float)Math.Max(0.25, dpi.DpiScaleX);
        var pixelW = Math.Max(1, (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX));
        var pixelH = Math.Max(1, (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY));

        if (_bitmap is null || _bitmap.PixelWidth != pixelW || _bitmap.PixelHeight != pixelH)
        {
            _bitmap = new WriteableBitmap(pixelW, pixelH, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32, null);
        }

        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _lastFrameSeconds, 0.001, 0.1);
        _lastFrameSeconds = now;

        _bitmap.Lock();
        try
        {
            _controller.RenderToPointer(
                _bitmap.BackBuffer,
                pixelW,
                pixelH,
                _bitmap.BackBufferStride,
                SKColorType.Bgra8888,
                scaleX,
                dt);
            _bitmap.AddDirtyRect(new Int32Rect(0, 0, pixelW, pixelH));
        }
        finally
        {
            _bitmap.Unlock();
        }

        drawingContext.DrawImage(_bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_controller is null) return;
        var pos = e.GetPosition(this);
        _controller.OnPointerMove((float)pos.X, (float)pos.Y);
        Cursor = _controller.PreferredCursor switch
        {
            HostCursor.Hand => Cursors.Hand,
            HostCursor.IBeam => Cursors.IBeam,
            _ => Cursors.Arrow
        };
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_controller is null) return;
        var pos = e.GetPosition(this);
        if (_controller.OnPointerDown((float)pos.X, (float)pos.Y, rightButton: e.ChangedButton == MouseButton.Right))
            e.Handled = true;
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (_controller is null || e.ChangedButton != MouseButton.Left) return;
        var pos = e.GetPosition(this);
        if (_controller.OnPointerUp((float)pos.X, (float)pos.Y))
            e.Handled = true;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_controller is null) return;
        var pos = e.GetPosition(this);
        if (_controller.OnWheel((float)pos.X, (float)pos.Y, -e.Delta / 120f * 42f))
            e.Handled = true;
    }

    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);
        if (_controller is null || string.IsNullOrEmpty(e.Text)) return;
        foreach (var ch in e.Text)
        {
            if (_controller.OnKeyChar(ch))
                e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_controller is null) return;
        var mods = Keyboard.Modifiers;
        var hk = MapWpfKey(e.Key);
        if (hk != HostKey.Unknown &&
            _controller.OnKeyDown(hk, ctrl: (mods & ModifierKeys.Control) != 0, shift: (mods & ModifierKeys.Shift) != 0, alt: (mods & ModifierKeys.Alt) != 0))
        {
            e.Handled = true;
        }
    }

    private static HostKey MapWpfKey(Key key) => key switch
    {
        Key.Tab => HostKey.Tab,
        Key.Enter or Key.Return => HostKey.Enter,
        Key.Escape => HostKey.Escape,
        Key.Space => HostKey.Space,
        Key.Back => HostKey.Backspace,
        Key.Delete => HostKey.Delete,
        Key.Left => HostKey.Left,
        Key.Right => HostKey.Right,
        Key.Up => HostKey.Up,
        Key.Down => HostKey.Down,
        Key.Home => HostKey.Home,
        Key.End => HostKey.End,
        Key.A => HostKey.A,
        Key.C => HostKey.C,
        Key.V => HostKey.V,
        Key.X => HostKey.X,
        Key.Y => HostKey.Y,
        Key.Z => HostKey.Z,
        Key.F5 => HostKey.F5,
        _ => HostKey.Unknown
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CompositionTarget.Rendering -= OnCompositionRendering;
        _controller?.Dispose();
        _controller = null;
    }
}
