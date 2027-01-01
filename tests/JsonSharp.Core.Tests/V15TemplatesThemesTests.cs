using JsonSharp.Core;
using JsonSharp.Core.Builder;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Preview;
using JsonSharp.Core.Styling;
using static JsonSharp.Core.UI;

namespace JsonSharp.Core.Tests;

public sealed class V15TemplatesThemesTests
{
    private static class SamplePreviews
    {
        [JsonSharpPreview("Sample C# Preview", Width = 500, Height = 300, ThemePreset = "nord", Palette = "dark")]
        public static ElementBuilder RenderCard() =>
            Column(Text("Nord Preview").Id("previewTitle").Color("@accent"))
                .Fill().Background("@bg").Padding(20);
    }

    [Theory]
    [InlineData(UiThemePreset.Catppuccin)]
    [InlineData(UiThemePreset.Fluent)]
    [InlineData(UiThemePreset.Nord)]
    [InlineData(UiThemePreset.MinimalLight)]
    [InlineData(UiThemePreset.HighContrast)]
    public void UiThemePresets_ResolveAllCoreSemanticTokensInDarkAndLight(UiThemePreset preset)
    {
        var theme = UiTheme.FromPreset(preset);
        string[] requiredTokens =
        [
            "@bg", "@surface", "@surfaceAlt", "@border",
            "@text", "@subtext", "@muted", "@accent", "@accentText",
            "@success", "@warning", "@danger"
        ];

        foreach (var palette in new[] { "dark", "light" })
        {
            theme.ActivePalette = palette;
            foreach (var token in requiredTokens)
            {
                Assert.True(theme.TryResolveColor(token, out _), $"Preset {preset} ({palette}) failed to resolve {token}");
            }
        }
    }

    [Fact]
    public void JsonSharpPreviewAttribute_DiscoversAndBuildsCSharpPreviewSession()
    {
        var previews = PreviewDiscovery.Discover(typeof(V15TemplatesThemesTests).Assembly);
        var match = previews.FirstOrDefault(p => p.Name == "Sample C# Preview");
        Assert.NotNull(match);
        Assert.Equal(500, match!.Metadata.Width);
        Assert.Equal(300, match.Metadata.Height);

        using var session = PreviewDiscovery.CreateSession(match);
        session.Update(new Size(match.Metadata.Width, match.Metadata.Height));

        Assert.Equal("Nord Preview", session.FindById("previewTitle")!.Text);
        Assert.Equal(UiColor.Parse("#2E3440"), session.Root!.Style.Background);
    }
}
