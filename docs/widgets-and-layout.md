# Widgets & Layout Guide

JsonSharp uses a fast **2-pass Flexbox-lite + Grid + Wrap** layout engine (`Measure` → `Arrange`) with keyed tree reconciliation.

---

## Built-in Widgets

| Widget | Category | Key Properties | Description |
| :--- | :--- | :--- | :--- |
| `Column` | Layout | `style.gap`, `align`, `justify` | Vertical flex container |
| `Row` | Layout | `style.gap`, `align`, `justify` | Horizontal flex container |
| `Grid` | Layout | `columns` (int), `style.gap` | Equal-width multi-column grid; auto-collapses to 1 column on `< 640px` viewports |
| `Wrap` | Layout | `style.gap` | Horizontal wrapping flow container for chips, tabs, and responsive cards |
| `Box` | Layout | `style.*` | Generic styled container/card with background, border, shadow, and alignment |
| `Spacer` | Layout | `style.flex` | Flexible empty space (`flex: 1` by default) |
| `ScrollView` | Scroll | `style.gap`, `padding` | Vertically scrollable container with viewport culling and scrollbar |
| `VirtualList` | Scroll | `itemHeight`, `overscan` | Virtualized list slicing `"for"` collections to visible rows only (10,000+ rows at 60 FPS) |
| `Table` | Data | `items`, `columns` (array), `rowHeight`, `headerHeight`, `sortBy`, `sortDir`, `selectedRow`, `rowKey`, `onSort`, `onRowClick` | Virtualized sortable DataTable with sticky headers, vector sort chevrons, and row selection |
| `Text` | Display | `text`, `style.fontSize`, `fontWeight`, `textAlign` | Multi-line wrapped text with `{{expression}}` interpolation |
| `Image` | Display | `src`, `fit` (`contain`/`cover`/`fill`) | Cached PNG/JPEG/WebP image renderer with rounded clipping |
| `Svg` | Display | `path`, `viewBox`, `strokeWidth`, `fill`, `style.color` | DPI-independent cached vector SVG paths tinted with `@theme` tokens |
| `Button` | Input | `label` or `children`, `onClick`, `disabled` | Clickable button with hover/pressed/focus states and async busy indicator |
| `TextInput` | Input | `bind`, `placeholder`, `onSubmit`, `validation`, `errorText`, `disabled` | Editable input with click-to-caret, text selection, clipboard (`Ctrl+A/C/V/X`), and validation |
| `Select` | Input | `bind`, `options`, `placeholder`, `validation`, `errorText` | Floating dropdown selector with keyboard focus and outside-click dismissal |
| `Toggle` | Input | `bind`, `label`, `onClick` | Smoothly animated pill toggle switch |
| `Slider` | Input | `bind`, `min`, `max`, `step` | Draggable & keyboard-adjustable numeric slider |
| `Modal` | Overlay | `if`, `onClose` | Full-viewport dim backdrop centering its dialog child above all content |
| `Slot` | Composition | — | Projects caller `children` inside reusable components (`Views/Components/*.jui.json`) |

---

## Responsive Breakpoints

Every element supports optional viewport-width style overrides that merge cleanly over `style`:

- `smStyle`: viewport width `< 640px`
- `mdStyle`: viewport width `640px – 1023px`
- `lgStyle`: viewport width `>= 1024px`

```jsonc
{
  "type": "Column",
  "class": "sidebar",
  "smStyle": { "width": 156, "padding": 10 }
}
```

---

## Virtualized Lists & DataTable

### `VirtualList`

```jsonc
{
  "type": "VirtualList",
  "id": "events-list",
  "itemHeight": 40,
  "overscan": 3,
  "style": { "flex": 1, "gap": 4 },
  "children": [
    {
      "type": "Row",
      "for": "item in tenThousandItems",
      "key": "{{item.id}}",
      "children": [
        { "type": "Text", "text": "{{item.title}}" }
      ]
    }
  ]
}
```

### `Table`

```jsonc
{
  "type": "Table",
  "items": "filteredBacklog",
  "rowHeight": 36,
  "headerHeight": 38,
  "rowKey": "id",
  "sortBy": "{{sortColumn}}",
  "sortDir": "{{sortDirection}}",
  "selectedRow": "{{selectedId}}",
  "onSort": "ToggleSort",
  "onRowClick": "SelectRow",
  "columns": [
    { "key": "id", "header": "ID", "width": 68, "sortable": true, "align": "right" },
    { "key": "title", "header": "Title", "flex": 1, "sortable": true },
    { "key": "status", "header": "Status", "width": 110, "sortable": true }
  ],
  "style": { "flex": 1, "background": "@surface", "borderColor": "@border", "borderWidth": 1, "borderRadius": 12 }
}
```
