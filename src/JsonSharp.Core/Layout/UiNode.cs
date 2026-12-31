using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Layout;

public sealed class UiNode
{
    public required string NodeId { get; set; }
    public required string Type { get; set; }
    public string? Key { get; set; }
    public string? Text { get; set; }
    public string? Label { get; set; }
    public string? Placeholder { get; set; }
    public string? Bind { get; set; }
    public string? OnClick { get; set; }
    public string? OnSubmit { get; set; }
    public IReadOnlyDictionary<string, object?> Scope { get; set; } = EmptyScope;
    public UiStyle Style { get; set; } = UiStyle.Empty;
    public UiStyle? HoverStyle { get; set; }
    public UiStyle? PressedStyle { get; set; }
    public UiStyle? FocusStyle { get; set; }
    public IReadOnlyDictionary<string, string> Props { get; set; } = EmptyProps;
    public List<UiNode> Children { get; } = [];
    public int? SourceLine { get; set; }

    // Retained interactive & scroll state across reconciliations
    public bool IsHovered { get; set; }
    public bool IsPressed { get; set; }
    public bool IsFocused { get; set; }
    public int CaretIndex { get; set; }
    public float ScrollOffsetY { get; set; }
    public float ScrollContentHeight { get; set; }

    // Computed layout geometry
    public Size DesiredSize { get; set; }
    public Rect Bounds { get; set; }

    public bool IsFocusable => Type.Equals("TextInput", StringComparison.OrdinalIgnoreCase);

    public bool IsScrollable => Type.Equals("ScrollView", StringComparison.OrdinalIgnoreCase);

    public bool IsInteractive =>
        !string.IsNullOrEmpty(OnClick) ||
        Type.Equals("Button", StringComparison.OrdinalIgnoreCase) ||
        IsFocusable;

    public float MaxScrollY
    {
        get
        {
            var pad = Style.Padding ?? Thickness.Zero;
            var viewportH = MathF.Max(0, Bounds.Height - pad.Vertical);
            return MathF.Max(0, ScrollContentHeight - viewportH);
        }
    }

    public UiStyle ResolveEffectiveStyle()
    {
        var effective = Style;
        if (IsHovered && HoverStyle is not null)
            effective = effective.Merge(HoverStyle);
        if (IsFocused && FocusStyle is not null)
            effective = effective.Merge(FocusStyle);
        if (IsPressed && PressedStyle is not null)
            effective = effective.Merge(PressedStyle);
        return effective;
    }

    private static readonly IReadOnlyDictionary<string, object?> EmptyScope =
        new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, string> EmptyProps =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
