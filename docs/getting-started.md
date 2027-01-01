# Getting Started with JsonSharp

JsonSharp is a declarative JSONC UI framework for **.NET 11**, rendered on the GPU with **SkiaSharp** + **Silk.NET**, featuring live hot-reload in development and zero-reflection **Roslyn `$model` source generation** in production.

---

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/)
- Linux, Windows, or macOS with OpenGL 3.3+ support

---

## Quick Start with `dotnet new jsonsharp`

Install the local starter template from the repository and scaffold a new app:

```bash
dotnet new install ./templates/JsonSharp.AppTemplate
dotnet new jsonsharp -n MyJsonSharpApp
cd MyJsonSharpApp
dotnet run
```

---

## Project Structure

```text
MyJsonSharpApp/
├── Program.cs                 # Creates UiSession and launches SkiaApp
├── AppState.cs                # Reactive State<T> model & action methods
└── Views/
    ├── app.jui.json           # Root JSONC view markup
    ├── app.preview.json       # Mock state for VS Code / Visual Studio Live Visualizer
    ├── styles.json            # Global stylesheet classes (supports "extends")
    ├── theme.json             # Optional Dark/Light @theme design tokens
    ├── Components/            # Auto-loaded reusable components (*.jui.json)
    └── Pages/                 # Auto-loaded multi-page views (*.jui.json)
```

---

## Hot-Reload vs. Zero-Reflection Compiled `$model` Mode

### 1. Live Hot-Reload (Development)

```csharp
using var session = UiSession.FromFile("Views/app.jui.json", state, enableHotReload: true);
using var app = new SkiaApp(session, new SkiaWindowOptions { Title = "My App", Width = 1080, Height = 740 });
app.Run();
```

Save any `.jui.json`, `styles.json`, or `theme.json` file while the app is running to hot-reload instantly — syntax errors appear as a non-fatal overlay banner until fixed.

### 2. Zero-Reflection Compiled Mode (Production / NativeAOT)

Add `"$model": "MyNamespace.AppState"` to your root `.jui.json` file and include `<AdditionalFiles Include="Views\**\*.jui.json" />` in your `.csproj`. The `JsonSharp.Generators` Roslyn source generator compiles your markup, bindings, loops, actions, and components into strongly-typed C# at build time (reporting compile-time `JSUI001–JSUI005` diagnostics for typos!).

```csharp
using var session = UiSession.FromCompiled(
    GeneratedViews.AppView.CreateCompiledBuilder(),
    state,
    GeneratedViews.GeneratedComponentRegistrar.RegisterAll(),
    theme,
    styleSheet: styleSheet,
    baseDirectory: viewDir);
```

Run the included Demo in either mode:

```bash
# Hot-reload mode
dotnet run --project samples/JsonSharp.Demo

# Zero-reflection compiled mode
dotnet run --project samples/JsonSharp.Demo -- --compiled
```

---

## IDE Visualizers

- **VS Code:** Run `bash tools/vscode-jsonsharp/install.sh`, reload VS Code, open any `.jui.json`, and click **Open Live Visualizer** (includes two-way visual property editing, `+ Widgets` palette, box-model inspector, and context-aware IntelliSense).
- **Visual Studio (Windows):** Build `JsonSharp.slnx`, open `tools/JsonSharp.VisualStudio/JsonSharp.VisualStudio.slnx`, and press **F5**.
