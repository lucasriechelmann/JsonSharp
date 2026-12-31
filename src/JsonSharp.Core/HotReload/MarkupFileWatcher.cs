using JsonSharp.Core.Markup;

namespace JsonSharp.Core.HotReload;

public sealed class MarkupFileWatcher : IDisposable
{
    private readonly string _mainFilePath;
    private readonly string? _componentsDir;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly object _gate = new();
    private Timer? _debounceTimer;
    private bool _disposed;

    public event Action<ElementTemplate, Dictionary<string, ElementTemplate>>? Reloaded;
    public event Action<string>? ReloadFailed;

    public MarkupFileWatcher(string filePath, string? componentsDirectory = null)
    {
        _mainFilePath = Path.GetFullPath(filePath);
        _componentsDir = !string.IsNullOrWhiteSpace(componentsDirectory) && Directory.Exists(componentsDirectory)
            ? Path.GetFullPath(componentsDirectory)
            : null;

        var dir = Path.GetDirectoryName(_mainFilePath)
            ?? throw new ArgumentException($"Cannot determine directory for '{filePath}'.", nameof(filePath));
        var fileName = Path.GetFileName(_mainFilePath);

        AddWatcher(dir, fileName);
        if (_componentsDir is not null)
            AddWatcher(_componentsDir, "*.jui.json");
    }

    private void AddWatcher(string dir, string filter)
    {
        var watcher = new FileSystemWatcher(dir)
        {
            Filter = filter,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime,
            EnableRaisingEvents = true
        };
        watcher.Changed += (_, _) => ScheduleReload();
        watcher.Created += (_, _) => ScheduleReload();
        watcher.Deleted += (_, _) => ScheduleReload();
        watcher.Renamed += (_, _) => ScheduleReload();
        _watchers.Add(watcher);
    }

    private void ScheduleReload()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _debounceTimer?.Dispose();
            _debounceTimer = new Timer(_ => TryReload(), null, 75, Timeout.Infinite);
        }
    }

    private void TryReload()
    {
        if (_disposed) return;

        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                var mainContent = ReadAllTextShared(_mainFilePath);
                if (string.IsNullOrWhiteSpace(mainContent))
                {
                    Thread.Sleep(30);
                    continue;
                }

                var parsedMain = JsonMarkupParser.Parse(mainContent);
                var components = new Dictionary<string, ElementTemplate>(StringComparer.OrdinalIgnoreCase);

                if (_componentsDir is not null && Directory.Exists(_componentsDir))
                {
                    foreach (var compFile in Directory.EnumerateFiles(_componentsDir, "*.jui.json", SearchOption.TopDirectoryOnly))
                    {
                        var compName = Path.GetFileName(compFile)[..^".jui.json".Length];
                        var compText = ReadAllTextShared(compFile);
                        if (!string.IsNullOrWhiteSpace(compText))
                            components[compName] = JsonMarkupParser.Parse(compText);
                    }
                }

                Reloaded?.Invoke(parsedMain, components);
                return;
            }
            catch (IOException) when (attempt < 3)
            {
                Thread.Sleep(35);
            }
            catch (Exception ex)
            {
                ReloadFailed?.Invoke(ex.Message);
                return;
            }
        }
    }

    private static string ReadAllTextShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(fs);
        return reader.ReadToEnd();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _debounceTimer?.Dispose();
            _debounceTimer = null;
        }
        foreach (var w in _watchers)
            w.Dispose();
        _watchers.Clear();
    }
}
