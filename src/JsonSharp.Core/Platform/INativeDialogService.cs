namespace JsonSharp.Core.Platform;

public sealed record FileFilter(string Name, params string[] Extensions);

public sealed record FileDialogOptions(
    string? Title = null,
    string? InitialDirectory = null,
    string? DefaultFileName = null,
    IReadOnlyList<FileFilter>? Filters = null);

/// <summary>
/// Platform-agnostic contract for native OS file open, save, and folder picker dialogs.
/// Provided automatically by desktop hosts (e.g. <c>SkiaApp</c>) and easily mockable in tests.
/// </summary>
public interface INativeDialogService
{
    Task<string?> OpenFileAsync(FileDialogOptions? options = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> OpenFilesAsync(FileDialogOptions? options = null, CancellationToken cancellationToken = default);
    Task<string?> SaveFileAsync(FileDialogOptions? options = null, CancellationToken cancellationToken = default);
    Task<string?> PickFolderAsync(FileDialogOptions? options = null, CancellationToken cancellationToken = default);
}
