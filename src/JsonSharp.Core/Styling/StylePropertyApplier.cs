using System.Globalization;

namespace JsonSharp.Core.Styling;

/// <summary>
/// Shared parser for converting dynamic string values (after {{expr}} evaluation)
/// into typed UiStyle properties.
/// </summary>
public static class StylePropertyApplier
{
    public static UiStyle Apply(UiStyle style, string propertyName, string rawValue, UiTheme? theme = null)
    {
        var value = theme is not null ? theme.ResolveToken(rawValue.Trim()) : rawValue.Trim();
        switch (propertyName.ToLowerInvariant())
        {
            case "width":
                return Length.TryParse(value, out var w) ? style with { Width = w } : style;
            case "height":
                return Length.TryParse(value, out var h) ? style with { Height = h } : style;
            case "minwidth":
                return TryFloat(value, out var minW) ? style with { MinWidth = minW } : style;
            case "minheight":
                return TryFloat(value, out var minH) ? style with { MinHeight = minH } : style;
            case "maxwidth":
                return TryFloat(value, out var maxW) ? style with { MaxWidth = maxW } : style;
            case "maxheight":
                return TryFloat(value, out var maxH) ? style with { MaxHeight = maxH } : style;
            case "flex":
                return TryFloat(value, out var flex) ? style with { Flex = flex } : style;
            case "gap":
                return TryFloat(value, out var gap) ? style with { Gap = gap } : style;
            case "padding":
                return TryThickness(value, out var pad) ? style with { Padding = pad } : style;
            case "margin":
                return TryThickness(value, out var mar) ? style with { Margin = mar } : style;
            case "align":
                return style with { Align = ParseAlign(value) };
            case "justify":
                return style with { Justify = ParseJustify(value) };
            case "background":
            case "backgroundcolor":
                return UiColor.TryParse(value, out var bg) ? style with { Background = bg } : style;
            case "color":
                return UiColor.TryParse(value, out var fg) ? style with { Color = fg } : style;
            case "bordercolor":
                return UiColor.TryParse(value, out var bc) ? style with { BorderColor = bc } : style;
            case "borderwidth":
                return TryFloat(value, out var bw) ? style with { BorderWidth = bw } : style;
            case "borderradius":
                return TryFloat(value, out var br) ? style with { BorderRadius = br } : style;
            case "fontsize":
                return TryFloat(value, out var fs) ? style with { FontSize = fs } : style;
            case "fontweight":
                return style with { FontWeight = ParseFontWeight(value) };
            case "textalign":
                return style with { TextAlign = ParseTextAlign(value) };
            case "fontfamily":
                return style with { FontFamily = value };
            case "opacity":
                return TryFloat(value, out var op) ? style with { Opacity = op } : style;
            case "scale":
                return TryFloat(value, out var sc) ? style with { Scale = sc } : style;
            case "rotate":
                return TryFloat(value.TrimEnd('d', 'e', 'g'), out var rot) ? style with { Rotate = rot } : style;
            case "translatex":
                return TryFloat(value, out var tx) ? style with { TranslateX = tx } : style;
            case "translatey":
                return TryFloat(value, out var ty) ? style with { TranslateY = ty } : style;
            case "animation":
                return KeyframeAnimation.TryParse(value, out var anim) ? style with { Animation = anim } : style with { Animation = null };
            case "shadow":
            case "boxshadow":
                return BoxShadow.TryParse(value, theme, out var sh) ? style with { Shadow = sh } : style;
            default:
                return style;
        }
    }

    private static bool TryFloat(string s, out float value)
    {
        if (s.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            s = s[..^2];
        return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryThickness(string s, out Thickness thickness)
    {
        var parts = s.Trim('[', ']').Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var nums = new List<float>(parts.Length);
        foreach (var p in parts)
        {
            if (!TryFloat(p, out var n))
            {
                thickness = Thickness.Zero;
                return false;
            }
            nums.Add(n);
        }

        if (nums.Count == 1) { thickness = new Thickness(nums[0]); return true; }
        if (nums.Count == 2) { thickness = new Thickness(nums[0], nums[1]); return true; }
        if (nums.Count == 4) { thickness = new Thickness(nums[0], nums[1], nums[2], nums[3]); return true; }
        thickness = Thickness.Zero;
        return false;
    }

    private static AlignItems ParseAlign(string s) => s.ToLowerInvariant() switch
    {
        "center" => AlignItems.Center,
        "end" or "flex-end" => AlignItems.End,
        "stretch" => AlignItems.Stretch,
        _ => AlignItems.Start
    };

    private static JustifyContent ParseJustify(string s) => s.ToLowerInvariant() switch
    {
        "center" => JustifyContent.Center,
        "end" or "flex-end" => JustifyContent.End,
        "space-between" or "spacebetween" => JustifyContent.SpaceBetween,
        "space-around" or "spacearound" => JustifyContent.SpaceAround,
        "space-evenly" or "spaceevenly" => JustifyContent.SpaceEvenly,
        _ => JustifyContent.Start
    };

    private static FontWeight ParseFontWeight(string s) => s.ToLowerInvariant() switch
    {
        "medium" or "500" => FontWeight.Medium,
        "semibold" or "600" => FontWeight.SemiBold,
        "bold" or "700" => FontWeight.Bold,
        _ => FontWeight.Normal
    };

    private static TextAlign ParseTextAlign(string s) => s.ToLowerInvariant() switch
    {
        "center" => TextAlign.Center,
        "right" => TextAlign.Right,
        _ => TextAlign.Left
    };
}
