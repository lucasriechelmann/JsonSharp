using System.Text;
using System.Text.Json;
using JsonSharp.Core.Components;
using JsonSharp.Core.HotReload;
using JsonSharp.Core.Styling;
using JsonSharp.PreviewHost;

var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.InputEncoding = utf8NoBom;
Console.OutputEncoding = utf8NoBom;

if (args.Length >= 2 && args[0].Equals("--schema", StringComparison.OrdinalIgnoreCase))
{
    var outSchemaPath = args[1];
    var registry = new ComponentRegistry();
    var dir = Path.GetDirectoryName(Path.GetFullPath(outSchemaPath));
    if (!string.IsNullOrEmpty(dir))
    {
        var compDir = Path.Combine(dir, "Components");
        if (Directory.Exists(compDir))
            registry.LoadComponentsFromDirectory(compDir);
    }
    var themeFile = !string.IsNullOrEmpty(dir) ? Path.Combine(dir, "theme.json") : null;
    var theme = themeFile is not null && File.Exists(themeFile)
        ? UiTheme.LoadFromFile(themeFile)
        : UiTheme.CreateDefault();
    var styleSheet = StyleSheet.LoadForViewDirectory(dir);

    SchemaExporter.WriteSchemaToFile(outSchemaPath, registry, theme, styleSheet);
    Console.WriteLine($"Wrote schema -> {outSchemaPath}");
    return 0;
}

using var engine = new PreviewEngine();

// One-shot CLI render mode:
//   dotnet run --project tools/JsonSharp.PreviewHost -- --render path/to/app.jui.json --out preview.png --width 960 --height 720
if (args.Length >= 2 && args[0].Equals("--render", StringComparison.OrdinalIgnoreCase))
{
    var inputPath = args[1];
    string? outPath = null;
    int width = 960, height = 720;
    float scale = 1f;

    for (int i = 2; i < args.Length - 1; i++)
    {
        switch (args[i].ToLowerInvariant())
        {
            case "--out": outPath = args[++i]; break;
            case "--width": int.TryParse(args[++i], out width); break;
            case "--height": int.TryParse(args[++i], out height); break;
            case "--scale": float.TryParse(args[++i], out scale); break;
        }
    }

    var req = new PreviewRequest
    {
        Markup = File.ReadAllText(inputPath),
        FilePath = Path.GetFullPath(inputPath),
        Width = width,
        Height = height,
        Scale = scale
    };

    var res = engine.Render(req);
    if (!res.Ok)
    {
        Console.Error.WriteLine($"Render failed: {res.Error}");
        return 1;
    }

    if (!string.IsNullOrWhiteSpace(outPath) && !string.IsNullOrEmpty(res.PngBase64))
    {
        File.WriteAllBytes(outPath, Convert.FromBase64String(res.PngBase64));
        Console.WriteLine($"Rendered {width}x{height} -> {outPath} ({res.RenderTimeMs:0.0} ms)");
    }
    else
    {
        Console.WriteLine(JsonSerializer.Serialize(res, PreviewJsonProtocol.Options));
    }

    return 0;
}

// Default: persistent NDJSON stdin/stdout server for VS Code & Visual Studio extensions
string? line;
while ((line = Console.ReadLine()) is not null)
{
    line = line.TrimStart('\uFEFF');
    if (string.IsNullOrWhiteSpace(line))
        continue;

    PreviewResponse response;
    try
    {
        var req = JsonSerializer.Deserialize<PreviewRequest>(line, PreviewJsonProtocol.Options)
            ?? new PreviewRequest();
        response = engine.Render(req);
    }
    catch (Exception ex)
    {
        response = new PreviewResponse
        {
            Ok = false,
            Error = $"Protocol error: {ex.Message}"
        };
    }

    Console.WriteLine(JsonSerializer.Serialize(response, PreviewJsonProtocol.Options));
    Console.Out.Flush();
}

return 0;
