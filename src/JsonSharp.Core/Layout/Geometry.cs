using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Layout;

public readonly record struct Size(float Width, float Height)
{
    public static readonly Size Zero = new(0, 0);
}

public readonly record struct Point(float X, float Y);

public readonly record struct Rect(float X, float Y, float Width, float Height)
{
    public static readonly Rect Empty = new(0, 0, 0, 0);

    public float Right => X + Width;
    public float Bottom => Y + Height;

    public bool Contains(float px, float py) =>
        px >= X && px <= X + Width && py >= Y && py <= Y + Height;
}

public interface ITextMeasurer
{
    Size MeasureText(string text, float fontSize, FontWeight fontWeight, string? fontFamily, float maxWidth);
}

public sealed class FallbackTextMeasurer : ITextMeasurer
{
    public static readonly FallbackTextMeasurer Instance = new();

    public Size MeasureText(string text, float fontSize, FontWeight fontWeight, string? fontFamily, float maxWidth)
    {
        if (string.IsNullOrEmpty(text))
            return new Size(0, fontSize * 1.25f);

        var charWidth = fontSize * 0.6f;
        var lineHeight = fontSize * 1.25f;
        var rawLines = text.Split('\n');
        float maxW = 0;
        int totalLines = 0;

        foreach (var line in rawLines)
        {
            var lineW = line.Length * charWidth;
            if (float.IsFinite(maxWidth) && maxWidth > charWidth && lineW > maxWidth)
            {
                var charsPerLine = Math.Max(1, (int)(maxWidth / charWidth));
                var wrapped = (int)MathF.Ceiling(line.Length / (float)charsPerLine);
                totalLines += wrapped;
                maxW = MathF.Max(maxW, MathF.Min(lineW, maxWidth));
            }
            else
            {
                totalLines += 1;
                maxW = MathF.Max(maxW, lineW);
            }
        }

        return new Size(maxW, totalLines * lineHeight);
    }
}
