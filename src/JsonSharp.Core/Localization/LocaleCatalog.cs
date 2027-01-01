using System.Reflection;
using System.Text;
using System.Text.Json;

namespace JsonSharp.Core.Localization;

public interface ILocaleAwareState
{
    string ActiveLocale { get; }
}

/// <summary>
/// Lightweight, AOT-safe localization catalog supporting JSON locale packs, fallback locales,
/// formatted strings, and inline <c>@t.key</c> token expansion across JSONC and C# views.
/// </summary>
public sealed class LocaleCatalog
{
    private static readonly JsonDocumentOptions JsoncOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly object _sync = new();
    private readonly Dictionary<string, Dictionary<string, string>> _locales = new(StringComparer.OrdinalIgnoreCase);
    private string _activeLocale = "en";
    private string _fallbackLocale = "en";

    public event Action? Changed;

    public bool HasLocales
    {
        get { lock (_sync) return _locales.Count > 0; }
    }

    public string ActiveLocale
    {
        get { lock (_sync) return _activeLocale; }
        set
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            bool changed;
            lock (_sync)
            {
                changed = !string.Equals(_activeLocale, value.Trim(), StringComparison.OrdinalIgnoreCase);
                _activeLocale = value.Trim();
            }
            if (changed) Changed?.Invoke();
        }
    }

    public string FallbackLocale
    {
        get { lock (_sync) return _fallbackLocale; }
        set { if (!string.IsNullOrWhiteSpace(value)) { lock (_sync) _fallbackLocale = value.Trim(); } }
    }

    public IReadOnlyList<string> AvailableLocales
    {
        get { lock (_sync) return _locales.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToArray(); }
    }

    public void SetLocale(string locale, IDictionary<string, string> translations)
    {
        if (string.IsNullOrWhiteSpace(locale)) return;
        lock (_sync)
        {
            if (!_locales.TryGetValue(locale, out var map))
            {
                map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _locales[locale] = map;
            }
            foreach (var kv in translations)
                map[kv.Key] = kv.Value;
        }
        Changed?.Invoke();
    }

    public void LoadFromJson(string locale, string json)
    {
        if (string.IsNullOrWhiteSpace(locale) || string.IsNullOrWhiteSpace(json))
            return;

        using var doc = JsonDocument.Parse(json, JsoncOptions);
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
            return;

        var flat = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Flatten(doc.RootElement, string.Empty, flat);
        SetLocale(locale, flat);
    }

    public void LoadFromFile(string locale, string filePath)
    {
        if (File.Exists(filePath))
            LoadFromJson(locale, File.ReadAllText(filePath));
    }

    public void LoadFromEmbeddedResource(string locale, Assembly? assembly = null, string? logicalPath = null)
    {
        var json = EmbeddedResources.ReadText(assembly, logicalPath ?? $"locales/{locale}.json");
        if (!string.IsNullOrWhiteSpace(json))
            LoadFromJson(locale, json);
    }

    public string Translate(string key, string? fallback = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            return fallback ?? string.Empty;

        lock (_sync)
        {
            if (_locales.TryGetValue(_activeLocale, out var active) && active.TryGetValue(key, out var val))
                return val;

            // Language-only fallback (e.g. "pt-BR" -> "pt")
            var dash = _activeLocale.IndexOf('-');
            if (dash > 0)
            {
                var lang = _activeLocale[..dash];
                if (_locales.TryGetValue(lang, out var langMap) && langMap.TryGetValue(key, out var langVal))
                    return langVal;
            }

            if (_locales.TryGetValue(_fallbackLocale, out var fb) && fb.TryGetValue(key, out var fbVal))
                return fbVal;
        }

        return fallback ?? key;
    }

    public string TranslateFormat(string key, params object?[] args)
    {
        var template = Translate(key);
        return args.Length == 0 ? template : string.Format(System.Globalization.CultureInfo.CurrentCulture, template, args);
    }

    /// <summary>
    /// Expands inline <c>@t.some.key</c> tokens inside any UI string (Text, Label, Placeholder, Tooltip, AriaLabel).
    /// </summary>
    public string ResolveText(string? input)
    {
        if (string.IsNullOrEmpty(input) || !input.Contains("@t.", StringComparison.Ordinal))
            return input ?? string.Empty;

        var sb = new StringBuilder(input.Length);
        int i = 0;
        while (i < input.Length)
        {
            var idx = input.IndexOf("@t.", i, StringComparison.Ordinal);
            if (idx < 0)
            {
                sb.Append(input, i, input.Length - i);
                break;
            }
            sb.Append(input, i, idx - i);
            int keyStart = idx + 3;
            int keyEnd = keyStart;
            while (keyEnd < input.Length && (char.IsLetterOrDigit(input[keyEnd]) || input[keyEnd] is '.' or '_' or '-'))
                keyEnd++;

            if (keyEnd > keyStart)
            {
                var key = input[keyStart..keyEnd];
                sb.Append(Translate(key, $"@t.{key}"));
                i = keyEnd;
            }
            else
            {
                sb.Append("@t.");
                i = keyStart;
            }
        }
        return sb.ToString();
    }

    private static void Flatten(JsonElement obj, string prefix, Dictionary<string, string> output)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            var key = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}.{prop.Name}";
            if (prop.Value.ValueKind == JsonValueKind.Object)
                Flatten(prop.Value, key, output);
            else if (prop.Value.ValueKind == JsonValueKind.String)
                output[key] = prop.Value.GetString() ?? string.Empty;
        }
    }
}
