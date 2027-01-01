using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;

namespace JsonSharp.VisualStudio;

[VisualStudioContribution]
internal sealed class LivePreviewToolWindow : ToolWindow
{
    // Visual Studio Solution Explorer GUID — docking Dock.Left relative to it opens
    // a full-height, native mouse-resizable side pane directly beside the active editor.
    private static readonly Guid SolutionExplorerGuid = new("3ae79031-e1bc-11d0-8f78-00a0c9110057");

    private readonly PreviewContextRegistry _registry;

    public LivePreviewToolWindow(VisualStudioExtensibility extensibility, PreviewContextRegistry registry)
        : base(extensibility)
    {
        _registry = registry;
        Title = "JsonSharp Live Visualizer";
    }

    public override ToolWindowConfiguration ToolWindowConfiguration => new()
    {
        Placement = ToolWindowPlacement.DockedTo(SolutionExplorerGuid),
        DockDirection = Dock.Left,
        AllowAutoCreation = true
    };

    public override Task<IRemoteUserControl> GetContentAsync(CancellationToken cancellationToken)
    {
        var context = _registry.CreateToolWindowContext(this.Extensibility);
        return Task.FromResult<IRemoteUserControl>(new VisualizerControl(_registry, context));
    }
}
