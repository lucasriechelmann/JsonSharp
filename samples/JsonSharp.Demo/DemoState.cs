using JsonSharp.Core;
using JsonSharp.Core.State;

namespace JsonSharp.Demo;

public sealed record TaskItem(int Id, string Title, string Tag, bool Done);
public sealed record BacklogItem(int Id, string Title, string Owner, string Status, string Priority, int Points);
public sealed record CommandEntry(string Id, string Title, string Hint);

public sealed class DemoState : IThemeAwareState, IToastAwareState
{
    private int _nextId = 1;

    public ToastHub Toasts { get; } = new();

    public State<string> ActivePage { get; } = new("tasks");
    public State<bool> ShowAboutModal { get; } = new(false);
    public State<bool> ShowCommandPalette { get; } = new(false);
    public State<string> CommandQuery { get; } = new(string.Empty);
    public State<string> NewTaskText { get; } = new(string.Empty);
    public State<string> TaskInputError { get; } = new(string.Empty);
    public State<bool> IsSyncing { get; } = new(false);
    public State<string> Filter { get; } = new("all");
    public State<bool> IsDarkMode { get; } = new(true);
    public State<int> CardRadius { get; } = new(12);
    public State<int> Version { get; } = new(0);

    // v0.8 Virtualized 5,000-row DataTable state
    public State<string> BacklogSearch { get; } = new(string.Empty);
    public State<string> SortColumn { get; } = new("id");
    public State<string> SortDirection { get; } = new("asc");
    public State<int> SelectedBacklogId { get; } = new(0);

    private readonly List<BacklogItem> _backlog = [];
    private string _cachedQueryKey = string.Empty;
    private IReadOnlyList<BacklogItem> _cachedFilteredBacklog = [];

    public string ActiveTheme => IsDarkMode.Value ? "dark" : "light";

    public List<TaskItem> Tasks { get; } = [];

    public IReadOnlyList<BacklogItem> FilteredBacklog
    {
        get
        {
            var key = $"{BacklogSearch.Value}|{SortColumn.Value}|{SortDirection.Value}";
            if (string.Equals(key, _cachedQueryKey, StringComparison.Ordinal))
                return _cachedFilteredBacklog;

            var q = BacklogSearch.Value.Trim();
            IEnumerable<BacklogItem> seq = string.IsNullOrEmpty(q)
                ? _backlog
                : _backlog.Where(b =>
                    b.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    b.Owner.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    b.Status.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    b.Priority.Contains(q, StringComparison.OrdinalIgnoreCase));

            var desc = string.Equals(SortDirection.Value, "desc", StringComparison.OrdinalIgnoreCase);
            seq = SortColumn.Value.ToLowerInvariant() switch
            {
                "title" => desc ? seq.OrderByDescending(b => b.Title) : seq.OrderBy(b => b.Title),
                "owner" => desc ? seq.OrderByDescending(b => b.Owner) : seq.OrderBy(b => b.Owner),
                "status" => desc ? seq.OrderByDescending(b => b.Status) : seq.OrderBy(b => b.Status),
                "priority" => desc ? seq.OrderByDescending(b => b.Priority) : seq.OrderBy(b => b.Priority),
                "points" => desc ? seq.OrderByDescending(b => b.Points) : seq.OrderBy(b => b.Points),
                _ => desc ? seq.OrderByDescending(b => b.Id) : seq.OrderBy(b => b.Id)
            };

            _cachedFilteredBacklog = seq.ToList();
            _cachedQueryKey = key;
            return _cachedFilteredBacklog;
        }
    }

    public int FilteredBacklogCount => FilteredBacklog.Count;

    private static readonly CommandEntry[] AllCommands =
    [
        new("nav-tasks", "Go to Tasks Board", "Ctrl+1"),
        new("nav-data", "Go to Data Explorer (5,000 rows)", "Ctrl+2"),
        new("nav-settings", "Go to Appearance & Settings", "Ctrl+3"),
        new("toggle-theme", "Toggle Dark / Light Theme", "Ctrl+Shift+D"),
        new("sync-tasks", "Sync Workspace Tasks (Async)", "Action"),
        new("clear-done", "Clear Completed Tasks", "Action"),
        new("about", "Open About JsonSharp", "Info")
    ];

    public IReadOnlyList<CommandEntry> FilteredCommands
    {
        get
        {
            var q = CommandQuery.Value.Trim();
            if (string.IsNullOrEmpty(q))
                return AllCommands;
            return AllCommands.Where(c => c.Title.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    public int TotalCount => Tasks.Count;
    public int CompletedCount => Tasks.Count(t => t.Done);
    public int ActiveCount => Tasks.Count(t => !t.Done);
    public int ProgressPercent => Tasks.Count == 0 ? 0 : (int)Math.Round(CompletedCount * 100.0 / Tasks.Count);

    public IReadOnlyList<TaskItem> VisibleTasks => Filter.Value switch
    {
        "active" => Tasks.Where(t => !t.Done).ToList(),
        "done" => Tasks.Where(t => t.Done).ToList(),
        _ => Tasks
    };

    public int VisibleCount => VisibleTasks.Count;

    public DemoState()
    {
        SeedDefaults();
        SeedBacklog();
    }

    public void Navigate(string page) => ActivePage.Value = page;
    public void OpenAbout() => ShowAboutModal.Value = true;
    public void CloseAbout() => ShowAboutModal.Value = false;

    public void ToggleCommandPalette()
    {
        ShowCommandPalette.Value = !ShowCommandPalette.Value;
        if (ShowCommandPalette.Value)
            CommandQuery.Value = string.Empty;
    }

    public void CloseCommandPalette() => ShowCommandPalette.Value = false;

    public void ToggleDarkMode()
    {
        IsDarkMode.Value = !IsDarkMode.Value;
        Toasts.Info($"Switched to {ActiveTheme} theme");
    }

    public void RunCommand(string commandId)
    {
        ShowCommandPalette.Value = false;
        CommandQuery.Value = string.Empty;
        switch (commandId)
        {
            case "nav-tasks": Navigate("tasks"); break;
            case "nav-data": Navigate("data"); break;
            case "nav-settings": Navigate("settings"); break;
            case "toggle-theme": ToggleDarkMode(); break;
            case "sync-tasks": _ = SyncTasksAsync(); break;
            case "clear-done": ClearCompleted(); break;
            case "about": OpenAbout(); break;
        }
    }

    public void DuplicateTask(int id)
    {
        var idx = Tasks.FindIndex(t => t.Id == id);
        if (idx < 0) return;
        var orig = Tasks[idx];
        Tasks.Insert(idx + 1, new TaskItem(_nextId++, $"{orig.Title} (copy)", orig.Tag, Done: false));
        Version.Value++;
        Toasts.Success("Duplicated task");
    }

    public void ReorderTask(int sourceId, int targetId)
    {
        if (sourceId == targetId) return;
        var srcIdx = Tasks.FindIndex(t => t.Id == sourceId);
        var dstIdx = Tasks.FindIndex(t => t.Id == targetId);
        if (srcIdx < 0 || dstIdx < 0) return;
        var item = Tasks[srcIdx];
        Tasks.RemoveAt(srcIdx);
        Tasks.Insert(dstIdx, item);
        Version.Value++;
        Toasts.Info($"Moved \"{item.Title}\"");
    }

    public void ClearBacklogSearch() => BacklogSearch.Value = string.Empty;

    public void ToggleSort(string column)
    {
        if (string.Equals(SortColumn.Value, column, StringComparison.OrdinalIgnoreCase))
        {
            SortDirection.Value = SortDirection.Value == "asc" ? "desc" : "asc";
        }
        else
        {
            SortColumn.Value = column;
            SortDirection.Value = "asc";
        }
    }

    public void SelectBacklogRow(BacklogItem row)
    {
        SelectedBacklogId.Value = row.Id;
        Toasts.Info($"Selected #{row.Id}: {row.Title}");
    }

    public void AddTask()
    {
        var text = NewTaskText.Value.Trim();
        if (text.Length < 3)
        {
            TaskInputError.Value = "Task title must be at least 3 characters.";
            Toasts.Warning("Enter at least 3 characters to add a task.");
            return;
        }

        TaskInputError.Value = string.Empty;
        Tasks.Insert(0, new TaskItem(_nextId++, text, "Custom", Done: false));
        NewTaskText.Value = string.Empty;
        Version.Value++;
        Toasts.Success($"Added \"{text}\"");
    }

    public async Task SyncTasksAsync()
    {
        if (IsSyncing.Value) return;
        IsSyncing.Value = true;
        Toasts.Info("Syncing tasks in background...");

        try
        {
            await Task.Delay(750);
            Tasks.Insert(0, new TaskItem(_nextId++, $"Synced note #{_nextId - 1} ({DateTime.Now:HH:mm:ss})", "Async", Done: false));
            Version.Value++;
            Toasts.Success("Workspace tasks synced!");
        }
        finally
        {
            IsSyncing.Value = false;
        }
    }

    public async Task SaveSettingsAsync()
    {
        if (IsSyncing.Value) return;
        IsSyncing.Value = true;
        Toasts.Info("Saving appearance preferences...");

        try
        {
            await Task.Delay(500);
            Toasts.Success($"Saved ({ActiveTheme} theme, {CardRadius.Value}px radius)");
        }
        finally
        {
            IsSyncing.Value = false;
        }
    }

    public void ToggleTask(int id)
    {
        var idx = Tasks.FindIndex(t => t.Id == id);
        if (idx < 0) return;
        Tasks[idx] = Tasks[idx] with { Done = !Tasks[idx].Done };
        Version.Value++;
    }

    public void DeleteTask(int id)
    {
        if (Tasks.RemoveAll(t => t.Id == id) > 0)
        {
            Version.Value++;
            Toasts.Info("Task removed.");
        }
    }

    public void SetFilter(string filter)
    {
        Filter.Value = filter;
    }

    public void ClearCompleted()
    {
        var removed = Tasks.RemoveAll(t => t.Done);
        if (removed > 0)
        {
            Version.Value++;
            Toasts.Success($"Cleared {removed} completed task{(removed == 1 ? "" : "s")}.");
        }
    }

    public void ResetDefaults()
    {
        Tasks.Clear();
        _nextId = 1;
        Filter.Value = "all";
        CardRadius.Value = 12;
        TaskInputError.Value = string.Empty;
        SeedDefaults();
        Version.Value++;
        Toasts.Info("Demo data restored to defaults.");
    }

    private void SeedDefaults()
    {
        Seed("Design JSONC markup parser & style primitives", "Core", done: true);
        Seed("Build 2-pass Flexbox-lite layout engine", "Layout", done: true);
        Seed("Wire Silk.NET OpenGL + SkiaSharp GPU canvas", "Skia", done: true);
        Seed("Add Global styles.json, Themes, Transitions & Typed $model", "v0.3", done: true);
        Seed("Add Image widget, Modal overlay & Multi-Page Sidebar", "v0.4", done: true);
        Seed("Click Settings in the sidebar or About to test Modal!", "Demo", done: false);
        Seed("Click any widget in VS Code Visualizer to edit properties live", "IDE", done: false);
    }

    private void Seed(string title, string tag, bool done)
    {
        Tasks.Add(new TaskItem(_nextId++, title, tag, done));
    }

    private void SeedBacklog()
    {
        string[] prefixes = ["Optimize", "Refactor", "Implement", "Audit", "Benchmark", "Design", "Stabilize", "Document"];
        string[] areas = ["Skia GPU Batching", "Layout Engine", "Roslyn Generator", "VirtualList Slicer", "Theme Tokens", "Form Validator", "Hot Reload", "VS Code Bridge"];
        string[] owners = ["Lucas", "Elena", "Marcus", "Priya", "Noah", "Sofia"];
        string[] statuses = ["Open", "In Progress", "In Review", "Done"];
        string[] priorities = ["P0", "P1", "P2", "P3"];
        int[] points = [1, 2, 3, 5, 8, 13];

        for (int i = 1; i <= 5000; i++)
        {
            var title = $"{prefixes[i % prefixes.Length]} {areas[(i * 3) % areas.Length]} #{i}";
            _backlog.Add(new BacklogItem(
                Id: i,
                Title: title,
                Owner: owners[i % owners.Length],
                Status: statuses[(i * 7) % statuses.Length],
                Priority: priorities[(i * 5) % priorities.Length],
                Points: points[i % points.Length]));
        }
    }
}
