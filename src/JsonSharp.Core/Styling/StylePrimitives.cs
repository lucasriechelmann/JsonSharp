using System.Globalization;

namespace JsonSharp.Core.Styling;

public readonly record struct UiColor(byte R, byte G, byte B, byte A = 255)
{
    public static readonly UiColor Transparent = new(0, 0, 0, 0);
    public static readonly UiColor Black = new(0, 0, 0, 255);
    public static readonly UiColor White = new(255, 255, 255, 255);

    public static bool TryParse(string? value, out UiColor color)
    {
        color = Transparent;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var s = value.Trim();

        switch (s.ToLowerInvariant())
        {
            case "transparent": color = Transparent; return true;
            case "black": color = Black; return true;
            case "white": color = White; return true;
            case "red": color = new(239, 68, 68); return true;
            case "green": color = new(34, 197, 94); return true;
            case "blue": color = new(59, 130, 246); return true;
            case "yellow": color = new(234, 179, 8); return true;
            case "gray":
            case "grey": color = new(156, 163, 175); return true;
        }

        if (s.StartsWith('#'))
        {
            var hex = s.AsSpan(1);
            if (hex.Length == 3 &&
                TryParseNibble(hex[0], out var r3) &&
                TryParseNibble(hex[1], out var g3) &&
                TryParseNibble(hex[2], out var b3))
            {
                color = new((byte)(r3 * 17), (byte)(g3 * 17), (byte)(b3 * 17), 255);
                return true;
            }

            if (hex.Length == 4 &&
                TryParseNibble(hex[0], out var r4) &&
                TryParseNibble(hex[1], out var g4) &&
                TryParseNibble(hex[2], out var b4) &&
                TryParseNibble(hex[3], out var a4))
            {
                color = new((byte)(r4 * 17), (byte)(g4 * 17), (byte)(b4 * 17), (byte)(a4 * 17));
                return true;
            }

            if (hex.Length == 6 &&
                byte.TryParse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r6) &&
                byte.TryParse(hex[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g6) &&
                byte.TryParse(hex[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b6))
            {
                color = new(r6, g6, b6, 255);
                return true;
            }

            if (hex.Length == 8 &&
                byte.TryParse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r8) &&
                byte.TryParse(hex[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g8) &&
                byte.TryParse(hex[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b8) &&
                byte.TryParse(hex[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var a8))
            {
                color = new(r8, g8, b8, a8);
                return true;
            }
        }

        return false;
    }

    public static UiColor Parse(string value)
    {
        if (TryParse(value, out var c))
            return c;
        throw new FormatException($"Invalid color value '{value}'. Expected hex (#RGB, #RGBA, #RRGGBB, #RRGGBBAA) or named color.");
    }

    public UiColor WithAlpha(float opacity)
    {
        var clamped = Math.Clamp(opacity, 0f, 1f);
        return new(R, G, B, (byte)MathF.Round(A * clamped));
    }

    private static bool TryParseNibble(char c, out byte value)
    {
        if (c is >= '0' and <= '9') { value = (byte)(c - '0'); return true; }
        if (c is >= 'a' and <= 'f') { value = (byte)(c - 'a' + 10); return true; }
        if (c is >= 'A' and <= 'F') { value = (byte)(c - 'A' + 10); return true; }
        value = 0;
        return false;
    }
}

public readonly record struct Thickness(float Left, float Top, float Right, float Bottom)
{
    public static readonly Thickness Zero = new(0, 0, 0, 0);

    public Thickness(float uniform) : this(uniform, uniform, uniform, uniform) { }
    public Thickness(float vertical, float horizontal) : this(horizontal, vertical, horizontal, vertical) { }

    public float Horizontal => Left + Right;
    public float Vertical => Top + Bottom;
}

public enum LengthUnit
{
    Auto,
    Pixels,
    Percent
}

public readonly record struct Length(float Value, LengthUnit Unit)
{
    public static readonly Length Auto = new(0, LengthUnit.Auto);
    public static Length Px(float px) => new(px, LengthUnit.Pixels);
    public static Length Pct(float pct) => new(pct, LengthUnit.Percent);

    public bool IsAuto => Unit == LengthUnit.Auto;

    public float Resolve(float referenceSize, float fallback = 0f) => Unit switch
    {
        LengthUnit.Pixels => Value,
        LengthUnit.Percent => float.IsFinite(referenceSize) ? referenceSize * (Value / 100f) : fallback,
        _ => fallback
    };

    public static bool TryParse(string? raw, out Length result)
    {
        result = Auto;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var s = raw.Trim();
        if (s.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            result = Auto;
            return true;
        }

        if (s.EndsWith('%') &&
            float.TryParse(s[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
        {
            result = Pct(pct);
            return true;
        }

        if (s.EndsWith("px", StringComparison.OrdinalIgnoreCase))
        {
            s = s[..^2];
        }

        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var px))
        {
            result = Px(px);
            return true;
        }

        return false;
    }
}

public enum AlignItems
{
    Start,
    Center,
    End,
    Stretch
}

public enum JustifyContent
{
    Start,
    Center,
    End,
    SpaceBetween,
    SpaceAround,
    SpaceEvenly
}

public enum FontWeight
{
    Normal,
    Medium,
    SemiBold,
    Bold
}

public enum TextAlign
{
    Left,
    Center,
    Right
}
