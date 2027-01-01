using JsonSharp.Core.Components;
using JsonSharp.Core.HotReload;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core;

public delegate UiNode CompiledViewBuilder(object? state, ComponentRegistry registry, UiTheme theme, StyleSheet styleSheet);

/// <summary>
/// Backend-agnostic runtime session managing template or zero-reflection compiled view loading,
/// themes, global stylesheets, transitions, multi-file hot-reload, reactive state, tree diffing, layout, scrolling, and input.
/// </summary>
public sealed class UiSession : IDisposable
{
    private readonly object _sync = new();
    private readonly ComponentRegistry _registry;
    private readonly TreeReconciler _reconciler;
    private readonly ReactiveStateSubscription _stateSubscription;
    private readonly MarkupFileWatcher? _watcher;
    private readonly TransitionAnimator _animator = new();
    private readonly CompiledViewBuilder? _compiledBuilder;

    private ElementTemplate _template;
    private LayoutEngine _layoutEngine;
    private UiNode? _root;
    private Size _lastViewport;
    private bool _treeDirty = true;
    private bool _layoutDirty = true;
    private bool _paintDirty = true;
    private string? _lastError;

    public object? State { get; }
    public UiTheme Theme { get; private set; }
    public StyleSheet StyleSheet { get; private set; }
    public string? BaseDirectory { get; }
    public ComponentRegistry Components => _registry;
    public UiNode? Root => _root;
    public string? LastError => _lastError;
    public bool NeedsRedraw => _treeDirty || _layoutDirty || _paintDirty;

    public event Action? Invalidated;

    public UiSession(
        ElementTemplate initialTemplate,
        object? state = null,
        ComponentRegistry? registry = null,
        ITextMeasurer? textMeasurer = null,
        string? watchFilePath = null,
        string? componentsDirectory = null,
        UiTheme? theme = null,
        CompiledViewBuilder? compiledBuilder = null,
        StyleSheet? styleSheet = null,
        string? baseDirectory = null)
    {
        _template = initialTemplate;
        _compiledBuilder = compiledBuilder;
        State = state;
        Theme = theme ?? UiTheme.CreateDefault();
        StyleSheet = styleSheet ?? new StyleSheet();
        BaseDirectory = baseDirectory;
        _registry = registry ?? new ComponentRegistry();
        _reconciler = new TreeReconciler(_registry);
        _layoutEngine = new LayoutEngine(textMeasurer);

        _stateSubscription = new ReactiveStateSubscription(state);
        _stateSubscription.StateChanged += () => MarkTreeDirty();

        if (!string.IsNullOrWhiteSpace(watchFilePath) && File.Exists(watchFilePath))
        {
            _watcher = new MarkupFileWatcher(watchFilePath, componentsDirectory);
            _watcher.Reloaded += OnHotReloaded;
            _watcher.ReloadFailed += OnHotReloadError;
        }
    }

    public static UiSession FromCompiled(
        CompiledViewBuilder compiledBuilder,
        object? state = null,
        ComponentRegistry? registry = null,
        UiTheme? theme = null,
        ITextMeasurer? textMeasurer = null,
        StyleSheet? styleSheet = null,
        string? baseDirectory = null)
    {
        return new UiSession(
            new ElementTemplate { Type = "Box" },
            state,
            registry,
            textMeasurer,
            theme: theme,
            compiledBuilder: compiledBuilder,
            styleSheet: styleSheet,
            baseDirectory: baseDirectory);
    }

    public static UiSession FromFile(
        string filePath,
        object? state = null,
        bool enableHotReload = true,
        bool writeJsonSchema = true,
        ComponentRegistry? registry = null,
        ITextMeasurer? textMeasurer = null,
        UiTheme? theme = null,
        StyleSheet? styleSheet = null)
    {
        registry ??= new ComponentRegistry();

        var fullPath = Path.GetFullPath(filePath);
        var viewDir = Path.GetDirectoryName(fullPath);
        var componentsDir = !string.IsNullOrEmpty(viewDir) ? Path.Combine(viewDir, "Components") : null;
        var pagesDir = !string.IsNullOrEmpty(viewDir) ? Path.Combine(viewDir, "Pages") : null;
        var themeFile = !string.IsNullOrEmpty(viewDir) ? Path.Combine(viewDir, "theme.json") : null;

        theme ??= (themeFile is not null && File.Exists(themeFile)
            ? UiTheme.LoadFromFile(themeFile)
            : UiTheme.CreateDefault());

        ElementTemplate template;
        string? initialError = null;
        try
        {
            styleSheet ??= StyleSheet.LoadForViewDirectory(viewDir);

            if (componentsDir is not null && Directory.Exists(componentsDir))
                registry.LoadComponentsFromDirectory(componentsDir);
            if (pagesDir is not null && Directory.Exists(pagesDir))
                registry.LoadComponentsFromDirectory(pagesDir);

            template = JsonMarkupParser.ParseFile(fullPath);
        }
        catch (Exception ex)
        {
            initialError = ex.Message;
            styleSheet ??= new StyleSheet();
            template = new ElementTemplate { Type = "Box" };
        }

        if (writeJsonSchema && !string.IsNullOrEmpty(viewDir))
        {
            var schemaPath = Path.Combine(viewDir, "jsonsharp.schema.json");
            SchemaExporter.WriteSchemaToFile(schemaPath, registry, theme, styleSheet);
        }

        var session = new UiSession(
            template,
            state,
            registry,
            textMeasurer,
            enableHotReload ? fullPath : null,
            componentsDir,
            theme,
            styleSheet: styleSheet,
            baseDirectory: viewDir);

        if (initialError is not null)
            session._lastError = initialError;

        return session;
    }

    public void SetThemePalette(string paletteName)
    {
        lock (_sync)
        {
            if (string.Equals(Theme.ActivePalette, paletteName, StringComparison.OrdinalIgnoreCase))
                return;
            Theme.ActivePalette = paletteName;
            _treeDirty = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
    }

    public void SetTextMeasurer(ITextMeasurer measurer)
    {
        lock (_sync)
        {
            _layoutEngine = new LayoutEngine(measurer);
            _layoutDirty = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
    }

    public void UpdateTemplate(ElementTemplate newTemplate)
    {
        lock (_sync)
        {
            _template = newTemplate;
            _lastError = null;
            _treeDirty = true;
            _layoutDirty = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
    }

    public void MarkTreeDirty()
    {
        lock (_sync)
        {
            _treeDirty = true;
        }
        Invalidated?.Invoke();
    }

    public void MarkPaintDirty(bool alsoLayout = false)
    {
        lock (_sync)
        {
            if (alsoLayout) _layoutDirty = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
    }

    public bool TickAnimations(float deltaSeconds)
    {
        lock (_sync)
        {
            var (running, layoutAffected) = _animator.Advance(deltaSeconds);
            if (!running)
                return false;

            if (_root is not null)
                ApplyAnimations(_root);

            if (layoutAffected)
                _layoutDirty = true;
            _paintDirty = true;
            return true;
        }
    }

    public bool Update(Size viewportSize)
    {
        lock (_sync)
        {
            if (viewportSize != _lastViewport)
            {
                _lastViewport = viewportSize;
                _layoutDirty = true;
                _paintDirty = true;
            }

            if (_treeDirty)
            {
                try
                {
                    SyncPaletteFromState();
                    ReconcileResult result;
                    if (_compiledBuilder is not null)
                    {
                        var built = _compiledBuilder(State, _registry, Theme, StyleSheet);
                        result = TreeReconciler.ReconcileBuiltTree(built, _root);
                    }
                    else
                    {
                        result = _reconciler.Reconcile(_template, State, _root, Theme, StyleSheet);
                    }

                    _root = result.Root;
                    if (result.LayoutDirty) _layoutDirty = true;
                    if (result.PaintDirty) _paintDirty = true;
                }
                catch (Exception ex)
                {
                    _lastError = $"Binding/Reconcile error: {ex.Message}";
                    _paintDirty = true;
                }
                _treeDirty = false;
            }

            if (_root is not null)
                ApplyAnimations(_root);

            if (_layoutDirty && _root is not null)
            {
                _layoutEngine.ComputeLayout(_root, viewportSize);
                _layoutDirty = false;
                _paintDirty = true;
            }

            if (!_paintDirty)
                return false;

            _paintDirty = false;
            return true;
        }
    }

    private void SyncPaletteFromState()
    {
        if (State is null) return;
        // Convention: if state exposes a Theme/Palette string or IsDarkMode bool, sync automatically!
        if (State is IThemeAwareState themed)
        {
            Theme.ActivePalette = themed.ActiveTheme;
        }
    }

    private void ApplyAnimations(UiNode node)
    {
        var effective = node.ResolveEffectiveStyle();
        if (effective.Transitions is { Count: > 0 } tr)
        {
            var animated = effective;
            if (tr.TryGetValue("background", out var bgMs) && effective.Background.HasValue)
            {
                animated = animated with { Background = _animator.AnimateColor(node.NodeId, "background", effective.Background.Value, bgMs) };
            }
            if (tr.TryGetValue("color", out var colMs) && effective.Color.HasValue)
            {
                animated = animated with { Color = _animator.AnimateColor(node.NodeId, "color", effective.Color.Value, colMs) };
            }
            if (tr.TryGetValue("opacity", out var opMs))
            {
                var targetOp = effective.Opacity ?? 1f;
                animated = animated with { Opacity = _animator.AnimateFloat(node.NodeId, "opacity", targetOp, opMs) };
            }
            if (tr.TryGetValue("borderradius", out var radMs) && effective.BorderRadius.HasValue)
            {
                animated = animated with { BorderRadius = _animator.AnimateFloat(node.NodeId, "borderradius", effective.BorderRadius.Value, radMs) };
            }
            if (tr.TryGetValue("width", out var wMs) && effective.Width.HasValue && !effective.Width.Value.IsAuto)
            {
                var targetW = effective.Width.Value;
                var cur = _animator.AnimateFloat(node.NodeId, "width", targetW.Value, wMs);
                animated = animated with { Width = new Length(cur, targetW.Unit) };
            }
            node.AnimatedStyle = animated;
        }
        else
        {
            node.AnimatedStyle = null;
        }

        if (node.IsToggle)
        {
            node.ToggleProgress = _animator.AnimateFloat(node.NodeId, "toggle", node.IsChecked ? 1f : 0f, 160f);
        }

        foreach (var child in node.Children)
            ApplyAnimations(child);
    }

    public bool DispatchClick(UiNode node)
    {
        if (node.IsSelect)
        {
            node.IsDropdownOpen = !node.IsDropdownOpen;
            node.HoveredOptionIndex = -1;
            MarkPaintDirty();
            return true;
        }

        if (node.IsToggle)
        {
            var nextVal = !node.IsChecked;
            node.IsChecked = nextVal;
            if (node.CompiledBindSetter is not null)
            {
                node.CompiledBindSetter(nextVal);
            }
            else if (!string.IsNullOrWhiteSpace(node.Bind))
            {
                ExpressionEvaluator.SetMemberValue(node.Bind, nextVal, State, node.Scope);
            }

            if (node.CompiledOnClick is not null)
                node.CompiledOnClick();
            else if (!string.IsNullOrWhiteSpace(node.OnClick))
                ExpressionEvaluator.InvokeAction(node.OnClick, State, node.Scope);

            MarkTreeDirty();
            return true;
        }

        if (node.CompiledOnClick is not null)
        {
            try
            {
                node.CompiledOnClick();
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled action failed: {ex.Message}");
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(node.OnClick))
            return false;

        try
        {
            var invoked = ExpressionEvaluator.InvokeAction(node.OnClick, State, node.Scope);
            if (invoked)
                MarkTreeDirty();
            return invoked;
        }
        catch (Exception ex)
        {
            SetError($"Action '{node.OnClick}' failed: {ex.Message}");
            return false;
        }
    }

    public bool SelectDropdownOption(UiNode selectNode, string value)
    {
        if (!selectNode.IsSelect)
            return false;

        selectNode.Text = value;
        selectNode.IsDropdownOpen = false;
        selectNode.HoveredOptionIndex = -1;

        if (selectNode.CompiledBindSetter is not null)
        {
            selectNode.CompiledBindSetter(value);
        }
        else if (!string.IsNullOrWhiteSpace(selectNode.Bind))
        {
            ExpressionEvaluator.SetMemberValue(selectNode.Bind, value, State, selectNode.Scope);
        }

        if (selectNode.CompiledOnClick is not null)
            selectNode.CompiledOnClick();
        else if (!string.IsNullOrWhiteSpace(selectNode.OnClick))
            ExpressionEvaluator.InvokeAction(selectNode.OnClick, State, selectNode.Scope);

        MarkTreeDirty();
        return true;
    }

    public bool UpdateSliderValue(UiNode sliderNode, float normalizedRatio)
    {
        if (!sliderNode.IsSlider)
            return false;

        var clamped = Math.Clamp(normalizedRatio, 0f, 1f);
        var raw = sliderNode.Min + clamped * (sliderNode.Max - sliderNode.Min);
        var step = sliderNode.Step > 0f ? sliderNode.Step : 1f;
        var snapped = MathF.Round((raw - sliderNode.Min) / step) * step + sliderNode.Min;
        snapped = Math.Clamp(snapped, sliderNode.Min, sliderNode.Max);

        if (MathF.Abs(snapped - sliderNode.NumericValue) < 0.0001f)
            return false;

        sliderNode.NumericValue = snapped;
        if (sliderNode.CompiledBindSetter is not null)
        {
            sliderNode.CompiledBindSetter(snapped);
        }
        else if (!string.IsNullOrWhiteSpace(sliderNode.Bind))
        {
            ExpressionEvaluator.SetMemberValue(sliderNode.Bind, snapped, State, sliderNode.Scope);
        }

        MarkTreeDirty();
        return true;
    }

    public bool UpdateInputText(UiNode inputNode, string newText)
    {
        inputNode.Text = newText;
        inputNode.CaretIndex = Math.Clamp(inputNode.CaretIndex, 0, newText.Length);
        inputNode.SelectionAnchor = Math.Clamp(inputNode.SelectionAnchor, 0, newText.Length);

        if (inputNode.CompiledBindSetter is not null)
        {
            inputNode.CompiledBindSetter(newText);
        }
        else if (!string.IsNullOrWhiteSpace(inputNode.Bind))
        {
            try
            {
                ExpressionEvaluator.SetMemberValue(inputNode.Bind, newText, State, inputNode.Scope);
            }
            catch (Exception ex)
            {
                SetError($"Bind '{inputNode.Bind}' failed: {ex.Message}");
                return false;
            }
        }

        MarkTreeDirty();
        return true;
    }

    public bool DispatchSubmit(UiNode inputNode)
    {
        if (inputNode.CompiledOnSubmit is not null)
        {
            try
            {
                inputNode.CompiledOnSubmit();
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled submit action failed: {ex.Message}");
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(inputNode.OnSubmit))
            return false;

        try
        {
            var invoked = ExpressionEvaluator.InvokeAction(inputNode.OnSubmit, State, inputNode.Scope);
            if (invoked)
                MarkTreeDirty();
            return invoked;
        }
        catch (Exception ex)
        {
            SetError($"Submit action '{inputNode.OnSubmit}' failed: {ex.Message}");
            return false;
        }
    }

    public bool DispatchCloseModal(UiNode modalNode)
    {
        if (modalNode.CompiledOnClose is not null)
        {
            try
            {
                modalNode.CompiledOnClose();
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled modal close failed: {ex.Message}");
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(modalNode.OnClose))
            return false;

        try
        {
            var invoked = ExpressionEvaluator.InvokeAction(modalNode.OnClose, State, modalNode.Scope);
            if (invoked)
                MarkTreeDirty();
            return invoked;
        }
        catch (Exception ex)
        {
            SetError($"Modal close action '{modalNode.OnClose}' failed: {ex.Message}");
            return false;
        }
    }

    public bool ApplyScroll(UiNode scrollNode, float deltaY)
    {
        if (!scrollNode.IsScrollable)
            return false;

        var next = Math.Clamp(scrollNode.ScrollOffsetY + deltaY, 0f, scrollNode.MaxScrollY);
        if (MathF.Abs(next - scrollNode.ScrollOffsetY) < 0.01f)
            return false;

        scrollNode.ScrollOffsetY = next;
        MarkPaintDirty();
        return true;
    }

    private void SetError(string message)
    {
        lock (_sync)
        {
            _lastError = message;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
    }

    private void OnHotReloaded(HotReloadSnapshot snapshot)
    {
        lock (_sync)
        {
            foreach (var kv in snapshot.Components)
                _registry.RegisterJsonComponent(kv.Key, kv.Value);
            StyleSheet = snapshot.StyleSheet;
            if (snapshot.Theme is not null)
            {
                var activePalette = Theme.ActivePalette;
                snapshot.Theme.ActivePalette = activePalette;
                Theme = snapshot.Theme;
            }
            _template = snapshot.MainTemplate;
            _lastError = null;
            _treeDirty = true;
            _layoutDirty = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
    }

    private void OnHotReloadError(string error) => SetError(error);

    public void Dispose()
    {
        _watcher?.Dispose();
        _stateSubscription.Dispose();
    }
}

public interface IThemeAwareState
{
    string ActiveTheme { get; }
}
