namespace JsonSharp.Core.State;

public enum ToastSeverity
{
    Info,
    Success,
    Warning,
    Error
}

public sealed class ToastMessage
{
    public required string Id { get; init; }
    public required string Message { get; init; }
    public ToastSeverity Severity { get; init; } = ToastSeverity.Info;
    public float TotalSeconds { get; init; } = 3.2f;
    public float RemainingSeconds { get; set; } = 3.2f;
    public float EnterProgress { get; set; }

    public float Opacity
    {
        get
        {
            var fadeIn = Math.Clamp(EnterProgress, 0f, 1f);
            var fadeOut = RemainingSeconds < 0.35f ? Math.Clamp(RemainingSeconds / 0.35f, 0f, 1f) : 1f;
            return MathF.Min(fadeIn, fadeOut);
        }
    }
}

public interface IToastAwareState
{
    ToastHub Toasts { get; }
}

/// <summary>
/// Thread-safe toast/snackbar notification queue that animates and auto-dismisses notifications.
/// </summary>
public sealed class ToastHub
{
    private readonly object _sync = new();
    private readonly List<ToastMessage> _toasts = [];
    private int _nextId = 1;

    public const int MaxVisibleToasts = 5;

    public event Action? Changed;

    public bool HasActiveToasts
    {
        get
        {
            lock (_sync)
                return _toasts.Count > 0;
        }
    }

    public string Info(string message, int durationMs = 3200) => Show(message, ToastSeverity.Info, durationMs);
    public string Success(string message, int durationMs = 3200) => Show(message, ToastSeverity.Success, durationMs);
    public string Warning(string message, int durationMs = 3600) => Show(message, ToastSeverity.Warning, durationMs);
    public string Error(string message, int durationMs = 4500) => Show(message, ToastSeverity.Error, durationMs);

    public string Show(string message, ToastSeverity severity = ToastSeverity.Info, int durationMs = 3200)
    {
        if (string.IsNullOrWhiteSpace(message))
            return string.Empty;

        var secs = MathF.Max(0.8f, durationMs / 1000f);
        string id;
        lock (_sync)
        {
            id = $"toast-{_nextId++}";
            _toasts.Add(new ToastMessage
            {
                Id = id,
                Message = message.Trim(),
                Severity = severity,
                TotalSeconds = secs,
                RemainingSeconds = secs,
                EnterProgress = 0f
            });

            while (_toasts.Count > MaxVisibleToasts)
                _toasts.RemoveAt(0);
        }

        Changed?.Invoke();
        return id;
    }

    public bool Dismiss(string id)
    {
        bool removed;
        lock (_sync)
            removed = _toasts.RemoveAll(t => string.Equals(t.Id, id, StringComparison.Ordinal)) > 0;

        if (removed)
            Changed?.Invoke();
        return removed;
    }

    public void Clear()
    {
        bool hadAny;
        lock (_sync)
        {
            hadAny = _toasts.Count > 0;
            _toasts.Clear();
        }
        if (hadAny)
            Changed?.Invoke();
    }

    public bool Tick(float deltaSeconds)
    {
        if (deltaSeconds <= 0f)
            return HasActiveToasts;

        bool active;
        lock (_sync)
        {
            if (_toasts.Count == 0)
                return false;

            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var t = _toasts[i];
                if (t.EnterProgress < 1f)
                    t.EnterProgress = MathF.Min(1f, t.EnterProgress + deltaSeconds * 6.5f);

                t.RemainingSeconds -= deltaSeconds;
                if (t.RemainingSeconds <= 0f)
                    _toasts.RemoveAt(i);
            }

            active = _toasts.Count > 0;
        }

        return active || deltaSeconds > 0f;
    }

    public IReadOnlyList<ToastMessage> Snapshot()
    {
        lock (_sync)
        {
            if (_toasts.Count == 0)
                return [];

            return _toasts.Select(t => new ToastMessage
            {
                Id = t.Id,
                Message = t.Message,
                Severity = t.Severity,
                TotalSeconds = t.TotalSeconds,
                RemainingSeconds = t.RemainingSeconds,
                EnterProgress = t.EnterProgress
            }).ToArray();
        }
    }
}
