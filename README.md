# JsonSharp v2.0

A high-performance, GPU-accelerated **UI framework for C# (.NET 11 + SkiaSharp)** supporting **Declarative JSONC (`.jui.json`)**, **Pure C# Fluent UI Builder (zero JSON)**, and **Hybrid** authoring — with live hot-reload, zero-reflection Roslyn `$model` compilation, WPF/WinForms embedded hosts, WebAssembly Canvas bridge, and interactive **Visual Studio** & **VS Code** designers.

📚 **Full Documentation & Interactive Component Wiki:** **[https://lucasriechelmann.github.io/JsonSharp/](https://lucasriechelmann.github.io/JsonSharp/)**

---

## Packages & Extensions (`v2.0.0`)

| Package / Extension | Purpose |
| --- | --- |
| **`JsonSharp.Core`** | Layout engine, reconciler, reactive state, `ElementRef` code-behind, C# Fluent Builder (`UI.*`), `UiRouter`, `UiDialogService`, `UiTheme` presets, `StyleSheet`, animations |
| **`JsonSharp.Skia`** | Silk.NET OpenGL + SkiaSharp GPU desktop host (`SkiaApp`, `SkiaApplication` multi-window, `NativeFileDialogs`, `SkiaHostController`) |
| **`JsonSharp.Generators`** | Zero-reflection Roslyn source generator for `$model` compiled views + WPF `x:Name`-style `Ids` & `Refs` |
| **`JsonSharp.Templates`** | Project templates: `dotnet new jsonsharp`, `dotnet new jsonsharp-cs`, and `dotnet new jsonsharp-dashboard` |
| **`JsonSharp.Wpf`** | Embeddable WPF `FrameworkElement` host (`JsonSharpWpfHost`) |
| **`JsonSharp.WinForms`** | Embeddable Windows Forms `Control` host (`JsonSharpWinFormsHost`) |
| **`JsonSharp.Web`** | WebAssembly / HTML5 `<canvas>` RGBA & DOM event bridge (`WebCanvasHost`) |
| **Visual Studio Extension** | Live split-screen Skia designer, Toolbox, Properties pane (HSV color picker + multi-select classes), and JSON IntelliSense |
| **VS Code Extension** | Live Skia preview, box-model inspector, two-way JSONC editor, and `$model` / `@theme` IntelliSense |

---

## Quick Start

### Install the Project Templates
```bash
dotnet new install JsonSharp.Templates
```

### Scaffold a Desktop App
```bash
# Declarative JSONC (.jui.json) + Live Hot-Reload + Visual Designer
dotnet new jsonsharp -n MyJsonApp

# Pure C# Fluent UI Builder (Zero JSON files)
dotnet new jsonsharp-cs -n MyCSharpApp

# Multi-Page Dashboard (UiRouter + Table + Dialogs + Native File Picker)
dotnet new jsonsharp-dashboard -n MyDashboardApp
```

### Run from Source
```bash
dotnet build JsonSharp.slnx
dotnet test JsonSharp.slnx

# Live hot-reload demo
dotnet run --project samples/JsonSharp.Demo

# Zero-reflection compiled $model demo
dotnet run --project samples/JsonSharp.Demo -- --compiled
```

---

## Highlights (`v2.0.0`)

- **3 Authoring Modes on One Engine:** Author views in `.jui.json` (with Visual Studio / VS Code two-way designers), purely in C# with `using static JsonSharp.Core.UI;`, or combine both via `session["slot"].SetChildren(...)` and `RegisterCodeComponent(...)`.
- **Component `id` & Code-Behind (`ElementRef` + Roslyn `Refs`):** Mutate properties/styles persistently across re-renders (`session["resetBtn"].Background = "#22C55E"`), attach runtime events (`Click`, `Submit`, `TextChanged`), and run imperative actions (`Focus()`, `SelectAll()`, `ScrollIntoView()`).
- **26+ Built-In Components:** `Column`, `Row`, `Grid`, `Wrap`, `Box`, `ScrollView`, `VirtualList`, `Table`, `Modal`, `Spacer`, `Slot`, `RouterOutlet`, `Text`, `Button`, `TextInput`, `TextArea`, `PasswordInput`, `NumberInput`, `Checkbox`, `RadioGroup`, `Toggle`, `Slider`, `Select`, `Tabs`, `ProgressBar`, `Spinner`, `Divider`, `Image`, `Svg`, plus `ICustomSkiaWidget`.
- **Desktop App Batteries Included:** `UiRouter`, awaitable `UiDialogService` (`ConfirmAsync`, `PromptAsync`, `ShowAsync<T>`), cross-platform `NativeFileDialogs`, `SkiaApplication` multi-window, `IWindowController`, 5 built-in `UiTheme` presets (`Catppuccin`, `Fluent`, `Nord`, `MinimalLight`, `HighContrast`), and `[JsonSharpPreview]` C# preview rendering.
- **Zero-Warning NativeAOT & Embedded/Web Hosts:** 0 trim/AOT warnings across `Core`, `Skia`, and `Generators`, plus `JsonSharp.Wpf`, `JsonSharp.WinForms`, and `JsonSharp.Web`.

---

## License

This project is licensed under the [MIT License](LICENSE).
