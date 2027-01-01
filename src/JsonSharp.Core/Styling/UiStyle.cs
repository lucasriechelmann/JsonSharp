namespace JsonSharp.Core.Styling;

public sealed record UiStyle
{
    public static readonly UiStyle Empty = new();

    public Length? Width { get; init; }
    public Length? Height { get; init; }
    public float? MinWidth { get; init; }
    public float? MinHeight { get; init; }
    public float? MaxWidth { get; init; }
    public float? MaxHeight { get; init; }
    public float? Flex { get; init; }

    public Thickness? Padding { get; init; }
    public Thickness? Margin { get; init; }
    public float? Gap { get; init; }

    public AlignItems? Align { get; init; }
    public JustifyContent? Justify { get; init; }

    public UiColor? Background { get; init; }
    public UiColor? Color { get; init; }
    public UiColor? BorderColor { get; init; }
    public float? BorderWidth { get; init; }
    public float? BorderRadius { get; init; }

    public float? FontSize { get; init; }
    public FontWeight? FontWeight { get; init; }
    public TextAlign? TextAlign { get; init; }
    public string? FontFamily { get; init; }
    public float? Opacity { get; init; }
    public float? Scale { get; init; }
    public float? Rotate { get; init; }
    public float? TranslateX { get; init; }
    public float? TranslateY { get; init; }
    public BoxShadow? Shadow { get; init; }
    public IReadOnlyDictionary<string, float>? Transitions { get; init; }
    public KeyframeAnimation? Animation { get; init; }

    public UiStyle Merge(UiStyle? overlay)
    {
        if (overlay is null || ReferenceEquals(overlay, Empty))
            return this;

        return new UiStyle
        {
            Width = overlay.Width ?? Width,
            Height = overlay.Height ?? Height,
            MinWidth = overlay.MinWidth ?? MinWidth,
            MinHeight = overlay.MinHeight ?? MinHeight,
            MaxWidth = overlay.MaxWidth ?? MaxWidth,
            MaxHeight = overlay.MaxHeight ?? MaxHeight,
            Flex = overlay.Flex ?? Flex,
            Padding = overlay.Padding ?? Padding,
            Margin = overlay.Margin ?? Margin,
            Gap = overlay.Gap ?? Gap,
            Align = overlay.Align ?? Align,
            Justify = overlay.Justify ?? Justify,
            Background = overlay.Background ?? Background,
            Color = overlay.Color ?? Color,
            BorderColor = overlay.BorderColor ?? BorderColor,
            BorderWidth = overlay.BorderWidth ?? BorderWidth,
            BorderRadius = overlay.BorderRadius ?? BorderRadius,
            FontSize = overlay.FontSize ?? FontSize,
            FontWeight = overlay.FontWeight ?? FontWeight,
            TextAlign = overlay.TextAlign ?? TextAlign,
            FontFamily = overlay.FontFamily ?? FontFamily,
            Opacity = overlay.Opacity ?? Opacity,
            Scale = overlay.Scale ?? Scale,
            Rotate = overlay.Rotate ?? Rotate,
            TranslateX = overlay.TranslateX ?? TranslateX,
            TranslateY = overlay.TranslateY ?? TranslateY,
            Shadow = overlay.Shadow ?? Shadow,
            Transitions = overlay.Transitions ?? Transitions,
            Animation = overlay.Animation ?? Animation,
        };
    }

    public bool LayoutEquals(UiStyle other) =>
        Width == other.Width &&
        Height == other.Height &&
        MinWidth == other.MinWidth &&
        MinHeight == other.MinHeight &&
        MaxWidth == other.MaxWidth &&
        MaxHeight == other.MaxHeight &&
        Flex == other.Flex &&
        Padding == other.Padding &&
        Margin == other.Margin &&
        Gap == other.Gap &&
        Align == other.Align &&
        Justify == other.Justify &&
        FontSize == other.FontSize &&
        FontWeight == other.FontWeight &&
        FontFamily == other.FontFamily;
}
