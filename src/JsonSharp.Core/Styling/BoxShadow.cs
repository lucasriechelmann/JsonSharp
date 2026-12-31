using System.Globalization;

namespace JsonSharp.Core.Styling;

public readonly record struct BoxShadow(float OffsetX, float OffsetY, float Blur, UiColor Color)
{
    public static bool TryParse(string? raw, UiTheme? theme, out BoxShadow shadow)
    {
        shadow = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 4)
            return false;

        if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
            !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ||
            !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var blur))
            return false;

        var colorStr = theme is not null ? theme.ResolveToken(parts[3]) : parts[3];
        if (!UiColor.TryParse(colorStr, out var color))
            return false;

        shadow = new BoxShadow(x, y, blur, color);
        return true;
    }
}
