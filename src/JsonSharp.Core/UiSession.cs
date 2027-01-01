using System.Collections.Concurrent;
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
    private readonly ConcurrentQueue<Action> _dispatchQueue = new();
    private readonly HashSet<string> _busyNodeIds = new(StringComparer.Ordinal);
    private readonly ToastHub _toasts;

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
    public ToastHub Toasts => _toasts;
    public ActiveContextMenu? ActiveContextMenu { get; private set; }
    public ActiveDragState? ActiveDrag { get; set; }
    public ActiveTooltipState? ActiveTooltip { get; set; }
    public UiNode? Root => _root;
    public string? LastError => _lastError;
    public bool HasPendingAsyncActions { get { lock (_sync) return _busyNodeIds.Count > 0; } }
    public bool NeedsRedraw => _treeDirty || _layoutDirty || _paintDirty || !_dispatchQueue.IsEmpty || _toasts.HasActiveToasts;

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
        _toasts = state is IToastAwareState toastAware ? toastAware.Toasts : new ToastHub();
        _toasts.Changed += () => MarkPaintDirty();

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

    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _dispatchQueue.Enqueue(action);
        Invalidated?.Invoke();
    }

    public bool DrainDispatchQueue()
    {
        bool ranAny = false;
        while (_dispatchQueue.TryDequeue(out var action))
        {
            ranAny = true;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                SetError($"Dispatched UI action failed: {ex.Message}");
            }
        }
        return ranAny;
    }

    public string Notify(string message, ToastSeverity severity = ToastSeverity.Info, int durationMs = 3200) =>
        _toasts.Show(message, severity, durationMs);

    public bool ValidateNode(UiNode node)
    {
        if (node.Validation is null)
            return node.IsValid;

        node.IsTouched = true;
        var nextErr = node.Validation.Validate(node.Text);
        if (!string.Equals(node.ValidationError, nextErr, StringComparison.Ordinal))
        {
            node.ValidationError = nextErr;
            MarkPaintDirty();
        }
        return node.IsValid;
    }

    public bool ValidateAll()
    {
        lock (_sync)
        {
            if (_root is null)
                return true;
            var allValid = ValidateSubtree(_root);
            if (!allValid)
                _paintDirty = true;
            return allValid;
        }
    }

    private static bool ValidateSubtree(UiNode node)
    {
        bool valid = true;
        if (node.Validation is not null && (node.IsTextInput || node.IsSelect))
        {
            node.IsTouched = true;
            node.ValidationError = node.Validation.Validate(node.Text);
            if (!node.IsValid)
                valid = false;
        }
        foreach (var child in node.Children)
        {
            if (!ValidateSubtree(child))
                valid = false;
        }
        return valid;
    }

    public bool TickAnimations(float deltaSeconds)
    {
        DrainDispatchQueue();
        lock (_sync)
        {
            var (running, layoutAffected) = _animator.Advance(deltaSeconds);
            var toastsActive = _toasts.Tick(deltaSeconds);
            if (!running && !toastsActive)
                return false;

            if (_root is not null && running)
                ApplyAnimations(_root);

            if (layoutAffected)
                _layoutDirty = true;
            _paintDirty = true;
            return true;
        }
    }

    public bool Update(Size viewportSize)
    {
        DrainDispatchQueue();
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
                    using (VirtualWindowContext.Push(_root))
                    {
                        if (_compiledBuilder is not null)
                        {
                            var built = _compiledBuilder(State, _registry, Theme, StyleSheet);
                            result = TreeReconciler.ReconcileBuiltTree(built, _root);
                        }
                        else
                        {
                            result = _reconciler.Reconcile(_template, State, _root, Theme, StyleSheet);
                        }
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
            {
                SyncBusyFlags(_root);
                ApplyAnimations(_root);
            }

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
        UiStyle? animated = null;

        if (effective.Transitions is { Count: > 0 } tr)
        {
            var cur = effective;
            if (tr.TryGetValue("background", out var bgMs) && effective.Background.HasValue)
            {
                cur = cur with { Background = _animator.AnimateColor(node.NodeId, "background", effective.Background.Value, bgMs) };
            }
            if (tr.TryGetValue("color", out var colMs) && effective.Color.HasValue)
            {
                cur = cur with { Color = _animator.AnimateColor(node.NodeId, "color", effective.Color.Value, colMs) };
            }
            if (tr.TryGetValue("opacity", out var opMs))
            {
                var targetOp = effective.Opacity ?? 1f;
                cur = cur with { Opacity = _animator.AnimateFloat(node.NodeId, "opacity", targetOp, opMs) };
            }
            if (tr.TryGetValue("borderradius", out var radMs) && effective.BorderRadius.HasValue)
            {
                cur = cur with { BorderRadius = _animator.AnimateFloat(node.NodeId, "borderradius", effective.BorderRadius.Value, radMs) };
            }
            if (tr.TryGetValue("width", out var wMs) && effective.Width.HasValue && !effective.Width.Value.IsAuto)
            {
                var targetW = effective.Width.Value;
                var w = _animator.AnimateFloat(node.NodeId, "width", targetW.Value, wMs);
                cur = cur with { Width = new Length(w, targetW.Unit) };
            }
            if (tr.TryGetValue("scale", out var scMs))
            {
                var targetSc = effective.Scale ?? 1f;
                cur = cur with { Scale = _animator.AnimateFloat(node.NodeId, "scale", targetSc, scMs) };
            }
            animated = cur;
        }

        if (effective.Animation is not null)
        {
            animated = _animator.EvaluateKeyframe(node.NodeId, effective.Animation, animated ?? effective);
        }

        node.AnimatedStyle = animated;

        if (node.IsToggle)
        {
            node.ToggleProgress = _animator.AnimateFloat(node.NodeId, "toggle", node.IsChecked ? 1f : 0f, 160f);
        }

        foreach (var child in node.Children)
            ApplyAnimations(child);
    }

    private void SyncBusyFlags(UiNode node)
    {
        node.IsBusy = _busyNodeIds.Contains(node.NodeId);
        foreach (var child in node.Children)
            SyncBusyFlags(child);
    }

    private void ObserveAsyncAction(UiNode node, object? maybeTask, string actionLabel)
    {
        Task? task = maybeTask switch
        {
            Task t => t,
            ValueTask vt => vt.AsTask(),
            _ => null
        };

        if (task is null)
            return;

        if (task.IsCompleted)
        {
            if (task.IsFaulted)
            {
                var err = task.Exception?.GetBaseException().Message ?? "Unknown async error";
                _toasts.Error($"{actionLabel} failed: {err}");
            }
            return;
        }

        var nodeId = node.NodeId;
        lock (_sync)
        {
            _busyNodeIds.Add(nodeId);
            node.IsBusy = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();

        _ = ObserveTaskInternalAsync(nodeId, task, actionLabel);
    }

    private async Task ObserveTaskInternalAsync(string nodeId, Task task, string actionLabel)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _toasts.Error($"{actionLabel} failed: {ex.Message}");
        }
        finally
        {
            Post(() =>
            {
                lock (_sync)
                {
                    _busyNodeIds.Remove(nodeId);
                    _treeDirty = true;
                    _paintDirty = true;
                }
                Invalidated?.Invoke();
            });
        }
    }

    public bool DispatchClick(UiNode node)
    {
        if (node.IsDisabled || node.IsBusy)
            return false;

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

            if (node.CompiledOnClickAsync is not null)
                ObserveAsyncAction(node, node.CompiledOnClickAsync(), node.OnClick ?? "Toggle action");
            else if (node.CompiledOnClick is not null)
                node.CompiledOnClick();
            else if (!string.IsNullOrWhiteSpace(node.OnClick) && ExpressionEvaluator.InvokeActionWithResult(node.OnClick, State, node.Scope, out var toggleRes))
                ObserveAsyncAction(node, toggleRes, node.OnClick);

            MarkTreeDirty();
            return true;
        }

        if (node.CompiledOnClickAsync is not null)
        {
            try
            {
                var t = node.CompiledOnClickAsync();
                ObserveAsyncAction(node, t, node.OnClick ?? "Action");
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled async action failed: {ex.Message}");
                return false;
            }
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
            var invoked = ExpressionEvaluator.InvokeActionWithResult(node.OnClick, State, node.Scope, out var result);
            if (invoked)
            {
                ObserveAsyncAction(node, result, node.OnClick);
                MarkTreeDirty();
            }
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
        if (!selectNode.IsSelect || selectNode.IsDisabled)
            return false;

        selectNode.Text = value;
        selectNode.IsDropdownOpen = false;
        selectNode.HoveredOptionIndex = -1;
        selectNode.IsTouched = true;
        selectNode.ValidationError = selectNode.Validation?.Validate(value);

        if (selectNode.CompiledBindSetter is not null)
        {
            selectNode.CompiledBindSetter(value);
        }
        else if (!string.IsNullOrWhiteSpace(selectNode.Bind))
        {
            ExpressionEvaluator.SetMemberValue(selectNode.Bind, value, State, selectNode.Scope);
        }

        if (selectNode.CompiledOnClickAsync is not null)
            ObserveAsyncAction(selectNode, selectNode.CompiledOnClickAsync(), selectNode.OnClick ?? "Select action");
        else if (selectNode.CompiledOnClick is not null)
            selectNode.CompiledOnClick();
        else if (!string.IsNullOrWhiteSpace(selectNode.OnClick) && ExpressionEvaluator.InvokeActionWithResult(selectNode.OnClick, State, selectNode.Scope, out var selRes))
            ObserveAsyncAction(selectNode, selRes, selectNode.OnClick);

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
        if (inputNode.IsDisabled)
            return false;

        inputNode.Text = newText;
        inputNode.CaretIndex = Math.Clamp(inputNode.CaretIndex, 0, newText.Length);
        inputNode.SelectionAnchor = Math.Clamp(inputNode.SelectionAnchor, 0, newText.Length);
        inputNode.IsTouched = true;
        inputNode.ValidationError = inputNode.Validation?.Validate(newText);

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
        if (inputNode.IsDisabled || inputNode.IsBusy)
            return false;

        if (!ValidateNode(inputNode))
            return false;

        if (inputNode.CompiledOnSubmitAsync is not null)
        {
            try
            {
                var t = inputNode.CompiledOnSubmitAsync();
                ObserveAsyncAction(inputNode, t, inputNode.OnSubmit ?? "Submit");
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled async submit failed: {ex.Message}");
                return false;
            }
        }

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
            var invoked = ExpressionEvaluator.InvokeActionWithResult(inputNode.OnSubmit, State, inputNode.Scope, out var result);
            if (invoked)
            {
                ObserveAsyncAction(inputNode, result, inputNode.OnSubmit);
                MarkTreeDirty();
            }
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
        if (modalNode.CompiledOnCloseAsync is not null)
        {
            try
            {
                var t = modalNode.CompiledOnCloseAsync();
                ObserveAsyncAction(modalNode, t, modalNode.OnClose ?? "Modal close");
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled async modal close failed: {ex.Message}");
                return false;
            }
        }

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
            var invoked = ExpressionEvaluator.InvokeActionWithResult(modalNode.OnClose, State, modalNode.Scope, out var result);
            if (invoked)
            {
                ObserveAsyncAction(modalNode, result, modalNode.OnClose);
                MarkTreeDirty();
            }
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

        if (scrollNode.IsVirtualList)
        {
            var pad = scrollNode.Style.Padding ?? Thickness.Zero;
            var viewH = scrollNode.Bounds.Height > 1f ? MathF.Max(1f, scrollNode.Bounds.Height - pad.Vertical) : 600f;
            var slice = VirtualWindowContext.ComputeSlice(
                scrollNode.VirtualTotalCount,
                scrollNode.ItemHeight,
                scrollNode.Style.Gap ?? 0f,
                scrollNode.Overscan,
                next,
                viewH);

            if (slice.StartIndex != scrollNode.VirtualStartIndex)
            {
                lock (_sync)
                {
                    _treeDirty = true;
                    _layoutDirty = true;
                    _paintDirty = true;
                }
                Invalidated?.Invoke();
                return true;
            }
        }

        MarkPaintDirty();
        return true;
    }

    public bool DispatchTableSort(UiNode tableNode, string columnKey)
    {
        if (!tableNode.IsTable || tableNode.IsDisabled || string.IsNullOrWhiteSpace(columnKey))
            return false;

        if (tableNode.CompiledOnSort is not null)
        {
            try
            {
                tableNode.CompiledOnSort(columnKey);
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled table sort failed: {ex.Message}");
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(tableNode.OnSort))
            return false;

        try
        {
            var expr = tableNode.OnSort.Contains('(')
                ? tableNode.OnSort
                : $"{tableNode.OnSort}('{columnKey.Replace("'", "\\'")}')";
            var invoked = ExpressionEvaluator.InvokeActionWithResult(expr, State, tableNode.Scope, out var res);
            if (invoked)
            {
                ObserveAsyncAction(tableNode, res, tableNode.OnSort);
                MarkTreeDirty();
            }
            return invoked;
        }
        catch (Exception ex)
        {
            SetError($"Table sort action '{tableNode.OnSort}' failed: {ex.Message}");
            return false;
        }
    }

    public void OpenContextMenu(UiNode ownerNode, float x, float y)
    {
        if (ownerNode.ContextMenu.Count == 0)
            return;

        ActiveContextMenu = new ActiveContextMenu
        {
            OwnerNode = ownerNode,
            Items = ownerNode.ContextMenu,
            AnchorX = x,
            AnchorY = y
        };
        ActiveTooltip = null;
        MarkPaintDirty();
    }

    public bool CloseContextMenu()
    {
        if (ActiveContextMenu is null)
            return false;
        ActiveContextMenu = null;
        MarkPaintDirty();
        return true;
    }

    public bool DispatchContextMenuItem(int itemIndex)
    {
        var menu = ActiveContextMenu;
        if (menu is null || itemIndex < 0 || itemIndex >= menu.Items.Count)
            return false;

        var item = menu.Items[itemIndex];
        if (item.Separator)
            return false;

        var owner = menu.OwnerNode;
        ActiveContextMenu = null;

        if (item.CompiledOnClickAsync is not null)
        {
            try
            {
                ObserveAsyncAction(owner, item.CompiledOnClickAsync(), item.OnClick ?? item.Label);
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled context menu action failed: {ex.Message}");
                return false;
            }
        }

        if (item.CompiledOnClick is not null)
        {
            try
            {
                item.CompiledOnClick();
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled context menu action failed: {ex.Message}");
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(item.OnClick))
        {
            MarkPaintDirty();
            return false;
        }

        try
        {
            var invoked = ExpressionEvaluator.InvokeActionWithResult(item.OnClick, State, owner.Scope, out var res);
            if (invoked)
            {
                ObserveAsyncAction(owner, res, item.OnClick);
                MarkTreeDirty();
            }
            else
            {
                MarkPaintDirty();
            }
            return invoked;
        }
        catch (Exception ex)
        {
            SetError($"Context menu action '{item.OnClick}' failed: {ex.Message}");
            return false;
        }
    }

    public bool DispatchDrop(UiNode targetNode, string dragPayload)
    {
        if (targetNode.IsDisabled)
            return false;

        if (targetNode.CompiledOnDrop is not null)
        {
            try
            {
                targetNode.CompiledOnDrop(dragPayload);
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled drop action failed: {ex.Message}");
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(targetNode.OnDrop))
            return false;

        try
        {
            var dropScope = new Dictionary<string, object?>(targetNode.Scope, StringComparer.OrdinalIgnoreCase)
            {
                ["$dragData"] = dragPayload,
                ["dragData"] = dragPayload,
                ["$targetData"] = targetNode.DragData ?? targetNode.Key ?? targetNode.NodeId
            };
            var expr = targetNode.OnDrop.Contains('(')
                ? targetNode.OnDrop
                : $"{targetNode.OnDrop}($dragData, $targetData)";
            var invoked = ExpressionEvaluator.InvokeActionWithResult(expr, State, dropScope, out var res);
            if (invoked)
            {
                ObserveAsyncAction(targetNode, res, targetNode.OnDrop);
                MarkTreeDirty();
            }
            return invoked;
        }
        catch (Exception ex)
        {
            SetError($"Drop action '{targetNode.OnDrop}' failed: {ex.Message}");
            return false;
        }
    }

    public bool DispatchShortcut(string rawChord)
    {
        var chord = ShortcutNormalizer.Normalize(rawChord);
        if (string.IsNullOrEmpty(chord) || _root is null)
            return false;

        return TryDispatchShortcutInTree(_root, chord);
    }

    private bool TryDispatchShortcutInTree(UiNode node, string normalizedChord)
    {
        // Search deepest children first so active page / modal shortcuts take precedence over root shortcuts
        for (int i = node.Children.Count - 1; i >= 0; i--)
        {
            if (TryDispatchShortcutInTree(node.Children[i], normalizedChord))
                return true;
        }

        if (node.CompiledShortcuts is not null && node.CompiledShortcuts.TryGetValue(normalizedChord, out var compiled))
        {
            try
            {
                compiled();
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled shortcut '{normalizedChord}' failed: {ex.Message}");
                return false;
            }
        }

        if (node.Shortcuts is not null && node.Shortcuts.TryGetValue(normalizedChord, out var expr))
        {
            try
            {
                var invoked = ExpressionEvaluator.InvokeActionWithResult(expr, State, node.Scope, out var res);
                if (invoked)
                {
                    ObserveAsyncAction(node, res, expr);
                    MarkTreeDirty();
                }
                return invoked;
            }
            catch (Exception ex)
            {
                SetError($"Shortcut '{normalizedChord}' failed: {ex.Message}");
                return false;
            }
        }

        return false;
    }

    public bool DispatchTableRowClick(UiNode tableNode, int rowIndex)
    {
        if (!tableNode.IsTable || tableNode.IsDisabled || rowIndex < 0 || rowIndex >= tableNode.TableItems.Count)
            return false;

        var rowItem = tableNode.TableItems[rowIndex];
        if (tableNode.CompiledOnRowClick is not null)
        {
            try
            {
                tableNode.CompiledOnRowClick(rowItem);
                MarkTreeDirty();
                return true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled table row click failed: {ex.Message}");
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(tableNode.OnRowClick))
            return false;

        try
        {
            var rowScope = new Dictionary<string, object?>(tableNode.Scope, StringComparer.OrdinalIgnoreCase)
            {
                ["row"] = rowItem,
                ["rowIndex"] = rowIndex
            };
            var expr = tableNode.OnRowClick.Contains('(')
                ? tableNode.OnRowClick
                : $"{tableNode.OnRowClick}(row)";
            var invoked = ExpressionEvaluator.InvokeActionWithResult(expr, State, rowScope, out var res);
            if (invoked)
            {
                ObserveAsyncAction(tableNode, res, tableNode.OnRowClick);
                MarkTreeDirty();
            }
            return invoked;
        }
        catch (Exception ex)
        {
            SetError($"Table row click '{tableNode.OnRowClick}' failed: {ex.Message}");
            return false;
        }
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
