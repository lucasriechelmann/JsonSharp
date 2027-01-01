using System.Text.Json;

namespace JsonSharp.Core.Styling;

public sealed class UiTheme
{
    private readonly Dictionary<string, Dictionary<string, string>> _palettes = new(StringComparer.OrdinalIgnoreCase);

    public string ActivePalette { get; set; } = "dark";

    public static UiTheme CreateDefault()
    {
        var theme = new UiTheme();
        theme.SetPalette("dark", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bg"] = "#181825",
            ["surface"] = "#1E1E2E",
            ["surfaceAlt"] = "#313244",
            ["surfaceHover"] = "#45475A",
            ["surfacePressed"] = "#585B70",
            ["border"] = "#313244",
            ["borderDone"] = "#2A3F32",
            ["text"] = "#CDD6F4",
            ["muted"] = "#A6ADC8",
            ["subtle"] = "#6C7086",
            ["accent"] = "#89B4FA",
            ["accentHover"] = "#B4BEFE",
            ["accentPressed"] = "#74C7EC",
            ["accentText"] = "#11111B",
            ["purple"] = "#CBA6F7",
            ["success"] = "#A6E3A1",
            ["warning"] = "#F9E2AF",
            ["danger"] = "#F38BA8",
            ["shadow"] = "#00000055"
        });

        theme.SetPalette("light", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bg"] = "#EFF1F5",
            ["surface"] = "#FFFFFF",
            ["surfaceAlt"] = "#E6E9EF",
            ["surfaceHover"] = "#DCE0E8",
            ["surfacePressed"] = "#CCD0DA",
            ["border"] = "#CCD0DA",
            ["borderDone"] = "#A6D189",
            ["text"] = "#4C4F69",
            ["muted"] = "#6C6F85",
            ["subtle"] = "#8C8FA1",
            ["accent"] = "#1E66F5",
            ["accentHover"] = "#407CF7",
            ["accentPressed"] = "#1754CC",
            ["accentText"] = "#FFFFFF",
            ["purple"] = "#8839EF",
            ["success"] = "#40A02B",
            ["warning"] = "#DF8E1D",
            ["danger"] = "#D20F39",
            ["shadow"] = "#4C4F6922"
        });

        return theme;
    }

    public static UiTheme LoadFromJson(string json, string? activePalette = null)
    {
        var theme = CreateDefault();
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        foreach (var paletteProp in doc.RootElement.EnumerateObject())
        {
            if (paletteProp.Name.StartsWith('$')) continue;
            if (paletteProp.Value.ValueKind != JsonValueKind.Object) continue;

            var tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var tok in paletteProp.Value.EnumerateObject())
            {
                if (tok.Value.ValueKind == JsonValueKind.String)
                    tokens[tok.Name] = tok.Value.GetString() ?? string.Empty;
            }
            theme.SetPalette(paletteProp.Name, tokens);
        }

        if (!string.IsNullOrWhiteSpace(activePalette))
            theme.ActivePalette = activePalette;

        return theme;
    }

    public static UiTheme LoadFromFile(string path, string? activePalette = null) =>
        LoadFromJson(File.ReadAllText(path), activePalette);

    public void SetPalette(string name, Dictionary<string, string> tokens)
    {
        if (!_palettes.TryGetValue(name, out var existing))
        {
            _palettes[name] = new Dictionary<string, string>(tokens, StringComparer.OrdinalIgnoreCase);
            return;
        }

        foreach (var kv in tokens)
            existing[kv.Key] = kv.Value;
    }

    public string ResolveToken(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || !raw.StartsWith('@'))
            return raw;

        var tokenName = raw[1..].Trim();
        if (_palettes.TryGetValue(ActivePalette, out var palette) && palette.TryGetValue(tokenName, out var val))
            return val;
        if (_palettes.TryGetValue("dark", out var fallback) && fallback.TryGetValue(tokenName, out var fbVal))
            return fbVal;

        return raw;
    }

    public bool TryResolveColor(string raw, out UiColor color)
    {
        var resolved = ResolveToken(raw);
        return UiColor.TryParse(resolved, out color);
    }

    public IEnumerable<string> PaletteNames => _palettes.Keys;

    public IEnumerable<string> GetTokenNames()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var palette in _palettes.Values)
        {
            foreach (var key in palette.Keys)
                set.Add(key);
        }
        return set.OrderBy(k => k, StringComparer.OrdinalIgnoreCase);
    }
}
