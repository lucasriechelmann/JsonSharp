# JsonSharp Live Visualizer for VS Code

Pixel-accurate live SkiaSharp preview, DevTools box-model inspector, evaluated node tree, click-to-source line navigation, and mock state editor for `.jui.json` files.

## Quick Start (Zero npm install required)

1. Build `JsonSharp.PreviewHost` once from the repository root:
   ```bash
   dotnet build JsonSharp.slnx
   ```

2. Either launch VS Code directly with the extension loaded:
   ```bash
   code --extensionDevelopmentPath="$PWD/tools/vscode-jsonsharp" "$PWD"
   ```
   Or install it permanently into your local VS Code extensions folder:
   ```bash
   bash tools/vscode-jsonsharp/install.sh
   ```

3. Open `samples/JsonSharp.Demo/Views/app.jui.json` and click the **Open Live Visualizer** preview icon in the top-right editor toolbar (or run `Ctrl+Shift+P` -> `JsonSharp: Open Live Visualizer`).
