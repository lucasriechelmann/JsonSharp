using System.Diagnostics;
using System.Runtime.InteropServices;

namespace JsonSharp.Demo.Gallery;

/// <summary>
/// Cross-platform OS clipboard writer so Demo "Copy JSON" / "Copy C#" / "Copy Code-Behind"
/// buttons copy snippets straight to the user's clipboard with zero external dependencies.
/// </summary>
public static class SystemClipboard
{
    public static bool SetText(string text)
    {
        if (OperatingSystem.IsWindows())
            return SetWindowsClipboard(text);
        if (OperatingSystem.IsMacOS())
            return PipeToProcess("pbcopy", [], text);
        if (OperatingSystem.IsLinux())
            return PipeToProcess("xclip", ["-selection", "clipboard"], text)
                || PipeToProcess("wl-copy", [], text);
        return false;
    }

    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(nint hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetClipboardData(uint uFormat, nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalLock(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalFree(nint hMem);

    private static bool SetWindowsClipboard(string text)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (OpenClipboard(0))
            {
                nint hGlobal = 0;
                try
                {
                    EmptyClipboard();
                    var bytes = (nuint)((text.Length + 1) * 2);
                    hGlobal = GlobalAlloc(GMEM_MOVEABLE, bytes);
                    if (hGlobal == 0) return false;
                    var locked = GlobalLock(hGlobal);
                    if (locked == 0) { GlobalFree(hGlobal); return false; }
                    try
                    {
                        Marshal.Copy(text.ToCharArray(), 0, locked, text.Length);
                        Marshal.WriteInt16(locked, text.Length * 2, 0);
                    }
                    finally
                    {
                        GlobalUnlock(hGlobal);
                    }

                    if (SetClipboardData(CF_UNICODETEXT, hGlobal) == 0)
                    {
                        GlobalFree(hGlobal);
                        return false;
                    }
                    hGlobal = 0; // OS owns hGlobal now
                    return true;
                }
                finally
                {
                    if (hGlobal != 0) GlobalFree(hGlobal);
                    CloseClipboard();
                }
            }
            Thread.Sleep(15);
        }
        return false;
    }

    private static bool PipeToProcess(string fileName, string[] args, string stdinText)
    {
        try
        {
            var psi = new ProcessStartInfo(fileName)
            {
                RedirectStandardInput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var proc = Process.Start(psi);
            if (proc is null) return false;
            proc.StandardInput.Write(stdinText);
            proc.StandardInput.Close();
            proc.WaitForExit(1500);
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}
