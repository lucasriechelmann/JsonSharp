using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;

namespace JsonSharp.VisualStudio;

[VisualStudioContribution]
internal sealed class MarkupTextViewListener
    : ExtensionPart,
      ITextViewOpenClosedListener,
      ITextViewChangedListener
{
    private readonly PreviewContextRegistry _registry;

    public MarkupTextViewListener(
        Extension extension,
        VisualStudioExtensibility extensibility,
        PreviewContextRegistry registry)
        : base(extension, extensibility)
    {
        _registry = registry;
    }

    public TextViewExtensionConfiguration TextViewExtensionConfiguration => new()
    {
        AppliesTo = [DocumentFilter.FromGlobPattern("**/*.jui.json", relativePath: false)]
    };

    public async Task TextViewOpenedAsync(ITextViewSnapshot textView, CancellationToken cancellationToken)
    {
        var path = textView.Uri.LocalPath;
        var text = textView.Document.Text.CopyToString();
        _registry.TrackTextView(this.Extensibility, textView);
        PreviewContextRegistry.EnsureLocalSchema(path, text);

        // Automatically open the docked, mouse-resizable Live Preview side panel without stealing editor focus
        try
        {
            await this.Extensibility.Shell().ShowToolWindowAsync<LivePreviewToolWindow>(
                activate: false,
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Non-fatal if shell is still initializing
        }

        await _registry.UpdateActiveDocumentAsync(path, text, cancellationToken).ConfigureAwait(false);
    }

    public Task TextViewClosedAsync(ITextViewSnapshot textView, CancellationToken cancellationToken)
    {
        _registry.UntrackTextView(textView.Uri.LocalPath);
        return Task.CompletedTask;
    }

    public async Task TextViewChangedAsync(TextViewChangedArgs args, CancellationToken cancellationToken)
    {
        var path = args.AfterTextView.Uri.LocalPath;
        var text = args.AfterTextView.Document.Text.CopyToString();
        _registry.TrackTextView(this.Extensibility, args.AfterTextView);
        await _registry.UpdateActiveDocumentAsync(path, text, cancellationToken).ConfigureAwait(false);
    }
}
