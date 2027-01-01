using JsonSharp.Core;
using JsonSharp.Core.State;

namespace JsonSharp.Demo;

public sealed record TaskItem(int Id, string Title, string Tag, bool Done);

public sealed class DemoState : IThemeAwareState, IToastAwareState
{
    private int _nextId = 1;

    public ToastHub Toasts { get; } = new();

    public State<string> ActivePage { get; } = new("tasks");
    public State<bool> ShowAboutModal { get; } = new(false);
    public State<string> NewTaskText { get; } = new(string.Empty);
    public State<string> TaskInputError { get; } = new(string.Empty);
    public State<bool> IsSyncing { get; } = new(false);
    public State<string> Filter { get; } = new("all");
    public State<bool> IsDarkMode { get; } = new(true);
    public State<int> CardRadius { get; } = new(12);
    public State<int> Version { get; } = new(0);

    public string ActiveTheme => IsDarkMode.Value ? "dark" : "light";

    public List<TaskItem> Tasks { get; } = [];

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
    }

    public void Navigate(string page) => ActivePage.Value = page;
    public void OpenAbout() => ShowAboutModal.Value = true;
    public void CloseAbout() => ShowAboutModal.Value = false;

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
}
