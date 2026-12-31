using JsonSharp.Core;
using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Tests;

public sealed class V02FeaturesTests
{
    private sealed class InputVm
    {
        public State<string> Query { get; } = new("hello");
        public State<bool> IsActive { get; } = new(false);
        public State<int> Progress { get; } = new(40);
        public List<string> Submitted { get; } = [];

        public void Submit()
        {
            Submitted.Add(Query.Value);
            Query.Value = string.Empty;
        }
    }

    [Fact]
    public void DynamicStyleBindings_EvaluateColorPercentWidthAndOpacityFromState()
    {
        const string json = """
        {
          "type": "Box",
          "style": {
            "width": "{{progress}}%",
            "background": "{{isActive ? '#89B4FA' : '#313244'}}",
            "opacity": "{{isActive ? 1 : 0.5}}"
          }
        }
        """;

        var tpl = JsonMarkupParser.Parse(json);
        var vm = new InputVm();
        var reconciler = new TreeReconciler();

        var r1 = reconciler.Reconcile(tpl, vm, null);
        Assert.Equal(Length.Pct(40), r1.Root.Style.Width);
        Assert.Equal(UiColor.Parse("#313244"), r1.Root.Style.Background);
        Assert.Equal(0.5f, r1.Root.Style.Opacity);

        vm.IsActive.Value = true;
        vm.Progress.Value = 85;
        var r2 = reconciler.Reconcile(tpl, vm, r1.Root);
        Assert.Equal(Length.Pct(85), r2.Root.Style.Width);
        Assert.Equal(UiColor.Parse("#89B4FA"), r2.Root.Style.Background);
        Assert.Equal(1f, r2.Root.Style.Opacity);
        Assert.True(r2.LayoutDirty);
    }

    [Fact]
    public void ReusableJsonComponent_SupportsTypedPropsAndSlotProjection()
    {
        var registry = new ComponentRegistry();
        registry.RegisterJsonComponent("BadgeCard", JsonMarkupParser.Parse("""
        {
          "type": "Column",
          "style": {
            "background": "{{highlighted ? '#A6E3A1' : '#1E1E2E'}}"
          },
          "children": [
            { "type": "Text", "text": "{{title}}" },
            { "type": "Slot" }
          ]
        }
        """));

        var hostTpl = JsonMarkupParser.Parse("""
        {
          "type": "BadgeCard",
          "title": "Status",
          "highlighted": "{{isActive}}",
          "children": [
            { "type": "Text", "text": "Projected child!" }
          ]
        }
        """);

        var vm = new InputVm();
        var reconciler = new TreeReconciler(registry);

        var r1 = reconciler.Reconcile(hostTpl, vm, null);
        Assert.Equal(UiColor.Parse("#1E1E2E"), r1.Root.Style.Background);
        Assert.Equal(2, r1.Root.Children.Count);
        Assert.Equal("Status", r1.Root.Children[0].Text);
        Assert.Equal("Projected child!", r1.Root.Children[1].Text);

        // Verify boolean prop preserved its bool type (not string "False")
        vm.IsActive.Value = true;
        var r2 = reconciler.Reconcile(hostTpl, vm, r1.Root);
        Assert.Equal(UiColor.Parse("#A6E3A1"), r2.Root.Style.Background);
    }

    [Fact]
    public void TextInput_TwoWayBindAndOnSubmit_UpdateReactiveState()
    {
        const string json = """
        {
          "type": "TextInput",
          "bind": "query",
          "placeholder": "Search...",
          "onSubmit": "Submit"
        }
        """;

        var vm = new InputVm();
        using var session = new UiSession(JsonMarkupParser.Parse(json), vm);
        session.Update(new Size(400, 100));

        var input = session.Root!;
        Assert.Equal("hello", input.Text);
        Assert.True(input.IsFocusable);

        session.UpdateInputText(input, "jsonsharp");
        Assert.Equal("jsonsharp", vm.Query.Value);

        session.DispatchSubmit(input);
        Assert.Single(vm.Submitted);
        Assert.Equal("jsonsharp", vm.Submitted[0]);

        session.Update(new Size(400, 100));
        Assert.Equal(string.Empty, session.Root!.Text);
    }

    [Fact]
    public void ScrollView_MeasuresOverflowAndClampsScrollOffset()
    {
        const string json = """
        {
          "type": "ScrollView",
          "style": { "height": 100, "gap": 10 },
          "children": [
            { "type": "Box", "style": { "height": 60 } },
            { "type": "Box", "style": { "height": 60 } },
            { "type": "Box", "style": { "height": 60 } }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(json));
        session.Update(new Size(300, 100));

        var scroll = session.Root!;
        Assert.Equal(200f, scroll.ScrollContentHeight, 0.01f); // 3*60 + 2*10
        Assert.Equal(100f, scroll.Bounds.Height, 0.01f);
        Assert.Equal(100f, scroll.MaxScrollY, 0.01f);

        Assert.True(session.ApplyScroll(scroll, 45f));
        Assert.Equal(45f, scroll.ScrollOffsetY, 0.01f);

        // Overscrolling clamps cleanly at MaxScrollY
        Assert.True(session.ApplyScroll(scroll, 500f));
        Assert.Equal(100f, scroll.ScrollOffsetY, 0.01f);

        // Scrolling past bottom again returns false (no redundant repaint)
        Assert.False(session.ApplyScroll(scroll, 50f));
    }
}
