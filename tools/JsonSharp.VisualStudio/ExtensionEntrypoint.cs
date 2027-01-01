using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;

namespace JsonSharp.VisualStudio;

[VisualStudioContribution]
internal sealed class JsonSharpExtension : Extension
{
    public override ExtensionConfiguration ExtensionConfiguration => new()
    {
        Metadata = new(
            id: "JsonSharp.VisualStudio.9b4e3f21-6c84-4d19-9a10-7b6f2a3e5102",
            version: this.ExtensionAssemblyVersion,
            publisherName: "Lucas Riechelmann Ramos",
            displayName: "JsonSharp Live Visualizer",
            description: "Pixel-accurate live SkiaSharp preview, node tree inspector, and mock state editor for JsonSharp (.jui.json) UI files.")
    };

    protected override void InitializeServices(IServiceCollection serviceCollection)
    {
        base.InitializeServices(serviceCollection);
        serviceCollection.AddSingleton<PreviewHostBridge>();
        serviceCollection.AddSingleton<PreviewContextRegistry>();
    }
}
