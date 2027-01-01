using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using JsonSharp.Core.Builder;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Preview;

/// <summary>
/// Marks a static parameterless C# method returning <see cref="ElementBuilder"/>, <see cref="ElementTemplate"/>,
/// or <see cref="UiSession"/> as a live visual preview entry point (similar to SwiftUI <c>#Preview</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class JsonSharpPreviewAttribute : Attribute
{
    public string? Title { get; }
    public int Width { get; init; } = 960;
    public int Height { get; init; } = 720;
    public string ThemePreset { get; init; } = "catppuccin";
    public string Palette { get; init; } = "dark";

    public JsonSharpPreviewAttribute(string? title = null)
    {
        Title = title;
    }
}

public sealed record PreviewDescriptor(
    string Name,
    MethodInfo Method,
    JsonSharpPreviewAttribute Metadata);

/// <summary>
/// Discovers and instantiates <see cref="JsonSharpPreviewAttribute"/> C# preview methods from an assembly.
/// </summary>
public static class PreviewDiscovery
{
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Design-time preview host scans compiled developer assemblies for [JsonSharpPreview] methods.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Design-time preview host inspects static preview methods.")]
    public static IReadOnlyList<PreviewDescriptor> Discover(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var list = new List<PreviewDescriptor>();

        foreach (var type in assembly.GetTypes())
        {
            foreach (var method in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                var attr = method.GetCustomAttribute<JsonSharpPreviewAttribute>();
                if (attr is null || method.GetParameters().Length != 0)
                    continue;

                var ret = method.ReturnType;
                if (ret == typeof(ElementBuilder) || ret == typeof(ElementTemplate) || ret == typeof(UiSession))
                {
                    var name = !string.IsNullOrWhiteSpace(attr.Title) ? attr.Title! : $"{type.Name}.{method.Name}";
                    list.Add(new PreviewDescriptor(name, method, attr));
                }
            }
        }

        return list;
    }

    public static UiSession CreateSession(PreviewDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var result = descriptor.Method.Invoke(null, null)
            ?? throw new InvalidOperationException($"Preview method '{descriptor.Name}' returned null.");

        var theme = UiTheme.FromPreset(descriptor.Metadata.ThemePreset);
        theme.ActivePalette = descriptor.Metadata.Palette;

        return result switch
        {
            UiSession session => session,
            ElementBuilder builder => UiSession.FromBuilder(() => builder, theme: theme),
            ElementTemplate template => new UiSession(template, theme: theme),
            _ => throw new InvalidOperationException($"Unsupported preview return type '{result.GetType().Name}'.")
        };
    }
}
