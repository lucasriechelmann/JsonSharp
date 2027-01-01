using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;
using JsonSharp.Skia;
using static JsonSharp.Core.UI;

namespace JsonSharp.Core.Tests;

public sealed class V14PolishTests
{
    private sealed class AotRow(int id, string name) : ITableRowAccessor
    {
        public object? GetCellValue(string columnKey) => columnKey.ToLowerInvariant() switch
        {
            "id" => id,
            "name" => name,
            _ => null
        };
    }

    private sealed class AotState : IReactiveSignalProvider
    {
        public State<int> Counter { get; } = new(0);
        public IEnumerable<IReactiveSignal> GetReactiveSignals() => [Counter];
    }

    [Fact]
    public void ZeroReflectionInterfaces_TableRowAccessorAndSignalProvider_WorkWithoutReflection()
    {
        var row = new AotRow(7, "NativeAOT");
        Assert.Equal("7", TableValueAccessor.GetCellText(row, "id"));
        Assert.Equal("NativeAOT", TableValueAccessor.GetCellText(row, "NAME"));

        var state = new AotState();
        using var session = UiSession.FromBuilder(s =>
            Text($"Value: {s.Counter.Value}").Id("valText"),
            state);

        session.Update(new Size(300, 100));
        Assert.Equal("Value: 0", session.FindById("valText")!.Text);

        state.Counter.Value = 42;
        Assert.True(session.NeedsRedraw);
        session.Update(new Size(300, 100));
        Assert.Equal("Value: 42", session.FindById("valText")!.Text);
    }

    [Fact]
    public void SkiaApplication_CoordinatesMultipleWindowsAndSyncsThemePalette()
    {
        using var mainSession = UiSession.FromBuilder(() => Column(Text("Main")).Fill().Background("@bg"));
        using var toolSession = UiSession.FromBuilder(() => Column(Text("Tool")).Fill().Background("@bg"));

        using var app = new SkiaApplication();
        int opened = 0;
        app.WindowOpened += _ => opened++;

        app.SetMainWindow(mainSession, new SkiaWindowOptions { Title = "Main" });
        var toolWin = app.OpenWindow(toolSession, new SkiaWindowOptions { Title = "Settings", Width = 480, Height = 360 }, startImmediately: false);

        Assert.Equal(2, app.OpenWindowCount);
        Assert.Equal(1, opened);
        Assert.Equal("Main", app.MainWindow!.Title);
        Assert.Equal("Settings", toolWin.Title);

        app.SetThemePaletteAll("light");
        Assert.Equal("light", mainSession.Theme.ActivePalette);
        Assert.Equal("light", toolSession.Theme.ActivePalette);
    }

    [Fact]
    public async Task HitTester_SyncModalFocus_TrapsFocusInsideDialogAndRestoresOpenerFocus()
    {
        using var session = UiSession.FromBuilder(() =>
            Column(
                Button("Open Dialog").Id("openBtn"),
                TextInput("hello").Id("mainInput")
            ).Fill());

        session.Update(new Size(600, 400));

        var hitTester = new HitTester();
        var mainInput = session.FindById("mainInput")!;
        hitTester.SetFocus(mainInput);
        Assert.Same(mainInput, hitTester.FocusedNode);

        // Open a modal dialog -> SyncModalFocus traps focus inside the modal
        var dialogTask = session.Dialogs.ConfirmAsync("Confirm", "Proceed?");
        session.Update(new Size(600, 400));

        Assert.True(hitTester.SyncModalFocus(session.Root));
        Assert.NotSame(mainInput, hitTester.FocusedNode);
        Assert.NotNull(hitTester.FocusedNode);
        Assert.True(hitTester.FocusedNode!.NodeId is "dialog-cancel-btn" or "dialog-confirm-btn");

        // Close dialog -> SyncModalFocus restores focus back to mainInput!
        Assert.True(session.Dialogs.DismissTopDialog());
        Assert.False(await dialogTask);
        session.Update(new Size(600, 400));

        Assert.True(hitTester.SyncModalFocus(session.Root));
        Assert.Same(mainInput, hitTester.FocusedNode);
    }
}
