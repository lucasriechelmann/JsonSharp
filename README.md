# JsonSharp

A lightweight, experimental declarative UI framework for **C# / .NET 11** powered by **JSONC markup**, **SkiaSharp**, and **Silk.NET**.

JsonSharp explores what happens when your UI markup is pure JSON with comments & trailing commas: instant editor autocomplete via generated JSON Schema, live hot-reload without losing application state, pixel-accurate IDE visualizers, and an optional Roslyn source generator that compiles `.jui.json` views into C# at build time.

---

## Features

- **JSONC Markup + Vue/Angular-Style Bindings**
  - String & expression interpolation (`{{count}}`, `{{count * 2}}`, `{{active ? '#89B4FA' : '#313244'}}`)
  - Dynamic style bindings (colors, `%` widths, opacity, typography, layout)
  - Control flow directives: `"if"` conditionals and `"for": "item in items"` loops with `"key"` reconciliation
  - Event handlers: `"onClick": "Increment"` or parameterized `"onClick": "DeleteTask(task.id)"`, plus `"onSubmit"`
- **Reactive State & Keyed Tree Diffing**
  - `State<T>` signals for automatic invalidation, plus plain C# property support
  - Virtual `UiNode` reconciler that preserves focus, hover, press, caret, and scroll offsets across updates
- **Flexbox / Grid / Wrap Layout & GPU Rendering (`SkiaSharp` + `Silk.NET`)**
  - 2-pass `Measure` / `Arrange` layout engine (`Column`, `Row`, `Grid`, `Wrap`, `Box`, `Text`, `Button`, `TextInput`, `Select`, `Toggle`, `Slider`, `Image`, `Modal`, `ScrollView`, `Spacer`, `Slot`)
  - Responsive breakpoint styles (`smStyle`, `mdStyle`, `lgStyle`) + automatic `Grid` column collapse on narrow viewports
  - Full desktop input: click-to-caret, text selection (`Shift+Arrows`, `Ctrl+A`, double-click), clipboard (`Ctrl+C`/`V`/`X`), and `Tab`/`Shift+Tab` keyboard focus cycling with focus rings
  - OpenGL + SkiaSharp hardware-accelerated canvas with HiDPI scaling, GPU Gaussian drop shadows (`shadow`), smooth cubic ease-out `transition` animations (0% idle GPU), native OS cursors, and Unicode font fallback
- **Global Stylesheets (`styles.json`) & Design Tokens (`theme.json`)**
  - CSS-like classes with `"extends"` inheritance, dynamic `"class"` composition, and `@theme` Light/Dark tokens (`@bg`, `@surface`, `@accent`, `@text`, `@shadow`)
- **Reusable Multi-File Components & Pages**
  - Drop reusable components into `Views/Components/*.jui.json` (with props + `Slot`) and pages into `Views/Pages/*.jui.json`
- **Live Hot-Reload & JSON Schema DX**
  - Watches views, components, pages, `styles.json`, and `theme.json`, preserving live C# state on save, with an in-window error overlay on syntax errors
  - Automatically generates `jsonsharp.schema.json`
- **Zero-Reflection Strongly-Typed Roslyn Source Generator (`JsonSharp.Generators`)**
  - Declare `"$model": "YourNamespace.YourState"` in `.jui.json` to compile views, components & pages into zero-reflection typed C# builders (`GeneratedViews.<Name>View.CreateCompiledBuilder()`) with compile-time diagnostics (`JSUI001`–`JSUI005`)
- **Pixel-Accurate IDE Visualizers, IntelliSense & Two-Way Visual Builder (VS Code & Visual Studio)**
  - Shared headless SkiaSharp sidecar (`tools/JsonSharp.PreviewHost`) with box-model inspector, node tree, `$model`/`@theme`/`class` IntelliSense, inline color swatches, **Two-Way Visual Property Editor**, and **`+ Widgets` Palette** (insert, reorder up/down, delete with `Ctrl+Z` undo)

---

## Example Markup

```jsonc
{
  "$schema": "./jsonsharp.schema.json",
  "type": "Column",
  "style": { "padding": 24, "gap": 16, "background": "#181825", "align": "stretch" },
  "children": [
    {
      "type": "Text",
      "text": "Completed: {{completedCount}} ({{progressPercent}}%)",
      "style": { "fontSize": 22, "fontWeight": "bold", "color": "#A6E3A1" }
    },
    {
      "type": "Row",
      "style": { "gap": 10 },
      "children": [
        {
          "type": "TextInput",
          "bind": "newTaskText",
          "placeholder": "Type a new task and press Enter...",
          "onSubmit": "AddTask",
          "style": { "flex": 1 }
        },
        {
          "type": "Button",
          "label": "+ Add Task",
          "onClick": "AddTask",
          "style": { "background": "#89B4FA", "color": "#11111B", "borderRadius": 8 },
          "hoverStyle": { "background": "#B4BEFE" }
        }
      ]
    }
  ]
}
```

---

## Solution Structure

```text
JsonSharp.slnx
├── src/
│   ├── JsonSharp.Core/           # JSONC parser, styles, bindings, State<T>, diffing, layout, hot-reload, schema
│   ├── JsonSharp.Skia/           # Silk.NET OpenGL/Input host, SkiaSharp renderer, hit-testing, font fallback
│   └── JsonSharp.Generators/     # Roslyn incremental source generator (.jui.json -> C#)
├── samples/
│   └── JsonSharp.Demo/           # Interactive Task Dashboard demo (app.jui.json + StatCard & FilterTab components)
├── tests/
│   └── JsonSharp.Core.Tests/     # xUnit tests for parser, layout, bindings, diffing, widgets & PreviewHost
└── tools/
    ├── JsonSharp.PreviewHost/    # Headless .NET 11 + SkiaSharp NDJSON/CLI preview renderer
    ├── vscode-jsonsharp/         # Zero-dependency VS Code Live Visualizer extension
    └── JsonSharp.VisualStudio/   # Visual Studio Tool Window extension (VisualStudio.Extensibility SDK)
```

---

## Getting Started

### Prerequisites
- [.NET 11 SDK](https://dotnet.microsoft.com/)

### Build & Run Tests

```bash
dotnet build JsonSharp.slnx
dotnet test JsonSharp.slnx
```

### Run the Interactive Demo

```bash
# Live hot-reload mode — edit samples/JsonSharp.Demo/Views/app.jui.json or Views/Components/*.jui.json while running!
dotnet run --project samples/JsonSharp.Demo

# Compiled mode — uses Roslyn source-generated C# views with zero runtime JSON parsing
dotnet run --project samples/JsonSharp.Demo -- --compiled
```

---

## IDE Visualizers

### VS Code (Linux / macOS / Windows)

Package and install the zero-dependency `.vsix` extension (no `npm` required):

```bash
bash tools/vscode-jsonsharp/install.sh
```

Reload VS Code (`Ctrl+Shift+P` → `Developer: Reload Window`), open `samples/JsonSharp.Demo/Views/app.jui.json`, and click the **Open Live Visualizer** icon in the top-right editor bar (or run `JsonSharp: Open Live Visualizer`).

### Visual Studio (Windows)

1. Run `dotnet build JsonSharp.slnx` once so `tools/JsonSharp.PreviewHost` is built.
2. Open `tools/JsonSharp.VisualStudio/JsonSharp.VisualStudio.slnx` in Visual Studio (with the **Visual Studio extension development** workload installed).
3. Press **F5** to launch the Experimental Instance, open any `.jui.json` file, and open **Tools → JsonSharp Live Visualizer**.

### Headless CLI Render

```bash
dotnet run --project tools/JsonSharp.PreviewHost -- \
  --render samples/JsonSharp.Demo/Views/app.jui.json \
  --out preview.png --width 960 --height 720
```

### Pack NuGet Packages & Install `dotnet new jsonsharp` Template

```bash
# Pack JsonSharp.Core, JsonSharp.Skia, and JsonSharp.Generators (.nupkg)
dotnet pack JsonSharp.slnx -c Release -o artifacts/nupkg

# Install the local starter template and scaffold a new app
dotnet new install ./templates/JsonSharp.AppTemplate
dotnet new jsonsharp -n MyJsonSharpApp
```

---

## License

This project is licensed under the [MIT License](LICENSE).
