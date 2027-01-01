using System.Text.Json;
using JsonSharp.Core.Markup;

namespace JsonSharp.Core.Styling;

public sealed record StyleClassDefinition
{
    public required string Name { get; init; }
    public IReadOnlyList<string> Extends { get; init; } = [];
    public UiStyle Style { get; init; } = UiStyle.Empty;
    public IReadOnlyDictionary<string, string>? DynamicStyle { get; init; }
    public UiStyle? HoverStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicHoverStyle { get; init; }
    public UiStyle? PressedStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicPressedStyle { get; init; }
    public UiStyle? FocusStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicFocusStyle { get; init; }
}

public readonly record struct ResolvedStyleLayers(
    UiStyle Style,
    IReadOnlyDictionary<string, string>? DynamicStyle,
    UiStyle? HoverStyle,
    IReadOnlyDictionary<string, string>? DynamicHoverStyle,
    UiStyle? PressedStyle,
    IReadOnlyDictionary<string, string>? DynamicPressedStyle,
    UiStyle? FocusStyle,
    IReadOnlyDictionary<string, string>? DynamicFocusStyle)
{
    public static readonly ResolvedStyleLayers Empty = new(UiStyle.Empty, null, null, null, null, null, null, null);
}

/// <summary>
/// Global CSS-like style class registry loaded from Views/styles.json and optional Views/Styles/*.styles.json.
/// Supports class inheritance via "extends" (single name or array) and left-to-right composition via "class".
/// </summary>
public sealed class StyleSheet
{
    private static readonly JsonDocumentOptions JsoncOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 64
    };

    private readonly Dictionary<string, StyleClassDefinition> _classes = new(StringComparer.OrdinalIgnoreCase);

    public static readonly StyleSheet Empty = new();

    public IReadOnlyCollection<string> ClassNames => _classes.Keys;

    public void Register(StyleClassDefinition definition)
    {
        _classes[definition.Name] = definition;
    }

    public bool TryGetClass(string name, out StyleClassDefinition definition) =>
        _classes.TryGetValue(name, out definition!);

    public void LoadFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return;

        using var doc = JsonDocument.Parse(json, JsoncOptions);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            throw new MarkupParseException("Stylesheet root must be a JSON object mapping class names to style definitions.");

        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            if (prop.Name.StartsWith('$'))
                continue;
            if (prop.Value.ValueKind != JsonValueKind.Object)
                throw new MarkupParseException($"Style class '{prop.Name}' must be a JSON object.");

            var def = ParseClassDefinition(prop.Name, prop.Value);
            _classes[def.Name] = def;
        }
    }

    public void LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return;
        LoadFromJson(File.ReadAllText(path));
    }

    public static StyleSheet LoadForViewDirectory(string? viewDirectory)
    {
        var sheet = new StyleSheet();
        if (string.IsNullOrWhiteSpace(viewDirectory) || !Directory.Exists(viewDirectory))
            return sheet;

        var globalFile = Path.Combine(viewDirectory, "styles.json");
        if (File.Exists(globalFile))
            sheet.LoadFromFile(globalFile);

        var stylesDir = Path.Combine(viewDirectory, "Styles");
        if (Directory.Exists(stylesDir))
        {
            foreach (var file in Directory.EnumerateFiles(stylesDir, "*.styles.json", SearchOption.TopDirectoryOnly)
                         .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                sheet.LoadFromFile(file);
            }
        }

        return sheet;
    }

    public static StyleSheet LoadFromEmbeddedResources(System.Reflection.Assembly? assembly = null)
    {
        var sheet = new StyleSheet();
        var mainJson = EmbeddedResources.ReadText(assembly, "styles.json");
        if (!string.IsNullOrWhiteSpace(mainJson))
            sheet.LoadFromJson(mainJson);

        foreach (var resName in EmbeddedResources.FindNamesEndingWith(assembly, ".styles.json"))
        {
            var json = EmbeddedResources.ReadText(assembly, resName);
            if (!string.IsNullOrWhiteSpace(json))
                sheet.LoadFromJson(json);
        }

        return sheet;
    }

    public ResolvedStyleLayers ResolveClasses(string? classList)
    {
        if (string.IsNullOrWhiteSpace(classList) || _classes.Count == 0)
            return ResolvedStyleLayers.Empty;

        var names = classList.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (names.Length == 0)
            return ResolvedStyleLayers.Empty;

        var acc = ResolvedStyleLayers.Empty;
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in names)
        {
            acc = MergeLayers(acc, ResolveSingle(name, visiting));
        }

        return acc;
    }

    public ResolvedStyleLayers ResolveSingle(string className) =>
        ResolveSingle(className, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    private ResolvedStyleLayers ResolveSingle(string className, HashSet<string> visiting)
    {
        if (!_classes.TryGetValue(className, out var def) || !visiting.Add(className))
            return ResolvedStyleLayers.Empty;

        try
        {
            var acc = ResolvedStyleLayers.Empty;
            foreach (var parent in def.Extends)
            {
                acc = MergeLayers(acc, ResolveSingle(parent, visiting));
            }

            var self = new ResolvedStyleLayers(
                def.Style,
                def.DynamicStyle,
                def.HoverStyle,
                def.DynamicHoverStyle,
                def.PressedStyle,
                def.DynamicPressedStyle,
                def.FocusStyle,
                def.DynamicFocusStyle);

            return MergeLayers(acc, self);
        }
        finally
        {
            visiting.Remove(className);
        }
    }

    public static ResolvedStyleLayers MergeLayers(ResolvedStyleLayers baseLayers, ResolvedStyleLayers overlay)
    {
        return new ResolvedStyleLayers(
            Style: baseLayers.Style.Merge(overlay.Style),
            DynamicStyle: MergeDynamic(baseLayers.DynamicStyle, overlay.DynamicStyle),
            HoverStyle: MergeOptionalStyle(baseLayers.HoverStyle, overlay.HoverStyle),
            DynamicHoverStyle: MergeDynamic(baseLayers.DynamicHoverStyle, overlay.DynamicHoverStyle),
            PressedStyle: MergeOptionalStyle(baseLayers.PressedStyle, overlay.PressedStyle),
            DynamicPressedStyle: MergeDynamic(baseLayers.DynamicPressedStyle, overlay.DynamicPressedStyle),
            FocusStyle: MergeOptionalStyle(baseLayers.FocusStyle, overlay.FocusStyle),
            DynamicFocusStyle: MergeDynamic(baseLayers.DynamicFocusStyle, overlay.DynamicFocusStyle));
    }

    /// <summary>
    /// Helper called by zero-reflection compiled views to apply a class list onto an element's style layers.
    /// </summary>
    public UiStyle EvaluateBaseStyle(string? classList, UiStyle inlineStyle, UiTheme? theme)
    {
        var resolved = ResolveClasses(classList);
        var style = resolved.Style;
        if (resolved.DynamicStyle is not null)
        {
            foreach (var kv in resolved.DynamicStyle)
                style = StylePropertyApplier.Apply(style, kv.Key, kv.Value, theme);
        }
        return style.Merge(inlineStyle);
    }

    public UiStyle? EvaluateStateStyle(string? classList, string stateKind, UiStyle? inlineStyle, UiTheme? theme)
    {
        var resolved = ResolveClasses(classList);
        var (classStyle, classDyn) = stateKind switch
        {
            "hover" => (resolved.HoverStyle, resolved.DynamicHoverStyle),
            "pressed" => (resolved.PressedStyle, resolved.DynamicPressedStyle),
            "focus" => (resolved.FocusStyle, resolved.DynamicFocusStyle),
            _ => (null, null)
        };

        if (classStyle is null && classDyn is null && inlineStyle is null)
            return null;

        var acc = classStyle ?? UiStyle.Empty;
        if (classDyn is not null)
        {
            foreach (var kv in classDyn)
                acc = StylePropertyApplier.Apply(acc, kv.Key, kv.Value, theme);
        }
        return inlineStyle is not null ? acc.Merge(inlineStyle) : acc;
    }

    private static UiStyle? MergeOptionalStyle(UiStyle? a, UiStyle? b)
    {
        if (a is null) return b;
        if (b is null) return a;
        return a.Merge(b);
    }

    private static IReadOnlyDictionary<string, string>? MergeDynamic(
        IReadOnlyDictionary<string, string>? a,
        IReadOnlyDictionary<string, string>? b)
    {
        if (a is null) return b;
        if (b is null) return a;
        var merged = new Dictionary<string, string>(a, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in b)
            merged[kv.Key] = kv.Value;
        return merged;
    }

    private static StyleClassDefinition ParseClassDefinition(string name, JsonElement el)
    {
        var path = $"$.{name}";
        bool hasStructuredKeys = false;
        foreach (var p in el.EnumerateObject())
        {
            var l = p.Name.ToLowerInvariant();
            if (l is "extends" or "style" or "hoverstyle" or "pressedstyle" or "focusstyle")
            {
                hasStructuredKeys = true;
                break;
            }
        }

        // Ergonomic shorthand: { "muted-text": { "fontSize": 12, "color": "@muted" } }
        if (!hasStructuredKeys)
        {
            var (st, dyn) = JsonMarkupParser.ParseStyleWithDynamic(el, path);
            return new StyleClassDefinition { Name = name, Style = st, DynamicStyle = dyn };
        }

        var extends = new List<string>();
        UiStyle style = UiStyle.Empty;
        Dictionary<string, string>? dynStyle = null;
        UiStyle? hover = null;
        Dictionary<string, string>? dynHover = null;
        UiStyle? pressed = null;
        Dictionary<string, string>? dynPressed = null;
        UiStyle? focus = null;
        Dictionary<string, string>? dynFocus = null;

        foreach (var p in el.EnumerateObject())
        {
            var propPath = $"{path}.{p.Name}";
            switch (p.Name.ToLowerInvariant())
            {
                case "$comment":
                    break;
                case "extends":
                    if (p.Value.ValueKind == JsonValueKind.String)
                    {
                        var s = p.Value.GetString();
                        if (!string.IsNullOrWhiteSpace(s))
                            extends.AddRange(s.Split(' ', StringSplitOptions.RemoveEmptyEntries));
                    }
                    else if (p.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in p.Value.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                                extends.Add(item.GetString()!);
                        }
                    }
                    else
                    {
                        throw new MarkupParseException($"Expected string or string[] for 'extends' at '{propPath}'.", propPath);
                    }
                    break;
                case "style":
                    (style, dynStyle) = JsonMarkupParser.ParseStyleWithDynamic(p.Value, propPath);
                    break;
                case "hoverstyle":
                    (hover, dynHover) = JsonMarkupParser.ParseStyleWithDynamic(p.Value, propPath);
                    break;
                case "pressedstyle":
                    (pressed, dynPressed) = JsonMarkupParser.ParseStyleWithDynamic(p.Value, propPath);
                    break;
                case "focusstyle":
                    (focus, dynFocus) = JsonMarkupParser.ParseStyleWithDynamic(p.Value, propPath);
                    break;
                default:
                    throw new MarkupParseException($"Unknown class definition property '{p.Name}' at '{propPath}'.", propPath);
            }
        }

        return new StyleClassDefinition
        {
            Name = name,
            Extends = extends,
            Style = style,
            DynamicStyle = dynStyle,
            HoverStyle = hover,
            DynamicHoverStyle = dynHover,
            PressedStyle = pressed,
            DynamicPressedStyle = dynPressed,
            FocusStyle = focus,
            DynamicFocusStyle = dynFocus
        };
    }
}
