using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Markup;

public sealed record SelectOption(string Value, string Label);

public sealed record ElementTemplate
{
    public required string Type { get; init; }
    public string? ModelType { get; init; }
    public string? Id { get; init; }
    public string? Class { get; init; }
    public string? Key { get; init; }
    public string? If { get; init; }
    public string? For { get; init; }
    public string? Text { get; init; }
    public string? Label { get; init; }
    public string? Placeholder { get; init; }
    public string? Bind { get; init; }
    public string? Src { get; init; }
    public string? Fit { get; init; }
    public string? SvgPath { get; init; }
    public string? ViewBox { get; init; }
    public float? StrokeWidth { get; init; }
    public bool? FillSvg { get; init; }
    public int? Columns { get; init; }
    public IReadOnlyList<TableColumn> TableColumns { get; init; } = [];
    public IReadOnlyList<SelectOption> Options { get; init; } = [];
    public string? Items { get; init; }
    public float? ItemHeight { get; init; }
    public float? HeaderHeight { get; init; }
    public int? Overscan { get; init; }
    public string? RowKey { get; init; }
    public string? SortBy { get; init; }
    public string? SortDir { get; init; }
    public string? SelectedRow { get; init; }
    public string? OnClick { get; init; }
    public string? OnSubmit { get; init; }
    public string? OnClose { get; init; }
    public string? OnSort { get; init; }
    public string? OnRowClick { get; init; }
    public string? OnDrop { get; init; }
    public string? Draggable { get; init; }
    public string? DragData { get; init; }
    public string? Tooltip { get; init; }
    public IReadOnlyList<ContextMenuItem> ContextMenu { get; init; } = [];
    public IReadOnlyDictionary<string, string>? Shortcuts { get; init; }
    public string? Role { get; init; }
    public string? AriaLabel { get; init; }
    public string? Disabled { get; init; }
    public string? ErrorText { get; init; }
    public ValidationRules? Validation { get; init; }
    public float? Min { get; init; }
    public float? Max { get; init; }
    public float? Step { get; init; }
    public string? Indeterminate { get; init; }
    public string? Direction { get; init; }
    public string? Orientation { get; init; }
    public int? Rows { get; init; }
    public int? MaxLength { get; init; }
    public bool? Wrap { get; init; }
    public bool? RevealToggle { get; init; }
    public string? ValueExpr { get; init; }
    public string? Format { get; init; }
    public bool? ShowLabel { get; init; }
    public float? Size { get; init; }
    public string? Variant { get; init; }
    public UiStyle Style { get; init; } = UiStyle.Empty;
    public IReadOnlyDictionary<string, string>? DynamicStyle { get; init; }
    public UiStyle? HoverStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicHoverStyle { get; init; }
    public UiStyle? PressedStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicPressedStyle { get; init; }
    public UiStyle? FocusStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicFocusStyle { get; init; }
    public UiStyle? SmStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicSmStyle { get; init; }
    public UiStyle? MdStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicMdStyle { get; init; }
    public UiStyle? LgStyle { get; init; }
    public IReadOnlyDictionary<string, string>? DynamicLgStyle { get; init; }
    public IReadOnlyDictionary<string, string> Props { get; init; } = EmptyProps;
    public IReadOnlyList<ElementTemplate> Children { get; init; } = [];
    public int? SourceLine { get; init; }

    private static readonly IReadOnlyDictionary<string, string> EmptyProps =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}

public sealed class MarkupParseException : Exception
{
    public string? JsonPath { get; }
    public long? LineNumber { get; }

    public MarkupParseException(string message, string? jsonPath = null, long? lineNumber = null, Exception? inner = null)
        : base(message, inner)
    {
        JsonPath = jsonPath;
        LineNumber = lineNumber;
    }
}
