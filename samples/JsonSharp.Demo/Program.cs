using JsonSharp.Core;
using JsonSharp.Core.Styling;
using JsonSharp.Demo;
using JsonSharp.Skia;

var devViewPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Views", "app.jui.json"));
var viewPath = File.Exists(devViewPath)
    ? devViewPath
    : Path.Combine(AppContext.BaseDirectory, "Views", "app.jui.json");

var viewDir = Path.GetDirectoryName(viewPath)!;
var themePath = Path.Combine(viewDir, "theme.json");
var theme = File.Exists(themePath) ? UiTheme.LoadFromFile(themePath) : UiTheme.CreateDefault();
var styleSheet = StyleSheet.LoadForViewDirectory(viewDir);

var state = new DemoState();

// Pass `--compiled` to run the zero-reflection, Roslyn source-generated typed $model view!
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
    Title = args.Contains("--compiled", StringComparer.OrdinalIgnoreCase)
        ? "JsonSharp v0.10 (Zero-Reflection Compiled $model) — .NET 11 + SkiaSharp"
        : "JsonSharp v0.10 (Live Hot-Reload) — .NET 11 + SkiaSharp + Silk.NET",
    Width = 1080,
    Height = 740
})
.RegisterWidget("Sparkline", new SparklineWidget());

app.Run();
