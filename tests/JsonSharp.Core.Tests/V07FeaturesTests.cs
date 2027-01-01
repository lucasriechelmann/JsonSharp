using JsonSharp.Core;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;

namespace JsonSharp.Core.Tests;

public sealed class V07FeaturesTests
{
    private sealed class AsyncFormState : IToastAwareState
    {
        public ToastHub Toasts { get; } = new();
        public State<string> Email { get; } = new(string.Empty);
        public State<bool> IsBusy { get; } = new(false);
        public int SubmitCount { get; private set; }
        public int AsyncRuns { get; private set; }

        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Submit() => SubmitCount++;

        public async Task LoadAsync()
        {
            AsyncRuns++;
            IsBusy.Value = true;
            await Gate.Task;
            IsBusy.Value = false;
            Toasts.Success("Loaded!");
        }

        public async Task FailAsync()
        {
            await Task.Yield();
            throw new InvalidOperationException("Server timeout");
        }
    }

    [Fact]
    public async Task AsyncAction_TracksBusyState_PreventsDoubleClick_AndNotifiesOnCompletion()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            { "type": "Button", "id": "load-btn", "label": "Load", "onClick": "LoadAsync" }
          ]
        }
        """;

        var state = new AsyncFormState();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Update(new Size(640, 480));

        var btn = session.Root!.Children[0];
        Assert.False(btn.IsBusy);

        // First click starts async task
        Assert.True(session.DispatchClick(btn));
        Assert.True(btn.IsBusy);
        Assert.True(session.HasPendingAsyncActions);
        Assert.Equal(1, state.AsyncRuns);

        // Duplicate click while busy is ignored
        Assert.False(session.DispatchClick(btn));
        Assert.Equal(1, state.AsyncRuns);

        // Release async task and pump UI queue
        state.Gate.SetResult();
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (session.HasPendingAsyncActions && DateTime.UtcNow < deadline)
        {
            session.Update(new Size(640, 480));
            await Task.Delay(10);
        }

        session.Update(new Size(640, 480));
        Assert.False(session.HasPendingAsyncActions);
        Assert.False(session.Root!.Children[0].IsBusy);
        Assert.Single(session.Toasts.Snapshot());
        Assert.Equal(ToastSeverity.Success, session.Toasts.Snapshot()[0].Severity);
    }

    [Fact]
    public async Task AsyncAction_CatchesException_AndEmitsErrorToast()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            { "type": "Button", "id": "fail-btn", "label": "Fail", "onClick": "FailAsync" }
          ]
        }
        """;

        var state = new AsyncFormState();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Update(new Size(640, 480));

        Assert.True(session.DispatchClick(session.Root!.Children[0]));

        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (session.Toasts.Snapshot().Count == 0 && DateTime.UtcNow < deadline)
        {
            session.Update(new Size(640, 480));
            await Task.Delay(10);
        }

        var toasts = session.Toasts.Snapshot();
        Assert.Single(toasts);
        Assert.Equal(ToastSeverity.Error, toasts[0].Severity);
        Assert.Contains("Server timeout", toasts[0].Message);
    }

    [Fact]
    public void ValidationRules_BlockInvalidSubmit_AndClearOnceValid()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            {
              "type": "TextInput",
              "id": "email-input",
              "bind": "email",
              "validation": {
                "required": true,
                "minLength": 5,
                "pattern": "^[^@]+@[^@]+$",
                "message": "Enter a valid email"
              },
              "onSubmit": "Submit"
            }
          ]
        }
        """;

        var state = new AsyncFormState();
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Update(new Size(640, 480));

        var input = session.Root!.Children[0];
        Assert.True(input.IsValid); // Untouched initially

        // Submitting empty fails validation and blocks Submit()
        Assert.False(session.DispatchSubmit(input));
        Assert.False(input.IsValid);
        Assert.Equal("Enter a valid email", input.EffectiveError);
        Assert.Equal(0, state.SubmitCount);

        // Typing invalid email stays invalid
        session.UpdateInputText(input, "abc");
        Assert.False(input.IsValid);

        // Typing valid email clears error and allows submit
        session.UpdateInputText(input, "user@test.dev");
        Assert.True(input.IsValid);
        Assert.True(session.DispatchSubmit(input));
        Assert.Equal(1, state.SubmitCount);
    }

    [Fact]
    public void ToastHub_AnimatesAndAutoDismisses_AndRespectsMaxLimit()
    {
        var hub = new ToastHub();
        for (int i = 0; i < 8; i++)
            hub.Info($"Toast {i}", durationMs: 1000);

        Assert.Equal(ToastHub.MaxVisibleToasts, hub.Snapshot().Count);

        // Advance past enter animation
        Assert.True(hub.Tick(0.25f));
        Assert.True(hub.Snapshot()[0].EnterProgress >= 1f);

        // Advance past 1.0s lifetime -> auto-dismissed
        hub.Tick(0.9f);
        Assert.Empty(hub.Snapshot());
        Assert.False(hub.HasActiveToasts);
    }

    [Fact]
    public void DisabledDirective_PreventsFocusAndClicks()
    {
        const string markup = """
        {
          "type": "Column",
          "children": [
            { "type": "Button", "id": "btn", "label": "Save", "disabled": "{{isBusy}}", "onClick": "Submit" }
          ]
        }
        """;

        var state = new AsyncFormState();
        state.IsBusy.Value = true;
        using var session = new UiSession(JsonMarkupParser.Parse(markup), state);
        session.Update(new Size(640, 480));

        var btn = session.Root!.Children[0];
        Assert.True(btn.IsDisabled);
        Assert.False(btn.IsFocusable);
        Assert.False(session.DispatchClick(btn));
        Assert.Equal(0, state.SubmitCount);

        state.IsBusy.Value = false;
        session.Update(new Size(640, 480));
        Assert.False(btn.IsDisabled);
        Assert.True(btn.IsFocusable);
        Assert.True(session.DispatchClick(btn));
        Assert.Equal(1, state.SubmitCount);
    }
}
