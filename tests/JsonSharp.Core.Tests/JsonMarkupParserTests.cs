using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Tests;

public sealed class JsonMarkupParserTests
{
    [Fact]
    public void Parse_SupportsJsoncCommentsTrailingCommasAndStyleShorthands()
    {
        const string jsonc = """
        {
          "$schema": "./jsonsharp.schema.json",
          // Single-line comment
          "type": "Column",
          "style": {
            "width": "100%",
            "height": 400,
            "padding": [12, 24],
            "background": "#1E1E2E",
            "align": "center",
            "justify": "space-between",
          },
          "children": [
            {
              "type": "Text",
              "text": "Hello {{name}}",
              "style": { "fontSize": 20, "fontWeight": "bold", "color": "#fff" },
            },
          ],
        }
        """;

        var tpl = JsonMarkupParser.Parse(jsonc);

        Assert.Equal("Column", tpl.Type);
        Assert.Equal(Length.Pct(100), tpl.Style.Width);
        Assert.Equal(Length.Px(400), tpl.Style.Height);
        Assert.Equal(new Thickness(12, 24), tpl.Style.Padding);
        Assert.Equal(new UiColor(0x1E, 0x1E, 0x2E, 255), tpl.Style.Background);
        Assert.Equal(AlignItems.Center, tpl.Style.Align);
        Assert.Equal(JustifyContent.SpaceBetween, tpl.Style.Justify);
        Assert.Single(tpl.Children);
        Assert.Equal("Hello {{name}}", tpl.Children[0].Text);
        Assert.Equal(UiColor.White, tpl.Children[0].Style.Color);
    }

    [Fact]
    public void Parse_ThrowsMarkupParseException_OnMissingType()
    {
        var ex = Assert.Throws<MarkupParseException>(() => JsonMarkupParser.Parse("{ \"text\": \"oops\" }"));
        Assert.Contains("type", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_ThrowsMarkupParseException_OnInvalidJson()
    {
        var ex = Assert.Throws<MarkupParseException>(() => JsonMarkupParser.Parse("{ \"type\": \"Box\", "));
        Assert.Contains("syntax error", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
