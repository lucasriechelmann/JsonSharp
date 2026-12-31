# JsonSharp Live Visualizer for Visual Studio (Windows)

Out-of-process Visual Studio extension built with `Microsoft.VisualStudio.Extensibility.Sdk` that hosts a live **JsonSharp Live Visualizer** tool window powered by the shared `tools/JsonSharp.PreviewHost` (.NET 11 + SkiaSharp) renderer.

## Prerequisites on Windows
- Visual Studio with the **Visual Studio extension development** workload installed
- `.NET 11` SDK installed (to run `JsonSharp.PreviewHost`)

## How to Test in Visual Studio Tomorrow

1. Build `JsonSharp.PreviewHost` once from the repository root (so the extension starts instantaneously):
   ```powershell
   dotnet build JsonSharp.slnx
   ```
2. Open `tools/JsonSharp.VisualStudio/JsonSharp.VisualStudio.slnx` in Visual Studio.
3. Make sure **`JsonSharp.VisualStudio`** is set as the Startup Project and press **F5**.
   - Visual Studio will build the VSIX and launch the **Visual Studio Experimental Instance**.
4. In the Experimental Instance, open `JsonSharp.slnx` (or any `.jui.json` file such as `samples/JsonSharp.Demo/Views/app.jui.json`).
5. Click **Tools → JsonSharp Live Visualizer** to dock the live preview window side-by-side.
6. Type in `app.jui.json` (or switch viewport presets / edit Mock State JSON) and watch the pixel-accurate SkiaSharp preview and node tree update live!
