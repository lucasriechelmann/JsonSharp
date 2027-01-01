using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.Styling;
using JsonSharp.Skia;
using SkiaSharp;

namespace JsonSharp.PreviewHost;

public sealed record PreviewRequest
{
    public string? RequestId { get; init; }
    public string Markup { get; init; } = string.Empty;
    public string? FilePath { get; init; }
    public string? MockStateJson { get; init; }
    public int Width { get; init; } = 960;
    public int Height { get; init; } = 720;
    public float Scale { get; init; } = 1.0f;
    public string? ThemePalette { get; init; }
}

public sealed record BoundsDto(float X, float Y, float Width, float Height);
public sealed record ThicknessDto(float Left, float Top, float Right, float Bottom);

public sealed record PreviewNodeDto
{
    public required string NodeId { get; init; }
    public required string Type { get; init; }
    public string? Text { get; init; }
    public string? Label { get; init; }
    public string? Placeholder { get; init; }
    public string? Bind { get; init; }
    public string? OnClick { get; init; }
    public int? SourceLine { get; init; }
    public required BoundsDto Bounds { get; init; }
    public required ThicknessDto Padding { get; init; }
    public string? Background { get; init; }
    public string? Color { get; init; }
    public float? FontSize { get; init; }
    public float? BorderRadius { get; init; }
    public float? Gap { get; init; }
    public string? Src { get; init; }
    public string? Role { get; init; }
    public string? AriaLabel { get; init; }
    public string? Tooltip { get; init; }
    public List<PreviewNodeDto> Children { get; init; } = [];
}

public sealed record PreviewResponse
{
    public string? RequestId { get; init; }
    public bool Ok { get; init; }
    public string? Error { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public string? PngBase64 { get; init; }
    public PreviewNodeDto? Tree { get; init; }
    public string? ResolvedMockStateJson { get; init; }
    public string[] LoadedComponents { get; init; } = [];
    public string[] AvailableClasses { get; init; } = [];
    public double RenderTimeMs { get; init; }
}

public sealed class PreviewEngine : IDisposable
{
    private static readonly JsonDocumentOptions JsoncOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 64
    };

    private readonly SkiaTextMeasurer _textMeasurer = new();
    private readonly SkiaRenderer _renderer;

    public PreviewEngine()
    {
        _renderer = new SkiaRenderer(_textMeasurer);
    }

    public PreviewResponse Render(PreviewRequest request)
    {
        var sw = Stopwatch.StartNew();
        var width = Math.Clamp(request.Width <= 0 ? 960 : request.Width, 120, 3840);
        var height = Math.Clamp(request.Height <= 0 ? 720 : request.Height, 120, 2160);
        var scale = Math.Clamp(request.Scale <= 0 ? 1f : request.Scale, 0.5f, 3f);

        var loadedComponents = new List<string>();
        var styleSheet = StyleSheet.Empty;
        string? resolvedMockJson = request.MockStateJson;

        try
        {
            var registry = new ComponentRegistry();
            LoadSiblingComponents(request.FilePath, registry, loadedComponents);

            if (!string.IsNullOrWhiteSpace(request.FilePath))
            {
                var baseDir = Path.GetDirectoryName(Path.GetFullPath(request.FilePath));
                // If previewing a file inside Views/Components or Views/Pages, resolve Assets relative to Views/
                var dirName = Path.GetFileName(baseDir ?? string.Empty);
                if (dirName.Equals("Components", StringComparison.OrdinalIgnoreCase) ||
                    dirName.Equals("Pages", StringComparison.OrdinalIgnoreCase))
                    baseDir = Path.GetDirectoryName(baseDir);
                _renderer.BaseDirectory = baseDir;
            }

            var theme = LoadSiblingTheme(request.FilePath, request.ThemePalette);
            styleSheet = LoadSiblingStyleSheet(request.FilePath);

            // Resolve mock state: explicit request JSON > sibling *.preview.json > empty dict
            if (string.IsNullOrWhiteSpace(resolvedMockJson))
                resolvedMockJson = TryReadSiblingPreviewState(request.FilePath);

            object? state = null;
            if (!string.IsNullOrWhiteSpace(resolvedMockJson))
                state = ParseMockState(resolvedMockJson);

            var template = JsonMarkupParser.Parse(request.Markup);
            var reconciler = new TreeReconciler(registry);
            var reconciled = reconciler.Reconcile(template, state, previousRoot: null, theme, styleSheet);

            var layout = new LayoutEngine(_textMeasurer);
            layout.ComputeLayout(reconciled.Root, new Size(width, height));

            var pxW = Math.Max(1, (int)MathF.Round(width * scale));
            var pxH = Math.Max(1, (int)MathF.Round(height * scale));
            var pngBase64 = RenderToPngBase64(reconciled.Root, width, height, pxW, pxH, scale, errorOverlay: null);

            sw.Stop();
            return new PreviewResponse
            {
                RequestId = request.RequestId,
                Ok = true,
                Width = width,
                Height = height,
                PngBase64 = pngBase64,
                Tree = SerializeNode(reconciled.Root),
                ResolvedMockStateJson = resolvedMockJson,
                LoadedComponents = [.. loadedComponents],
                AvailableClasses = [.. styleSheet.ClassNames.OrderBy(c => c, StringComparer.OrdinalIgnoreCase)],
                RenderTimeMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2)
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new PreviewResponse
            {
                RequestId = request.RequestId,
                Ok = false,
                Error = ex.Message,
                Width = width,
                Height = height,
                ResolvedMockStateJson = resolvedMockJson,
                LoadedComponents = [.. loadedComponents],
                AvailableClasses = [.. styleSheet.ClassNames.OrderBy(c => c, StringComparer.OrdinalIgnoreCase)],
                RenderTimeMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2)
            };
        }
    }

    private string RenderToPngBase64(UiNode root, int logicalW, int logicalH, int pxW, int pxH, float scale, string? errorOverlay)
    {
        var imageInfo = new SKImageInfo(pxW, pxH, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(imageInfo)
            ?? throw new InvalidOperationException("Failed to create offscreen SkiaSharp SKSurface.");

        var canvas = surface.Canvas;
        canvas.Save();
        if (MathF.Abs(scale - 1f) > 0.001f)
            canvas.Scale(scale, scale);

        _renderer.Render(canvas, root, new Size(logicalW, logicalH), errorOverlay, caretVisible: false);

        canvas.Restore();
        canvas.Flush();

        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 95);
        return Convert.ToBase64String(data.ToArray());
    }

    private static StyleSheet LoadSiblingStyleSheet(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return StyleSheet.Empty;

        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        while (!string.IsNullOrEmpty(dir))
        {
            var hasStyles = File.Exists(Path.Combine(dir, "styles.json")) || Directory.Exists(Path.Combine(dir, "Styles"));
            if (hasStyles)
                return StyleSheet.LoadForViewDirectory(dir);
            var parent = Path.GetDirectoryName(dir);
            if (parent == dir || Path.GetFileName(dir).Equals("Views", StringComparison.OrdinalIgnoreCase))
                break;
            dir = parent;
        }

        return StyleSheet.Empty;
    }

    private static UiTheme LoadSiblingTheme(string? filePath, string? palette)
    {
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
            while (!string.IsNullOrEmpty(dir))
            {
                var candidate = Path.Combine(dir, "theme.json");
                if (File.Exists(candidate))
                    return UiTheme.LoadFromFile(candidate, palette);
                var parent = Path.GetDirectoryName(dir);
                if (parent == dir || Path.GetFileName(dir).Equals("Views", StringComparison.OrdinalIgnoreCase))
                    break;
                dir = parent;
            }
        }

        var theme = UiTheme.CreateDefault();
        if (!string.IsNullOrWhiteSpace(palette))
            theme.ActivePalette = palette;
        return theme;
    }

    private static void LoadSiblingComponents(string? filePath, ComponentRegistry registry, List<string> loaded)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return;

        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (string.IsNullOrEmpty(dir))
            return;

        var parent = Path.GetDirectoryName(dir);
        var dirsToCheck = new List<string>
        {
            Path.Combine(dir, "Components"),
            Path.Combine(dir, "Pages"),
            dir
        };
        if (!string.IsNullOrEmpty(parent))
        {
            dirsToCheck.Add(Path.Combine(parent, "Components"));
            dirsToCheck.Add(Path.Combine(parent, "Pages"));
        }

        foreach (var compDir in dirsToCheck.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(compDir))
                continue;

            foreach (var file in Directory.EnumerateFiles(compDir, "*.jui.json", SearchOption.TopDirectoryOnly))
            {
                if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(filePath), StringComparison.OrdinalIgnoreCase))
                    continue;

                var fileName = Path.GetFileName(file);
                var compName = fileName[..^".jui.json".Length];
                if (loaded.Contains(compName, StringComparer.OrdinalIgnoreCase))
                    continue;

                try
                {
                    var tpl = JsonMarkupParser.ParseFile(file);
                    registry.RegisterJsonComponent(compName, tpl);
                    loaded.Add(compName);
                }
                catch
                {
                    // Ignore broken sibling component while user may be editing it
                }
            }
        }
    }

    private static string? TryReadSiblingPreviewState(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return null;

        var full = Path.GetFullPath(filePath);
        var dir = Path.GetDirectoryName(full);
        if (string.IsNullOrEmpty(dir))
            return null;

        var name = Path.GetFileName(full);
        var stem = name.EndsWith(".jui.json", StringComparison.OrdinalIgnoreCase)
            ? name[..^".jui.json".Length]
            : Path.GetFileNameWithoutExtension(name);

        var candidates = new[]
        {
            Path.Combine(dir, $"{stem}.preview.json"),
            Path.Combine(dir, "preview.data.json")
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
                return File.ReadAllText(candidate);
        }

        return null;
    }

    public static object? ParseMockState(string json)
    {
        using var doc = JsonDocument.Parse(json, JsoncOptions);
        return ConvertJsonElement(doc.RootElement);
    }

    private static object? ConvertJsonElement(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Object => el.EnumerateObject()
            .ToDictionary(p => p.Name, p => ConvertJsonElement(p.Value), StringComparer.OrdinalIgnoreCase),
        JsonValueKind.Array => el.EnumerateArray().Select(ConvertJsonElement).ToList(),
        JsonValueKind.String => el.GetString(),
        JsonValueKind.Number => el.TryGetInt32(out var i) ? i : el.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };

    private static PreviewNodeDto SerializeNode(UiNode node)
    {
        var style = node.ResolveEffectiveStyle();
        var pad = style.Padding ?? Thickness.Zero;

        return new PreviewNodeDto
        {
            NodeId = node.NodeId,
            Type = node.Type,
            Text = node.Text,
            Label = node.Label,
            Placeholder = node.Placeholder,
            Bind = node.Bind,
            OnClick = node.OnClick,
            SourceLine = node.SourceLine,
            Bounds = new BoundsDto(
                MathF.Round(node.Bounds.X, 2),
                MathF.Round(node.Bounds.Y, 2),
                MathF.Round(node.Bounds.Width, 2),
                MathF.Round(node.Bounds.Height, 2)),
            Padding = new ThicknessDto(pad.Left, pad.Top, pad.Right, pad.Bottom),
            Background = FormatColor(style.Background),
            Color = FormatColor(style.Color),
            FontSize = style.FontSize,
            BorderRadius = style.BorderRadius,
            Gap = style.Gap,
            Src = node.Src,
            Role = node.Role,
            AriaLabel = node.AriaLabel,
            Tooltip = node.Tooltip,
            Children = node.Children.Select(SerializeNode).ToList()
        };
    }

    private static string? FormatColor(UiColor? c) =>
        c.HasValue ? $"#{c.Value.R:X2}{c.Value.G:X2}{c.Value.B:X2}{(c.Value.A < 255 ? c.Value.A.ToString("X2") : "")}" : null;

    public void Dispose()
    {
        _renderer.Dispose();
        _textMeasurer.Dispose();
    }
}

public static class PreviewJsonProtocol
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };
}
