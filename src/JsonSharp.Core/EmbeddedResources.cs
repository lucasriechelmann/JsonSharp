using System.Reflection;

namespace JsonSharp.Core;

/// <summary>
/// AOT-safe helper for loading embedded assets (styles.json, theme.json, images) directly from an assembly
/// so Release / NativeAOT builds do not need to ship an external Views/ folder on disk.
/// </summary>
public static class EmbeddedResources
{
    public static Stream? OpenStream(Assembly? assembly, string logicalPath)
    {
        if (string.IsNullOrWhiteSpace(logicalPath))
            return null;

        assembly ??= Assembly.GetEntryAssembly();
        if (assembly is null)
            return null;

        var clean = logicalPath.Trim();
        if (clean.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
            clean = clean[6..];
        clean = clean.TrimStart('/', '\\');

        var names = assembly.GetManifestResourceNames();
        if (names.Length == 0)
            return null;

        // 1. Exact match
        foreach (var n in names)
        {
            if (n.Equals(clean, StringComparison.OrdinalIgnoreCase))
                return assembly.GetManifestResourceStream(n);
        }

        // 2. Suffix match normalized to both dot-separated (MSBuild default) and slash-separated forms
        var dotSuffix = "." + clean.Replace('\\', '.').Replace('/', '.');
        var slashSuffix = "/" + clean.Replace('\\', '/');
        var fileOnly = "." + Path.GetFileName(clean);

        string? fileFallback = null;
        foreach (var n in names)
        {
            if (n.EndsWith(dotSuffix, StringComparison.OrdinalIgnoreCase) ||
                n.EndsWith(slashSuffix, StringComparison.OrdinalIgnoreCase))
            {
                return assembly.GetManifestResourceStream(n);
            }
            if (fileFallback is null && n.EndsWith(fileOnly, StringComparison.OrdinalIgnoreCase))
                fileFallback = n;
        }

        return fileFallback is not null ? assembly.GetManifestResourceStream(fileFallback) : null;
    }

    public static string? ReadText(Assembly? assembly, string logicalPath)
    {
        using var stream = OpenStream(assembly, logicalPath);
        if (stream is null)
            return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static IReadOnlyList<string> FindNamesEndingWith(Assembly? assembly, string suffix)
    {
        assembly ??= Assembly.GetEntryAssembly();
        if (assembly is null)
            return [];

        return assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
