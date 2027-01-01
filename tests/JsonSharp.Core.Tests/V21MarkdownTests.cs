using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Skia;
using SkiaSharp;

namespace JsonSharp.Core.Tests;

public sealed class V21MarkdownTests
{
    [Fact]
    public void MarkdownParser_ParsesHeadingsInlinesListsQuotesAndCodeBlocks()
    {
        const string md = """
        # Hello JsonSharp
        Paragraph with **bold**, *italic*, `code`, and [docs](https://jsonsharp.dev).

        - First bullet
        - Second bullet

        1. Step one
        2. Step two

        > Quoted callout

        ---

        ```csharp
        var x = 42;
        ```
        """;

        var blocks = MarkdownParser.Parse(md);
        Assert.Equal(9, blocks.Count);
        Assert.Equal(MarkdownBlockKind.Heading, blocks[0].Kind);
        Assert.Equal(1, blocks[0].Level);
        Assert.Equal(MarkdownBlockKind.Paragraph, blocks[1].Kind);
        Assert.Contains(blocks[1].Spans, s => s.Bold && s.Text == "bold");
        Assert.Contains(blocks[1].Spans, s => s.Italic && s.Text == "italic");
        Assert.Contains(blocks[1].Spans, s => s.Code && s.Text == "code");
        Assert.Contains(blocks[1].Spans, s => s.LinkUrl == "https://jsonsharp.dev" && s.Text == "docs");
        Assert.Equal(MarkdownBlockKind.BulletItem, blocks[2].Kind);
        Assert.Equal(MarkdownBlockKind.NumberedItem, blocks[4].Kind);
        Assert.Equal(MarkdownBlockKind.BlockQuote, blocks[6].Kind);
        Assert.Equal(MarkdownBlockKind.HorizontalRule, blocks[7].Kind);
        Assert.Equal(MarkdownBlockKind.CodeBlock, blocks[8].Kind);
        Assert.Equal("csharp", blocks[8].Meta);
    }

    [Fact]
    public void MarkdownWidget_MeasuresAndRendersOnSkiaSurface()
    {
        var builder = UI.Column(
            UI.Markdown("## Release Notes\nBuilt with **SkiaSharp** and `NativeAOT`.\n- Fast\n- Clean")
                .Width("100%")
        ).Padding(16);

        using var session = UiSession.FromBuilder(() => builder);
        session.Update(new Size(480, 320));

        var mdNode = session.Root!.Children[0];
        Assert.Equal("Markdown", mdNode.Type);
        Assert.True(mdNode.Bounds.Height > 60f);

        using var measurer = new SkiaTextMeasurer();
        using var renderer = new SkiaRenderer(measurer);
        using var surface = SKSurface.Create(new SKImageInfo(480, 320));
        renderer.Render(surface.Canvas, session.Root, new Size(480, 320), null);
    }
}
