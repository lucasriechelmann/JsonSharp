using JsonSharp.Core;
using JsonSharp.Core.State;

namespace JsonSharp.Demo;

public sealed record TaskItem(int Id, string Title, string Tag, bool Done);

public sealed class DemoState : IThemeAwareState
{
    private int _nextId = 1;

    public State<string> ActivePage { get; } = new("tasks");
    public State<bool> ShowAboutModal { get; } = new(false);
    public State<string> NewTaskText { get; } = new(string.Empty);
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
        if (string.IsNullOrEmpty(text))
            return;

        Tasks.Insert(0, new TaskItem(_nextId++, text, "Custom", Done: false));
        NewTaskText.Value = string.Empty;
        Version.Value++;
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
            Version.Value++;
    }

    public void SetFilter(string filter)
    {
        Filter.Value = filter;
    }

    public void ClearCompleted()
    {
        if (Tasks.RemoveAll(t => t.Done) > 0)
            Version.Value++;
    }

    public void ResetDefaults()
    {
        Tasks.Clear();
        _nextId = 1;
        Filter.Value = "all";
        CardRadius.Value = 12;
        SeedDefaults();
        Version.Value++;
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
