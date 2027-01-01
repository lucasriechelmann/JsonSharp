window.JSONSHARP_DOCS = {
  sections: [
    // =========================================================================
    // 1. GETTING STARTED
    // =========================================================================
    {
      title: 'Getting Started',
      pages: [
        {
          id: 'overview',
          title: 'Overview & Architecture',
          lead: 'JsonSharp v2.0 is a GPU-accelerated UI framework for C# (.NET 11 + SkiaSharp) that lets you build fast desktop, embedded, and web canvas apps using Declarative JSONC (.jui.json), Pure C# Fluent UI, or both together.',
          keywords: ['intro', 'home', 'architecture', 'dotnet', 'skiasharp', 'aot'],
          blocks: [
            {
              type: 'cards',
              items: [
                { title: 'Declarative JSONC (.jui.json)', desc: 'Design screens visually in Visual Studio & VS Code with instant live hot-reload and Draft-04 IntelliSense.', href: '#build-desktop-app' },
                { title: 'Pure C# Fluent Builder', desc: 'Build 100% type-safe UIs with zero JSON files using using static JsonSharp.Core.UI; and direct lambdas.', href: '#pure-csharp' },
                { title: 'ElementRef Code-Behind', desc: 'Reference any component by id (session["btn"]) or Roslyn-generated AppView.Attach(session) handles.', href: '#code-behind' },
                { title: 'WPF, WinForms & Web Hosts', desc: 'Run standalone with Silk.NET OpenGL, embed inside existing WPF/WinForms apps, or render to HTML5 Canvas.', href: '#embedded-web' }
              ]
            },
            { type: 'h2', id: 'packages', text: 'NuGet Packages & Extensions' },
            {
              type: 'table',
              headers: ['Package', 'Version', 'Role'],
              rows: [
                ['<code>JsonSharp.Core</code>', '<code>2.0.0</code>', 'Layout engine, reconciler, reactive state, <code>ElementRef</code>, <code>UI.*</code> builder, <code>UiRouter</code>, <code>UiDialogService</code>, themes &amp; stylesheets.'],
                ['<code>JsonSharp.Skia</code>', '<code>2.0.0</code>', 'Silk.NET OpenGL + SkiaSharp desktop host (<code>SkiaApp</code>, <code>SkiaApplication</code>, <code>NativeFileDialogs</code>, <code>SkiaHostController</code>).'],
                ['<code>JsonSharp.Generators</code>', '<code>2.0.0</code>', 'Zero-reflection Roslyn source generator for <code>$model</code> views and typed <code>Ids</code>/<code>Refs</code> code-behind handles.'],
                ['<code>JsonSharp.Templates</code>', '<code>2.0.0</code>', 'Project templates: <code>jsonsharp</code>, <code>jsonsharp-cs</code>, and <code>jsonsharp-dashboard</code>.'],
                ['<code>JsonSharp.Wpf</code>', '<code>2.0.0</code>', 'Embeddable WPF <code>FrameworkElement</code> (<code>JsonSharpWpfHost</code>).'],
                ['<code>JsonSharp.WinForms</code>', '<code>2.0.0</code>', 'Embeddable Windows Forms <code>Control</code> (<code>JsonSharpWinFormsHost</code>).'],
                ['<code>JsonSharp.Web</code>', '<code>2.0.0</code>', 'WebAssembly / HTML5 Canvas RGBA &amp; DOM input bridge (<code>WebCanvasHost</code>).']
              ]
            },
            {
              type: 'callout',
              kind: 'tip',
              html: '<strong>Zero-Warning NativeAOT:</strong> <code>JsonSharp.Core</code>, <code>JsonSharp.Skia</code>, and <code>JsonSharp.Generators</code> compile with 0 trim/AOT warnings. Use <code>$model</code> compiled views or the C# Fluent Builder for tiny single-file native executables.'
            }
          ]
        },
        {
          id: 'installation',
          title: 'Installation & Templates',
          lead: 'Install the official .NET project templates and Visual Studio / VS Code Live Visualizer extensions in under a minute.',
          keywords: ['install', 'template', 'dotnet new', 'nuget', 'vsix', 'marketplace'],
          blocks: [
            { type: 'h2', id: 'prereqs', text: 'Prerequisites' },
            {
              type: 'ul',
              items: [
                '<strong>.NET 11 SDK</strong> installed (<code>dotnet --version</code>).',
                '<strong>Visual Studio</strong> or <strong>VS Code</strong> (optional, for the split-screen Live Designer).'
              ]
            },
            { type: 'h2', id: 'templates', text: '1. Install the Project Templates' },
            {
              type: 'code',
              label: 'PowerShell / Terminal',
              lang: 'bash',
              code: `# Install all three JsonSharp templates from NuGet
dotnet new install JsonSharp.Templates

# Option A: Declarative JSONC (.jui.json) + Live Hot-Reload
dotnet new jsonsharp -n MyJsonApp

# Option B: Pure C# Fluent UI Builder (Zero JSON files)
dotnet new jsonsharp-cs -n MyCSharpApp

# Option C: Multi-Page Dashboard (Router + Table + Dialogs + File Picker)
dotnet new jsonsharp-dashboard -n MyDashboardApp

# Run your app
cd MyJsonApp
dotnet run`
            },
            { type: 'h2', id: 'manual-nuget', text: '2. Add to an Existing .NET 11 Project' },
            {
              type: 'code',
              label: 'MyApp.csproj',
              lang: 'bash',
              code: `dotnet add package JsonSharp.Core
dotnet add package JsonSharp.Skia
dotnet add package JsonSharp.Generators`
            },
            { type: 'h2', id: 'ide-extensions', text: '3. Install the Live Designer Extensions' },
            {
              type: 'ul',
              items: [
                '<strong>Visual Studio:</strong> Search <code>JsonSharp Live Visualizer</code> in <em>Extensions → Manage Extensions</em> (Publisher: <code>Lucas Riechelmann Ramos</code>).',
                '<strong>VS Code:</strong> Search <code>JsonSharp Live Visualizer &amp; IntelliSense</code> (<code>lucas-riechelmann.vscode-jsonsharp</code>) in the Extensions sidebar.'
              ]
            }
          ]
        },
        {
          id: 'build-desktop-app',
          title: 'Build a Desktop App (JSON + Code-Behind)',
          lead: 'Step-by-step walkthrough for creating a reactive desktop application with .jui.json markup, styles.json, theme.json, and strongly-typed C# code-behind.',
          keywords: ['tutorial', 'desktop', 'jui.json', 'program.cs', 'appstate', 'hot reload'],
          blocks: [
            { type: 'h2', id: 'project-layout', text: '1. Project Structure' },
            {
              type: 'code',
              label: 'Folder Layout',
              lang: 'bash',
              code: `MyTodoApp/
├── MyTodoApp.csproj
├── Program.cs
├── AppState.cs
└── Views/
    ├── app.jui.json          # Declarative UI layout
    ├── styles.json           # Reusable classes (card, btn, btn-primary)
    ├── theme.json            # Dark & Light @token palettes
    └── jsonsharp.schema.json # Auto-generated IntelliSense schema`
            },
            { type: 'h2', id: 'state-model', text: '2. Create the Reactive State Model' },
            {
              type: 'p',
              html: 'Implement <code>INotifyPropertyChanged</code> (or expose <code>State&lt;T&gt;</code> signals). Any property change automatically reconciles and repaints the UI on the GPU.'
            },
            {
              type: 'code',
              label: 'AppState.cs',
              lang: 'csharp',
              code: `using System.ComponentModel;
using System.Runtime.CompilerServices;
using JsonSharp.Core;

namespace MyTodoApp;

public sealed class AppState : INotifyPropertyChanged, IThemeAwareState
{
    private int _count;
    private bool _isDarkMode = true;
    private string _newTask = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? prop = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }

    public int Count { get => _count; set => Set(ref _count, value); }
    public bool IsDarkMode { get => _isDarkMode; set => Set(ref _isDarkMode, value); }
    public string NewTask { get => _newTask; set => Set(ref _newTask, value); }
    public string ActiveTheme => IsDarkMode ? "dark" : "light";

    public void Increment() => Count++;
    public void Decrement() => Count = Math.Max(0, Count - 1);
    public void Reset() => Count = 0;
}`
            },
            { type: 'h2', id: 'markup-view', text: '3. Design Views/app.jui.json' },
            {
              type: 'p',
              html: 'Declare <code>"$model"</code> for compile-time validation and zero-reflection builds, and add <code>"id"</code> to any element you want to control from code-behind.'
            },
            {
              type: 'code',
              label: 'Views/app.jui.json',
              lang: 'json',
              code: `{
  "$schema": "./jsonsharp.schema.json",
  "$model": "MyTodoApp.AppState",
  "type": "Column",
  "style": { "width": "100%", "height": "100%", "padding": 32, "gap": 20, "background": "@bg", "align": "center", "justify": "center" },
  "children": [
    {
      "type": "Column",
      "class": "card",
      "style": { "padding": 28, "gap": 16, "align": "center", "width": 420 },
      "children": [
        { "type": "Text", "id": "titleText", "text": "MyTodoApp", "style": { "fontSize": 26, "fontWeight": "bold", "color": "@purple" } },
        { "type": "Text", "id": "countText", "text": "Count: {{Count}}", "style": { "fontSize": 36, "fontWeight": "bold", "color": "@text" } },
        {
          "type": "Row",
          "style": { "gap": 10 },
          "children": [
            { "type": "Button", "class": "btn", "label": "-", "onClick": "Decrement" },
            { "type": "Button", "class": "btn-primary", "label": "+", "onClick": "Increment" },
            { "type": "Button", "id": "resetBtn", "class": "btn", "label": "Reset", "onClick": "Reset" }
          ]
        },
        { "type": "Toggle", "bind": "IsDarkMode", "label": "{{IsDarkMode ? 'Dark Mode' : 'Light Mode'}}" }
      ]
    }
  ]
}`
            },
            { type: 'h2', id: 'program-entry', text: '4. Wire Program.cs + Typed Code-Behind' },
            {
              type: 'code',
              label: 'Program.cs',
              lang: 'csharp',
              code: `using JsonSharp.Core;
using JsonSharp.Skia;
using MyTodoApp;

var state = new AppState();
var viewPath = Path.Combine(AppContext.BaseDirectory, "Views", "app.jui.json");

// Hot-reload in Debug, or zero-reflection Roslyn compiled view in Release!
using var session = UiSession.FromFile(viewPath, state, enableHotReload: true);

// Strongly-typed WPF x:Name-style handles generated from every "id" in app.jui.json!
var ui = GeneratedViews.AppView.Attach(session);
ui.ResetBtn.Click += () =>
{
    ui.TitleText.Color = "#22C55E";
    session.Notify("Counter reset!", JsonSharp.Core.State.ToastSeverity.Success);
};

using var app = new SkiaApp(session, new SkiaWindowOptions
{
    Title = "MyTodoApp — JsonSharp v2.0",
    Width = 960,
    Height = 680,
    MinWidth = 480,
    MinHeight = 360,
    CenterOnScreen = true
});
app.Run();`
            }
          ]
        },
        {
          id: 'pure-csharp',
          title: 'Pure C# Desktop App (Zero JSON)',
          lead: 'Prefer writing layouts completely in C# with lambdas, refactoring, and zero markup files? Use the built-in Fluent UI Builder.',
          keywords: ['csharp', 'fluent', 'no json', 'zero json', 'FromBuilder', 'UI'],
          blocks: [
            {
              type: 'p',
              html: 'Import <code>using static JsonSharp.Core.UI;</code> and pass a builder delegate to <code>UiSession.FromBuilder(...)</code>. You get the exact same layout engine, themes, stylesheets, animations, <code>ElementRef</code> handles, and GPU rendering—without a single JSON file.'
            },
            {
              type: 'code',
              label: 'Program.cs (Complete Zero-JSON App)',
              lang: 'csharp',
              code: `using JsonSharp.Core;
using JsonSharp.Core.Styling;
using JsonSharp.Skia;
using static JsonSharp.Core.UI;

var state = new AppState();
var theme = UiTheme.CreateFluent(); // Built-in Win11 Fluent preset

UiSession? sess = null;
using var session = UiSession.FromBuilder(s =>
    Column(
        Column(
            Text("Pure C# Counter").FontSize(26).Bold().Color("@accent"),
            Text($"Count: {s.Count}").Id("countLabel").FontSize(36).Bold().Color("@text"),
            ProgressBar(Math.Min(100, s.Count * 10), 100, showLabel: true).Width("100%"),
            Row(
                Button("-", s.Decrement).Padding(8, 18).Radius(6).Background("@surfaceAlt").Color("@text"),
                Button("+", s.Increment).Padding(8, 18).Radius(6).Background("@accent").Color("@accentText").Bold(),
                Button("Reset", async () =>
                {
                    if (sess is not null && await sess.Dialogs.ConfirmAsync("Reset?", "Set count back to 0?", isDanger: true))
                        s.Reset();
                }).Id("resetBtn").Padding(8, 18).Radius(6).Background("@surfaceAlt").Color("@text")
            ).Gap(10),
            When(s.Count >= 10, () => Text("Goal Reached!").Color("@success").Bold()),
            Divider("Options").Width("100%"),
            Toggle("Dark Mode", s.IsDarkMode, v => s.IsDarkMode = v)
        )
        .Width(420).Padding(28).Gap(16)
        .Background("@surface").Border(1, "@border").Radius(12).Shadow("0 10 28 @shadow")
    )
    .Fill().Center().Background("@bg"),
    state,
    theme: theme);

sess = session;

using var app = new SkiaApp(session, new SkiaWindowOptions { Title = "Pure C# App", Width = 720, Height = 520 });
app.Run();`
            },
            { type: 'h2', id: 'control-flow', text: 'C# Control-Flow Helpers' },
            {
              type: 'ul',
              items: [
                '<code>UI.When(condition, () => ...)</code> — Conditionally includes a child; <code>null</code> children are safely ignored.',
                '<code>UI.ForEach(items, item => ...)</code> — Flattens an enumerable of child elements directly into any container.',
                '<code>UI.Fragment(a, b, c)</code> — Groups sibling elements without adding an extra container node.'
              ]
            }
          ]
        }
      ]
    },

    // =========================================================================
    // 2. CORE CONCEPTS
    // =========================================================================
    {
      title: 'Core Concepts',
      pages: [
        {
          id: 'code-behind',
          title: 'Component IDs & Code-Behind (ElementRef)',
          lead: 'Give any JSON or C# element an id to read/mutate properties persistently, hook runtime events, run imperative commands, or inject dynamic C# children.',
          keywords: ['id', 'ElementRef', 'code behind', 'x:Name', 'Focus', 'Refs', 'Attach', 'SetChildren'],
          blocks: [
            { type: 'h2', id: 'lookup', text: '1. Accessing Elements by ID' },
            {
              type: 'tabs',
              tabs: [
                {
                  label: 'Dynamic Lookup (session["id"])',
                  lang: 'csharp',
                  code: `// Indexer or Element("id") returns a lightweight ElementRef handle
var btn = session["resetBtn"]; // or session.Element("resetBtn")

// Persistent overrides survive reactive re-renders!
btn.Label = "Saved!";
btn.Background = "#22C55E";    // hex or @theme token (e.g. "@danger")
btn.Color = "#FFFFFF";
btn.IsDisabled = true;
session["banner"].IsVisible = false;

// Restore control back to JSON markup / state bindings
btn.ClearOverrides();`
                },
                {
                  label: 'Roslyn Generated Typed Refs (x:Name style)',
                  lang: 'csharp',
                  code: `// Every static "id" in Views/app.jui.json generates a strongly-typed property!
// "id": "reset-btn"  ->  ui.ResetBtn
// "id": "emailInput" ->  ui.EmailInput
var ui = GeneratedViews.AppView.Attach(session);

ui.ResetBtn.Background = "#22C55E";
ui.EmailInput.Focus();
ui.EmailInput.SelectAll();`
                },
                {
                  label: 'Hybrid JSON + C# Child Injection',
                  lang: 'csharp',
                  code: `using static JsonSharp.Core.UI;

// Replace an empty JSON container's children with live C# Fluent Builder nodes!
session["dynamicSlot"].SetChildren(
    Text("Built dynamically in C#").Color("@accent"),
    Button("Execute", () => DoWork()).Background("#22C55E").Color("#FFFFFF")
);

// Or register reusable C# components usable directly inside .jui.json:
session.Components.RegisterCodeComponent("StatusPill", inst =>
    Box(Text(inst.Label ?? "OK").FontSize(12).Bold().Color("#FFFFFF"))
        .Padding(4, 10).Radius(999).Background("#22C55E"));`
                }
              ]
            },
            { type: 'h2', id: 'events-actions', text: '2. Code-Behind Events & Imperative Actions' },
            {
              type: 'code',
              label: 'Events & Actions',
              lang: 'csharp',
              code: `// Code-behind handlers run ALONGSIDE markup onClick/onSubmit (and make plain Boxes clickable!)
session["resetBtn"].Click += () => Console.WriteLine("Reset clicked");
session["searchBox"].TextChanged += text => Console.WriteLine($"Typed: {text}");
session["searchBox"].Submit += () => RunSearch();

// Imperative UI actions
session["searchBox"].Focus();
session["searchBox"].SelectAll();
session["searchBox"].Clear();
session["searchBox"].Blur();
session["myScrollView"].ScrollTo(240f);
session["bottomRow"].ScrollIntoView();`
            }
          ],
          props: [
            ['Id / Exists / Node / Bounds', 'readonly', 'Inspect live element mount state and computed layout geometry.'],
            ['Text / Label / Placeholder / Tooltip / ErrorText', 'string?', 'Persistent text/content overrides applied after template reconciliation.'],
            ['IsDisabled / IsVisible / IsChecked / NumericValue', 'bool / float', 'Persistent state overrides; setting IsVisible = false cleanly omits the node from layout &amp; rendering.'],
            ['Background / Color / BorderColor / FontSize / Opacity / Width / Height / Padding', 'string? / float?', 'Style overrides supporting hex colors, numbers, arrays ([8, 16]), and @theme tokens.'],
            ['SetStyle(prop, val) / SetStyle(UiStyle) / ClearStyle(prop)', 'ElementRef', 'Fluent style overrides for any UiStyle property.'],
            ['SetChildren(params ElementBuilder[]) / ClearChildrenOverride()', 'ElementRef', 'Inject dynamic C# Fluent UI subtrees into any named JSON or C# container.'],
            ['Click / Submit / TextChanged', 'events', 'Runtime code-behind event subscriptions (plus fluent OnClick/OnSubmit/OnTextChanged).'],
            ['Focus() / Blur() / SelectAll() / Clear() / ScrollTo(y) / ScrollIntoView()', 'bool', 'Imperative focus, selection, clearing, and scrolling helpers.']
          ]
        },
        {
          id: 'styling-themes',
          title: 'Styling, Themes & Animations',
          lead: 'Global stylesheets with class inheritance, 5 built-in dark/light theme presets, interactive states, responsive breakpoints, transitions, and keyframe animations.',
          keywords: ['style', 'theme', 'styles.json', 'theme.json', 'preset', 'animation', 'transition', 'shadow', 'responsive'],
          blocks: [
            { type: 'h2', id: 'theme-presets', text: '1. Built-In Theme Presets' },
            {
              type: 'code',
              label: 'C# Theme Presets',
              lang: 'csharp',
              code: `var catppuccin   = UiTheme.CreateCatppuccin();   // Default modern dark/light
var fluent       = UiTheme.CreateFluent();       // Windows 11 Fluent dark/light
var nord         = UiTheme.CreateNord();         // Polar Night / Snow Storm
var minimalLight = UiTheme.CreateMinimalLight(); // Crisp light mode default
var highContrast = UiTheme.CreateHighContrast(); // WCAG AAA accessibility

// Switch palette at runtime (instant re-render across all @tokens)
session.SetThemePalette("light");`
            },
            { type: 'h2', id: 'stylesheets', text: '2. Global Stylesheets (styles.json)' },
            {
              type: 'code',
              label: 'Views/styles.json',
              lang: 'json',
              code: `{
  "card": {
    "style": { "background": "@surface", "borderColor": "@border", "borderWidth": 1, "borderRadius": 12, "shadow": "0 8 24 @shadow" }
  },
  "btn": {
    "style": { "background": "@surfaceAlt", "color": "@text", "padding": [8, 16], "borderRadius": 8, "transition": { "background": 140 } },
    "hoverStyle": { "background": "@surfaceHover" },
    "pressedStyle": { "background": "@surfacePressed", "scale": 0.97 }
  },
  "btn-primary": {
    "extends": "btn",
    "style": { "background": "@accent", "color": "@accentText", "fontWeight": "bold" },
    "hoverStyle": { "background": "@accentHover" }
  }
}`
            },
            {
              type: 'callout',
              kind: 'tip',
              html: '<strong>Cascade Specificity:</strong> Styles merge cleanly from <code>class</code> base → <code>class</code> extends → inline <code>style</code> (so inline hex colors like <code>"#22C55E"</code> always override class <code>@tokens</code>) → <code>ElementRef</code> code-behind overrides.'
            },
            { type: 'h2', id: 'animations', text: '3. Transitions, Breakpoints & Keyframes' },
            {
              type: 'code',
              label: 'Responsive & Animated Element',
              lang: 'json',
              code: `{
  "type": "Box",
  "style": {
    "width": 320,
    "background": "@surface",
    "transition": { "background": 180, "width": 220, "opacity": 180 },
    "animation": "fadeIn 240ms"
  },
  "smStyle": { "width": "100%" },
  "hoverStyle": { "background": "@surfaceHover", "scale": 1.02 }
}`
            }
          ]
        },
        {
          id: 'router-dialogs',
          title: 'Router, Async Dialogs & Native OS Pickers',
          lead: 'Multi-page navigation with guards and query params, awaitable modal dialogs, and native Windows/macOS/Linux file & folder dialogs.',
          keywords: ['router', 'navigation', 'RouterOutlet', 'dialog', 'ConfirmAsync', 'PromptAsync', 'OpenFileAsync', 'SaveFileAsync', 'PickFolderAsync'],
          blocks: [
            { type: 'h2', id: 'router', text: '1. Built-In Navigation Router (UiRouter)' },
            {
              type: 'tabs',
              tabs: [
                {
                  label: 'C# Router Setup',
                  lang: 'csharp',
                  code: `session.Router
    .Map("/", () => Column(Text("Home")))
    .Map("/tasks", route => Text($"Filter: {route.GetParam<string>("filter")}"))
    .MapComponent("/settings", "SettingsPage") // mounts Views/Pages/SettingsPage.jui.json
    .SetFallback(route => Text($"404: {route.Path}"))
    .AddGuard(ctx => ctx.ToPath != "/admin" || state.IsAdmin);

session.Router.Navigate("/tasks?filter=active&page=2");
session.Router.GoBack();
session.Router.GoForward();`
                },
                {
                  label: 'JSON Shell with RouterOutlet',
                  lang: 'json',
                  code: `{
  "type": "Row",
  "style": { "width": "100%", "height": "100%" },
  "children": [
    { "type": "Column", "style": { "width": 220, "background": "@surface" }, "children": [ ... ] },
    { "type": "RouterOutlet", "id": "mainOutlet", "style": { "flex": 1, "height": "100%" } }
  ]
}`
                }
              ]
            },
            { type: 'h2', id: 'dialogs', text: '2. Awaitable Modal Dialogs (session.Dialogs)' },
            {
              type: 'code',
              label: 'Async Dialogs',
              lang: 'csharp',
              code: `// Built-in Confirm, Prompt, and Alert dialogs (rendered through native Modal layer)
bool ok = await session.Dialogs.ConfirmAsync("Delete Task?", "This cannot be undone.", isDanger: true);
string? name = await session.Dialogs.PromptAsync("Rename Project", defaultValue: "MyApp");
await session.Dialogs.AlertAsync("Saved", "All changes were written to disk.");

// Custom typed modal dialog
int? rating = await session.Dialogs.ShowAsync<int>(close =>
    Column(
        Text("Rate Experience").FontSize(18).Bold(),
        Row(
            Button("5 Stars", () => close(5)).Background("@accent").Color("@accentText"),
            Button("Cancel", () => close(0))
        ).Gap(8)
    ).Width(340).Padding(24).Gap(16).Background("@surface").Radius(12));`
            },
            { type: 'h2', id: 'native-files', text: '3. Native OS File & Folder Pickers (session.NativeDialogs)' },
            {
              type: 'code',
              label: 'Native File Pickers',
              lang: 'csharp',
              code: `using JsonSharp.Core.Platform;

var opts = new FileDialogOptions(
    Title: "Open JsonSharp View",
    Filters: [new FileFilter("JsonSharp Views", "jui.json", "json")]);

string? file = await session.NativeDialogs!.OpenFileAsync(opts);
IReadOnlyList<string> files = await session.NativeDialogs.OpenFilesAsync(opts);
string? savePath = await session.NativeDialogs.SaveFileAsync(new FileDialogOptions(DefaultFileName: "export.json"));
string? folder = await session.NativeDialogs.PickFolderAsync(new FileDialogOptions("Choose Workspace"));`
            }
          ]
        },
        {
          id: 'multi-window',
          title: 'Window Lifecycle & Multi-Window Apps',
          lead: 'Configure window bounds, icons, cancellable close hooks, runtime IWindowController commands, and multi-window desktop apps with SkiaApplication.',
          keywords: ['window', 'SkiaWindowOptions', 'IWindowController', 'SkiaApplication', 'multi-window', 'OnClosing'],
          blocks: [
            { type: 'h2', id: 'window-opts', text: '1. Window Options & Runtime Controller' },
            {
              type: 'code',
              label: 'SkiaWindowOptions + IWindowController',
              lang: 'csharp',
              code: `using var app = new SkiaApp(session, new SkiaWindowOptions
{
    Title = "My Studio",
    Width = 1100,
    Height = 720,
    MinWidth = 640,
    MinHeight = 420,
    Resizable = true,
    CenterOnScreen = true,
    IconPath = "Assets/icon.png",
    OnClosing = () => !state.HasUnsavedChanges, // return false to cancel close!
    OnResize = (w, h) => Console.WriteLine($"Resized: {w}x{h}"),
    OnFocusChanged = focused => Console.WriteLine($"Focused: {focused}")
});

// Runtime window control
IWindowController win = app.WindowController;
win.Title = "My Studio — Unsaved*";
win.Maximize();
win.Restore();`
            },
            { type: 'h2', id: 'multi-win', text: '2. Multi-Window Coordinator (SkiaApplication)' },
            {
              type: 'code',
              label: 'Opening Secondary Windows',
              lang: 'csharp',
              code: `using var multiApp = new SkiaApplication();
multiApp.SetMainWindow(mainSession, new SkiaWindowOptions { Title = "Main Workspace", Width = 1100, Height = 720 });

// Open a secondary tool/settings window sharing the same state & theme!
var settingsWin = multiApp.OpenWindow(
    settingsSession,
    new SkiaWindowOptions { Title = "Settings", Width = 480, Height = 400 });

// Sync theme palette across every open window at once
multiApp.SetThemePaletteAll("light");

multiApp.Run();`
            }
          ]
        }
      ]
    },

    // =========================================================================
    // 3. LAYOUT COMPONENTS
    // =========================================================================
    {
      title: 'Layout Components',
      pages: [
        {
          id: 'comp-column',
          title: 'Column',
          lead: 'Vertical flex stack container that arranges children top-to-bottom with gap, alignment, justification, and flex grow support.',
          keywords: ['layout', 'vertical', 'stack', 'flex', 'vbox'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Column",
  "id": "mainCol",
  "style": { "width": "100%", "padding": 24, "gap": 12, "align": "stretch", "background": "@surface" },
  "children": [
    { "type": "Text", "text": "Header" },
    { "type": "Text", "text": "Body" }
  ]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `Column(
    Text("Header"),
    Text("Body")
).Id("mainCol").Width("100%").Padding(24).Gap(12).Align("stretch").Background("@surface")`
            },
            {
              label: 'Code-Behind (ElementRef)',
              lang: 'csharp',
              code: `session["mainCol"].Padding = "32";
session["mainCol"].SetChildren(Text("Dynamic Child 1"), Text("Dynamic Child 2"));`
            }
          ],
          props: [
            ['style.gap', 'number', 'Vertical spacing in pixels between children.'],
            ['style.align', 'start | center | end | stretch', 'Horizontal cross-axis alignment of children.'],
            ['style.justify', 'start | center | end | space-between | space-around | space-evenly', 'Vertical main-axis distribution.'],
            ['children', 'Element[]', 'Child elements stacked vertically.']
          ]
        },
        {
          id: 'comp-row',
          title: 'Row',
          lead: 'Horizontal flex stack container arranging children left-to-right with gap, alignment, and flex growth.',
          keywords: ['layout', 'horizontal', 'hbox', 'flex'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Row",
  "id": "toolbar",
  "style": { "gap": 10, "align": "center", "justify": "space-between", "width": "100%" },
  "children": [
    { "type": "Text", "text": "Title" },
    { "type": "Spacer" },
    { "type": "Button", "label": "Save", "onClick": "Save" }
  ]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `Row(
    Text("Title"),
    Spacer(),
    Button("Save", state.Save)
).Id("toolbar").Gap(10).Align("center").Width("100%")`
            },
            {
              label: 'Code-Behind (ElementRef)',
              lang: 'csharp',
              code: `session["toolbar"].Background = "@surface";
session["toolbar"].IsVisible = true;`
            }
          ],
          props: [
            ['style.gap', 'number', 'Horizontal spacing in pixels between children.'],
            ['style.align', 'start | center | end | stretch', 'Vertical cross-axis alignment.'],
            ['style.justify', 'start | center | end | space-between | space-around | space-evenly', 'Horizontal main-axis distribution.']
          ]
        },
        {
          id: 'comp-grid',
          title: 'Grid',
          lead: 'Multi-column equal-width grid container that automatically collapses to 1 column on narrow viewports (< 640px).',
          keywords: ['grid', 'columns', 'responsive', 'cards'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Grid",
  "id": "statsGrid",
  "columns": 3,
  "style": { "gap": 16, "width": "100%" },
  "children": [
    { "type": "Box", "class": "card", "children": [{ "type": "Text", "text": "Card 1" }] },
    { "type": "Box", "class": "card", "children": [{ "type": "Text", "text": "Card 2" }] },
    { "type": "Box", "class": "card", "children": [{ "type": "Text", "text": "Card 3" }] }
  ]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `Grid(3,
    Box(Text("Card 1")).Class("card"),
    Box(Text("Card 2")).Class("card"),
    Box(Text("Card 3")).Class("card")
).Id("statsGrid").Gap(16).Width("100%")`
            },
            {
              label: 'Code-Behind (ElementRef)',
              lang: 'csharp',
              code: `session["statsGrid"].SetStyle("gap", "24");`
            }
          ],
          props: [
            ['columns', 'integer', 'Number of equal-width columns (auto-collapses to 1 below 640px viewport width).'],
            ['style.gap', 'number', 'Row and column spacing in pixels.']
          ]
        },
        {
          id: 'comp-wrap',
          title: 'Wrap',
          lead: 'Horizontal flowing container that automatically wraps children onto new lines—ideal for tag chips and responsive cards.',
          keywords: ['wrap', 'flow', 'chips', 'tags'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Wrap",
  "style": { "gap": 8 },
  "children": [
    { "type": "Text", "text": "C#", "class": "pill" },
    { "type": "Text", "text": ".NET 11", "class": "pill" },
    { "type": "Text", "text": "SkiaSharp", "class": "pill" }
  ]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `Wrap(
    ForEach(tags, t => Text(t).Padding(4, 10).Radius(999).Background("@surfaceAlt"))
).Gap(8)`
            }
          ],
          props: [
            ['style.gap', 'number', 'Horizontal and vertical gap between wrapped items.']
          ]
        },
        {
          id: 'comp-box',
          title: 'Box',
          lead: 'Generic styled surface/card container supporting background, border, radius, drop shadow, padding, and click/drop events.',
          keywords: ['box', 'card', 'panel', 'container', 'div'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Box",
  "id": "alertBox",
  "style": { "padding": 16, "background": "@surface", "borderColor": "@border", "borderWidth": 1, "borderRadius": 10 },
  "children": [{ "type": "Text", "text": "Inside a Box" }]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `Box(Text("Inside a Box"))
    .Id("alertBox").Padding(16).Background("@surface").Border(1, "@border").Radius(10)`
            },
            {
              label: 'Code-Behind (ElementRef)',
              lang: 'csharp',
              code: `// Adding a Click handler makes a plain Box interactive automatically!
session["alertBox"].Click += () => Console.WriteLine("Card clicked!");`
            }
          ],
          props: [
            ['style.*', 'UiStyle', 'Full styling: background, borderColor, borderWidth, borderRadius, shadow, padding, margin, transforms.'],
            ['onClick / onDrop', 'action', 'Optional click and drag-and-drop target handlers.']
          ]
        },
        {
          id: 'comp-scrollview',
          title: 'ScrollView',
          lead: 'Vertically scrollable container with GPU clipping, child culling, smooth mouse-wheel scrolling, and an automatic overlay scrollbar.',
          keywords: ['scroll', 'ScrollView', 'overflow'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "ScrollView",
  "id": "feedScroll",
  "style": { "flex": 1, "width": "100%", "gap": 8, "padding": 12 },
  "children": [
    { "type": "Text", "for": "item in Items", "key": "{{item.id}}", "text": "{{item.title}}" }
  ]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `ScrollView(
    ForEach(state.Items, item => Text(item.Title).Key(item.Id))
).Id("feedScroll").Flex(1).Width("100%").Gap(8).Padding(12)`
            },
            {
              label: 'Code-Behind (ElementRef)',
              lang: 'csharp',
              code: `session["feedScroll"].ScrollTo(0f); // jump back to top`
            }
          ],
          props: [
            ['style.height / style.flex', 'length / number', 'Bounded viewport height enabling scrolling when content overflows.']
          ]
        },
        {
          id: 'comp-virtuallist',
          title: 'VirtualList',
          lead: 'High-performance virtualized list that only builds and renders visible rows—handling 10,000+ items at 60 FPS.',
          keywords: ['VirtualList', 'virtualization', 'performance', 'list'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "VirtualList",
  "itemHeight": 42,
  "overscan": 4,
  "style": { "flex": 1, "width": "100%", "gap": 4 },
  "children": [
    { "type": "Row", "for": "row in BigList", "key": "{{row.id}}", "children": [{ "type": "Text", "text": "{{row.name}}" }] }
  ]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `VirtualList(itemHeight: 42f,
    ForEach(bigList, r => Row(Text(r.Name)).Key(r.Id))
).Overscan(4).Flex(1).Width("100%")`
            }
          ],
          props: [
            ['itemHeight', 'number', 'Fixed row height in pixels (default 40).'],
            ['overscan', 'integer', 'Extra rows buffered above and below the viewport (default 3).']
          ]
        },
        {
          id: 'comp-modal',
          title: 'Modal',
          lead: 'Full-viewport dimmed backdrop overlay centering its dialog content on top of all UI, with Escape/backdrop dismissal and automatic focus trapping.',
          keywords: ['modal', 'dialog', 'overlay', 'popup'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Modal",
  "if": "ShowDialog",
  "onClose": "CloseDialog",
  "children": [
    {
      "type": "Column",
      "style": { "width": 380, "padding": 24, "gap": 14, "background": "@surface", "borderRadius": 12 },
      "children": [
        { "type": "Text", "text": "Confirm Action", "style": { "fontSize": 18, "fontWeight": "bold" } },
        { "type": "Button", "label": "Close", "onClick": "CloseDialog" }
      ]
    }
  ]
}`
            },
            {
              label: 'Pure C# (UI.* or Dialogs)',
              lang: 'csharp',
              code: `// Prefer awaitable session.Dialogs for imperative prompts, or UI.Modal(...) declaratively:
When(state.ShowDialog, () =>
    Modal(
        Column(
            Text("Confirm Action").FontSize(18).Bold(),
            Button("Close", state.CloseDialog)
        ).Width(380).Padding(24).Gap(14).Background("@surface").Radius(12)
    ).OnClose(state.CloseDialog))`
            }
          ],
          props: [
            ['if', 'expression', 'Controls whether the modal overlay is mounted.'],
            ['onClose', 'action', 'Invoked when clicking outside the dialog or pressing Escape.']
          ]
        },
        {
          id: 'comp-spacer',
          title: 'Spacer',
          lead: 'Flexible empty space (defaults to flex: 1) used inside Row or Column to push sibling elements apart.',
          keywords: ['spacer', 'flex', 'gap'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Spacer" }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Row(Text("Left"), Spacer(), Button("Right"))` }
          ],
          props: [['style.flex', 'number', 'Flex grow weight (defaults to 1 when width/height are unset).']]
        },
        {
          id: 'comp-slot',
          title: 'Slot',
          lead: 'Content projection placeholder inside reusable JSON components where caller children are injected.',
          keywords: ['slot', 'component', 'children', 'projection'],
          examples: [
            {
              label: 'Views/Components/Panel.jui.json',
              lang: 'json',
              code: `{
  "type": "Column",
  "class": "card",
  "style": { "padding": 20, "gap": 12 },
  "children": [
    { "type": "Text", "text": "{{title}}", "style": { "fontSize": 18, "fontWeight": "bold" } },
    { "type": "Slot" }
  ]
}`
            }
          ],
          props: [['(none)', '-', 'Replaced at expansion time by the caller element’s children array.']]
        },
        {
          id: 'comp-routeroutlet',
          title: 'RouterOutlet',
          badge: 'v1.3',
          lead: 'Placeholder container that automatically renders the active route from session.Router.',
          keywords: ['RouterOutlet', 'router', 'navigation', 'pages'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "RouterOutlet", "id": "mainOutlet", "style": { "flex": 1, "height": "100%" } }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `RouterOutlet().Id("mainOutlet").Flex(1).Height("100%")` }
          ],
          props: [['style.*', 'UiStyle', 'Sizing and background for the routed page viewport.']]
        }
      ]
    },

    // =========================================================================
    // 4. CONTROLS & INPUTS
    // =========================================================================
    {
      title: 'Controls & Inputs',
      pages: [
        {
          id: 'comp-text',
          title: 'Text',
          lead: 'Renders crisp GPU-antialiased text with automatic word wrapping and {{expression}} interpolation.',
          keywords: ['text', 'label', 'typography', 'heading'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Text", "id": "greeting", "text": "Hello, {{UserName}}!", "style": { "fontSize": 22, "fontWeight": "bold", "color": "@purple" } }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Text($"Hello, {state.UserName}!").Id("greeting").FontSize(22).Bold().Color("@purple")` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["greeting"].Text = "Welcome back!";\nsession["greeting"].Color = "#22C55E";` }
          ],
          props: [
            ['text', 'string', 'Text content supporting {{expr}} interpolation.'],
            ['style.fontSize / fontWeight / textAlign / fontFamily / color', 'UiStyle', 'Typography styling options.']
          ]
        },
        {
          id: 'comp-button',
          title: 'Button',
          lead: 'Interactive button supporting text labels or custom child layouts, hover/pressed styles, async Task busy protection, and keyboard activation.',
          keywords: ['button', 'click', 'onClick', 'async', 'action'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Button", "id": "saveBtn", "class": "btn-primary", "label": "Save Changes", "onClick": "SaveAsync" }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Button("Save Changes", state.SaveAsync).Id("saveBtn").Class("btn-primary")` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["saveBtn"].Click += () => Console.WriteLine("Clicked!");\nsession["saveBtn"].Background = "#22C55E";` }
          ],
          props: [
            ['label', 'string', 'Button caption (or omit and supply children for icon+text buttons).'],
            ['onClick', 'sync / async Task', 'Click handler; async Tasks automatically disable double-clicks and show busy feedback.'],
            ['disabled', 'bool / {{expr}}', 'Disables clicks and dims the button.']
          ]
        },
        {
          id: 'comp-textinput',
          title: 'TextInput',
          lead: 'Single-line editable text box with two-way bind, caret, mouse/keyboard selection, clipboard (Ctrl+C/V/X/A), undo/redo (Ctrl+Z/Y), and form validation.',
          keywords: ['TextInput', 'input', 'textbox', 'form', 'validation', 'undo'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "TextInput", "id": "emailInput", "bind": "Email", "placeholder": "you@example.com", "required": true, "onSubmit": "SubmitForm" }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `TextInput(state.Email, v => state.Email = v, "you@example.com").Id("emailInput").OnSubmit(state.SubmitForm)` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["emailInput"].Focus();\nsession["emailInput"].SelectAll();\nsession["emailInput"].TextChanged += t => ValidateEmail(t);` }
          ],
          props: [
            ['bind', 'string path', 'Two-way state binding path (or BindText(val, setter) in C#).'],
            ['placeholder', 'string', 'Hint text displayed when empty.'],
            ['maxLength', 'integer', 'Hard character limit enforced while typing.'],
            ['onSubmit', 'action', 'Invoked on Enter when validation passes.'],
            ['validation / required / minLength / pattern / errorText', 'ValidationRules', 'Declarative form validation with floating error badge.']
          ]
        },
        {
          id: 'comp-textarea',
          title: 'TextArea',
          badge: 'v1.2',
          lead: 'Multi-line scrollable text editor supporting Enter newlines, Up/Down line navigation, Ctrl+Enter submit, multi-line selection, and Ctrl+Z/Y undo/redo.',
          keywords: ['TextArea', 'multiline', 'editor', 'notes'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "TextArea", "id": "notes", "bind": "Notes", "placeholder": "Write markdown notes...", "rows": 5, "maxLength": 2000 }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `TextArea(state.Notes, v => state.Notes = v, "Write notes...", rows: 5).Id("notes").MaxLength(2000).Width("100%")` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["notes"].Focus();\nsession["notes"].Clear();` }
          ],
          props: [
            ['rows', 'integer', 'Visible line count determining default height (default 4).'],
            ['wrap', 'boolean', 'Wrap long lines (default true).'],
            ['maxLength', 'integer', 'Maximum character cap.'],
            ['onSubmit', 'action', 'Invoked on Ctrl+Enter.']
          ]
        },
        {
          id: 'comp-passwordinput',
          title: 'PasswordInput',
          badge: 'v1.2',
          lead: 'Masked password input (•) with an optional clickable eye icon to reveal/hide characters and automatic copy/cut protection.',
          keywords: ['PasswordInput', 'password', 'secret', 'login'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "PasswordInput", "id": "pwField", "bind": "Password", "placeholder": "Enter password...", "revealToggle": true }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `PasswordInput(state.Password, v => state.Password = v, "Enter password...", revealToggle: true).Id("pwField").Width(260)` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["pwField"].ErrorText = "Password must be at least 8 characters";` }
          ],
          props: [
            ['revealToggle', 'boolean', 'Shows the clickable eye reveal icon on the right (default true).'],
            ['bind / placeholder / maxLength / onSubmit', 'string / int', 'Standard text input binding and submission properties.']
          ]
        },
        {
          id: 'comp-numberinput',
          title: 'NumberInput',
          badge: 'v1.2',
          lead: 'Numeric input field with clickable -/+ stepper buttons, Up/Down arrow stepping, min/max clamping, and custom formatting.',
          keywords: ['NumberInput', 'stepper', 'numeric', 'spinbox'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "NumberInput", "id": "qty", "bind": "Quantity", "min": 1, "max": 99, "step": 1, "format": "F0" }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `NumberInput(state.Quantity, v => state.Quantity = v, min: 1, max: 99, step: 1).Id("qty").Width(160)` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["qty"].NumericValue = 10f;` }
          ],
          props: [
            ['min / max / step', 'number', 'Lower bound, upper bound, and step increment (default 1).'],
            ['format', 'string', 'Optional .NET numeric format string (e.g. "F0", "F2").'],
            ['bind / value', 'path / number', 'Two-way numeric binding or static value.']
          ]
        },
        {
          id: 'comp-checkbox',
          title: 'Checkbox',
          badge: 'v1.2',
          lead: 'Checkable box with crisp vector checkmark, optional indeterminate dash state, label, and keyboard Space/Enter toggling.',
          keywords: ['Checkbox', 'check', 'indeterminate', 'boolean'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Checkbox", "id": "termsCb", "bind": "AcceptedTerms", "label": "I agree to the license", "indeterminate": "{{IsPartial}}" }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Checkbox("I agree to the license", state.AcceptedTerms, v => state.AcceptedTerms = v).Id("termsCb")` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["termsCb"].IsChecked = true;` }
          ],
          props: [
            ['bind', 'bool path', 'Two-way boolean binding.'],
            ['label', 'string', 'Text displayed next to the checkbox.'],
            ['indeterminate', 'bool / {{expr}}', 'Draws a horizontal dash; clicking transitions to checked.']
          ]
        },
        {
          id: 'comp-radiogroup',
          title: 'RadioGroup',
          badge: 'v1.2',
          lead: 'Single-selection radio button group supporting vertical column or horizontal row layouts with arrow-key navigation.',
          keywords: ['RadioGroup', 'radio', 'options', 'choice'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "RadioGroup",
  "id": "planRadio",
  "bind": "Plan",
  "direction": "row",
  "options": [
    { "value": "free", "label": "Free" },
    { "value": "pro", "label": "Pro" },
    { "value": "team", "label": "Team" }
  ]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `RadioGroup(state.Plan, v => state.Plan = v,
    [new("free", "Free"), new("pro", "Pro"), new("team", "Team")],
    direction: "row").Id("planRadio")`
            }
          ],
          props: [
            ['bind', 'string path', 'Bound selected option value.'],
            ['options', 'string[] | { value, label }[]', 'Selectable radio items.'],
            ['direction', 'column | row', 'Stacking direction (default column).']
          ]
        },
        {
          id: 'comp-toggle',
          title: 'Toggle',
          lead: 'Smoothly animated pill switch bound to a bool or State<bool>.',
          keywords: ['Toggle', 'switch', 'boolean'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Toggle", "id": "darkToggle", "bind": "IsDarkMode", "label": "Dark Mode" }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Toggle("Dark Mode", state.IsDarkMode, v => state.IsDarkMode = v).Id("darkToggle")` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["darkToggle"].IsChecked = false;` }
          ],
          props: [
            ['bind', 'bool path', 'Two-way boolean binding.'],
            ['label', 'string', 'Optional label displayed next to the switch.']
          ]
        },
        {
          id: 'comp-slider',
          title: 'Slider',
          lead: 'Draggable numeric range slider with step snapping, Left/Right stepping, and Shift+Arrow 10× coarse stepping.',
          keywords: ['Slider', 'range', 'numeric'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Slider", "id": "volSlider", "bind": "Volume", "min": 0, "max": 100, "step": 5, "style": { "width": 240 } }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Slider(state.Volume, v => state.Volume = v, min: 0, max: 100, step: 5).Id("volSlider").Width(240)` }
          ],
          props: [
            ['bind', 'numeric path', 'Bound int/float/double property.'],
            ['min / max / step', 'number', 'Range bounds and snap increment.']
          ]
        },
        {
          id: 'comp-select',
          title: 'Select',
          lead: 'Dropdown option selector with floating popup overlay, Up/Down/Enter/Escape keyboard navigation, and type-ahead letter search.',
          keywords: ['Select', 'dropdown', 'combobox', 'picker'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Select",
  "id": "filterSelect",
  "bind": "Filter",
  "placeholder": "Choose status...",
  "options": [
    { "value": "all", "label": "All Tasks" },
    { "value": "active", "label": "Active" },
    { "value": "done", "label": "Completed" }
  ],
  "style": { "width": 200 }
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `Select(state.Filter, v => state.Filter = v,
    [new("all", "All Tasks"), new("active", "Active"), new("done", "Completed")],
    "Choose status...").Id("filterSelect").Width(200)`
            }
          ],
          props: [
            ['bind', 'string path', 'Bound selected option value.'],
            ['options', 'string[] | { value, label }[]', 'Dropdown items.'],
            ['placeholder', 'string', 'Fallback label when value is empty.']
          ]
        },
        {
          id: 'comp-tabs',
          title: 'Tabs',
          badge: 'v1.2',
          lead: 'Horizontal tab navigation bar supporting underline and pill visual variants with Left/Right keyboard switching.',
          keywords: ['Tabs', 'navigation', 'segmented'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Tabs",
  "id": "viewTabs",
  "bind": "ActiveTab",
  "variant": "pill",
  "tabs": [
    { "value": "overview", "label": "Overview" },
    { "value": "metrics", "label": "Metrics" },
    { "value": "logs", "label": "Logs" }
  ]
}`
            },
            {
              label: 'Pure C# (UI.*)',
              lang: 'csharp',
              code: `Tabs(state.ActiveTab, v => state.ActiveTab = v,
    [new("overview", "Overview"), new("metrics", "Metrics"), new("logs", "Logs")],
    variant: "pill").Id("viewTabs")`
            }
          ],
          props: [
            ['bind', 'string path', 'Active tab value.'],
            ['tabs / options', 'string[] | { value, label }[]', 'Tab definitions.'],
            ['variant', 'underline | pill', 'Visual style (default underline).']
          ]
        },
        {
          id: 'comp-progressbar',
          title: 'ProgressBar',
          badge: 'v1.2',
          lead: 'Horizontal progress bar supporting determinate value/max, percentage label, and 60 FPS indeterminate shimmer.',
          keywords: ['ProgressBar', 'progress', 'loading', 'bar'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "ProgressBar", "id": "uploadBar", "bind": "UploadPercent", "max": 100, "showLabel": true, "style": { "width": 280 } }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `ProgressBar(state.UploadPercent, 100f, showLabel: true).Id("uploadBar").Width(280)` },
            { label: 'Code-Behind (ElementRef)', lang: 'csharp', code: `session["uploadBar"].NumericValue = 85f;` }
          ],
          props: [
            ['value / bind', 'number / {{expr}} / path', 'Current progress value.'],
            ['max', 'number', 'Maximum progress value (default 100).'],
            ['indeterminate', 'bool / {{expr}}', 'Enables continuous sliding loading bar.'],
            ['showLabel', 'boolean', 'Displays right-aligned percentage text.']
          ]
        },
        {
          id: 'comp-spinner',
          title: 'Spinner',
          badge: 'v1.2',
          lead: 'GPU-antialiased continuous circular loading spinner with configurable diameter, stroke width, and accent color.',
          keywords: ['Spinner', 'loading', 'busy', 'indicator'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Spinner", "size": 28, "strokeWidth": 3, "style": { "color": "@accent" } }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Spinner(size: 28f, strokeWidth: 3f).Color("@accent")` }
          ],
          props: [
            ['size', 'number', 'Diameter in pixels (default 24).'],
            ['strokeWidth', 'number', 'Arc stroke thickness in pixels.'],
            ['style.color', 'color / @token', 'Arc color (defaults to @accent).']
          ]
        },
        {
          id: 'comp-divider',
          title: 'Divider',
          badge: 'v1.2',
          lead: 'Crisp horizontal or vertical hairline separator with optional centered text label.',
          keywords: ['Divider', 'separator', 'hr', 'line'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Divider", "orientation": "horizontal", "label": "OR", "style": { "width": "100%" } }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Divider("OR").Width("100%")` }
          ],
          props: [
            ['orientation', 'horizontal | vertical', 'Line orientation (default horizontal).'],
            ['label', 'string', 'Optional centered label splitting a horizontal divider.']
          ]
        }
      ]
    },

    // =========================================================================
    // 5. DATA, MEDIA & CUSTOM WIDGETS
    // =========================================================================
    {
      title: 'Data, Media & Custom',
      pages: [
        {
          id: 'comp-table',
          title: 'Table',
          lead: 'Virtualized sortable DataTable with sticky headers, row selection, keyboard Up/Down/Enter navigation, and zero-reflection ITableRowAccessor support.',
          keywords: ['Table', 'datagrid', 'sort', 'rows', 'ITableRowAccessor'],
          examples: [
            {
              label: 'JSONC (.jui.json)',
              lang: 'json',
              code: `{
  "type": "Table",
  "id": "ordersTable",
  "items": "Orders",
  "rowKey": "id",
  "sortBy": "{{SortCol}}",
  "sortDir": "{{SortDir}}",
  "selectedRow": "{{SelectedOrderId}}",
  "onSort": "SortBy",
  "onRowClick": "SelectOrder",
  "columns": [
    { "key": "id", "header": "ID", "width": 80, "align": "right" },
    { "key": "customer", "header": "Customer", "flex": 1, "sortable": true },
    { "key": "total", "header": "Total", "width": 110, "align": "right" }
  ],
  "style": { "flex": 1, "width": "100%" }
}`
            },
            {
              label: 'Pure C# (UI.* + ITableRowAccessor)',
              lang: 'csharp',
              code: `Table(
    [
        new TableColumn("id", "ID", Width: 80, Align: TextAlign.Right),
        new TableColumn("customer", "Customer", Flex: 1),
        new TableColumn("total", "Total", Width: 110, Align: TextAlign.Right)
    ],
    state.Orders.Cast<object?>()
)
.Id("ordersTable").RowKey("id")
.OnSort(col => state.SortBy(col))
.OnRowClick(row => state.SelectOrder((OrderRow)row!))
.Flex(1).Width("100%")`
            }
          ],
          props: [
            ['items', 'expression / IEnumerable', 'Collection of row models (implement ITableRowAccessor for zero-reflection AOT).'],
            ['columns', 'TableColumn[]', 'Column definitions: key, header, width, flex, sortable, align.'],
            ['rowKey / selectedRow / sortBy / sortDir', 'string', 'Selection and sort indicator bindings.'],
            ['onSort / onRowClick', 'action', 'Header sort and row click handlers.']
          ]
        },
        {
          id: 'comp-image',
          title: 'Image',
          lead: 'Renders cached PNG, JPEG, or WebP images with contain, cover, or fill aspect-ratio fitting and rounded corner clipping.',
          keywords: ['Image', 'png', 'jpg', 'picture', 'media'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Image", "src": "Assets/avatar.png", "fit": "cover", "style": { "width": 64, "height": 64, "borderRadius": 32 } }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Image("Assets/avatar.png", fit: "cover").Size(64, 64).Radius(32)` }
          ],
          props: [
            ['src', 'string', 'Relative (to Views dir) or absolute file path.'],
            ['fit', 'contain | cover | fill', 'Aspect ratio scaling mode (default contain).']
          ]
        },
        {
          id: 'comp-svg',
          title: 'Svg',
          lead: 'Renders crisp DPI-independent vector SVG path data with fill or stroke styling and theme color tinting.',
          keywords: ['Svg', 'icon', 'vector', 'path'],
          examples: [
            { label: 'JSONC (.jui.json)', lang: 'json', code: `{ "type": "Svg", "path": "M12 2L15 8L22 9L17 14L18 21L12 18L6 21L7 14L2 9L9 8Z", "viewBox": "0 0 24 24", "style": { "width": 24, "height": 24, "color": "@warning" } }` },
            { label: 'Pure C# (UI.*)', lang: 'csharp', code: `Svg("M12 2L15 8L22 9L17 14L18 21L12 18L6 21L7 14L2 9L9 8Z", "0 0 24 24").Size(24, 24).Color("@warning")` }
          ],
          props: [
            ['path', 'string', 'SVG path d attribute data.'],
            ['viewBox', 'string', 'Coordinate viewBox (e.g. "0 0 24 24").'],
            ['strokeWidth / fill', 'number / bool', 'Outlined stroke width and fill toggle.']
          ]
        },
        {
          id: 'comp-custom',
          title: 'Custom Skia Widgets (ICustomSkiaWidget)',
          lead: 'Drop directly down to SkiaSharp SKCanvas for custom charts, sparklines, audio waveforms, or CAD viewports.',
          keywords: ['custom', 'ICustomSkiaWidget', 'SKCanvas', 'chart', 'sparkline'],
          examples: [
            {
              label: 'Register in C#',
              lang: 'csharp',
              code: `app.RegisterWidget("Sparkline", ctx =>
{
    using var paint = new SKPaint { Color = SKColors.DeepSkyBlue, StrokeWidth = 2f, Style = SKPaintStyle.Stroke, IsAntialias = true };
    ctx.Canvas.DrawLine(ctx.Rect.Left, ctx.Rect.Bottom, ctx.Rect.Right, ctx.Rect.Top, paint);
});`
            },
            {
              label: 'Use in JSONC or Pure C#',
              lang: 'json',
              code: `{ "type": "Sparkline", "style": { "width": 220, "height": 64 } }`
            }
          ],
          props: [
            ['ctx.Canvas / ctx.Rect / ctx.Node / ctx.Style / ctx.Opacity', 'CustomWidgetRenderContext', 'Full SkiaSharp drawing context passed every frame.']
          ]
        }
      ]
    },

    // =========================================================================
    // 6. TOOLING & PLATFORMS
    // =========================================================================
    {
      title: 'Tooling & Platforms',
      pages: [
        {
          id: 'ide-designers',
          title: 'Visual Studio & VS Code Designers',
          lead: 'Two-way split-screen visual designers with Toolbox insertion, Paint-style HSV color picker, multi-select classes, live mock state, and C# [JsonSharpPreview].',
          keywords: ['visual studio', 'vscode', 'designer', 'visualizer', 'JsonSharpPreview', 'preview'],
          blocks: [
            { type: 'h2', id: 'vs-designer', text: 'Visual Studio & VS Code Features' },
            {
              type: 'ul',
              items: [
                '<strong>Auto-docked split layout:</strong> Opening any <code>*.jui.json</code> file opens the live GPU-rendered Skia preview side-by-side.',
                '<strong>Toolbox &amp; Outline:</strong> Insert any of the 26+ built-in or custom project components directly into the selected container with native <code>Ctrl+Z</code> undo.',
                '<strong>Properties Inspector:</strong> Edit <code>id</code>, <code>text</code>, <code>label</code>, multi-select <code>class</code> checkboxes, Paint-style HSV/RGBA/Hex color picker, and layout presets—commits automatically on blur.',
                '<strong>Draft-04 IntelliSense:</strong> Auto-completes widget types, <code>@theme</code> tokens, and <code>styles.json</code> classes.'
              ]
            },
            { type: 'h2', id: 'csharp-preview', text: '[JsonSharpPreview] for Pure C# Views' },
            {
              type: 'code',
              label: 'Annotate Static C# Preview Methods',
              lang: 'csharp',
              code: `using JsonSharp.Core.Preview;

[JsonSharpPreview("User Card", Width = 640, Height = 420, ThemePreset = "fluent")]
public static ElementBuilder PreviewUserCard() =>
    Column(Text("Jane Doe").FontSize(22).Bold()).Padding(24).Background("@surface");`
            },
            {
              type: 'code',
              label: 'Render C# Preview via CLI',
              lang: 'bash',
              code: `dotnet JsonSharp.PreviewHost.dll --preview-assembly bin/Debug/net11.0/MyApp.dll --name "User Card" --out preview.png`
            }
          ]
        },
        {
          id: 'embedded-web',
          title: 'Embedded Hosts (WPF, WinForms) & Web Canvas',
          badge: 'v2.0',
          lead: 'Embed JsonSharp views inside existing WPF or Windows Forms applications, or render them onto an HTML5 <canvas> in WebAssembly.',
          keywords: ['wpf', 'winforms', 'web', 'wasm', 'blazor', 'canvas', 'embed', 'JsonSharpWpfHost', 'JsonSharpWinFormsHost', 'WebCanvasHost'],
          blocks: [
            { type: 'h2', id: 'wpf-host', text: '1. Embed Inside WPF (JsonSharp.Wpf)' },
            {
              type: 'code',
              label: 'MainWindow.xaml.cs',
              lang: 'csharp',
              code: `using JsonSharp.Wpf;

var host = new JsonSharpWpfHost { Session = myUiSession };
MyWpfGrid.Children.Add(host);`
            },
            { type: 'h2', id: 'winforms-host', text: '2. Embed Inside Windows Forms (JsonSharp.WinForms)' },
            {
              type: 'code',
              label: 'MainForm.cs',
              lang: 'csharp',
              code: `using JsonSharp.WinForms;

var host = new JsonSharpWinFormsHost
{
    Dock = DockStyle.Fill,
    Session = myUiSession
};
Controls.Add(host);`
            },
            { type: 'h2', id: 'web-host', text: '3. HTML5 Canvas / WebAssembly Bridge (JsonSharp.Web)' },
            {
              type: 'code',
              label: 'Blazor / WASM Interop',
              lang: 'csharp',
              code: `using JsonSharp.Web;

var webHost = new WebCanvasHost(myUiSession);

// Called from requestAnimationFrame in JS (see WebCanvasHost.CanvasBridgeJs):
byte[] rgbaPixels = webHost.RenderFrameRgba(canvasWidth, canvasHeight, devicePixelRatio, deltaSeconds);

// Forward DOM pointer & keyboard events:
webHost.OnPointerMove(x, y);
webHost.OnPointerDown(x, y, domButton);
webHost.OnPointerUp(x, y);
webHost.OnDomKeyDown("Enter", ctrl: false, shift: false, alt: false);`
            }
          ]
        }
      ]
    }
  ]
};
