using System.ComponentModel;
using System.Runtime.CompilerServices;
using JsonSharp.Core;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;
using JsonSharp.Skia;
using static JsonSharp.Core.UI;

namespace JsonSharpDashboard;

public sealed record TaskRow(string Id, string Title, string Status, int Progress) : ITableRowAccessor
{
    public object? GetCellValue(string key) => key.ToLowerInvariant() switch
    {
        "id" => Id,
        "title" => Title,
        "status" => Status,
        "progress" => $"{Progress}%",
        _ => null
    };
}

public sealed class DashboardState : INotifyPropertyChanged, IThemeAwareState
{
    private bool _dark = true;
    private string _selectedPreset = "catppuccin";
    private readonly List<TaskRow> _rows =
    [
        new("TSK-101", "Design landing dashboard", "Done", 100),
        new("TSK-102", "Wire UiRouter navigation", "In Progress", 75),
        new("TSK-103", "Add native file picker", "Planned", 20)
    ];

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Set<T>(ref T f, T v, [CallerMemberName] string? p = null)
    {
        if (EqualityComparer<T>.Default.Equals(f, v)) return;
        f = v;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
    }

    public bool Dark { get => _dark; set => Set(ref _dark, value); }
    public string SelectedPreset { get => _selectedPreset; set => Set(ref _selectedPreset, value); }
    public string ActiveTheme => Dark ? "dark" : "light";
    public IReadOnlyList<TaskRow> Rows => _rows;

    public void AddTask(string title)
    {
        _rows.Add(new TaskRow($"TSK-{101 + _rows.Count}", title, "Planned", 0));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Rows)));
    }
}

public static class Program
{
    public static void Main()
    {
        var state = new DashboardState();
        var theme = UiTheme.CreateDefault();

        UiSession? sessionRef = null;
        using var session = UiSession.FromBuilder(s =>
            Row(
                // Sidebar
                Column(
                    Text("JsonSharpDashboard").FontSize(18).Bold().Color("@purple"),
                    Divider().Width("100%"),
                    NavButton("Overview", "/", () => sessionRef),
                    NavButton("Tasks", "/tasks", () => sessionRef),
                    NavButton("Settings", "/settings", () => sessionRef),
                    Spacer(),
                    Toggle(s.Dark ? "Dark" : "Light", s.Dark, v => s.Dark = v)
                ).Width(210).Height("100%").Padding(18).Gap(10).Background("@surface").Border(1, "@border"),

                // Routed Page Area
                RouterOutlet().Flex(1).Height("100%")
            ).Fill().Background("@bg"),
            state,
            theme: theme);

        sessionRef = session;

        session.Router
            .Map("/", () => Column(
                Text("Overview").FontSize(24).Bold().Color("@text"),
                Text($"Total items tracked: {state.Rows.Count}").Color("@subtext"),
                Row(
                    Button("+ New Task", async () =>
                    {
                        var title = await session.Dialogs.PromptAsync("Create Task", "Enter a title for the new task:");
                        if (!string.IsNullOrWhiteSpace(title))
                        {
                            state.AddTask(title.Trim());
                            session.Notify($"Added '{title.Trim()}'", JsonSharp.Core.State.ToastSeverity.Success);
                        }
                    }).Background("@accent").Color("@accentText").Padding(10, 18).Radius(8).Bold(),
                    Button("Open File...", async () =>
                    {
                        var picked = session.NativeDialogs is not null
                            ? await session.NativeDialogs.OpenFileAsync(new JsonSharp.Core.Platform.FileDialogOptions("Select File"))
                            : null;
                        if (!string.IsNullOrEmpty(picked))
                            session.Notify($"Selected: {Path.GetFileName(picked)}");
                    }).Background("@surfaceAlt").Color("@text").Padding(10, 18).Radius(8)
                ).Gap(10)
            ).Fill().Padding(28).Gap(16))
            .Map("/tasks", () => Column(
                Text("Tasks").FontSize(24).Bold().Color("@text"),
                Table(
                    [
                        new TableColumn("id", "ID", Width: 90),
                        new TableColumn("title", "Title", Flex: 1),
                        new TableColumn("status", "Status", Width: 120),
                        new TableColumn("progress", "Progress", Width: 90, Align: TextAlign.Right)
                    ],
                    state.Rows.Cast<object?>()
                ).Flex(1).Width("100%").Background("@surface").Border(1, "@border").Radius(10)
            ).Fill().Padding(28).Gap(16))
            .Map("/settings", () => Column(
                Text("Settings").FontSize(24).Bold().Color("@text"),
                Text("Appearance & Preferences").Color("@subtext"),
                RadioGroup(
                    state.SelectedPreset,
                    v => state.SelectedPreset = v,
                    [new("catppuccin", "Catppuccin"), new("fluent", "Fluent (Win11)"), new("nord", "Nord")],
                    direction: "column")
            ).Fill().Padding(28).Gap(14));

        session.Router.Navigate("/");

        using var app = new SkiaApp(session, new SkiaWindowOptions
        {
            Title = "JsonSharpDashboard — Multi-Page Starter",
            Width = 1040,
            Height = 680,
            MinWidth = 720,
            MinHeight = 480,
            CenterOnScreen = true
        });
        app.Run();
    }

    private static JsonSharp.Core.Builder.ElementBuilder NavButton(string label, string route, Func<UiSession?> getSession)
    {
        var active = string.Equals(getSession()?.Router.CurrentPath, route, StringComparison.OrdinalIgnoreCase);
        return Button(label, () => getSession()?.Router.Navigate(route))
            .Width("100%")
            .Padding(10, 14)
            .Radius(8)
            .Background(active ? "@accent" : "@surfaceAlt")
            .Color(active ? "@accentText" : "@text");
    }
}
