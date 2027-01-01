using JsonSharp.Core;
using JsonSharp.Core.Styling;
using JsonSharp.Skia;
using JsonSharpApp;

var devViewPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Views", "app.jui.json"));
var viewPath = File.Exists(devViewPath)
    ? devViewPath
    : Path.Combine(AppContext.BaseDirectory, "Views", "app.jui.json");

var viewDir = Path.GetDirectoryName(viewPath)!;
var theme = File.Exists(Path.Combine(viewDir, "theme.json"))
    ? UiTheme.LoadFromFile(Path.Combine(viewDir, "theme.json"))
    : UiTheme.CreateDefault();
var styleSheet = StyleSheet.LoadForViewDirectory(viewDir);
var state = new AppState();

using var session = args.Contains("--compiled", StringComparer.OrdinalIgnoreCase)
    ? UiSession.FromCompiled(
        GeneratedViews.AppView.CreateCompiledBuilder(),
        state,
        GeneratedViews.GeneratedComponentRegistrar.RegisterAll(),
        theme,
        styleSheet: styleSheet,
        baseDirectory: viewDir)
    : UiSession.FromFile(viewPath, state, enableHotReload: true, writeJsonSchema: true, theme: theme, styleSheet: styleSheet);

using var app = new SkiaApp(session, new SkiaWindowOptions
{
    Title = "JsonSharpApp",
    Width = 800,
    Height = 560
});

app.Run();
