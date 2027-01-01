using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.Extensibility.UI;

namespace JsonSharp.VisualStudio;

[DataContract]
internal sealed class VisualizerDataContext : NotifyPropertyChangedObject
{
    private readonly PreviewHostBridge _bridge;
    private readonly PreviewContextRegistry _registry;

    private string? _activeFilePath;
    private string _activeMarkup = string.Empty;
    private string? _customMockJson;
    private int _viewportWidth = 960;
    private int _viewportHeight = 720;
    private volatile bool _isDisposed;

    private VsPreviewNodeDto? _lastTree;
    private readonly Dictionary<string, VsPreviewNodeDto> _nodesById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, VsPreviewNodeDto?> _parentById = new(StringComparer.Ordinal);
    private string? _selectedNodeId;
    private int? _selectedSourceLine;
    private JsoncNodeRawProps? _loadedRawProps;
    private bool _isPopulatingProperties;

    private string _activeFileName = "Open a .jui.json file to preview";
    private string _statusText = "Idle";
    private string _errorText = string.Empty;
    private bool _hasError;
    private string _previewImagePath = string.Empty;
    private double _renderWidth = 960;
    private double _renderHeight = 720;
    private string _mockStateEditorText = string.Empty;
    private string _viewportLabel = "960 × 720";
    private bool _isActualSize;
    private string _zoomLabel = "Fit";

    private bool _showToolbox = true;
    private bool _showRightPanel = true;
    private bool _showPropertiesTab = true;
    private bool _showOutlineTab;
    private bool _showMockTab;
    private bool _hasCustomComponents;

    private bool _hasSelectedNode;
    private bool _canDeleteSelected;
    private string _selectedNodeHeader = "Click any widget to edit properties";
    private string _insertTargetLabel = "Into: Root (L1)";

    private string _propId = string.Empty;
    private string _propText = string.Empty;
    private string _propLabel = string.Empty;
    private string _propPlaceholder = string.Empty;
    private string _propClass = string.Empty;
    private string _propBind = string.Empty;
    private string _propOnClick = string.Empty;
    private string _propTooltip = string.Empty;
    private string _propBackground = string.Empty;
    private string _propColor = string.Empty;
    private string _propFontSize = string.Empty;
    private string _propFontWeight = string.Empty;
    private string _propBorderRadius = string.Empty;
    private string _propPadding = string.Empty;
    private string _propGap = string.Empty;
    private string _propWidth = string.Empty;
    private string _propHeight = string.Empty;
    private string _propAlign = string.Empty;
    private string _propJustify = string.Empty;
    private string _propBackgroundPreview = "Transparent";
    private string _propColorPreview = "Transparent";
    private bool _showClassPicker;
    private bool _showBackgroundPicker;
    private bool _showColorPicker;

    // Interactive Paint-style HSV + RGB + Alpha + Hex color picker state
    private bool _syncingColorPicker;
    private double _pickerHue = 267;
    private double _pickerSat = 33;
    private double _pickerVal = 97;
    private int _pickerRed = 203;
    private int _pickerGreen = 166;
    private int _pickerBlue = 247;
    private int _pickerAlpha = 255;
    private string _pickerHexInput = "#CBA6F7";
    private string _pickerPreviewHex = "#FFCBA6F7";
    private string _pickerPureHueHex = "#FF8C00FF";
    private string _pickerSatColorHex = "#FFCBA6F7";

    private static readonly Dictionary<string, string> ThemeTokenHexMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["@bg"] = "#181825",
        ["@surface"] = "#1E1E2E",
        ["@surfaceAlt"] = "#313244",
        ["@surfaceHover"] = "#45475A",
        ["@surfacePressed"] = "#585B70",
        ["@border"] = "#313244",
        ["@borderDone"] = "#2A3F32",
        ["@text"] = "#CDD6F4",
        ["@muted"] = "#A6ADC8",
        ["@subtle"] = "#6C7086",
        ["@accent"] = "#89B4FA",
        ["@accentHover"] = "#B4BEFE",
        ["@accentPressed"] = "#74C7EC",
        ["@accentText"] = "#11111B",
        ["@purple"] = "#CBA6F7",
        ["@success"] = "#A6E3A1",
        ["@warning"] = "#F9E2AF",
        ["@danger"] = "#F38BA8",
        ["transparent"] = "Transparent"
    };

    private static readonly (string Value, string Hex, string Label)[] PaletteSwatches =
    [
        // Theme tokens (row 1)
        ("@bg", "#181825", "@bg (#181825)"),
        ("@surface", "#1E1E2E", "@surface (#1E1E2E)"),
        ("@surfaceAlt", "#313244", "@surfaceAlt (#313244)"),
        ("@border", "#45475A", "@border (#45475A)"),
        ("@text", "#CDD6F4", "@text (#CDD6F4)"),
        ("@muted", "#A6ADC8", "@muted (#A6ADC8)"),
        ("@accent", "#89B4FA", "@accent (#89B4FA)"),
        ("@purple", "#CBA6F7", "@purple (#CBA6F7)"),
        ("@success", "#A6E3A1", "@success (#A6E3A1)"),
        ("@warning", "#F9E2AF", "@warning (#F9E2AF)"),
        ("@danger", "#F38BA8", "@danger (#F38BA8)"),
        ("transparent", "#00000000", "transparent"),
        // Standard hex palette (row 2)
        ("#FFFFFF", "#FFFFFF", "#FFFFFF (White)"),
        ("#E2E8F0", "#E2E8F0", "#E2E8F0 (Light Gray)"),
        ("#64748B", "#64748B", "#64748B (Slate)"),
        ("#11111B", "#11111B", "#11111B (Midnight)"),
        ("#EF4444", "#EF4444", "#EF4444 (Red)"),
        ("#F97316", "#F97316", "#F97316 (Orange)"),
        ("#EAB308", "#EAB308", "#EAB308 (Yellow)"),
        ("#22C55E", "#22C55E", "#22C55E (Green)"),
        ("#14B8A6", "#14B8A6", "#14B8A6 (Teal)"),
        ("#06B6D4", "#06B6D4", "#06B6D4 (Cyan)"),
        ("#3B82F6", "#3B82F6", "#3B82F6 (Blue)"),
        ("#EC4899", "#EC4899", "#EC4899 (Pink)")
    ];

    public bool IsDisposed => _isDisposed;

    public void MarkDisposed() => _isDisposed = true;

    public VisualizerDataContext(PreviewHostBridge bridge, PreviewContextRegistry registry)
    {
        _bridge = bridge;
        _registry = registry;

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
        ToggleZoomCommand = new AsyncCommand((_, _) =>
        {
            IsActualSize = !IsActualSize;
            ZoomLabel = IsActualSize ? "100%" : "Fit";
            return Task.CompletedTask;
        });
        ToggleToolboxCommand = new AsyncCommand((_, _) =>
        {
            ShowToolbox = !ShowToolbox;
            return Task.CompletedTask;
        });
        ToggleRightPanelCommand = new AsyncCommand((_, _) =>
        {
            ShowRightPanel = !ShowRightPanel;
            return Task.CompletedTask;
        });
        SelectPropertiesTabCommand = new AsyncCommand((_, _) =>
        {
            SetRightTab(properties: true, outline: false, mock: false);
            return Task.CompletedTask;
        });
        SelectOutlineTabCommand = new AsyncCommand((_, _) =>
        {
            SetRightTab(properties: false, outline: true, mock: false);
            return Task.CompletedTask;
        });
        SelectMockTabCommand = new AsyncCommand((_, _) =>
        {
            SetRightTab(properties: false, outline: false, mock: true);
            return Task.CompletedTask;
        });
        ApplyPropertiesCommand = new AsyncCommand((_, ct) => ApplySelectedPropertiesAsync(ct));
        MoveUpCommand = new AsyncCommand((_, ct) => MoveSelectedNodeAsync(-1, ct));
        MoveDownCommand = new AsyncCommand((_, ct) => MoveSelectedNodeAsync(1, ct));
        DeleteSelectedCommand = new AsyncCommand((_, ct) => DeleteSelectedNodeAsync(ct));
        ToggleClassPickerCommand = new AsyncCommand((_, _) =>
        {
            ShowClassPicker = !ShowClassPicker;
            return Task.CompletedTask;
        });
        ToggleBackgroundPickerCommand = new AsyncCommand((_, _) =>
        {
            ShowBackgroundPicker = !ShowBackgroundPicker;
            if (ShowBackgroundPicker)
            {
                ShowColorPicker = false;
                LoadColorPickerFromValue(_propBackground);
            }
            return Task.CompletedTask;
        });
        ToggleColorPickerCommand = new AsyncCommand((_, _) =>
        {
            ShowColorPicker = !ShowColorPicker;
            if (ShowColorPicker)
            {
                ShowBackgroundPicker = false;
                LoadColorPickerFromValue(_propColor);
            }
            return Task.CompletedTask;
        });
        ApplyBackgroundPickerColorCommand = new AsyncCommand((_, _) =>
        {
            PropBackground = _pickerHexInput;
            ShowBackgroundPicker = false;
            return Task.CompletedTask;
        });
        ApplyForegroundPickerColorCommand = new AsyncCommand((_, _) =>
        {
            PropColor = _pickerHexInput;
            ShowColorPicker = false;
            return Task.CompletedTask;
        });

        ClassOptions = new ObservableList<string>();
        ClassChips = new ObservableList<ClassChipItem>();
        ColorOptions = new ObservableList<string>(ThemeTokenHexMap.Keys);
        FontWeightOptions = new ObservableList<string> { "normal", "medium", "semibold", "bold" };
        AlignOptions = new ObservableList<string> { "start", "center", "end", "stretch" };
        JustifyOptions = new ObservableList<string> { "start", "center", "end", "space-between", "space-around", "space-evenly" };
        FontSizeOptions = new ObservableList<string> { "11", "12", "14", "16", "18", "20", "24", "28", "32", "36", "48" };
        BorderRadiusOptions = new ObservableList<string> { "0", "4", "6", "8", "12", "16", "24", "999" };
        PaddingOptions = new ObservableList<string> { "0", "4", "8", "12", "16", "20", "24", "32", "[8, 16]", "[12, 20]" };
        GapOptions = new ObservableList<string> { "0", "4", "8", "10", "12", "16", "20", "24", "32" };
        SizeOptions = new ObservableList<string> { "auto", "100%", "50%", "120", "200", "240", "320", "420" };

        BackgroundSwatches = new ObservableList<ColorSwatchItem>(
            PaletteSwatches.Select(s => new ColorSwatchItem(s.Value, s.Hex, s.Label, _ =>
            {
                PropBackground = s.Value;
                ShowBackgroundPicker = false;
                return Task.CompletedTask;
            })));

        ColorSwatches = new ObservableList<ColorSwatchItem>(
            PaletteSwatches.Select(s => new ColorSwatchItem(s.Value, s.Hex, s.Label, _ =>
            {
                PropColor = s.Value;
                ShowColorPicker = false;
                return Task.CompletedTask;
            })));

        LayoutToolboxItems = new ObservableList<ToolboxWidgetItem>
        {
            MakeToolboxItem("Column", "▮", "Layout", "Vertical flex container"),
            MakeToolboxItem("Row", "▬", "Layout", "Horizontal flex container"),
            MakeToolboxItem("Grid", "⊞", "Layout", "Responsive multi-column grid"),
            MakeToolboxItem("Wrap", "≋", "Layout", "Wrapping flow container"),
            MakeToolboxItem("Box", "▢", "Layout", "Styled card or container"),
            MakeToolboxItem("ScrollView", "↕", "Layout", "Scrollable viewport container"),
            MakeToolboxItem("Spacer", "·", "Layout", "Fixed or flexible spacing")
        };

        ControlsToolboxItems = new ObservableList<ToolboxWidgetItem>
        {
            MakeToolboxItem("Text", "T", "Controls", "Text label with {{binding}}"),
            MakeToolboxItem("Button", "▣", "Controls", "Clickable action button"),
            MakeToolboxItem("TextInput", "⌨", "Controls", "Editable text input field"),
            MakeToolboxItem("TextArea", "¶", "Controls", "Multi-line scrollable text editor"),
            MakeToolboxItem("PasswordInput", "••", "Controls", "Masked password input with reveal toggle"),
            MakeToolboxItem("NumberInput", "#", "Controls", "Numeric stepper input with min/max/step"),
            MakeToolboxItem("Checkbox", "☑", "Controls", "Checkable box with optional indeterminate"),
            MakeToolboxItem("RadioGroup", "◎", "Controls", "Single-selection radio option group"),
            MakeToolboxItem("Toggle", "◉", "Controls", "Boolean switch toggle"),
            MakeToolboxItem("Slider", "⊶", "Controls", "Numeric range slider"),
            MakeToolboxItem("Select", "▾", "Controls", "Dropdown option selector"),
            MakeToolboxItem("Tabs", "▭", "Controls", "Underline or pill tab navigation bar"),
            MakeToolboxItem("ProgressBar", "▰", "Controls", "Determinate or indeterminate progress bar"),
            MakeToolboxItem("Spinner", "◌", "Controls", "Animated rotating loading spinner"),
            MakeToolboxItem("Divider", "─", "Controls", "Horizontal or vertical separator")
        };

        DataToolboxItems = new ObservableList<ToolboxWidgetItem>
        {
            MakeToolboxItem("Table", "▤", "Data", "Sortable data table"),
            MakeToolboxItem("VirtualList", "☰", "Data", "Virtualized high-FPS list"),
            MakeToolboxItem("Image", "🖼", "Media", "Bitmap image widget"),
            MakeToolboxItem("Svg", "★", "Media", "Vector SVG path icon"),
            MakeToolboxItem("Modal", "❏", "Overlay", "Conditional dialog overlay")
        };

        CustomToolboxItems = new ObservableList<ToolboxWidgetItem>();
        HitTargets = new ObservableList<CanvasHitTargetItem>();
        OutlineItems = new ObservableList<OutlineNodeItem>();
    }

    private ToolboxWidgetItem MakeToolboxItem(string name, string glyph, string category, string description)
        => new(name, glyph, category, description, ct => InsertWidgetAsync(name, ct));

    [DataMember] public string ActiveFileName { get => _activeFileName; set => SetProperty(ref _activeFileName, value); }
    [DataMember] public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }
    [DataMember] public string ErrorText { get => _errorText; set => SetProperty(ref _errorText, value); }
    [DataMember] public bool HasError { get => _hasError; set => SetProperty(ref _hasError, value); }
    [DataMember] public string PreviewImagePath { get => _previewImagePath; set => SetProperty(ref _previewImagePath, value); }
    [DataMember] public double RenderWidth { get => _renderWidth; set => SetProperty(ref _renderWidth, value); }
    [DataMember] public double RenderHeight { get => _renderHeight; set => SetProperty(ref _renderHeight, value); }
    [DataMember] public string MockStateEditorText { get => _mockStateEditorText; set => SetProperty(ref _mockStateEditorText, value); }
    [DataMember] public string ViewportLabel { get => _viewportLabel; set => SetProperty(ref _viewportLabel, value); }
    [DataMember] public bool IsActualSize { get => _isActualSize; set => SetProperty(ref _isActualSize, value); }
    [DataMember] public string ZoomLabel { get => _zoomLabel; set => SetProperty(ref _zoomLabel, value); }

    [DataMember] public bool ShowToolbox { get => _showToolbox; set => SetProperty(ref _showToolbox, value); }
    [DataMember] public bool ShowRightPanel { get => _showRightPanel; set => SetProperty(ref _showRightPanel, value); }
    [DataMember] public bool ShowPropertiesTab { get => _showPropertiesTab; set => SetProperty(ref _showPropertiesTab, value); }
    [DataMember] public bool ShowOutlineTab { get => _showOutlineTab; set => SetProperty(ref _showOutlineTab, value); }
    [DataMember] public bool ShowMockTab { get => _showMockTab; set => SetProperty(ref _showMockTab, value); }
    [DataMember] public bool HasCustomComponents { get => _hasCustomComponents; set => SetProperty(ref _hasCustomComponents, value); }

    [DataMember] public bool HasSelectedNode { get => _hasSelectedNode; set => SetProperty(ref _hasSelectedNode, value); }
    [DataMember] public bool CanDeleteSelected { get => _canDeleteSelected; set => SetProperty(ref _canDeleteSelected, value); }
    [DataMember] public string SelectedNodeHeader { get => _selectedNodeHeader; set => SetProperty(ref _selectedNodeHeader, value); }
    [DataMember] public string InsertTargetLabel { get => _insertTargetLabel; set => SetProperty(ref _insertTargetLabel, value); }

    [DataMember] public string PropId { get => _propId; set => SetEditableProp(ref _propId, value, false, "id"); }
    [DataMember] public string PropText { get => _propText; set => SetEditableProp(ref _propText, value, false, "text"); }
    [DataMember] public string PropLabel { get => _propLabel; set => SetEditableProp(ref _propLabel, value, false, "label"); }
    [DataMember] public string PropPlaceholder { get => _propPlaceholder; set => SetEditableProp(ref _propPlaceholder, value, false, "placeholder"); }
    [DataMember] public string PropClass { get => _propClass; set { SetEditableProp(ref _propClass, value, false, "class"); SyncClassChipCheckedStates(); } }
    [DataMember] public string PropBind { get => _propBind; set => SetEditableProp(ref _propBind, value, false, "bind"); }
    [DataMember] public string PropOnClick { get => _propOnClick; set => SetEditableProp(ref _propOnClick, value, false, "onClick"); }
    [DataMember] public string PropTooltip { get => _propTooltip; set => SetEditableProp(ref _propTooltip, value, false, "tooltip"); }
    [DataMember] public string PropBackground { get => _propBackground; set { SetEditableProp(ref _propBackground, value, true, "background"); PropBackgroundPreview = ResolvePreviewColorBrush(_propBackground); } }
    [DataMember] public string PropColor { get => _propColor; set { SetEditableProp(ref _propColor, value, true, "color"); PropColorPreview = ResolvePreviewColorBrush(_propColor); } }
    [DataMember] public string PropBackgroundPreview { get => _propBackgroundPreview; set => SetProperty(ref _propBackgroundPreview, value); }
    [DataMember] public string PropColorPreview { get => _propColorPreview; set => SetProperty(ref _propColorPreview, value); }
    [DataMember] public bool ShowClassPicker { get => _showClassPicker; set => SetProperty(ref _showClassPicker, value); }
    [DataMember] public bool ShowBackgroundPicker { get => _showBackgroundPicker; set => SetProperty(ref _showBackgroundPicker, value); }
    [DataMember] public bool ShowColorPicker { get => _showColorPicker; set => SetProperty(ref _showColorPicker, value); }

    // SelectedItem bindings for editable ComboBoxes so clicking a dropdown item commits immediately without waiting for LostFocus
    [DataMember] public string? SelectedClassOption { get => ClassOptions.Contains(_propClass) ? _propClass : null; set { if (value is not null) PropClass = value; } }
    [DataMember] public string? SelectedBackgroundOption { get => ColorOptions.Contains(_propBackground) ? _propBackground : null; set { if (value is not null) PropBackground = value; } }
    [DataMember] public string? SelectedColorOption { get => ColorOptions.Contains(_propColor) ? _propColor : null; set { if (value is not null) PropColor = value; } }
    [DataMember] public string? SelectedFontSizeOption { get => FontSizeOptions.Contains(_propFontSize) ? _propFontSize : null; set { if (value is not null) PropFontSize = value; } }
    [DataMember] public string? SelectedFontWeightOption { get => FontWeightOptions.Contains(_propFontWeight) ? _propFontWeight : null; set { if (value is not null) PropFontWeight = value; } }
    [DataMember] public string? SelectedBorderRadiusOption { get => BorderRadiusOptions.Contains(_propBorderRadius) ? _propBorderRadius : null; set { if (value is not null) PropBorderRadius = value; } }
    [DataMember] public string? SelectedPaddingOption { get => PaddingOptions.Contains(_propPadding) ? _propPadding : null; set { if (value is not null) PropPadding = value; } }
    [DataMember] public string? SelectedGapOption { get => GapOptions.Contains(_propGap) ? _propGap : null; set { if (value is not null) PropGap = value; } }
    [DataMember] public string? SelectedWidthOption { get => SizeOptions.Contains(_propWidth) ? _propWidth : null; set { if (value is not null) PropWidth = value; } }
    [DataMember] public string? SelectedHeightOption { get => SizeOptions.Contains(_propHeight) ? _propHeight : null; set { if (value is not null) PropHeight = value; } }
    [DataMember] public string? SelectedAlignOption { get => AlignOptions.Contains(_propAlign) ? _propAlign : null; set { if (value is not null) PropAlign = value; } }
    [DataMember] public string? SelectedJustifyOption { get => JustifyOptions.Contains(_propJustify) ? _propJustify : null; set { if (value is not null) PropJustify = value; } }

    [DataMember] public ObservableList<string> ClassOptions { get; }
    [DataMember] public ObservableList<ClassChipItem> ClassChips { get; }
    [DataMember] public ObservableList<string> ColorOptions { get; }
    [DataMember] public ObservableList<string> FontWeightOptions { get; }
    [DataMember] public ObservableList<string> AlignOptions { get; }
    [DataMember] public ObservableList<string> JustifyOptions { get; }
    [DataMember] public ObservableList<string> FontSizeOptions { get; }
    [DataMember] public ObservableList<string> BorderRadiusOptions { get; }
    [DataMember] public ObservableList<string> PaddingOptions { get; }
    [DataMember] public ObservableList<string> GapOptions { get; }
    [DataMember] public ObservableList<string> SizeOptions { get; }
    [DataMember] public ObservableList<ColorSwatchItem> BackgroundSwatches { get; }
    [DataMember] public ObservableList<ColorSwatchItem> ColorSwatches { get; }

    [DataMember] public AsyncCommand ToggleClassPickerCommand { get; }
    [DataMember] public AsyncCommand ToggleBackgroundPickerCommand { get; }
    [DataMember] public AsyncCommand ToggleColorPickerCommand { get; }
    [DataMember] public AsyncCommand ApplyBackgroundPickerColorCommand { get; }
    [DataMember] public AsyncCommand ApplyForegroundPickerColorCommand { get; }

    [DataMember] public double PickerHue { get => _pickerHue; set { if (SetProperty(ref _pickerHue, Math.Clamp(value, 0, 360)) && !_syncingColorPicker) SyncFromHsv(); } }
    [DataMember] public double PickerSat { get => _pickerSat; set { if (SetProperty(ref _pickerSat, Math.Clamp(value, 0, 100)) && !_syncingColorPicker) SyncFromHsv(); } }
    [DataMember] public double PickerVal { get => _pickerVal; set { if (SetProperty(ref _pickerVal, Math.Clamp(value, 0, 100)) && !_syncingColorPicker) SyncFromHsv(); } }
    [DataMember] public int PickerRed { get => _pickerRed; set { if (SetProperty(ref _pickerRed, Math.Clamp(value, 0, 255)) && !_syncingColorPicker) SyncFromRgb(); } }
    [DataMember] public int PickerGreen { get => _pickerGreen; set { if (SetProperty(ref _pickerGreen, Math.Clamp(value, 0, 255)) && !_syncingColorPicker) SyncFromRgb(); } }
    [DataMember] public int PickerBlue { get => _pickerBlue; set { if (SetProperty(ref _pickerBlue, Math.Clamp(value, 0, 255)) && !_syncingColorPicker) SyncFromRgb(); } }
    [DataMember] public int PickerAlpha { get => _pickerAlpha; set { if (SetProperty(ref _pickerAlpha, Math.Clamp(value, 0, 255)) && !_syncingColorPicker) SyncFromRgb(); } }
    [DataMember] public string PickerHexInput { get => _pickerHexInput; set { if (SetProperty(ref _pickerHexInput, value ?? string.Empty) && !_syncingColorPicker) LoadColorPickerFromValue(value); } }
    [DataMember] public string PickerPreviewHex { get => _pickerPreviewHex; set => SetProperty(ref _pickerPreviewHex, value); }
    [DataMember] public string PickerPureHueHex { get => _pickerPureHueHex; set => SetProperty(ref _pickerPureHueHex, value); }
    [DataMember] public string PickerSatColorHex { get => _pickerSatColorHex; set => SetProperty(ref _pickerSatColorHex, value); }

    private void LoadColorPickerFromValue(string? raw)
    {
        var resolved = ResolvePreviewColorBrush(raw);
        if (!TryParseWpfHex(resolved, out var a, out var r, out var g, out var b))
        {
            a = 255; r = 203; g = 166; b = 247;
        }

        _syncingColorPicker = true;
        try
        {
            var (h, s, v) = RgbToHsv(r, g, b);
            PickerHue = Math.Round(h, 1);
            PickerSat = Math.Round(s, 1);
            PickerVal = Math.Round(v, 1);
            PickerRed = r;
            PickerGreen = g;
            PickerBlue = b;
            PickerAlpha = a;
            UpdatePickerDerivedStrings(r, g, b, a, h, s);
        }
        finally
        {
            _syncingColorPicker = false;
        }
    }

    private void SyncFromHsv()
    {
        _syncingColorPicker = true;
        try
        {
            var (r, g, b) = HsvToRgb(_pickerHue, _pickerSat, _pickerVal);
            PickerRed = r;
            PickerGreen = g;
            PickerBlue = b;
            UpdatePickerDerivedStrings(r, g, b, (byte)_pickerAlpha, _pickerHue, _pickerSat);
        }
        finally
        {
            _syncingColorPicker = false;
        }
    }

    private void SyncFromRgb()
    {
        _syncingColorPicker = true;
        try
        {
            var (h, s, v) = RgbToHsv((byte)_pickerRed, (byte)_pickerGreen, (byte)_pickerBlue);
            PickerHue = Math.Round(h, 1);
            PickerSat = Math.Round(s, 1);
            PickerVal = Math.Round(v, 1);
            UpdatePickerDerivedStrings((byte)_pickerRed, (byte)_pickerGreen, (byte)_pickerBlue, (byte)_pickerAlpha, h, s);
        }
        finally
        {
            _syncingColorPicker = false;
        }
    }

    private void UpdatePickerDerivedStrings(byte r, byte g, byte b, byte a, double h, double s)
    {
        PickerHexInput = a == 255
            ? $"#{r:X2}{g:X2}{b:X2}"
            : $"#{r:X2}{g:X2}{b:X2}{a:X2}";
        PickerPreviewHex = $"#{a:X2}{r:X2}{g:X2}{b:X2}";

        var (hr, hg, hb) = HsvToRgb(h, 100, 100);
        PickerPureHueHex = $"#FF{hr:X2}{hg:X2}{hb:X2}";

        var (sr, sg, sb) = HsvToRgb(h, s, 100);
        PickerSatColorHex = $"#FF{sr:X2}{sg:X2}{sb:X2}";
    }

    private static bool TryParseWpfHex(string value, out byte a, out byte r, out byte g, out byte b)
    {
        a = 255; r = 0; g = 0; b = 0;
        if (string.IsNullOrWhiteSpace(value) || !value.StartsWith('#'))
            return false;

        var hex = value[1..];
        if (hex.Length == 3 &&
            byte.TryParse($"{hex[0]}{hex[0]}", System.Globalization.NumberStyles.HexNumber, null, out r) &&
            byte.TryParse($"{hex[1]}{hex[1]}", System.Globalization.NumberStyles.HexNumber, null, out g) &&
            byte.TryParse($"{hex[2]}{hex[2]}", System.Globalization.NumberStyles.HexNumber, null, out b))
        {
            return true;
        }

        if (hex.Length == 6 &&
            byte.TryParse(hex[0..2], System.Globalization.NumberStyles.HexNumber, null, out r) &&
            byte.TryParse(hex[2..4], System.Globalization.NumberStyles.HexNumber, null, out g) &&
            byte.TryParse(hex[4..6], System.Globalization.NumberStyles.HexNumber, null, out b))
        {
            return true;
        }

        if (hex.Length == 8 &&
            byte.TryParse(hex[0..2], System.Globalization.NumberStyles.HexNumber, null, out a) &&
            byte.TryParse(hex[2..4], System.Globalization.NumberStyles.HexNumber, null, out r) &&
            byte.TryParse(hex[4..6], System.Globalization.NumberStyles.HexNumber, null, out g) &&
            byte.TryParse(hex[6..8], System.Globalization.NumberStyles.HexNumber, null, out b))
        {
            return true;
        }

        return false;
    }

    private static (byte R, byte G, byte B) HsvToRgb(double h, double sPercent, double vPercent)
    {
        var s = Math.Clamp(sPercent, 0, 100) / 100.0;
        var v = Math.Clamp(vPercent, 0, 100) / 100.0;
        h = ((h % 360) + 360) % 360;

        var c = v * s;
        var x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        var m = v - c;

        var (r1, g1, b1) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x)
        };

        return (
            (byte)Math.Clamp(Math.Round((r1 + m) * 255), 0, 255),
            (byte)Math.Clamp(Math.Round((g1 + m) * 255), 0, 255),
            (byte)Math.Clamp(Math.Round((b1 + m) * 255), 0, 255));
    }

    private static (double H, double S, double V) RgbToHsv(byte rByte, byte gByte, byte bByte)
    {
        var r = rByte / 255.0;
        var g = gByte / 255.0;
        var b = bByte / 255.0;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double h = 0;
        if (delta > 0.0001)
        {
            if (max == r) h = 60 * (((g - b) / delta) % 6);
            else if (max == g) h = 60 * (((b - r) / delta) + 2);
            else h = 60 * (((r - g) / delta) + 4);
            if (h < 0) h += 360;
        }

        var s = max <= 0.0001 ? 0 : (delta / max) * 100.0;
        var v = max * 100.0;
        return (h, s, v);
    }

    private static string ResolvePreviewColorBrush(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "Transparent";

        var v = raw.Trim();
        if (ThemeTokenHexMap.TryGetValue(v, out var mapped))
            return mapped;

        if (v.StartsWith('#'))
        {
            var hex = v[1..];
            if (hex.All(Uri.IsHexDigit))
            {
                if (hex.Length is 3 or 6)
                    return v;
                if (hex.Length == 8)
                {
                    // Convert CSS #RRGGBBAA -> WPF #AARRGGBB
                    return "#" + hex[6..8] + hex[0..6];
                }
            }
        }

        return v.ToLowerInvariant() switch
        {
            "white" or "black" or "red" or "green" or "blue" or "yellow" or "orange" or "purple" or "pink" or "gray" or "cyan" or "transparent" => v,
            _ => "Transparent"
        };
    }
    [DataMember] public string PropFontSize { get => _propFontSize; set => SetEditableProp(ref _propFontSize, value, true, "fontSize", numeric: true); }
    [DataMember] public string PropFontWeight { get => _propFontWeight; set => SetEditableProp(ref _propFontWeight, value, true, "fontWeight"); }
    [DataMember] public string PropBorderRadius { get => _propBorderRadius; set => SetEditableProp(ref _propBorderRadius, value, true, "borderRadius", numeric: true); }
    [DataMember] public string PropPadding { get => _propPadding; set => SetEditableProp(ref _propPadding, value, true, "padding", numeric: true); }
    [DataMember] public string PropGap { get => _propGap; set => SetEditableProp(ref _propGap, value, true, "gap", numeric: true); }
    [DataMember] public string PropWidth { get => _propWidth; set => SetEditableProp(ref _propWidth, value, true, "width", numeric: true); }
    [DataMember] public string PropHeight { get => _propHeight; set => SetEditableProp(ref _propHeight, value, true, "height", numeric: true); }
    [DataMember] public string PropAlign { get => _propAlign; set => SetEditableProp(ref _propAlign, value, true, "align"); }
    [DataMember] public string PropJustify { get => _propJustify; set => SetEditableProp(ref _propJustify, value, true, "justify"); }

    private void SetEditableProp(
        ref string field,
        string value,
        bool isStyle,
        string key,
        bool numeric = false,
        [CallerMemberName] string? propertyName = null)
    {
        var normalized = value ?? string.Empty;
        if (!SetProperty(ref field, normalized, propertyName))
            return;

        if (_isPopulatingProperties || _isDisposed || string.IsNullOrWhiteSpace(_activeFilePath) || !_selectedSourceLine.HasValue)
            return;

        var filePath = _activeFilePath;
        var sourceLine = _selectedSourceLine.Value;

        _ = Task.Run(async () =>
        {
            try
            {
                await _registry.ApplySingleEditAsync(filePath, docText =>
                    string.IsNullOrWhiteSpace(normalized)
                        ? JsoncDocumentEditor.ComputeRemovePropertyEdit(docText, sourceLine, isStyle, key)
                        : JsoncDocumentEditor.ComputePropertyEdit(docText, sourceLine, isStyle, key, normalized, numeric),
                    CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // Ignore transient errors if editor closed mid-edit
            }
        });
    }

    [DataMember] public ObservableList<ToolboxWidgetItem> LayoutToolboxItems { get; }
    [DataMember] public ObservableList<ToolboxWidgetItem> ControlsToolboxItems { get; }
    [DataMember] public ObservableList<ToolboxWidgetItem> DataToolboxItems { get; }
    [DataMember] public ObservableList<ToolboxWidgetItem> CustomToolboxItems { get; }
    [DataMember] public ObservableList<CanvasHitTargetItem> HitTargets { get; }
    [DataMember] public ObservableList<OutlineNodeItem> OutlineItems { get; }

    [DataMember] public AsyncCommand RefreshCommand { get; }
    [DataMember] public AsyncCommand ApplyMockCommand { get; }
    [DataMember] public AsyncCommand ResetMockCommand { get; }
    [DataMember] public AsyncCommand SetDesktopCommand { get; }
    [DataMember] public AsyncCommand SetWideCommand { get; }
    [DataMember] public AsyncCommand SetCompactCommand { get; }
    [DataMember] public AsyncCommand SetMobileCommand { get; }
    [DataMember] public AsyncCommand ToggleZoomCommand { get; }
    [DataMember] public AsyncCommand ToggleToolboxCommand { get; }
    [DataMember] public AsyncCommand ToggleRightPanelCommand { get; }
    [DataMember] public AsyncCommand SelectPropertiesTabCommand { get; }
    [DataMember] public AsyncCommand SelectOutlineTabCommand { get; }
    [DataMember] public AsyncCommand SelectMockTabCommand { get; }
    [DataMember] public AsyncCommand ApplyPropertiesCommand { get; }
    [DataMember] public AsyncCommand MoveUpCommand { get; }
    [DataMember] public AsyncCommand MoveDownCommand { get; }
    [DataMember] public AsyncCommand DeleteSelectedCommand { get; }

    public async Task UpdateDocumentAsync(string filePath, string markup, CancellationToken cancellationToken)
    {
        if (_isDisposed)
            return;

        if (!string.Equals(_activeFilePath, filePath, StringComparison.OrdinalIgnoreCase))
        {
            _activeFilePath = filePath;
            _customMockJson = null;
            _selectedNodeId = null;
            _selectedSourceLine = null;
            MockStateEditorText = string.Empty;
        }

        _activeMarkup = markup;
        ActiveFileName = Path.GetFileName(filePath);
        await RenderCurrentAsync(cancellationToken).ConfigureAwait(false);
    }

    private void SetRightTab(bool properties, bool outline, bool mock)
    {
        ShowRightPanel = true;
        ShowPropertiesTab = properties;
        ShowOutlineTab = outline;
        ShowMockTab = mock;
    }

    private async Task SetViewportAsync(int width, int height, CancellationToken ct)
    {
        if (_isDisposed)
            return;

        _viewportWidth = width;
        _viewportHeight = height;
        ViewportLabel = $"{width} × {height}";
        await RenderCurrentAsync(ct).ConfigureAwait(false);
    }

    public async Task RenderCurrentAsync(CancellationToken cancellationToken)
    {
        if (_isDisposed || string.IsNullOrWhiteSpace(_activeMarkup))
            return;

        StatusText = "Rendering...";
        var (response, imagePath) = await _bridge.RenderAsync(
            _activeMarkup,
            _activeFilePath,
            _customMockJson,
            _viewportWidth,
            _viewportHeight,
            cancellationToken).ConfigureAwait(false);

        if (_isDisposed)
            return;

        if (_customMockJson is null && !string.IsNullOrWhiteSpace(response.ResolvedMockStateJson) && string.IsNullOrEmpty(MockStateEditorText))
        {
            MockStateEditorText = response.ResolvedMockStateJson;
        }

        if (response.Ok && !string.IsNullOrEmpty(imagePath))
        {
            HasError = false;
            ErrorText = string.Empty;
            RenderWidth = response.Width > 0 ? response.Width : _viewportWidth;
            RenderHeight = response.Height > 0 ? response.Height : _viewportHeight;
            PreviewImagePath = imagePath;
            StatusText = $"{response.RenderTimeMs:0.0} ms";

            SyncCustomToolbox(response.LoadedComponents);
            SyncAvailableClasses(response.AvailableClasses);
            RebuildTreeAndHitTargets(response.Tree);
        }
        else
        {
            HasError = true;
            ErrorText = response.Error ?? "Unknown render error.";
            StatusText = "Error";
        }
    }

    private void SyncCustomToolbox(string[] loadedComponents)
    {
        var desired = loadedComponents
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (CustomToolboxItems.Count == desired.Length &&
            CustomToolboxItems.Select(x => x.Name).SequenceEqual(desired, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        CustomToolboxItems.Clear();
        foreach (var comp in desired)
            CustomToolboxItems.Add(MakeToolboxItem(comp, "◆", "Custom", $"Custom component ({comp})"));

        HasCustomComponents = CustomToolboxItems.Count > 0;
    }

    private void SyncAvailableClasses(string[] availableClasses)
    {
        var desired = availableClasses
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (ClassOptions.Count == desired.Length &&
            ClassOptions.SequenceEqual(desired, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        ClassOptions.Clear();
        ClassOptions.AddRange(desired);

        ClassChips.Clear();
        foreach (var cls in desired)
        {
            var className = cls;
            ClassChips.Add(new ClassChipItem(className, IsClassActive(className), _ =>
            {
                ToggleClassSelection(className);
                return Task.CompletedTask;
            }));
        }
    }

    private bool IsClassActive(string className)
        => ParseActiveClasses(_propClass).Contains(className, StringComparer.OrdinalIgnoreCase);

    private static List<string> ParseActiveClasses(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];

        var cleaned = raw.Trim();
        if (cleaned.StartsWith('[') && cleaned.EndsWith(']'))
        {
            cleaned = cleaned[1..^1].Replace("\"", " ").Replace(",", " ");
        }

        return cleaned
            .Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void SyncClassChipCheckedStates()
    {
        var active = new HashSet<string>(ParseActiveClasses(_propClass), StringComparer.OrdinalIgnoreCase);
        foreach (var chip in ClassChips)
            chip.IsChecked = active.Contains(chip.Name);
    }

    private void ToggleClassSelection(string className)
    {
        var list = ParseActiveClasses(_propClass);
        var idx = list.FindIndex(c => c.Equals(className, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
            list.RemoveAt(idx);
        else
            list.Add(className);

        PropClass = string.Join(' ', list);
    }

    private void RebuildTreeAndHitTargets(VsPreviewNodeDto? root)
    {
        _lastTree = root;
        _nodesById.Clear();
        _parentById.Clear();

        var newHits = new List<CanvasHitTargetItem>();
        var newOutline = new List<OutlineNodeItem>();

        if (root is not null)
        {
            Walk(root, parent: null, depth: 0);
        }

        // Preserve selection by NodeId or fallback to SourceLine (after edits)
        VsPreviewNodeDto? selectedNode = null;
        if (_selectedNodeId is not null && _nodesById.TryGetValue(_selectedNodeId, out var byId))
        {
            selectedNode = byId;
        }
        else if (_selectedSourceLine.HasValue)
        {
            selectedNode = _nodesById.Values.FirstOrDefault(n => n.SourceLine == _selectedSourceLine.Value);
        }

        selectedNode ??= root;
        _selectedNodeId = selectedNode?.NodeId;
        _selectedSourceLine = selectedNode?.SourceLine;

        foreach (var hit in newHits)
            hit.IsSelected = hit.NodeId == _selectedNodeId;
        foreach (var row in newOutline)
            row.IsSelected = row.NodeId == _selectedNodeId;

        HitTargets.Clear();
        HitTargets.AddRange(newHits);

        OutlineItems.Clear();
        OutlineItems.AddRange(newOutline);

        PopulateSelectedNodeProperties(selectedNode);

        void Walk(VsPreviewNodeDto node, VsPreviewNodeDto? parent, int depth)
        {
            _nodesById[node.NodeId] = node;
            _parentById[node.NodeId] = parent;

            var snippet = node.Label ?? node.Text ?? node.Placeholder;
            var shortSnippet = string.IsNullOrWhiteSpace(snippet)
                ? string.Empty
                : $" \"{(snippet.Length > 20 ? snippet[..20] + "…" : snippet)}\"";

            var indent = new string(' ', depth * 2);
            var display = $"{indent}{node.Type}{shortSnippet}";
            var meta = node.SourceLine.HasValue ? $"L{node.SourceLine.Value}" : string.Empty;
            var nodeId = node.NodeId;

            newOutline.Add(new OutlineNodeItem(
                nodeId,
                display,
                meta,
                isSelected: false,
                ct => SelectNodeByIdAsync(nodeId, navigateToSource: true, ct)));

            if (node.SourceLine.HasValue && node.Bounds is { Width: >= 4, Height: >= 4 } b)
            {
                var tip = $"{node.Type}{shortSnippet} ({b.Width:0}×{b.Height:0})  L{node.SourceLine.Value}";
                newHits.Add(new CanvasHitTargetItem(
                    nodeId,
                    b.X,
                    b.Y,
                    b.Width,
                    b.Height,
                    tip,
                    isSelected: false,
                    ct => SelectNodeByIdAsync(nodeId, navigateToSource: true, ct)));
            }

            foreach (var child in node.Children)
                Walk(child, node, depth + 1);
        }
    }

    private async Task SelectNodeByIdAsync(string nodeId, bool navigateToSource, CancellationToken ct)
    {
        if (_isDisposed || !_nodesById.TryGetValue(nodeId, out var node))
            return;

        _selectedNodeId = node.NodeId;
        _selectedSourceLine = node.SourceLine;

        foreach (var hit in HitTargets)
            hit.IsSelected = hit.NodeId == _selectedNodeId;
        foreach (var row in OutlineItems)
            row.IsSelected = row.NodeId == _selectedNodeId;

        PopulateSelectedNodeProperties(node);

        if (navigateToSource && !string.IsNullOrWhiteSpace(_activeFilePath) && node.SourceLine.HasValue)
        {
            await _registry.NavigateToLineAsync(_activeFilePath, node.SourceLine.Value, ct).ConfigureAwait(false);
        }
    }

    private void PopulateSelectedNodeProperties(VsPreviewNodeDto? node)
    {
        if (node is null || !node.SourceLine.HasValue)
        {
            HasSelectedNode = false;
            CanDeleteSelected = false;
            SelectedNodeHeader = "Click any widget to edit properties";
            InsertTargetLabel = "Into: Root (L1)";
            _loadedRawProps = null;
            return;
        }

        HasSelectedNode = true;
        CanDeleteSelected = _parentById.TryGetValue(node.NodeId, out var parent) && parent is not null;
        SelectedNodeHeader = $"{node.Type}  •  L{node.SourceLine.Value}";

        var targetContainer = ResolveInsertContainer(node);
        InsertTargetLabel = targetContainer is not null && targetContainer.SourceLine.HasValue
            ? $"Into: {targetContainer.Type} (L{targetContainer.SourceLine.Value})"
            : "Into: Root (L1)";

        var raw = JsoncDocumentEditor.ReadNodeProps(_activeMarkup, node.SourceLine.Value, node);
        _loadedRawProps = raw;

        _isPopulatingProperties = true;
        try
        {
            PropId = raw.Id;
            PropText = raw.Text;
            PropLabel = raw.Label;
            PropPlaceholder = raw.Placeholder;
            PropClass = raw.ClassName;
            PropBind = raw.Bind;
            PropOnClick = raw.OnClick;
            PropTooltip = raw.Tooltip;
            PropBackground = raw.Background;
            PropColor = raw.Color;
            PropFontSize = raw.FontSize;
            PropFontWeight = raw.FontWeight;
            PropBorderRadius = raw.BorderRadius;
            PropPadding = raw.Padding;
            PropGap = raw.Gap;
            PropWidth = raw.Width;
            PropHeight = raw.Height;
            PropAlign = raw.Align;
            PropJustify = raw.Justify;
        }
        finally
        {
            _isPopulatingProperties = false;
        }
    }

    private VsPreviewNodeDto? ResolveInsertContainer(VsPreviewNodeDto? selected)
    {
        if (selected is null)
            return _lastTree;

        if (JsoncDocumentEditor.IsContainerType(selected.Type))
            return selected;

        var cursor = selected;
        while (cursor is not null && _parentById.TryGetValue(cursor.NodeId, out var parent) && parent is not null)
        {
            if (JsoncDocumentEditor.IsContainerType(parent.Type))
                return parent;
            cursor = parent;
        }

        return _lastTree;
    }

    private async Task InsertWidgetAsync(string widgetType, CancellationToken ct)
    {
        if (_isDisposed || string.IsNullOrWhiteSpace(_activeFilePath))
            return;

        VsPreviewNodeDto? selected = null;
        if (_selectedNodeId is not null)
            _nodesById.TryGetValue(_selectedNodeId, out selected);

        var container = ResolveInsertContainer(selected);
        var targetLine = container?.SourceLine ?? 1;
        var snippet = JsoncDocumentEditor.GetWidgetSnippet(widgetType);

        var applied = await _registry.ApplySingleEditAsync(
            _activeFilePath,
            docText => JsoncDocumentEditor.ComputeInsertChildEdit(docText, targetLine, snippet),
            ct).ConfigureAwait(false);

        if (!applied)
        {
            StatusText = "Insert skipped";
        }
    }

    private async Task ApplySelectedPropertiesAsync(CancellationToken ct)
    {
        if (_isDisposed || string.IsNullOrWhiteSpace(_activeFilePath) || !_selectedSourceLine.HasValue || _loadedRawProps is null)
            return;

        var sourceLine = _selectedSourceLine.Value;
        var before = _loadedRawProps;

        var pending = new List<(bool IsStyle, string Key, string Value, bool Numeric)>();

        void Track(bool isStyle, string key, string prev, string curr, bool numeric = false)
        {
            if (!string.Equals(prev, curr, StringComparison.Ordinal))
                pending.Add((isStyle, key, curr, numeric));
        }

        Track(false, "id", before.Id, PropId);
        Track(false, "text", before.Text, PropText);
        Track(false, "label", before.Label, PropLabel);
        Track(false, "placeholder", before.Placeholder, PropPlaceholder);
        Track(false, "class", before.ClassName, PropClass);
        Track(false, "bind", before.Bind, PropBind);
        Track(false, "onClick", before.OnClick, PropOnClick);
        Track(false, "tooltip", before.Tooltip, PropTooltip);
        Track(true, "background", before.Background, PropBackground);
        Track(true, "color", before.Color, PropColor);
        Track(true, "fontSize", before.FontSize, PropFontSize, numeric: true);
        Track(true, "fontWeight", before.FontWeight, PropFontWeight);
        Track(true, "borderRadius", before.BorderRadius, PropBorderRadius, numeric: true);
        Track(true, "padding", before.Padding, PropPadding, numeric: true);
        Track(true, "gap", before.Gap, PropGap, numeric: true);
        Track(true, "width", before.Width, PropWidth, numeric: true);
        Track(true, "height", before.Height, PropHeight, numeric: true);
        Track(true, "align", before.Align, PropAlign);
        Track(true, "justify", before.Justify, PropJustify);

        if (pending.Count == 0)
            return;

        await _registry.ApplyTextTransformAsync(_activeFilePath, docText =>
        {
            var current = docText;
            foreach (var (isStyle, key, value, numeric) in pending)
            {
                var edit = string.IsNullOrWhiteSpace(value)
                    ? JsoncDocumentEditor.ComputeRemovePropertyEdit(current, sourceLine, isStyle, key)
                    : JsoncDocumentEditor.ComputePropertyEdit(current, sourceLine, isStyle, key, value, numeric);
                if (edit is not null)
                    current = JsoncDocumentEditor.ApplyEdit(current, edit);
            }
            return current;
        }, ct).ConfigureAwait(false);
    }

    private async Task MoveSelectedNodeAsync(int direction, CancellationToken ct)
    {
        if (_isDisposed || string.IsNullOrWhiteSpace(_activeFilePath) || !_selectedSourceLine.HasValue)
            return;

        var line = _selectedSourceLine.Value;
        await _registry.ApplySingleEditAsync(
            _activeFilePath,
            docText => JsoncDocumentEditor.ComputeMoveNodeEdit(docText, line, direction),
            ct).ConfigureAwait(false);
    }

    private async Task DeleteSelectedNodeAsync(CancellationToken ct)
    {
        if (_isDisposed || string.IsNullOrWhiteSpace(_activeFilePath) || !_selectedSourceLine.HasValue || !CanDeleteSelected)
            return;

        var line = _selectedSourceLine.Value;
        await _registry.ApplySingleEditAsync(
            _activeFilePath,
            docText => JsoncDocumentEditor.ComputeDeleteNodeEdit(docText, line),
            ct).ConfigureAwait(false);
    }
}
