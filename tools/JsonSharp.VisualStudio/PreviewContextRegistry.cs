using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;

namespace JsonSharp.VisualStudio;

internal sealed class PreviewContextRegistry
{
    private readonly PreviewHostBridge _bridge;
    private readonly List<VisualizerDataContext> _toolWindowContexts = [];
    private readonly Dictionary<string, ITextViewSnapshot> _openTextViews = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ITextDocumentSnapshot> _openDocuments = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();
    private readonly SemaphoreSlim _editGate = new(1, 1);

    private VisualStudioExtensibility? _extensibility;
    private string? _lastFilePath;
    private string? _lastMarkup;

    public PreviewContextRegistry(PreviewHostBridge bridge)
    {
        _bridge = bridge;
    }

    public VisualizerDataContext CreateToolWindowContext(VisualStudioExtensibility extensibility)
    {
        lock (_sync)
        {
            _extensibility ??= extensibility;
        }

        var context = new VisualizerDataContext(_bridge, this);
        string? initialPath;
        string? initialMarkup;

        lock (_sync)
        {
            _toolWindowContexts.Add(context);
            initialPath = _lastFilePath;
            initialMarkup = _lastMarkup;
        }

        if (!string.IsNullOrWhiteSpace(initialPath) && !string.IsNullOrWhiteSpace(initialMarkup))
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await context.UpdateDocumentAsync(initialPath, initialMarkup, CancellationToken.None).ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    UnregisterToolWindowContext(context);
                }
                catch
                {
                    // Errors are surfaced in context.ErrorText
                }
            });
        }

        return context;
    }

    public void UnregisterToolWindowContext(VisualizerDataContext context)
    {
        context.MarkDisposed();
        lock (_sync)
        {
            _toolWindowContexts.Remove(context);
        }
    }

    public void TrackTextView(VisualStudioExtensibility extensibility, ITextViewSnapshot textView)
    {
        lock (_sync)
        {
            _extensibility = extensibility;
            var path = textView.Uri.LocalPath;
            _openTextViews[path] = textView;
            _openDocuments[path] = textView.Document;
        }
    }

    public void UntrackTextView(string filePath)
    {
        lock (_sync)
        {
            _openTextViews.Remove(filePath);
            _openDocuments.Remove(filePath);
        }
    }

    public async Task UpdateActiveDocumentAsync(string filePath, string markup, CancellationToken cancellationToken)
    {
        VisualizerDataContext[] snapshot;
        lock (_sync)
        {
            _lastFilePath = filePath;
            _lastMarkup = markup;
            snapshot = [.. _toolWindowContexts];
        }

        foreach (var ctx in snapshot)
        {
            if (ctx.IsDisposed)
            {
                UnregisterToolWindowContext(ctx);
                continue;
            }

            try
            {
                await ctx.UpdateDocumentAsync(filePath, markup, cancellationToken).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                UnregisterToolWindowContext(ctx);
            }
        }
    }

    public async Task<bool> ApplySingleEditAsync(
        string filePath,
        Func<string, JsoncTextEdit?> computeEdit,
        CancellationToken cancellationToken)
    {
        await _editGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            VisualStudioExtensibility? extensibility;
            ITextDocumentSnapshot? doc;
            lock (_sync)
            {
                extensibility = _extensibility;
                _openDocuments.TryGetValue(filePath, out doc);
            }

            if (extensibility is null || doc is null)
                return false;

            var currentText = doc.Text.CopyToString();
            var edit = computeEdit(currentText);
            if (edit is null)
                return false;

            var result = await extensibility.Editor().EditAsync(batch =>
            {
                var editable = doc.AsEditable(batch);
                editable.Replace(new TextRange(doc, edit.Start, edit.Length), edit.Replacement);
            }, cancellationToken).ConfigureAwait(false);

            UpdateDocumentFromEditResponse(filePath, doc, result);
            return result.Succeeded;
        }
        finally
        {
            _editGate.Release();
        }
    }

    public async Task<bool> ApplyTextTransformAsync(
        string filePath,
        Func<string, string?> transform,
        CancellationToken cancellationToken)
    {
        await _editGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            VisualStudioExtensibility? extensibility;
            ITextDocumentSnapshot? doc;
            lock (_sync)
            {
                extensibility = _extensibility;
                _openDocuments.TryGetValue(filePath, out doc);
            }

            if (extensibility is null || doc is null)
                return false;

            var currentText = doc.Text.CopyToString();
            var updatedText = transform(currentText);
            if (updatedText is null || string.Equals(updatedText, currentText, StringComparison.Ordinal))
                return false;

            var prefix = 0;
            var minLen = Math.Min(currentText.Length, updatedText.Length);
            while (prefix < minLen && currentText[prefix] == updatedText[prefix])
                prefix++;

            var suffix = 0;
            while (suffix < (minLen - prefix) &&
                   currentText[currentText.Length - 1 - suffix] == updatedText[updatedText.Length - 1 - suffix])
            {
                suffix++;
            }

            var replaceLen = currentText.Length - prefix - suffix;
            var replacement = updatedText[prefix..(updatedText.Length - suffix)];

            var result = await extensibility.Editor().EditAsync(batch =>
            {
                var editable = doc.AsEditable(batch);
                editable.Replace(new TextRange(doc, prefix, replaceLen), replacement);
            }, cancellationToken).ConfigureAwait(false);

            UpdateDocumentFromEditResponse(filePath, doc, result);
            return result.Succeeded;
        }
        finally
        {
            _editGate.Release();
        }
    }

    private void UpdateDocumentFromEditResponse(string filePath, ITextDocumentSnapshot beforeDoc, EditResponse response)
    {
        if (!response.Succeeded || response.DocumentEditResults is null)
            return;

        if (response.DocumentEditResults.TryGetValue(beforeDoc, out var docResult) && docResult.After is not null)
        {
            lock (_sync)
            {
                _openDocuments[filePath] = docResult.After;
            }
        }
    }

    public async Task NavigateToLineAsync(string filePath, int sourceLine, CancellationToken cancellationToken)
    {
        if (sourceLine < 1)
            return;

        VisualStudioExtensibility? extensibility;
        ITextViewSnapshot? textView;
        lock (_sync)
        {
            extensibility = _extensibility;
            _openTextViews.TryGetValue(filePath, out textView);
        }

        if (extensibility is null || textView is null)
            return;

        try
        {
            var doc = textView.Document;
            var lineIdx = Math.Clamp(sourceLine - 1, 0, Math.Max(0, doc.Lines.Count - 1));
            var pos = doc.Lines[lineIdx].Text.Start;

            await extensibility.Editor().EditAsync(batch =>
            {
                var editableView = textView.AsEditable(batch);
                editableView.SetSelections([new Selection(pos, pos, pos)]);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Non-fatal if document snapshot changed mid-navigation
        }
    }

    public static void EnsureLocalSchema(string filePath, string markup)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(filePath) ||
                !markup.Contains("jsonsharp.schema.json", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var targetDir = Path.GetDirectoryName(filePath);
            if (string.IsNullOrEmpty(targetDir))
                return;

            var targetSchema = Path.Combine(targetDir, "jsonsharp.schema.json");
            var shouldWrite = !File.Exists(targetSchema);

            if (!shouldWrite)
            {
                var head = File.ReadAllText(targetSchema);
                if (head.Contains("draft/2020-12", StringComparison.OrdinalIgnoreCase) ||
                    head.Contains("draft-07", StringComparison.OrdinalIgnoreCase))
                {
                    shouldWrite = true;
                }
            }

            if (!shouldWrite)
                return;

            var asmDir = Path.GetDirectoryName(typeof(PreviewContextRegistry).Assembly.Location);
            if (string.IsNullOrEmpty(asmDir))
                return;

            var bundledSchema = Path.Combine(asmDir, "jsonsharp.schema.json");
            if (File.Exists(bundledSchema))
            {
                File.Copy(bundledSchema, targetSchema, overwrite: true);
            }
        }
        catch
        {
            // Never block editor opening if target directory is read-only
        }
    }
}
