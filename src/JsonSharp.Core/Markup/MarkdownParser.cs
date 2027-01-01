using System.Text;

namespace JsonSharp.Core.Markup;

public enum MarkdownBlockKind
{
    Paragraph,
    Heading,
    BulletItem,
    NumberedItem,
    BlockQuote,
    CodeBlock,
    HorizontalRule
}

public sealed record MarkdownSpan(
    string Text,
    bool Bold = false,
    bool Italic = false,
    bool Code = false,
    string? LinkUrl = null);

public sealed record MarkdownBlock(
    MarkdownBlockKind Kind,
    IReadOnlyList<MarkdownSpan> Spans,
    int Level = 0,
    string? Meta = null);

/// <summary>
/// Fast, zero-dependency, AOT-safe Markdown parser supporting headings, bold/italic,
/// inline code, links, bullet/numbered lists, blockquotes, horizontal rules, and fenced code blocks.
/// </summary>
public static class MarkdownParser
{
    public static IReadOnlyList<MarkdownBlock> Parse(string? markdown)
    {
        if (string.IsNullOrEmpty(markdown))
            return [];

        var blocks = new List<MarkdownBlock>();
        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        int i = 0;

        while (i < lines.Length)
        {
            var raw = lines[i];
            var trimmed = raw.Trim();

            if (trimmed.Length == 0)
            {
                i++;
                continue;
            }

            // Fenced code block ```lang
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                var lang = trimmed.Length > 3 ? trimmed[3..].Trim() : string.Empty;
                var codeSb = new StringBuilder();
                i++;
                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    if (codeSb.Length > 0) codeSb.Append('\n');
                    codeSb.Append(lines[i]);
                    i++;
                }
                if (i < lines.Length) i++; // skip closing fence
                blocks.Add(new MarkdownBlock(MarkdownBlockKind.CodeBlock, [new MarkdownSpan(codeSb.ToString(), Code: true)], Meta: lang));
                continue;
            }

            // Horizontal rule --- or ***
            if (trimmed is "---" or "***" or "___")
            {
                blocks.Add(new MarkdownBlock(MarkdownBlockKind.HorizontalRule, []));
                i++;
                continue;
            }

            // Heading #, ##, ###
            if (trimmed.StartsWith('#'))
            {
                int level = 0;
                while (level < trimmed.Length && level < 4 && trimmed[level] == '#') level++;
                if (level < trimmed.Length && trimmed[level] == ' ')
                {
                    var headingText = trimmed[(level + 1)..].Trim();
                    blocks.Add(new MarkdownBlock(MarkdownBlockKind.Heading, ParseInlines(headingText), Level: Math.Clamp(level, 1, 3)));
                    i++;
                    continue;
                }
            }

            // Blockquote >
            if (trimmed.StartsWith('>'))
            {
                var quoteText = trimmed.Length > 1 && trimmed[1] == ' ' ? trimmed[2..].Trim() : trimmed[1..].Trim();
                blocks.Add(new MarkdownBlock(MarkdownBlockKind.BlockQuote, ParseInlines(quoteText)));
                i++;
                continue;
            }

            // Bullet list - / * / +
            if (trimmed.Length >= 2 && (trimmed[0] is '-' or '*' or '+') && trimmed[1] == ' ')
            {
                blocks.Add(new MarkdownBlock(MarkdownBlockKind.BulletItem, ParseInlines(trimmed[2..].Trim())));
                i++;
                continue;
            }

            // Numbered list 1. 2.
            var dotIdx = trimmed.IndexOf(". ", StringComparison.Ordinal);
            if (dotIdx is > 0 and <= 3 && trimmed[..dotIdx].All(char.IsDigit))
            {
                var num = trimmed[..dotIdx];
                blocks.Add(new MarkdownBlock(MarkdownBlockKind.NumberedItem, ParseInlines(trimmed[(dotIdx + 2)..].Trim()), Meta: num));
                i++;
                continue;
            }

            // Paragraph (merge consecutive plain lines)
            var paraSb = new StringBuilder(trimmed);
            i++;
            while (i < lines.Length)
            {
                var next = lines[i].Trim();
                if (next.Length == 0 ||
                    next.StartsWith('#') ||
                    next.StartsWith('>') ||
                    next.StartsWith("```", StringComparison.Ordinal) ||
                    next is "---" or "***" or "___" ||
                    (next.Length >= 2 && (next[0] is '-' or '*' or '+') && next[1] == ' '))
                    break;

                paraSb.Append(' ').Append(next);
                i++;
            }

            blocks.Add(new MarkdownBlock(MarkdownBlockKind.Paragraph, ParseInlines(paraSb.ToString())));
        }

        return blocks;
    }

    public static IReadOnlyList<MarkdownSpan> ParseInlines(string text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var spans = new List<MarkdownSpan>();
        var buf = new StringBuilder();
        int i = 0;

        void Flush()
        {
            if (buf.Length > 0)
            {
                spans.Add(new MarkdownSpan(buf.ToString()));
                buf.Clear();
            }
        }

        while (i < text.Length)
        {
            // Inline code `...`
            if (text[i] == '`')
            {
                var close = text.IndexOf('`', i + 1);
                if (close > i + 1)
                {
                    Flush();
                    spans.Add(new MarkdownSpan(text[(i + 1)..close], Code: true));
                    i = close + 1;
                    continue;
                }
            }

            // Bold **...**
            if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
            {
                var close = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                if (close > i + 2)
                {
                    Flush();
                    spans.Add(new MarkdownSpan(text[(i + 2)..close], Bold: true));
                    i = close + 2;
                    continue;
                }
            }

            // Italic *...*
            if (text[i] == '*')
            {
                var close = text.IndexOf('*', i + 1);
                if (close > i + 1)
                {
                    Flush();
                    spans.Add(new MarkdownSpan(text[(i + 1)..close], Italic: true));
                    i = close + 1;
                    continue;
                }
            }

            // Link [label](url)
            if (text[i] == '[')
            {
                var closeBracket = text.IndexOf(']', i + 1);
                if (closeBracket > i + 1 && closeBracket + 1 < text.Length && text[closeBracket + 1] == '(')
                {
                    var closeParen = text.IndexOf(')', closeBracket + 2);
                    if (closeParen > closeBracket + 2)
                    {
                        Flush();
                        var label = text[(i + 1)..closeBracket];
                        var url = text[(closeBracket + 2)..closeParen];
                        spans.Add(new MarkdownSpan(label, LinkUrl: url));
                        i = closeParen + 1;
                        continue;
                    }
                }
            }

            buf.Append(text[i]);
            i++;
        }

        Flush();
        return spans;
    }
}
