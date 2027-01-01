using System.Text.RegularExpressions;

namespace JsonSharp.Core.Markup;

/// <summary>
/// Declarative form validation rules for TextInput and Select controls.
/// </summary>
public sealed record ValidationRules(
    bool Required = false,
    int? MinLength = null,
    int? MaxLength = null,
    string? Pattern = null,
    string? Message = null)
{
    public bool HasAnyRule =>
        Required ||
        MinLength.HasValue ||
        MaxLength.HasValue ||
        !string.IsNullOrEmpty(Pattern);

    public string? Validate(string? rawValue)
    {
        var value = rawValue ?? string.Empty;
        var trimmed = value.Trim();

        if (Required && trimmed.Length == 0)
            return Message ?? "This field is required.";

        if (trimmed.Length == 0)
            return null;

        if (MinLength.HasValue && trimmed.Length < MinLength.Value)
            return Message ?? $"Must be at least {MinLength.Value} characters.";

        if (MaxLength.HasValue && trimmed.Length > MaxLength.Value)
            return Message ?? $"Must be at most {MaxLength.Value} characters.";

        if (!string.IsNullOrEmpty(Pattern))
        {
            try
            {
                if (!Regex.IsMatch(trimmed, Pattern, RegexOptions.None, TimeSpan.FromMilliseconds(150)))
                    return Message ?? "Invalid format.";
            }
            catch
            {
                return Message ?? "Invalid validation pattern.";
            }
        }

        return null;
    }
}
