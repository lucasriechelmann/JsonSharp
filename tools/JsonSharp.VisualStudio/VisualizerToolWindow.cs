using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;

namespace JsonSharp.VisualStudio;

[VisualStudioContribution]
internal sealed class VisualizerToolWindow : ToolWindow
{
    private readonly VisualizerDataContext _dataContext;

    public VisualizerToolWindow(VisualStudioExtensibility extensibility, VisualizerDataContext dataContext)
        : base(extensibility)
    {
        _dataContext = dataContext;
        Title = "JsonSharp Live Visualizer";
    }

    public override ToolWindowConfiguration ToolWindowConfiguration => new()
    {
        Placement = ToolWindowPlacement.DocumentWell,
        AllowAutoCreation = true
    };

    public override Task<IRemoteUserControl> GetContentAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IRemoteUserControl>(new VisualizerControl(_dataContext));
    }
}
