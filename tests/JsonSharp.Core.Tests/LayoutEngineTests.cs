using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Tests;

public sealed class LayoutEngineTests
{
    [Fact]
    public void Column_PaddingGapAndFlex_DistributesSpaceAccurately()
    {
        const string json = """
        {
          "type": "Column",
          "style": { "padding": 10, "gap": 10, "align": "stretch" },
          "children": [
            { "type": "Box", "style": { "height": 50 } },
            { "type": "Box", "style": { "flex": 1 } },
            { "type": "Box", "style": { "flex": 2 } }
          ]
        }
        """;

        var tpl = JsonMarkupParser.Parse(json);
        var root = new TreeReconciler().Reconcile(tpl, null, null).Root;
        var engine = new LayoutEngine(FallbackTextMeasurer.Instance);

        engine.ComputeLayout(root, new Size(200, 290));

        // Inner area: x=10, y=10, w=180, h=270. Fixed=50, Gaps=20 => Remaining=200 => flex1=66.67, flex2=133.33
        Assert.Equal(new Rect(0, 0, 200, 290), root.Bounds);
        Assert.Equal(new Rect(10, 10, 180, 50), root.Children[0].Bounds);
        Assert.Equal(10f, root.Children[1].Bounds.X, 0.01f);
        Assert.Equal(70f, root.Children[1].Bounds.Y, 0.01f);
        Assert.Equal(180f, root.Children[1].Bounds.Width, 0.01f);
        Assert.Equal(200f / 3f, root.Children[1].Bounds.Height, 0.05f);
        Assert.Equal(400f / 3f, root.Children[2].Bounds.Height, 0.05f);
    }

    [Fact]
    public void Row_SpaceBetween_PositionsChildrenAtEdges()
    {
        const string json = """
        {
          "type": "Row",
          "style": { "justify": "space-between", "align": "center" },
          "children": [
            { "type": "Box", "style": { "width": 40, "height": 20 } },
            { "type": "Box", "style": { "width": 60, "height": 40 } }
          ]
        }
        """;

        var tpl = JsonMarkupParser.Parse(json);
        var root = new TreeReconciler().Reconcile(tpl, null, null).Root;
        new LayoutEngine().ComputeLayout(root, new Size(300, 100));

        Assert.Equal(new Rect(0, 40, 40, 20), root.Children[0].Bounds);
        Assert.Equal(new Rect(240, 30, 60, 40), root.Children[1].Bounds);
    }
}
