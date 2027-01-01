using JsonSharp.Core;
using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Platform;
using JsonSharp.Skia;
using JsonSharp.Skia.Platform;
using SkiaSharp;
using static JsonSharp.Core.UI;

namespace JsonSharp.Core.Tests;

public sealed class V13RouterDialogsTests
{
    [Fact]
    public void UiRouter_NavigatesWithParamsGuardsHistoryFallback_AndRendersInsideRouterOutlet()
    {
        var registry = new ComponentRegistry();
        registry.RegisterJsonComponent("SettingsPage", JsonMarkupParser.Parse("""
        { "type": "Text", "id": "settingsHeader", "text": "Settings JSON Page" }
        """));

        const string shellMarkup = """
        {
          "type": "Column",
          "style": { "width": 600, "height": 400 },
          "children": [
            { "type": "Text", "text": "App Shell" },
            { "type": "RouterOutlet", "id": "mainOutlet", "style": { "flex": 1 } }
          ]
        }
        """;

        using var session = new UiSession(JsonMarkupParser.Parse(shellMarkup), registry: registry);
        bool blockAdmin = true;

        session.Router
            .Map("/", () => Text("Home Page").Id("homeHeader"))
            .Map("/tasks", route => Text($"Tasks filter={route.GetParam<string>("filter")} page={route.GetParam<int>("page")}").Id("tasksHeader"))
            .MapComponent("/settings", "SettingsPage")
            .SetFallback(route => Text($"404: {route.Path}").Id("notFoundText"))
            .AddGuard(ctx => !(blockAdmin && ctx.ToPath.Equals("/admin", StringComparison.OrdinalIgnoreCase)));

        // Initial route defaults to "/"
        session.Update(new Size(600, 400));
        Assert.Equal("Home Page", session.FindById("homeHeader")!.Text);

        // Navigate with query params
        Assert.True(session.Router.Navigate("/tasks?filter=active&page=3"));
        session.Update(new Size(600, 400));
        Assert.Equal("Tasks filter=active page=3", session.FindById("tasksHeader")!.Text);
        Assert.False(session.Router.CanGoBack); // first Navigate pushes entry 0

        // Navigate to JSON component route
        Assert.True(session.Router.Navigate("/settings"));
        session.Update(new Size(600, 400));
        Assert.Equal("Settings JSON Page", session.FindById("settingsHeader")!.Text);
        Assert.True(session.Router.CanGoBack);

        // Guard blocks /admin
        Assert.False(session.Router.Navigate("/admin"));
        Assert.Equal("/settings", session.Router.CurrentPath);

        // Unblock guard -> falls through to SetFallback
        blockAdmin = false;
        Assert.True(session.Router.Navigate("/admin"));
        session.Update(new Size(600, 400));
        Assert.Equal("404: /admin", session.FindById("notFoundText")!.Text);

        // Back & Forward history
        Assert.True(session.Router.GoBack());
        Assert.Equal("/settings", session.Router.CurrentPath);
        Assert.True(session.Router.GoForward());
        Assert.Equal("/admin", session.Router.CurrentPath);

        // Replace swaps current entry without growing history
        var countBefore = session.Router.History.Count;
        Assert.True(session.Router.Replace("/"));
        Assert.Equal(countBefore, session.Router.History.Count);
        session.Update(new Size(600, 400));
        Assert.Equal("Home Page", session.FindById("homeHeader")!.Text);
    }

    [Fact]
    public async Task UiDialogService_ConfirmPromptAndCustomTypedDialogs_WorkEndToEnd()
    {
        using var session = UiSession.FromBuilder(() => Column(Text("Base View")).Fill());
        session.Update(new Size(800, 600));

        // 1. ConfirmAsync -> click Confirm button
        var confirmTask = session.Dialogs.ConfirmAsync("Delete Item?", "Are you sure?", isDanger: true);
        Assert.True(session.Dialogs.HasOpenDialogs);
        session.Update(new Size(800, 600));

        // Render open modal dialog to Skia surface (verifies full layout + drawing)
        using (var measurer = new SkiaTextMeasurer())
        using (var renderer = new SkiaRenderer(measurer))
        using (var surface = SKSurface.Create(new SKImageInfo(800, 600)))
        {
            renderer.Render(surface.Canvas, session.Root, new Size(800, 600), null);
        }

        var confirmBtn = session.FindById("dialog-confirm-btn");
        Assert.NotNull(confirmBtn);
        Assert.True(session.DispatchClick(confirmBtn!));
        Assert.True(await confirmTask);
        Assert.False(session.Dialogs.HasOpenDialogs);

        // 2. ConfirmAsync -> backdrop/Escape dismissal returns false
        var cancelTask = session.Dialogs.ConfirmAsync("Discard?", "Changes will be lost.");
        session.Update(new Size(800, 600));
        var modal = HitTester.FindTopmostModal(session.Root);
        Assert.NotNull(modal);
        Assert.True(session.DispatchCloseModal(modal!));
        Assert.False(await cancelTask);

        // 3. PromptAsync -> type text and submit via Enter
        var promptTask = session.Dialogs.PromptAsync("Rename", defaultValue: "OldName");
        session.Update(new Size(800, 600));
        var promptInput = session.FindById("dialog-prompt-input")!;
        Assert.True(session.UpdateInputText(promptInput, "NewProject"));
        Assert.True(session.DispatchSubmit(promptInput));
        Assert.Equal("NewProject", await promptTask);

        // 4. Custom typed ShowAsync<int>
        var customTask = session.Dialogs.ShowAsync<int>(close =>
            Column(Button("Pick 42", () => close(42)).Id("pick42Btn")).Width(240).Padding(16));
        session.Update(new Size(800, 600));
        Assert.True(session.DispatchClick(session.FindById("pick42Btn")!));
        Assert.Equal(42, await customTask);
    }

    [Fact]
    public void NativeFileDialogs_FormatsWin32Filters_AndWiresOntoSkiaAppSession()
    {
        var filterStr = NativeFileDialogs.BuildWin32FilterString([
            new FileFilter("JsonSharp Views", "jui.json", ".json"),
            new FileFilter("Images", "*.png", "jpg")
        ]);

        Assert.Equal("JsonSharp Views (*.jui.json;*.json)\0*.jui.json;*.json\0Images (*.png;*.jpg)\0*.png;*.jpg\0\0", filterStr);
        Assert.Equal("All Files (*.*)\0*.*\0\0", NativeFileDialogs.BuildWin32FilterString(null));

        using var session = UiSession.FromBuilder(() => Box());
        Assert.Null(session.NativeDialogs);
        using var app = new SkiaApp(session);
        Assert.Same(NativeFileDialogs.Default, session.NativeDialogs);
    }
}
