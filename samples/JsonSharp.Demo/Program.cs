using JsonSharp.Core;
using JsonSharp.Demo;
using JsonSharp.Skia;

// Locate the editable source Views/app.jui.json when running via `dotnet run` so hot-reload
// watches both app.jui.json and Views/Components/*.jui.json.
var devViewPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Views", "app.jui.json"));
var viewPath = File.Exists(devViewPath)
    ? devViewPath
    : Path.Combine(AppContext.BaseDirectory, "Views", "app.jui.json");

var state = new DemoState();

// Pass `--compiled` to run the Roslyn source-generated views + components (zero runtime JSON parsing).
using var session = args.Contains("--compiled", StringComparer.OrdinalIgnoreCase)
    ? new UiSession(
        GeneratedViews.AppView.CreateTemplate(),
        state,
        GeneratedViews.GeneratedComponentRegistrar.RegisterAll())
    : UiSession.FromFile(viewPath, state, enableHotReload: true, writeJsonSchema: true);

using var app = new SkiaApp(session, new SkiaWindowOptions
{
    Title = "JsonSharp Tasks — .NET 11 + SkiaSharp + Silk.NET",
    Width = 960,
    Height = 720
});

app.Run();
