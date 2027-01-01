# JsonSharp Live Visualizer & IntelliSense for VS Code

Live, pixel-accurate **SkiaSharp** preview, two-way visual property editor, box-model inspector, and C# `$model` / `@theme` IntelliSense for **[JsonSharp](https://github.com/lucasriechelmann/JsonSharp)** (`.jui.json`) declarative UI markup.

## Features

- **Pixel-Accurate Live SkiaSharp Preview:** Edit `.jui.json`, `styles.json`, or `theme.json` side-by-side and see sub-frame SkiaSharp renders update automatically as you type.
- **Two-Way Visual Editing & `+ Widgets` Palette:** Click elements directly on the canvas to inspect box-model geometry, jump to the exact JSONC source line, edit styles/properties, reorder or delete nodes, and insert widgets.
- **Responsive Viewport Presets:** Test `smStyle`, `mdStyle`, `lgStyle`, and auto-collapsing grids across Desktop, Wide, Compact, and Mobile presets.
- **Context-Aware IntelliSense & Validation:** Built-in JSON schema validation, C# `$model` property/action completions, `@theme` token suggestions, inline color swatches, and `.jui.json` widget snippets.
- **Mock State JSON Editor:** Auto-loads companion `*.preview.json` files or lets you edit custom mock state JSON live inside the visualizer.

## Getting Started

1. Install the **JsonSharp** NuGet packages in your `.NET 11` project (`JsonSharp.Core`, `JsonSharp.Skia`, and optionally `JsonSharp.Generators`).
2. Open any `.jui.json` file in VS Code.
3. Click the **JsonSharp: Open Live Visualizer** icon in the top-right editor toolbar (or run `Ctrl+Shift+P` → `JsonSharp: Open Live Visualizer`).

## Prerequisites

- **[.NET 11 SDK](https://dotnet.microsoft.com/)** installed on `PATH` (used to run the bundled `JsonSharp.PreviewHost` renderer).

## Configuration

- `jsonsharp.previewHostPath`: Optional override path to a custom `JsonSharp.PreviewHost.dll` or `.csproj`. Leave empty to use the bundled renderer (or your workspace's local build).

## Links

- [GitHub Repository & Documentation](https://github.com/lucasriechelmann/JsonSharp)
- [Issues & Feedback](https://github.com/lucasriechelmann/JsonSharp/issues)
- Licensed under the **MIT License**
