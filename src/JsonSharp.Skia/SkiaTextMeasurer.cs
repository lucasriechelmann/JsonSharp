using System.Collections.Concurrent;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Styling;
using SkiaSharp;

namespace JsonSharp.Skia;

public sealed class SkiaTextMeasurer : ITextMeasurer, IDisposable
{
    private readonly ConcurrentDictionary<(string? Family, FontWeight Weight), SKTypeface> _typefaces = new();

    public SKTypeface GetTypeface(string? family, FontWeight weight)
    {
        return _typefaces.GetOrAdd((family, weight), static key =>
        {
            var skWeight = key.Weight switch
            {
                FontWeight.Medium => SKFontStyleWeight.Medium,
                FontWeight.SemiBold => SKFontStyleWeight.SemiBold,
                FontWeight.Bold => SKFontStyleWeight.Bold,
                _ => SKFontStyleWeight.Normal
            };
            var style = new SKFontStyle(skWeight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);

            if (!string.IsNullOrWhiteSpace(key.Family))
            {
                var matched = SKTypeface.FromFamilyName(key.Family, style);
                if (matched is not null)
                    return matched;
            }

            return SKTypeface.FromFamilyName(null, style) ?? SKTypeface.Default;
        });
    }

    public SKFont CreateFont(float fontSize, FontWeight weight, string? family, string? sampleText = null)
    {
        var tf = GetTypeface(family, weight);
        var font = new SKFont(tf, fontSize)
        {
            Subpixel = true,
            Edging = SKFontEdging.Antialias
        };

        if (!string.IsNullOrEmpty(sampleText) && !font.ContainsGlyphs(sampleText))
        {
            var skWeight = weight switch
            {
                FontWeight.Medium => SKFontStyleWeight.Medium,
                FontWeight.SemiBold => SKFontStyleWeight.SemiBold,
                FontWeight.Bold => SKFontStyleWeight.Bold,
                _ => SKFontStyleWeight.Normal
            };
            var style = new SKFontStyle(skWeight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);

            foreach (var rune in sampleText.EnumerateRunes())
            {
                if (font.GetGlyph(rune.Value) != 0)
                    continue;

                var fallback = SKFontManager.Default.MatchCharacter(null, style, null, rune.Value);
                if (fallback is not null)
                {
                    font.Dispose();
                    font = new SKFont(fallback, fontSize)
                    {
                        Subpixel = true,
                        Edging = SKFontEdging.Antialias
                    };
                    break;
                }
            }
        }

        return font;
    }

    public Size MeasureText(string text, float fontSize, FontWeight fontWeight, string? fontFamily, float maxWidth)
    {
        using var font = CreateFont(fontSize, fontWeight, fontFamily, text);
        var lineHeight = GetLineHeight(font, fontSize);

        if (string.IsNullOrEmpty(text))
            return new Size(0, lineHeight);

        var lines = WrapLines(text, font, maxWidth);
        float maxW = 0f;
        foreach (var line in lines)
        {
            var w = font.MeasureText(line);
            if (w > maxW) maxW = w;
        }

        return new Size(MathF.Ceiling(maxW), MathF.Ceiling(lines.Count * lineHeight));
    }

    public int GetCaretIndexAtX(string text, float localX, float fontSize, FontWeight fontWeight, string? fontFamily)
    {
        if (string.IsNullOrEmpty(text) || localX <= 0f)
            return 0;

        using var font = CreateFont(fontSize, fontWeight, fontFamily, text);
        float prevW = 0f;
        for (int i = 1; i <= text.Length; i++)
        {
            var curW = font.MeasureText(text[..i]);
            var mid = (prevW + curW) * 0.5f;
            if (localX < mid)
                return i - 1;
            prevW = curW;
        }
        return text.Length;
    }

    public static float GetLineHeight(SKFont font, float fontSize)
    {
        var metrics = font.Metrics;
        var natural = metrics.Descent - metrics.Ascent + metrics.Leading;
        return MathF.Max(natural, fontSize * 1.25f);
    }

    public static List<string> WrapLines(string text, SKFont font, float maxWidth)
    {
        var result = new List<string>();
        var paragraphs = text.Replace("\r\n", "\n").Split('\n');
        var wrapEnabled = float.IsFinite(maxWidth) && maxWidth > 1f;

        foreach (var para in paragraphs)
        {
            if (!wrapEnabled || string.IsNullOrEmpty(para) || font.MeasureText(para) <= maxWidth)
            {
                result.Add(para);
                continue;
            }

            var words = para.Split(' ');
            var current = string.Empty;

            foreach (var word in words)
            {
                var candidate = string.IsNullOrEmpty(current) ? word : $"{current} {word}";
                if (font.MeasureText(candidate) <= maxWidth)
                {
                    current = candidate;
                }
                else
                {
                    if (!string.IsNullOrEmpty(current))
                        result.Add(current);
                    current = word;
                }
            }

            if (!string.IsNullOrEmpty(current))
                result.Add(current);
        }

        if (result.Count == 0)
            result.Add(string.Empty);

        return result;
    }

    public void Dispose()
    {
        foreach (var tf in _typefaces.Values)
            tf.Dispose();
        _typefaces.Clear();
    }
}
