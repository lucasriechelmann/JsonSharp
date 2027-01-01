using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Localization;
using JsonSharp.Core.Markup;

namespace JsonSharp.Core.Tests;

public sealed class V23I18nAndKeyboardTests
{
    private sealed class LocalizedState : ILocaleAwareState
    {
        public string ActiveLocale { get; set; } = "en";
    }

    [Fact]
    public void LocaleCatalog_TranslatesNestedJsonKeys_FallsBackToLanguageAndDefault()
    {
        var catalog = new LocaleCatalog();
        catalog.LoadFromJson("en", """
        {
          "common": { "save": "Save", "cancel": "Cancel" },
          "greeting": "Hello {0}!"
        }
        """);
        catalog.LoadFromJson("pt", """
        {
          "common": { "save": "Salvar" }
        }
        """);

        Assert.Equal("Save", catalog.Translate("common.save"));
        Assert.Equal("Hello Lucas!", catalog.TranslateFormat("greeting", "Lucas"));

        catalog.ActiveLocale = "pt-BR"; // falls back to "pt" then "en"
        Assert.Equal("Salvar", catalog.Translate("common.save"));
        Assert.Equal("Cancel", catalog.Translate("common.cancel"));
        Assert.Equal("Salvar / Cancel", catalog.ResolveText("@t.common.save / @t.common.cancel"));
    }

    [Fact]
    public void UiSession_ResolvesInlineLocaleTokens_AndUpdatesWhenLocaleChanges()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            { "type": "Text", "text": "@t.nav.title" },
            { "type": "Button", "label": "@t.actions.save", "tooltip": "@t.actions.saveHint" }
          ]
        }
        """;

        var state = new LocalizedState();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Locale.LoadFromJson("en", """{ "nav": { "title": "Dashboard" }, "actions": { "save": "Save", "saveHint": "Save changes" } }""");
        session.Locale.LoadFromJson("pt", """{ "nav": { "title": "Painel" }, "actions": { "save": "Salvar", "saveHint": "Salvar alterações" } }""");

        session.Update(new Size(400, 300));
        Assert.Equal("Dashboard", session.Root!.Children[0].Text);
        Assert.Equal("Save", session.Root.Children[1].Label);
        Assert.Equal("Save changes", session.Root.Children[1].Tooltip);

        state.ActiveLocale = "pt";
        session.MarkTreeDirty();
        session.Update(new Size(400, 300));
        Assert.Equal("Painel", session.Root.Children[0].Text);
        Assert.Equal("Salvar", session.Root.Children[1].Label);
        Assert.Equal("Salvar alterações", session.Root.Children[1].Tooltip);
    }
}
