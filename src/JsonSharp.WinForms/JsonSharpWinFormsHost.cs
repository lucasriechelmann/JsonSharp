using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using JsonSharp.Core;
using JsonSharp.Skia;
using SkiaSharp;

namespace JsonSharp.WinForms;

/// <summary>
/// Embeddable Windows Forms <see cref="Control"/> that hosts any <see cref="UiSession"/>
/// (JSONC <c>.jui.json</c> or pure C# Fluent UI Builder) inside an existing WinForms Form or Panel.
/// </summary>
public sealed class JsonSharpWinFormsHost : Control
{
    private UiSession? _session;
    private SkiaHostController? _controller;
    private Bitmap? _backBuffer;
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrameSeconds;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public UiSession? Session
    {
        get => _session;
        set => AttachSession(value);
    }

    public JsonSharpWinFormsHost()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        TabStop = true;

        _frameTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _frameTimer.Tick += (_, _) =>
        {
            if (_controller is { NeedsRepaint: true } && !IsDisposed)
                Invalidate();
        };
        _frameTimer.Start();
    }

    public JsonSharpWinFormsHost RegisterWidget(string typeName, ICustomSkiaWidget widget)
    {
        _controller?.RegisterWidget(typeName, widget);
        return this;
    }

    private void AttachSession(UiSession? session)
    {
        _session = session;
        _controller?.Dispose();
        _controller = null;

        if (session is null)
            return;

        _controller = new SkiaHostController(
            session,
            getClipboard: () => { try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { return null; } },
            setClipboard: txt => { try { Clipboard.SetText(txt); } catch { } });

        _controller.RepaintRequested += () =>
        {
            if (!IsDisposed && IsHandleCreated)
                BeginInvoke(Invalidate);
        };
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_controller is null || ClientSize.Width <= 0 || ClientSize.Height <= 0)
            return;

        var w = ClientSize.Width;
        var h = ClientSize.Height;
        if (_backBuffer is null || _backBuffer.Width != w || _backBuffer.Height != h)
        {
            _backBuffer?.Dispose();
            _backBuffer = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        }

        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _lastFrameSeconds, 0.001, 0.1);
        _lastFrameSeconds = now;

        var dpiScale = MathF.Max(0.25f, DeviceDpi / 96f);
        var data = _backBuffer.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            _controller.RenderToPointer(data.Scan0, w, h, data.Stride, SKColorType.Bgra8888, dpiScale, dt);
        }
        finally
        {
            _backBuffer.UnlockBits(data);
        }

        e.Graphics.DrawImageUnscaled(_backBuffer, 0, 0);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        var code = keyData & Keys.KeyCode;
        return code is Keys.Tab or Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Enter or Keys.Escape
            || base.IsInputKey(keyData);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_controller is null) return;
        var dpi = MathF.Max(0.25f, DeviceDpi / 96f);
        _controller.OnPointerMove(e.X / dpi, e.Y / dpi);
        Cursor = _controller.PreferredCursor switch
        {
            HostCursor.Hand => Cursors.Hand,
            HostCursor.IBeam => Cursors.IBeam,
            _ => Cursors.Default
        };
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_controller is null) return;
        var dpi = MathF.Max(0.25f, DeviceDpi / 96f);
        _controller.OnPointerDown(e.X / dpi, e.Y / dpi, rightButton: e.Button == MouseButtons.Right);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_controller is null || e.Button != MouseButtons.Left) return;
        var dpi = MathF.Max(0.25f, DeviceDpi / 96f);
        _controller.OnPointerUp(e.X / dpi, e.Y / dpi);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_controller is null) return;
        var dpi = MathF.Max(0.25f, DeviceDpi / 96f);
        _controller.OnWheel(e.X / dpi, e.Y / dpi, -e.Delta / 120f * 42f);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (_controller is not null && _controller.OnKeyChar(e.KeyChar))
            e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_controller is null) return;
        var hk = MapWinFormsKey(e.KeyCode);
        if (hk != HostKey.Unknown && _controller.OnKeyDown(hk, ctrl: e.Control, shift: e.Shift, alt: e.Alt))
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private static HostKey MapWinFormsKey(Keys key) => key switch
    {
        Keys.Tab => HostKey.Tab,
        Keys.Enter => HostKey.Enter,
        Keys.Escape => HostKey.Escape,
        Keys.Space => HostKey.Space,
        Keys.Back => HostKey.Backspace,
        Keys.Delete => HostKey.Delete,
        Keys.Left => HostKey.Left,
        Keys.Right => HostKey.Right,
        Keys.Up => HostKey.Up,
        Keys.Down => HostKey.Down,
        Keys.Home => HostKey.Home,
        Keys.End => HostKey.End,
        Keys.A => HostKey.A,
        Keys.C => HostKey.C,
        Keys.V => HostKey.V,
        Keys.X => HostKey.X,
        Keys.Y => HostKey.Y,
        Keys.Z => HostKey.Z,
        Keys.F5 => HostKey.F5,
        _ => HostKey.Unknown
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _frameTimer.Stop();
            _frameTimer.Dispose();
            _backBuffer?.Dispose();
            _backBuffer = null;
            _controller?.Dispose();
            _controller = null;
        }
        base.Dispose(disposing);
    }
}
