using JsonSharp.Core.Markup;

namespace JsonSharp.Core.Components;

public sealed record ComponentDescriptor(
    string Name,
    string Description,
    bool SupportsChildren,
    string[] SupportedProps);

public sealed class ComponentRegistry
{
    private readonly Dictionary<string, ComponentDescriptor> _descriptors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ElementTemplate> _jsonComponents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Func<ElementTemplate, ElementTemplate>> _factories = new(StringComparer.OrdinalIgnoreCase);

    public ComponentRegistry()
    {
        RegisterBuiltIn("Column", "Vertical flex stack container.", true, ["style", "hoverStyle", "pressedStyle", "onClick"]);
        RegisterBuiltIn("Row", "Horizontal flex stack container.", true, ["style", "hoverStyle", "pressedStyle", "onClick"]);
        RegisterBuiltIn("Grid", "Multi-column equal-width grid container ('columns', 'style.gap').", true, ["columns", "style", "smStyle", "mdStyle", "lgStyle"]);
        RegisterBuiltIn("Wrap", "Horizontal wrapping flow container for chips, tags, and responsive cards.", true, ["style", "smStyle", "mdStyle", "lgStyle"]);
        RegisterBuiltIn("Box", "Generic container/card box with background, border, padding, and alignment.", true, ["style", "hoverStyle", "pressedStyle", "onClick"]);
        RegisterBuiltIn("Text", "Renders styled text with optional {{expression}} interpolation.", false, ["text", "style"]);
        RegisterBuiltIn("Markdown", "Renders formatted Markdown (headings, bold, italic, inline code, links, lists, blockquotes, and fenced code blocks).", false, ["text", "style"]);
        RegisterBuiltIn("Button", "Interactive clickable button supporting label or child elements, hoverStyle, pressedStyle, and onClick.", true, ["label", "text", "onClick", "style", "hoverStyle", "pressedStyle"]);
        RegisterBuiltIn("TextInput", "Editable text input with focus ring, caret, placeholder, two-way 'bind', and 'onSubmit'.", false, ["bind", "placeholder", "onSubmit", "maxLength", "style", "hoverStyle", "focusStyle"]);
        RegisterBuiltIn("TextArea", "Multi-line scrollable text editor with wrapping, line-aware caret/selection, and undo/redo.", false, ["bind", "placeholder", "rows", "maxLength", "wrap", "onSubmit", "style", "hoverStyle", "focusStyle"]);
        RegisterBuiltIn("PasswordInput", "Masked password text input with optional reveal eye toggle.", false, ["bind", "placeholder", "revealToggle", "maxLength", "onSubmit", "style", "hoverStyle", "focusStyle"]);
        RegisterBuiltIn("NumberInput", "Numeric input field with min/max/step validation and +/- stepper controls.", false, ["bind", "value", "min", "max", "step", "format", "placeholder", "onSubmit", "style", "hoverStyle", "focusStyle"]);
        RegisterBuiltIn("Toggle", "Animated pill toggle switch bound to a bool or State<bool>.", false, ["bind", "label", "onClick", "style"]);
        RegisterBuiltIn("Checkbox", "Checkable box with optional label, indeterminate state, and two-way 'bind'.", false, ["bind", "label", "indeterminate", "onClick", "style"]);
        RegisterBuiltIn("RadioGroup", "Single-selection radio option group supporting row or column direction.", false, ["bind", "options", "direction", "onClick", "style"]);
        RegisterBuiltIn("Slider", "Draggable numeric slider bound to a number or State<int/float/double>.", false, ["bind", "min", "max", "step", "style"]);
        RegisterBuiltIn("Select", "Dropdown selector bound to a string or State<string> with 'options' list.", false, ["bind", "options", "placeholder", "style", "hoverStyle", "focusStyle"]);
        RegisterBuiltIn("ProgressBar", "Horizontal progress bar with determinate value/max, indeterminate shimmer, and optional percent label.", false, ["value", "bind", "max", "indeterminate", "showLabel", "style"]);
        RegisterBuiltIn("Spinner", "Animated rotating circular loading spinner.", false, ["size", "strokeWidth", "style"]);
        RegisterBuiltIn("Tabs", "Tab navigation bar supporting 'underline' or 'pill' variants bound to active tab value.", false, ["bind", "options", "tabs", "variant", "onClick", "style"]);
        RegisterBuiltIn("Divider", "Horizontal or vertical hairline separator with optional centered label.", false, ["orientation", "direction", "label", "style"]);
        RegisterBuiltIn("Image", "Renders PNG/JPEG/WebP image from 'src' with fit ('contain', 'cover', 'fill').", false, ["src", "fit", "style"]);
        RegisterBuiltIn("Svg", "Renders crisp DPI-independent vector SVG path data ('path', 'viewBox', 'strokeWidth', 'fill', 'style.color').", false, ["path", "viewBox", "strokeWidth", "fill", "style"]);
        RegisterBuiltIn("LineChart", "Smooth GPU area/line chart bound to 'text' or 'data' series ('Mon:12,Tue:18,Wed:25').", false, ["text", "data", "label", "style"]);
        RegisterBuiltIn("BarChart", "Vertical rounded bar chart bound to 'text' or 'data' series ('Q1:42,Q2:68,Q3:55').", false, ["text", "data", "label", "style"]);
        RegisterBuiltIn("PieChart", "Donut/pie chart with automatic color palette and legend bound to 'text' or 'data'.", false, ["text", "data", "label", "style"]);
        RegisterBuiltIn("Gauge", "Radial arc gauge displaying numeric 'value'/'max' with optional 'label'.", false, ["value", "bind", "max", "label", "style"]);
        RegisterBuiltIn("Modal", "Full-viewport dim backdrop overlay that centers its child dialog on top of all content.", true, ["if", "onClose", "style"]);
        RegisterBuiltIn("ScrollView", "Vertically scrollable container with clipping and scrollbar.", true, ["style"]);
        RegisterBuiltIn("VirtualList", "High-performance virtualized list that renders only visible rows for 10,000+ items.", true, ["itemHeight", "overscan", "style"]);
        RegisterBuiltIn("Table", "Virtualized sortable DataTable with sticky headers, row selection, and column alignment.", false, ["items", "columns", "rowHeight", "headerHeight", "sortBy", "sortDir", "selectedRow", "rowKey", "onSort", "onRowClick", "style"]);
        RegisterBuiltIn("Spacer", "Flexible empty space that expands (flex: 1 by default) inside Row or Column.", false, ["style"]);
        RegisterBuiltIn("Slot", "Placeholder inside reusable components where caller children are projected.", false, []);
        RegisterBuiltIn("RouterOutlet", "Renders the active page mapped on UiSession.Router.", false, ["id", "style"]);
    }

    public IReadOnlyCollection<ComponentDescriptor> Descriptors => _descriptors.Values;

    public void RegisterBuiltIn(string name, string description, bool supportsChildren, string[] supportedProps)
    {
        _descriptors[name] = new ComponentDescriptor(name, description, supportsChildren, supportedProps);
    }

    public void RegisterJsonComponent(string name, ElementTemplate template, string? description = null)
    {
        _jsonComponents[name] = template;
        _descriptors[name] = new ComponentDescriptor(
            name,
            description ?? $"Custom JSON component '{name}'.",
            SupportsChildren: true,
            SupportedProps: ["style", "hoverStyle", "pressedStyle", "focusStyle", "onClick"]);
    }

    public void RegisterFactory(string name, Func<ElementTemplate, ElementTemplate> factory, string? description = null)
    {
        _factories[name] = factory;
        _descriptors[name] = new ComponentDescriptor(
            name,
            description ?? $"Custom C# component '{name}'.",
            SupportsChildren: true,
            SupportedProps: ["style", "hoverStyle", "pressedStyle", "focusStyle", "onClick"]);
    }

    /// <summary>
    /// Registers a reusable component built with the C# Fluent UI Builder so it can be used
    /// inside <c>.jui.json</c> files or other C# views.
    /// </summary>
    public void RegisterCodeComponent(string name, Func<ElementTemplate, Builder.ElementBuilder> builder, string? description = null) =>
        RegisterFactory(name, instance => builder(instance).ToTemplate(), description);

    /// <summary>Registers a parameterless C# Fluent UI Builder component usable from JSON or C#.</summary>
    public void RegisterCodeComponent(string name, Func<Builder.ElementBuilder> builder, string? description = null) =>
        RegisterFactory(name, _ => builder().ToTemplate(), description);

    public int LoadComponentsFromDirectory(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
            return 0;

        int loaded = 0;
        foreach (var file in Directory.EnumerateFiles(directoryPath, "*.jui.json", SearchOption.TopDirectoryOnly))
        {
            var fileName = Path.GetFileName(file);
            var compName = fileName[..^".jui.json".Length];
            var template = JsonMarkupParser.ParseFile(file);
            RegisterJsonComponent(compName, template);
            loaded++;
        }

        return loaded;
    }

    public bool TryExpandCustomComponent(
        ElementTemplate instance,
        out ElementTemplate expanded,
        out bool isJsonComponent)
    {
        if (_factories.TryGetValue(instance.Type, out var factory))
        {
            var raw = factory(instance);
            expanded = raw with
            {
                Id = instance.Id ?? raw.Id,
                Key = instance.Key ?? raw.Key,
                Class = CombineClasses(raw.Class, instance.Class),
                Style = raw.Style.Merge(instance.Style),
                DynamicStyle = MergeDynamicStyles(raw.DynamicStyle, instance.DynamicStyle),
                OnClick = instance.OnClick ?? raw.OnClick,
                OnSubmit = instance.OnSubmit ?? raw.OnSubmit,
                SourceLine = instance.SourceLine ?? raw.SourceLine
            };
            isJsonComponent = false;
            return true;
        }

        if (_jsonComponents.TryGetValue(instance.Type, out var template))
        {
            var mergedDynamic = MergeDynamicStyles(template.DynamicStyle, instance.DynamicStyle);
            var projected = ProjectSlots(template, instance.Children);

            expanded = projected with
            {
                Id = instance.Id ?? projected.Id,
                Class = CombineClasses(projected.Class, instance.Class),
                Key = instance.Key ?? projected.Key,
                Style = projected.Style.Merge(instance.Style),
                DynamicStyle = mergedDynamic,
                HoverStyle = instance.HoverStyle ?? projected.HoverStyle,
                DynamicHoverStyle = MergeDynamicStyles(projected.DynamicHoverStyle, instance.DynamicHoverStyle),
                PressedStyle = instance.PressedStyle ?? projected.PressedStyle,
                DynamicPressedStyle = MergeDynamicStyles(projected.DynamicPressedStyle, instance.DynamicPressedStyle),
                FocusStyle = instance.FocusStyle ?? projected.FocusStyle,
                DynamicFocusStyle = MergeDynamicStyles(projected.DynamicFocusStyle, instance.DynamicFocusStyle),
                OnClick = instance.OnClick ?? projected.OnClick,
                OnSubmit = instance.OnSubmit ?? projected.OnSubmit,
                Bind = instance.Bind ?? projected.Bind,
                Placeholder = instance.Placeholder ?? projected.Placeholder,
                SourceLine = instance.SourceLine ?? projected.SourceLine
            };
            isJsonComponent = true;
            return true;
        }

        expanded = instance;
        isJsonComponent = false;
        return false;
    }

    private static ElementTemplate ProjectSlots(ElementTemplate template, IReadOnlyList<ElementTemplate> slotChildren)
    {
        if (template.Children.Count == 0)
            return template;

        bool changed = false;
        var nextChildren = new List<ElementTemplate>(template.Children.Count);

        foreach (var child in template.Children)
        {
            if (child.Type.Equals("Slot", StringComparison.OrdinalIgnoreCase))
            {
                changed = true;
                if (slotChildren.Count > 0)
                    nextChildren.AddRange(slotChildren);
                else if (child.Children.Count > 0)
                    nextChildren.AddRange(child.Children); // fallback slot content
            }
            else
            {
                var projected = ProjectSlots(child, slotChildren);
                if (!ReferenceEquals(projected, child))
                    changed = true;
                nextChildren.Add(projected);
            }
        }

        return changed ? template with { Children = nextChildren } : template;
    }

    private static IReadOnlyDictionary<string, string>? MergeDynamicStyles(
        IReadOnlyDictionary<string, string>? baseDyn,
        IReadOnlyDictionary<string, string>? overlayDyn)
    {
        if (baseDyn is null) return overlayDyn;
        if (overlayDyn is null) return baseDyn;

        var merged = new Dictionary<string, string>(baseDyn, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in overlayDyn)
            merged[kv.Key] = kv.Value;
        return merged;
    }

    private static string? CombineClasses(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a)) return b;
        if (string.IsNullOrWhiteSpace(b)) return a;
        return $"{a} {b}";
    }

    public bool IsKnownType(string type) => _descriptors.ContainsKey(type);
}
