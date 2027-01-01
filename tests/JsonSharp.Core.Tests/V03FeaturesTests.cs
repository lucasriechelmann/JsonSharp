using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Tests;

public sealed class V03FeaturesTests
{
    private sealed class V03Vm : IThemeAwareState
    {
        public State<bool> IsDark { get; } = new(true);
        public State<int> Radius { get; } = new(12);
        public int Clicks { get; private set; }
        public string ActiveTheme => IsDark.Value ? "dark" : "light";
        public void Tap() => Clicks++;
    }

    [Fact]
    public void ThemeTokens_ResolveAndSwitchBetweenDarkAndLightPalettes()
    {
        const string json = """
        {
          "type": "Box",
          "style": {
            "background": "@surface",
            "borderColor": "@border",
            "shadow": "0 4 14 @shadow"
          }
        }
        """;

        var tpl = JsonMarkupParser.Parse(json);
        var theme = UiTheme.CreateDefault();
        var reconciler = new TreeReconciler();

        theme.ActivePalette = "dark";
        var dark = reconciler.Reconcile(tpl, null, null, theme).Root;
        Assert.Equal(UiColor.Parse("#1E1E2E"), dark.Style.Background);
        Assert.NotNull(dark.Style.Shadow);
        Assert.Equal(14f, dark.Style.Shadow!.Value.Blur);

        theme.ActivePalette = "light";
        var light = reconciler.Reconcile(tpl, null, dark, theme).Root;
        Assert.Equal(UiColor.Parse("#FFFFFF"), light.Style.Background);
    }

    [Fact]
    public void TransitionAnimator_InterpolatesColorAndFloatAndStopsAtCompletion()
    {
        var anim = new TransitionAnimator();
        var start = anim.AnimateColor("btn", "background", UiColor.Black, 200f);
        Assert.Equal(UiColor.Black, start);

        // Retarget to White over 200ms
        var t0 = anim.AnimateColor("btn", "background", UiColor.White, 200f);
        Assert.Equal(UiColor.Black, t0);

        var (runningHalf, _) = anim.Advance(0.1f);
        Assert.True(runningHalf);
        var mid = anim.AnimateColor("btn", "background", UiColor.White, 200f);
        Assert.True(mid.R > 150 && mid.R < 255); // cubic ease-out is past midpoint

        var (runningEnd, _) = anim.Advance(0.2f);
        Assert.True(runningEnd);
        var end = anim.AnimateColor("btn", "background", UiColor.White, 200f);
        Assert.Equal(UiColor.White, end);

        var (stillRunning, _) = anim.Advance(0.1f);
        Assert.False(stillRunning);
    }

    [Fact]
    public void ToggleAndSlider_UpdateBoundReactiveStateAndTheme()
    {
        const string json = """
        {
          "type": "Column",
          "children": [
            { "type": "Toggle", "id": "t", "bind": "isDark", "label": "Dark" },
            { "type": "Slider", "id": "s", "bind": "radius", "min": 4, "max": 24, "step": 2 }
          ]
        }
        """;

        var vm = new V03Vm();
        using var session = new UiSession(JsonMarkupParser.Parse(json), vm);
        session.Update(new Size(400, 200));

        Assert.Equal("dark", session.Theme.ActivePalette);
        var toggle = session.Root!.Children[0];
        var slider = session.Root!.Children[1];

        Assert.True(toggle.IsChecked);
        Assert.Equal(12f, slider.NumericValue);

        session.DispatchClick(toggle);
        Assert.False(vm.IsDark.Value);
        session.Update(new Size(400, 200));
        Assert.Equal("light", session.Theme.ActivePalette);

        // Move slider to 75% between 4 and 24 => 19, snapped to step=2 => 20
        Assert.True(session.UpdateSliderValue(slider, 0.75f));
        Assert.Equal(20, vm.Radius.Value);
    }

    [Fact]
    public void UiSession_FromCompiled_ExecutesZeroReflectionDelegates()
    {
        var vm = new V03Vm();
        CompiledViewBuilder compiled = (state, _, _, _) =>
        {
            var m = (V03Vm)state!;
            return new UiNode
            {
                NodeId = "root",
                Type = "Button",
                Label = $"Clicks: {m.Clicks}",
                CompiledOnClick = () => m.Tap()
            };
        };

        using var session = UiSession.FromCompiled(compiled, vm);
        session.Update(new Size(300, 100));
        Assert.Equal("Clicks: 0", session.Root!.Label);

        Assert.True(session.DispatchClick(session.Root!));
        Assert.Equal(1, vm.Clicks);

        session.Update(new Size(300, 100));
        Assert.Equal("Clicks: 1", session.Root!.Label);
    }
}
