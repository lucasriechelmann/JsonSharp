using Microsoft.VisualStudio.Extensibility.UI;

namespace JsonSharp.VisualStudio;

internal sealed class VisualizerControl : RemoteUserControl
{
    private readonly PreviewContextRegistry _registry;
    private readonly VisualizerDataContext _dataContext;

    public VisualizerControl(PreviewContextRegistry registry, VisualizerDataContext dataContext)
        : base(dataContext)
    {
        _registry = registry;
        _dataContext = dataContext;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _registry.UnregisterToolWindowContext(_dataContext);
        }

        base.Dispose(disposing);
    }
}
