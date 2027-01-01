using JsonSharp.Core;
using JsonSharp.Skia;
using SkiaSharp;

namespace JsonSharp.Web;

/// <summary>
/// Browser / WebAssembly HTML5 <c>&lt;canvas&gt;</c> host bridge for <see cref="UiSession"/>.
/// Renders RGBA8888 frames directly for <c>ImageData</c> / <c>putImageData</c> and maps DOM pointer, wheel, and keyboard events.
/// </summary>
public sealed class WebCanvasHost : IDisposable
{
    private readonly SkiaHostController _controller;

    public event Action? FrameInvalidated;

    public UiSession Session => _controller.Session;
    public bool NeedsRepaint => _controller.NeedsRepaint;

    /// <summary>CSS cursor value (<c>"default"</c>, <c>"pointer"</c>, or <c>"text"</c>) for the current hover target.</summary>
    public string CssCursor => _controller.PreferredCursor switch
    {
        HostCursor.Hand => "pointer",
        HostCursor.IBeam => "text",
        _ => "default"
    };

    public WebCanvasHost(
        UiSession session,
        Func<string?>? getClipboard = null,
        Action<string>? setClipboard = null)
    {
        _controller = new SkiaHostController(session, getClipboard, setClipboard);
        _controller.RepaintRequested += () => FrameInvalidated?.Invoke();
    }

    public WebCanvasHost RegisterWidget(string typeName, ICustomSkiaWidget widget)
    {
        _controller.RegisterWidget(typeName, widget);
        return this;
    }

    /// <summary>Renders an RGBA8888 pixel frame sized <paramref name="pixelWidth"/>×<paramref name="pixelHeight"/> for HTML5 <c>ImageData</c>.</summary>
    public byte[] RenderFrameRgba(int pixelWidth, int pixelHeight, float devicePixelRatio = 1f, double deltaSeconds = 0.016) =>
        _controller.RenderPixelBuffer(pixelWidth, pixelHeight, SKColorType.Rgba8888, devicePixelRatio, deltaSeconds);

    /// <summary>Renders a PNG-encoded frame (useful for lightweight WebView or Blazor data-URI bridges).</summary>
    public byte[] RenderFramePng(int pixelWidth, int pixelHeight, float devicePixelRatio = 1f, double deltaSeconds = 0.016)
    {
        pixelWidth = Math.Max(1, pixelWidth);
        pixelHeight = Math.Max(1, pixelHeight);
        devicePixelRatio = MathF.Max(0.25f, devicePixelRatio);

        using var surface = SKSurface.Create(new SKImageInfo(pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        _controller.RenderToCanvas(surface.Canvas, pixelWidth / devicePixelRatio, pixelHeight / devicePixelRatio, devicePixelRatio, deltaSeconds);
        using var img = surface.Snapshot();
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public bool OnPointerMove(float clientX, float clientY) => _controller.OnPointerMove(clientX, clientY);
    public bool OnPointerDown(float clientX, float clientY, int domButton = 0) => _controller.OnPointerDown(clientX, clientY, rightButton: domButton == 2);
    public bool OnPointerUp(float clientX, float clientY) => _controller.OnPointerUp(clientX, clientY);
    public bool OnWheel(float clientX, float clientY, float deltaY) => _controller.OnWheel(clientX, clientY, deltaY);

    /// <summary>Maps a browser DOM <c>KeyboardEvent.key</c> string and modifier flags into JsonSharp input handling.</summary>
    public bool OnDomKeyDown(string domKey, bool ctrl = false, bool shift = false, bool alt = false)
    {
        if (string.IsNullOrEmpty(domKey))
            return false;

        var mapped = MapDomKey(domKey);
        if (mapped != HostKey.Unknown && _controller.OnKeyDown(mapped, ctrl, shift, alt))
            return true;

        if (!ctrl && !alt && domKey.Length == 1)
            return _controller.OnKeyChar(domKey[0]);

        return false;
    }

    private static HostKey MapDomKey(string domKey) => domKey switch
    {
        "Tab" => HostKey.Tab,
        "Enter" => HostKey.Enter,
        "Escape" => HostKey.Escape,
        " " => HostKey.Space,
        "Backspace" => HostKey.Backspace,
        "Delete" => HostKey.Delete,
        "ArrowLeft" => HostKey.Left,
        "ArrowRight" => HostKey.Right,
        "ArrowUp" => HostKey.Up,
        "ArrowDown" => HostKey.Down,
        "Home" => HostKey.Home,
        "End" => HostKey.End,
        "a" or "A" => HostKey.A,
        "c" or "C" => HostKey.C,
        "v" or "V" => HostKey.V,
        "x" or "X" => HostKey.X,
        "y" or "Y" => HostKey.Y,
        "z" or "Z" => HostKey.Z,
        "F5" => HostKey.F5,
        _ => HostKey.Unknown
    };

    /// <summary>Minimal browser JS snippet to attach an HTML5 <c>&lt;canvas&gt;</c> to <see cref="WebCanvasHost"/> via Blazor/WASM JSInterop.</summary>
    public const string CanvasBridgeJs = """
export function attachJsonSharpCanvas(canvas, dotnetRef) {
  const ctx = canvas.getContext('2d');
  const dpr = window.devicePixelRatio || 1;
  let last = performance.now();
  function draw(now) {
    const dt = (now - last) / 1000; last = now;
    const w = Math.max(1, Math.floor(canvas.clientWidth * dpr));
    const h = Math.max(1, Math.floor(canvas.clientHeight * dpr));
    if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; }
    const rgba = dotnetRef.invokeMethod('RenderFrameRgba', w, h, dpr, dt);
    if (rgba && rgba.length === w * h * 4) {
      ctx.putImageData(new ImageData(new Uint8ClampedArray(rgba), w, h), 0, 0);
    }
    requestAnimationFrame(draw);
  }
  canvas.addEventListener('pointermove', e => { const r = canvas.getBoundingClientRect(); dotnetRef.invokeMethod('OnPointerMove', e.clientX - r.left, e.clientY - r.top); });
  canvas.addEventListener('pointerdown', e => { const r = canvas.getBoundingClientRect(); canvas.focus(); dotnetRef.invokeMethod('OnPointerDown', e.clientX - r.left, e.clientY - r.top, e.button); });
  canvas.addEventListener('pointerup', e => { const r = canvas.getBoundingClientRect(); dotnetRef.invokeMethod('OnPointerUp', e.clientX - r.left, e.clientY - r.top); });
  canvas.addEventListener('wheel', e => { const r = canvas.getBoundingClientRect(); dotnetRef.invokeMethod('OnWheel', e.clientX - r.left, e.clientY - r.top, e.deltaY); }, { passive: true });
  canvas.addEventListener('keydown', e => { if (dotnetRef.invokeMethod('OnDomKeyDown', e.key, e.ctrlKey || e.metaKey, e.shiftKey, e.altKey)) e.preventDefault(); });
  requestAnimationFrame(draw);
}
""";

    public void Dispose() => _controller.Dispose();
}
