using System.ComponentModel;
using System.Runtime.CompilerServices;
using JsonSharp.Core;
using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;
using static JsonSharp.Core.UI;

namespace JsonSharp.Core.Tests;

public sealed class V11FeaturesTests
{
    private sealed class CounterModel : INotifyPropertyChanged
    {
        private int _count;
        private string _name = "Ada";
        private bool _dark = true;
        private float _volume = 50f;
        private readonly List<string> _items = ["Alpha", "Beta"];

        public event PropertyChangedEventHandler? PropertyChanged;

        private void Set<T>(ref T field, T value, [CallerMemberName] string? prop = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
        }

        public int Count { get => _count; set => Set(ref _count, value); }
        public string Name { get => _name; set => Set(ref _name, value); }
        public bool Dark { get => _dark; set => Set(ref _dark, value); }
        public float Volume { get => _volume; set => Set(ref _volume, value); }
        public IReadOnlyList<string> Items => _items;

        public void Increment() => Count++;
        public void AddItem(string item) { _items.Add(item); PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Items))); }
    }

    [Fact]
    public void ElementRef_OverridesSurviveReconciliation_AndClearOverridesRestoresTemplate()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            { "type": "Text", "id": "titleText", "text": "Count: {{Count}}" },
            { "type": "Button", "id": "resetBtn", "class": "btn", "label": "Reset", "onClick": "Increment" },
            { "type": "Text", "id": "banner", "text": "Welcome" }
          ]
        }
        """;

        var styleSheet = new StyleSheet();
        styleSheet.LoadFromJson("""
        {
          "btn": {
            "background": "@surfaceAlt",
            "color": "@text"
          }
        }
        """);

        var state = new CounterModel();
        using var session = new UiSession(
            JsonMarkupParser.Parse(markup),
            state,
            styleSheet: styleSheet);

        session.Update(new Size(800, 600));

        var btn = session["resetBtn"];
        Assert.True(btn.Exists);
        Assert.Equal("Reset", btn.Label);

        // Apply code-behind overrides (hex color, label, disabled, hide sibling)
        btn.Label = "Saved!";
        btn.Background = "#22C55E";
        btn.IsDisabled = true;
        session.Element("banner").IsVisible = false;

        session.Update(new Size(800, 600));

        Assert.Equal("Saved!", session.FindById("resetBtn")!.Label);
        Assert.Equal(UiColor.Parse("#22C55E"), session.FindById("resetBtn")!.Style.Background);
        Assert.True(session.FindById("resetBtn")!.IsDisabled);
        Assert.Null(session.FindById("banner")); // hidden via IsVisible = false

        // Trigger a reactive state change and re-reconcile -> overrides must persist!
        state.Increment();
        session.Update(new Size(800, 600));

        Assert.Equal("Count: 1", session.FindById("titleText")!.Text);
        Assert.Equal("Saved!", session.FindById("resetBtn")!.Label);
        Assert.Equal(UiColor.Parse("#22C55E"), session.FindById("resetBtn")!.Style.Background);
        Assert.True(session.FindById("resetBtn")!.IsDisabled);
        Assert.Null(session.FindById("banner"));

        // ClearOverrides hands control back to JSON template & stylesheet
        btn.ClearOverrides();
        session["banner"].ClearOverrides();
        session.Update(new Size(800, 600));

        Assert.Equal("Reset", session.FindById("resetBtn")!.Label);
        Assert.False(session.FindById("resetBtn")!.IsDisabled);
        Assert.NotEqual(UiColor.Parse("#22C55E"), session.FindById("resetBtn")!.Style.Background);
        Assert.NotNull(session.FindById("banner"));
    }

    [Fact]
    public void ElementRef_CodeBehindEvents_FireAlongsideMarkupAndMakeContainersClickable()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            { "type": "Button", "id": "incBtn", "label": "+", "onClick": "Increment" },
            { "type": "Box", "id": "plainCard", "style": { "width": 100, "height": 40 } },
            { "type": "TextInput", "id": "nameInput", "bind": "Name" }
          ]
        }
        """;

        var state = new CounterModel();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);

        int externalClicks = 0;
        int cardClicks = 0;
        int submits = 0;
        string? lastTyped = null;

        session["incBtn"].Click += () => externalClicks++;
        session["plainCard"].Click += () => cardClicks++;
        session["nameInput"].TextChanged += txt => lastTyped = txt;
        session["nameInput"].Submit += () => submits++;

        session.Update(new Size(600, 400));

        // Button runs BOTH markup onClick ("Increment") AND code-behind Click handler
        Assert.True(session.DispatchClick(session.FindById("incBtn")!));
        Assert.Equal(1, state.Count);
        Assert.Equal(1, externalClicks);

        // Plain Box becomes clickable/focusable because of external Click handler
        var card = session.FindById("plainCard")!;
        Assert.True(card.IsFocusable);
        Assert.True(session.DispatchClick(card));
        Assert.Equal(1, cardClicks);

        // Input fires TextChanged and Submit
        var input = session.FindById("nameInput")!;
        Assert.True(session.UpdateInputText(input, "Grace"));
        Assert.Equal("Grace", state.Name);
        Assert.Equal("Grace", lastTyped);

        Assert.True(session.DispatchSubmit(input));
        Assert.Equal(1, submits);
    }

    [Fact]
    public void ElementRef_ImperativeActions_FocusSelectAllClearAndScrollWork()
    {
        const string markup = """
        {
          "type": "Column",
          "style": { "width": 400, "height": 200 },
          "children": [
            { "type": "TextInput", "id": "searchBox", "bind": "Name", "style": { "height": 36 } },
            {
              "type": "ScrollView",
              "id": "scroller",
              "style": { "height": 100 },
              "children": [
                { "type": "Box", "style": { "height": 120 } },
                { "type": "Box", "id": "bottomItem", "style": { "height": 60 } }
              ]
            }
          ]
        }
        """;

        var state = new CounterModel();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);

        UiNode? focusedObserved = null;
        session.FocusChanged += n => focusedObserved = n;

        // Pending focus before initial Update should apply once tree builds
        Assert.True(session["searchBox"].Focus());
        session.Update(new Size(400, 200));

        var search = session["searchBox"];
        Assert.True(search.IsFocused);
        Assert.Same(search.Node, focusedObserved);

        Assert.True(search.SelectAll());
        Assert.Equal(0, search.Node!.SelectionAnchor);
        Assert.Equal("Ada".Length, search.Node!.CaretIndex);

        Assert.True(search.Clear());
        Assert.Equal(string.Empty, state.Name);

        Assert.True(search.Blur());
        Assert.False(search.IsFocused);
        Assert.Null(focusedObserved);

        // ScrollIntoView should scroll the enclosing ScrollView so bottomItem enters view
        Assert.True(session["bottomItem"].ScrollIntoView());
        Assert.True(session.FindById("scroller")!.ScrollOffsetY > 0f);

        // Direct ScrollTo
        Assert.True(session["scroller"].ScrollTo(0f));
        Assert.Equal(0f, session.FindById("scroller")!.ScrollOffsetY);
    }

    [Fact]
    public void ElementRef_HybridMode_SetChildrenInjectsFluentCSharpIntoJsonContainer()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            { "type": "Text", "text": "Static JSON Header" },
            { "type": "Row", "id": "dynamicSlot", "style": { "gap": 8 } }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(markup));
        bool clicked = false;

        session["dynamicSlot"].SetChildren(
            Text("Injected from C#").Id("injectedLabel"),
            Button("Run", () => clicked = true).Id("injectedBtn").Background("#22C55E")
        );

        session.Update(new Size(600, 400));

        Assert.Equal("Injected from C#", session.FindById("injectedLabel")!.Text);
        var injectedBtn = session.FindById("injectedBtn")!;
        Assert.Equal(UiColor.Parse("#22C55E"), injectedBtn.Style.Background);

        Assert.True(session.DispatchClick(injectedBtn));
        Assert.True(clicked);
    }

    [Fact]
    public void FluentUiBuilder_ZeroJson_BuildsReconcilesHandlesBindingsThemeAndStyles()
    {
        var state = new CounterModel();
        var theme = UiTheme.CreateDefault();
        var styles = new StyleSheet();
        styles.LoadFromJson("""
        {
          "btn": { "background": "@surfaceAlt", "padding": [8, 16], "borderRadius": 8 }
        }
        """);

        using var session = UiSession.FromBuilder(s =>
            Column(
                Text($"Count: {s.Count}").Id("countLabel").FontSize(28).Bold().Color("@purple"),
                Row(
                    Button("+1", s.Increment).Id("plusBtn").Class("btn").Background("#22C55E"),
                    TextInput(s.Name, v => s.Name = v, "Your name").Id("nameField"),
                    Toggle("Dark", s.Dark, v => s.Dark = v).Id("darkToggle"),
                    Slider(s.Volume, v => s.Volume = v, 0, 100, 5).Id("volSlider")
                ).Gap(10),
                ForEach(s.Items, item => Text(item).Key(item)),
                When(s.Count > 0, () => Text("Incremented!").Id("statusBadge"))
            ).Fill().Padding(24).Gap(12).Background("@bg"),
            state,
            theme: theme,
            styleSheet: styles);

        session.Update(new Size(800, 600));

        // Verify initial render & inline hex over class @token specificity
        Assert.Equal("Count: 0", session.FindById("countLabel")!.Text);
        Assert.Equal(UiColor.Parse("#22C55E"), session.FindById("plusBtn")!.Style.Background);
        Assert.Equal(new Thickness(8, 16), session.FindById("plusBtn")!.Style.Padding);
        Assert.Null(session.FindById("statusBadge"));

        // Verify theme token resolution + live theme palette switch
        var darkBg = session.Root!.Style.Background;
        session.SetThemePalette("light");
        session.Update(new Size(800, 600));
        Assert.NotEqual(darkBg, session.Root!.Style.Background);

        // Verify C# lambdas & bindings work with zero reflection
        Assert.True(session.DispatchClick(session.FindById("plusBtn")!));
        Assert.True(session.UpdateInputText(session.FindById("nameField")!, "Linus"));
        Assert.True(session.DispatchClick(session.FindById("darkToggle")!));
        Assert.True(session.UpdateSliderValue(session.FindById("volSlider")!, 0.8f));
        state.AddItem("Gamma");

        session.Update(new Size(800, 600));

        Assert.Equal(1, state.Count);
        Assert.Equal("Count: 1", session.FindById("countLabel")!.Text);
        Assert.Equal("Linus", state.Name);
        Assert.False(state.Dark);
        Assert.Equal(80f, state.Volume);
        Assert.Equal("Incremented!", session.FindById("statusBadge")!.Text);

        // Verify ElementRef code-behind overrides also work on top of pure-C# FromBuilder views!
        session["countLabel"].Color = "#EF4444";
        session.Update(new Size(800, 600));
        Assert.Equal(UiColor.Parse("#EF4444"), session.FindById("countLabel")!.Style.Color);
    }

    [Fact]
    public void ComponentRegistry_RegisterCodeComponent_WorksInsideJsonMarkup()
    {
        var registry = new ComponentRegistry();
        registry.RegisterCodeComponent("StatusPill", instance =>
            Box(
                Text(instance.Label ?? "OK").FontSize(12).Bold().Color("#FFFFFF")
            ).Padding(4, 10).Radius(999).Background("#22C55E"));

        const string markup = """
        {
          "type": "Column",
          "children": [
            { "type": "StatusPill", "id": "livePill", "label": "ONLINE" }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(markup), registry: registry);
        session.Update(new Size(400, 200));

        var pill = session.FindById("livePill");
        Assert.NotNull(pill);
        Assert.Equal("Box", pill!.Type);
        Assert.Equal(UiColor.Parse("#22C55E"), pill.Style.Background);
        Assert.Single(pill.Children);
        Assert.Equal("ONLINE", pill.Children[0].Text);
    }
}
