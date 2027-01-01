using JsonSharp.Core;
using JsonSharp.Core.State;

namespace JsonSharpApp;

public sealed class AppState : IThemeAwareState
{
    public State<int> Count { get; } = new(0);
    public State<bool> IsDarkMode { get; } = new(true);

    public string ActiveTheme => IsDarkMode.Value ? "dark" : "light";

    public void Increment() => Count.Value++;
    public void Decrement() => Count.Value--;
    public void Reset() => Count.Value = 0;
}
