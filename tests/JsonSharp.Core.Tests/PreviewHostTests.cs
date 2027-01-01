using JsonSharp.Core.Markup;
using JsonSharp.PreviewHost;

namespace JsonSharp.Core.Tests;

public sealed class PreviewHostTests
{
    [Fact]
    public void JsonMarkupParser_RecordsAccurateOneBasedSourceLines()
    {
        const string json = """
        {
          "type": "Column",
          "children": [
            {
              "type": "Text",
              "text": "Line 4"
            },
            {
              "type": "Button",
              "label": "Line 8"
            }
          ]
        }
        """;

        var tpl = JsonMarkupParser.Parse(json);

        Assert.Equal(1, tpl.SourceLine);
        Assert.Equal(4, tpl.Children[0].SourceLine);
        Assert.Equal(8, tpl.Children[1].SourceLine);
    }

    [Fact]
    public void PreviewEngine_RendersDemoViewWithSiblingComponentsAndPreviewMockData()
    {
        var repoRoot = FindRepoRoot();
        var appViewPath = Path.Combine(repoRoot, "samples", "JsonSharp.Demo", "Views", "app.jui.json");
        var markup = File.ReadAllText(appViewPath);

        using var engine = new PreviewEngine();
        var response = engine.Render(new PreviewRequest
        {
            RequestId = "test-1",
            Markup = markup,
            FilePath = appViewPath,
            Width = 960,
            Height = 720,
            Scale = 1.0f
        });

        Assert.True(response.Ok, response.Error);
        Assert.Equal("test-1", response.RequestId);
        Assert.NotNull(response.PngBase64);
        var pngBytes = Convert.FromBase64String(response.PngBase64!);
        // Verify PNG magic signature (89 50 4E 47)
        Assert.True(pngBytes.Length > 1000);
        Assert.Equal(0x89, pngBytes[0]);
        Assert.Equal(0x50, pngBytes[1]);
        Assert.Equal(0x4E, pngBytes[2]);
        Assert.Equal(0x47, pngBytes[3]);

        Assert.Contains("StatCard", response.LoadedComponents, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("FilterTab", response.LoadedComponents, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("TasksPage", response.LoadedComponents, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("SettingsPage", response.LoadedComponents, StringComparer.OrdinalIgnoreCase);
        Assert.NotNull(response.Tree);
        Assert.Equal("Row", response.Tree!.Type);
        Assert.True(response.Tree.SourceLine >= 1);
        Assert.NotNull(response.ResolvedMockStateJson);
    }

    [Fact]
    public void PreviewEngine_ReturnsFriendlyErrorOnInvalidJsonWithoutThrowing()
    {
        using var engine = new PreviewEngine();
        var response = engine.Render(new PreviewRequest
        {
            RequestId = "err-1",
            Markup = "{ \"type\": \"Column\", broken }",
            Width = 640,
            Height = 480
        });

        Assert.False(response.Ok);
        Assert.NotNull(response.Error);
        Assert.Contains("syntax error", response.Error!, StringComparison.OrdinalIgnoreCase);
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "JsonSharp.slnx")))
                return dir;
            dir = Path.GetDirectoryName(dir);
        }
        throw new DirectoryNotFoundException("Could not locate JsonSharp.slnx above test output.");
    }
}
