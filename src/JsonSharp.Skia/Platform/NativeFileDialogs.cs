using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using JsonSharp.Core.Platform;

namespace JsonSharp.Skia.Platform;

/// <summary>
/// Cross-platform native OS file open, save, and folder picker dialogs.
/// Uses native Win32 dialogs on Windows (STA thread), <c>osascript</c> on macOS,
/// and <c>zenity</c>/<c>kdialog</c> on Linux.
/// </summary>
public sealed class NativeFileDialogs : INativeDialogService
{
    public static NativeFileDialogs Default { get; } = new();

    public Task<string?> OpenFileAsync(FileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new FileDialogOptions();
        if (OperatingSystem.IsWindows())
            return RunStaAsync(() => Win32OpenFile(options, multiSelect: false).FirstOrDefault(), cancellationToken);
        if (OperatingSystem.IsMacOS())
            return RunMacOpenFileAsync(options, multiSelect: false, cancellationToken).ContinueWith(t => t.Result.FirstOrDefault(), cancellationToken);
        if (OperatingSystem.IsLinux())
            return RunLinuxDialogAsync(options, mode: "open", cancellationToken).ContinueWith(t => t.Result.FirstOrDefault(), cancellationToken);
        return Task.FromResult<string?>(null);
    }

    public Task<IReadOnlyList<string>> OpenFilesAsync(FileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new FileDialogOptions();
        if (OperatingSystem.IsWindows())
            return RunStaAsync<IReadOnlyList<string>>(() => Win32OpenFile(options, multiSelect: true), cancellationToken);
        if (OperatingSystem.IsMacOS())
            return RunMacOpenFileAsync(options, multiSelect: true, cancellationToken);
        if (OperatingSystem.IsLinux())
            return RunLinuxDialogAsync(options, mode: "open-multi", cancellationToken);
        return Task.FromResult<IReadOnlyList<string>>([]);
    }

    public Task<string?> SaveFileAsync(FileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new FileDialogOptions();
        if (OperatingSystem.IsWindows())
            return RunStaAsync(() => Win32SaveFile(options), cancellationToken);
        if (OperatingSystem.IsMacOS())
            return RunMacSaveFileAsync(options, cancellationToken);
        if (OperatingSystem.IsLinux())
            return RunLinuxDialogAsync(options, mode: "save", cancellationToken).ContinueWith(t => t.Result.FirstOrDefault(), cancellationToken);
        return Task.FromResult<string?>(null);
    }

    public Task<string?> PickFolderAsync(FileDialogOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new FileDialogOptions();
        if (OperatingSystem.IsWindows())
            return RunStaAsync(() => Win32PickFolder(options), cancellationToken);
        if (OperatingSystem.IsMacOS())
            return RunMacPickFolderAsync(options, cancellationToken);
        if (OperatingSystem.IsLinux())
            return RunLinuxDialogAsync(options, mode: "folder", cancellationToken).ContinueWith(t => t.Result.FirstOrDefault(), cancellationToken);
        return Task.FromResult<string?>(null);
    }

    /// <summary>Formats <see cref="FileFilter"/> entries into a Win32 double-null-terminated filter string.</summary>
    public static string BuildWin32FilterString(IReadOnlyList<FileFilter>? filters)
    {
        if (filters is null || filters.Count == 0)
            return "All Files (*.*)\0*.*\0\0";

        var sb = new StringBuilder();
        foreach (var f in filters)
        {
            var patterns = f.Extensions.Length == 0
                ? "*.*"
                : string.Join(';', f.Extensions.Select(e =>
                {
                    var trimmed = e.Trim().TrimStart('*').TrimStart('.');
                    return string.IsNullOrEmpty(trimmed) ? "*.*" : "*." + trimmed;
                }));
            sb.Append(f.Name).Append(" (").Append(patterns).Append(")\0").Append(patterns).Append('\0');
        }
        sb.Append('\0');
        return sb.ToString();
    }

    private static Task<T> RunStaAsync<T>(Func<T> func, CancellationToken ct)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                if (ct.IsCancellationRequested)
                {
                    tcs.TrySetCanceled(ct);
                    return;
                }
                tcs.TrySetResult(func());
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        })
        { IsBackground = true };

        if (OperatingSystem.IsWindows())
            thread.SetApartmentState(ApartmentState.STA);

        thread.Start();
        return tcs.Task;
    }

    // ── Windows Native Win32 Implementation ──────────────────────────

    private const int OFN_EXPLORER = 0x00080000;
    private const int OFN_ALLOWMULTISELECT = 0x00000200;
    private const int OFN_FILEMUSTEXIST = 0x00001000;
    private const int OFN_PATHMUSTEXIST = 0x00000800;
    private const int OFN_NOCHANGEDIR = 0x00000008;
    private const int OFN_OVERWRITEPROMPT = 0x00000002;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OPENFILENAME
    {
        public int lStructSize;
        public nint hwndOwner;
        public nint hInstance;
        public nint lpstrFilter;
        public nint lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public nint lpstrFile;
        public int nMaxFile;
        public nint lpstrFileTitle;
        public int nMaxFileTitle;
        public nint lpstrInitialDir;
        public nint lpstrTitle;
        public int Flags;
        public short nFileOffset;
        public short nFileExtension;
        public nint lpstrDefExt;
        public nint lCustData;
        public nint lpfnHook;
        public nint lpTemplateName;
        public nint pvReserved;
        public int dwReserved;
        public int FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetOpenFileNameW(ref OPENFILENAME ofn);

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetSaveFileNameW(ref OPENFILENAME ofn);

    private static List<string> Win32OpenFile(FileDialogOptions options, bool multiSelect)
    {
        const int maxChars = 32768;
        var fileBuf = Marshal.AllocHGlobal(maxChars * 2);
        var filterPtr = Marshal.StringToHGlobalUni(BuildWin32FilterString(options.Filters));
        var titlePtr = options.Title is not null ? Marshal.StringToHGlobalUni(options.Title) : 0;
        var dirPtr = options.InitialDirectory is not null ? Marshal.StringToHGlobalUni(options.InitialDirectory) : 0;

        try
        {
            Marshal.WriteInt16(fileBuf, 0);
            if (!string.IsNullOrEmpty(options.DefaultFileName))
            {
                var chars = options.DefaultFileName.ToCharArray();
                var copyLen = Math.Min(chars.Length, maxChars - 1);
                Marshal.Copy(chars, 0, fileBuf, copyLen);
                Marshal.WriteInt16(fileBuf, copyLen * 2, 0);
            }

            var ofn = new OPENFILENAME
            {
                lStructSize = Marshal.SizeOf<OPENFILENAME>(),
                lpstrFilter = filterPtr,
                nFilterIndex = 1,
                lpstrFile = fileBuf,
                nMaxFile = maxChars,
                lpstrInitialDir = dirPtr,
                lpstrTitle = titlePtr,
                Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NOCHANGEDIR |
                        (multiSelect ? OFN_ALLOWMULTISELECT : 0)
            };

            if (!GetOpenFileNameW(ref ofn))
                return [];

            return ParseWin32FileBuffer(fileBuf, maxChars, multiSelect);
        }
        finally
        {
            Marshal.FreeHGlobal(fileBuf);
            Marshal.FreeHGlobal(filterPtr);
            if (titlePtr != 0) Marshal.FreeHGlobal(titlePtr);
            if (dirPtr != 0) Marshal.FreeHGlobal(dirPtr);
        }
    }

    private static string? Win32SaveFile(FileDialogOptions options)
    {
        const int maxChars = 4096;
        var fileBuf = Marshal.AllocHGlobal(maxChars * 2);
        var filterPtr = Marshal.StringToHGlobalUni(BuildWin32FilterString(options.Filters));
        var titlePtr = options.Title is not null ? Marshal.StringToHGlobalUni(options.Title) : 0;
        var dirPtr = options.InitialDirectory is not null ? Marshal.StringToHGlobalUni(options.InitialDirectory) : 0;

        try
        {
            Marshal.WriteInt16(fileBuf, 0);
            if (!string.IsNullOrEmpty(options.DefaultFileName))
            {
                var chars = options.DefaultFileName.ToCharArray();
                var copyLen = Math.Min(chars.Length, maxChars - 1);
                Marshal.Copy(chars, 0, fileBuf, copyLen);
                Marshal.WriteInt16(fileBuf, copyLen * 2, 0);
            }

            var ofn = new OPENFILENAME
            {
                lStructSize = Marshal.SizeOf<OPENFILENAME>(),
                lpstrFilter = filterPtr,
                nFilterIndex = 1,
                lpstrFile = fileBuf,
                nMaxFile = maxChars,
                lpstrInitialDir = dirPtr,
                lpstrTitle = titlePtr,
                Flags = OFN_EXPLORER | OFN_PATHMUSTEXIST | OFN_OVERWRITEPROMPT | OFN_NOCHANGEDIR
            };

            return GetSaveFileNameW(ref ofn) ? Marshal.PtrToStringUni(fileBuf) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(fileBuf);
            Marshal.FreeHGlobal(filterPtr);
            if (titlePtr != 0) Marshal.FreeHGlobal(titlePtr);
            if (dirPtr != 0) Marshal.FreeHGlobal(dirPtr);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BROWSEINFO
    {
        public nint hwndOwner;
        public nint pidlRoot;
        public nint pszDisplayName;
        public nint lpszTitle;
        public uint ulFlags;
        public nint lpfn;
        public nint lParam;
        public int iImage;
    }

    private const uint BIF_RETURNONLYFSDIRS = 0x0001;
    private const uint BIF_NEWDIALOGSTYLE = 0x0040;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SHBrowseForFolderW(ref BROWSEINFO bi);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool SHGetPathFromIDListW(nint pidl, nint pszPath);

    [DllImport("ole32.dll")]
    private static extern void CoTaskMemFree(nint pv);

    private static string? Win32PickFolder(FileDialogOptions options)
    {
        var displayBuf = Marshal.AllocHGlobal(520);
        var pathBuf = Marshal.AllocHGlobal(520);
        var titlePtr = options.Title is not null ? Marshal.StringToHGlobalUni(options.Title) : 0;
        nint pidl = 0;
        try
        {
            var bi = new BROWSEINFO
            {
                pszDisplayName = displayBuf,
                lpszTitle = titlePtr,
                ulFlags = BIF_RETURNONLYFSDIRS | BIF_NEWDIALOGSTYLE
            };
            pidl = SHBrowseForFolderW(ref bi);
            if (pidl == 0) return null;
            return SHGetPathFromIDListW(pidl, pathBuf) ? Marshal.PtrToStringUni(pathBuf) : null;
        }
        finally
        {
            if (pidl != 0) CoTaskMemFree(pidl);
            Marshal.FreeHGlobal(displayBuf);
            Marshal.FreeHGlobal(pathBuf);
            if (titlePtr != 0) Marshal.FreeHGlobal(titlePtr);
        }
    }

    private static List<string> ParseWin32FileBuffer(nint buf, int maxChars, bool multiSelect)
    {
        if (!multiSelect)
        {
            var single = Marshal.PtrToStringUni(buf);
            return string.IsNullOrEmpty(single) ? [] : [single];
        }

        var parts = new List<string>();
        int offset = 0;
        while (offset < maxChars)
        {
            var s = Marshal.PtrToStringUni(buf + offset * 2);
            if (string.IsNullOrEmpty(s))
                break;
            parts.Add(s);
            offset += s.Length + 1;
        }

        if (parts.Count == 0) return [];
        if (parts.Count == 1) return parts;

        var dir = parts[0];
        var result = new List<string>(parts.Count - 1);
        for (int i = 1; i < parts.Count; i++)
            result.Add(Path.Combine(dir, parts[i]));
        return result;
    }

    // ── macOS (osascript) & Linux (zenity) Fallbacks ─────────────────

    private static async Task<IReadOnlyList<string>> RunMacOpenFileAsync(FileDialogOptions options, bool multiSelect, CancellationToken ct)
    {
        var prompt = options.Title is not null ? $" with prompt \"{options.Title.Replace("\"", "\\\"")}\"" : "";
        var multi = multiSelect ? " with multiple selections allowed" : "";
        var script = multiSelect
            ? $"set fs to choose file{prompt}{multi}\nset out to \"\"\nrepeat with f in fs\nset out to out & (POSIX path of f) & linefeed\nend repeat\nreturn out"
            : $"POSIX path of (choose file{prompt})";
        var output = await RunProcessStdoutAsync("osascript", ["-e", script], ct);
        return output is null ? [] : output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static Task<string?> RunMacSaveFileAsync(FileDialogOptions options, CancellationToken ct)
    {
        var prompt = options.Title is not null ? $" with prompt \"{options.Title.Replace("\"", "\\\"")}\"" : "";
        var defName = options.DefaultFileName is not null ? $" default name \"{options.DefaultFileName.Replace("\"", "\\\"")}\"" : "";
        return RunProcessStdoutAsync("osascript", ["-e", $"POSIX path of (choose file name{prompt}{defName})"], ct);
    }

    private static Task<string?> RunMacPickFolderAsync(FileDialogOptions options, CancellationToken ct)
    {
        var prompt = options.Title is not null ? $" with prompt \"{options.Title.Replace("\"", "\\\"")}\"" : "";
        return RunProcessStdoutAsync("osascript", ["-e", $"POSIX path of (choose folder{prompt})"], ct);
    }

    private static async Task<IReadOnlyList<string>> RunLinuxDialogAsync(FileDialogOptions options, string mode, CancellationToken ct)
    {
        var args = new List<string> { "--file-selection" };
        if (mode == "open-multi") { args.Add("--multiple"); args.Add("--separator=\n"); }
        else if (mode == "save") { args.Add("--save"); args.Add("--confirm-overwrite"); }
        else if (mode == "folder") { args.Add("--directory"); }

        if (!string.IsNullOrWhiteSpace(options.Title))
            args.Add($"--title={options.Title}");
        if (!string.IsNullOrWhiteSpace(options.DefaultFileName))
            args.Add($"--filename={options.DefaultFileName}");

        var output = await RunProcessStdoutAsync("zenity", args, ct);
        return output is null ? [] : output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static async Task<string?> RunProcessStdoutAsync(string fileName, IEnumerable<string> args, CancellationToken ct)
    {
        try
        {
            var psi = new ProcessStartInfo(fileName)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var proc = Process.Start(psi);
            if (proc is null) return null;
            var stdout = await proc.StandardOutput.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);
            return proc.ExitCode == 0 ? stdout.Trim() : null;
        }
        catch
        {
            return null;
        }
    }
}
