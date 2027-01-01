using System.Text.Json;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Markup;

public static class JsonMarkupParser
{
    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 128
    };

    public static ElementTemplate Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new MarkupParseException("Markup JSON is empty.");

        try
        {
            var lineMap = BuildObjectLineMap(json);
            using var doc = JsonDocument.Parse(json, DocumentOptions);
            return ParseElement(doc.RootElement, "$", lineMap);
        }
        catch (JsonException ex)
        {
            var line = ex.LineNumber.HasValue ? ex.LineNumber.Value + 1 : (long?)null;
            throw new MarkupParseException(
                $"JSON syntax error{(line.HasValue ? $" at line {line}" : "")}: {ex.Message}",
                ex.Path,
                line,
                ex);
        }
    }

    public static ElementTemplate ParseFile(string filePath)
    {
        var text = File.ReadAllText(filePath);
        return Parse(text);
    }

    private static ElementTemplate ParseElement(JsonElement el, string path, Dictionary<string, int> lineMap)
    {
        if (el.ValueKind != JsonValueKind.Object)
            throw new MarkupParseException($"Expected JSON object for UI element at '{path}', found {el.ValueKind}.", path);

        string? type = null;
        string? modelType = null;
        string? id = null;
        string? classAttr = null;
        string? key = null;
        string? ifExpr = null;
        string? forExpr = null;
        string? text = null;
        string? label = null;
        string? placeholder = null;
        string? bind = null;
        string? src = null;
        string? fit = null;
        string? svgPath = null;
        string? viewBox = null;
        float? strokeWidth = null;
        bool? fillSvg = null;
        int? columns = null;
        List<TableColumn>? tableColumns = null;
        List<SelectOption>? options = null;
        string? itemsExpr = null;
        float? itemHeight = null;
        float? headerHeight = null;
        int? overscan = null;
        string? rowKey = null;
        string? sortBy = null;
        string? sortDir = null;
        string? selectedRow = null;
        string? onClick = null;
        string? onSubmit = null;
        string? onClose = null;
        string? onSort = null;
        string? onRowClick = null;
        string? onDrop = null;
        string? draggableExpr = null;
        string? dragData = null;
        string? tooltip = null;
        List<ContextMenuItem>? contextMenu = null;
        Dictionary<string, string>? shortcuts = null;
        string? role = null;
        string? ariaLabel = null;
        string? disabledExpr = null;
        string? errorText = null;
        ValidationRules? validation = null;
        bool valRequired = false;
        int? valMinLen = null;
        int? valMaxLen = null;
        string? valPattern = null;
        string? valMessage = null;
        float? min = null;
        float? max = null;
        float? step = null;
        string? indeterminateExpr = null;
        string? direction = null;
        string? orientation = null;
        int? rows = null;
        bool? wrap = null;
        bool? revealToggle = null;
        string? valueExpr = null;
        string? format = null;
        bool? showLabel = null;
        float? size = null;
        string? variant = null;
        UiStyle style = UiStyle.Empty;
        Dictionary<string, string>? dynamicStyle = null;
        UiStyle? hoverStyle = null;
        Dictionary<string, string>? dynamicHoverStyle = null;
        UiStyle? pressedStyle = null;
        Dictionary<string, string>? dynamicPressedStyle = null;
        UiStyle? focusStyle = null;
        Dictionary<string, string>? dynamicFocusStyle = null;
        UiStyle? smStyle = null;
        Dictionary<string, string>? dynamicSmStyle = null;
        UiStyle? mdStyle = null;
        Dictionary<string, string>? dynamicMdStyle = null;
        UiStyle? lgStyle = null;
        Dictionary<string, string>? dynamicLgStyle = null;
        List<ElementTemplate>? children = null;
        Dictionary<string, string>? extraProps = null;

        foreach (var prop in el.EnumerateObject())
        {
            var propPath = $"{path}.{prop.Name}";
            switch (prop.Name.ToLowerInvariant())
            {
                case "$schema":
                case "$comment":
                    break;
                case "$model":
                    modelType = ExpectString(prop.Value, propPath);
                    break;
                case "type":
                    type = ExpectString(prop.Value, propPath);
                    break;
                case "id":
                    id = ExpectString(prop.Value, propPath);
                    break;
                case "class":
                case "classname":
                    classAttr = ParseClassAttribute(prop.Value, propPath);
                    break;
                case "key":
                    key = ExpectStringOrNumber(prop.Value, propPath);
                    break;
                case "if":
                    ifExpr = ExpectString(prop.Value, propPath);
                    break;
                case "for":
                    forExpr = ExpectString(prop.Value, propPath);
                    break;
                case "text":
                    text = ExpectStringOrNumber(prop.Value, propPath);
                    break;
                case "label":
                    label = ExpectStringOrNumber(prop.Value, propPath);
                    break;
                case "placeholder":
                    placeholder = ExpectString(prop.Value, propPath);
                    break;
                case "bind":
                    bind = ExpectString(prop.Value, propPath);
                    break;
                case "src":
                    src = ExpectString(prop.Value, propPath);
                    break;
                case "fit":
                    fit = ExpectString(prop.Value, propPath);
                    break;
                case "path":
                case "d":
                case "svgpath":
                    svgPath = ExpectString(prop.Value, propPath);
                    break;
                case "viewbox":
                    viewBox = ExpectString(prop.Value, propPath);
                    break;
                case "strokewidth":
                    strokeWidth = ParseFloat(prop.Value, propPath);
                    break;
                case "fill":
                    fillSvg = prop.Value.ValueKind == JsonValueKind.True;
                    break;
                case "columns":
                    if (prop.Value.ValueKind == JsonValueKind.Array)
                        tableColumns = ParseTableColumns(prop.Value, propPath);
                    else
                        columns = Math.Max(1, (int)MathF.Round(ParseFloat(prop.Value, propPath)));
                    break;
                case "tablecolumns":
                    tableColumns = ParseTableColumns(prop.Value, propPath);
                    break;
                case "items":
                    itemsExpr = ExpectString(prop.Value, propPath);
                    break;
                case "itemheight":
                case "rowheight":
                    itemHeight = MathF.Max(16f, ParseFloat(prop.Value, propPath));
                    break;
                case "headerheight":
                    headerHeight = MathF.Max(20f, ParseFloat(prop.Value, propPath));
                    break;
                case "overscan":
                    overscan = Math.Max(0, (int)MathF.Round(ParseFloat(prop.Value, propPath)));
                    break;
                case "rowkey":
                    rowKey = ExpectString(prop.Value, propPath);
                    break;
                case "sortby":
                    sortBy = ExpectString(prop.Value, propPath);
                    break;
                case "sortdir":
                    sortDir = ExpectString(prop.Value, propPath);
                    break;
                case "selectedrow":
                    selectedRow = ExpectStringOrNumber(prop.Value, propPath);
                    break;
                case "onsort":
                    onSort = ExpectString(prop.Value, propPath);
                    break;
                case "onrowclick":
                    onRowClick = ExpectString(prop.Value, propPath);
                    break;
                case "ondrop":
                    onDrop = ExpectString(prop.Value, propPath);
                    break;
                case "draggable":
                    draggableExpr = prop.Value.ValueKind switch
                    {
                        JsonValueKind.True => "true",
                        JsonValueKind.False => "false",
                        JsonValueKind.String => prop.Value.GetString(),
                        _ => throw new MarkupParseException($"Expected boolean or expression string for '{propPath}'.", propPath)
                    };
                    break;
                case "dragdata":
                    dragData = ExpectStringOrNumber(prop.Value, propPath);
                    break;
                case "tooltip":
                    tooltip = ExpectString(prop.Value, propPath);
                    break;
                case "contextmenu":
                    contextMenu = ParseContextMenu(prop.Value, propPath);
                    break;
                case "shortcuts":
                    shortcuts = ParseShortcuts(prop.Value, propPath);
                    break;
                case "role":
                    role = ExpectString(prop.Value, propPath);
                    break;
                case "arialabel":
                case "aria-label":
                    ariaLabel = ExpectString(prop.Value, propPath);
                    break;
                case "options":
                case "tabs":
                    options = ParseSelectOptions(prop.Value, propPath);
                    break;
                case "min":
                    min = ParseFloat(prop.Value, propPath);
                    break;
                case "max":
                    max = ParseFloat(prop.Value, propPath);
                    break;
                case "step":
                    step = ParseFloat(prop.Value, propPath);
                    break;
                case "indeterminate":
                    indeterminateExpr = prop.Value.ValueKind switch
                    {
                        JsonValueKind.True => "true",
                        JsonValueKind.False => "false",
                        JsonValueKind.String => prop.Value.GetString(),
                        _ => throw new MarkupParseException($"Expected boolean or expression string for '{propPath}'.", propPath)
                    };
                    break;
                case "direction":
                    direction = ExpectString(prop.Value, propPath);
                    break;
                case "orientation":
                    orientation = ExpectString(prop.Value, propPath);
                    break;
                case "rows":
                    rows = Math.Max(1, (int)MathF.Round(ParseFloat(prop.Value, propPath)));
                    break;
                case "wrap":
                    wrap = prop.Value.ValueKind == JsonValueKind.True;
                    break;
                case "revealtoggle":
                    revealToggle = prop.Value.ValueKind == JsonValueKind.True;
                    break;
                case "value":
                    valueExpr = ExpectStringOrNumber(prop.Value, propPath);
                    break;
                case "format":
                    format = ExpectString(prop.Value, propPath);
                    break;
                case "showlabel":
                    showLabel = prop.Value.ValueKind == JsonValueKind.True;
                    break;
                case "size":
                    size = MathF.Max(8f, ParseFloat(prop.Value, propPath));
                    break;
                case "variant":
                    variant = ExpectString(prop.Value, propPath);
                    break;
                case "onclick":
                    onClick = ExpectString(prop.Value, propPath);
                    break;
                case "onsubmit":
                    onSubmit = ExpectString(prop.Value, propPath);
                    break;
                case "onclose":
                    onClose = ExpectString(prop.Value, propPath);
                    break;
                case "disabled":
                    disabledExpr = prop.Value.ValueKind switch
                    {
                        JsonValueKind.True => "true",
                        JsonValueKind.False => "false",
                        JsonValueKind.String => prop.Value.GetString(),
                        _ => throw new MarkupParseException($"Expected boolean or expression string for '{propPath}'.", propPath)
                    };
                    break;
                case "errortext":
                    errorText = ExpectString(prop.Value, propPath);
                    break;
                case "validation":
                case "rules":
                    validation = ParseValidationRules(prop.Value, propPath);
                    break;
                case "required":
                    valRequired = prop.Value.ValueKind == JsonValueKind.True;
                    break;
                case "minlength":
                    valMinLen = Math.Max(0, (int)MathF.Round(ParseFloat(prop.Value, propPath)));
                    break;
                case "maxlength":
                    valMaxLen = Math.Max(1, (int)MathF.Round(ParseFloat(prop.Value, propPath)));
                    break;
                case "pattern":
                    valPattern = ExpectString(prop.Value, propPath);
                    break;
                case "validationmessage":
                    valMessage = ExpectString(prop.Value, propPath);
                    break;
                case "style":
                    (style, dynamicStyle) = ParseStyleWithDynamic(prop.Value, propPath);
                    break;
                case "hoverstyle":
                    (hoverStyle, dynamicHoverStyle) = ParseStyleWithDynamic(prop.Value, propPath);
                    break;
                case "pressedstyle":
                    (pressedStyle, dynamicPressedStyle) = ParseStyleWithDynamic(prop.Value, propPath);
                    break;
                case "focusstyle":
                    (focusStyle, dynamicFocusStyle) = ParseStyleWithDynamic(prop.Value, propPath);
                    break;
                case "smstyle":
                    (smStyle, dynamicSmStyle) = ParseStyleWithDynamic(prop.Value, propPath);
                    break;
                case "mdstyle":
                    (mdStyle, dynamicMdStyle) = ParseStyleWithDynamic(prop.Value, propPath);
                    break;
                case "lgstyle":
                    (lgStyle, dynamicLgStyle) = ParseStyleWithDynamic(prop.Value, propPath);
                    break;
                case "children":
                    if (prop.Value.ValueKind != JsonValueKind.Array)
                        throw new MarkupParseException($"Expected array for '{propPath}'.", propPath);
                    children = new List<ElementTemplate>();
                    var idx = 0;
                    foreach (var child in prop.Value.EnumerateArray())
                    {
                        children.Add(ParseElement(child, $"{propPath}[{idx}]", lineMap));
                        idx++;
                    }
                    break;
                default:
                    extraProps ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    extraProps[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                        ? prop.Value.GetString() ?? string.Empty
                        : prop.Value.GetRawText();
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(type))
            throw new MarkupParseException($"Missing required 'type' property at '{path}'.", path);

        if (valRequired || valMinLen.HasValue || valMaxLen.HasValue || !string.IsNullOrEmpty(valPattern) || !string.IsNullOrEmpty(valMessage))
        {
            validation = new ValidationRules(
                Required: valRequired || (validation?.Required ?? false),
                MinLength: valMinLen ?? validation?.MinLength,
                MaxLength: valMaxLen ?? validation?.MaxLength,
                Pattern: valPattern ?? validation?.Pattern,
                Message: valMessage ?? validation?.Message);
        }

        return new ElementTemplate
        {
            Type = type,
            ModelType = modelType,
            Id = id,
            Class = classAttr,
            Key = key,
            If = ifExpr,
            For = forExpr,
            Text = text,
            Label = label,
            Placeholder = placeholder,
            Bind = bind,
            Src = src,
            Fit = fit,
            SvgPath = svgPath,
            ViewBox = viewBox,
            StrokeWidth = strokeWidth,
            FillSvg = fillSvg,
            Columns = columns,
            TableColumns = tableColumns ?? [],
            Options = options ?? [],
            Items = itemsExpr,
            ItemHeight = itemHeight,
            HeaderHeight = headerHeight,
            Overscan = overscan,
            RowKey = rowKey,
            SortBy = sortBy,
            SortDir = sortDir,
            SelectedRow = selectedRow,
            OnClick = onClick,
            OnSubmit = onSubmit,
            OnClose = onClose,
            OnSort = onSort,
            OnRowClick = onRowClick,
            OnDrop = onDrop,
            Draggable = draggableExpr,
            DragData = dragData,
            Tooltip = tooltip,
            ContextMenu = contextMenu ?? [],
            Shortcuts = shortcuts,
            Role = role,
            AriaLabel = ariaLabel,
            Disabled = disabledExpr,
            ErrorText = errorText,
            Validation = validation is { HasAnyRule: true } ? validation : null,
            Min = min,
            Max = max,
            Step = step,
            Indeterminate = indeterminateExpr,
            Direction = direction,
            Orientation = orientation,
            Rows = rows,
            MaxLength = valMaxLen,
            Wrap = wrap,
            RevealToggle = revealToggle,
            ValueExpr = valueExpr,
            Format = format,
            ShowLabel = showLabel,
            Size = size,
            Variant = variant,
            Style = style,
            DynamicStyle = dynamicStyle,
            HoverStyle = hoverStyle,
            DynamicHoverStyle = dynamicHoverStyle,
            PressedStyle = pressedStyle,
            DynamicPressedStyle = dynamicPressedStyle,
            FocusStyle = focusStyle,
            DynamicFocusStyle = dynamicFocusStyle,
            SmStyle = smStyle,
            DynamicSmStyle = dynamicSmStyle,
            MdStyle = mdStyle,
            DynamicMdStyle = dynamicMdStyle,
            LgStyle = lgStyle,
            DynamicLgStyle = dynamicLgStyle,
            Props = extraProps ?? (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(),
            Children = children ?? [],
            SourceLine = lineMap.TryGetValue(path, out var srcLine) ? srcLine : null
        };
    }

    /// <summary>
    /// Computes 1-based line numbers for every JSON object path (e.g. "$", "$.children[0]")
    /// so IDE visualizers can jump directly from a rendered widget to its JSON source line.
    /// </summary>
    private static Dictionary<string, int> BuildObjectLineMap(string json)
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);

        // Precompute newline byte offsets for O(log N) byte-offset -> 1-based line lookup
        var lineStarts = new List<int> { 0 };
        for (int i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] == (byte)'\n')
                lineStarts.Add(i + 1);
        }

        int GetLine(long byteOffset)
        {
            var idx = lineStarts.BinarySearch((int)byteOffset);
            return idx >= 0 ? idx + 1 : ~idx;
        }

        var readerOptions = new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            MaxDepth = 128
        };

        var reader = new Utf8JsonReader(bytes, readerOptions);
        var stack = new Stack<(bool IsArray, string Path, int Index)>();
        string? pendingProp = null;

        while (reader.Read())
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.PropertyName:
                    pendingProp = reader.GetString();
                    break;

                case JsonTokenType.StartObject:
                {
                    var path = NextPath(stack, pendingProp);
                    pendingProp = null;
                    map[path] = GetLine(reader.TokenStartIndex);
                    stack.Push((false, path, 0));
                    break;
                }

                case JsonTokenType.StartArray:
                {
                    var path = NextPath(stack, pendingProp);
                    pendingProp = null;
                    stack.Push((true, path, 0));
                    break;
                }

                case JsonTokenType.EndObject:
                case JsonTokenType.EndArray:
                    if (stack.Count > 0) stack.Pop();
                    pendingProp = null;
                    break;

                default:
                    if (stack.Count > 0 && stack.Peek().IsArray)
                    {
                        var top = stack.Pop();
                        stack.Push((true, top.Path, top.Index + 1));
                    }
                    pendingProp = null;
                    break;
            }
        }

        return map;

        static string NextPath(Stack<(bool IsArray, string Path, int Index)> st, string? prop)
        {
            if (st.Count == 0)
                return "$";
            var top = st.Peek();
            if (top.IsArray)
            {
                st.Pop();
                var p = $"{top.Path}[{top.Index}]";
                st.Push((true, top.Path, top.Index + 1));
                return p;
            }
            return prop is not null ? $"{top.Path}.{prop}" : top.Path;
        }
    }

    private static List<SelectOption> ParseSelectOptions(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Array)
            throw new MarkupParseException($"Expected array for 'options' at '{path}'.", path);

        var list = new List<SelectOption>();
        foreach (var item in el.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var v = item.GetString() ?? string.Empty;
                list.Add(new SelectOption(v, v));
            }
            else if (item.ValueKind == JsonValueKind.Object)
            {
                string val = string.Empty;
                string? lbl = null;
                foreach (var p in item.EnumerateObject())
                {
                    if (p.Name.Equals("value", StringComparison.OrdinalIgnoreCase))
                        val = ExpectStringOrNumber(p.Value, path);
                    else if (p.Name.Equals("label", StringComparison.OrdinalIgnoreCase))
                        lbl = ExpectStringOrNumber(p.Value, path);
                }
                list.Add(new SelectOption(val, lbl ?? val));
            }
        }
        return list;
    }

    private static string ParseClassAttribute(JsonElement el, string path)
    {
        if (el.ValueKind == JsonValueKind.String)
            return el.GetString() ?? string.Empty;

        if (el.ValueKind == JsonValueKind.Array)
        {
            var names = new List<string>();
            foreach (var item in el.EnumerateArray())
                names.Add(ExpectString(item, path));
            return string.Join(' ', names);
        }

        throw new MarkupParseException($"Expected string or string[] for 'class' at '{path}'.", path);
    }

    private static UiStyle ParseStyle(JsonElement el, string path) => ParseStyleWithDynamic(el, path).StaticStyle;

    internal static (UiStyle StaticStyle, Dictionary<string, string>? Dynamic) ParseStyleWithDynamic(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Object)
            throw new MarkupParseException($"Expected object for style at '{path}'.", path);

        Length? width = null, height = null;
        float? minWidth = null, minHeight = null, maxWidth = null, maxHeight = null, flex = null;
        Thickness? padding = null, margin = null;
        float? gap = null;
        AlignItems? align = null;
        JustifyContent? justify = null;
        UiColor? background = null, color = null, borderColor = null;
        float? borderWidth = null, borderRadius = null;
        float? fontSize = null, opacity = null;
        float? scale = null, rotate = null, translateX = null, translateY = null;
        FontWeight? fontWeight = null;
        TextAlign? textAlign = null;
        string? fontFamily = null;
        BoxShadow? shadow = null;
        Dictionary<string, float>? transitions = null;
        KeyframeAnimation? animation = null;
        Dictionary<string, string>? dynamic = null;

        foreach (var prop in el.EnumerateObject())
        {
            var p = $"{path}.{prop.Name}";
            var lower = prop.Name.ToLowerInvariant();

            if (!IsKnownStyleProperty(lower))
                throw new MarkupParseException($"Unknown style property '{prop.Name}' at '{p}'.", p);

            // Allow Vue/Angular-style {{expr}} or @themeToken inside any style property string!
            if (prop.Value.ValueKind == JsonValueKind.String)
            {
                var strVal = prop.Value.GetString() ?? string.Empty;
                if (strVal.Contains("{{", StringComparison.Ordinal) ||
                    strVal.TrimStart().StartsWith('@') ||
                    ((lower is "shadow" or "boxshadow") && strVal.Contains('@')))
                {
                    dynamic ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    dynamic[lower] = strVal;
                    continue;
                }
            }

            switch (lower)
            {
                case "width": width = ParseLength(prop.Value, p); break;
                case "height": height = ParseLength(prop.Value, p); break;
                case "minwidth": minWidth = ParseFloat(prop.Value, p); break;
                case "minheight": minHeight = ParseFloat(prop.Value, p); break;
                case "maxwidth": maxWidth = ParseFloat(prop.Value, p); break;
                case "maxheight": maxHeight = ParseFloat(prop.Value, p); break;
                case "flex": flex = ParseFloat(prop.Value, p); break;
                case "padding": padding = ParseThickness(prop.Value, p); break;
                case "margin": margin = ParseThickness(prop.Value, p); break;
                case "gap": gap = ParseFloat(prop.Value, p); break;
                case "align": align = ParseAlign(prop.Value, p); break;
                case "justify": justify = ParseJustify(prop.Value, p); break;
                case "background":
                case "backgroundcolor": background = ParseColor(prop.Value, p); break;
                case "color": color = ParseColor(prop.Value, p); break;
                case "bordercolor": borderColor = ParseColor(prop.Value, p); break;
                case "borderwidth": borderWidth = ParseFloat(prop.Value, p); break;
                case "borderradius": borderRadius = ParseFloat(prop.Value, p); break;
                case "fontsize": fontSize = ParseFloat(prop.Value, p); break;
                case "fontweight": fontWeight = ParseFontWeight(prop.Value, p); break;
                case "textalign": textAlign = ParseTextAlign(prop.Value, p); break;
                case "fontfamily": fontFamily = ExpectString(prop.Value, p); break;
                case "opacity": opacity = ParseFloat(prop.Value, p); break;
                case "scale": scale = ParseFloat(prop.Value, p); break;
                case "rotate": rotate = ParseFloat(prop.Value, p); break;
                case "translatex": translateX = ParseFloat(prop.Value, p); break;
                case "translatey": translateY = ParseFloat(prop.Value, p); break;
                case "animation": animation = ParseKeyframeAnimation(prop.Value, p); break;
                case "shadow":
                case "boxshadow": shadow = ParseShadow(prop.Value, p, ref dynamic); break;
                case "transition": transitions = ParseTransitions(prop.Value, p); break;
            }
        }

        var staticStyle = new UiStyle
        {
            Width = width,
            Height = height,
            MinWidth = minWidth,
            MinHeight = minHeight,
            MaxWidth = maxWidth,
            MaxHeight = maxHeight,
            Flex = flex,
            Padding = padding,
            Margin = margin,
            Gap = gap,
            Align = align,
            Justify = justify,
            Background = background,
            Color = color,
            BorderColor = borderColor,
            BorderWidth = borderWidth,
            BorderRadius = borderRadius,
            FontSize = fontSize,
            FontWeight = fontWeight,
            TextAlign = textAlign,
            FontFamily = fontFamily,
            Opacity = opacity,
            Scale = scale,
            Rotate = rotate,
            TranslateX = translateX,
            TranslateY = translateY,
            Shadow = shadow,
            Transitions = transitions,
            Animation = animation
        };

        return (staticStyle, dynamic);
    }

    private static BoxShadow? ParseShadow(JsonElement el, string path, ref Dictionary<string, string>? dynamic)
    {
        if (el.ValueKind == JsonValueKind.String)
        {
            var raw = el.GetString() ?? string.Empty;
            if (BoxShadow.TryParse(raw, null, out var parsed))
                return parsed;
            throw new MarkupParseException($"Invalid shadow '{raw}' at '{path}'. Expected 'x y blur #color'.", path);
        }

        if (el.ValueKind == JsonValueKind.Object)
        {
            float x = 0, y = 4, blur = 12;
            string colorStr = "#00000055";
            foreach (var p in el.EnumerateObject())
            {
                switch (p.Name.ToLowerInvariant())
                {
                    case "x": case "offsetx": x = ParseFloat(p.Value, path); break;
                    case "y": case "offsety": y = ParseFloat(p.Value, path); break;
                    case "blur": blur = ParseFloat(p.Value, path); break;
                    case "color": colorStr = ExpectString(p.Value, path); break;
                }
            }
            if (colorStr.StartsWith('@') || colorStr.Contains("{{", StringComparison.Ordinal))
            {
                dynamic ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                dynamic["shadow"] = $"{x.ToString(System.Globalization.CultureInfo.InvariantCulture)} {y.ToString(System.Globalization.CultureInfo.InvariantCulture)} {blur.ToString(System.Globalization.CultureInfo.InvariantCulture)} {colorStr}";
                return null;
            }
            if (UiColor.TryParse(colorStr, out var c))
                return new BoxShadow(x, y, blur, c);
            throw new MarkupParseException($"Invalid shadow color '{colorStr}' at '{path}'.", path);
        }

        throw new MarkupParseException($"Expected object or string for shadow at '{path}'.", path);
    }

    private static Dictionary<string, float> ParseTransitions(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Object)
            throw new MarkupParseException($"Expected object for transition at '{path}'.", path);

        var dict = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in el.EnumerateObject())
        {
            dict[prop.Name.ToLowerInvariant()] = ParseFloat(prop.Value, $"{path}.{prop.Name}");
        }
        return dict;
    }

    private static KeyframeAnimation? ParseKeyframeAnimation(JsonElement el, string path)
    {
        if (el.ValueKind == JsonValueKind.String)
            return KeyframeAnimation.TryParse(el.GetString(), out var parsed) ? parsed : null;

        if (el.ValueKind == JsonValueKind.Object)
        {
            string name = string.Empty;
            float duration = 600f;
            bool? loop = null;
            string easing = "easeOut";
            foreach (var p in el.EnumerateObject())
            {
                switch (p.Name.ToLowerInvariant())
                {
                    case "name": name = ExpectString(p.Value, path); break;
                    case "duration": duration = MathF.Max(16f, ParseFloat(p.Value, path)); break;
                    case "loop": loop = p.Value.ValueKind == JsonValueKind.True; break;
                    case "easing": easing = ExpectString(p.Value, path); break;
                }
            }
            if (string.IsNullOrWhiteSpace(name))
                return null;
            var isLoop = loop ?? name.ToLowerInvariant() is "spin" or "pulse" or "bounce";
            return new KeyframeAnimation(name, duration, isLoop, easing);
        }

        throw new MarkupParseException($"Expected string or object for animation at '{path}'.", path);
    }

    private static bool IsKnownStyleProperty(string lower) => lower is
        "width" or "height" or "minwidth" or "minheight" or "maxwidth" or "maxheight" or "flex" or
        "padding" or "margin" or "gap" or "align" or "justify" or
        "background" or "backgroundcolor" or "color" or "bordercolor" or "borderwidth" or "borderradius" or
        "fontsize" or "fontweight" or "textalign" or "fontfamily" or "opacity" or
        "scale" or "rotate" or "translatex" or "translatey" or "animation" or
        "shadow" or "boxshadow" or "transition";

    private static string ExpectString(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.String)
            throw new MarkupParseException($"Expected string at '{path}', found {el.ValueKind}.", path);
        return el.GetString() ?? string.Empty;
    }

    private static string ExpectStringOrNumber(JsonElement el, string path) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString() ?? string.Empty,
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => el.GetRawText(),
        _ => throw new MarkupParseException($"Expected string or primitive at '{path}', found {el.ValueKind}.", path)
    };

    private static float ParseFloat(JsonElement el, string path)
    {
        if (el.ValueKind == JsonValueKind.Number && el.TryGetSingle(out var f))
            return f;
        throw new MarkupParseException($"Expected number at '{path}', found {el.ValueKind}.", path);
    }

    private static Length ParseLength(JsonElement el, string path)
    {
        if (el.ValueKind == JsonValueKind.Number && el.TryGetSingle(out var f))
            return Length.Px(f);
        if (el.ValueKind == JsonValueKind.String && Length.TryParse(el.GetString(), out var len))
            return len;
        throw new MarkupParseException($"Invalid length value at '{path}'. Use a number, '100%', '120px', or 'auto'.", path);
    }

    private static Thickness ParseThickness(JsonElement el, string path)
    {
        if (el.ValueKind == JsonValueKind.Number && el.TryGetSingle(out var u))
            return new Thickness(u);

        if (el.ValueKind == JsonValueKind.Array)
        {
            var vals = new List<float>();
            foreach (var item in el.EnumerateArray())
                vals.Add(ParseFloat(item, path));

            return vals.Count switch
            {
                1 => new Thickness(vals[0]),
                2 => new Thickness(vals[0], vals[1]), // [vertical, horizontal]
                4 => new Thickness(vals[0], vals[1], vals[2], vals[3]), // [left, top, right, bottom]
                _ => throw new MarkupParseException($"Thickness array at '{path}' must have 1, 2 ([v, h]), or 4 ([l, t, r, b]) values.", path)
            };
        }

        throw new MarkupParseException($"Invalid thickness at '{path}'. Expected number or array.", path);
    }

    private static UiColor ParseColor(JsonElement el, string path)
    {
        var raw = ExpectString(el, path);
        if (UiColor.TryParse(raw, out var color))
            return color;
        throw new MarkupParseException($"Invalid color '{raw}' at '{path}'.", path);
    }

    private static AlignItems ParseAlign(JsonElement el, string path)
    {
        var s = ExpectString(el, path).ToLowerInvariant();
        return s switch
        {
            "start" or "flex-start" => AlignItems.Start,
            "center" => AlignItems.Center,
            "end" or "flex-end" => AlignItems.End,
            "stretch" => AlignItems.Stretch,
            _ => throw new MarkupParseException($"Invalid align value '{s}' at '{path}'.", path)
        };
    }

    private static JustifyContent ParseJustify(JsonElement el, string path)
    {
        var s = ExpectString(el, path).ToLowerInvariant();
        return s switch
        {
            "start" or "flex-start" => JustifyContent.Start,
            "center" => JustifyContent.Center,
            "end" or "flex-end" => JustifyContent.End,
            "space-between" or "spacebetween" => JustifyContent.SpaceBetween,
            "space-around" or "spacearound" => JustifyContent.SpaceAround,
            "space-evenly" or "spaceevenly" => JustifyContent.SpaceEvenly,
            _ => throw new MarkupParseException($"Invalid justify value '{s}' at '{path}'.", path)
        };
    }

    private static FontWeight ParseFontWeight(JsonElement el, string path)
    {
        var s = ExpectString(el, path).ToLowerInvariant();
        return s switch
        {
            "normal" or "regular" or "400" => FontWeight.Normal,
            "medium" or "500" => FontWeight.Medium,
            "semibold" or "600" => FontWeight.SemiBold,
            "bold" or "700" => FontWeight.Bold,
            _ => throw new MarkupParseException($"Invalid fontWeight '{s}' at '{path}'.", path)
        };
    }

    private static List<ContextMenuItem> ParseContextMenu(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Array)
            throw new MarkupParseException($"Expected array for '{path}'.", path);

        var items = new List<ContextMenuItem>();
        int idx = 0;
        foreach (var item in el.EnumerateArray())
        {
            var p = $"{path}[{idx++}]";
            if (item.ValueKind != JsonValueKind.Object)
                throw new MarkupParseException($"Expected object for context menu item at '{p}'.", p);

            string label = string.Empty;
            string? onClick = null;
            bool danger = false;
            bool separator = false;

            foreach (var prop in item.EnumerateObject())
            {
                var pp = $"{p}.{prop.Name}";
                switch (prop.Name.ToLowerInvariant())
                {
                    case "label":
                    case "text": label = ExpectString(prop.Value, pp); break;
                    case "onclick": onClick = ExpectString(prop.Value, pp); break;
                    case "danger": danger = prop.Value.ValueKind == JsonValueKind.True; break;
                    case "separator": separator = prop.Value.ValueKind == JsonValueKind.True; break;
                }
            }

            items.Add(new ContextMenuItem(label, onClick, danger, separator));
        }

        return items;
    }

    private static Dictionary<string, string> ParseShortcuts(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Object)
            throw new MarkupParseException($"Expected object mapping shortcut chords to actions at '{path}'.", path);

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in el.EnumerateObject())
        {
            var normalized = ShortcutNormalizer.Normalize(prop.Name);
            if (!string.IsNullOrEmpty(normalized))
                map[normalized] = ExpectString(prop.Value, $"{path}.{prop.Name}");
        }
        return map;
    }

    private static List<TableColumn> ParseTableColumns(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Array)
            throw new MarkupParseException($"Expected array of column definitions for '{path}'.", path);

        var cols = new List<TableColumn>();
        int idx = 0;
        foreach (var item in el.EnumerateArray())
        {
            var p = $"{path}[{idx++}]";
            if (item.ValueKind == JsonValueKind.String)
            {
                var k = item.GetString() ?? string.Empty;
                cols.Add(new TableColumn(k, k));
                continue;
            }
            if (item.ValueKind != JsonValueKind.Object)
                throw new MarkupParseException($"Expected object or string for table column at '{p}'.", p);

            string key = string.Empty;
            string? header = null;
            float? width = null;
            float flex = 0f;
            bool sortable = true;
            var align = TextAlign.Left;

            foreach (var prop in item.EnumerateObject())
            {
                var pp = $"{p}.{prop.Name}";
                switch (prop.Name.ToLowerInvariant())
                {
                    case "key": key = ExpectString(prop.Value, pp); break;
                    case "header":
                    case "label":
                    case "title": header = ExpectString(prop.Value, pp); break;
                    case "width": width = ParseFloat(prop.Value, pp); break;
                    case "flex": flex = ParseFloat(prop.Value, pp); break;
                    case "sortable": sortable = prop.Value.ValueKind == JsonValueKind.True; break;
                    case "align": align = ParseTextAlign(prop.Value, pp); break;
                }
            }

            if (string.IsNullOrWhiteSpace(key))
                throw new MarkupParseException($"Table column at '{p}' is missing required 'key'.", p);

            cols.Add(new TableColumn(key, header ?? key, width, flex, sortable, align));
        }

        return cols;
    }

    private static ValidationRules ParseValidationRules(JsonElement el, string path)
    {
        if (el.ValueKind != JsonValueKind.Object)
            throw new MarkupParseException($"Expected object for '{path}'.", path);

        bool required = false;
        int? minLength = null;
        int? maxLength = null;
        string? pattern = null;
        string? message = null;

        foreach (var prop in el.EnumerateObject())
        {
            var p = $"{path}.{prop.Name}";
            switch (prop.Name.ToLowerInvariant())
            {
                case "required":
                    required = prop.Value.ValueKind == JsonValueKind.True;
                    break;
                case "minlength":
                    minLength = Math.Max(0, (int)MathF.Round(ParseFloat(prop.Value, p)));
                    break;
                case "maxlength":
                    maxLength = Math.Max(1, (int)MathF.Round(ParseFloat(prop.Value, p)));
                    break;
                case "pattern":
                    pattern = ExpectString(prop.Value, p);
                    break;
                case "message":
                    message = ExpectString(prop.Value, p);
                    break;
            }
        }

        return new ValidationRules(required, minLength, maxLength, pattern, message);
    }

    private static TextAlign ParseTextAlign(JsonElement el, string path)
    {
        var s = ExpectString(el, path).ToLowerInvariant();
        return s switch
        {
            "left" => TextAlign.Left,
            "center" => TextAlign.Center,
            "right" => TextAlign.Right,
            _ => throw new MarkupParseException($"Invalid textAlign '{s}' at '{path}'.", path)
        };
    }
}
