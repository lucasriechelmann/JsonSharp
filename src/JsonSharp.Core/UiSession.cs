using System.Collections.Concurrent;
using JsonSharp.Core.Components;
using JsonSharp.Core.Dialogs;
using JsonSharp.Core.HotReload;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Localization;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Navigation;
using JsonSharp.Core.Platform;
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
    private readonly Dictionary<string, ElementOverrides> _elementOverrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly ToastHub _toasts;
    private string? _pendingFocusId;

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
    public LocaleCatalog Locale { get; } = new();
    public UiRouter Router { get; } = new();
    public UiDialogService Dialogs { get; } = new();
    public INativeDialogService? NativeDialogs { get; set; }
    public ActiveContextMenu? ActiveContextMenu { get; private set; }
    public ActiveDragState? ActiveDrag { get; set; }
    public ActiveTooltipState? ActiveTooltip { get; set; }
    public UiNode? Root => _root;
    public string? LastError => _lastError;
    public bool HasPendingAsyncActions { get { lock (_sync) return _busyNodeIds.Count > 0; } }
    public bool NeedsRedraw => _treeDirty || _layoutDirty || _paintDirty || !_dispatchQueue.IsEmpty || _toasts.HasActiveToasts;

    public event Action? Invalidated;
    public event Action<UiNode?>? FocusChanged;

    /// <summary>Returns a code-behind handle to the element with the specified <c>id</c>.</summary>
    public ElementRef Element(string id) => new(this, id);

    /// <summary>Indexer shorthand for <see cref="Element(string)"/> (e.g. <c>session["resetBtn"].Background = "#22C55E"</c>).</summary>
    public ElementRef this[string id] => new(this, id);

    /// <summary>Finds a live <see cref="UiNode"/> in the current tree by its <c>id</c> (case-insensitive).</summary>
    public UiNode? FindById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        lock (_sync)
        {
            return _root is null ? null : FindNodeRecursive(_root, id);
        }
    }

    internal ElementOverrides? TryGetOverrides(string id)
    {
        lock (_sync)
        {
            return _elementOverrides.TryGetValue(id, out var ov) ? ov : null;
        }
    }

    internal void MutateOverride(string id, Action<ElementOverrides> mutator)
    {
        lock (_sync)
        {
            if (!_elementOverrides.TryGetValue(id, out var ov))
            {
                ov = new ElementOverrides();
                _elementOverrides[id] = ov;
            }
            mutator(ov);
            _treeDirty = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
    }

    public void ClearOverrides(string id)
    {
        bool removed;
        lock (_sync)
        {
            removed = _elementOverrides.Remove(id);
            if (removed)
            {
                _treeDirty = true;
                _paintDirty = true;
            }
        }
        if (removed)
            Invalidated?.Invoke();
    }

    public void ClearAllOverrides()
    {
        bool hadAny;
        lock (_sync)
        {
            hadAny = _elementOverrides.Count > 0;
            _elementOverrides.Clear();
            if (hadAny)
            {
                _treeDirty = true;
                _paintDirty = true;
            }
        }
        if (hadAny)
            Invalidated?.Invoke();
    }

    public bool FocusElement(string id)
    {
        UiNode? target;
        lock (_sync)
        {
            if (_root is null)
            {
                _pendingFocusId = id;
                _paintDirty = true;
                return true;
            }

            target = FindNodeRecursive(_root, id);
            if (target is null || !target.IsFocusable)
                return false;

            ClearFocusFlags(_root);
            target.IsFocused = true;
            _pendingFocusId = null;
            _paintDirty = true;
        }

        FocusChanged?.Invoke(target);
        Invalidated?.Invoke();
        return true;
    }

    public bool ClearFocus()
    {
        lock (_sync)
        {
            _pendingFocusId = null;
            if (_root is not null)
                ClearFocusFlags(_root);
            _paintDirty = true;
        }

        FocusChanged?.Invoke(null);
        Invalidated?.Invoke();
        return true;
    }

    public bool SelectAllText(string id)
    {
        if (!FocusElement(id))
            return false;

        lock (_sync)
        {
            var node = _root is null ? null : FindNodeRecursive(_root, id);
            if (node is null || !node.IsTextInput)
                return false;
            var len = (node.Text ?? string.Empty).Length;
            node.SelectionAnchor = 0;
            node.CaretIndex = len;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
        return true;
    }

    public bool ScrollElementTo(string id, float offsetY)
    {
        lock (_sync)
        {
            var node = _root is null ? null : FindNodeRecursive(_root, id);
            if (node is null || !node.IsScrollable)
                return false;
            var clamped = Math.Clamp(offsetY, 0f, node.MaxScrollY);
            if (MathF.Abs(clamped - node.ScrollOffsetY) < 0.01f)
                return false;
            node.ScrollOffsetY = clamped;
            if (node.IsVirtualList)
                _treeDirty = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
        return true;
    }

    public bool ScrollElementIntoView(string id)
    {
        lock (_sync)
        {
            if (_root is null)
                return false;

            var path = new List<UiNode>();
            if (!FindNodePath(_root, id, path) || path.Count < 2)
                return false;

            var target = path[^1];
            UiNode? scrollParent = null;
            for (int i = path.Count - 2; i >= 0; i--)
            {
                if (path[i].IsScrollable)
                {
                    scrollParent = path[i];
                    break;
                }
            }

            if (scrollParent is null)
                return false;

            var pad = scrollParent.Style.Padding ?? Thickness.Zero;
            var viewTop = scrollParent.Bounds.Y + pad.Top;
            var viewHeight = MathF.Max(1f, scrollParent.Bounds.Height - pad.Vertical);
            var viewBottom = viewTop + viewHeight;

            var targetTop = target.Bounds.Y;
            var targetBottom = target.Bounds.Y + target.Bounds.Height;

            float nextScroll = scrollParent.ScrollOffsetY;
            if (targetTop < viewTop)
                nextScroll -= (viewTop - targetTop);
            else if (targetBottom > viewBottom)
                nextScroll += (targetBottom - viewBottom);
            else
                return false;

            nextScroll = Math.Clamp(nextScroll, 0f, scrollParent.MaxScrollY);
            if (MathF.Abs(nextScroll - scrollParent.ScrollOffsetY) < 0.01f)
                return false;

            scrollParent.ScrollOffsetY = nextScroll;
            if (scrollParent.IsVirtualList)
                _treeDirty = true;
            _paintDirty = true;
        }
        Invalidated?.Invoke();
        return true;
    }

    private static UiNode? FindNodeRecursive(UiNode node, string id)
    {
        if (string.Equals(node.NodeId, id, StringComparison.OrdinalIgnoreCase))
            return node;
        for (int i = 0; i < node.Children.Count; i++)
        {
            var found = FindNodeRecursive(node.Children[i], id);
            if (found is not null)
                return found;
        }
        return null;
    }

    private static bool FindNodePath(UiNode node, string id, List<UiNode> path)
    {
        path.Add(node);
        if (string.Equals(node.NodeId, id, StringComparison.OrdinalIgnoreCase))
            return true;
        for (int i = 0; i < node.Children.Count; i++)
        {
            if (FindNodePath(node.Children[i], id, path))
                return true;
        }
        path.RemoveAt(path.Count - 1);
        return false;
    }

    private static void ClearFocusFlags(UiNode node)
    {
        node.IsFocused = false;
        for (int i = 0; i < node.Children.Count; i++)
            ClearFocusFlags(node.Children[i]);
    }

    public void SetLocale(string locale) => Locale.ActiveLocale = locale;
    public string T(string key, string? fallback = null) => Locale.Translate(key, fallback);

    private void ApplySessionOverlays(UiNode root)
    {
        ExpandRouterOutlets(root);
        ApplyOverridesToTree(root);

        if (Dialogs.HasOpenDialogs)
        {
            var overlays = Dialogs.BuildDialogOverlays(Theme, StyleSheet, _registry, State);
            for (int i = 0; i < overlays.Count; i++)
                root.Children.Add(overlays[i]);
        }

        if (Locale.HasLocales)
            ApplyLocaleToTree(root);
    }

    private void ApplyLocaleToTree(UiNode node)
    {
        if (!node.IsTextEditable && node.Text is not null && node.Text.Contains("@t.", StringComparison.Ordinal))
            node.Text = Locale.ResolveText(node.Text);
        if (node.Label is not null && node.Label.Contains("@t.", StringComparison.Ordinal))
            node.Label = Locale.ResolveText(node.Label);
        if (node.Placeholder is not null && node.Placeholder.Contains("@t.", StringComparison.Ordinal))
            node.Placeholder = Locale.ResolveText(node.Placeholder);
        if (node.Tooltip is not null && node.Tooltip.Contains("@t.", StringComparison.Ordinal))
            node.Tooltip = Locale.ResolveText(node.Tooltip);
        if (node.AriaLabel is not null && node.AriaLabel.Contains("@t.", StringComparison.Ordinal))
            node.AriaLabel = Locale.ResolveText(node.AriaLabel);

        for (int i = 0; i < node.Children.Count; i++)
            ApplyLocaleToTree(node.Children[i]);
    }

    private void ExpandRouterOutlets(UiNode node)
    {
        if (node.Type.Equals("RouterOutlet", StringComparison.OrdinalIgnoreCase))
        {
            node.Children.Clear();
            var page = Router.BuildCurrentRoute(Theme, StyleSheet, _registry, State, _reconciler, node.NodeId);
            if (page is not null)
                node.Children.Add(page);
        }

        for (int i = 0; i < node.Children.Count; i++)
            ExpandRouterOutlets(node.Children[i]);
    }

    private void ApplyOverridesToTree(UiNode node)
    {
        if (_elementOverrides.Count == 0)
            return;

        if (_elementOverrides.TryGetValue(node.NodeId, out var ov))
        {
            if (ov.Text is not null) node.Text = ov.Text;
            if (ov.Label is not null) node.Label = ov.Label;
            if (ov.Placeholder is not null) node.Placeholder = ov.Placeholder;
            if (ov.Tooltip is not null) node.Tooltip = ov.Tooltip;
            if (ov.ErrorText is not null) node.ExplicitErrorText = string.IsNullOrWhiteSpace(ov.ErrorText) ? null : ov.ErrorText;
            if (ov.IsDisabled.HasValue) node.IsDisabled = ov.IsDisabled.Value;
            if (ov.IsChecked.HasValue)
            {
                node.IsChecked = ov.IsChecked.Value;
                node.ToggleProgress = ov.IsChecked.Value ? 1f : 0f;
            }
            if (ov.NumericValue.HasValue) node.NumericValue = ov.NumericValue.Value;

            if (ov.StyleOverlay is not null)
                node.Style = node.Style.Merge(ov.StyleOverlay);

            if (ov.DynamicStyles is { Count: > 0 })
            {
                var style = node.Style;
                foreach (var kv in ov.DynamicStyles)
                    style = StylePropertyApplier.Apply(style, kv.Key, kv.Value, Theme);
                node.Style = style;
            }

            if (ov.HasAnyClickHandler)
                node.HasExternalClickHandler = true;

            if (ov.OverrideNodeChildrenFactory is not null)
            {
                node.Children.Clear();
                node.Children.AddRange(ov.OverrideNodeChildrenFactory(Theme, StyleSheet, _registry, State));
            }
            else if (ov.OverrideTemplates is not null)
            {
                node.Children.Clear();
                for (int i = 0; i < ov.OverrideTemplates.Count; i++)
                {
                    node.Children.AddRange(_reconciler.BuildSubtree(ov.OverrideTemplates[i], State, Theme, StyleSheet, $"{node.NodeId}/child", i));
                }
            }
        }

        for (int i = node.Children.Count - 1; i >= 0; i--)
        {
            var child = node.Children[i];
            if (_elementOverrides.TryGetValue(child.NodeId, out var childOv) && childOv.IsVisible == false)
            {
                node.Children.RemoveAt(i);
                continue;
            }
            ApplyOverridesToTree(child);
        }
    }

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
        Locale.Changed += () => MarkTreeDirty();
        Router.Navigated += _ => MarkTreeDirty();
        Dialogs.Changed += () => MarkTreeDirty();

        _stateSubscription = new ReactiveStateSubscription(state);
        _stateSubscription.StateChanged += () => MarkTreeDirty();

        if (!string.IsNullOrWhiteSpace(watchFilePath) && File.Exists(watchFilePath))
        {
            _watcher = new MarkupFileWatcher(watchFilePath, componentsDirectory);
            _watcher.Reloaded += OnHotReloaded;
            _watcher.ReloadFailed += OnHotReloadError;
        }
    }

    /// <summary>
    /// Creates a pure C# <see cref="UiSession"/> using the Fluent UI Builder without any JSON files.
    /// </summary>
    public static UiSession FromBuilder(
        Func<Builder.ElementBuilder> viewBuilder,
        object? state = null,
        ComponentRegistry? registry = null,
        UiTheme? theme = null,
        ITextMeasurer? textMeasurer = null,
        StyleSheet? styleSheet = null,
        string? baseDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(viewBuilder);
        return FromCompiled(
            (st, reg, th, ss) => viewBuilder().Build(th, ss, reg, st),
            state,
            registry,
            theme,
            textMeasurer,
            styleSheet,
            baseDirectory);
    }

    /// <summary>
    /// Creates a strongly-typed pure C# <see cref="UiSession"/> using the Fluent UI Builder without any JSON files.
    /// </summary>
    public static UiSession FromBuilder<TState>(
        Func<TState, Builder.ElementBuilder> viewBuilder,
        TState state,
        ComponentRegistry? registry = null,
        UiTheme? theme = null,
        ITextMeasurer? textMeasurer = null,
        StyleSheet? styleSheet = null,
        string? baseDirectory = null) where TState : class
    {
        ArgumentNullException.ThrowIfNull(viewBuilder);
        ArgumentNullException.ThrowIfNull(state);
        return FromCompiled(
            (st, reg, th, ss) => viewBuilder((TState)st!).Build(th, ss, reg, st),
            state,
            registry,
            theme,
            textMeasurer,
            styleSheet,
            baseDirectory);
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
            var continuousActive = _root is not null && AdvanceContinuousAnimations(_root, deltaSeconds);
            if (!running && !toastsActive && !continuousActive)
                return false;

            if (_root is not null && running)
                ApplyAnimations(_root);

            if (layoutAffected)
                _layoutDirty = true;
            _paintDirty = true;
            return true;
        }
    }

    private static bool AdvanceContinuousAnimations(UiNode node, float deltaSeconds)
    {
        bool active = false;
        if (node.IsSpinner || (node.IsProgressBar && node.IsIndeterminate))
        {
            node.AnimationPhase = (node.AnimationPhase + deltaSeconds * (node.IsSpinner ? 1.15f : 0.75f)) % 1f;
            active = true;
        }
        for (int i = 0; i < node.Children.Count; i++)
        {
            if (AdvanceContinuousAnimations(node.Children[i], deltaSeconds))
                active = true;
        }
        return active;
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
                            ApplySessionOverlays(built);
                            result = TreeReconciler.ReconcileBuiltTree(built, _root);
                        }
                        else
                        {
                            result = _reconciler.Reconcile(_template, State, _root, Theme, StyleSheet, ApplySessionOverlays);
                        }
                    }

                    _root = result.Root;
                    if (_pendingFocusId is not null && _root is not null)
                    {
                        var pendingTarget = FindNodeRecursive(_root, _pendingFocusId);
                        _pendingFocusId = null;
                        if (pendingTarget is not null && pendingTarget.IsFocusable)
                        {
                            ClearFocusFlags(_root);
                            pendingTarget.IsFocused = true;
                            FocusChanged?.Invoke(pendingTarget);
                        }
                    }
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
        if (State is ILocaleAwareState localized && !string.IsNullOrWhiteSpace(localized.ActiveLocale))
        {
            Locale.ActiveLocale = localized.ActiveLocale;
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

        if (node.IsToggle || node.IsCheckbox)
        {
            var nextVal = node.IsCheckbox && node.IsIndeterminate ? true : !node.IsChecked;
            node.IsChecked = nextVal;
            node.IsIndeterminate = false;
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

            InvokeExternalClickHandlers(node);
            MarkTreeDirty();
            return true;
        }

        bool handled = false;
        if (node.CompiledOnClickAsync is not null)
        {
            try
            {
                var t = node.CompiledOnClickAsync();
                ObserveAsyncAction(node, t, node.OnClick ?? "Action");
                handled = true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled async action failed: {ex.Message}");
                return false;
            }
        }
        else if (node.CompiledOnClick is not null)
        {
            try
            {
                node.CompiledOnClick();
                handled = true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled action failed: {ex.Message}");
                return false;
            }
        }
        else if (!string.IsNullOrWhiteSpace(node.OnClick))
        {
            try
            {
                var invoked = ExpressionEvaluator.InvokeActionWithResult(node.OnClick, State, node.Scope, out var result);
                if (invoked)
                {
                    ObserveAsyncAction(node, result, node.OnClick);
                    handled = true;
                }
            }
            catch (Exception ex)
            {
                SetError($"Action '{node.OnClick}' failed: {ex.Message}");
                return false;
            }
        }

        if (InvokeExternalClickHandlers(node))
            handled = true;

        if (handled)
            MarkTreeDirty();

        return handled;
    }

    private bool InvokeExternalClickHandlers(UiNode node)
    {
        List<Action>? syncHandlers = null;
        List<Func<Task>>? asyncHandlers = null;
        lock (_sync)
        {
            if (_elementOverrides.TryGetValue(node.NodeId, out var ov))
            {
                if (ov.ClickHandlers is { Count: > 0 })
                    syncHandlers = [.. ov.ClickHandlers];
                if (ov.ClickAsyncHandlers is { Count: > 0 })
                    asyncHandlers = [.. ov.ClickAsyncHandlers];
            }
        }

        bool invoked = false;
        if (syncHandlers is not null)
        {
            foreach (var h in syncHandlers)
            {
                try { h(); invoked = true; }
                catch (Exception ex) { SetError($"Element '{node.NodeId}' Click handler failed: {ex.Message}"); }
            }
        }
        if (asyncHandlers is not null)
        {
            foreach (var h in asyncHandlers)
            {
                try { ObserveAsyncAction(node, h(), $"{node.NodeId}.Click"); invoked = true; }
                catch (Exception ex) { SetError($"Element '{node.NodeId}' async Click handler failed: {ex.Message}"); }
            }
        }
        return invoked;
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

    public bool SelectRadioOption(UiNode radioNode, string value)
    {
        if (!radioNode.IsRadioGroup || radioNode.IsDisabled)
            return false;

        if (string.Equals(radioNode.Text, value, StringComparison.Ordinal))
            return false;

        radioNode.Text = value;
        if (radioNode.CompiledBindSetter is not null)
            radioNode.CompiledBindSetter(value);
        else if (!string.IsNullOrWhiteSpace(radioNode.Bind))
            ExpressionEvaluator.SetMemberValue(radioNode.Bind, value, State, radioNode.Scope);

        if (radioNode.CompiledOnClickAsync is not null)
            ObserveAsyncAction(radioNode, radioNode.CompiledOnClickAsync(), radioNode.OnClick ?? "Radio action");
        else if (radioNode.CompiledOnClick is not null)
            radioNode.CompiledOnClick();
        else if (!string.IsNullOrWhiteSpace(radioNode.OnClick) && ExpressionEvaluator.InvokeActionWithResult(radioNode.OnClick, State, radioNode.Scope, out var rRes))
            ObserveAsyncAction(radioNode, rRes, radioNode.OnClick);

        InvokeExternalClickHandlers(radioNode);
        MarkTreeDirty();
        return true;
    }

    public bool SelectTab(UiNode tabsNode, string value)
    {
        if (!tabsNode.IsTabs || tabsNode.IsDisabled)
            return false;

        if (string.Equals(tabsNode.Text, value, StringComparison.Ordinal))
            return false;

        tabsNode.Text = value;
        if (tabsNode.CompiledBindSetter is not null)
            tabsNode.CompiledBindSetter(value);
        else if (!string.IsNullOrWhiteSpace(tabsNode.Bind))
            ExpressionEvaluator.SetMemberValue(tabsNode.Bind, value, State, tabsNode.Scope);

        if (tabsNode.CompiledOnClickAsync is not null)
            ObserveAsyncAction(tabsNode, tabsNode.CompiledOnClickAsync(), tabsNode.OnClick ?? "Tab action");
        else if (tabsNode.CompiledOnClick is not null)
            tabsNode.CompiledOnClick();
        else if (!string.IsNullOrWhiteSpace(tabsNode.OnClick) && ExpressionEvaluator.InvokeActionWithResult(tabsNode.OnClick, State, tabsNode.Scope, out var tRes))
            ObserveAsyncAction(tabsNode, tRes, tabsNode.OnClick);

        InvokeExternalClickHandlers(tabsNode);
        MarkTreeDirty();
        return true;
    }

    public bool TogglePasswordReveal(UiNode passwordNode)
    {
        if (!passwordNode.IsPasswordInput || passwordNode.IsDisabled || !passwordNode.RevealToggle)
            return false;

        passwordNode.IsPasswordVisible = !passwordNode.IsPasswordVisible;
        MarkPaintDirty();
        return true;
    }

    public bool StepNumberInput(UiNode numberNode, int deltaSteps)
    {
        if (!numberNode.IsNumberInput || numberNode.IsDisabled || deltaSteps == 0)
            return false;

        var step = numberNode.Step > 0f ? numberNode.Step : 1f;
        var next = numberNode.NumericValue + deltaSteps * step;
        if (float.IsFinite(numberNode.Min)) next = MathF.Max(numberNode.Min, next);
        if (float.IsFinite(numberNode.Max)) next = MathF.Min(numberNode.Max, next);
        next = MathF.Round(next * 10000f) / 10000f;

        if (MathF.Abs(next - numberNode.NumericValue) < 0.00001f)
            return false;

        var formatted = !string.IsNullOrWhiteSpace(numberNode.Format)
            ? next.ToString(numberNode.Format, System.Globalization.CultureInfo.InvariantCulture)
            : next.ToString("G", System.Globalization.CultureInfo.InvariantCulture);

        PushUndoSnapshot(numberNode);
        numberNode.NumericValue = next;
        numberNode.Text = formatted;
        numberNode.CaretIndex = formatted.Length;
        numberNode.SelectionAnchor = formatted.Length;

        if (numberNode.CompiledBindSetter is not null)
            numberNode.CompiledBindSetter(next);
        else if (!string.IsNullOrWhiteSpace(numberNode.Bind))
            ExpressionEvaluator.SetMemberValue(numberNode.Bind, next, State, numberNode.Scope);

        MarkTreeDirty();
        return true;
    }

    public bool UndoInput(UiNode inputNode)
    {
        if (!inputNode.IsTextEditable || inputNode.IsDisabled || inputNode.UndoHistory is not { Count: > 0 })
            return false;

        inputNode.RedoHistory ??= new Stack<string>();
        inputNode.RedoHistory.Push(inputNode.Text ?? string.Empty);
        var prev = inputNode.UndoHistory.Pop();
        return UpdateInputTextCore(inputNode, prev, recordUndo: false);
    }

    public bool RedoInput(UiNode inputNode)
    {
        if (!inputNode.IsTextEditable || inputNode.IsDisabled || inputNode.RedoHistory is not { Count: > 0 })
            return false;

        inputNode.UndoHistory ??= new Stack<string>();
        inputNode.UndoHistory.Push(inputNode.Text ?? string.Empty);
        var next = inputNode.RedoHistory.Pop();
        return UpdateInputTextCore(inputNode, next, recordUndo: false);
    }

    private static void PushUndoSnapshot(UiNode inputNode)
    {
        inputNode.UndoHistory ??= new Stack<string>();
        var current = inputNode.Text ?? string.Empty;
        if (inputNode.UndoHistory.Count == 0 || !string.Equals(inputNode.UndoHistory.Peek(), current, StringComparison.Ordinal))
        {
            if (inputNode.UndoHistory.Count >= 64)
            {
                var kept = inputNode.UndoHistory.Take(63).Reverse().ToList();
                inputNode.UndoHistory.Clear();
                foreach (var item in kept) inputNode.UndoHistory.Push(item);
            }
            inputNode.UndoHistory.Push(current);
        }
        inputNode.RedoHistory?.Clear();
    }

    public bool UpdateInputText(UiNode inputNode, string newText) =>
        UpdateInputTextCore(inputNode, newText, recordUndo: true);

    private bool UpdateInputTextCore(UiNode inputNode, string newText, bool recordUndo)
    {
        if (inputNode.IsDisabled)
            return false;

        if (inputNode.MaxLength.HasValue && newText.Length > inputNode.MaxLength.Value)
            newText = newText[..inputNode.MaxLength.Value];

        if (recordUndo && !string.Equals(inputNode.Text ?? string.Empty, newText, StringComparison.Ordinal))
            PushUndoSnapshot(inputNode);

        inputNode.Text = newText;
        inputNode.CaretIndex = Math.Clamp(inputNode.CaretIndex, 0, newText.Length);
        inputNode.SelectionAnchor = Math.Clamp(inputNode.SelectionAnchor, 0, newText.Length);
        inputNode.IsTouched = true;
        inputNode.ValidationError = inputNode.Validation?.Validate(newText);

        if (inputNode.IsNumberInput)
        {
            if (float.TryParse(newText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
            {
                if (float.IsFinite(inputNode.Min)) parsed = MathF.Max(inputNode.Min, parsed);
                if (float.IsFinite(inputNode.Max)) parsed = MathF.Min(inputNode.Max, parsed);
                inputNode.NumericValue = parsed;
                if (inputNode.CompiledBindSetter is not null)
                    inputNode.CompiledBindSetter(parsed);
                else if (!string.IsNullOrWhiteSpace(inputNode.Bind))
                    ExpressionEvaluator.SetMemberValue(inputNode.Bind, parsed, State, inputNode.Scope);
            }
        }
        else if (inputNode.CompiledBindSetter is not null)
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

        List<Action<string>>? textHandlers = null;
        lock (_sync)
        {
            if (_elementOverrides.TryGetValue(inputNode.NodeId, out var ov) && ov.TextChangedHandlers is { Count: > 0 })
                textHandlers = [.. ov.TextChangedHandlers];
        }
        if (textHandlers is not null)
        {
            foreach (var h in textHandlers)
            {
                try { h(newText); }
                catch (Exception ex) { SetError($"Element '{inputNode.NodeId}' TextChanged handler failed: {ex.Message}"); }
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

        bool handled = false;
        if (inputNode.CompiledOnSubmitAsync is not null)
        {
            try
            {
                var t = inputNode.CompiledOnSubmitAsync();
                ObserveAsyncAction(inputNode, t, inputNode.OnSubmit ?? "Submit");
                handled = true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled async submit failed: {ex.Message}");
                return false;
            }
        }
        else if (inputNode.CompiledOnSubmit is not null)
        {
            try
            {
                inputNode.CompiledOnSubmit();
                handled = true;
            }
            catch (Exception ex)
            {
                SetError($"Compiled submit action failed: {ex.Message}");
                return false;
            }
        }
        else if (!string.IsNullOrWhiteSpace(inputNode.OnSubmit))
        {
            try
            {
                var invoked = ExpressionEvaluator.InvokeActionWithResult(inputNode.OnSubmit, State, inputNode.Scope, out var result);
                if (invoked)
                {
                    ObserveAsyncAction(inputNode, result, inputNode.OnSubmit);
                    handled = true;
                }
            }
            catch (Exception ex)
            {
                SetError($"Submit action '{inputNode.OnSubmit}' failed: {ex.Message}");
                return false;
            }
        }

        List<Action>? submitHandlers = null;
        List<Func<Task>>? submitAsyncHandlers = null;
        lock (_sync)
        {
            if (_elementOverrides.TryGetValue(inputNode.NodeId, out var ov))
            {
                if (ov.SubmitHandlers is { Count: > 0 }) submitHandlers = [.. ov.SubmitHandlers];
                if (ov.SubmitAsyncHandlers is { Count: > 0 }) submitAsyncHandlers = [.. ov.SubmitAsyncHandlers];
            }
        }
        if (submitHandlers is not null)
        {
            foreach (var h in submitHandlers)
            {
                try { h(); handled = true; }
                catch (Exception ex) { SetError($"Element '{inputNode.NodeId}' Submit handler failed: {ex.Message}"); }
            }
        }
        if (submitAsyncHandlers is not null)
        {
            foreach (var h in submitAsyncHandlers)
            {
                try { ObserveAsyncAction(inputNode, h(), $"{inputNode.NodeId}.Submit"); handled = true; }
                catch (Exception ex) { SetError($"Element '{inputNode.NodeId}' async Submit handler failed: {ex.Message}"); }
            }
        }

        if (handled)
            MarkTreeDirty();
        return handled;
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
