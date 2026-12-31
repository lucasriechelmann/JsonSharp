using JsonSharp.Core;
using JsonSharp.Core.Components;
using JsonSharp.Core.HotReload;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.State;

namespace JsonSharp.Core.Tests;

public sealed class ExpressionAndReconcilerTests
{
    private sealed record TodoItem(int Id, string Title);

    private sealed class TestViewModel
    {
        public State<int> Count { get; } = new(2);
        public List<TodoItem> Items { get; } =
        [
            new(1, "Alpha"),
            new(2, "Beta")
        ];

        public void Increment() => Count.Value++;
        public void Remove(int id) => Items.RemoveAll(i => i.Id == id);
    }

    [Fact]
    public void ExpressionEvaluator_SupportsInterpolationMathTernaryAndActions()
    {
        var vm = new TestViewModel();

        Assert.Equal("Count: 2 (x2=4)", ExpressionEvaluator.Interpolate("Count: {{count}} (x2={{count * 2}})", vm));
        Assert.Equal("low", ExpressionEvaluator.Interpolate("{{count >= 5 ? 'high' : 'low'}}", vm));
        Assert.False(ExpressionEvaluator.EvaluateBool("count >= 5", vm));

        Assert.True(ExpressionEvaluator.InvokeAction("Increment", vm));
        Assert.Equal(3, vm.Count.Value);

        var scope = new Dictionary<string, object?> { ["item"] = vm.Items[0] };
        Assert.True(ExpressionEvaluator.InvokeAction("Remove(item.id)", vm, scope));
        Assert.Single(vm.Items);
        Assert.Equal(2, vm.Items[0].Id);
    }

    [Fact]
    public void Reconciler_KeyedForLoop_PreservesHoveredNodeAcrossListMutations()
    {
        const string json = """
        {
          "type": "Column",
          "children": [
            {
              "type": "Text",
              "if": "count >= 3",
              "text": "High!"
            },
            {
              "type": "Button",
              "for": "item in items",
              "key": "{{item.id}}",
              "label": "{{item.title}}",
              "onClick": "Remove(item.id)"
            }
          ]
        }
        """;

        var tpl = JsonMarkupParser.Parse(json);
        var vm = new TestViewModel();
        var reconciler = new TreeReconciler();

        var first = reconciler.Reconcile(tpl, vm, null);
        Assert.Equal(2, first.Root.Children.Count); // 'if' hidden initially

        var betaNode = first.Root.Children[1];
        betaNode.IsHovered = true;

        // Remove Alpha (id=1) and bump count so 'if' appears
        vm.Remove(1);
        vm.Increment();

        var second = reconciler.Reconcile(tpl, vm, first.Root);
        Assert.Equal(2, second.Root.Children.Count);
        Assert.Equal("High!", second.Root.Children[0].Text);

        // Beta node was matched by key="2" and kept its IsHovered state!
        Assert.Same(betaNode, second.Root.Children[1]);
        Assert.True(second.Root.Children[1].IsHovered);
    }

    [Fact]
    public void UiSession_ReactsToStateChangesAndPreservesStateOnTemplateHotReload()
    {
        var vm = new TestViewModel();
        var tpl1 = JsonMarkupParser.Parse("""{ "type": "Text", "text": "v1: {{count}}" }""");
        using var session = new UiSession(tpl1, vm);

        Assert.True(session.Update(new Size(400, 300)));
        Assert.Equal("v1: 2", session.Root!.Text);
        Assert.False(session.Update(new Size(400, 300))); // clean frame!

        // Mutating State<T> marks session dirty automatically
        vm.Count.Value = 10;
        Assert.True(session.NeedsRedraw);
        Assert.True(session.Update(new Size(400, 300)));
        Assert.Equal("v1: 10", session.Root!.Text);

        // Hot-reload new template while preserving vm.Count == 10
        var tpl2 = JsonMarkupParser.Parse("""{ "type": "Text", "text": "v2: {{count}}" }""");
        session.UpdateTemplate(tpl2);
        Assert.True(session.Update(new Size(400, 300)));
        Assert.Equal("v2: 10", session.Root!.Text);
    }

    [Fact]
    public void SchemaExporter_EmitsValidJsonSchemaWithRegisteredComponents()
    {
        var registry = new ComponentRegistry();
        registry.RegisterJsonComponent("Badge", JsonMarkupParser.Parse("""{ "type": "Box" }"""));

        var schema = SchemaExporter.GenerateJsonSchema(registry);

        Assert.Contains("https://json-schema.org/draft/2020-12/schema", schema);
        Assert.Contains("\"Column\"", schema);
        Assert.Contains("\"Button\"", schema);
        Assert.Contains("\"Badge\"", schema);
        Assert.Contains("\"borderRadius\"", schema);
    }
}
