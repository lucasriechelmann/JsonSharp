using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Layout;

public sealed class UiNode
{
    public required string NodeId { get; set; }
    public required string Type { get; set; }
    public string? Key { get; set; }
    public string? Text { get; set; }
    public string? Label { get; set; }
    public string? Placeholder { get; set; }
    public string? Bind { get; set; }
    public string? Src { get; set; }
    public string? Fit { get; set; }
    public string? SvgPath { get; set; }
    public string? ViewBox { get; set; }
    public float? StrokeWidth { get; set; }
    public bool? FillSvg { get; set; }
    public int Columns { get; set; } = 2;
    public IReadOnlyList<TableColumn> TableColumns { get; set; } = [];
    public IReadOnlyList<object?> TableItems { get; set; } = [];
    public float ItemHeight { get; set; } = 40f;
    public float HeaderHeight { get; set; } = 40f;
    public int Overscan { get; set; } = 3;
    public int VirtualTotalCount { get; set; }
    public int VirtualStartIndex { get; set; }
    public float VirtualTopOffset { get; set; }
    public string? RowKey { get; set; }
    public string? SortBy { get; set; }
    public string? SortDir { get; set; }
    public string? SelectedRowKey { get; set; }
    public IReadOnlyList<SelectOption> Options { get; set; } = [];
    public string? OnClick { get; set; }
    public string? OnSubmit { get; set; }
    public string? OnClose { get; set; }
    public string? OnSort { get; set; }
    public string? OnRowClick { get; set; }
    public string? OnDrop { get; set; }
    public bool IsDraggable { get; set; }
    public string? DragData { get; set; }
    public string? Tooltip { get; set; }
    public IReadOnlyList<ContextMenuItem> ContextMenu { get; set; } = [];
    public IReadOnlyDictionary<string, string>? Shortcuts { get; set; }
    public string? Role { get; set; }
    public string? AriaLabel { get; set; }
    public bool IsDisabled { get; set; }
    public bool IsBusy { get; set; }
    public ValidationRules? Validation { get; set; }
    public string? ExplicitErrorText { get; set; }
    public string? ValidationError { get; set; }
    public bool IsTouched { get; set; }
    public bool IsChecked { get; set; }
    public float NumericValue { get; set; }
    public float Min { get; set; }
    public float Max { get; set; } = 100f;
    public float Step { get; set; } = 1f;
    public bool IsIndeterminate { get; set; }
    public string? Direction { get; set; }
    public string? Orientation { get; set; }
    public int Rows { get; set; } = 4;
    public int? MaxLength { get; set; }
    public bool WrapText { get; set; } = true;
    public bool RevealToggle { get; set; } = true;
    public string? Format { get; set; }
    public bool ShowLabel { get; set; }
    public float ControlSize { get; set; } = 24f;
    public string? Variant { get; set; }

    // Zero-reflection delegates populated by Roslyn $model source generator
    public Action? CompiledOnClick { get; set; }
    public Func<Task>? CompiledOnClickAsync { get; set; }
    public Action? CompiledOnSubmit { get; set; }
    public Func<Task>? CompiledOnSubmitAsync { get; set; }
    public Action? CompiledOnClose { get; set; }
    public Func<Task>? CompiledOnCloseAsync { get; set; }
    public Action<string>? CompiledOnSort { get; set; }
    public Action<object?>? CompiledOnRowClick { get; set; }
    public Action<string>? CompiledOnDrop { get; set; }
    public IReadOnlyDictionary<string, Action>? CompiledShortcuts { get; set; }
    public Action<object?>? CompiledBindSetter { get; set; }
    public bool HasExternalClickHandler { get; set; }

    public IReadOnlyDictionary<string, object?> Scope { get; set; } = EmptyScope;
    public UiStyle Style { get; set; } = UiStyle.Empty;
    public UiStyle? HoverStyle { get; set; }
    public UiStyle? PressedStyle { get; set; }
    public UiStyle? FocusStyle { get; set; }
    public UiStyle? SmStyle { get; set; }
    public UiStyle? MdStyle { get; set; }
    public UiStyle? LgStyle { get; set; }
    public IReadOnlyDictionary<string, string> Props { get; set; } = EmptyProps;
    public List<UiNode> Children { get; } = [];
    public int? SourceLine { get; set; }

    // Retained interactive, animation & scroll state across reconciliations
    public bool IsHovered { get; set; }
    public bool IsPressed { get; set; }
    public bool IsFocused { get; set; }
    public bool IsDropHovered { get; set; }
    public bool IsDropdownOpen { get; set; }
    public int HoveredOptionIndex { get; set; } = -1;
    public int HoveredRowIndex { get; set; } = -1;
    public int HoveredHeaderIndex { get; set; } = -1;
    public Rect DropdownPopupBounds { get; set; }
    public int CaretIndex { get; set; }
    public int SelectionAnchor { get; set; }
    public float TextScrollX { get; set; }
    public float ScrollOffsetY { get; set; }
    public float ScrollContentHeight { get; set; }
    public UiStyle? AnimatedStyle { get; set; }
    public float ToggleProgress { get; set; } // 0..1 smooth thumb position
    public float ViewportWidth { get; set; } = 1024f;
    public bool IsPasswordVisible { get; set; }
    public int HoveredSegmentIndex { get; set; } = -1;
    public float AnimationPhase { get; set; } // 0..1 continuous loop for Spinner / indeterminate ProgressBar
    public Stack<string>? UndoHistory { get; set; }
    public Stack<string>? RedoHistory { get; set; }

    // Computed layout geometry
    public Size DesiredSize { get; set; }
    public Rect Bounds { get; set; }

    public bool IsTextInput => Type.Equals("TextInput", StringComparison.OrdinalIgnoreCase);
    public bool IsTextArea => Type.Equals("TextArea", StringComparison.OrdinalIgnoreCase);
    public bool IsPasswordInput => Type.Equals("PasswordInput", StringComparison.OrdinalIgnoreCase);
    public bool IsNumberInput => Type.Equals("NumberInput", StringComparison.OrdinalIgnoreCase);
    public bool IsTextEditable => IsTextInput || IsTextArea || IsPasswordInput || IsNumberInput;
    public bool IsCheckbox => Type.Equals("Checkbox", StringComparison.OrdinalIgnoreCase);
    public bool IsRadioGroup => Type.Equals("RadioGroup", StringComparison.OrdinalIgnoreCase);
    public bool IsProgressBar => Type.Equals("ProgressBar", StringComparison.OrdinalIgnoreCase);
    public bool IsSpinner => Type.Equals("Spinner", StringComparison.OrdinalIgnoreCase);
    public bool IsTabs => Type.Equals("Tabs", StringComparison.OrdinalIgnoreCase);
    public bool IsDivider => Type.Equals("Divider", StringComparison.OrdinalIgnoreCase);
    public bool IsVirtualList => Type.Equals("VirtualList", StringComparison.OrdinalIgnoreCase);
    public bool IsTable => Type.Equals("Table", StringComparison.OrdinalIgnoreCase);
    public bool IsScrollable => Type.Equals("ScrollView", StringComparison.OrdinalIgnoreCase) || IsVirtualList || IsTable || IsTextArea;
    public bool IsToggle => Type.Equals("Toggle", StringComparison.OrdinalIgnoreCase);
    public bool IsSlider => Type.Equals("Slider", StringComparison.OrdinalIgnoreCase);
    public bool IsSelect => Type.Equals("Select", StringComparison.OrdinalIgnoreCase);
    public bool IsModal => Type.Equals("Modal", StringComparison.OrdinalIgnoreCase);

    public bool HasSelection => SelectionAnchor != CaretIndex;
    public int SelectionStart => Math.Min(SelectionAnchor, CaretIndex);
    public int SelectionEnd => Math.Max(SelectionAnchor, CaretIndex);
    public string? EffectiveError => !string.IsNullOrWhiteSpace(ExplicitErrorText) ? ExplicitErrorText : ValidationError;
    public bool IsValid => string.IsNullOrWhiteSpace(EffectiveError);

    public bool IsFocusable =>
        !IsDisabled &&
        (IsTextEditable ||
         IsToggle ||
         IsCheckbox ||
         IsRadioGroup ||
         IsSlider ||
         IsSelect ||
         IsTabs ||
         (IsTable && TableItems.Count > 0) ||
         Type.Equals("Button", StringComparison.OrdinalIgnoreCase) ||
         !string.IsNullOrEmpty(OnClick) ||
         CompiledOnClick is not null ||
         CompiledOnClickAsync is not null ||
         HasExternalClickHandler);

    public bool IsInteractive => IsFocusable;

    public float MaxScrollY
    {
        get
        {
            var pad = Style.Padding ?? Thickness.Zero;
            var headerReserve = IsTable ? HeaderHeight : 0f;
            var viewportH = MathF.Max(0, Bounds.Height - pad.Vertical - headerReserve);
            return MathF.Max(0, ScrollContentHeight - viewportH);
        }
    }

    public UiStyle ResolveEffectiveStyle()
    {
        var effective = Style;
        if (ViewportWidth < 640f && SmStyle is not null)
            effective = effective.Merge(SmStyle);
        else if (ViewportWidth >= 640f && ViewportWidth < 1024f && MdStyle is not null)
            effective = effective.Merge(MdStyle);
        else if (ViewportWidth >= 1024f && LgStyle is not null)
            effective = effective.Merge(LgStyle);

        if (IsHovered && HoverStyle is not null)
            effective = effective.Merge(HoverStyle);
        if (IsFocused && FocusStyle is not null)
            effective = effective.Merge(FocusStyle);
        if (IsPressed && PressedStyle is not null)
            effective = effective.Merge(PressedStyle);
        return effective;
    }

    public UiStyle ResolveRenderStyle() => AnimatedStyle ?? ResolveEffectiveStyle();

    private static readonly IReadOnlyDictionary<string, object?> EmptyScope =
        new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<string, string> EmptyProps =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
