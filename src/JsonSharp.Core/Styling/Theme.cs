using System.Text.Json;

namespace JsonSharp.Core.Styling;

public enum UiThemePreset
{
    Catppuccin,
    Fluent,
    Nord,
    MinimalLight,
    HighContrast
}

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
            ["subtext"] = "#BAC2DE",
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
            ["subtext"] = "#5C5F77",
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

    public static UiTheme CreateCatppuccin() => CreateDefault();

    public static UiTheme CreateFluent()
    {
        var theme = new UiTheme { ActivePalette = "dark" };
        theme.SetPalette("dark", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bg"] = "#202020",
            ["surface"] = "#2B2B2B",
            ["surfaceAlt"] = "#383838",
            ["surfaceHover"] = "#424242",
            ["surfacePressed"] = "#4D4D4D",
            ["border"] = "#3D3D3D",
            ["borderDone"] = "#2B5B3F",
            ["text"] = "#FFFFFF",
            ["subtext"] = "#D4D4D4",
            ["muted"] = "#A0A0A0",
            ["subtle"] = "#7A7A7A",
            ["accent"] = "#60CDFF",
            ["accentHover"] = "#7CD8FF",
            ["accentPressed"] = "#4CC2FF",
            ["accentText"] = "#000000",
            ["purple"] = "#C586C0",
            ["success"] = "#6CCB5F",
            ["warning"] = "#FCE100",
            ["danger"] = "#FF99A4",
            ["shadow"] = "#00000066"
        });
        theme.SetPalette("light", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bg"] = "#F3F3F3",
            ["surface"] = "#FFFFFF",
            ["surfaceAlt"] = "#EAEAEA",
            ["surfaceHover"] = "#E0E0E0",
            ["surfacePressed"] = "#D4D4D4",
            ["border"] = "#D6D6D6",
            ["borderDone"] = "#9FD89F",
            ["text"] = "#1A1A1A",
            ["subtext"] = "#4A4A4A",
            ["muted"] = "#666666",
            ["subtle"] = "#8A8A8A",
            ["accent"] = "#0067C0",
            ["accentHover"] = "#1975C5",
            ["accentPressed"] = "#005A9E",
            ["accentText"] = "#FFFFFF",
            ["purple"] = "#744DA9",
            ["success"] = "#0F7B0F",
            ["warning"] = "#9D5D00",
            ["danger"] = "#C42B1C",
            ["shadow"] = "#00000020"
        });
        return theme;
    }

    public static UiTheme CreateNord()
    {
        var theme = new UiTheme { ActivePalette = "dark" };
        theme.SetPalette("dark", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bg"] = "#2E3440",
            ["surface"] = "#3B4252",
            ["surfaceAlt"] = "#434C5E",
            ["surfaceHover"] = "#4C566A",
            ["surfacePressed"] = "#5E697F",
            ["border"] = "#4C566A",
            ["borderDone"] = "#4A6156",
            ["text"] = "#ECEFF4",
            ["subtext"] = "#E5E9F0",
            ["muted"] = "#D8DEE9",
            ["subtle"] = "#9AA5B8",
            ["accent"] = "#88C0D0",
            ["accentHover"] = "#8FBCBB",
            ["accentPressed"] = "#81A1C1",
            ["accentText"] = "#2E3440",
            ["purple"] = "#B48EAD",
            ["success"] = "#A3BE8C",
            ["warning"] = "#EBCB8B",
            ["danger"] = "#BF616A",
            ["shadow"] = "#00000055"
        });
        theme.SetPalette("light", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bg"] = "#ECEFF4",
            ["surface"] = "#FFFFFF",
            ["surfaceAlt"] = "#E5E9F0",
            ["surfaceHover"] = "#D8DEE9",
            ["surfacePressed"] = "#C8D0DF",
            ["border"] = "#C8D0DF",
            ["borderDone"] = "#A3BE8C",
            ["text"] = "#2E3440",
            ["subtext"] = "#3B4252",
            ["muted"] = "#4C566A",
            ["subtle"] = "#7B88A1",
            ["accent"] = "#5E81AC",
            ["accentHover"] = "#81A1C1",
            ["accentPressed"] = "#4C6A8F",
            ["accentText"] = "#FFFFFF",
            ["purple"] = "#B48EAD",
            ["success"] = "#6E9A5A",
            ["warning"] = "#C59746",
            ["danger"] = "#BF616A",
            ["shadow"] = "#2E344022"
        });
        return theme;
    }

    public static UiTheme CreateMinimalLight()
    {
        var theme = CreateFluent();
        theme.ActivePalette = "light";
        return theme;
    }

    public static UiTheme CreateHighContrast()
    {
        var theme = new UiTheme { ActivePalette = "dark" };
        theme.SetPalette("dark", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bg"] = "#000000",
            ["surface"] = "#0A0A0A",
            ["surfaceAlt"] = "#1A1A1A",
            ["surfaceHover"] = "#2B2B2B",
            ["surfacePressed"] = "#3D3D3D",
            ["border"] = "#FFFFFF",
            ["borderDone"] = "#00FF00",
            ["text"] = "#FFFFFF",
            ["subtext"] = "#F0F0F0",
            ["muted"] = "#E0E0E0",
            ["subtle"] = "#CCCCCC",
            ["accent"] = "#00FFFF",
            ["accentHover"] = "#66FFFF",
            ["accentPressed"] = "#00CCCC",
            ["accentText"] = "#000000",
            ["purple"] = "#FF66FF",
            ["success"] = "#00FF66",
            ["warning"] = "#FFD400",
            ["danger"] = "#FF3355",
            ["shadow"] = "#00000000"
        });
        theme.SetPalette("light", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bg"] = "#FFFFFF",
            ["surface"] = "#FFFFFF",
            ["surfaceAlt"] = "#F0F0F0",
            ["surfaceHover"] = "#E0E0E0",
            ["surfacePressed"] = "#CCCCCC",
            ["border"] = "#000000",
            ["borderDone"] = "#006600",
            ["text"] = "#000000",
            ["subtext"] = "#111111",
            ["muted"] = "#222222",
            ["subtle"] = "#333333",
            ["accent"] = "#0000CC",
            ["accentHover"] = "#0000FF",
            ["accentPressed"] = "#000099",
            ["accentText"] = "#FFFFFF",
            ["purple"] = "#660099",
            ["success"] = "#006600",
            ["warning"] = "#8A5300",
            ["danger"] = "#CC0000",
            ["shadow"] = "#00000000"
        });
        return theme;
    }

    public static UiTheme FromPreset(UiThemePreset preset) => preset switch
    {
        UiThemePreset.Fluent => CreateFluent(),
        UiThemePreset.Nord => CreateNord(),
        UiThemePreset.MinimalLight => CreateMinimalLight(),
        UiThemePreset.HighContrast => CreateHighContrast(),
        _ => CreateCatppuccin()
    };

    public static UiTheme FromPreset(string presetName) => presetName.Trim().ToLowerInvariant() switch
    {
        "fluent" or "win11" or "windows" => CreateFluent(),
        "nord" => CreateNord(),
        "minimal" or "minimallight" or "light" => CreateMinimalLight(),
        "highcontrast" or "hc" or "contrast" => CreateHighContrast(),
        _ => CreateCatppuccin()
    };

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

    public static UiTheme LoadFromEmbeddedResource(System.Reflection.Assembly? assembly = null, string logicalPath = "theme.json", string? activePalette = null)
    {
        var json = EmbeddedResources.ReadText(assembly, logicalPath);
        return !string.IsNullOrWhiteSpace(json)
            ? LoadFromJson(json, activePalette)
            : CreateDefault();
    }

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
