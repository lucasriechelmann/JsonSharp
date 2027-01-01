using System.Text.Json;
using System.Text.Json.Nodes;
using JsonSharp.Core.Components;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.HotReload;

public static class SchemaExporter
{
    private static JsonArray StrArray(params string[] items)
    {
        var arr = new JsonArray();
        foreach (var s in items)
            arr.Add((JsonNode?)JsonValue.Create(s));
        return arr;
    }

    private static JsonArray NodeArray(params JsonNode?[] items)
    {
        var arr = new JsonArray();
        foreach (var item in items)
            arr.Add(item);
        return arr;
    }

    public static string GenerateJsonSchema(ComponentRegistry? registry = null, UiTheme? theme = null, StyleSheet? styleSheet = null)
    {
        registry ??= new ComponentRegistry();
        theme ??= UiTheme.CreateDefault();

        var typeNames = new JsonArray();
        foreach (var desc in registry.Descriptors)
            typeNames.Add((JsonNode?)JsonValue.Create(desc.Name));

        var tokenSuggestions = new JsonArray();
        foreach (var tokenName in theme.GetTokenNames())
            tokenSuggestions.Add((JsonNode?)JsonValue.Create("@" + tokenName));

        var classSuggestions = new JsonArray();
        if (styleSheet is not null)
        {
            foreach (var cn in styleSheet.ClassNames.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
                classSuggestions.Add((JsonNode?)JsonValue.Create(cn));
        }

        var lengthSchema = new JsonObject
        {
            ["description"] = "Pixel number, '100%', '120px', 'auto', or a {{expression}} binding.",
            ["oneOf"] = NodeArray(
                new JsonObject { ["type"] = "number" },
                new JsonObject { ["type"] = "string" })
        };

        var numberOrExpr = new JsonObject
        {
            ["oneOf"] = NodeArray(
                new JsonObject { ["type"] = "number" },
                new JsonObject { ["type"] = "string", ["pattern"] = @"\{\{.*\}\}" })
        };

        var thicknessSchema = new JsonObject
        {
            ["description"] = "Uniform number, [vertical, horizontal], or [left, top, right, bottom].",
            ["oneOf"] = NodeArray(
                new JsonObject { ["type"] = "number" },
                new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "number" },
                    ["minItems"] = 1,
                    ["maxItems"] = 4
                })
        };

        var colorSchema = new JsonObject
        {
            ["description"] = "Hex color (#RGB, #RRGGBB, #RRGGBBAA), named color, @themeToken, or {{expression}}.",
            ["anyOf"] = NodeArray(
                new JsonObject { ["type"] = "string", ["enum"] = tokenSuggestions },
                new JsonObject { ["type"] = "string" })
        };

        var styleDef = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["width"] = lengthSchema.DeepClone(),
                ["height"] = lengthSchema.DeepClone(),
                ["minWidth"] = new JsonObject { ["type"] = "number" },
                ["minHeight"] = new JsonObject { ["type"] = "number" },
                ["maxWidth"] = new JsonObject { ["type"] = "number" },
                ["maxHeight"] = new JsonObject { ["type"] = "number" },
                ["flex"] = new JsonObject { ["type"] = "number", ["description"] = "Flex grow factor inside Row or Column." },
                ["padding"] = thicknessSchema.DeepClone(),
                ["margin"] = thicknessSchema.DeepClone(),
                ["gap"] = new JsonObject { ["type"] = "number", ["description"] = "Spacing between children in Row or Column." },
                ["align"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = StrArray("start", "center", "end", "stretch")
                },
                ["justify"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = StrArray("start", "center", "end", "space-between", "space-around", "space-evenly")
                },
                ["background"] = colorSchema.DeepClone(),
                ["color"] = colorSchema.DeepClone(),
                ["borderColor"] = colorSchema.DeepClone(),
                ["borderWidth"] = new JsonObject { ["type"] = "number" },
                ["borderRadius"] = new JsonObject { ["type"] = "number" },
                ["fontSize"] = new JsonObject { ["type"] = "number" },
                ["fontWeight"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = StrArray("normal", "medium", "semibold", "bold")
                },
                ["textAlign"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = StrArray("left", "center", "right")
                },
                ["fontFamily"] = new JsonObject { ["type"] = "string" },
                ["opacity"] = numberOrExpr.DeepClone(),
                ["scale"] = numberOrExpr.DeepClone(),
                ["rotate"] = numberOrExpr.DeepClone(),
                ["translateX"] = numberOrExpr.DeepClone(),
                ["translateY"] = numberOrExpr.DeepClone(),
                ["animation"] = new JsonObject
                {
                    ["description"] = "Keyframe animation preset ('spin', 'pulse', 'bounce', 'fadeIn', 'scaleIn', 'slideUp') or { name, duration, loop, easing }."
                },
                ["shadow"] = new JsonObject
                {
                    ["description"] = "Drop shadow object { x, y, blur, color } or string '0 4 14 @shadow'."
                },
                ["transition"] = new JsonObject
                {
                    ["type"] = "object",
                    ["description"] = "Implicit animation durations in ms (e.g. { \"background\": 160, \"width\": 220 })."
                }
            }
        };

        var elementDef = new JsonObject
        {
            ["type"] = "object",
            ["required"] = StrArray("type"),
            ["properties"] = new JsonObject
            {
                ["$schema"] = new JsonObject { ["type"] = "string" },
                ["$model"] = new JsonObject { ["type"] = "string", ["description"] = "Fully-qualified C# model type name for zero-reflection compiled bindings (e.g. 'JsonSharp.Demo.DemoState')." },
                ["type"] = new JsonObject
                {
                    ["description"] = "Built-in or custom component type name.",
                    ["anyOf"] = NodeArray(
                        new JsonObject { ["type"] = "string", ["enum"] = typeNames },
                        new JsonObject { ["type"] = "string" })
                },
                ["id"] = new JsonObject { ["type"] = "string", ["description"] = "Optional stable element identifier." },
                ["class"] = new JsonObject
                {
                    ["description"] = "Global stylesheet class name(s) from styles.json (space-separated string, array, or {{expr}}).",
                    ["oneOf"] = NodeArray(
                        classSuggestions.Count > 0
                            ? new JsonObject
                            {
                                ["anyOf"] = NodeArray(
                                    new JsonObject { ["type"] = "string", ["enum"] = classSuggestions },
                                    new JsonObject { ["type"] = "string" })
                            }
                            : new JsonObject { ["type"] = "string" },
                        new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } })
                },
                ["key"] = new JsonObject { ["type"] = "string", ["description"] = "Stable key expression for keyed diffing inside 'for' loops." },
                ["if"] = new JsonObject { ["type"] = "string", ["description"] = "Vue/Angular-style conditional expression (e.g. 'count >= 5')." },
                ["for"] = new JsonObject { ["type"] = "string", ["description"] = "Loop directive: 'item in items' or '(item, index) in items'." },
                ["text"] = new JsonObject { ["type"] = "string", ["description"] = "Text content with optional {{expression}} interpolation." },
                ["label"] = new JsonObject { ["type"] = "string", ["description"] = "Button or Toggle label with optional {{expression}} interpolation." },
                ["placeholder"] = new JsonObject { ["type"] = "string", ["description"] = "Placeholder hint shown inside an empty TextInput." },
                ["bind"] = new JsonObject { ["type"] = "string", ["description"] = "Two-way state binding path for TextInput, Toggle, or Slider." },
                ["src"] = new JsonObject { ["type"] = "string", ["description"] = "Image file path (relative to Views directory or absolute) for Image widget." },
                ["fit"] = new JsonObject { ["type"] = "string", ["enum"] = StrArray("contain", "cover", "fill"), ["description"] = "Aspect ratio fit mode for Image widget." },
                ["path"] = new JsonObject { ["type"] = "string", ["description"] = "SVG path data ('d') for vector Svg widget." },
                ["viewBox"] = new JsonObject { ["type"] = "string", ["description"] = "SVG viewBox (e.g. '0 0 24 24')." },
                ["strokeWidth"] = new JsonObject { ["type"] = "number", ["description"] = "Stroke width for outlined Svg paths." },
                ["fill"] = new JsonObject { ["type"] = "boolean", ["description"] = "Whether to fill the Svg path (defaults to true unless strokeWidth is set)." },
                ["columns"] = new JsonObject
                {
                    ["description"] = "Column count (integer) for Grid, or array of column definitions { key, header, width, flex, sortable, align } for Table.",
                    ["oneOf"] = NodeArray(
                        new JsonObject { ["type"] = "integer", ["minimum"] = 1 },
                        new JsonObject { ["type"] = "array" })
                },
                ["items"] = new JsonObject { ["type"] = "string", ["description"] = "Collection expression bound to Table rows (e.g. 'filteredBacklog')." },
                ["itemHeight"] = new JsonObject { ["type"] = "number", ["minimum"] = 16, ["description"] = "Fixed row height in pixels for VirtualList or Table." },
                ["rowHeight"] = new JsonObject { ["type"] = "number", ["minimum"] = 16, ["description"] = "Alias for itemHeight on Table." },
                ["headerHeight"] = new JsonObject { ["type"] = "number", ["minimum"] = 20, ["description"] = "Sticky header height in pixels for Table." },
                ["overscan"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["description"] = "Extra rows buffered above and below the VirtualList viewport." },
                ["rowKey"] = new JsonObject { ["type"] = "string", ["description"] = "Property name identifying each row for Table selection highlight (e.g. 'id')." },
                ["sortBy"] = new JsonObject { ["type"] = "string", ["description"] = "Active sorted column key (supports {{expression}}) for Table." },
                ["sortDir"] = new JsonObject { ["type"] = "string", ["description"] = "Sort direction ('asc' or 'desc', supports {{expression}}) for Table." },
                ["selectedRow"] = new JsonObject { ["type"] = "string", ["description"] = "Selected row key expression (e.g. '{{selectedRowId}}') for Table." },
                ["onSort"] = new JsonObject { ["type"] = "string", ["description"] = "Action invoked with column key when clicking a sortable Table header." },
                ["onRowClick"] = new JsonObject { ["type"] = "string", ["description"] = "Action invoked with clicked row item when clicking a Table row." },
                ["draggable"] = new JsonObject
                {
                    ["description"] = "Boolean or {{expression}} enabling pointer drag-and-drop on this element.",
                    ["oneOf"] = NodeArray(
                        new JsonObject { ["type"] = "boolean" },
                        new JsonObject { ["type"] = "string" })
                },
                ["dragData"] = new JsonObject { ["type"] = "string", ["description"] = "Payload string carried during drag-and-drop (e.g. '{{task.id}}')." },
                ["onDrop"] = new JsonObject { ["type"] = "string", ["description"] = "Drop handler receiving $dragData (e.g. 'ReorderTask($dragData, task.id)')." },
                ["tooltip"] = new JsonObject { ["type"] = "string", ["description"] = "Hover tooltip text (supports {{expression}} interpolation)." },
                ["contextMenu"] = new JsonObject { ["type"] = "array", ["description"] = "Right-click context menu items: { label, onClick, danger, separator }." },
                ["shortcuts"] = new JsonObject { ["type"] = "object", ["description"] = "Map of keyboard shortcut chords (e.g. 'Ctrl+K', 'Ctrl+1') to state actions." },
                ["role"] = new JsonObject { ["type"] = "string", ["description"] = "Accessibility ARIA role (e.g. 'button', 'navigation', 'dialog', 'list', 'table')." },
                ["ariaLabel"] = new JsonObject { ["type"] = "string", ["description"] = "Accessible screen-reader label (supports {{expression}})." },
                ["options"] = new JsonObject { ["type"] = "array", ["description"] = "Option strings or { value, label } objects for Select, RadioGroup, or Tabs." },
                ["tabs"] = new JsonObject { ["type"] = "array", ["description"] = "Alias for 'options' on Tabs widget." },
                ["min"] = new JsonObject { ["type"] = "number", ["description"] = "Minimum value for Slider or NumberInput." },
                ["max"] = new JsonObject { ["type"] = "number", ["description"] = "Maximum value for Slider, NumberInput, or ProgressBar." },
                ["step"] = new JsonObject { ["type"] = "number", ["description"] = "Step increment for Slider or NumberInput." },
                ["value"] = new JsonObject { ["description"] = "Numeric value or {{expression}} for ProgressBar or NumberInput." },
                ["indeterminate"] = new JsonObject
                {
                    ["description"] = "Boolean or {{expression}} for indeterminate Checkbox or ProgressBar state.",
                    ["oneOf"] = NodeArray(new JsonObject { ["type"] = "boolean" }, new JsonObject { ["type"] = "string" })
                },
                ["direction"] = new JsonObject { ["type"] = "string", ["enum"] = StrArray("row", "column"), ["description"] = "Layout direction for RadioGroup ('row' or 'column')." },
                ["orientation"] = new JsonObject { ["type"] = "string", ["enum"] = StrArray("horizontal", "vertical"), ["description"] = "Orientation for Divider ('horizontal' or 'vertical')." },
                ["rows"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["description"] = "Visible line count for TextArea." },
                ["wrap"] = new JsonObject { ["type"] = "boolean", ["description"] = "Whether TextArea wraps long lines (default true)." },
                ["revealToggle"] = new JsonObject { ["type"] = "boolean", ["description"] = "Show password visibility eye toggle button on PasswordInput (default true)." },
                ["format"] = new JsonObject { ["type"] = "string", ["description"] = "Numeric display format string for NumberInput (e.g. 'F2', '0.##')." },
                ["showLabel"] = new JsonObject { ["type"] = "boolean", ["description"] = "Show percentage label on ProgressBar." },
                ["size"] = new JsonObject { ["type"] = "number", ["minimum"] = 8, ["description"] = "Diameter in pixels for Spinner." },
                ["variant"] = new JsonObject { ["type"] = "string", ["enum"] = StrArray("underline", "pill"), ["description"] = "Visual variant for Tabs ('underline' or 'pill')." },
                ["onClick"] = new JsonObject { ["type"] = "string", ["description"] = "Sync or async Task method name/call expression on state (e.g. 'SyncTasksAsync' or 'Remove(item.id)')." },
                ["onSubmit"] = new JsonObject { ["type"] = "string", ["description"] = "Sync or async Task action invoked when pressing Enter in a valid TextInput." },
                ["onClose"] = new JsonObject { ["type"] = "string", ["description"] = "Action invoked when clicking Modal backdrop or pressing Escape." },
                ["disabled"] = new JsonObject
                {
                    ["description"] = "Boolean or {{expression}} disabling pointer and keyboard interaction.",
                    ["oneOf"] = NodeArray(
                        new JsonObject { ["type"] = "boolean" },
                        new JsonObject { ["type"] = "string" })
                },
                ["errorText"] = new JsonObject { ["type"] = "string", ["description"] = "Explicit validation error text (supports {{expression}}) shown below TextInput or Select." },
                ["validation"] = new JsonObject
                {
                    ["type"] = "object",
                    ["description"] = "Declarative form validation rules for TextInput/Select.",
                    ["properties"] = new JsonObject
                    {
                        ["required"] = new JsonObject { ["type"] = "boolean" },
                        ["minLength"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0 },
                        ["maxLength"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1 },
                        ["pattern"] = new JsonObject { ["type"] = "string" },
                        ["message"] = new JsonObject { ["type"] = "string" }
                    }
                },
                ["required"] = new JsonObject { ["type"] = "boolean", ["description"] = "Shorthand validation rule requiring non-empty input." },
                ["minLength"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0, ["description"] = "Shorthand minimum text length validation rule." },
                ["maxLength"] = new JsonObject { ["type"] = "integer", ["minimum"] = 1, ["description"] = "Shorthand maximum text length validation rule." },
                ["pattern"] = new JsonObject { ["type"] = "string", ["description"] = "Shorthand regex pattern validation rule." },
                ["validationMessage"] = new JsonObject { ["type"] = "string", ["description"] = "Custom error message for shorthand validation rules." },
                ["style"] = new JsonObject { ["$ref"] = "#/definitions/style" },
                ["hoverStyle"] = new JsonObject { ["$ref"] = "#/definitions/style" },
                ["pressedStyle"] = new JsonObject { ["$ref"] = "#/definitions/style" },
                ["focusStyle"] = new JsonObject { ["$ref"] = "#/definitions/style" },
                ["smStyle"] = new JsonObject { ["$ref"] = "#/definitions/style", ["description"] = "Responsive style applied when viewport width < 640px." },
                ["mdStyle"] = new JsonObject { ["$ref"] = "#/definitions/style", ["description"] = "Responsive style applied when viewport width is 640px–1023px." },
                ["lgStyle"] = new JsonObject { ["$ref"] = "#/definitions/style", ["description"] = "Responsive style applied when viewport width >= 1024px." },
                ["children"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["$ref"] = "#/definitions/element" }
                }
            }
        };

        var root = new JsonObject
        {
            ["$schema"] = "http://json-schema.org/draft-04/schema#",
            ["id"] = "https://raw.githubusercontent.com/lucasriechelmann/JsonSharp/main/tools/vscode-jsonsharp/schemas/jsonsharp.schema.json",
            ["title"] = "JsonSharp UI Markup",
            ["description"] = "Declarative JSONC UI markup for JsonSharp (.NET 11).",
            ["type"] = "object",
            ["required"] = StrArray("type"),
            ["properties"] = elementDef["properties"]!.DeepClone(),
            ["definitions"] = new JsonObject
            {
                ["element"] = elementDef,
                ["style"] = styleDef
            }
        };

        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
        {
            root.WriteTo(writer);
        }
        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    public static void WriteSchemaToFile(string path, ComponentRegistry? registry = null, UiTheme? theme = null, StyleSheet? styleSheet = null)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, GenerateJsonSchema(registry, theme, styleSheet));
    }
}
