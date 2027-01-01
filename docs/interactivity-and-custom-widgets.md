# Interactivity, Validation, Overlays & Custom Skia Widgets

---

## Reactive State & Async Actions

Wrap reactive properties in `State<T>`. Mutations automatically notify `UiSession` (thread-safely, even from background `await` continuations) and re-render only dirty regions.

`onClick`, `onSubmit`, and `onClose` support both synchronous and `async Task` / `ValueTask` methods:

```csharp
public async Task SyncTasksAsync()
{
    IsSyncing.Value = true;
    Toasts.Info("Syncing workspace...");
    try
    {
        await Task.Delay(750);
        Toasts.Success("Synced!");
    }
    finally
    {
        IsSyncing.Value = false;
    }
}
```

- While an async action runs, the originating control is automatically marked busy (blocking accidental double-clicks).
- Unhandled async exceptions are caught safely and surfaced as error toasts.
- Use `session.Post(() => ...)` whenever you want to marshal arbitrary callbacks onto the UI render loop.

---

## Declarative Form Validation

Attach `"validation"` (or shorthand `required`, `minLength`, `maxLength`, `pattern`) and optional `"errorText": "{{myError}}"` to `TextInput` or `Select`:

```jsonc
{
  "type": "TextInput",
  "bind": "newTaskText",
  "validation": {
    "required": true,
    "minLength": 3,
    "maxLength": 120,
    "message": "Task title must be 3–120 characters"
  },
  "onSubmit": "AddTask"
}
```

Invalid fields automatically block `onSubmit`, highlight with a coral-red border, and display a compact floating error pill.

---

## Toast Notifications (`ToastHub`)

Implement `IToastAwareState` on your state model (or call `session.Notify(...)`):

```csharp
public sealed class AppState : IToastAwareState
{
    public ToastHub Toasts { get; } = new();
}
```

Call `Toasts.Info(...)`, `Toasts.Success(...)`, `Toasts.Warning(...)`, or `Toasts.Error(...)` from anywhere — toasts animate smoothly in the bottom-right overlay and auto-dismiss.

---

## Drag-and-Drop, Context Menus, Tooltips, Shortcuts & ARIA

```jsonc
{
  "type": "Row",
  "role": "listitem",
  "ariaLabel": "{{task.title}}",
  "tooltip": "Drag to reorder • Right-click for options",
  "draggable": true,
  "dragData": "{{task.id}}",
  "onDrop": "ReorderTask($dragData, task.id)",
  "contextMenu": [
    { "label": "Duplicate", "onClick": "DuplicateTask(task.id)" },
    { "separator": true },
    { "label": "Delete", "danger": true, "onClick": "DeleteTask(task.id)" }
  ]
}
```

Register root or page-level keyboard chords with `"shortcuts"`:

```jsonc
"shortcuts": {
  "Ctrl+K": "ToggleCommandPalette",
  "Ctrl+Shift+D": "ToggleDarkMode",
  "Ctrl+1": "Navigate('tasks')"
}
```

---

## Custom User-Drawn Skia Widgets (`ICustomSkiaWidget`)

Drop custom GPU-rendered SkiaSharp visuals (charts, gauges, waveforms, maps) directly into any `.jui.json` view:

```csharp
app.RegisterWidget("Sparkline", ctx =>
{
    using var paint = new SKPaint { Color = SKColors.CornflowerBlue, StrokeWidth = 2f, IsAntialias = true };
    ctx.Canvas.DrawLine(ctx.Bounds.Left, ctx.Bounds.Bottom, ctx.Bounds.Right, ctx.Bounds.Top, paint);
});
```

Then reference it declaratively in JSONC:

```jsonc
{ "type": "Sparkline", "text": "3,5,4,6,5,7,9", "style": { "width": "100%", "height": 24, "color": "@accent" } }
```

See [SparklineWidget.cs](../samples/JsonSharp.Demo/SparklineWidget.cs) for a complete gradient-filled Bezier area chart example.
