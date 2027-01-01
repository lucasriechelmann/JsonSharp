using System.Text.Json;
using System.Text.Json.Nodes;
using JsonSharp.Core.Components;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.HotReload;

public static class SchemaExporter
{
    public static string GenerateJsonSchema(ComponentRegistry? registry = null, UiTheme? theme = null, StyleSheet? styleSheet = null)
    {
        registry ??= new ComponentRegistry();
        theme ??= UiTheme.CreateDefault();

        var typeNames = new JsonArray();
        foreach (var desc in registry.Descriptors)
            typeNames.Add(desc.Name);

        var tokenSuggestions = new JsonArray();
        foreach (var tokenName in theme.GetTokenNames())
            tokenSuggestions.Add("@" + tokenName);

        var classSuggestions = new JsonArray();
        if (styleSheet is not null)
        {
            foreach (var cn in styleSheet.ClassNames.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
                classSuggestions.Add(cn);
        }

        var lengthSchema = new JsonObject
        {
            ["description"] = "Pixel number, '100%', '120px', 'auto', or a {{expression}} binding.",
            ["oneOf"] = new JsonArray
            {
                new JsonObject { ["type"] = "number" },
                new JsonObject { ["type"] = "string" }
            }
        };

        var numberOrExpr = new JsonObject
        {
            ["oneOf"] = new JsonArray
            {
                new JsonObject { ["type"] = "number" },
                new JsonObject { ["type"] = "string", ["pattern"] = @"\{\{.*\}\}" }
            }
        };

        var thicknessSchema = new JsonObject
        {
            ["description"] = "Uniform number, [vertical, horizontal], or [left, top, right, bottom].",
            ["oneOf"] = new JsonArray
            {
                new JsonObject { ["type"] = "number" },
                new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "number" },
                    ["minItems"] = 1,
                    ["maxItems"] = 4
                }
            }
        };

        var colorSchema = new JsonObject
        {
            ["description"] = "Hex color (#RGB, #RRGGBB, #RRGGBBAA), named color, @themeToken, or {{expression}}.",
            ["anyOf"] = new JsonArray
            {
                new JsonObject { ["type"] = "string", ["enum"] = tokenSuggestions },
                new JsonObject { ["type"] = "string" }
            }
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
                    ["enum"] = new JsonArray("start", "center", "end", "stretch")
                },
                ["justify"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("start", "center", "end", "space-between", "space-around", "space-evenly")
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
                    ["enum"] = new JsonArray("normal", "medium", "semibold", "bold")
                },
                ["textAlign"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("left", "center", "right")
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
            ["required"] = new JsonArray("type"),
            ["properties"] = new JsonObject
            {
                ["$schema"] = new JsonObject { ["type"] = "string" },
                ["$model"] = new JsonObject { ["type"] = "string", ["description"] = "Fully-qualified C# model type name for zero-reflection compiled bindings (e.g. 'JsonSharp.Demo.DemoState')." },
                ["type"] = new JsonObject
                {
                    ["description"] = "Built-in or custom component type name.",
                    ["anyOf"] = new JsonArray
                    {
                        new JsonObject { ["type"] = "string", ["enum"] = typeNames },
                        new JsonObject { ["type"] = "string" }
                    }
                },
                ["id"] = new JsonObject { ["type"] = "string", ["description"] = "Optional stable element identifier." },
                ["class"] = new JsonObject
                {
                    ["description"] = "Global stylesheet class name(s) from styles.json (space-separated string, array, or {{expr}}).",
                    ["oneOf"] = new JsonArray
                    {
                        classSuggestions.Count > 0
                            ? new JsonObject
                            {
                                ["anyOf"] = new JsonArray
                                {
                                    new JsonObject { ["type"] = "string", ["enum"] = classSuggestions },
                                    new JsonObject { ["type"] = "string" }
                                }
                            }
                            : new JsonObject { ["type"] = "string" },
                        new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } }
                    }
                },
                ["key"] = new JsonObject { ["type"] = "string", ["description"] = "Stable key expression for keyed diffing inside 'for' loops." },
                ["if"] = new JsonObject { ["type"] = "string", ["description"] = "Vue/Angular-style conditional expression (e.g. 'count >= 5')." },
                ["for"] = new JsonObject { ["type"] = "string", ["description"] = "Loop directive: 'item in items' or '(item, index) in items'." },
                ["text"] = new JsonObject { ["type"] = "string", ["description"] = "Text content with optional {{expression}} interpolation." },
                ["label"] = new JsonObject { ["type"] = "string", ["description"] = "Button or Toggle label with optional {{expression}} interpolation." },
                ["placeholder"] = new JsonObject { ["type"] = "string", ["description"] = "Placeholder hint shown inside an empty TextInput." },
                ["bind"] = new JsonObject { ["type"] = "string", ["description"] = "Two-way state binding path for TextInput, Toggle, or Slider." },
                ["src"] = new JsonObject { ["type"] = "string", ["description"] = "Image file path (relative to Views directory or absolute) for Image widget." },
                ["fit"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("contain", "cover", "fill"), ["description"] = "Aspect ratio fit mode for Image widget." },
                ["path"] = new JsonObject { ["type"] = "string", ["description"] = "SVG path data ('d') for vector Svg widget." },
                ["viewBox"] = new JsonObject { ["type"] = "string", ["description"] = "SVG viewBox (e.g. '0 0 24 24')." },
                ["strokeWidth"] = new JsonObject { ["type"] = "number", ["description"] = "Stroke width for outlined Svg paths." },
                ["fill"] = new JsonObject { ["type"] = "boolean", ["description"] = "Whether to fill the Svg path (defaults to true unless strokeWidth is set)." },
                ["columns"] = new JsonObject
                {
                    ["description"] = "Column count (integer) for Grid, or array of column definitions { key, header, width, flex, sortable, align } for Table.",
                    ["oneOf"] = new JsonArray
                    {
                        new JsonObject { ["type"] = "integer", ["minimum"] = 1 },
                        new JsonObject { ["type"] = "array" }
                    }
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
                    ["oneOf"] = new JsonArray
                    {
                        new JsonObject { ["type"] = "boolean" },
                        new JsonObject { ["type"] = "string" }
                    }
                },
                ["dragData"] = new JsonObject { ["type"] = "string", ["description"] = "Payload string carried during drag-and-drop (e.g. '{{task.id}}')." },
                ["onDrop"] = new JsonObject { ["type"] = "string", ["description"] = "Drop handler receiving $dragData (e.g. 'ReorderTask($dragData, task.id)')." },
                ["tooltip"] = new JsonObject { ["type"] = "string", ["description"] = "Hover tooltip text (supports {{expression}} interpolation)." },
                ["contextMenu"] = new JsonObject { ["type"] = "array", ["description"] = "Right-click context menu items: { label, onClick, danger, separator }." },
                ["shortcuts"] = new JsonObject { ["type"] = "object", ["description"] = "Map of keyboard shortcut chords (e.g. 'Ctrl+K', 'Ctrl+1') to state actions." },
                ["role"] = new JsonObject { ["type"] = "string", ["description"] = "Accessibility ARIA role (e.g. 'button', 'navigation', 'dialog', 'list', 'table')." },
                ["ariaLabel"] = new JsonObject { ["type"] = "string", ["description"] = "Accessible screen-reader label (supports {{expression}})." },
                ["options"] = new JsonObject { ["type"] = "array", ["description"] = "Option strings or { value, label } objects for Select dropdown." },
                ["min"] = new JsonObject { ["type"] = "number", ["description"] = "Minimum value for Slider." },
                ["max"] = new JsonObject { ["type"] = "number", ["description"] = "Maximum value for Slider." },
                ["step"] = new JsonObject { ["type"] = "number", ["description"] = "Step increment for Slider." },
                ["onClick"] = new JsonObject { ["type"] = "string", ["description"] = "Sync or async Task method name/call expression on state (e.g. 'SyncTasksAsync' or 'Remove(item.id)')." },
                ["onSubmit"] = new JsonObject { ["type"] = "string", ["description"] = "Sync or async Task action invoked when pressing Enter in a valid TextInput." },
                ["onClose"] = new JsonObject { ["type"] = "string", ["description"] = "Action invoked when clicking Modal backdrop or pressing Escape." },
                ["disabled"] = new JsonObject
                {
                    ["description"] = "Boolean or {{expression}} disabling pointer and keyboard interaction.",
                    ["oneOf"] = new JsonArray
                    {
                        new JsonObject { ["type"] = "boolean" },
                        new JsonObject { ["type"] = "string" }
                    }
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
            ["required"] = new JsonArray("type"),
            ["properties"] = elementDef["properties"]!.DeepClone(),
            ["definitions"] = new JsonObject
            {
                ["element"] = elementDef,
                ["style"] = styleDef
            }
        };

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    public static void WriteSchemaToFile(string path, ComponentRegistry? registry = null, UiTheme? theme = null, StyleSheet? styleSheet = null)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, GenerateJsonSchema(registry, theme, styleSheet));
    }
}
