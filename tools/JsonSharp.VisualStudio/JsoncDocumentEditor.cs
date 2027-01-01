using System.Globalization;
using System.Text;
using System.Text.Json;

namespace JsonSharp.VisualStudio;

internal sealed record JsoncTextEdit(int Start, int End, string Replacement)
{
    public int Length => End - Start;
}

internal sealed record JsoncNodeRawProps(
    string Id,
    string Text,
    string Label,
    string Placeholder,
    string ClassName,
    string Bind,
    string OnClick,
    string Tooltip,
    string Background,
    string Color,
    string FontSize,
    string FontWeight,
    string BorderRadius,
    string Padding,
    string Gap,
    string Width,
    string Height,
    string Align,
    string Justify);

/// <summary>
/// Comment-preserving surgical JSONC editor for two-way visual editing in Visual Studio.
/// Supports editing root/style properties, inserting child widgets, reordering siblings, and deleting nodes.
/// </summary>
internal static class JsoncDocumentEditor
{
    private readonly record struct PropSpan(string Key, int KeyStart, int ValStart, int ValEnd);
    private readonly record struct ItemSpan(int Start, int End);

    private static readonly HashSet<string> ContainerTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Column", "Row", "Grid", "Wrap", "Box", "ScrollView", "Modal", "VirtualList"
    };

    public static bool IsContainerType(string? type)
        => !string.IsNullOrWhiteSpace(type) && ContainerTypes.Contains(type);

    public static JsoncNodeRawProps ReadNodeProps(string docText, int sourceLine, VsPreviewNodeDto fallback)
    {
        var raw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var style = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var loc = FindObjectAtLine(docText, sourceLine);
        if (loc is { } obj)
        {
            var props = ParseDirectProperties(docText, obj.Start, obj.End);
            foreach (var p in props)
            {
                if (p.Key.Equals("style", StringComparison.OrdinalIgnoreCase) && docText[p.ValStart] == '{')
                {
                    foreach (var sp in ParseDirectProperties(docText, p.ValStart, p.ValEnd - 1))
                        style[sp.Key] = UnquoteDisplay(docText[sp.ValStart..sp.ValEnd]);
                }
                else
                {
                    raw[p.Key] = UnquoteDisplay(docText[p.ValStart..p.ValEnd]);
                }
            }
        }

        static string Pick(Dictionary<string, string> dict, string key, string? fallbackVal = null)
            => dict.TryGetValue(key, out var v) ? v : (fallbackVal ?? string.Empty);

        return new JsoncNodeRawProps(
            Id: Pick(raw, "id"),
            Text: Pick(raw, "text", fallback.Text),
            Label: Pick(raw, "label", fallback.Label),
            Placeholder: Pick(raw, "placeholder", fallback.Placeholder),
            ClassName: Pick(raw, "class"),
            Bind: Pick(raw, "bind", fallback.Bind),
            OnClick: Pick(raw, "onClick", fallback.OnClick),
            Tooltip: Pick(raw, "tooltip", fallback.Tooltip),
            Background: Pick(style, "background", fallback.Background),
            Color: Pick(style, "color", fallback.Color),
            FontSize: Pick(style, "fontSize", fallback.FontSize?.ToString(CultureInfo.InvariantCulture)),
            FontWeight: Pick(style, "fontWeight"),
            BorderRadius: Pick(style, "borderRadius", fallback.BorderRadius?.ToString(CultureInfo.InvariantCulture)),
            Padding: Pick(style, "padding"),
            Gap: Pick(style, "gap", fallback.Gap?.ToString(CultureInfo.InvariantCulture)),
            Width: Pick(style, "width"),
            Height: Pick(style, "height"),
            Align: Pick(style, "align"),
            Justify: Pick(style, "justify"));
    }

    public static JsoncTextEdit? ComputePropertyEdit(
        string docText,
        int sourceLine,
        bool isStyleProperty,
        string key,
        string value,
        bool numericIfPossible = false)
    {
        var loc = FindObjectAtLine(docText, sourceLine);
        if (loc is null)
            return null;

        var (objStart, objEnd) = loc.Value;
        var formattedVal = FormatJsonValue(value, numericIfPossible);
        var rootProps = ParseDirectProperties(docText, objStart, objEnd);

        if (isStyleProperty)
        {
            var styleProp = rootProps.FirstOrDefault(p => p.Key.Equals("style", StringComparison.OrdinalIgnoreCase));
            if (styleProp.Key is not null && docText[styleProp.ValStart] == '{')
            {
                return EditInsideObject(docText, styleProp.ValStart, styleProp.ValEnd - 1, key, formattedVal);
            }

            return InsertPropertyIntoObject(docText, objStart, objEnd, rootProps, "style", $"{{ \"{key}\": {formattedVal} }}");
        }

        return EditInsideObject(docText, objStart, objEnd, key, formattedVal);
    }

    public static JsoncTextEdit? ComputeRemovePropertyEdit(
        string docText,
        int sourceLine,
        bool isStyleProperty,
        string key)
    {
        var loc = FindObjectAtLine(docText, sourceLine);
        if (loc is null)
            return null;

        var (objStart, objEnd) = loc.Value;
        var rootProps = ParseDirectProperties(docText, objStart, objEnd);

        if (isStyleProperty)
        {
            var styleProp = rootProps.FirstOrDefault(p => p.Key.Equals("style", StringComparison.OrdinalIgnoreCase));
            if (styleProp.Key is null || docText[styleProp.ValStart] != '{')
                return null;

            return RemoveFromObject(docText, styleProp.ValStart, styleProp.ValEnd - 1, key);
        }

        return RemoveFromObject(docText, objStart, objEnd, key);
    }

    private static JsoncTextEdit? RemoveFromObject(string docText, int objStart, int objEnd, string key)
    {
        var props = ParseDirectProperties(docText, objStart, objEnd);
        var idx = props.FindIndex(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
            return null;

        var isSingleLine = !docText.AsSpan(objStart, objEnd - objStart + 1).Contains('\n');

        if (props.Count == 1)
            return new JsoncTextEdit(objStart + 1, objEnd, isSingleLine ? " " : string.Empty);

        if (idx < props.Count - 1)
        {
            var afterVal = SkipWsAndComments(docText, props[idx].ValEnd, objEnd);
            var endCut = afterVal < objEnd && docText[afterVal] == ',' ? afterVal + 1 : props[idx].ValEnd;
            if (!isSingleLine)
            {
                var curLineStart = docText.LastIndexOf('\n', props[idx].KeyStart) + 1;
                var nextLineStart = docText.LastIndexOf('\n', props[idx + 1].KeyStart) + 1;
                return new JsoncTextEdit(curLineStart, nextLineStart, string.Empty);
            }
            while (endCut < objEnd && docText[endCut] == ' ') endCut++;
            return new JsoncTextEdit(props[idx].KeyStart, endCut, string.Empty);
        }

        var prevEnd = props[idx - 1].ValEnd;
        var afterLast = SkipWsAndComments(docText, props[idx].ValEnd, objEnd);
        var cutEnd = afterLast < objEnd && docText[afterLast] == ',' ? afterLast + 1 : props[idx].ValEnd;
        return new JsoncTextEdit(prevEnd, cutEnd, string.Empty);
    }

    public static string ApplyEdit(string docText, JsoncTextEdit edit)
        => string.Concat(docText.AsSpan(0, edit.Start), edit.Replacement, docText.AsSpan(edit.End));

    public static JsoncTextEdit? ComputeInsertChildEdit(string docText, int containerSourceLine, string widgetJson)
    {
        var loc = FindObjectAtLine(docText, containerSourceLine <= 0 ? 1 : containerSourceLine);
        if (loc is null)
            return null;

        var (objStart, objEnd) = loc.Value;
        var rootProps = ParseDirectProperties(docText, objStart, objEnd);
        var childrenProp = rootProps.FirstOrDefault(p => p.Key.Equals("children", StringComparison.OrdinalIgnoreCase));

        if (childrenProp.Key is not null && docText[childrenProp.ValStart] == '[')
        {
            var arrStart = childrenProp.ValStart;
            var arrEnd = childrenProp.ValEnd - 1;
            var items = ParseArrayItems(docText, arrStart, arrEnd);
            var arrIndent = GetLineIndent(docText, childrenProp.KeyStart);
            var itemIndent = items.Count > 0
                ? GetLineIndent(docText, items[^1].Start)
                : arrIndent + "  ";

            var formatted = IndentBlock(widgetJson, itemIndent);

            if (items.Count == 0)
            {
                return new JsoncTextEdit(arrStart + 1, arrEnd, $"\n{itemIndent}{formatted}\n{arrIndent}");
            }

            var last = items[^1];
            var afterLast = SkipWsAndComments(docText, last.End, arrEnd);
            var hasComma = afterLast < arrEnd && docText[afterLast] == ',';
            var insertPos = hasComma ? afterLast + 1 : last.End;
            var prefix = hasComma ? string.Empty : ",";
            return new JsoncTextEdit(insertPos, insertPos, $"{prefix}\n{itemIndent}{formatted}");
        }

        var propIndent = rootProps.Count > 0
            ? GetLineIndent(docText, rootProps[^1].KeyStart)
            : GetLineIndent(docText, objStart) + "  ";
        var childIndent = propIndent + "  ";
        var indentedWidget = IndentBlock(widgetJson, childIndent);
        var arrayLiteral = $"[\n{childIndent}{indentedWidget}\n{propIndent}]";
        return InsertPropertyIntoObject(docText, objStart, objEnd, rootProps, "children", arrayLiteral);
    }

    public static JsoncTextEdit? ComputeDeleteNodeEdit(string docText, int nodeSourceLine)
    {
        var loc = FindObjectAtLine(docText, nodeSourceLine);
        if (loc is null)
            return null;

        var objStart = loc.Value.Start;
        var arr = FindEnclosingArray(docText, objStart);
        if (arr is null)
            return null; // Never delete root element

        var items = ParseArrayItems(docText, arr.Value.Start, arr.Value.End);
        var idx = items.FindIndex(it => it.Start == objStart);
        if (idx < 0)
            return null;

        if (items.Count == 1)
            return new JsoncTextEdit(arr.Value.Start + 1, arr.Value.End, string.Empty);

        if (idx < items.Count - 1)
        {
            var curLineStart = docText.LastIndexOf('\n', items[idx].Start) + 1;
            var nextLineStart = docText.LastIndexOf('\n', items[idx + 1].Start) + 1;
            return new JsoncTextEdit(curLineStart, nextLineStart, string.Empty);
        }

        var prevEnd = items[idx - 1].End;
        var afterCur = SkipWsAndComments(docText, items[idx].End, arr.Value.End);
        var endCut = afterCur < arr.Value.End && docText[afterCur] == ',' ? afterCur + 1 : items[idx].End;
        return new JsoncTextEdit(prevEnd, endCut, string.Empty);
    }

    public static JsoncTextEdit? ComputeMoveNodeEdit(string docText, int nodeSourceLine, int direction)
    {
        var loc = FindObjectAtLine(docText, nodeSourceLine);
        if (loc is null)
            return null;

        var objStart = loc.Value.Start;
        var arr = FindEnclosingArray(docText, objStart);
        if (arr is null)
            return null;

        var items = ParseArrayItems(docText, arr.Value.Start, arr.Value.End);
        var idx = items.FindIndex(it => it.Start == objStart);
        var targetIdx = idx + (direction < 0 ? -1 : 1);
        if (idx < 0 || targetIdx < 0 || targetIdx >= items.Count)
            return null;

        var first = items[Math.Min(idx, targetIdx)];
        var second = items[Math.Max(idx, targetIdx)];

        var firstText = docText[first.Start..first.End];
        var betweenText = docText[first.End..second.Start];
        var secondText = docText[second.Start..second.End];

        return new JsoncTextEdit(first.Start, second.End, secondText + betweenText + firstText);
    }

    public static string GetWidgetSnippet(string widgetType) => widgetType switch
    {
        "Text" => """{ "type": "Text", "text": "New Text", "style": { "fontSize": 16, "color": "@text" } }""",
        "Button" => """{ "type": "Button", "label": "Click Me", "style": { "background": "@accent", "color": "@bg", "padding": [8, 16], "borderRadius": 6 } }""",
        "TextInput" => """{ "type": "TextInput", "placeholder": "Type here...", "style": { "width": 240, "padding": 10, "background": "@surface", "color": "@text", "borderRadius": 6 } }""",
        "TextArea" => """{ "type": "TextArea", "placeholder": "Enter notes...", "rows": 4, "style": { "width": 280, "background": "@surface", "color": "@text", "borderRadius": 6 } }""",
        "PasswordInput" => """{ "type": "PasswordInput", "placeholder": "Password...", "revealToggle": true, "style": { "width": 240, "background": "@surface", "color": "@text", "borderRadius": 6 } }""",
        "NumberInput" => """{ "type": "NumberInput", "min": 0, "max": 100, "step": 1, "style": { "width": 160, "background": "@surface", "color": "@text", "borderRadius": 6 } }""",
        "Checkbox" => """{ "type": "Checkbox", "label": "Check Option", "style": { "color": "@text" } }""",
        "RadioGroup" => """{ "type": "RadioGroup", "direction": "column", "options": ["Option A", "Option B", "Option C"], "style": { "color": "@text" } }""",
        "Toggle" => """{ "type": "Toggle", "label": "Enable Option", "style": { "color": "@text" } }""",
        "Slider" => """{ "type": "Slider", "min": 0, "max": 100, "step": 1, "style": { "width": 220 } }""",
        "Select" => """{ "type": "Select", "options": ["Option A", "Option B", "Option C"], "style": { "width": 200 } }""",
        "Tabs" => """{ "type": "Tabs", "variant": "underline", "tabs": ["Overview", "Details", "Settings"], "style": { "width": "100%" } }""",
        "ProgressBar" => """{ "type": "ProgressBar", "value": 60, "max": 100, "showLabel": true, "style": { "width": 220 } }""",
        "Spinner" => """{ "type": "Spinner", "size": 24, "style": { "color": "@accent" } }""",
        "Divider" => """{ "type": "Divider", "orientation": "horizontal", "style": { "width": "100%" } }""",
        "Column" => "{\n  \"type\": \"Column\",\n  \"style\": { \"gap\": 12, \"padding\": 16, \"background\": \"@surface\", \"borderRadius\": 8 },\n  \"children\": [\n    { \"type\": \"Text\", \"text\": \"Column Item\", \"style\": { \"color\": \"@text\" } }\n  ]\n}",
        "Row" => "{\n  \"type\": \"Row\",\n  \"style\": { \"gap\": 10, \"align\": \"center\" },\n  \"children\": [\n    { \"type\": \"Button\", \"label\": \"Action 1\" },\n    { \"type\": \"Button\", \"label\": \"Action 2\" }\n  ]\n}",
        "Grid" => "{\n  \"type\": \"Grid\",\n  \"columns\": 2,\n  \"style\": { \"gap\": 12, \"width\": \"100%\" },\n  \"children\": [\n    { \"type\": \"Box\", \"style\": { \"padding\": 16, \"background\": \"@surface\", \"borderRadius\": 8 }, \"children\": [{ \"type\": \"Text\", \"text\": \"Cell 1\" }] },\n    { \"type\": \"Box\", \"style\": { \"padding\": 16, \"background\": \"@surface\", \"borderRadius\": 8 }, \"children\": [{ \"type\": \"Text\", \"text\": \"Cell 2\" }] }\n  ]\n}",
        "Wrap" => "{\n  \"type\": \"Wrap\",\n  \"style\": { \"gap\": 8 },\n  \"children\": [\n    { \"type\": \"Text\", \"text\": \"Tag 1\", \"style\": { \"padding\": [4, 10], \"background\": \"@surface\", \"borderRadius\": 12 } },\n    { \"type\": \"Text\", \"text\": \"Tag 2\", \"style\": { \"padding\": [4, 10], \"background\": \"@surface\", \"borderRadius\": 12 } }\n  ]\n}",
        "Box" => "{\n  \"type\": \"Box\",\n  \"style\": { \"padding\": 16, \"background\": \"@surface\", \"borderRadius\": 8 },\n  \"children\": []\n}",
        "ScrollView" => "{\n  \"type\": \"ScrollView\",\n  \"style\": { \"height\": 220, \"width\": \"100%\" },\n  \"children\": []\n}",
        "Spacer" => """{ "type": "Spacer", "style": { "height": 16 } }""",
        "Image" => """{ "type": "Image", "src": "Assets/logo.png", "fit": "contain", "style": { "width": 120, "height": 120 } }""",
        "Svg" => """{ "type": "Svg", "path": "M12 2L15 9L22 9L16 14L18 21L12 17L6 21L8 14L2 9L9 9Z", "viewBox": "0 0 24 24", "style": { "width": 24, "height": 24, "color": "@purple" } }""",
        "Table" => "{\n  \"type\": \"Table\",\n  \"items\": \"items\",\n  \"rowHeight\": 36,\n  \"columns\": [\n    { \"key\": \"name\", \"header\": \"Name\", \"flex\": 1 },\n    { \"key\": \"status\", \"header\": \"Status\", \"width\": 120 }\n  ],\n  \"style\": { \"width\": \"100%\", \"height\": 220 }\n}",
        "VirtualList" => "{\n  \"type\": \"VirtualList\",\n  \"for\": \"item in items\",\n  \"itemHeight\": 40,\n  \"style\": { \"width\": \"100%\", \"height\": 220 },\n  \"children\": [\n    { \"type\": \"Text\", \"text\": \"{{item}}\" }\n  ]\n}",
        "Modal" => "{\n  \"type\": \"Modal\",\n  \"if\": \"showModal\",\n  \"children\": [\n    { \"type\": \"Column\", \"style\": { \"padding\": 24, \"gap\": 12, \"background\": \"@surface\", \"borderRadius\": 10, \"width\": 360 }, \"children\": [{ \"type\": \"Text\", \"text\": \"Dialog Title\", \"style\": { \"fontSize\": 18, \"fontWeight\": \"bold\" } }] }\n  ]\n}",
        _ => $"{{ \"type\": {JsonSerializer.Serialize(widgetType)} }}"
    };

    private static string UnquoteDisplay(string raw)
    {
        raw = raw.Trim();
        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
        {
            try
            {
                return JsonSerializer.Deserialize<string>(raw) ?? raw[1..^1];
            }
            catch
            {
                return raw[1..^1];
            }
        }
        return raw;
    }

    private static string FormatJsonValue(string value, bool numericIfPossible)
    {
        var trimmed = value.Trim();
        if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            return trimmed;

        if (numericIfPossible && double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var num))
            return num.ToString(CultureInfo.InvariantCulture);

        return JsonSerializer.Serialize(value);
    }

    private static JsoncTextEdit EditInsideObject(string docText, int objStart, int objEnd, string key, string formattedVal)
    {
        var props = ParseDirectProperties(docText, objStart, objEnd);
        var existing = props.FirstOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (existing.Key is not null)
            return new JsoncTextEdit(existing.ValStart, existing.ValEnd, formattedVal);

        return InsertPropertyIntoObject(docText, objStart, objEnd, props, key, formattedVal);
    }

    private static JsoncTextEdit InsertPropertyIntoObject(
        string docText,
        int objStart,
        int objEnd,
        List<PropSpan> props,
        string key,
        string formattedVal)
    {
        var isSingleLine = !docText.AsSpan(objStart, objEnd - objStart + 1).Contains('\n');

        if (props.Count == 0)
        {
            if (isSingleLine)
                return new JsoncTextEdit(objStart + 1, objEnd, $" \"{key}\": {formattedVal} ");

            var baseIndent = GetLineIndent(docText, objStart);
            var childIndent = baseIndent + "  ";
            return new JsoncTextEdit(objStart + 1, objEnd, $"\n{childIndent}\"{key}\": {formattedVal}\n{baseIndent}");
        }

        var last = props[^1];
        if (isSingleLine)
            return new JsoncTextEdit(last.ValEnd, last.ValEnd, $", \"{key}\": {formattedVal}");

        var propIndent = GetLineIndent(docText, last.KeyStart);
        var afterLast = SkipWsAndComments(docText, last.ValEnd, objEnd);
        var hasComma = afterLast < objEnd && docText[afterLast] == ',';
        var insertPos = hasComma ? afterLast + 1 : last.ValEnd;
        var prefix = hasComma ? string.Empty : ",";
        return new JsoncTextEdit(insertPos, insertPos, $"{prefix}\n{propIndent}\"{key}\": {formattedVal}");
    }

    private static (int Start, int End)? FindObjectAtLine(string docText, int sourceLine)
    {
        if (sourceLine < 1)
            sourceLine = 1;

        var lineOffset = 0;
        var curLine = 1;
        while (curLine < sourceLine && lineOffset < docText.Length)
        {
            var nl = docText.IndexOf('\n', lineOffset);
            if (nl < 0)
                return null;
            lineOffset = nl + 1;
            curLine++;
        }

        var lineEnd = docText.IndexOf('\n', lineOffset);
        var searchEnd = lineEnd < 0 ? docText.Length : lineEnd;
        var objStart = docText.IndexOf('{', lineOffset);
        if (objStart < 0 || objStart > searchEnd)
            return null;

        var objEnd = FindMatchingBrace(docText, objStart);
        return objEnd < 0 ? null : (objStart, objEnd);
    }

    private static (int Start, int End)? FindEnclosingArray(string docText, int targetStart)
    {
        var stack = new Stack<(char Ch, int Pos)>();
        var inStr = false;
        var escaped = false;

        for (var i = 0; i < targetStart; i++)
        {
            var c = docText[i];
            var n = i + 1 < docText.Length ? docText[i + 1] : '\0';
            if (inStr)
            {
                if (escaped) escaped = false;
                else if (c == '\\') escaped = true;
                else if (c == '"') inStr = false;
                continue;
            }
            if (c == '/' && n == '/')
            {
                while (i < targetStart && docText[i] != '\n') i++;
                continue;
            }
            if (c == '/' && n == '*')
            {
                i += 2;
                while (i + 1 < targetStart && !(docText[i] == '*' && docText[i + 1] == '/')) i++;
                i++;
                continue;
            }
            if (c == '"') { inStr = true; continue; }
            if (c == '{' || c == '[') stack.Push((c, i));
            else if ((c == '}' || c == ']') && stack.Count > 0) stack.Pop();
        }

        if (stack.Count == 0)
            return null;

        var top = stack.Peek();
        if (top.Ch != '[')
            return null;

        var arrEnd = FindMatchingBrace(docText, top.Pos);
        return arrEnd < 0 ? null : (top.Pos, arrEnd);
    }

    private static int FindMatchingBrace(string text, int openIndex)
    {
        var depth = 0;
        var inStr = false;
        var escaped = false;
        var openCh = text[openIndex];
        var closeCh = openCh == '{' ? '}' : ']';

        for (var i = openIndex; i < text.Length; i++)
        {
            var c = text[i];
            var n = i + 1 < text.Length ? text[i + 1] : '\0';
            if (inStr)
            {
                if (escaped) escaped = false;
                else if (c == '\\') escaped = true;
                else if (c == '"') inStr = false;
                continue;
            }
            if (c == '/' && n == '/')
            {
                while (i < text.Length && text[i] != '\n') i++;
                continue;
            }
            if (c == '/' && n == '*')
            {
                i += 2;
                while (i + 1 < text.Length && !(text[i] == '*' && text[i + 1] == '/')) i++;
                i++;
                continue;
            }
            if (c == '"') { inStr = true; continue; }
            if (c == openCh) depth++;
            else if (c == closeCh)
            {
                depth--;
                if (depth == 0) return i;
            }
        }
        return -1;
    }

    private static int SkipWsAndComments(string text, int i, int end)
    {
        while (i < end)
        {
            var c = text[i];
            var n = i + 1 < end ? text[i + 1] : '\0';
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '/' && n == '/')
            {
                while (i < end && text[i] != '\n') i++;
                continue;
            }
            if (c == '/' && n == '*')
            {
                i += 2;
                while (i + 1 < end && !(text[i] == '*' && text[i + 1] == '/')) i++;
                i += 2;
                continue;
            }
            break;
        }
        return i;
    }

    private static List<PropSpan> ParseDirectProperties(string text, int objStart, int objEnd)
    {
        var props = new List<PropSpan>();
        var i = SkipWsAndComments(text, objStart + 1, objEnd);

        while (i < objEnd)
        {
            if (text[i] != '"') break;
            var keyEnd = i + 1;
            var esc = false;
            while (keyEnd < objEnd)
            {
                if (esc) esc = false;
                else if (text[keyEnd] == '\\') esc = true;
                else if (text[keyEnd] == '"') break;
                keyEnd++;
            }
            var key = text[(i + 1)..keyEnd];
            var colon = SkipWsAndComments(text, keyEnd + 1, objEnd);
            if (colon >= objEnd || text[colon] != ':') break;

            var valStart = SkipWsAndComments(text, colon + 1, objEnd);
            if (valStart >= objEnd) break;
            var valEnd = valStart;

            if (text[valStart] == '{' || text[valStart] == '[')
            {
                var m = FindMatchingBrace(text, valStart);
                if (m < 0) break;
                valEnd = m + 1;
            }
            else if (text[valStart] == '"')
            {
                valEnd = valStart + 1;
                var vEsc = false;
                while (valEnd < objEnd)
                {
                    if (vEsc) vEsc = false;
                    else if (text[valEnd] == '\\') vEsc = true;
                    else if (text[valEnd] == '"') { valEnd++; break; }
                    valEnd++;
                }
            }
            else
            {
                while (valEnd < objEnd && text[valEnd] is not (',' or '}' or ']' or '\r' or '\n' or '/')) valEnd++;
                while (valEnd > valStart && char.IsWhiteSpace(text[valEnd - 1])) valEnd--;
            }

            props.Add(new PropSpan(key, i, valStart, valEnd));
            i = SkipWsAndComments(text, valEnd, objEnd);
            if (i < objEnd && text[i] == ',')
                i = SkipWsAndComments(text, i + 1, objEnd);
        }

        return props;
    }

    private static List<ItemSpan> ParseArrayItems(string text, int arrStart, int arrEnd)
    {
        var items = new List<ItemSpan>();
        var i = SkipWsAndComments(text, arrStart + 1, arrEnd);

        while (i < arrEnd)
        {
            var start = i;
            var end = start;
            if (text[start] == '{' || text[start] == '[')
            {
                var m = FindMatchingBrace(text, start);
                if (m < 0) break;
                end = m + 1;
            }
            else if (text[start] == '"')
            {
                end = start + 1;
                var esc = false;
                while (end < arrEnd)
                {
                    if (esc) esc = false;
                    else if (text[end] == '\\') esc = true;
                    else if (text[end] == '"') { end++; break; }
                    end++;
                }
            }
            else
            {
                while (end < arrEnd && text[end] is not (',' or ']' or '\r' or '\n' or '/')) end++;
                while (end > start && char.IsWhiteSpace(text[end - 1])) end--;
            }

            if (end > start) items.Add(new ItemSpan(start, end));
            i = SkipWsAndComments(text, end, arrEnd);
            if (i < arrEnd && text[i] == ',')
                i = SkipWsAndComments(text, i + 1, arrEnd);
            else
                break;
        }

        return items;
    }

    private static string GetLineIndent(string text, int pos)
    {
        var lineStart = text.LastIndexOf('\n', Math.Max(0, pos - 1)) + 1;
        var sb = new StringBuilder();
        for (var i = lineStart; i < pos && i < text.Length; i++)
        {
            if (text[i] == ' ' || text[i] == '\t') sb.Append(text[i]);
            else break;
        }
        return sb.ToString();
    }

    private static string IndentBlock(string block, string indent)
    {
        var lines = block.Replace("\r\n", "\n").Split('\n');
        for (var i = 1; i < lines.Length; i++)
            lines[i] = indent + lines[i];
        return string.Join('\n', lines);
    }
}
