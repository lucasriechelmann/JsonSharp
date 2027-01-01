using System.Globalization;
using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Builder;

/// <summary>
/// Fluent style configurator for hover, pressed, focus, and responsive breakpoint styles.
/// Supports both strongly-typed values and <c>@theme</c> tokens (e.g. <c>"@accent"</c>).
/// </summary>
public sealed class StyleBuilder
{
    internal UiStyle Static { get; private set; } = UiStyle.Empty;
    internal Dictionary<string, string>? Dynamic { get; private set; }

    public StyleBuilder Width(float px) { Static = Static with { Width = Length.Px(px) }; return this; }
    public StyleBuilder Width(string value) => SetDynamic("width", value);
    public StyleBuilder Height(float px) { Static = Static with { Height = Length.Px(px) }; return this; }
    public StyleBuilder Height(string value) => SetDynamic("height", value);
    public StyleBuilder Size(float w, float h) => Width(w).Height(h);
    public StyleBuilder Fill() => Width("100%").Height("100%");
    public StyleBuilder MinWidth(float px) { Static = Static with { MinWidth = px }; return this; }
    public StyleBuilder MaxWidth(float px) { Static = Static with { MaxWidth = px }; return this; }
    public StyleBuilder MinHeight(float px) { Static = Static with { MinHeight = px }; return this; }
    public StyleBuilder MaxHeight(float px) { Static = Static with { MaxHeight = px }; return this; }
    public StyleBuilder Flex(float value) { Static = Static with { Flex = value }; return this; }
    public StyleBuilder Gap(float px) { Static = Static with { Gap = px }; return this; }

    public StyleBuilder Padding(float all) { Static = Static with { Padding = new Thickness(all) }; return this; }
    public StyleBuilder Padding(float vertical, float horizontal) { Static = Static with { Padding = new Thickness(vertical, horizontal) }; return this; }
    public StyleBuilder Padding(float top, float right, float bottom, float left) { Static = Static with { Padding = new Thickness(top, right, bottom, left) }; return this; }

    public StyleBuilder Margin(float all) { Static = Static with { Margin = new Thickness(all) }; return this; }
    public StyleBuilder Margin(float vertical, float horizontal) { Static = Static with { Margin = new Thickness(vertical, horizontal) }; return this; }
    public StyleBuilder Margin(float top, float right, float bottom, float left) { Static = Static with { Margin = new Thickness(top, right, bottom, left) }; return this; }

    public StyleBuilder Align(AlignItems align) { Static = Static with { Align = align }; return this; }
    public StyleBuilder Align(string align) => SetDynamic("align", align);
    public StyleBuilder Justify(JustifyContent justify) { Static = Static with { Justify = justify }; return this; }
    public StyleBuilder Justify(string justify) => SetDynamic("justify", justify);
    public StyleBuilder Center() => Align(AlignItems.Center).Justify(JustifyContent.Center);

    public StyleBuilder Background(UiColor color) { Static = Static with { Background = color }; return this; }
    public StyleBuilder Background(string colorOrToken) => SetDynamic("background", colorOrToken);
    public StyleBuilder Color(UiColor color) { Static = Static with { Color = color }; return this; }
    public StyleBuilder Color(string colorOrToken) => SetDynamic("color", colorOrToken);
    public StyleBuilder BorderColor(UiColor color) { Static = Static with { BorderColor = color }; return this; }
    public StyleBuilder BorderColor(string colorOrToken) => SetDynamic("borderColor", colorOrToken);
    public StyleBuilder BorderWidth(float px) { Static = Static with { BorderWidth = px }; return this; }
    public StyleBuilder Border(float width, string colorOrToken) => BorderWidth(width).BorderColor(colorOrToken);
    public StyleBuilder Border(float width, UiColor color) => BorderWidth(width).BorderColor(color);
    public StyleBuilder Radius(float px) { Static = Static with { BorderRadius = px }; return this; }
    public StyleBuilder BorderRadius(float px) => Radius(px);

    public StyleBuilder FontSize(float px) { Static = Static with { FontSize = px }; return this; }
    public StyleBuilder FontWeight(FontWeight weight) { Static = Static with { FontWeight = weight }; return this; }
    public StyleBuilder Bold() => FontWeight(Styling.FontWeight.Bold);
    public StyleBuilder SemiBold() => FontWeight(Styling.FontWeight.SemiBold);
    public StyleBuilder Medium() => FontWeight(Styling.FontWeight.Medium);
    public StyleBuilder TextAlign(TextAlign align) { Static = Static with { TextAlign = align }; return this; }
    public StyleBuilder FontFamily(string family) { Static = Static with { FontFamily = family }; return this; }

    public StyleBuilder Opacity(float value) { Static = Static with { Opacity = value }; return this; }
    public StyleBuilder Scale(float value) { Static = Static with { Scale = value }; return this; }
    public StyleBuilder Rotate(float degrees) { Static = Static with { Rotate = degrees }; return this; }
    public StyleBuilder Translate(float x, float y) { Static = Static with { TranslateX = x, TranslateY = y }; return this; }
    public StyleBuilder Shadow(string shadowSpec) => SetDynamic("shadow", shadowSpec);
    public StyleBuilder Shadow(BoxShadow shadow) { Static = Static with { Shadow = shadow }; return this; }
    public StyleBuilder Animation(string animationSpec) => SetDynamic("animation", animationSpec);

    public StyleBuilder Transition(string property, float durationMs)
    {
        var map = Static.Transitions is not null
            ? new Dictionary<string, float>(Static.Transitions, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        map[property] = durationMs;
        Static = Static with { Transitions = map };
        return this;
    }

    public StyleBuilder Merge(UiStyle overlay)
    {
        Static = Static.Merge(overlay);
        return this;
    }

    public StyleBuilder SetDynamic(string propertyName, string rawValue)
    {
        Dynamic ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Dynamic[propertyName] = rawValue;
        return this;
    }
}

/// <summary>
/// Fluent C# UI element builder allowing complete JsonSharp layouts to be constructed
/// purely in C# (zero JSON required) or composed alongside <c>.jui.json</c> files.
/// </summary>
public sealed class ElementBuilder
{
    internal bool IsFragment { get; init; }
    internal string TypeName { get; }

    private string? _id;
    private readonly List<string> _classes = [];
    private string? _key;
    private string? _text;
    private string? _label;
    private string? _placeholder;
    private string? _bind;
    private string? _src;
    private string? _fit;
    private string? _svgPath;
    private string? _viewBox;
    private float? _strokeWidth;
    private bool? _fillSvg;
    private int? _columns;
    private List<TableColumn>? _tableColumns;
    private IReadOnlyList<object?>? _tableItems;
    private string? _itemsExpr;
    private float? _itemHeight;
    private float? _headerHeight;
    private int? _overscan;
    private string? _rowKey;
    private string? _sortBy;
    private string? _sortDir;
    private string? _selectedRow;
    private List<SelectOption>? _options;
    private string? _onClickExpr;
    private string? _onSubmitExpr;
    private string? _onCloseExpr;
    private string? _onSortExpr;
    private string? _onRowClickExpr;
    private string? _onDropExpr;
    private bool _isDraggable;
    private string? _dragData;
    private string? _tooltip;
    private List<ContextMenuItem>? _contextMenu;
    private Dictionary<string, string>? _shortcuts;
    private Dictionary<string, Action>? _compiledShortcuts;
    private string? _role;
    private string? _ariaLabel;
    private bool _isDisabled;
    private string? _errorText;
    private ValidationRules? _validation;
    private float? _min;
    private float? _max;
    private float? _step;
    private bool? _isChecked;
    private float? _numericValue;
    private bool _isIndeterminate;
    private string? _direction;
    private string? _orientation;
    private int? _rows;
    private int? _maxLength;
    private bool? _wrap;
    private bool? _revealToggle;
    private string? _valueExpr;
    private string? _format;
    private bool? _showLabel;
    private float? _controlSize;
    private string? _variant;
    private Dictionary<string, string>? _props;

    private Action? _compiledOnClick;
    private Func<Task>? _compiledOnClickAsync;
    private Action? _compiledOnSubmit;
    private Func<Task>? _compiledOnSubmitAsync;
    private Action? _compiledOnClose;
    private Func<Task>? _compiledOnCloseAsync;
    private Action<string>? _compiledOnSort;
    private Action<object?>? _compiledOnRowClick;
    private Action<string>? _compiledOnDrop;
    private Action<object?>? _compiledBindSetter;

    private readonly StyleBuilder _style = new();
    private StyleBuilder? _hoverStyle;
    private StyleBuilder? _pressedStyle;
    private StyleBuilder? _focusStyle;
    private StyleBuilder? _smStyle;
    private StyleBuilder? _mdStyle;
    private StyleBuilder? _lgStyle;

    internal List<ElementBuilder> Children { get; } = [];

    public ElementBuilder(string type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        TypeName = type;
    }

    internal static ElementBuilder CreateFragment(IEnumerable<ElementBuilder?> children)
    {
        var frag = new ElementBuilder("Fragment") { IsFragment = true };
        frag.Add(children);
        return frag;
    }

    // ── Identity & Structure ──────────────────────────────────────────

    public ElementBuilder Id(string id) { _id = id; return this; }
    public ElementBuilder Key(string key) { _key = key; return this; }

    public ElementBuilder Class(params string[] classNames)
    {
        foreach (var c in classNames)
        {
            if (!string.IsNullOrWhiteSpace(c))
            {
                foreach (var part in c.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    _classes.Add(part);
            }
        }
        return this;
    }

    public ElementBuilder Add(params ElementBuilder?[] children)
    {
        foreach (var child in children)
        {
            if (child is null) continue;
            if (child.IsFragment)
                Children.AddRange(child.Children);
            else
                Children.Add(child);
        }
        return this;
    }

    public ElementBuilder Add(IEnumerable<ElementBuilder?> children)
    {
        foreach (var child in children)
        {
            if (child is null) continue;
            if (child.IsFragment)
                Children.AddRange(child.Children);
            else
                Children.Add(child);
        }
        return this;
    }

    // ── Content & Widget Props ────────────────────────────────────────

    public ElementBuilder Text(string? text) { _text = text; return this; }
    public ElementBuilder Label(string? label) { _label = label; return this; }
    public ElementBuilder Placeholder(string? placeholder) { _placeholder = placeholder; return this; }
    public ElementBuilder Tooltip(string? tooltip) { _tooltip = tooltip; return this; }
    public ElementBuilder Role(string? role) { _role = role; return this; }
    public ElementBuilder AriaLabel(string? ariaLabel) { _ariaLabel = ariaLabel; return this; }
    public ElementBuilder Disabled(bool disabled = true) { _isDisabled = disabled; return this; }
    public ElementBuilder Error(string? errorText) { _errorText = errorText; return this; }
    public ElementBuilder Validation(ValidationRules rules) { _validation = rules; return this; }
    public ElementBuilder Prop(string key, string value)
    {
        _props ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _props[key] = value;
        return this;
    }

    // Image / Svg
    public ElementBuilder Src(string src) { _src = src; return this; }
    public ElementBuilder Fit(string fit) { _fit = fit; return this; }
    public ElementBuilder SvgPath(string path) { _svgPath = path; return this; }
    public ElementBuilder ViewBox(string viewBox) { _viewBox = viewBox; return this; }
    public ElementBuilder StrokeWidth(float width) { _strokeWidth = width; return this; }
    public ElementBuilder FillSvg(bool fill = true) { _fillSvg = fill; return this; }

    // Grid / Slider / Select / VirtualList / Table
    public ElementBuilder Columns(int columns) { _columns = columns; return this; }
    public ElementBuilder Min(float min) { _min = min; return this; }
    public ElementBuilder Max(float max) { _max = max; return this; }
    public ElementBuilder Step(float step) { _step = step; return this; }
    public ElementBuilder Indeterminate(bool indeterminate = true) { _isIndeterminate = indeterminate; return this; }
    public ElementBuilder Direction(string direction) { _direction = direction; return this; }
    public ElementBuilder Orientation(string orientation) { _orientation = orientation; return this; }
    public ElementBuilder Rows(int rows) { _rows = Math.Max(1, rows); return this; }
    public ElementBuilder MaxLength(int maxLength) { _maxLength = Math.Max(1, maxLength); return this; }
    public ElementBuilder Wrap(bool wrap = true) { _wrap = wrap; return this; }
    public ElementBuilder RevealToggle(bool enabled = true) { _revealToggle = enabled; return this; }
    public ElementBuilder Value(float value) { _numericValue = value; return this; }
    public ElementBuilder Value(string valueExpr) { _valueExpr = valueExpr; return this; }
    public ElementBuilder Format(string format) { _format = format; return this; }
    public ElementBuilder ShowLabel(bool show = true) { _showLabel = show; return this; }
    public ElementBuilder ControlSize(float px) { _controlSize = MathF.Max(8f, px); return this; }
    public ElementBuilder Variant(string variant) { _variant = variant; return this; }
    public ElementBuilder Options(IEnumerable<SelectOption> options) { _options = options.ToList(); return this; }
    public ElementBuilder Option(string value, string? label = null)
    {
        _options ??= [];
        _options.Add(new SelectOption(value, label ?? value));
        return this;
    }
    public ElementBuilder ItemHeight(float px) { _itemHeight = px; return this; }
    public ElementBuilder HeaderHeight(float px) { _headerHeight = px; return this; }
    public ElementBuilder Overscan(int count) { _overscan = count; return this; }
    public ElementBuilder TableColumns(IEnumerable<TableColumn> columns) { _tableColumns = columns.ToList(); return this; }
    public ElementBuilder Items(IEnumerable<object?> items) { _tableItems = items as IReadOnlyList<object?> ?? items.ToList(); return this; }
    public ElementBuilder Items(string expression) { _itemsExpr = expression; return this; }
    public ElementBuilder RowKey(string rowKey) { _rowKey = rowKey; return this; }
    public ElementBuilder SortBy(string? sortBy, string? sortDir = "asc") { _sortBy = sortBy; _sortDir = sortDir; return this; }
    public ElementBuilder SelectedRow(string? key) { _selectedRow = key; return this; }

    // Drag / ContextMenu / Shortcuts
    public ElementBuilder Draggable(string? dragData = null) { _isDraggable = true; _dragData = dragData; return this; }
    public ElementBuilder ContextMenu(params ContextMenuItem[] items) { _contextMenu = items.ToList(); return this; }
    public ElementBuilder Shortcut(string chord, Action handler)
    {
        _compiledShortcuts ??= new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
        _compiledShortcuts[ShortcutNormalizer.Normalize(chord)] = handler;
        return this;
    }
    public ElementBuilder Shortcut(string chord, string actionExpr)
    {
        _shortcuts ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _shortcuts[ShortcutNormalizer.Normalize(chord)] = actionExpr;
        return this;
    }

    // ── Two-Way Bindings (Expression OR Direct Strongly-Typed C#) ────

    public ElementBuilder Bind(string path) { _bind = path; return this; }

    public ElementBuilder BindText(string? currentValue, Action<string> onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        _text = currentValue ?? string.Empty;
        _compiledBindSetter = val => onChanged(val?.ToString() ?? string.Empty);
        return this;
    }

    public ElementBuilder BindChecked(bool currentValue, Action<bool> onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        _isChecked = currentValue;
        _compiledBindSetter = val => onChanged(val is bool b && b);
        return this;
    }

    public ElementBuilder BindValue(float currentValue, Action<float> onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        _numericValue = currentValue;
        _compiledBindSetter = val =>
        {
            if (val is IConvertible conv)
                onChanged(Convert.ToSingle(conv, CultureInfo.InvariantCulture));
        };
        return this;
    }

    public ElementBuilder BindValue(int currentValue, Action<int> onChanged)
    {
        ArgumentNullException.ThrowIfNull(onChanged);
        _numericValue = currentValue;
        _compiledBindSetter = val =>
        {
            if (val is IConvertible conv)
                onChanged((int)MathF.Round(Convert.ToSingle(conv, CultureInfo.InvariantCulture)));
        };
        return this;
    }

    // ── Events (Direct C# Lambdas OR Expression Strings) ─────────────

    public ElementBuilder OnClick(Action handler) { _compiledOnClick = handler; return this; }
    public ElementBuilder OnClick(Func<Task> asyncHandler) { _compiledOnClickAsync = asyncHandler; return this; }
    public ElementBuilder OnClick(string actionExpr) { _onClickExpr = actionExpr; return this; }

    public ElementBuilder OnSubmit(Action handler) { _compiledOnSubmit = handler; return this; }
    public ElementBuilder OnSubmit(Func<Task> asyncHandler) { _compiledOnSubmitAsync = asyncHandler; return this; }
    public ElementBuilder OnSubmit(string actionExpr) { _onSubmitExpr = actionExpr; return this; }

    public ElementBuilder OnClose(Action handler) { _compiledOnClose = handler; return this; }
    public ElementBuilder OnClose(Func<Task> asyncHandler) { _compiledOnCloseAsync = asyncHandler; return this; }
    public ElementBuilder OnClose(string actionExpr) { _onCloseExpr = actionExpr; return this; }

    public ElementBuilder OnSort(Action<string> handler) { _compiledOnSort = handler; return this; }
    public ElementBuilder OnSort(string actionExpr) { _onSortExpr = actionExpr; return this; }

    public ElementBuilder OnRowClick(Action<object?> handler) { _compiledOnRowClick = handler; return this; }
    public ElementBuilder OnRowClick(string actionExpr) { _onRowClickExpr = actionExpr; return this; }

    public ElementBuilder OnDrop(Action<string> handler) { _compiledOnDrop = handler; return this; }
    public ElementBuilder OnDrop(string actionExpr) { _onDropExpr = actionExpr; return this; }

    // ── Fluent Styling (Delegates directly to StyleBuilder) ──────────

    public ElementBuilder Width(float px) { _style.Width(px); return this; }
    public ElementBuilder Width(string value) { _style.Width(value); return this; }
    public ElementBuilder Height(float px) { _style.Height(px); return this; }
    public ElementBuilder Height(string value) { _style.Height(value); return this; }
    public ElementBuilder Size(float w, float h) { _style.Size(w, h); return this; }
    public ElementBuilder Fill() { _style.Fill(); return this; }
    public ElementBuilder MinWidth(float px) { _style.MinWidth(px); return this; }
    public ElementBuilder MaxWidth(float px) { _style.MaxWidth(px); return this; }
    public ElementBuilder MinHeight(float px) { _style.MinHeight(px); return this; }
    public ElementBuilder MaxHeight(float px) { _style.MaxHeight(px); return this; }
    public ElementBuilder Flex(float value) { _style.Flex(value); return this; }
    public ElementBuilder Gap(float px) { _style.Gap(px); return this; }

    public ElementBuilder Padding(float all) { _style.Padding(all); return this; }
    public ElementBuilder Padding(float vertical, float horizontal) { _style.Padding(vertical, horizontal); return this; }
    public ElementBuilder Padding(float top, float right, float bottom, float left) { _style.Padding(top, right, bottom, left); return this; }

    public ElementBuilder Margin(float all) { _style.Margin(all); return this; }
    public ElementBuilder Margin(float vertical, float horizontal) { _style.Margin(vertical, horizontal); return this; }
    public ElementBuilder Margin(float top, float right, float bottom, float left) { _style.Margin(top, right, bottom, left); return this; }

    public ElementBuilder Align(AlignItems align) { _style.Align(align); return this; }
    public ElementBuilder Align(string align) { _style.Align(align); return this; }
    public ElementBuilder Justify(JustifyContent justify) { _style.Justify(justify); return this; }
    public ElementBuilder Justify(string justify) { _style.Justify(justify); return this; }
    public ElementBuilder Center() { _style.Center(); return this; }

    public ElementBuilder Background(UiColor color) { _style.Background(color); return this; }
    public ElementBuilder Background(string colorOrToken) { _style.Background(colorOrToken); return this; }
    public ElementBuilder Color(UiColor color) { _style.Color(color); return this; }
    public ElementBuilder Color(string colorOrToken) { _style.Color(colorOrToken); return this; }
    public ElementBuilder BorderColor(UiColor color) { _style.BorderColor(color); return this; }
    public ElementBuilder BorderColor(string colorOrToken) { _style.BorderColor(colorOrToken); return this; }
    public ElementBuilder BorderWidth(float px) { _style.BorderWidth(px); return this; }
    public ElementBuilder Border(float width, string colorOrToken) { _style.Border(width, colorOrToken); return this; }
    public ElementBuilder Border(float width, UiColor color) { _style.Border(width, color); return this; }
    public ElementBuilder Radius(float px) { _style.Radius(px); return this; }
    public ElementBuilder BorderRadius(float px) { _style.BorderRadius(px); return this; }

    public ElementBuilder FontSize(float px) { _style.FontSize(px); return this; }
    public ElementBuilder FontWeight(FontWeight weight) { _style.FontWeight(weight); return this; }
    public ElementBuilder Bold() { _style.Bold(); return this; }
    public ElementBuilder SemiBold() { _style.SemiBold(); return this; }
    public ElementBuilder Medium() { _style.Medium(); return this; }
    public ElementBuilder TextAlign(TextAlign align) { _style.TextAlign(align); return this; }
    public ElementBuilder FontFamily(string family) { _style.FontFamily(family); return this; }

    public ElementBuilder Opacity(float value) { _style.Opacity(value); return this; }
    public ElementBuilder Scale(float value) { _style.Scale(value); return this; }
    public ElementBuilder Rotate(float degrees) { _style.Rotate(degrees); return this; }
    public ElementBuilder Translate(float x, float y) { _style.Translate(x, y); return this; }
    public ElementBuilder Shadow(string shadowSpec) { _style.Shadow(shadowSpec); return this; }
    public ElementBuilder Shadow(BoxShadow shadow) { _style.Shadow(shadow); return this; }
    public ElementBuilder Animation(string animationSpec) { _style.Animation(animationSpec); return this; }
    public ElementBuilder Transition(string property, float durationMs) { _style.Transition(property, durationMs); return this; }
    public ElementBuilder Style(UiStyle overlay) { _style.Merge(overlay); return this; }
    public ElementBuilder Style(Action<StyleBuilder> configure) { configure(_style); return this; }

    public ElementBuilder Hover(Action<StyleBuilder> configure)
    {
        _hoverStyle ??= new StyleBuilder();
        configure(_hoverStyle);
        return this;
    }

    public ElementBuilder Pressed(Action<StyleBuilder> configure)
    {
        _pressedStyle ??= new StyleBuilder();
        configure(_pressedStyle);
        return this;
    }

    public ElementBuilder Focus(Action<StyleBuilder> configure)
    {
        _focusStyle ??= new StyleBuilder();
        configure(_focusStyle);
        return this;
    }

    public ElementBuilder Sm(Action<StyleBuilder> configure)
    {
        _smStyle ??= new StyleBuilder();
        configure(_smStyle);
        return this;
    }

    public ElementBuilder Md(Action<StyleBuilder> configure)
    {
        _mdStyle ??= new StyleBuilder();
        configure(_mdStyle);
        return this;
    }

    public ElementBuilder Lg(Action<StyleBuilder> configure)
    {
        _lgStyle ??= new StyleBuilder();
        configure(_lgStyle);
        return this;
    }

    // ── Conversion to ElementTemplate (Hybrid / ComponentRegistry) ───

    public ElementTemplate ToTemplate() => new()
    {
        Type = TypeName,
        Id = _id,
        Class = _classes.Count > 0 ? string.Join(' ', _classes) : null,
        Key = _key,
        Text = _text,
        Label = _label,
        Placeholder = _placeholder,
        Bind = _bind,
        Src = _src,
        Fit = _fit,
        SvgPath = _svgPath,
        ViewBox = _viewBox,
        StrokeWidth = _strokeWidth,
        FillSvg = _fillSvg,
        Columns = _columns,
        TableColumns = _tableColumns ?? (IReadOnlyList<TableColumn>)[],
        Options = _options ?? (IReadOnlyList<SelectOption>)[],
        Items = _itemsExpr,
        ItemHeight = _itemHeight,
        HeaderHeight = _headerHeight,
        Overscan = _overscan,
        RowKey = _rowKey,
        SortBy = _sortBy,
        SortDir = _sortDir,
        SelectedRow = _selectedRow,
        OnClick = _onClickExpr,
        OnSubmit = _onSubmitExpr,
        OnClose = _onCloseExpr,
        OnSort = _onSortExpr,
        OnRowClick = _onRowClickExpr,
        OnDrop = _onDropExpr,
        Draggable = _isDraggable ? "true" : null,
        DragData = _dragData,
        Tooltip = _tooltip,
        ContextMenu = _contextMenu ?? (IReadOnlyList<ContextMenuItem>)[],
        Shortcuts = _shortcuts,
        Role = _role,
        AriaLabel = _ariaLabel,
        Disabled = _isDisabled ? "true" : null,
        ErrorText = _errorText,
        Validation = _validation,
        Min = _min,
        Max = _max,
        Step = _step,
        Indeterminate = _isIndeterminate ? "true" : null,
        Direction = _direction,
        Orientation = _orientation,
        Rows = _rows,
        MaxLength = _maxLength,
        Wrap = _wrap,
        RevealToggle = _revealToggle,
        ValueExpr = _valueExpr ?? _numericValue?.ToString(CultureInfo.InvariantCulture),
        Format = _format,
        ShowLabel = _showLabel,
        Size = _controlSize,
        Variant = _variant,
        Style = _style.Static,
        DynamicStyle = _style.Dynamic,
        HoverStyle = _hoverStyle?.Static,
        DynamicHoverStyle = _hoverStyle?.Dynamic,
        PressedStyle = _pressedStyle?.Static,
        DynamicPressedStyle = _pressedStyle?.Dynamic,
        FocusStyle = _focusStyle?.Static,
        DynamicFocusStyle = _focusStyle?.Dynamic,
        SmStyle = _smStyle?.Static,
        DynamicSmStyle = _smStyle?.Dynamic,
        MdStyle = _mdStyle?.Static,
        DynamicMdStyle = _mdStyle?.Dynamic,
        LgStyle = _lgStyle?.Static,
        DynamicLgStyle = _lgStyle?.Dynamic,
        Props = _props ?? (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        Children = Children.Select(c => c.ToTemplate()).ToList()
    };

    // ── Direct UiNode Construction (Zero-JSON Runtime) ───────────────

    public UiNode Build(
        UiTheme? theme = null,
        StyleSheet? styleSheet = null,
        ComponentRegistry? registry = null,
        object? state = null,
        string pathPrefix = "root",
        int siblingIndex = 0)
    {
        // Support mounting custom JSON or C# registered components directly from C# fluent code!
        if (registry is not null && registry.TryExpandCustomComponent(ToTemplate(), out var expanded, out _))
        {
            var reconciler = new TreeReconciler(registry);
            var builtList = reconciler.BuildSubtree(expanded, state, theme, styleSheet, pathPrefix, siblingIndex);
            var expandedNode = builtList.Count > 0 ? builtList[0] : new UiNode { NodeId = _id ?? $"{pathPrefix}/{siblingIndex}", Type = TypeName };
            AttachCompiledDelegates(expandedNode);
            return expandedNode;
        }

        var defaultId = $"{pathPrefix}/{siblingIndex}";
        var nodeId = !string.IsNullOrEmpty(_id)
            ? _id
            : !string.IsNullOrEmpty(_key)
                ? $"{defaultId}:{_key}"
                : defaultId;

        var classLayers = styleSheet is not null && _classes.Count > 0
            ? styleSheet.ResolveClasses(string.Join(' ', _classes))
            : ResolvedStyleLayers.Empty;

        var evaluatedStyle = ResolveLayer(classLayers.Style, classLayers.DynamicStyle, _style, theme, alwaysReturn: true)!;
        var evaluatedHover = ResolveLayer(classLayers.HoverStyle, classLayers.DynamicHoverStyle, _hoverStyle, theme, alwaysReturn: false);
        var evaluatedPressed = ResolveLayer(classLayers.PressedStyle, classLayers.DynamicPressedStyle, _pressedStyle, theme, alwaysReturn: false);
        var evaluatedFocus = ResolveLayer(classLayers.FocusStyle, classLayers.DynamicFocusStyle, _focusStyle, theme, alwaysReturn: false);
        var evaluatedSm = ResolveSingle(_smStyle, theme);
        var evaluatedMd = ResolveSingle(_mdStyle, theme);
        var evaluatedLg = ResolveSingle(_lgStyle, theme);

        var emptyScope = EmptyScope;
        var typeLower = TypeName.ToLowerInvariant();

        string? textValue = _text;
        bool isChecked = _isChecked ?? false;
        float numericValue = _numericValue ?? 0f;

        if (!string.IsNullOrWhiteSpace(_bind) && state is not null)
        {
            if (typeLower is "textinput" or "textarea" or "passwordinput" or "select" or "radiogroup" or "tabs")
            {
                textValue = ExpressionEvaluator.Evaluate(_bind, state, emptyScope)?.ToString() ?? string.Empty;
            }
            else if (typeLower is "toggle" or "checkbox")
            {
                isChecked = ExpressionEvaluator.EvaluateBool(_bind, state, emptyScope);
            }
            else if (typeLower is "slider" or "progressbar" or "numberinput")
            {
                var bound = ExpressionEvaluator.Evaluate(_bind, state, emptyScope);
                if (bound is IConvertible conv)
                    numericValue = Convert.ToSingle(conv, CultureInfo.InvariantCulture);
            }
        }

        if (typeLower == "numberinput" && textValue is null)
        {
            textValue = !string.IsNullOrWhiteSpace(_format)
                ? numericValue.ToString(_format, CultureInfo.InvariantCulture)
                : numericValue.ToString("G", CultureInfo.InvariantCulture);
        }

        IReadOnlyList<object?> tableItems = _tableItems ?? [];
        if (typeLower == "table" && _tableItems is null && !string.IsNullOrWhiteSpace(_itemsExpr) && state is not null)
        {
            tableItems = VirtualWindowContext.MaterializeList(ExpressionEvaluator.Evaluate(_itemsExpr, state, emptyScope));
        }

        var node = new UiNode
        {
            NodeId = nodeId,
            Type = TypeName,
            Key = _key,
            Text = textValue,
            Label = _label,
            Placeholder = _placeholder,
            Bind = _bind,
            Src = _src,
            Fit = _fit,
            SvgPath = _svgPath,
            ViewBox = _viewBox,
            StrokeWidth = _strokeWidth,
            FillSvg = _fillSvg,
            Columns = _columns ?? 2,
            TableColumns = _tableColumns ?? (IReadOnlyList<TableColumn>)[],
            TableItems = tableItems,
            ItemHeight = _itemHeight ?? (typeLower == "table" ? 38f : 40f),
            HeaderHeight = _headerHeight ?? 40f,
            Overscan = _overscan ?? 3,
            RowKey = _rowKey,
            SortBy = _sortBy,
            SortDir = _sortDir,
            SelectedRowKey = _selectedRow,
            Options = _options ?? (IReadOnlyList<SelectOption>)[],
            OnClick = _onClickExpr,
            OnSubmit = _onSubmitExpr,
            OnClose = _onCloseExpr,
            OnSort = _onSortExpr,
            OnRowClick = _onRowClickExpr,
            OnDrop = _onDropExpr,
            IsDraggable = _isDraggable,
            DragData = _dragData,
            Tooltip = _tooltip,
            ContextMenu = _contextMenu ?? (IReadOnlyList<ContextMenuItem>)[],
            Shortcuts = _shortcuts,
            Role = _role,
            AriaLabel = _ariaLabel,
            IsDisabled = _isDisabled,
            Validation = _validation,
            ExplicitErrorText = string.IsNullOrWhiteSpace(_errorText) ? null : _errorText,
            IsChecked = isChecked,
            ToggleProgress = isChecked ? 1f : 0f,
            NumericValue = numericValue,
            Min = _min ?? (typeLower == "numberinput" ? float.NegativeInfinity : 0f),
            Max = _max ?? (typeLower == "numberinput" ? float.PositiveInfinity : 100f),
            Step = _step ?? 1f,
            IsIndeterminate = _isIndeterminate,
            Direction = _direction,
            Orientation = _orientation ?? _direction,
            Rows = _rows ?? 4,
            MaxLength = _maxLength,
            WrapText = _wrap ?? true,
            RevealToggle = _revealToggle ?? true,
            Format = _format,
            ShowLabel = _showLabel ?? false,
            ControlSize = _controlSize ?? 24f,
            Variant = _variant,
            Style = evaluatedStyle,
            HoverStyle = evaluatedHover,
            PressedStyle = evaluatedPressed,
            FocusStyle = evaluatedFocus,
            SmStyle = evaluatedSm,
            MdStyle = evaluatedMd,
            LgStyle = evaluatedLg,
            Props = _props ?? EmptyProps
        };

        AttachCompiledDelegates(node);

        for (int i = 0; i < Children.Count; i++)
        {
            node.Children.Add(Children[i].Build(theme, styleSheet, registry, state, nodeId, i));
        }

        return node;
    }

    private void AttachCompiledDelegates(UiNode node)
    {
        if (_compiledOnClick is not null) node.CompiledOnClick = _compiledOnClick;
        if (_compiledOnClickAsync is not null) node.CompiledOnClickAsync = _compiledOnClickAsync;
        if (_compiledOnSubmit is not null) node.CompiledOnSubmit = _compiledOnSubmit;
        if (_compiledOnSubmitAsync is not null) node.CompiledOnSubmitAsync = _compiledOnSubmitAsync;
        if (_compiledOnClose is not null) node.CompiledOnClose = _compiledOnClose;
        if (_compiledOnCloseAsync is not null) node.CompiledOnCloseAsync = _compiledOnCloseAsync;
        if (_compiledOnSort is not null) node.CompiledOnSort = _compiledOnSort;
        if (_compiledOnRowClick is not null) node.CompiledOnRowClick = _compiledOnRowClick;
        if (_compiledOnDrop is not null) node.CompiledOnDrop = _compiledOnDrop;
        if (_compiledShortcuts is not null) node.CompiledShortcuts = _compiledShortcuts;
        if (_compiledBindSetter is not null) node.CompiledBindSetter = _compiledBindSetter;
    }

    private static UiStyle? ResolveLayer(
        UiStyle? classStatic,
        IReadOnlyDictionary<string, string>? classDynamic,
        StyleBuilder? inline,
        UiTheme? theme,
        bool alwaysReturn)
    {
        var hasClass = classStatic is not null || classDynamic is not null;
        var hasInline = inline is not null && (!ReferenceEquals(inline.Static, UiStyle.Empty) || inline.Dynamic is { Count: > 0 });

        if (!hasClass && !hasInline)
            return alwaysReturn ? UiStyle.Empty : null;

        var acc = hasClass ? ApplyDynamic(classStatic ?? UiStyle.Empty, classDynamic, theme) : UiStyle.Empty;
        if (inline is not null)
        {
            if (!ReferenceEquals(inline.Static, UiStyle.Empty))
                acc = acc.Merge(inline.Static);
            if (inline.Dynamic is { Count: > 0 })
                acc = ApplyDynamic(acc, inline.Dynamic, theme);
        }
        return acc;
    }

    private static UiStyle? ResolveSingle(StyleBuilder? sb, UiTheme? theme)
    {
        if (sb is null) return null;
        return ApplyDynamic(sb.Static, sb.Dynamic, theme);
    }

    private static UiStyle ApplyDynamic(UiStyle baseStyle, IReadOnlyDictionary<string, string>? dynamicProps, UiTheme? theme)
    {
        if (dynamicProps is null || dynamicProps.Count == 0)
            return baseStyle;

        var acc = baseStyle;
        foreach (var kv in dynamicProps)
            acc = StylePropertyApplier.Apply(acc, kv.Key, kv.Value, theme);
        return acc;
    }

    private static readonly IReadOnlyDictionary<string, object?> EmptyScope =
        new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, string> EmptyProps =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
