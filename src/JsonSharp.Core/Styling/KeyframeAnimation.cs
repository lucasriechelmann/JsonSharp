using System.Globalization;

namespace JsonSharp.Core.Styling;

public sealed record KeyframeAnimation(
    string Name,
    float DurationMs = 600f,
    bool Loop = false,
    string Easing = "easeOut")
{
    public static KeyframeAnimation? ParseOrNull(string? raw) =>
        TryParse(raw, out var anim) ? anim : null;

    public static bool TryParse(string? raw, out KeyframeAnimation? animation)
    {
        animation = null;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return false;

        var name = parts[0];
        if (name.Equals("none", StringComparison.OrdinalIgnoreCase))
            return false;

        var lower = name.ToLowerInvariant();
        bool defaultLoop = lower is "spin" or "pulse" or "bounce";
        float duration = lower switch
        {
            "spin" => 900f,
            "pulse" => 1400f,
            "bounce" => 700f,
            "fadein" => 220f,
            "scalein" => 200f,
            "slideup" => 240f,
            _ => 600f
        };
        bool loop = defaultLoop;
        string easing = lower == "spin" ? "linear" : "easeOut";

        for (int i = 1; i < parts.Length; i++)
        {
            var tok = parts[i].ToLowerInvariant();
            if (tok is "loop" or "infinite")
                loop = true;
            else if (tok is "once" or "oneshot")
                loop = false;
            else if (tok is "linear" or "easein" or "easeout" or "easeinout")
                easing = tok;
            else if (tok.EndsWith("ms", StringComparison.Ordinal) &&
                     float.TryParse(tok[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms))
                duration = MathF.Max(16f, ms);
            else if (tok.EndsWith("s", StringComparison.Ordinal) &&
                     float.TryParse(tok[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var s))
                duration = MathF.Max(16f, s * 1000f);
            else if (float.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out var rawMs))
                duration = MathF.Max(16f, rawMs);
        }

        animation = new KeyframeAnimation(name, duration, loop, easing);
        return true;
    }

    public UiStyle ApplyAt(UiStyle baseStyle, float normalizedProgress)
    {
        var t = Math.Clamp(normalizedProgress, 0f, 1f);
        var e = ApplyEasing(t, Easing);

        switch (Name.ToLowerInvariant())
        {
            case "spin":
                return baseStyle with { Rotate = (baseStyle.Rotate ?? 0f) + t * 360f };

            case "pulse":
                var wave = 0.5f - 0.5f * MathF.Cos(t * MathF.PI * 2f);
                return baseStyle with
                {
                    Opacity = (baseStyle.Opacity ?? 1f) * (1f - 0.5f * wave),
                    Scale = (baseStyle.Scale ?? 1f) * (1f + 0.05f * wave)
                };

            case "bounce":
                var hop = MathF.Sin(t * MathF.PI);
                return baseStyle with
                {
                    TranslateY = (baseStyle.TranslateY ?? 0f) - 6f * hop
                };

            case "fadein":
                return baseStyle with
                {
                    Opacity = (baseStyle.Opacity ?? 1f) * e
                };

            case "scalein":
                return baseStyle with
                {
                    Opacity = (baseStyle.Opacity ?? 1f) * e,
                    Scale = (baseStyle.Scale ?? 1f) * (0.92f + 0.08f * e),
                    TranslateY = (baseStyle.TranslateY ?? 0f) + (1f - e) * 8f
                };

            case "slideup":
                return baseStyle with
                {
                    Opacity = (baseStyle.Opacity ?? 1f) * e,
                    TranslateY = (baseStyle.TranslateY ?? 0f) + (1f - e) * 16f
                };

            default:
                return baseStyle;
        }
    }

    private static float ApplyEasing(float t, string easing) => easing.ToLowerInvariant() switch
    {
        "linear" => t,
        "easein" => t * t * t,
        "easeinout" => t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) / 2f,
        _ => 1f - MathF.Pow(1f - t, 3f) // cubic easeOut
    };
}
