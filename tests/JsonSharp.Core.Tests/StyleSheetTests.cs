using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Tests;

public sealed class StyleSheetTests
{
    private sealed class ClassVm
    {
        public State<bool> IsPrimary { get; } = new(false);
    }

    [Fact]
    public void StyleSheet_SupportsExtendsInheritanceDynamicClassesAndInlineOverrides()
    {
        var sheet = new StyleSheet();
        sheet.LoadFromJson("""
        {
          "btn": {
            "style": { "padding": [8, 14], "borderRadius": 8, "background": "@surfaceAlt", "color": "@text" },
            "hoverStyle": { "background": "@surfaceHover" }
          },
          "btn-primary": {
            "extends": "btn",
            "style": { "background": "@accent", "color": "@accentText", "fontWeight": "bold" },
            "hoverStyle": { "background": "@accentHover" }
          },
          "pill": {
            "borderRadius": 999
          }
        }
        """);

        const string view = """
        {
          "type": "Button",
          "class": "btn {{isPrimary ? 'btn-primary' : ''}} pill",
          "label": "Save",
          "style": { "padding": [12, 24] }
        }
        """;

        var tpl = JsonMarkupParser.Parse(view);
        var vm = new ClassVm();
        var theme = UiTheme.CreateDefault();
        var reconciler = new TreeReconciler();

        // Initially isPrimary == false -> btn + pill + inline padding override
        var r1 = reconciler.Reconcile(tpl, vm, null, theme, sheet).Root;
        Assert.Equal(UiColor.Parse("#313244"), r1.Style.Background);
        Assert.Equal(999f, r1.Style.BorderRadius);
        Assert.Equal(new Thickness(12, 24), r1.Style.Padding); // inline beats class!
        Assert.Equal(UiColor.Parse("#45475A"), r1.HoverStyle!.Background);

        // Toggle isPrimary == true -> btn-primary overrides btn, pill still sets radius=999
        vm.IsPrimary.Value = true;
        var r2 = reconciler.Reconcile(tpl, vm, r1, theme, sheet).Root;
        Assert.Equal(UiColor.Parse("#89B4FA"), r2.Style.Background);
        Assert.Equal(FontWeight.Bold, r2.Style.FontWeight);
        Assert.Equal(999f, r2.Style.BorderRadius);
        Assert.Equal(UiColor.Parse("#B4BEFE"), r2.HoverStyle!.Background);
    }

    [Fact]
    public void StyleSheet_HandlesCyclicExtendsSafely()
    {
        var sheet = new StyleSheet();
        sheet.LoadFromJson("""
        {
          "a": { "extends": "b", "style": { "gap": 8 } },
          "b": { "extends": "a", "style": { "padding": 10 } }
        }
        """);

        var resolved = sheet.ResolveClasses("a");
        Assert.Equal(8f, resolved.Style.Gap);
        Assert.Equal(10f, resolved.Style.Padding!.Value.Left);
    }

    [Fact]
    public void InlineStaticHexColor_OverridesClassThemeToken()
    {
        var sheet = new StyleSheet();
        sheet.LoadFromJson("""
        {
          "btn": {
            "style": { "background": "@surfaceAlt", "color": "@text" }
          }
        }
        """);

        var tpl = JsonMarkupParser.Parse("""
        {
          "type": "Button",
          "class": "btn",
          "label": "Reset",
          "style": { "background": "#22C55E" }
        }
        """);

        var reconciler = new TreeReconciler();
        var root = reconciler.Reconcile(tpl, new object(), null, UiTheme.CreateDefault(), sheet).Root;

        Assert.Equal(UiColor.Parse("#22C55E"), root.Style.Background);
        Assert.Equal(UiColor.Parse("#CDD6F4"), root.Style.Color);
    }
}
