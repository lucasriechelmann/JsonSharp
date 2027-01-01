using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;

namespace JsonSharp.Core.Tests;

public sealed class V06FeaturesTests
{
    private sealed class SelectVm
    {
        public State<string> Filter { get; } = new("all");
    }

    [Fact]
    public void Grid_ArrangesColumnsAndCollapsesResponsivelyOnSmallViewport()
    {
        const string json = """
        {
          "type": "Grid",
          "columns": 3,
          "style": { "gap": 10 },
          "children": [
            { "type": "Box", "style": { "height": 50 } },
            { "type": "Box", "style": { "height": 50 } },
            { "type": "Box", "style": { "height": 50 } }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(json));

        // Desktop 920px -> 3 columns side by side: each col = (920 - 20) / 3 = 300px
        session.Update(new Size(920, 400));
        var c0 = session.Root!.Children[0].Bounds;
        var c1 = session.Root!.Children[1].Bounds;
        var c2 = session.Root!.Children[2].Bounds;
        Assert.Equal(300f, c0.Width, 0.1f);
        Assert.Equal(310f, c1.X, 0.1f);
        Assert.Equal(620f, c2.X, 0.1f);
        Assert.Equal(0f, c2.Y, 0.1f);

        // Mobile 420px (<640px) -> auto-collapses to 1 stacked column!
        session.Update(new Size(420, 600));
        Assert.Equal(420f, session.Root!.Children[0].Bounds.Width, 0.1f);
        Assert.Equal(0f, session.Root!.Children[1].Bounds.X, 0.1f);
        Assert.Equal(60f, session.Root!.Children[1].Bounds.Y, 0.1f);
        Assert.Equal(120f, session.Root!.Children[2].Bounds.Y, 0.1f);
    }

    [Fact]
    public void Wrap_FlowsItemsOntoNextRowWhenExceedingWidth()
    {
        const string json = """
        {
          "type": "Wrap",
          "style": { "gap": 10 },
          "children": [
            { "type": "Box", "style": { "width": 100, "height": 30 } },
            { "type": "Box", "style": { "width": 100, "height": 30 } },
            { "type": "Box", "style": { "width": 100, "height": 30 } }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(json));
        session.Update(new Size(220, 200)); // fits 2 items (100+10+100=210), 3rd wraps!

        Assert.Equal(0f, session.Root!.Children[0].Bounds.Y, 0.1f);
        Assert.Equal(110f, session.Root!.Children[1].Bounds.X, 0.1f);
        Assert.Equal(0f, session.Root!.Children[1].Bounds.Y, 0.1f);
        Assert.Equal(0f, session.Root!.Children[2].Bounds.X, 0.1f);
        Assert.Equal(40f, session.Root!.Children[2].Bounds.Y, 0.1f);
    }

    [Fact]
    public void Select_TogglesDropdownAndUpdatesBoundState()
    {
        const string json = """
        {
          "type": "Select",
          "bind": "filter",
          "options": [
            { "value": "all", "label": "All Tasks" },
            { "value": "active", "label": "Active Only" }
          ]
        }
        """;

        var vm = new SelectVm();
        using var session = new UiSession(JsonMarkupParser.Parse(json), vm);
        session.Update(new Size(300, 100));

        var select = session.Root!;
        Assert.Equal("all", select.Text);
        Assert.False(select.IsDropdownOpen);

        session.DispatchClick(select);
        Assert.True(select.IsDropdownOpen);

        session.SelectDropdownOption(select, "active");
        Assert.False(select.IsDropdownOpen);
        Assert.Equal("active", vm.Filter.Value);
    }

    [Fact]
    public void ResponsiveStyles_ApplySmMdLgBasedOnViewportWidth()
    {
        const string json = """
        {
          "type": "Box",
          "style": { "padding": 20 },
          "smStyle": { "padding": 8 },
          "mdStyle": { "padding": 14 },
          "lgStyle": { "padding": 28 }
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(json));

        session.Update(new Size(420, 600));
        Assert.Equal(8f, session.Root!.ResolveEffectiveStyle().Padding!.Value.Left);

        session.Update(new Size(800, 600));
        Assert.Equal(14f, session.Root!.ResolveEffectiveStyle().Padding!.Value.Left);

        session.Update(new Size(1280, 720));
        Assert.Equal(28f, session.Root!.ResolveEffectiveStyle().Padding!.Value.Left);
    }
}
