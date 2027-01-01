// @ts-check
'use strict';

const vscode = require('vscode');
const fs = require('fs');
const path = require('path');

const BUILTIN_WIDGETS = [
  { name: 'Column', doc: 'Vertical flex stack container.' },
  { name: 'Row', doc: 'Horizontal flex stack container.' },
  { name: 'Grid', doc: 'Multi-column equal-width grid container (auto-collapses to 1 column on <640px viewports).' },
  { name: 'Wrap', doc: 'Horizontal wrapping flow container for chips, tags, and responsive cards.' },
  { name: 'Box', doc: 'Generic container/card box with background, border, shadow, padding, and alignment.' },
  { name: 'Text', doc: 'Renders styled text with optional {{expression}} interpolation.' },
  { name: 'Markdown', doc: 'Renders formatted Markdown (headings, bold, italic, inline code, links, lists, blockquotes, fenced code).' },
  { name: 'Button', doc: 'Interactive clickable button with label or children, hoverStyle, pressedStyle, and onClick.' },
  { name: 'TextInput', doc: 'Editable text input with focus ring, caret, placeholder, two-way bind, and onSubmit.' },
  { name: 'TextArea', doc: 'Multi-line scrollable text editor with wrapping, line-aware caret/selection, and undo/redo.' },
  { name: 'PasswordInput', doc: 'Masked password input with optional reveal eye toggle.' },
  { name: 'NumberInput', doc: 'Numeric input field with min/max/step validation and +/- stepper controls.' },
  { name: 'Checkbox', doc: 'Checkable box with optional label, indeterminate state, and two-way bind.' },
  { name: 'RadioGroup', doc: 'Single-selection radio option group supporting row or column direction.' },
  { name: 'Toggle', doc: 'Animated pill toggle switch bound to a bool or State<bool>.' },
  { name: 'Slider', doc: 'Draggable numeric slider bound to a number or State<int/float/double>.' },
  { name: 'Select', doc: 'Dropdown selector bound to a string or State<string> with options.' },
  { name: 'ProgressBar', doc: 'Horizontal progress bar with determinate value/max, indeterminate shimmer, and optional label.' },
  { name: 'Spinner', doc: 'Animated rotating circular loading spinner.' },
  { name: 'Tabs', doc: 'Tab navigation bar supporting underline or pill variants.' },
  { name: 'Divider', doc: 'Horizontal or vertical hairline separator with optional centered label.' },
  { name: 'Image', doc: 'Renders PNG/JPEG/WebP image from src with contain/cover/fill fit modes.' },
  { name: 'Svg', doc: 'Renders DPI-independent vector SVG path data with @theme color, viewBox, fill, and strokeWidth.' },
  { name: 'LineChart', doc: 'Smooth GPU area/line chart bound to text/data series (e.g. "Mon:12,Tue:18,Wed:25").' },
  { name: 'BarChart', doc: 'Vertical rounded bar chart bound to text/data series.' },
  { name: 'PieChart', doc: 'Donut/pie chart with automatic palette and legend bound to text/data series.' },
  { name: 'Gauge', doc: 'Radial arc gauge displaying value/max with optional label.' },
  { name: 'Modal', doc: 'Full-viewport dim backdrop overlay that centers its dialog child on top of all content.' },
  { name: 'ScrollView', doc: 'Vertically scrollable container with clipping and scrollbar.' },
  { name: 'VirtualList', doc: 'Virtualized high-performance list that materializes only visible rows for 10,000+ items.' },
  { name: 'Table', doc: 'Virtualized sortable DataTable with sticky headers, row selection, and column alignment.' },
  { name: 'RouterOutlet', doc: 'Renders the active page mapped on UiSession.Router.' },
  { name: 'Spacer', doc: 'Flexible empty space (flex: 1 by default) inside Row or Column.' },
  { name: 'Slot', doc: 'Child projection slot inside reusable custom components.' }
];

const STYLE_PROPERTIES = [
  { name: 'width', snippet: '"width": "${1:100%}"', doc: 'Width in px, %, auto, or {{expr}}.' },
  { name: 'height', snippet: '"height": ${1:40}', doc: 'Height in px, %, auto, or {{expr}}.' },
  { name: 'minWidth', snippet: '"minWidth": ${1:100}', doc: 'Minimum width in pixels.' },
  { name: 'minHeight', snippet: '"minHeight": ${1:32}', doc: 'Minimum height in pixels.' },
  { name: 'maxWidth', snippet: '"maxWidth": ${1:600}', doc: 'Maximum width in pixels.' },
  { name: 'maxHeight', snippet: '"maxHeight": ${1:400}', doc: 'Maximum height in pixels.' },
  { name: 'flex', snippet: '"flex": ${1:1}', doc: 'Flex grow factor inside Row or Column.' },
  { name: 'padding', snippet: '"padding": ${1:16}', doc: 'Uniform number, [vertical, horizontal], or [l, t, r, b].' },
  { name: 'margin', snippet: '"margin": ${1:8}', doc: 'Uniform number, [vertical, horizontal], or [l, t, r, b].' },
  { name: 'gap', snippet: '"gap": ${1:12}', doc: 'Spacing between children in Row, Column, or ScrollView.' },
  { name: 'align', snippet: '"align": "${1|start,center,end,stretch|}"', doc: 'Cross-axis alignment.' },
  { name: 'justify', snippet: '"justify": "${1|start,center,end,space-between,space-around,space-evenly|}"', doc: 'Main-axis justification.' },
  { name: 'background', snippet: '"background": "${1:@surface}"', doc: 'Background fill (#hex, @token, or {{expr}}).' },
  { name: 'color', snippet: '"color": "${1:@text}"', doc: 'Foreground / text color (#hex, @token, or {{expr}}).' },
  { name: 'borderColor', snippet: '"borderColor": "${1:@border}"', doc: 'Border color (#hex, @token, or {{expr}}).' },
  { name: 'borderWidth', snippet: '"borderWidth": ${1:1}', doc: 'Border stroke width in pixels.' },
  { name: 'borderRadius', snippet: '"borderRadius": ${1:10}', doc: 'Corner radius in pixels.' },
  { name: 'fontSize', snippet: '"fontSize": ${1:15}', doc: 'Font size in pixels.' },
  { name: 'fontWeight', snippet: '"fontWeight": "${1|normal,medium,semibold,bold|}"', doc: 'Font weight.' },
  { name: 'textAlign', snippet: '"textAlign": "${1|left,center,right|}"', doc: 'Horizontal text alignment.' },
  { name: 'fontFamily', snippet: '"fontFamily": "${1:Inter}"', doc: 'Font family name.' },
  { name: 'opacity', snippet: '"opacity": ${1:1}', doc: 'Opacity (0..1) or {{expr}}.' },
  { name: 'scale', snippet: '"scale": ${1:1.05}', doc: 'Uniform scale transform around element center.' },
  { name: 'rotate', snippet: '"rotate": ${1:45}', doc: 'Rotation transform in degrees around element center.' },
  { name: 'translateX', snippet: '"translateX": ${1:0}', doc: 'Horizontal translation transform in pixels.' },
  { name: 'translateY', snippet: '"translateY": ${1:0}', doc: 'Vertical translation transform in pixels.' },
  { name: 'animation', snippet: '"animation": "${1|scaleIn,fadeIn,slideUp,spin,pulse,bounce|}"', doc: 'Keyframe animation preset or { name, duration, loop, easing }.' },
  { name: 'shadow', snippet: '"shadow": "0 4 14 @shadow"', doc: 'Drop shadow: "offsetX offsetY blur color" or { x, y, blur, color }.' },
  { name: 'transition', snippet: '"transition": { "${1|background,color,opacity,width,borderRadius|}": ${2:160} }', doc: 'Smooth cubic ease-out transition durations (ms).' }
];

const STYLE_ENUMS = {
  align: ['start', 'center', 'end', 'stretch'],
  justify: ['start', 'center', 'end', 'space-between', 'space-around', 'space-evenly'],
  fontweight: ['normal', 'medium', 'semibold', 'bold'],
  textalign: ['left', 'center', 'right']
};

const ELEMENT_PROPERTIES = [
  { name: 'type', snippet: '"type": "${1:Box}"', doc: 'Built-in widget or custom component name.' },
  { name: '$model', snippet: '"$model": "${1:Namespace.StateClass}"', doc: 'C# model type for zero-reflection compilation & IntelliSense.' },
  { name: '$schema', snippet: '"$schema": "./jsonsharp.schema.json"', doc: 'JSON Schema path.' },
  { name: 'id', snippet: '"id": "${1:my-element}"', doc: 'Optional stable element ID.' },
  { name: 'class', snippet: '"class": "${1:card}"', doc: 'Global stylesheet class name(s) from styles.json (space-separated, array, or {{expr}}).' },
  { name: 'key', snippet: '"key": "{{${1:item.id}}}"', doc: 'Stable key for keyed list diffing inside a for loop.' },
  { name: 'if', snippet: '"if": "${1:condition}"', doc: 'Conditional rendering expression.' },
  { name: 'for', snippet: '"for": "${1:item} in ${2:items}"', doc: 'Loop directive: "item in items" or "(item, index) in items".' },
  { name: 'text', snippet: '"text": "${1:Hello}"', doc: 'Text content with optional {{expr}} interpolation.' },
  { name: 'label', snippet: '"label": "${1:Click me}"', doc: 'Button or Toggle label.' },
  { name: 'placeholder', snippet: '"placeholder": "${1:Type here...}"', doc: 'TextInput placeholder hint.' },
  { name: 'bind', snippet: '"bind": "${1:propertyName}"', doc: 'Two-way state binding for TextInput, Toggle, or Slider.' },
  { name: 'src', snippet: '"src": "${1:Assets/logo.png}"', doc: 'Image file path (relative to Views/ or absolute) for Image widget.' },
  { name: 'fit', snippet: '"fit": "${1|contain,cover,fill|}"', doc: 'Aspect-ratio fit mode for Image widget.' },
  { name: 'path', snippet: '"path": "${1:M12 2L15 8L22 9L17 14L18 21L12 18L6 21L7 14L2 9L9 8Z}"', doc: 'SVG path data string for Svg widget.' },
  { name: 'viewBox', snippet: '"viewBox": "${1:0 0 24 24}"', doc: 'SVG viewBox rectangle for Svg widget.' },
  { name: 'strokeWidth', snippet: '"strokeWidth": ${1:2}', doc: 'Stroke thickness for outlined Svg paths.' },
  { name: 'fill', snippet: '"fill": ${1|true,false|}', doc: 'Whether to fill the Svg path.' },
  { name: 'columns', snippet: '"columns": ${1:3}', doc: 'Column count (Grid) or array of { key, header, width, flex, sortable, align } (Table).' },
  { name: 'items', snippet: '"items": "${1:rows}"', doc: 'Collection expression bound to Table rows.' },
  { name: 'itemHeight', snippet: '"itemHeight": ${1:40}', doc: 'Fixed row height (px) for VirtualList or Table.' },
  { name: 'rowHeight', snippet: '"rowHeight": ${1:38}', doc: 'Row height (px) for Table.' },
  { name: 'headerHeight', snippet: '"headerHeight": ${1:40}', doc: 'Sticky header height (px) for Table.' },
  { name: 'overscan', snippet: '"overscan": ${1:3}', doc: 'Extra rows buffered above/below VirtualList viewport.' },
  { name: 'rowKey', snippet: '"rowKey": "${1:id}"', doc: 'Property key identifying rows for Table selection.' },
  { name: 'sortBy', snippet: '"sortBy": "{{${1:sortColumn}}}"', doc: 'Active sort column key for Table.' },
  { name: 'sortDir', snippet: '"sortDir": "{{${1:sortDirection}}}"', doc: 'Sort direction ("asc" or "desc") for Table.' },
  { name: 'selectedRow', snippet: '"selectedRow": "{{${1:selectedRowId}}}"', doc: 'Selected row key expression for Table.' },
  { name: 'onSort', snippet: '"onSort": "${1:ToggleSort}"', doc: 'Method called with column key when clicking a sortable Table header.' },
  { name: 'onRowClick', snippet: '"onRowClick": "${1:SelectRow}"', doc: 'Method called with clicked row item in Table.' },
  { name: 'draggable', snippet: '"draggable": true', doc: 'Enables drag-and-drop on this element.' },
  { name: 'dragData', snippet: '"dragData": "{{${1:item.id}}}"', doc: 'Payload string carried when dragging this element.' },
  { name: 'onDrop', snippet: '"onDrop": "${1:ReorderTask}($dragData, ${2:item.id})"', doc: 'Drop handler invoked when a dragged item is released here.' },
  { name: 'tooltip', snippet: '"tooltip": "${1:Helpful hint}"', doc: 'Hover tooltip text displayed after hovering briefly.' },
  { name: 'contextMenu', snippet: '"contextMenu": [\n\t{ "label": "${1:Action}", "onClick": "${2:DoAction}" }\n]', doc: 'Right-click context menu items ({ label, onClick, danger, separator }).' },
  { name: 'shortcuts', snippet: '"shortcuts": {\n\t"Ctrl+K": "${1:ToggleCommandPalette}"\n}', doc: 'Global keyboard shortcut chord map (e.g. Ctrl+K, Ctrl+Shift+D).' },
  { name: 'role', snippet: '"role": "${1|button,navigation,dialog,main,list,table,textbox|}"', doc: 'Accessibility ARIA role metadata.' },
  { name: 'ariaLabel', snippet: '"ariaLabel": "${1:Accessible description}"', doc: 'Accessibility label metadata.' },
  { name: 'options', snippet: '"options": [\n\t{ "value": "${1:a}", "label": "${2:Option A}" }\n]', doc: 'Options list for Select dropdown.' },
  { name: 'min', snippet: '"min": ${1:0}', doc: 'Minimum value for Slider.' },
  { name: 'max', snippet: '"max": ${1:100}', doc: 'Maximum value for Slider.' },
  { name: 'step', snippet: '"step": ${1:1}', doc: 'Step increment for Slider.' },
  { name: 'onClick', snippet: '"onClick": "${1:MethodName}"', doc: 'Sync or async Task click action on $model (e.g. "SyncTasksAsync" or "DeleteTask(task.id)").' },
  { name: 'onSubmit', snippet: '"onSubmit": "${1:Submit}"', doc: 'Enter-key submit action for TextInput (blocked automatically if validation fails).' },
  { name: 'onClose', snippet: '"onClose": "${1:CloseModal}"', doc: 'Action invoked when clicking Modal backdrop or pressing Escape.' },
  { name: 'disabled', snippet: '"disabled": "{{${1:isBusy}}}"', doc: 'Boolean or {{expr}} disabling interaction and dimming the widget.' },
  { name: 'errorText', snippet: '"errorText": "{{${1:fieldError}}}"', doc: 'Explicit validation error message displayed under TextInput or Select.' },
  { name: 'validation', snippet: '"validation": {\n\t"required": true,\n\t"minLength": ${1:3},\n\t"message": "${2:Please enter at least 3 characters}"\n}', doc: 'Declarative form validation rules (required, minLength, maxLength, pattern, message).' },
  { name: 'required', snippet: '"required": true', doc: 'Shorthand validation rule requiring non-empty text.' },
  { name: 'minLength', snippet: '"minLength": ${1:3}', doc: 'Shorthand minimum length validation rule.' },
  { name: 'maxLength', snippet: '"maxLength": ${1:120}', doc: 'Shorthand maximum length validation rule.' },
  { name: 'pattern', snippet: '"pattern": "${1:^[a-zA-Z0-9 ]+$}"', doc: 'Shorthand regex pattern validation rule.' },
  { name: 'style', snippet: '"style": {\n\t$0\n}', doc: 'Base style object.' },
  { name: 'hoverStyle', snippet: '"hoverStyle": {\n\t"background": "@surfaceHover"\n}', doc: 'Style overlay while hovered.' },
  { name: 'pressedStyle', snippet: '"pressedStyle": {\n\t"background": "@surfacePressed"\n}', doc: 'Style overlay while pressed.' },
  { name: 'focusStyle', snippet: '"focusStyle": {\n\t"borderColor": "@accent",\n\t"borderWidth": 2\n}', doc: 'Style overlay while focused (TextInput).' },
  { name: 'smStyle', snippet: '"smStyle": {\n\t$0\n}', doc: 'Responsive style applied when viewport width < 640px.' },
  { name: 'mdStyle', snippet: '"mdStyle": {\n\t$0\n}', doc: 'Responsive style applied when viewport width is 640px–1023px.' },
  { name: 'lgStyle', snippet: '"lgStyle": {\n\t$0\n}', doc: 'Responsive style applied when viewport width >= 1024px.' },
  { name: 'children', snippet: '"children": [\n\t$0\n]', doc: 'Child UI elements.' }
];

const DEFAULT_TOKENS = {
  bg: { dark: '#181825', light: '#EFF1F5' },
  surface: { dark: '#1E1E2E', light: '#FFFFFF' },
  surfaceAlt: { dark: '#313244', light: '#E6E9EF' },
  surfaceHover: { dark: '#45475A', light: '#DCE0E8' },
  surfacePressed: { dark: '#585B70', light: '#CCD0DA' },
  border: { dark: '#313244', light: '#CCD0DA' },
  borderDone: { dark: '#2A3F32', light: '#A6D189' },
  text: { dark: '#CDD6F4', light: '#4C4F69' },
  muted: { dark: '#A6ADC8', light: '#6C6F85' },
  subtle: { dark: '#6C7086', light: '#8C8FA1' },
  accent: { dark: '#89B4FA', light: '#1E66F5' },
  accentHover: { dark: '#B4BEFE', light: '#407CF7' },
  accentPressed: { dark: '#74C7EC', light: '#1754CC' },
  accentText: { dark: '#11111B', light: '#FFFFFF' },
  purple: { dark: '#CBA6F7', light: '#8839EF' },
  success: { dark: '#A6E3A1', light: '#40A02B' },
  warning: { dark: '#F9E2AF', light: '#DF8E1D' },
  danger: { dark: '#F38BA8', light: '#D20F39' },
  shadow: { dark: '#00000055', light: '#4C4F6922' }
};

function stripJsoncComments(text) {
  let out = '';
  let inStr = false;
  let escaped = false;
  for (let i = 0; i < text.length; i++) {
    const c = text[i];
    const n = text[i + 1];
    if (inStr) {
      out += c;
      if (escaped) escaped = false;
      else if (c === '\\') escaped = true;
      else if (c === '"') inStr = false;
      continue;
    }
    if (c === '"') { inStr = true; out += c; continue; }
    if (c === '/' && n === '/') {
      while (i < text.length && text[i] !== '\n') i++;
      if (i < text.length) out += '\n';
      continue;
    }
    if (c === '/' && n === '*') {
      i += 2;
      while (i < text.length && !(text[i] === '*' && text[i + 1] === '/')) {
        if (text[i] === '\n') out += '\n';
        i++;
      }
      i++;
      continue;
    }
    out += c;
  }
  return out.replace(/,\s*([}\]])/g, '$1');
}

function toCamel(name) {
  if (!name) return name;
  return name[0].toLowerCase() + name.slice(1);
}

/**
 * Lightweight, zero-dependency workspace metadata indexer for C# $model types,
 * Views/theme.json tokens, and Views/Components/*.jui.json components.
 */
class WorkspaceIndex {
  constructor() {
    this.csTypes = new Map(); // fullName & shortName -> { fullName, shortName, filePath, properties: [], methods: [] }
    this.lastScanMs = 0;
  }

  invalidate() {
    this.lastScanMs = 0;
  }

  ensureScanned(workspaceRoot) {
    const now = Date.now();
    if (now - this.lastScanMs < 4000 && this.csTypes.size > 0) return;
    this.lastScanMs = now;
    this.csTypes.clear();

    if (!workspaceRoot || !fs.existsSync(workspaceRoot)) return;
    const csFiles = [];
    this.walkCsFiles(workspaceRoot, csFiles, 0);
    for (const file of csFiles) {
      try {
        this.parseCSharpFile(file, fs.readFileSync(file, 'utf8'));
      } catch { /* ignore unreadable */ }
    }
  }

  walkCsFiles(dir, out, depth) {
    if (depth > 6 || out.length > 200) return;
    let entries;
    try { entries = fs.readdirSync(dir, { withFileTypes: true }); }
    catch { return; }

    for (const e of entries) {
      if (e.name.startsWith('.') || e.name === 'bin' || e.name === 'obj' || e.name === 'node_modules') continue;
      const full = path.join(dir, e.name);
      if (e.isDirectory()) this.walkCsFiles(full, out, depth + 1);
      else if (e.isFile() && e.name.endsWith('.cs')) out.push(full);
    }
  }

  parseCSharpFile(filePath, src) {
    const nsMatch = src.match(/^\s*namespace\s+([A-Za-z0-9_.]+)/m);
    const ns = nsMatch ? nsMatch[1] : '';

    // 1. Positional records: public sealed record TaskItem(int Id, string Title, bool Done);
    const recordRe = /\bpublic\s+(?:sealed\s+|partial\s+)?record(?:\s+class|\s+struct)?\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(([^)]*)\)/g;
    let m;
    while ((m = recordRe.exec(src)) !== null) {
      const shortName = m[1];
      const fullName = ns ? `${ns}.${shortName}` : shortName;
      const properties = [];
      const paramsRaw = m[2].trim();
      if (paramsRaw) {
        for (const p of paramsRaw.split(',')) {
          const pm = p.trim().match(/^([A-Za-z0-9_<>,?.\[\]\s]+?)\s+([A-Za-z_][A-Za-z0-9_]*)(?:\s*=.*)?$/);
          if (pm) {
            properties.push({
              name: pm[2],
              camelName: toCamel(pm[2]),
              type: pm[1].trim(),
              elementType: extractElementType(pm[1].trim())
            });
          }
        }
      }
      this.registerType({ fullName, shortName, filePath, properties, methods: [] });
    }

    // 2. Classes / structs with bodies
    const classRe = /\bpublic\s+(?:sealed\s+|abstract\s+|partial\s+)*(?:class|record|struct)\s+([A-Za-z_][A-Za-z0-9_]*)[^{;]*\{/g;
    while ((m = classRe.exec(src)) !== null) {
      const shortName = m[1];
      const fullName = ns ? `${ns}.${shortName}` : shortName;
      const bodyStart = m.index + m[0].length;
      const body = extractBraceBlock(src, bodyStart);

      const properties = [];
      const methods = [];

      // Properties: public State<int> Count { get; }  OR  public int TotalCount => ...
      const propRe = /\bpublic\s+(?:virtual\s+|override\s+|required\s+|readonly\s+)?([A-Za-z0-9_<>?.\[\]]+(?:<[^>]+>)?\??)\s+([A-Za-z_][A-Za-z0-9_]*)\s*(?:\{|=>)/g;
      let pm;
      while ((pm = propRe.exec(body)) !== null) {
        const typeStr = pm[1].trim();
        const propName = pm[2];
        if (['class', 'record', 'struct', 'void', 'return', 'new', 'get', 'set'].includes(typeStr)) continue;
        properties.push({
          name: propName,
          camelName: toCamel(propName),
          type: typeStr,
          elementType: extractElementType(typeStr)
        });
      }

      // Methods: public void ToggleTask(int id)
      const methodRe = /\bpublic\s+(?:async\s+|virtual\s+|override\s+)?([A-Za-z0-9_<>?.\[\]]+)\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(([^)]*)\)/g;
      let mm;
      while ((mm = methodRe.exec(body)) !== null) {
        const retType = mm[1].trim();
        const methodName = mm[2];
        if (methodName === shortName) continue; // constructor
        const rawArgs = mm[3].trim();
        const params = [];
        if (rawArgs) {
          for (const arg of rawArgs.split(',')) {
            const am = arg.trim().match(/^([A-Za-z0-9_<>,?.\[\]\s]+?)\s+([A-Za-z_][A-Za-z0-9_]*)(?:\s*=.*)?$/);
            if (am) params.push({ type: am[1].trim(), name: am[2] });
          }
        }
        methods.push({ name: methodName, returnType: retType, params });
      }

      const existing = this.csTypes.get(fullName);
      if (existing) {
        for (const p of properties) {
          if (!existing.properties.some((x) => x.name === p.name)) existing.properties.push(p);
        }
        for (const md of methods) {
          if (!existing.methods.some((x) => x.name === md.name && x.params.length === md.params.length)) existing.methods.push(md);
        }
      } else {
        this.registerType({ fullName, shortName, filePath, properties, methods });
      }
    }
  }

  registerType(info) {
    this.csTypes.set(info.fullName, info);
    if (!this.csTypes.has(info.shortName)) {
      this.csTypes.set(info.shortName, info);
    }
  }

  findType(name) {
    if (!name) return null;
    if (this.csTypes.has(name)) return this.csTypes.get(name);
    const short = name.includes('.') ? name.split('.').pop() : name;
    return this.csTypes.get(short) || null;
  }

  allFullTypeNames() {
    const names = new Set();
    for (const info of this.csTypes.values()) names.add(info.fullName);
    return Array.from(names).sort();
  }
}

function extractBraceBlock(src, startIdx) {
  let depth = 1;
  let i = startIdx;
  while (i < src.length && depth > 0) {
    if (src[i] === '{') depth++;
    else if (src[i] === '}') depth--;
    i++;
  }
  return src.slice(startIdx, Math.max(startIdx, i - 1));
}

function extractElementType(typeStr) {
  const m = typeStr.match(/(?:IReadOnlyList|IList|List|IEnumerable|ICollection|ObservableCollection)<\s*([A-Za-z0-9_.]+)\s*>/);
  if (m) return m[1];
  if (typeStr.endsWith('[]')) return typeStr.slice(0, -2);
  return null;
}

function loadStyleClasses(filePath) {
  const classes = new Map(); // name -> { name, extends: string[], summary: string, raw: object, filePath }
  if (!filePath) return classes;

  let dir = path.dirname(filePath);
  for (let i = 0; i < 3; i++) {
    const files = [];
    const globalFile = path.join(dir, 'styles.json');
    if (fs.existsSync(globalFile)) files.push(globalFile);
    const stylesDir = path.join(dir, 'Styles');
    if (fs.existsSync(stylesDir)) {
      try {
        for (const f of fs.readdirSync(stylesDir).sort()) {
          if (f.toLowerCase().endsWith('.styles.json')) files.push(path.join(stylesDir, f));
        }
      } catch { /* ignore */ }
    }

    if (files.length > 0) {
      for (const sf of files) {
        try {
          const parsed = JSON.parse(stripJsoncComments(fs.readFileSync(sf, 'utf8')));
          if (!parsed || typeof parsed !== 'object') continue;
          for (const [clsName, def] of Object.entries(parsed)) {
            if (clsName.startsWith('$') || !def || typeof def !== 'object') continue;
            const ext = typeof def.extends === 'string'
              ? def.extends.split(/\s+/).filter(Boolean)
              : Array.isArray(def.extends) ? def.extends : [];
            const styleObj = def.style && typeof def.style === 'object' ? def.style : def;
            const keys = Object.keys(styleObj).filter((k) => !['extends', 'style', 'hoverStyle', 'pressedStyle', 'focusStyle', '$comment'].includes(k));
            classes.set(clsName, {
              name: clsName,
              extends: ext,
              keys,
              raw: def,
              filePath: sf
            });
          }
        } catch { /* ignore invalid styles.json while editing */ }
      }
      break;
    }

    const parent = path.dirname(dir);
    if (parent === dir) break;
    dir = parent;
  }

  return classes;
}

function loadThemeTokens(filePath) {
  const tokens = { ...DEFAULT_TOKENS };
  if (!filePath) return tokens;

  let dir = path.dirname(filePath);
  for (let i = 0; i < 3; i++) {
    const candidate = path.join(dir, 'theme.json');
    if (fs.existsSync(candidate)) {
      try {
        const parsed = JSON.parse(stripJsoncComments(fs.readFileSync(candidate, 'utf8')));
        const dark = parsed.dark || {};
        const light = parsed.light || {};
        const allKeys = new Set([...Object.keys(dark), ...Object.keys(light)]);
        for (const k of allKeys) {
          tokens[k] = {
            dark: dark[k] || tokens[k]?.dark || '',
            light: light[k] || tokens[k]?.light || ''
          };
        }
      } catch { /* ignore invalid theme while editing */ }
      break;
    }
    const parent = path.dirname(dir);
    if (parent === dir) break;
    dir = parent;
  }
  return tokens;
}

function loadSiblingComponents(filePath) {
  const result = new Map(); // name -> { name, filePath, props: Set<string>, hasSlot: boolean }
  if (!filePath) return result;

  const dir = path.dirname(filePath);
  const parent = path.dirname(dir);
  const dirs = [
    path.join(dir, 'Components'),
    path.join(dir, 'Pages'),
    path.join(parent, 'Components'),
    path.join(parent, 'Pages'),
    dir
  ];

  for (const d of dirs) {
    if (!fs.existsSync(d)) continue;
    let files;
    try { files = fs.readdirSync(d); } catch { continue; }
    for (const f of files) {
      if (!f.toLowerCase().endsWith('.jui.json')) continue;
      const full = path.join(d, f);
      if (path.resolve(full) === path.resolve(filePath)) continue;
      const name = f.slice(0, -'.jui.json'.length);
      if (result.has(name)) continue;

      const props = new Set();
      let hasSlot = false;
      try {
        const raw = fs.readFileSync(full, 'utf8');
        hasSlot = /"type"\s*:\s*"Slot"/i.test(raw);
        const exprRe = /\{\{([^}]+)\}\}/g;
        let em;
        while ((em = exprRe.exec(raw)) !== null) {
          const idRe = /\b([a-zA-Z_][a-zA-Z0-9_]*)\b/g;
          let im;
          while ((im = idRe.exec(em[1])) !== null) {
            const id = im[1];
            if (!['true', 'false', 'null'].includes(id)) props.add(id);
          }
        }
      } catch { /* ignore */ }
      result.set(name, { name, filePath: full, props: Array.from(props), hasSlot });
    }
  }
  return result;
}

function loadPreviewMockKeys(filePath) {
  const keys = new Map(); // key -> sample value
  if (!filePath) return keys;
  const dir = path.dirname(filePath);
  const base = path.basename(filePath);
  const stem = base.toLowerCase().endsWith('.jui.json') ? base.slice(0, -'.jui.json'.length) : path.parse(base).name;
  for (const cand of [path.join(dir, `${stem}.preview.json`), path.join(dir, 'preview.data.json')]) {
    if (!fs.existsSync(cand)) continue;
    try {
      const obj = JSON.parse(stripJsoncComments(fs.readFileSync(cand, 'utf8')));
      if (obj && typeof obj === 'object') {
        for (const [k, v] of Object.entries(obj)) keys.set(k, v);
      }
    } catch { /* ignore */ }
    break;
  }
  return keys;
}

/**
 * Inspects JSONC text up to cursor offset to determine ancestor object stack,
 * current enclosing property name, whether we are inside a style block, active `for` loops,
 * current element's `type`, and root `$model`.
 */
function analyzeCursorContext(docText, offset) {
  const rootModelMatch = docText.match(/"\$model"\s*:\s*"([^"]+)"/);
  const modelName = rootModelMatch ? rootModelMatch[1] : null;

  const prefix = docText.slice(0, offset);
  const stack = []; // { kind: '{'|'[', propName, startOffset }
  let inStr = false;
  let escaped = false;
  let strStart = -1;
  let lastProp = null;
  let expectingValue = false;

  for (let i = 0; i < prefix.length; i++) {
    const c = prefix[i];
    const n = prefix[i + 1];

    if (inStr) {
      if (escaped) { escaped = false; continue; }
      if (c === '\\') { escaped = true; continue; }
      if (c === '"') {
        const strVal = prefix.slice(strStart + 1, i);
        inStr = false;
        // Peek ahead past whitespace to see if ':' follows -> property key
        let j = i + 1;
        while (j < prefix.length && /\s/.test(prefix[j])) j++;
        if (prefix[j] === ':') {
          lastProp = strVal;
          expectingValue = true;
        }
      }
      continue;
    }

    if (c === '/' && n === '/') {
      while (i < prefix.length && prefix[i] !== '\n') i++;
      continue;
    }
    if (c === '/' && n === '*') {
      i += 2;
      while (i < prefix.length && !(prefix[i] === '*' && prefix[i + 1] === '/')) i++;
      i++;
      continue;
    }
    if (c === '"') {
      inStr = true;
      strStart = i;
      continue;
    }
    if (c === '{' || c === '[') {
      stack.push({ kind: c, propName: lastProp, startOffset: i });
      lastProp = null;
      expectingValue = false;
    } else if (c === '}' || c === ']') {
      stack.pop();
      lastProp = null;
      expectingValue = false;
    } else if (c === ',') {
      lastProp = null;
      expectingValue = false;
    } else if (c === ':') {
      expectingValue = true;
    }
  }

  const currentStringContent = inStr ? prefix.slice(strStart + 1) : null;
  const currentContainer = stack.length > 0 ? stack[stack.length - 1] : null;
  const inStyleBlock = !!(currentContainer && currentContainer.kind === '{' &&
    ['style', 'hoverstyle', 'pressedstyle', 'focusstyle'].includes((currentContainer.propName || '').toLowerCase()));
  const inTransitionBlock = !!(currentContainer && currentContainer.kind === '{' &&
    (currentContainer.propName || '').toLowerCase() === 'transition');

  // Collect enclosing `for` directives & current element's `type` from open `{` frames
  const loops = []; // { itemVar, collectionExpr }
  let currentElementType = null;

  for (const frame of stack) {
    if (frame.kind !== '{') continue;
    const slice = docText.slice(frame.startOffset, Math.min(docText.length, frame.startOffset + 800));
    const forMatch = slice.match(/"for"\s*:\s*"([^"]+)"/);
    if (forMatch) {
      const m = forMatch[1].match(/^\s*\(?([A-Za-z_][A-Za-z0-9_]*)(?:\s*,\s*([A-Za-z_][A-Za-z0-9_]*))?\)?\s+in\s+(.+)\s*$/i);
      if (m) loops.push({ itemVar: m[1], indexVar: m[2] || null, collectionExpr: m[3].trim() });
    }
    if (!['style', 'hoverstyle', 'pressedstyle', 'focusstyle', 'transition', 'shadow'].includes((frame.propName || '').toLowerCase())) {
      const typeMatch = slice.match(/"type"\s*:\s*"([^"]+)"/);
      if (typeMatch) currentElementType = typeMatch[1];
    }
  }

  return {
    modelName,
    inString: inStr,
    currentStringContent,
    expectingValue,
    currentProp: expectingValue ? lastProp : null,
    inStyleBlock,
    inTransitionBlock,
    currentElementType,
    loops
  };
}

function parseHexToVsColor(hex) {
  if (!hex || !hex.startsWith('#')) return null;
  const h = hex.slice(1);
  let r, g, b, a = 255;
  if (h.length === 3 || h.length === 4) {
    r = parseInt(h[0] + h[0], 16);
    g = parseInt(h[1] + h[1], 16);
    b = parseInt(h[2] + h[2], 16);
    if (h.length === 4) a = parseInt(h[3] + h[3], 16);
  } else if (h.length === 6 || h.length === 8) {
    r = parseInt(h.slice(0, 2), 16);
    g = parseInt(h.slice(2, 4), 16);
    b = parseInt(h.slice(4, 6), 16);
    if (h.length === 8) a = parseInt(h.slice(6, 8), 16);
  } else {
    return null;
  }
  if ([r, g, b, a].some(Number.isNaN)) return null;
  return new vscode.Color(r / 255, g / 255, b / 255, a / 255);
}

function registerIntelliSense(context) {
  const index = new WorkspaceIndex();
  const selector = { scheme: 'file', pattern: '**/*.jui.json' };

  const completionProvider = vscode.languages.registerCompletionItemProvider(
    selector,
    {
      provideCompletionItems(document, position) {
        const folder = vscode.workspace.getWorkspaceFolder(document.uri);
        const workspaceRoot = folder?.uri.fsPath || path.dirname(document.fileName);
        index.ensureScanned(workspaceRoot);

        const docText = document.getText();
        const offset = document.offsetAt(position);
        const ctx = analyzeCursorContext(docText, offset);
        const tokens = loadThemeTokens(document.fileName);
        const styleClasses = loadStyleClasses(document.fileName);
        const components = loadSiblingComponents(document.fileName);
        const mockKeys = loadPreviewMockKeys(document.fileName);
        const modelInfo = index.findType(ctx.modelName);

        const items = [];
        const propLower = (ctx.currentProp || '').toLowerCase();

        // 1. Inside a string value
        if (ctx.inString && ctx.expectingValue && ctx.currentStringContent !== null) {
          const val = ctx.currentStringContent;

          // 1a. @theme token completion anywhere a color/shadow token is typed
          const atMatch = val.match(/@([A-Za-z0-9_]*)$/);
          if (atMatch) {
            const replaceRange = new vscode.Range(position.translate(0, -atMatch[0].length), position);
            for (const [tName, tVal] of Object.entries(tokens)) {
              const item = new vscode.CompletionItem(`@${tName}`, vscode.CompletionItemKind.Color);
              item.detail = `Dark: ${tVal.dark}  |  Light: ${tVal.light}`;
              item.documentation = new vscode.MarkdownString(`Design token **\`@${tName}\`**\n- Dark: \`${tVal.dark}\`\n- Light: \`${tVal.light}\``);
              item.range = replaceRange;
              items.push(item);
            }
            return items;
          }

          // 1b. Inside {{ ... }} expression, or inside "if", "for", "bind"
          const openBraces = val.lastIndexOf('{{');
          const closeBraces = val.lastIndexOf('}}');
          const insideMustache = openBraces >= 0 && openBraces > closeBraces;
          const exprProp = ['if', 'for', 'bind'].includes(propLower);

          if (insideMustache || exprProp) {
            const exprText = insideMustache ? val.slice(openBraces + 2) : val;

            // Dotted member completion: e.g. `task.` inside a `for` loop
            const dotMatch = exprText.match(/([A-Za-z_][A-Za-z0-9_]*)\.([A-Za-z0-9_]*)$/);
            if (dotMatch) {
              const varName = dotMatch[1];
              const loop = ctx.loops.find((l) => l.itemVar.toLowerCase() === varName.toLowerCase());
              let targetType = null;
              if (loop && modelInfo) {
                const collProp = modelInfo.properties.find(
                  (p) => p.name.toLowerCase() === loop.collectionExpr.toLowerCase() || p.camelName.toLowerCase() === loop.collectionExpr.toLowerCase()
                );
                if (collProp?.elementType) targetType = index.findType(collProp.elementType);
              }
              if (targetType) {
                for (const p of targetType.properties) {
                  const ci = new vscode.CompletionItem(p.camelName, vscode.CompletionItemKind.Property);
                  ci.detail = `${p.type} (${targetType.shortName}.${p.name})`;
                  items.push(ci);
                }
                return items;
              }
              // Fallback: inspect sample array item from *.preview.json
              if (loop && mockKeys.has(loop.collectionExpr)) {
                const arr = mockKeys.get(loop.collectionExpr);
                if (Array.isArray(arr) && arr.length > 0 && typeof arr[0] === 'object' && arr[0]) {
                  for (const [k, v] of Object.entries(arr[0])) {
                    const ci = new vscode.CompletionItem(k, vscode.CompletionItemKind.Property);
                    ci.detail = `preview sample: ${JSON.stringify(v)}`;
                    items.push(ci);
                  }
                  return items;
                }
              }
            }

            // Root identifiers: loop variables + $model properties + preview mock keys
            const added = new Set();
            for (const loop of ctx.loops) {
              if (!added.has(loop.itemVar)) {
                added.add(loop.itemVar);
                const ci = new vscode.CompletionItem(loop.itemVar, vscode.CompletionItemKind.Variable);
                ci.detail = `loop item from ${loop.collectionExpr}`;
                items.push(ci);
              }
              if (loop.indexVar && !added.has(loop.indexVar)) {
                added.add(loop.indexVar);
                const ci = new vscode.CompletionItem(loop.indexVar, vscode.CompletionItemKind.Variable);
                ci.detail = 'loop index (int)';
                items.push(ci);
              }
            }

            if (modelInfo) {
              for (const p of modelInfo.properties) {
                if (added.has(p.camelName)) continue;
                added.add(p.camelName);
                const ci = new vscode.CompletionItem(p.camelName, vscode.CompletionItemKind.Property);
                ci.detail = `${p.type}  (${modelInfo.shortName}.${p.name})`;
                items.push(ci);
              }
            }

            for (const [k, v] of mockKeys.entries()) {
              if (added.has(k)) continue;
              added.add(k);
              const ci = new vscode.CompletionItem(k, vscode.CompletionItemKind.Field);
              ci.detail = `preview.json: ${typeof v === 'object' ? (Array.isArray(v) ? `array[${v.length}]` : 'object') : JSON.stringify(v)}`;
              items.push(ci);
            }

            return items;
          }

          // 1c. Event handlers: "onClick" / "onSubmit" -> $model methods!
          if (propLower === 'onclick' || propLower === 'onsubmit') {
            if (modelInfo) {
              for (const m of modelInfo.methods) {
                const sig = `${m.name}(${m.params.map((p) => `${p.type} ${p.name}`).join(', ')})`;
                const ci = new vscode.CompletionItem(m.name, vscode.CompletionItemKind.Method);
                ci.detail = `${m.returnType} ${sig}`;
                if (m.params.length > 0) {
                  const snippetArgs = m.params.map((p, idx) => `\${${idx + 1}:${p.name}}`).join(', ');
                  ci.insertText = new vscode.SnippetString(`${m.name}(${snippetArgs})`);
                } else {
                  ci.insertText = m.name;
                }
                items.push(ci);
              }
            }
            return items;
          }

          // 1d-0. "class": "..." -> global classes from styles.json (supports multiple space-separated classes!)
          if (propLower === 'class' || propLower === 'classname') {
            for (const cls of styleClasses.values()) {
              const ci = new vscode.CompletionItem(cls.name, vscode.CompletionItemKind.Reference);
              ci.detail = cls.extends.length > 0
                ? `extends ${cls.extends.join(', ')}  (${path.basename(cls.filePath)})`
                : `Style class (${path.basename(cls.filePath)})`;
              ci.documentation = new vscode.MarkdownString(
                `\`\`\`json\n${JSON.stringify(cls.raw, null, 2)}\n\`\`\``
              );
              items.push(ci);
            }
            return items;
          }

          // 1d. "type": "..." -> built-in widgets + custom components
          if (propLower === 'type') {
            for (const w of BUILTIN_WIDGETS) {
              const ci = new vscode.CompletionItem(w.name, vscode.CompletionItemKind.Class);
              ci.detail = 'Built-in widget';
              ci.documentation = w.doc;
              items.push(ci);
            }
            for (const comp of components.values()) {
              const ci = new vscode.CompletionItem(comp.name, vscode.CompletionItemKind.Module);
              ci.detail = `Custom component (${path.basename(comp.filePath)})`;
              ci.documentation = comp.props.length > 0
                ? `Props: ${comp.props.join(', ')}${comp.hasSlot ? ' (supports Slot children)' : ''}`
                : 'Reusable JSON component';
              items.push(ci);
            }
            return items;
          }

          // 1e. "$model": "..." -> workspace C# classes
          if (propLower === '$model') {
            for (const fullName of index.allFullTypeNames()) {
              const ci = new vscode.CompletionItem(fullName, vscode.CompletionItemKind.Class);
              ci.detail = 'C# Model Class';
              items.push(ci);
            }
            return items;
          }

          // 1f. Style color properties without '@' yet -> suggest @tokens directly
          if (ctx.inStyleBlock && ['background', 'backgroundcolor', 'color', 'bordercolor'].includes(propLower)) {
            for (const [tName, tVal] of Object.entries(tokens)) {
              const ci = new vscode.CompletionItem(`@${tName}`, vscode.CompletionItemKind.Color);
              ci.detail = `Dark: ${tVal.dark}  |  Light: ${tVal.light}`;
              items.push(ci);
            }
            return items;
          }

          // 1g. Style enum values
          if (ctx.inStyleBlock && STYLE_ENUMS[propLower]) {
            for (const v of STYLE_ENUMS[propLower]) {
              items.push(new vscode.CompletionItem(v, vscode.CompletionItemKind.EnumMember));
            }
            return items;
          }
        }

        // 2. Object property key completions (not expecting a value)
        if (!ctx.expectingValue) {
          if (ctx.inTransitionBlock) {
            for (const p of ['background', 'color', 'opacity', 'width', 'borderRadius']) {
              const ci = new vscode.CompletionItem(p, vscode.CompletionItemKind.Property);
              ci.insertText = ctx.inString ? p : new vscode.SnippetString(`"${p}": \${1:160}`);
              items.push(ci);
            }
            return items;
          }

          if (ctx.inStyleBlock) {
            for (const sp of STYLE_PROPERTIES) {
              const ci = new vscode.CompletionItem(sp.name, vscode.CompletionItemKind.Property);
              ci.documentation = sp.doc;
              ci.insertText = ctx.inString ? sp.name : new vscode.SnippetString(sp.snippet);
              items.push(ci);
            }
            return items;
          }

          // Custom component props when inside e.g. { "type": "StatCard", ... }
          if (ctx.currentElementType && components.has(ctx.currentElementType)) {
            const comp = components.get(ctx.currentElementType);
            for (const propName of comp.props) {
              const ci = new vscode.CompletionItem(propName, vscode.CompletionItemKind.Property);
              ci.detail = `Prop of <${comp.name}>`;
              ci.sortText = `0_${propName}`;
              ci.insertText = ctx.inString ? propName : new vscode.SnippetString(`"${propName}": "\${1}"`);
              items.push(ci);
            }
          }

          for (const ep of ELEMENT_PROPERTIES) {
            const ci = new vscode.CompletionItem(ep.name, vscode.CompletionItemKind.Property);
            ci.documentation = ep.doc;
            ci.insertText = ctx.inString ? ep.name : new vscode.SnippetString(ep.snippet);
            items.push(ci);
          }
          return items;
        }

        return items;
      }
    },
    '@', '{', '.', '"', ':', ' '
  );

  // Hover tooltips for @tokens, $model properties/methods, and custom components
  const hoverProvider = vscode.languages.registerHoverProvider(selector, {
    provideHover(document, position) {
      const folder = vscode.workspace.getWorkspaceFolder(document.uri);
      const workspaceRoot = folder?.uri.fsPath || path.dirname(document.fileName);
      index.ensureScanned(workspaceRoot);

      const lineText = document.lineAt(position.line).text;

      // Hover on @token
      const tokenRange = document.getWordRangeAtPosition(position, /@[A-Za-z_][A-Za-z0-9_]*/);
      if (tokenRange) {
        const raw = document.getText(tokenRange);
        const tokenName = raw.slice(1);
        const tokens = loadThemeTokens(document.fileName);
        if (tokens[tokenName]) {
          const t = tokens[tokenName];
          const md = new vscode.MarkdownString(
            `**JsonSharp Theme Token** \`${raw}\`\n\n- Dark: \`${t.dark}\`\n- Light: \`${t.light}\``
          );
          return new vscode.Hover(md, tokenRange);
        }
      }

      const wordRange = document.getWordRangeAtPosition(position, /[A-Za-z_][A-Za-z0-9_-]*/);
      if (!wordRange) return null;
      const word = document.getText(wordRange);

      // Hover on global style class inside "class": "..."
      if (/"class(?:Name)?"\s*:/.test(lineText)) {
        const styleClasses = loadStyleClasses(document.fileName);
        if (styleClasses.has(word)) {
          const cls = styleClasses.get(word);
          const extNote = cls.extends.length > 0 ? ` *(extends ${cls.extends.map((e) => `\`${e}\``).join(', ')})*` : '';
          const md = new vscode.MarkdownString(
            `**JsonSharp Style Class** \`${cls.name}\`${extNote}\n\n\`\`\`json\n${JSON.stringify(cls.raw, null, 2)}\n\`\`\``
          );
          return new vscode.Hover(md, wordRange);
        }
      }

      // Hover on custom component name
      const components = loadSiblingComponents(document.fileName);
      if (components.has(word) && /"type"\s*:/.test(lineText)) {
        const comp = components.get(word);
        const md = new vscode.MarkdownString(
          `**Custom JsonSharp Component** \`${comp.name}\`\n\n` +
          `File: \`${path.relative(workspaceRoot, comp.filePath)}\`\n\n` +
          (comp.props.length ? `Props: ${comp.props.map((p) => `\`${p}\``).join(', ')}` : 'No inferred props') +
          (comp.hasSlot ? '\n\nSupports `<Slot>` child projection.' : '')
        );
        return new vscode.Hover(md, wordRange);
      }

      // Hover on $model property or method
      const rootModelMatch = document.getText().match(/"\$model"\s*:\s*"([^"]+)"/);
      const modelInfo = rootModelMatch ? index.findType(rootModelMatch[1]) : null;
      if (modelInfo) {
        const prop = modelInfo.properties.find(
          (p) => p.name.toLowerCase() === word.toLowerCase() || p.camelName.toLowerCase() === word.toLowerCase()
        );
        if (prop) {
          return new vscode.Hover(
            new vscode.MarkdownString(`**\`$model\` Property**\n\`\`\`csharp\n${prop.type} ${modelInfo.shortName}.${prop.name}\n\`\`\``),
            wordRange
          );
        }
        const method = modelInfo.methods.find((m) => m.name.toLowerCase() === word.toLowerCase());
        if (method) {
          const sig = `${method.returnType} ${modelInfo.shortName}.${method.name}(${method.params.map((p) => `${p.type} ${p.name}`).join(', ')})`;
          return new vscode.Hover(
            new vscode.MarkdownString(`**\`$model\` Action Method**\n\`\`\`csharp\n${sig}\n\`\`\``),
            wordRange
          );
        }
      }

      return null;
    }
  });

  // Inline color swatches for #hex colors and @themeTokens!
  const colorProvider = vscode.languages.registerColorProvider(selector, {
    provideDocumentColors(document) {
      const colors = [];
      const text = document.getText();
      const tokens = loadThemeTokens(document.fileName);

      // Match #RGB / #RRGGBB / #RRGGBBAA
      const hexRe = /#[0-9a-fA-F]{3,8}\b/g;
      let m;
      while ((m = hexRe.exec(text)) !== null) {
        const c = parseHexToVsColor(m[0]);
        if (!c) continue;
        const range = new vscode.Range(document.positionAt(m.index), document.positionAt(m.index + m[0].length));
        colors.push(new vscode.ColorInformation(range, c));
      }

      // Match @themeToken
      const tokRe = /@([A-Za-z_][A-Za-z0-9_]*)\b/g;
      while ((m = tokRe.exec(text)) !== null) {
        const entry = tokens[m[1]];
        if (!entry) continue;
        const c = parseHexToVsColor(entry.dark || entry.light);
        if (!c) continue;
        const range = new vscode.Range(document.positionAt(m.index), document.positionAt(m.index + m[0].length));
        colors.push(new vscode.ColorInformation(range, c));
      }

      return colors;
    },

    provideColorPresentations(color, ctx) {
      const existing = ctx.document.getText(ctx.range);
      if (existing.startsWith('@')) {
        // Keep @token as-is unless user picks a literal hex
        const hex = formatColorHex(color);
        return [new vscode.ColorPresentation(existing), new vscode.ColorPresentation(hex)];
      }
      return [new vscode.ColorPresentation(formatColorHex(color))];
    }
  });

  context.subscriptions.push(
    completionProvider,
    hoverProvider,
    colorProvider,
    vscode.workspace.onDidSaveTextDocument((doc) => {
      if (doc.fileName.endsWith('.cs')) index.invalidate();
    })
  );
}

function formatColorHex(c) {
  const toByte = (v) => Math.round(v * 255).toString(16).padStart(2, '0').toUpperCase();
  const base = `#${toByte(c.red)}${toByte(c.green)}${toByte(c.blue)}`;
  return c.alpha < 0.999 ? `${base}${toByte(c.alpha)}` : base;
}

module.exports = { registerIntelliSense, analyzeCursorContext, WorkspaceIndex };
