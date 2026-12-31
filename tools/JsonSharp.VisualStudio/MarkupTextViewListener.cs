using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;

namespace JsonSharp.VisualStudio;

[VisualStudioContribution]
internal sealed class MarkupTextViewListener : ExtensionPart, ITextViewOpenClosedListener, ITextViewChangedListener
{
    private readonly VisualizerDataContext _dataContext;

    public MarkupTextViewListener(
        Extension extension,
        VisualStudioExtensibility extensibility,
        VisualizerDataContext dataContext)
        : base(extension, extensibility)
    {
        _dataContext = dataContext;
    }

    public TextViewExtensionConfiguration TextViewExtensionConfiguration => new()
    {
        AppliesTo = [DocumentFilter.FromGlobPattern("**/*.jui.json", relativePath: false)]
    };

    public async Task TextViewOpenedAsync(ITextViewSnapshot textView, CancellationToken cancellationToken)
    {
        var path = textView.Uri.LocalPath;
        var text = textView.Document.Text.CopyToString();
        await _dataContext.UpdateDocumentAsync(path, text, cancellationToken);
    }

    public Task TextViewClosedAsync(ITextViewSnapshot textView, CancellationToken cancellationToken)
        => Task.CompletedTask;

    public async Task TextViewChangedAsync(TextViewChangedArgs args, CancellationToken cancellationToken)
    {
        var path = args.AfterTextView.Uri.LocalPath;
        var text = args.AfterTextView.Document.Text.CopyToString();
        await _dataContext.UpdateDocumentAsync(path, text, cancellationToken);
    }
}
