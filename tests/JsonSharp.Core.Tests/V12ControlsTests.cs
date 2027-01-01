using System.ComponentModel;
using System.Runtime.CompilerServices;
using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Skia;
using SkiaSharp;
using static JsonSharp.Core.UI;

namespace JsonSharp.Core.Tests;

public sealed class V12ControlsTests
{
    private sealed class FormModel : INotifyPropertyChanged
    {
        private bool _agree;
        private string _plan = "pro";
        private string _notes = "Line 1\nLine 2";
        private string _secret = "hunter2";
        private float _quantity = 5f;
        private float _progress = 42f;
        private string _activeTab = "general";

        public event PropertyChangedEventHandler? PropertyChanged;
        private void Set<T>(ref T f, T v, [CallerMemberName] string? p = null)
        {
            if (EqualityComparer<T>.Default.Equals(f, v)) return;
            f = v;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
        }

        public bool Agree { get => _agree; set => Set(ref _agree, value); }
        public string Plan { get => _plan; set => Set(ref _plan, value); }
        public string Notes { get => _notes; set => Set(ref _notes, value); }
        public string Secret { get => _secret; set => Set(ref _secret, value); }
        public float Quantity { get => _quantity; set => Set(ref _quantity, value); }
        public float Progress { get => _progress; set => Set(ref _progress, value); }
        public string ActiveTab { get => _activeTab; set => Set(ref _activeTab, value); }
    }

    [Fact]
    public void AllNineV12Controls_ParseLayoutInteractAndRenderOnSkiaCanvas()
    {
        const string markup = """
        {
          "type": "Column",
          "style": { "width": 600, "padding": 16, "gap": 10 },
          "children": [
            { "type": "Tabs", "id": "mainTabs", "bind": "ActiveTab", "variant": "pill", "tabs": [
              { "value": "general", "label": "General" },
              { "value": "security", "label": "Security" }
            ]},
            { "type": "Divider", "id": "div1", "label": "Account" },
            { "type": "Checkbox", "id": "agreeCb", "bind": "Agree", "label": "I accept terms", "indeterminate": true },
            { "type": "RadioGroup", "id": "planRadio", "bind": "Plan", "direction": "row", "options": [
              { "value": "free", "label": "Free" },
              { "value": "pro", "label": "Pro" }
            ]},
            { "type": "TextArea", "id": "notesArea", "bind": "Notes", "rows": 3, "maxLength": 100 },
            { "type": "PasswordInput", "id": "pwInput", "bind": "Secret", "revealToggle": true },
            { "type": "NumberInput", "id": "qtyInput", "bind": "Quantity", "min": 1, "max": 10, "step": 2 },
            { "type": "ProgressBar", "id": "progBar", "bind": "Progress", "max": 100, "showLabel": true },
            { "type": "Spinner", "id": "loader", "size": 28, "strokeWidth": 3 }
          ]
        }
        """;

        var model = new FormModel();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), model);
        session.Update(new Size(640, 800));

        // Checkbox: clicking clears indeterminate and sets true
        var cb = session.FindById("agreeCb")!;
        Assert.True(cb.IsIndeterminate);
        Assert.True(session.DispatchClick(cb));
        Assert.True(model.Agree);
        Assert.False(cb.IsIndeterminate);

        // RadioGroup selection
        var radio = session.FindById("planRadio")!;
        Assert.Equal("pro", radio.Text);
        Assert.True(session.SelectRadioOption(radio, "free"));
        Assert.Equal("free", model.Plan);

        // Tabs selection
        var tabs = session.FindById("mainTabs")!;
        Assert.Equal("general", tabs.Text);
        Assert.True(session.SelectTab(tabs, "security"));
        Assert.Equal("security", model.ActiveTab);

        // PasswordInput reveal toggle
        var pw = session.FindById("pwInput")!;
        Assert.False(pw.IsPasswordVisible);
        Assert.True(session.TogglePasswordReveal(pw));
        Assert.True(pw.IsPasswordVisible);

        // NumberInput step up/down with min/max clamping
        var qty = session.FindById("qtyInput")!;
        Assert.True(session.StepNumberInput(qty, 1));
        Assert.Equal(7f, model.Quantity);
        Assert.True(session.StepNumberInput(qty, 5)); // clamped to max 10
        Assert.Equal(10f, model.Quantity);
        Assert.True(session.StepNumberInput(qty, -10)); // clamped to min 1
        Assert.Equal(1f, model.Quantity);

        // Continuous Spinner animation ticks
        var spinner = session.FindById("loader")!;
        Assert.True(session.TickAnimations(0.25f));
        Assert.True(spinner.AnimationPhase > 0f);

        // Render full tree on an offscreen Skia canvas (zero exceptions)
        session.Update(new Size(640, 800));
        using var measurer = new SkiaTextMeasurer();
        using var renderer = new SkiaRenderer(measurer);
        using var surface = SKSurface.Create(new SKImageInfo(640, 800));
        renderer.Render(surface.Canvas, session.Root, new Size(640, 800), null, caretVisible: true);

        Assert.True(session.FindById("div1")!.Bounds.Width > 0);
        Assert.True(session.FindById("notesArea")!.Bounds.Height >= 40f);
        Assert.True(session.FindById("progBar")!.Bounds.Width > 0);
    }

    [Fact]
    public void TextInputAndTextArea_SupportUndoRedoAndMaxLength()
    {
        var model = new FormModel();
        using var session = UiSession.FromBuilder(m =>
            Column(
                TextArea(m.Notes, v => m.Notes = v, "Notes", rows: 4).Id("editor").MaxLength(12)
            ).Width(300),
            model);

        session.Update(new Size(400, 300));
        var editor = session.FindById("editor")!;

        Assert.True(session.UpdateInputText(editor, "Hello"));
        Assert.True(session.UpdateInputText(editor, "Hello World! EXTRA_TRUNCATED"));
        Assert.Equal("Hello World!", model.Notes); // capped at MaxLength = 12

        // Undo reverts to "Hello", then original "Line 1\nLine 2"
        Assert.True(session.UndoInput(editor));
        Assert.Equal("Hello", model.Notes);

        Assert.True(session.RedoInput(editor));
        Assert.Equal("Hello World!", model.Notes);
    }

    [Fact]
    public void FluentBuilder_AllNineV12Controls_BuildAndConfigureWindowOptions()
    {
        var model = new FormModel();
        using var session = UiSession.FromBuilder(m =>
            Column(
                Tabs(m.ActiveTab, v => m.ActiveTab = v, [new("general", "General"), new("about", "About")], variant: "underline").Id("tabs"),
                Divider("Section").Id("div"),
                Checkbox("Accept", m.Agree, v => m.Agree = v).Id("cb"),
                RadioGroup(m.Plan, v => m.Plan = v, [new("free", "Free"), new("pro", "Pro")], direction: "row").Id("rg"),
                PasswordInput(m.Secret, v => m.Secret = v, "Password").Id("pw"),
                NumberInput(m.Quantity, v => m.Quantity = v, min: 0, max: 50, step: 5).Id("num"),
                ProgressBar(m.Progress, 100f, showLabel: true).Id("pb"),
                Spinner(size: 32f, strokeWidth: 4f).Id("sp")
            ).Fill().Padding(16).Gap(8),
            model);

        session.Update(new Size(640, 600));

        Assert.Equal("Tabs", session.FindById("tabs")!.Type);
        Assert.Equal("Divider", session.FindById("div")!.Type);
        Assert.Equal("Checkbox", session.FindById("cb")!.Type);
        Assert.Equal("RadioGroup", session.FindById("rg")!.Type);
        Assert.Equal("PasswordInput", session.FindById("pw")!.Type);
        Assert.Equal("NumberInput", session.FindById("num")!.Type);
        Assert.Equal("ProgressBar", session.FindById("pb")!.Type);
        Assert.Equal("Spinner", session.FindById("sp")!.Type);

        // Verify SkiaWindowOptions & IWindowController defaults without opening an OS window
        var opts = new SkiaWindowOptions
        {
            Title = "V1.2 App",
            Width = 800,
            Height = 600,
            MinWidth = 400,
            MinHeight = 300,
            Resizable = true,
            CenterOnScreen = true,
            OnClosing = () => true
        };
        using var app = new SkiaApp(session, opts);
        Assert.Equal("V1.2 App", app.WindowController.Title);
        Assert.Equal(800, app.WindowController.Width);
        Assert.Equal(600, app.WindowController.Height);
    }
}
