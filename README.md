# JsonSharp

A declarative **JSONC UI framework for C# (.NET 11)** rendered on the GPU with **SkiaSharp** and **Silk.NET**, featuring Vue/Angular-style bindings, live hot-reload, zero-reflection Roslyn `$model` compilation, and interactive **VS Code** & **Visual Studio** Live Visualizers.

---

## Highlights (v1.0)

- **Declarative JSONC Markup & Hot-Reload:** Edit `.jui.json`, `styles.json`, or `theme.json` while running for instant sub-frame updates with non-fatal error overlays.
- **Zero-Reflection Roslyn Source Generator (`$model`):** Compiles `.jui.json` views, expressions, loops, actions, and components into strongly-typed C# at build time with `JSUI001–JSUI005` diagnostics — ready for trimming and NativeAOT.
- **2-Pass Layout Engine & Responsive Breakpoints:** `Column`, `Row`, `Grid` (auto-collapsing `< 640px`), `Wrap`, `Box`, `ScrollView`, `VirtualList` (10,000+ rows at 60 FPS), `Table` (sortable, sticky headers, row selection), plus `smStyle` / `mdStyle` / `lgStyle`.
- **Rich Controls & Overlays:** `Button`, `TextInput` (selection, caret, clipboard), `Select` dropdown, `Toggle`, `Slider`, `Image`, vector `Svg`, `Modal`, `ToastHub` snackbars, right-click `contextMenu`, hover `tooltip`, drag-and-drop (`$dragData`), global `shortcuts` (`Ctrl+K` Command Palette), and ARIA metadata (`role`, `ariaLabel`).
- **Async Actions & Form Validation:** First-class `async Task` / `ValueTask` event handlers with busy-state protection, thread-safe UI dispatch, and declarative `validation` rules (`required`, `minLength`, `maxLength`, `pattern`).
- **Styling, Themes & Motion:** Global `styles.json` with `"extends"` class inheritance, `@theme` dark/light design tokens, GPU drop shadows, `transition` easing, transforms, keyframe `animation` presets (`spin`, `pulse`, `scaleIn`, `fadeIn`, `slideUp`, `bounce`), and `ICustomSkiaWidget` for custom SkiaSharp rendering.
- **Two-Way IDE Visualizers:** Live Skia preview inside VS Code and Visual Studio with box-model inspector, `+ Widgets` palette, direct JSONC property editing, color swatches, and `$model` IntelliSense.

---

## Architecture

```mermaid
flowchart LR
    JUI[".jui.json + styles.json + theme.json"] --> Parser["JsonSharp.Core<br/>Parser / Reconciler / Layout"]
    JUI --> Gen["JsonSharp.Generators<br/>Roslyn $model C# Source Gen"]
    Gen --> Session["UiSession<br/>State&lt;T&gt;, Async, Toasts, Validation"]
    Parser --> Session
    Session --> Skia["JsonSharp.Skia<br/>Silk.NET OpenGL + SkiaSharp GPU"]
    Session --> Host["JsonSharp.PreviewHost<br/>NDJSON Server + CLI Render"]
    Host --> IDE["VS Code & Visual Studio<br/>Two-Way Live Visualizers"]
```

---

## Quick Start

### Prerequisites
- [.NET 11 SDK](https://dotnet.microsoft.com/)

### Build, Test & Run Demo

```bash
dotnet build JsonSharp.slnx
dotnet test JsonSharp.slnx

# Live hot-reload mode
dotnet run --project samples/JsonSharp.Demo

# Zero-reflection compiled $model mode
dotnet run --project samples/JsonSharp.Demo -- --compiled
```

### Scaffold a New App (`dotnet new jsonsharp`)

```bash
dotnet pack JsonSharp.slnx -c Release -o artifacts/nupkg
dotnet new install ./templates/JsonSharp.AppTemplate
dotnet new jsonsharp -n MyJsonSharpApp
```

### Install VS Code Live Visualizer (`v1.0.0`)

```bash
bash tools/vscode-jsonsharp/install.sh
```

Reload VS Code (`Ctrl+Shift+P` → `Developer: Reload Window`), open `samples/JsonSharp.Demo/Views/app.jui.json`, and click **Open Live Visualizer** in the top-right editor toolbar.

### Local Full Release Verification

Run the zero-cost local verification script to verify Debug + Release builds, all unit tests, NuGet `.nupkg` packing, `dotnet new jsonsharp` end-to-end scaffolding, JSON schemas, and `.vsix` packaging:

```bash
bash scripts/verify-release.sh
```

---

## Documentation

- [Getting Started](docs/getting-started.md) — Project setup, hot-reload vs compiled `$model`, and IDE visualizers.
- [Widgets & Layout](docs/widgets-and-layout.md) — All built-in widgets, responsive breakpoints, `VirtualList`, and `Table`.
- [Styling, Themes & Animations](docs/styling-and-animations.md) — `styles.json`, `@theme` tokens, transitions, transforms, and keyframe animations.
- [Interactivity & Custom Widgets](docs/interactivity-and-custom-widgets.md) — Async handlers, form validation, toasts, drag-and-drop, context menus, shortcuts, ARIA, and `ICustomSkiaWidget`.

---

## License

This project is licensed under the [MIT License](LICENSE).
