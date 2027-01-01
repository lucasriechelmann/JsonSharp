namespace JsonSharp.Skia;

/// <summary>
/// Runtime controller for inspecting and manipulating the host desktop window
/// (title, size, state, and programmatic close).
/// </summary>
public interface IWindowController
{
    string Title { get; set; }
    int Width { get; }
    int Height { get; }
    bool IsFocused { get; }

    void SetSize(int width, int height);
    void Minimize();
    void Maximize();
    void Restore();
    void Center();
    void Close();
}
