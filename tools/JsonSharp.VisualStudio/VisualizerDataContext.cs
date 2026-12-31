using System.Runtime.Serialization;
using System.Text;
using Microsoft.VisualStudio.Extensibility.UI;

namespace JsonSharp.VisualStudio;

[DataContract]
internal sealed class VisualizerDataContext : NotifyPropertyChangedObject
{
    private readonly PreviewHostBridge _bridge;

    private string? _activeFilePath;
    private string _activeMarkup = string.Empty;
    private string? _customMockJson;
    private int _viewportWidth = 960;
    private int _viewportHeight = 720;

    private string _activeFileName = "Open a .jui.json file to preview";
    private string _statusText = "Idle";
    private string _errorText = string.Empty;
    private bool _hasError;
    private string _previewImagePath = string.Empty;
    private string _nodeTreeText = "No nodes rendered yet.";
    private string _mockStateEditorText = string.Empty;
    private string _viewportLabel = "960 × 720";

    public VisualizerDataContext(PreviewHostBridge bridge)
    {
        _bridge = bridge;

        RefreshCommand = new AsyncCommand((_, ct) => RenderCurrentAsync(ct));
        ApplyMockCommand = new AsyncCommand((_, ct) =>
        {
            _customMockJson = string.IsNullOrWhiteSpace(MockStateEditorText) ? null : MockStateEditorText;
            return RenderCurrentAsync(ct);
        });
        ResetMockCommand = new AsyncCommand((_, ct) =>
        {
            _customMockJson = null;
            MockStateEditorText = string.Empty;
            return RenderCurrentAsync(ct);
        });
        SetDesktopCommand = new AsyncCommand((_, ct) => SetViewportAsync(960, 720, ct));
        SetWideCommand = new AsyncCommand((_, ct) => SetViewportAsync(1280, 800, ct));
        SetCompactCommand = new AsyncCommand((_, ct) => SetViewportAsync(640, 480, ct));
        SetMobileCommand = new AsyncCommand((_, ct) => SetViewportAsync(420, 780, ct));
    }

    [DataMember]
    public string ActiveFileName { get => _activeFileName; set => SetProperty(ref _activeFileName, value); }

    [DataMember]
    public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }

    [DataMember]
    public string ErrorText { get => _errorText; set => SetProperty(ref _errorText, value); }

    [DataMember]
    public bool HasError { get => _hasError; set => SetProperty(ref _hasError, value); }

    [DataMember]
    public string PreviewImagePath { get => _previewImagePath; set => SetProperty(ref _previewImagePath, value); }

    [DataMember]
    public string NodeTreeText { get => _nodeTreeText; set => SetProperty(ref _nodeTreeText, value); }

    [DataMember]
    public string MockStateEditorText { get => _mockStateEditorText; set => SetProperty(ref _mockStateEditorText, value); }

    [DataMember]
    public string ViewportLabel { get => _viewportLabel; set => SetProperty(ref _viewportLabel, value); }

    [DataMember]
    public AsyncCommand RefreshCommand { get; }

    [DataMember]
    public AsyncCommand ApplyMockCommand { get; }

    [DataMember]
    public AsyncCommand ResetMockCommand { get; }

    [DataMember]
    public AsyncCommand SetDesktopCommand { get; }

    [DataMember]
    public AsyncCommand SetWideCommand { get; }

    [DataMember]
    public AsyncCommand SetCompactCommand { get; }

    [DataMember]
    public AsyncCommand SetMobileCommand { get; }

    public async Task UpdateDocumentAsync(string filePath, string markup, CancellationToken cancellationToken)
    {
        if (!string.Equals(_activeFilePath, filePath, StringComparison.OrdinalIgnoreCase))
        {
            _activeFilePath = filePath;
            _customMockJson = null;
            MockStateEditorText = string.Empty;
        }

        _activeMarkup = markup;
        ActiveFileName = Path.GetFileName(filePath);
        await RenderCurrentAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SetViewportAsync(int width, int height, CancellationToken ct)
    {
        _viewportWidth = width;
        _viewportHeight = height;
        ViewportLabel = $"{width} × {height}";
        await RenderCurrentAsync(ct).ConfigureAwait(false);
    }

    public async Task RenderCurrentAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_activeMarkup))
            return;

        StatusText = "Rendering...";
        var (response, imagePath) = await _bridge.RenderAsync(
            _activeMarkup,
            _activeFilePath,
            _customMockJson,
            _viewportWidth,
            _viewportHeight,
            cancellationToken).ConfigureAwait(false);

        if (_customMockJson is null && !string.IsNullOrWhiteSpace(response.ResolvedMockStateJson) && string.IsNullOrEmpty(MockStateEditorText))
        {
            MockStateEditorText = response.ResolvedMockStateJson;
        }

        if (response.Ok && !string.IsNullOrEmpty(imagePath))
        {
            HasError = false;
            ErrorText = string.Empty;
            PreviewImagePath = imagePath;
            StatusText = $"{response.RenderTimeMs:0.0} ms  •  {response.LoadedComponents.Length} components";
            NodeTreeText = FormatNodeTree(response.Tree);
        }
        else
        {
            HasError = true;
            ErrorText = response.Error ?? "Unknown render error.";
            StatusText = "Error";
        }
    }

    private static string FormatNodeTree(VsPreviewNodeDto? root)
    {
        if (root is null)
            return "No nodes.";

        var sb = new StringBuilder();
        Walk(root, 0, sb);
        return sb.ToString();

        static void Walk(VsPreviewNodeDto node, int depth, StringBuilder sb)
        {
            sb.Append(' ', depth * 2);
            sb.Append(node.Type);

            var snippet = node.Label ?? node.Text;
            if (!string.IsNullOrWhiteSpace(snippet))
            {
                var trimmed = snippet.Length > 26 ? snippet[..26] + "…" : snippet;
                sb.Append($" \"{trimmed}\"");
            }

            if (node.Bounds is not null)
                sb.Append($"  [{node.Bounds.Width:0}×{node.Bounds.Height:0}]");

            if (node.SourceLine.HasValue)
                sb.Append($"  L{node.SourceLine.Value}");

            sb.AppendLine();

            foreach (var child in node.Children)
                Walk(child, depth + 1, sb);
        }
    }
}
