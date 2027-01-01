using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.HotReload;

public sealed record HotReloadSnapshot(
    ElementTemplate MainTemplate,
    Dictionary<string, ElementTemplate> Components,
    StyleSheet StyleSheet,
    UiTheme? Theme);

public sealed class MarkupFileWatcher : IDisposable
{
    private readonly string _mainFilePath;
    private readonly string _viewDir;
    private readonly string? _componentsDir;
    private readonly string? _pagesDir;
    private readonly string? _stylesDir;
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly object _gate = new();
    private Timer? _debounceTimer;
    private bool _disposed;

    public event Action<HotReloadSnapshot>? Reloaded;
    public event Action<string>? ReloadFailed;

    public MarkupFileWatcher(string filePath, string? componentsDirectory = null)
    {
        _mainFilePath = Path.GetFullPath(filePath);
        _viewDir = Path.GetDirectoryName(_mainFilePath)
            ?? throw new ArgumentException($"Cannot determine directory for '{filePath}'.", nameof(filePath));

        _componentsDir = !string.IsNullOrWhiteSpace(componentsDirectory) && Directory.Exists(componentsDirectory)
            ? Path.GetFullPath(componentsDirectory)
            : null;

        var pagesDir = Path.Combine(_viewDir, "Pages");
        _pagesDir = Directory.Exists(pagesDir) ? pagesDir : null;

        var stylesDir = Path.Combine(_viewDir, "Styles");
        _stylesDir = Directory.Exists(stylesDir) ? stylesDir : null;

        AddWatcher(_viewDir, Path.GetFileName(_mainFilePath));
        AddWatcher(_viewDir, "styles.json");
        AddWatcher(_viewDir, "theme.json");
        if (_componentsDir is not null)
            AddWatcher(_componentsDir, "*.jui.json");
        if (_pagesDir is not null)
            AddWatcher(_pagesDir, "*.jui.json");
        if (_stylesDir is not null)
            AddWatcher(_stylesDir, "*.styles.json");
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

                foreach (var subDir in new[] { _componentsDir, _pagesDir })
                {
                    if (subDir is null || !Directory.Exists(subDir)) continue;
                    foreach (var compFile in Directory.EnumerateFiles(subDir, "*.jui.json", SearchOption.TopDirectoryOnly))
                    {
                        var compName = Path.GetFileName(compFile)[..^".jui.json".Length];
                        var compText = ReadAllTextShared(compFile);
                        if (!string.IsNullOrWhiteSpace(compText))
                            components[compName] = JsonMarkupParser.Parse(compText);
                    }
                }

                var sheet = new StyleSheet();
                var globalStyles = Path.Combine(_viewDir, "styles.json");
                if (File.Exists(globalStyles))
                {
                    var sText = ReadAllTextShared(globalStyles);
                    if (!string.IsNullOrWhiteSpace(sText))
                        sheet.LoadFromJson(sText);
                }
                if (_stylesDir is not null && Directory.Exists(_stylesDir))
                {
                    foreach (var sf in Directory.EnumerateFiles(_stylesDir, "*.styles.json", SearchOption.TopDirectoryOnly)
                                 .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    {
                        var sText = ReadAllTextShared(sf);
                        if (!string.IsNullOrWhiteSpace(sText))
                            sheet.LoadFromJson(sText);
                    }
                }

                UiTheme? theme = null;
                var themeFile = Path.Combine(_viewDir, "theme.json");
                if (File.Exists(themeFile))
                {
                    var tText = ReadAllTextShared(themeFile);
                    if (!string.IsNullOrWhiteSpace(tText))
                        theme = UiTheme.LoadFromJson(tText);
                }

                Reloaded?.Invoke(new HotReloadSnapshot(parsedMain, components, sheet, theme));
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
