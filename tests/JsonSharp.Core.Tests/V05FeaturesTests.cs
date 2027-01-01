using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;
using JsonSharp.Skia;

namespace JsonSharp.Core.Tests;

public sealed class V05FeaturesTests
{
    [Fact]
    public void HitTester_TabAndShiftTab_CycleFocusAndTrapInsideModal()
    {
        const string json = """
        {
          "type": "Column",
          "children": [
            { "type": "TextInput", "id": "in1", "placeholder": "Name" },
            { "type": "Button", "id": "btn1", "label": "Save" },
            { "type": "Toggle", "id": "tog1", "label": "Active" }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(json));
        session.Update(new Size(400, 300));

        var hitTester = new HitTester();
        Assert.True(hitTester.CycleFocus(session.Root, backwards: false));
        Assert.Equal("in1", hitTester.FocusedNode!.NodeId);
        Assert.True(hitTester.FocusedNode.IsFocused);

        Assert.True(hitTester.CycleFocus(session.Root, backwards: false));
        Assert.Equal("btn1", hitTester.FocusedNode!.NodeId);

        Assert.True(hitTester.CycleFocus(session.Root, backwards: false));
        Assert.Equal("tog1", hitTester.FocusedNode!.NodeId);

        // Shift+Tab cycles backward
        Assert.True(hitTester.CycleFocus(session.Root, backwards: true));
        Assert.Equal("btn1", hitTester.FocusedNode!.NodeId);
    }

    [Fact]
    public void HitTester_TabFocus_StaysIsolatedInsideOpenModal()
    {
        const string json = """
        {
          "type": "Column",
          "children": [
            { "type": "Button", "id": "bg-btn", "label": "Background" },
            {
              "type": "Modal",
              "children": [
                {
                  "type": "Column",
                  "children": [
                    { "type": "Button", "id": "m-btn1", "label": "Cancel" },
                    { "type": "Button", "id": "m-btn2", "label": "Confirm" }
                  ]
                }
              ]
            }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(json));
        session.Update(new Size(600, 400));

        var hitTester = new HitTester();
        Assert.True(hitTester.CycleFocus(session.Root, backwards: false));
        Assert.Equal("m-btn1", hitTester.FocusedNode!.NodeId);

        Assert.True(hitTester.CycleFocus(session.Root, backwards: false));
        Assert.Equal("m-btn2", hitTester.FocusedNode!.NodeId);

        // Wraps back to m-btn1 without escaping to bg-btn
        Assert.True(hitTester.CycleFocus(session.Root, backwards: false));
        Assert.Equal("m-btn1", hitTester.FocusedNode!.NodeId);
    }

    [Fact]
    public void SkiaTextMeasurer_GetCaretIndexAtX_SnapsToNearestCharacter()
    {
        using var measurer = new SkiaTextMeasurer();
        const string text = "JsonSharp";

        Assert.Equal(0, measurer.GetCaretIndexAtX(text, -5f, 16f, FontWeight.Normal, null));
        Assert.Equal(0, measurer.GetCaretIndexAtX(text, 0f, 16f, FontWeight.Normal, null));

        var midIdx = measurer.GetCaretIndexAtX(text, 32f, 16f, FontWeight.Normal, null);
        Assert.InRange(midIdx, 2, 6);

        Assert.Equal(text.Length, measurer.GetCaretIndexAtX(text, 500f, 16f, FontWeight.Normal, null));
    }
}
