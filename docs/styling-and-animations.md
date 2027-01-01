# Styling, Themes & Animations

JsonSharp provides a CSS-inspired styling cascade with design tokens, class inheritance, smooth transitions, GPU drop shadows, transforms, and keyframe animations.

---

## Global Stylesheets (`styles.json`)

Place `styles.json` next to your views (and optionally split large sheets into `Styles/*.styles.json`). Classes support `"extends"` inheritance and state overlays (`hoverStyle`, `pressedStyle`, `focusStyle`):

```jsonc
{
  "btn": {
    "style": {
      "background": "@surfaceAlt",
      "color": "@text",
      "padding": [8, 14],
      "borderRadius": 8,
      "transition": { "background": 140 }
    },
    "hoverStyle": { "background": "@surfaceHover" },
    "pressedStyle": { "background": "@surfacePressed" }
  },
  "btn-primary": {
    "extends": "btn",
    "style": { "background": "@accent", "color": "@accentText", "fontWeight": "bold" }
  }
}
```

Reference classes statically, as arrays, or dynamically with expressions:

```jsonc
"class": "nav-item {{activePage == 'tasks' ? 'nav-item-active' : ''}}"
```

---

## Design Tokens (`theme.json`)

Use `@tokenName` anywhere a color or shadow is accepted (`@bg`, `@surface`, `@text`, `@muted`, `@accent`, `@success`, `@warning`, `@danger`, `@shadow`).

Implement `IThemeAwareState` on your state model to switch palettes live:

```csharp
public sealed class AppState : IThemeAwareState
{
    public State<bool> IsDarkMode { get; } = new(true);
    public string ActiveTheme => IsDarkMode.Value ? "dark" : "light";
}
```

---

## Implicit Transitions

Add `"transition"` durations (in milliseconds) to smoothly ease between style changes (`background`, `color`, `opacity`, `borderRadius`, `width`, `scale`):

```jsonc
"style": {
  "width": "{{progressPercent}}%",
  "background": "@success",
  "transition": { "width": 240, "background": 180 }
}
```

---

## Transforms & Keyframe Animations

Every element supports center-pivoted GPU transforms (`scale`, `rotate`, `translateX`, `translateY`) and declarative `animation` presets:

| Preset | Default Loop | Effect |
| :--- | :--- | :--- |
| `spin` | `true` | Continuous 360° linear rotation (great for loading icons) |
| `pulse` | `true` | Gentle opacity + scale breathing pulse |
| `bounce` | `true` | Vertical hop via `translateY` |
| `fadeIn` | `false` | Smooth opacity `0 → 1` entrance |
| `scaleIn` | `false` | Smooth opacity + `0.92 → 1.0` scale + subtle slide (ideal for Modals) |
| `slideUp` | `false` | Smooth upward reveal (`16px → 0`) |

Shorthand or object syntax (and dynamic `{{expression}}` bindings):

```jsonc
// Modal entrance
"style": { "animation": "scaleIn 200ms" }

// Dynamic loading spinner on an Svg icon
"style": { "animation": "{{isSyncing ? 'spin 850ms loop' : 'none'}}" }

// Explicit object configuration
"style": { "animation": { "name": "pulse", "duration": 1200, "loop": true, "easing": "easeInOut" } }
```
