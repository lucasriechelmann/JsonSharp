using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JsonSharp.VisualStudio;

internal sealed record VsPreviewRequest(
    string RequestId,
    string Markup,
    string? FilePath,
    string? MockStateJson,
    int Width,
    int Height,
    float Scale);

internal sealed record VsBoundsDto(float X, float Y, float Width, float Height);

internal sealed record VsPreviewNodeDto
{
    public string NodeId { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string? Text { get; init; }
    public string? Label { get; init; }
    public string? Placeholder { get; init; }
    public string? Bind { get; init; }
    public string? OnClick { get; init; }
    public int? SourceLine { get; init; }
    public VsBoundsDto? Bounds { get; init; }
    public string? Background { get; init; }
    public string? Color { get; init; }
    public float? FontSize { get; init; }
    public float? BorderRadius { get; init; }
    public float? Gap { get; init; }
    public string? Src { get; init; }
    public string? Role { get; init; }
    public string? AriaLabel { get; init; }
    public string? Tooltip { get; init; }
    public List<VsPreviewNodeDto> Children { get; init; } = [];
}

internal sealed record VsPreviewResponse
{
    public string? RequestId { get; init; }
    public bool Ok { get; init; }
    public string? Error { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public string? PngBase64 { get; init; }
    public VsPreviewNodeDto? Tree { get; init; }
    public string? ResolvedMockStateJson { get; init; }
    public string[] LoadedComponents { get; init; } = [];
    public string[] AvailableClasses { get; init; } = [];
    public double RenderTimeMs { get; init; }
}

/// <summary>
/// Manages a persistent JsonSharp.PreviewHost (.NET 11 + SkiaSharp) child process over NDJSON stdin/stdout.
/// </summary>
internal sealed class PreviewHostBridge : IDisposable
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _frameDir;
    private Process? _process;
    private int _requestSeq;
    private int _frameSeq;
    private string? _lastFrameFile;

    public PreviewHostBridge()
    {
        _frameDir = Path.Combine(Path.GetTempPath(), "JsonSharpVisualStudioPreview");
        Directory.CreateDirectory(_frameDir);
    }

    public async Task<(VsPreviewResponse Response, string? ImageFilePath)> RenderAsync(
        string markup,
        string? filePath,
        string? mockStateJson,
        int width,
        int height,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureStarted(filePath);
            if (_process is null)
            {
                var asmDir = Path.GetDirectoryName(typeof(PreviewHostBridge).Assembly.Location) ?? AppContext.BaseDirectory;
                return (new VsPreviewResponse
                {
                    Ok = false,
                    Error = $"Could not locate JsonSharp.PreviewHost.dll (checked workspace and bundled '{Path.Combine(asmDir, "PreviewHost")}'). Ensure .NET 11 SDK is installed."
                }, null);
            }

            var reqId = Interlocked.Increment(ref _requestSeq).ToString();
            var req = new VsPreviewRequest(reqId, markup, filePath, mockStateJson, width, height, 1.0f);
            var jsonLine = JsonSerializer.Serialize(req, JsonOpts);

            await _process.StandardInput.WriteLineAsync(jsonLine.AsMemory(), cancellationToken).ConfigureAwait(false);
            await _process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);

            var responseLine = await _process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(responseLine))
            {
                RestartProcess();
                return (new VsPreviewResponse { Ok = false, Error = "PreviewHost closed unexpectedly." }, null);
            }

            var response = JsonSerializer.Deserialize<VsPreviewResponse>(responseLine, JsonOpts)
                ?? new VsPreviewResponse { Ok = false, Error = "Empty response from PreviewHost." };

            string? framePath = null;
            if (response.Ok && !string.IsNullOrEmpty(response.PngBase64))
            {
                var bytes = Convert.FromBase64String(response.PngBase64);
                var frameNum = Interlocked.Increment(ref _frameSeq);
                framePath = Path.Combine(_frameDir, $"preview_{frameNum}.png");
                await File.WriteAllBytesAsync(framePath, bytes, cancellationToken).ConfigureAwait(false);

                // Clean up previous frame file so temp folder stays tidy
                if (_lastFrameFile is not null && File.Exists(_lastFrameFile))
                {
                    try { File.Delete(_lastFrameFile); } catch { /* ignore if WPF is still reading */ }
                }
                _lastFrameFile = framePath;
            }

            return (response, framePath);
        }
        catch (Exception ex)
        {
            RestartProcess();
            return (new VsPreviewResponse { Ok = false, Error = ex.Message }, null);
        }
        finally
        {
            _gate.Release();
        }
    }

    private void EnsureStarted(string? activeFilePath)
    {
        if (_process is { HasExited: false })
            return;

        var hostTarget = FindPreviewHost(activeFilePath);
        if (hostTarget is null)
            return;

        var (fileName, arguments, workDir) = hostTarget.Value;
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            WorkingDirectory = workDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8NoBom,
            StandardOutputEncoding = Utf8NoBom
        };

        _process = Process.Start(psi);
    }

    private static (string FileName, string Args, string WorkDir)? FindPreviewHost(string? activeFilePath)
    {
        var searchRoots = new List<string>();
        if (!string.IsNullOrWhiteSpace(activeFilePath))
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(activeFilePath));
            while (!string.IsNullOrEmpty(dir))
            {
                searchRoots.Add(dir);
                dir = Path.GetDirectoryName(dir);
            }
        }

        // In VisualStudio.Extensibility, AppContext.BaseDirectory points to Visual Studio's ServiceHub folder,
        // while Assembly.Location points to the installed VSIX extension directory where PreviewHost\ lives.
        var asmDir = Path.GetDirectoryName(typeof(PreviewHostBridge).Assembly.Location);
        var extDirs = new[] { asmDir, AppContext.BaseDirectory }
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var startDir in extDirs)
        {
            var cursor = startDir;
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(cursor); i++)
            {
                searchRoots.Add(cursor!);
                cursor = Path.GetDirectoryName(cursor);
            }
        }

        // 1. Prefer workspace/repo PreviewHost build when developing inside the JsonSharp repository
        foreach (var root in searchRoots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string[] dllCandidates =
            [
                Path.Combine(root, "tools", "JsonSharp.PreviewHost", "bin", "Debug", "net11.0", "JsonSharp.PreviewHost.dll"),
                Path.Combine(root, "tools", "JsonSharp.PreviewHost", "bin", "Release", "net11.0", "JsonSharp.PreviewHost.dll"),
                Path.Combine(root, "JsonSharp.PreviewHost", "bin", "Debug", "net11.0", "JsonSharp.PreviewHost.dll")
            ];

            foreach (var dll in dllCandidates)
            {
                if (File.Exists(dll))
                    return ("dotnet", $"\"{dll}\"", Path.GetDirectoryName(dll)!);
            }

            string[] csprojCandidates =
            [
                Path.Combine(root, "tools", "JsonSharp.PreviewHost", "JsonSharp.PreviewHost.csproj"),
                Path.Combine(root, "JsonSharp.PreviewHost", "JsonSharp.PreviewHost.csproj")
            ];

            foreach (var csproj in csprojCandidates)
            {
                if (File.Exists(csproj))
                    return ("dotnet", $"run --project \"{csproj}\"", Path.GetDirectoryName(csproj)!);
            }
        }

        // 2. Fall back to the PreviewHost bundled inside the installed VSIX extension directory
        foreach (var dir in extDirs)
        {
            var bundledDll = Path.Combine(dir!, "PreviewHost", "JsonSharp.PreviewHost.dll");
            if (File.Exists(bundledDll))
                return ("dotnet", $"\"{bundledDll}\"", Path.GetDirectoryName(bundledDll)!);
        }

        return null;
    }

    private void RestartProcess()
    {
        if (_process is not null)
        {
            try { if (!_process.HasExited) _process.Kill(); } catch { }
            _process.Dispose();
            _process = null;
        }
    }

    public void Dispose()
    {
        RestartProcess();
        _gate.Dispose();
    }
}
