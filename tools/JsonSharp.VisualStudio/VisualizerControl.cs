using Microsoft.VisualStudio.Extensibility.UI;

namespace JsonSharp.VisualStudio;

internal sealed class VisualizerControl : RemoteUserControl
{
    public VisualizerControl(VisualizerDataContext dataContext)
        : base(dataContext)
    {
    }
}
