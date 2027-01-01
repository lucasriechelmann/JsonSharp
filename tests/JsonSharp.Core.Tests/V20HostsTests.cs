using JsonSharp.Core;
using JsonSharp.Skia;
using JsonSharp.Web;
using SkiaSharp;
using static JsonSharp.Core.UI;

namespace JsonSharp.Core.Tests;

public sealed class V20HostsTests
{
    [Fact]
    public void SkiaHostController_RendersPixelBuffersAndHandlesPointerKeyboardAndClipboard()
    {
        int clicks = 0;
        string inputVal = "Hi";
        string? clip = "World";

        using var session = UiSession.FromBuilder(() =>
            Column(
                Button("Tap", () => clicks++).Id("tapBtn").Width(120).Height(40),
                TextInput(inputVal, v => inputVal = v).Id("webInput").Width(200).Height(36)
            ).Fill().Padding(10).Gap(10));

        using var controller = new SkiaHostController(
            session,
            getClipboard: () => clip,
            setClipboard: v => clip = v);

        // Render initial frame in BGRA8888 (WPF/WinForms format)
        var bgra = controller.RenderPixelBuffer(320, 200, SKColorType.Bgra8888);
        Assert.Equal(320 * 200 * 4, bgra.Length);

        // Hover & click button using computed bounds
        var btnBounds = session.FindById("tapBtn")!.Bounds;
        controller.OnPointerMove(btnBounds.X + 10, btnBounds.Y + 10);
        Assert.Equal(HostCursor.Hand, controller.PreferredCursor);

        controller.OnPointerDown(btnBounds.X + 10, btnBounds.Y + 10);
        controller.OnPointerUp(btnBounds.X + 10, btnBounds.Y + 10);
        Assert.Equal(1, clicks);

        // Focus text input, select all, copy, paste
        var inputBounds = session.FindById("webInput")!.Bounds;
        controller.OnPointerMove(inputBounds.X + 10, inputBounds.Y + 10);
        Assert.Equal(HostCursor.IBeam, controller.PreferredCursor);

        controller.OnPointerDown(inputBounds.X + 10, inputBounds.Y + 10);
        controller.OnKeyDown(HostKey.A, ctrl: true);
        controller.OnKeyDown(HostKey.V, ctrl: true); // replaces "Hi" with "World"
        Assert.Equal("World", inputVal);
    }

    [Fact]
    public void WebCanvasHost_RendersRgbaAndPngFramesAndMapsDomEvents()
    {
        string text = "";
        int clicks = 0;

        using var session = UiSession.FromBuilder(() =>
            Column(
                Button("WebBtn", () => clicks++).Id("wb").Width(120).Height(36),
                TextInput(text, v => text = v).Id("wi").Width(200).Height(36)
            ).Fill().Padding(8).Gap(8));

        using var web = new WebCanvasHost(session);

        var rgba = web.RenderFrameRgba(300, 180, devicePixelRatio: 1f);
        Assert.Equal(300 * 180 * 4, rgba.Length);

        var png = web.RenderFramePng(300, 180, devicePixelRatio: 1f);
        Assert.True(png.Length > 100);
        Assert.Equal(0x89, png[0]); // PNG signature
        Assert.Equal((byte)'P', png[1]);

        // Pointer click -> CSS cursor + click dispatch
        var b = session.FindById("wb")!.Bounds;
        web.OnPointerMove(b.X + 10, b.Y + 10);
        Assert.Equal("pointer", web.CssCursor);
        web.OnPointerDown(b.X + 10, b.Y + 10);
        web.OnPointerUp(b.X + 10, b.Y + 10);
        Assert.Equal(1, clicks);

        // DOM keyboard events into focused TextInput
        var inp = session.FindById("wi")!.Bounds;
        web.OnPointerDown(inp.X + 10, inp.Y + 10);
        Assert.True(web.OnDomKeyDown("J"));
        Assert.True(web.OnDomKeyDown("S"));
        Assert.Equal("JS", text);
        Assert.True(web.OnDomKeyDown("Backspace"));
        Assert.Equal("J", text);
    }
}
