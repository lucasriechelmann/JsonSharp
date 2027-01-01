using JsonSharp.Core.Builder;
using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Dialogs;

/// <summary>
/// Awaitable modal dialog service attached to <see cref="UiSession"/>.
/// Renders dialogs through the framework's native <c>Modal</c> overlay stack
/// with backdrop dismissal, Escape handling, and full keyboard/button interaction.
/// </summary>
public sealed class UiDialogService
{
    private sealed class ActiveDialog
    {
        public required string Id { get; init; }
        public required bool DismissOnBackdrop { get; init; }
        public required Func<ElementBuilder> BuildContent { get; init; }
        public required Action Dismiss { get; init; }
    }

    private readonly object _sync = new();
    private readonly List<ActiveDialog> _stack = [];
    private int _seq;

    public event Action? Changed;

    public bool HasOpenDialogs
    {
        get { lock (_sync) return _stack.Count > 0; }
    }

    public int OpenDialogCount
    {
        get { lock (_sync) return _stack.Count; }
    }

    /// <summary>Displays a modal alert with a single OK button and awaits dismissal.</summary>
    public async Task AlertAsync(string title, string message, string okLabel = "OK")
    {
        await ShowAsync<bool>(close =>
            UI.Column(
                UI.Text(title).FontSize(18).Bold().Color("@text"),
                UI.Text(message).FontSize(14).Color("@subtext"),
                UI.Row(
                    UI.Spacer(),
                    UI.Button(okLabel, () => close(true))
                        .Id("dialog-ok-btn")
                        .Background("@accent")
                        .Color("@bg")
                        .Padding(8, 18)
                        .Radius(6)
                        .Bold()
                ).Width("100%").Gap(8)
            )
            .Width(400)
            .Padding(24)
            .Gap(16)
            .Background("@surface")
            .Border(1, "@border")
            .Radius(12)
            .Shadow("0 12 32 #00000066"));
    }

    /// <summary>Displays a modal confirmation dialog and returns <c>true</c> if confirmed, <c>false</c> if cancelled or dismissed.</summary>
    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmLabel = "Confirm",
        string cancelLabel = "Cancel",
        bool isDanger = false)
    {
        return ShowAsync<bool>(close =>
            UI.Column(
                UI.Text(title).FontSize(18).Bold().Color("@text"),
                UI.Text(message).FontSize(14).Color("@subtext"),
                UI.Row(
                    UI.Spacer(),
                    UI.Button(cancelLabel, () => close(false))
                        .Id("dialog-cancel-btn")
                        .Background("@surfaceAlt")
                        .Color("@text")
                        .Padding(8, 16)
                        .Radius(6),
                    UI.Button(confirmLabel, () => close(true))
                        .Id("dialog-confirm-btn")
                        .Background(isDanger ? "@danger" : "@accent")
                        .Color("@bg")
                        .Padding(8, 16)
                        .Radius(6)
                        .Bold()
                ).Width("100%").Gap(10)
            )
            .Width(420)
            .Padding(24)
            .Gap(16)
            .Background("@surface")
            .Border(1, "@border")
            .Radius(12)
            .Shadow("0 12 32 #00000066"));
    }

    /// <summary>Displays a modal text prompt and returns the entered text, or <c>null</c> if cancelled.</summary>
    public Task<string?> PromptAsync(
        string title,
        string? message = null,
        string? placeholder = null,
        string? defaultValue = null,
        string confirmLabel = "OK",
        string cancelLabel = "Cancel")
    {
        var currentText = defaultValue ?? string.Empty;

        return ShowAsync<string?>(close =>
            UI.Column(
                UI.Text(title).FontSize(18).Bold().Color("@text"),
                UI.When(!string.IsNullOrWhiteSpace(message), () => UI.Text(message!).FontSize(13).Color("@subtext")),
                UI.TextInput(currentText, v => currentText = v, placeholder ?? "Type here...")
                    .Id("dialog-prompt-input")
                    .Width("100%")
                    .OnSubmit(() => close(currentText)),
                UI.Row(
                    UI.Spacer(),
                    UI.Button(cancelLabel, () => close(null))
                        .Id("dialog-cancel-btn")
                        .Background("@surfaceAlt")
                        .Color("@text")
                        .Padding(8, 16)
                        .Radius(6),
                    UI.Button(confirmLabel, () => close(currentText))
                        .Id("dialog-confirm-btn")
                        .Background("@accent")
                        .Color("@bg")
                        .Padding(8, 16)
                        .Radius(6)
                        .Bold()
                ).Width("100%").Gap(10)
            )
            .Width(420)
            .Padding(24)
            .Gap(14)
            .Background("@surface")
            .Border(1, "@border")
            .Radius(12)
            .Shadow("0 12 32 #00000066"));
    }

    /// <summary>Shows a custom modal dialog built with the C# Fluent Builder and awaits its typed result.</summary>
    public Task<TResult?> ShowAsync<TResult>(
        Func<Action<TResult?>, ElementBuilder> buildDialog,
        bool dismissOnBackdrop = true)
    {
        ArgumentNullException.ThrowIfNull(buildDialog);

        var tcs = new TaskCompletionSource<TResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var id = $"__dialog_{Interlocked.Increment(ref _seq)}";

        void Complete(TResult? result)
        {
            bool removed;
            lock (_sync)
            {
                removed = _stack.RemoveAll(d => d.Id == id) > 0;
            }
            if (removed)
                Changed?.Invoke();
            tcs.TrySetResult(result);
        }

        var active = new ActiveDialog
        {
            Id = id,
            DismissOnBackdrop = dismissOnBackdrop,
            BuildContent = () => buildDialog(Complete),
            Dismiss = () => Complete(default)
        };

        lock (_sync)
            _stack.Add(active);

        Changed?.Invoke();
        return tcs.Task;
    }

    /// <summary>Dismisses the topmost open dialog (returning <c>default</c> to its awaiter).</summary>
    public bool DismissTopDialog()
    {
        ActiveDialog? top;
        lock (_sync)
        {
            if (_stack.Count == 0) return false;
            top = _stack[^1];
        }
        top.Dismiss();
        return true;
    }

    internal List<UiNode> BuildDialogOverlays(
        UiTheme? theme,
        StyleSheet? styleSheet,
        ComponentRegistry? registry,
        object? state)
    {
        List<ActiveDialog> snapshot;
        lock (_sync)
        {
            if (_stack.Count == 0)
                return [];
            snapshot = [.. _stack];
        }

        var nodes = new List<UiNode>(snapshot.Count);
        for (int i = 0; i < snapshot.Count; i++)
        {
            var dlg = snapshot[i];
            var modal = UI.Modal(dlg.BuildContent()).Id(dlg.Id);
            if (dlg.DismissOnBackdrop)
                modal.OnClose(dlg.Dismiss);
            nodes.Add(modal.Build(theme, styleSheet, registry, state, "__dialogs", i));
        }
        return nodes;
    }
}
