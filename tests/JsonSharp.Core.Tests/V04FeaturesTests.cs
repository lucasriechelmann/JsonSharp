using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;

namespace JsonSharp.Core.Tests;

public sealed class V04FeaturesTests
{
    private sealed class ModalVm
    {
        public State<bool> Open { get; } = new(true);
        public State<string> Logo { get; } = new("Assets/logo.png");
        public void Close() => Open.Value = false;
    }

    [Fact]
    public void Modal_TakesZeroFlowSpaceAndCentersDialogInViewport()
    {
        const string json = """
        {
          "type": "Column",
          "children": [
            { "type": "Box", "style": { "height": 50 } },
            {
              "type": "Modal",
              "if": "open",
              "onClose": "Close",
              "children": [
                { "type": "Box", "style": { "width": 400, "height": 200 } }
              ]
            },
            { "type": "Box", "style": { "height": 50 } }
          ]
        }
        """;

        var vm = new ModalVm();
        using var session = new UiSession(JsonMarkupParser.Parse(json), vm);
        session.Update(new Size(1000, 600));

        var box1 = session.Root!.Children[0];
        var modal = session.Root!.Children[1];
        var box2 = session.Root!.Children[2];

        // Box2 sits directly below Box1 (Modal takes zero flow space)
        Assert.Equal(50f, box2.Bounds.Y, 0.01f);

        // Modal covers full viewport and centers its 400x200 dialog at (300, 200)
        Assert.Equal(new Rect(0, 0, 1000, 600), modal.Bounds);
        var dialog = modal.Children[0];
        Assert.Equal(new Rect(300, 200, 400, 200), dialog.Bounds);

        // Closing modal dispatches onClose and removes modal on next update
        Assert.True(session.DispatchCloseModal(modal));
        Assert.False(vm.Open.Value);
        session.Update(new Size(1000, 600));
        Assert.Equal(2, session.Root!.Children.Count);
    }

    [Fact]
    public void Image_InterpolatesSrcAndRespectsExplicitDimensions()
    {
        const string json = """
        {
          "type": "Image",
          "src": "{{logo}}",
          "fit": "cover",
          "style": { "width": 48, "height": 48 }
        }
        """;

        var vm = new ModalVm();
        using var session = new UiSession(JsonMarkupParser.Parse(json), vm);
        session.Update(new Size(400, 300));

        var img = session.Root!;
        Assert.Equal("Assets/logo.png", img.Src);
        Assert.Equal("cover", img.Fit);
        Assert.Equal(new Size(48, 48), img.DesiredSize);
    }
}
