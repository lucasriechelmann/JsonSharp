using JsonSharp.Core;
using JsonSharp.Core.Styling;
using JsonSharp.Demo;
using JsonSharp.Demo.Gallery;
using JsonSharp.Skia;

var devViewPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Views", "app.jui.json"));
var viewPath = File.Exists(devViewPath)
    ? devViewPath
    : Path.Combine(AppContext.BaseDirectory, "Views", "app.jui.json");
var viewDir = Path.GetDirectoryName(viewPath)!;

// Pass `--legacy` (hot-reload JSONC) or `--compiled` (zero-reflection Roslyn $model) for the classic Tasks demo.
// Default launches the interactive v2.0 Component Gallery with all controls, configs, and Copy JSON / C# / Code-Behind!
if (args.Contains("--legacy", StringComparer.OrdinalIgnoreCase) ||
    args.Contains("--compiled", StringComparer.OrdinalIgnoreCase))
{
    var themePath = Path.Combine(viewDir, "theme.json");
    var entryAsm = typeof(DemoState).Assembly;
    var legacyTheme = File.Exists(themePath)
        ? UiTheme.LoadFromFile(themePath)
        : UiTheme.LoadFromEmbeddedResource(entryAsm);
    var styleSheet = Directory.Exists(viewDir) && File.Exists(Path.Combine(viewDir, "styles.json"))
        ? StyleSheet.LoadForViewDirectory(viewDir)
        : StyleSheet.LoadFromEmbeddedResources(entryAsm);
    var demoState = new DemoState();

    var useCompiled = args.Contains("--compiled", StringComparer.OrdinalIgnoreCase) || !File.Exists(viewPath);
    using var legacySession = useCompiled
        ? UiSession.FromCompiled(
            GeneratedViews.AppView.CreateCompiledBuilder(),
            demoState,
            GeneratedViews.GeneratedComponentRegistrar.RegisterAll(),
            legacyTheme,
            styleSheet: styleSheet,
            baseDirectory: viewDir)
        : UiSession.FromFile(viewPath, demoState, enableHotReload: true, writeJsonSchema: true, theme: legacyTheme, styleSheet: styleSheet);

    using var legacyApp = new SkiaApp(legacySession, new SkiaWindowOptions
    {
        Title = args.Contains("--compiled", StringComparer.OrdinalIgnoreCase)
            ? "JsonSharp v2.0 (Zero-Reflection Compiled $model)"
            : "JsonSharp v2.0 (Live Hot-Reload JSONC)",
        Width = 1080,
        Height = 740
    }).RegisterWidget("Sparkline", new SparklineWidget());

    legacyApp.Run();
    return;
}

var galleryState = new GalleryState();
var theme = UiTheme.CreateCatppuccin();
var logoCandidate = Path.Combine(viewDir, "Assets", "jsonsharp-logo.png");
var logoPath = File.Exists(logoCandidate) ? logoCandidate : "Assets/jsonsharp-logo.png";

UiSession? sessionRef = null;
using var session = UiSession.FromBuilder(
    s => ComponentGalleryView.BuildShell(
        s,
        () => sessionRef,
        preset =>
        {
            var next = UiTheme.FromPreset(preset);
            next.ActivePalette = s.IsDark ? "dark" : "light";
            foreach (var p in next.PaletteNames)
            {
                var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                next.ActivePalette = p;
                foreach (var tok in next.GetTokenNames())
                    copy[tok] = next.ResolveToken("@" + tok);
                theme.SetPalette(p, copy);
            }
            theme.ActivePalette = s.IsDark ? "dark" : "light";
            sessionRef?.MarkTreeDirty();
        }),
    galleryState,
    theme: theme,
    baseDirectory: viewDir);

sessionRef = session;
ComponentGalleryView.ConfigureRoutes(session, galleryState, logoPath);

using var app = new SkiaApp(session, new SkiaWindowOptions
{
    Title = "JsonSharp v2.0 — Interactive Component Gallery & Code Playground",
    Width = 1320,
    Height = 820,
    MinWidth = 860,
    MinHeight = 560,
    CenterOnScreen = true,
    IconPath = logoPath
}).RegisterWidget("Sparkline", new SparklineWidget());

app.Run();
