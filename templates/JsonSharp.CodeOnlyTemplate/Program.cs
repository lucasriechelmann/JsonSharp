using System.ComponentModel;
using System.Runtime.CompilerServices;
using JsonSharp.Core;
using JsonSharp.Core.Builder;
using JsonSharp.Core.Preview;
using JsonSharp.Core.Styling;
using JsonSharp.Skia;
using static JsonSharp.Core.UI;

namespace JsonSharpCodeApp;

public sealed class AppState : INotifyPropertyChanged, IThemeAwareState
{
    private int _count;
    private bool _isDark = true;
    private bool _agree = true;
    private string _note = "Built purely in C# with zero JSON!";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? prop = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }

    public int Count { get => _count; set => Set(ref _count, value); }
    public bool IsDark { get => _isDark; set => Set(ref _isDark, value); }
    public bool Agree { get => _agree; set => Set(ref _agree, value); }
    public string Note { get => _note; set => Set(ref _note, value); }
    public string ActiveTheme => IsDark ? "dark" : "light";
}

public static class Program
{
    public static void Main()
    {
        var state = new AppState();
        var theme = UiTheme.CreateFluent();

        UiSession? sessionRef = null;
        using var session = UiSession.FromBuilder(s => BuildView(s, () => sessionRef), state, theme: theme);
        sessionRef = session;

        using var app = new SkiaApp(session, new SkiaWindowOptions
        {
            Title = "JsonSharpCodeApp — Pure C# Fluent UI",
            Width = 720,
            Height = 520,
            MinWidth = 480,
            MinHeight = 360,
            CenterOnScreen = true
        });
        app.Run();
    }

    [JsonSharpPreview("Main View", Width = 720, Height = 520, ThemePreset = "fluent")]
    public static ElementBuilder Preview() => BuildView(new AppState(), () => null);

    public static ElementBuilder BuildView(AppState s, Func<UiSession?> getSession) =>
        Column(
            Column(
                Text("JsonSharpCodeApp").FontSize(26).Bold().Color("@accent"),
                Text($"Count: {s.Count}").Id("countText").FontSize(34).Bold().Color("@text"),
                ProgressBar(Math.Min(100, s.Count * 10), 100, showLabel: true).Width("100%"),
                Row(
                    Button("-", () => s.Count = Math.Max(0, s.Count - 1)).Padding(8, 18).Radius(6).Background("@surfaceAlt").Color("@text"),
                    Button("+", () => s.Count++).Padding(8, 18).Radius(6).Background("@accent").Color("@accentText").Bold(),
                    Button("Reset", async () =>
                    {
                        var sess = getSession();
                        if (sess is null || await sess.Dialogs.ConfirmAsync("Reset Counter?", "Set count back to 0?", isDanger: true))
                            s.Count = 0;
                    }).Padding(8, 18).Radius(6).Background("@surfaceAlt").Color("@text")
                ).Gap(10),
                Divider("Preferences").Width("100%"),
                TextInput(s.Note, v => s.Note = v, "Quick note...").Width("100%"),
                Row(
                    Toggle(s.IsDark ? "Dark Theme" : "Light Theme", s.IsDark, v => s.IsDark = v),
                    Checkbox("Enable notifications", s.Agree, v => s.Agree = v)
                ).Gap(20).Align("center")
            )
            .Width(440).Padding(28).Gap(16)
            .Background("@surface").Border(1, "@border").Radius(12).Shadow("0 10 28 @shadow")
        )
        .Fill().Center().Background("@bg").Padding(24);
}
