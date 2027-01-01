using JsonSharp.Core;

namespace JsonSharp.Skia;

/// <summary>
/// Multi-window desktop application coordinator managing a primary window and any number of
/// secondary/tool/settings windows sharing reactive state, themes, and stylesheets.
/// Each window runs its own isolated OpenGL + SkiaSharp rendering context on a dedicated thread.
/// </summary>
public sealed class SkiaApplication : IDisposable
{
    private sealed class ManagedWindow
    {
        public required UiSession Session { get; init; }
        public required SkiaApp App { get; init; }
        public Thread? Thread { get; set; }
    }

    private readonly object _sync = new();
    private readonly List<ManagedWindow> _windows = [];
    private ManagedWindow? _mainWindow;
    private bool _disposed;

    public event Action<IWindowController>? WindowOpened;
    public event Action<IWindowController>? WindowClosed;

    public IWindowController? MainWindow
    {
        get { lock (_sync) return _mainWindow?.App.WindowController; }
    }

    public IReadOnlyList<IWindowController> Windows
    {
        get
        {
            lock (_sync)
                return _windows.Select(w => w.App.WindowController).ToList();
        }
    }

    public int OpenWindowCount
    {
        get { lock (_sync) return _windows.Count; }
    }

    /// <summary>Registers the primary application window (executed on the calling thread when <see cref="Run"/> is invoked).</summary>
    public SkiaApp SetMainWindow(UiSession session, SkiaWindowOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        var app = new SkiaApp(session, options);
        var entry = new ManagedWindow { Session = session, App = app };
        lock (_sync)
        {
            _mainWindow = entry;
            if (!_windows.Contains(entry))
                _windows.Add(entry);
        }
        return app;
    }

    /// <summary>
    /// Opens a secondary window (e.g. Settings, Inspector, Detached View) on its own UI/GL thread.
    /// Set <paramref name="startImmediately"/> to <c>false</c> to register without launching an OS window (useful in headless tests).
    /// </summary>
    public IWindowController OpenWindow(
        UiSession session,
        SkiaWindowOptions? options = null,
        bool startImmediately = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var app = new SkiaApp(session, options);
        var entry = new ManagedWindow { Session = session, App = app };
        lock (_sync)
            _windows.Add(entry);

        WindowOpened?.Invoke(app.WindowController);

        if (startImmediately)
        {
            var thread = new Thread(() =>
            {
                try
                {
                    app.Run();
                }
                finally
                {
                    RemoveWindow(entry);
                    app.Dispose();
                }
            })
            {
                IsBackground = true,
                Name = $"JsonSharp-Window-{options?.Title ?? "Secondary"}"
            };

            if (OperatingSystem.IsWindows())
                thread.SetApartmentState(ApartmentState.STA);

            entry.Thread = thread;
            thread.Start();
        }

        return app.WindowController;
    }

    /// <summary>Runs the primary window loop until closed, then cleanly shuts down all secondary windows.</summary>
    public void Run()
    {
        ManagedWindow? main;
        lock (_sync) main = _mainWindow;
        if (main is null)
            throw new InvalidOperationException("Call SetMainWindow(...) before calling Run().");

        WindowOpened?.Invoke(main.App.WindowController);
        try
        {
            main.App.Run();
        }
        finally
        {
            RemoveWindow(main);
            CloseAll();
        }
    }

    /// <summary>Switches the active theme palette (e.g. <c>"dark"</c> / <c>"light"</c>) across every open window.</summary>
    public void SetThemePaletteAll(string paletteName)
    {
        List<ManagedWindow> snapshot;
        lock (_sync) snapshot = [.. _windows];
        foreach (var w in snapshot)
            w.Session.SetThemePalette(paletteName);
    }

    /// <summary>Triggers a tree reconciliation &amp; redraw across every open window.</summary>
    public void InvalidateAll()
    {
        List<ManagedWindow> snapshot;
        lock (_sync) snapshot = [.. _windows];
        foreach (var w in snapshot)
            w.Session.MarkTreeDirty();
    }

    /// <summary>Requests closure of all open windows.</summary>
    public void CloseAll()
    {
        List<ManagedWindow> snapshot;
        lock (_sync) snapshot = [.. _windows];
        foreach (var w in snapshot)
        {
            try { w.App.Close(); } catch { }
        }
    }

    private void RemoveWindow(ManagedWindow entry)
    {
        bool removed;
        lock (_sync)
            removed = _windows.Remove(entry);
        if (removed)
            WindowClosed?.Invoke(entry.App.WindowController);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CloseAll();
        List<ManagedWindow> snapshot;
        lock (_sync)
        {
            snapshot = [.. _windows];
            _windows.Clear();
            _mainWindow = null;
        }
        foreach (var w in snapshot)
            w.App.Dispose();
    }
}
