using JsonSharp.Core.Layout;

namespace JsonSharp.Core.Markup;

public sealed record ContextMenuItem(
    string Label,
    string? OnClick = null,
    bool Danger = false,
    bool Separator = false,
    Action? CompiledOnClick = null,
    Func<Task>? CompiledOnClickAsync = null);

public sealed class ActiveContextMenu
{
    public required UiNode OwnerNode { get; init; }
    public required IReadOnlyList<ContextMenuItem> Items { get; init; }
    public float AnchorX { get; init; }
    public float AnchorY { get; init; }
    public Rect PopupBounds { get; set; }
    public int HoveredIndex { get; set; } = -1;
}

public sealed class ActiveDragState
{
    public required UiNode SourceNode { get; init; }
    public required string Payload { get; init; }
    public required string PreviewLabel { get; init; }
    public float CursorX { get; set; }
    public float CursorY { get; set; }
    public UiNode? HoveredDropTarget { get; set; }
}

public sealed class ActiveTooltipState
{
    public required string Text { get; init; }
    public float AnchorX { get; init; }
    public float AnchorY { get; init; }
}

public static class ShortcutNormalizer
{
    public static string Normalize(string chord)
    {
        if (string.IsNullOrWhiteSpace(chord))
            return string.Empty;

        bool ctrl = false, shift = false, alt = false;
        string? key = null;

        foreach (var rawPart in chord.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var p = rawPart.ToLowerInvariant();
            switch (p)
            {
                case "ctrl":
                case "control":
                case "cmd":
                case "meta":
                    ctrl = true;
                    break;
                case "shift":
                    shift = true;
                    break;
                case "alt":
                case "option":
                    alt = true;
                    break;
                default:
                    key = NormalizeKeyToken(p);
                    break;
            }
        }

        if (string.IsNullOrEmpty(key))
            return string.Empty;

        var parts = new List<string>(4);
        if (ctrl) parts.Add("Ctrl");
        if (shift) parts.Add("Shift");
        if (alt) parts.Add("Alt");
        parts.Add(key);
        return string.Join('+', parts);
    }

    private static string NormalizeKeyToken(string token) => token switch
    {
        "esc" or "escape" => "Escape",
        "enter" or "return" => "Enter",
        "space" or "spacebar" => "Space",
        "tab" => "Tab",
        "backspace" => "Backspace",
        "del" or "delete" => "Delete",
        "up" or "arrowup" => "Up",
        "down" or "arrowdown" => "Down",
        "left" or "arrowleft" => "Left",
        "right" or "arrowright" => "Right",
        "slash" or "/" => "/",
        _ when token.Length == 1 => token.ToUpperInvariant(),
        _ when token.StartsWith("f", StringComparison.Ordinal) && int.TryParse(token[1..], out _) => token.ToUpperInvariant(),
        _ => char.ToUpperInvariant(token[0]) + token[1..]
    };
}
