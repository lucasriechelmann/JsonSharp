using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

namespace JsonSharp.VisualStudio;

[VisualStudioContribution]
internal sealed class OpenVisualizerCommand : Command
{
    public override CommandConfiguration CommandConfiguration => new("%JsonSharp.VisualStudio.OpenVisualizerCommand.DisplayName%")
    {
        Placements = [CommandPlacement.KnownPlacements.ToolsMenu],
        Icon = new(ImageMoniker.KnownValues.ToolWindow, IconSettings.IconAndText)
    };

    public override async Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        await this.Extensibility.Shell().ShowToolWindowAsync<LivePreviewToolWindow>(
            activate: true,
            cancellationToken);
    }
}
