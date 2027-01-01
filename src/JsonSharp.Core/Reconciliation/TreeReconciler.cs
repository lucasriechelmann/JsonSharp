using System.Collections;
using System.Globalization;
using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.State;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Reconciliation;

public readonly record struct ReconcileResult(
    UiNode Root,
    bool LayoutDirty,
    bool PaintDirty,
    int AddedCount,
    int UpdatedCount,
    int RemovedCount);

public sealed class TreeReconciler
{
    private readonly ComponentRegistry _registry;

    public TreeReconciler(ComponentRegistry? registry = null)
    {
        _registry = registry ?? new ComponentRegistry();
    }

    public ReconcileResult Reconcile(
        ElementTemplate template,
        object? rootState,
        UiNode? previousRoot,
        UiTheme? theme = null,
        StyleSheet? styleSheet = null)
    {
        var emptyScope = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var built = BuildNodes(template, rootState, emptyScope, "root", 0, theme, styleSheet);
        var newRoot = built.Count > 0
            ? built[0]
            : new UiNode { NodeId = "root", Type = "Box" };

        return ReconcileBuiltTree(newRoot, previousRoot);
    }

    public static ReconcileResult ReconcileBuiltTree(UiNode newRoot, UiNode? previousRoot)
    {
        if (previousRoot is null)
        {
            InitializeAnimatedDefaults(newRoot);
            return new ReconcileResult(newRoot, LayoutDirty: true, PaintDirty: true, CountNodes(newRoot), 0, 0);
        }

        int added = 0, updated = 0, removed = 0;
        bool layoutDirty = false, paintDirty = false;

        var reconciled = DiffNode(previousRoot, newRoot, ref layoutDirty, ref paintDirty, ref added, ref updated, ref removed);
        return new ReconcileResult(reconciled, layoutDirty, paintDirty, added, updated, removed);
    }

    private static void InitializeAnimatedDefaults(UiNode node)
    {
        if (node.IsToggle)
            node.ToggleProgress = node.IsChecked ? 1f : 0f;
        foreach (var child in node.Children)
            InitializeAnimatedDefaults(child);
    }

    private List<UiNode> BuildNodes(
        ElementTemplate template,
        object? rootState,
        IReadOnlyDictionary<string, object?> scope,
        string pathPrefix,
        int siblingIndex,
        UiTheme? theme,
        StyleSheet? styleSheet)
    {
        var result = new List<UiNode>();

        if (!string.IsNullOrWhiteSpace(template.For))
        {
            var loop = ExpressionEvaluator.ParseForDirective(template.For);
            var collectionVal = ExpressionEvaluator.Evaluate(loop.CollectionExpression, rootState, scope);
            if (collectionVal is IEnumerable enumerable and not string)
            {
                int idx = 0;
                foreach (var item in enumerable)
                {
                    var itemScope = new Dictionary<string, object?>(scope, StringComparer.OrdinalIgnoreCase)
                    {
                        [loop.ItemName] = item
                    };
                    if (!string.IsNullOrEmpty(loop.IndexName))
                        itemScope[loop.IndexName] = idx;

                    var singleTemplate = template with { For = null };
                    var itemKey = !string.IsNullOrEmpty(template.Key)
                        ? ExpressionEvaluator.Interpolate(template.Key, rootState, itemScope)
                        : idx.ToString();

                    var node = BuildSingleNode(singleTemplate, rootState, itemScope, $"{pathPrefix}[{siblingIndex}]#{itemKey}", itemKey, theme, styleSheet);
                    if (node is not null)
                        result.Add(node);
                    idx++;
                }
            }
            return result;
        }

        var single = BuildSingleNode(template, rootState, scope, $"{pathPrefix}/{siblingIndex}", template.Key, theme, styleSheet);
        if (single is not null)
            result.Add(single);

        return result;
    }

    private UiNode? BuildSingleNode(
        ElementTemplate template,
        object? rootState,
        IReadOnlyDictionary<string, object?> scope,
        string defaultNodeId,
        string? explicitKey,
        UiTheme? theme,
        StyleSheet? styleSheet)
    {
        if (!string.IsNullOrWhiteSpace(template.If) &&
            !ExpressionEvaluator.EvaluateBool(template.If, rootState, scope))
        {
            return null;
        }

        var activeScope = scope;
        int expandDepth = 0;
        while (_registry.TryExpandCustomComponent(template, out var expanded, out var isJsonComp) && expandDepth < 8)
        {
            if (isJsonComp)
            {
                var compScope = new Dictionary<string, object?>(activeScope, StringComparer.OrdinalIgnoreCase);
                foreach (var kv in template.Props)
                {
                    compScope[kv.Key] = EvaluatePropValue(kv.Value, rootState, activeScope);
                }
                if (template.Text is not null)
                    compScope["text"] = EvaluatePropValue(template.Text, rootState, activeScope);
                if (template.Label is not null)
                    compScope["label"] = EvaluatePropValue(template.Label, rootState, activeScope);
                activeScope = compScope;
            }
            template = expanded;
            expandDepth++;
        }

        var key = !string.IsNullOrEmpty(explicitKey)
            ? ExpressionEvaluator.Interpolate(explicitKey, rootState, activeScope)
            : null;

        var nodeId = !string.IsNullOrEmpty(template.Id)
            ? template.Id
            : !string.IsNullOrEmpty(key)
                ? $"{defaultNodeId}:{key}"
                : defaultNodeId;

        // Cascade: global class layers (with extends inheritance) -> inline element style layers
        var classLayers = ResolvedStyleLayers.Empty;
        if (styleSheet is not null && !string.IsNullOrWhiteSpace(template.Class))
        {
            var evaluatedClass = ExpressionEvaluator.Interpolate(template.Class, rootState, activeScope);
            classLayers = styleSheet.ResolveClasses(evaluatedClass);
        }

        var inlineLayers = new ResolvedStyleLayers(
            template.Style,
            template.DynamicStyle,
            template.HoverStyle,
            template.DynamicHoverStyle,
            template.PressedStyle,
            template.DynamicPressedStyle,
            template.FocusStyle,
            template.DynamicFocusStyle);

        var merged = StyleSheet.MergeLayers(classLayers, inlineLayers);

        var evaluatedStyle = EvaluateDynamicStyle(merged.Style, merged.DynamicStyle, rootState, activeScope, theme);
        var evaluatedHover = merged.HoverStyle is not null || merged.DynamicHoverStyle is not null
            ? EvaluateDynamicStyle(merged.HoverStyle ?? UiStyle.Empty, merged.DynamicHoverStyle, rootState, activeScope, theme)
            : null;
        var evaluatedPressed = merged.PressedStyle is not null || merged.DynamicPressedStyle is not null
            ? EvaluateDynamicStyle(merged.PressedStyle ?? UiStyle.Empty, merged.DynamicPressedStyle, rootState, activeScope, theme)
            : null;
        var evaluatedFocus = merged.FocusStyle is not null || merged.DynamicFocusStyle is not null
            ? EvaluateDynamicStyle(merged.FocusStyle ?? UiStyle.Empty, merged.DynamicFocusStyle, rootState, activeScope, theme)
            : null;
        var evaluatedSm = template.SmStyle is not null || template.DynamicSmStyle is not null
            ? EvaluateDynamicStyle(template.SmStyle ?? UiStyle.Empty, template.DynamicSmStyle, rootState, activeScope, theme)
            : null;
        var evaluatedMd = template.MdStyle is not null || template.DynamicMdStyle is not null
            ? EvaluateDynamicStyle(template.MdStyle ?? UiStyle.Empty, template.DynamicMdStyle, rootState, activeScope, theme)
            : null;
        var evaluatedLg = template.LgStyle is not null || template.DynamicLgStyle is not null
            ? EvaluateDynamicStyle(template.LgStyle ?? UiStyle.Empty, template.DynamicLgStyle, rootState, activeScope, theme)
            : null;

        string? textValue = null;
        bool isChecked = false;
        float numericValue = 0f;
        var typeLower = template.Type.ToLowerInvariant();

        if ((typeLower is "textinput" or "select") && !string.IsNullOrWhiteSpace(template.Bind))
        {
            var bound = ExpressionEvaluator.Evaluate(template.Bind, rootState, activeScope);
            textValue = bound?.ToString() ?? string.Empty;
        }
        else if (typeLower == "toggle" && !string.IsNullOrWhiteSpace(template.Bind))
        {
            isChecked = ExpressionEvaluator.EvaluateBool(template.Bind, rootState, activeScope);
        }
        else if (typeLower == "slider" && !string.IsNullOrWhiteSpace(template.Bind))
        {
            var bound = ExpressionEvaluator.Evaluate(template.Bind, rootState, activeScope);
            if (bound is IConvertible conv)
                numericValue = Convert.ToSingle(conv, CultureInfo.InvariantCulture);
        }
        else
        {
            textValue = template.Text is not null
                ? ExpressionEvaluator.Interpolate(template.Text, rootState, activeScope)
                : null;
        }

        bool isDisabled = false;
        if (!string.IsNullOrWhiteSpace(template.Disabled))
        {
            var trimmedDis = template.Disabled.Trim();
            if (trimmedDis.StartsWith("{{", StringComparison.Ordinal) && trimmedDis.EndsWith("}}", StringComparison.Ordinal))
                isDisabled = ExpressionEvaluator.EvaluateBool(trimmedDis[2..^2], rootState, activeScope);
            else
                isDisabled = ExpressionEvaluator.EvaluateBool(trimmedDis, rootState, activeScope);
        }

        var explicitError = template.ErrorText is not null
            ? ExpressionEvaluator.Interpolate(template.ErrorText, rootState, activeScope)
            : null;
        if (string.IsNullOrWhiteSpace(explicitError))
            explicitError = null;

        var node = new UiNode
        {
            NodeId = nodeId,
            Type = template.Type,
            Key = key,
            Text = textValue,
            Label = template.Label is not null ? ExpressionEvaluator.Interpolate(template.Label, rootState, activeScope) : null,
            Placeholder = template.Placeholder is not null ? ExpressionEvaluator.Interpolate(template.Placeholder, rootState, activeScope) : null,
            Bind = template.Bind,
            Src = template.Src is not null ? ExpressionEvaluator.Interpolate(template.Src, rootState, activeScope) : null,
            Fit = template.Fit,
            Columns = template.Columns ?? 2,
            Options = template.Options,
            OnClick = template.OnClick,
            OnSubmit = template.OnSubmit,
            OnClose = template.OnClose,
            IsDisabled = isDisabled,
            Validation = template.Validation,
            ExplicitErrorText = explicitError,
            IsChecked = isChecked,
            ToggleProgress = isChecked ? 1f : 0f,
            NumericValue = numericValue,
            Min = template.Min ?? 0f,
            Max = template.Max ?? 100f,
            Step = template.Step ?? 1f,
            Scope = activeScope,
            Style = evaluatedStyle,
            HoverStyle = evaluatedHover,
            PressedStyle = evaluatedPressed,
            FocusStyle = evaluatedFocus,
            SmStyle = evaluatedSm,
            MdStyle = evaluatedMd,
            LgStyle = evaluatedLg,
            Props = template.Props,
            SourceLine = template.SourceLine
        };

        for (int i = 0; i < template.Children.Count; i++)
        {
            var childNodes = BuildNodes(template.Children[i], rootState, activeScope, nodeId, i, theme, styleSheet);
            node.Children.AddRange(childNodes);
        }

        return node;
    }

    private static object? EvaluatePropValue(string raw, object? rootState, IReadOnlyDictionary<string, object?> scope)
    {
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("{{", StringComparison.Ordinal) &&
            trimmed.EndsWith("}}", StringComparison.Ordinal) &&
            trimmed.IndexOf("{{", 2, StringComparison.Ordinal) < 0)
        {
            var expr = trimmed[2..^2].Trim();
            return ExpressionEvaluator.Evaluate(expr, rootState, scope);
        }

        return ExpressionEvaluator.Interpolate(raw, rootState, scope);
    }

    private static UiStyle EvaluateDynamicStyle(
        UiStyle baseStyle,
        IReadOnlyDictionary<string, string>? dynamicStyle,
        object? rootState,
        IReadOnlyDictionary<string, object?> scope,
        UiTheme? theme)
    {
        if (dynamicStyle is null || dynamicStyle.Count == 0)
            return baseStyle;

        var result = baseStyle;
        foreach (var kv in dynamicStyle)
        {
            var evaluated = ExpressionEvaluator.Interpolate(kv.Value, rootState, scope);
            result = StylePropertyApplier.Apply(result, kv.Key, evaluated, theme);
        }
        return result;
    }

    private static UiNode DiffNode(
        UiNode prev,
        UiNode next,
        ref bool layoutDirty,
        ref bool paintDirty,
        ref int added,
        ref int updated,
        ref int removed)
    {
        if (!prev.Type.Equals(next.Type, StringComparison.OrdinalIgnoreCase))
        {
            layoutDirty = true;
            paintDirty = true;
            removed += CountNodes(prev);
            added += CountNodes(next);
            InitializeAnimatedDefaults(next);
            return next;
        }

        bool nodeChanged = false;

        if (!string.Equals(prev.Text, next.Text, StringComparison.Ordinal) ||
            !string.Equals(prev.Label, next.Label, StringComparison.Ordinal) ||
            !string.Equals(prev.Placeholder, next.Placeholder, StringComparison.Ordinal) ||
            !string.Equals(prev.Src, next.Src, StringComparison.Ordinal) ||
            !string.Equals(prev.Fit, next.Fit, StringComparison.Ordinal))
        {
            prev.Text = next.Text;
            prev.Label = next.Label;
            prev.Placeholder = next.Placeholder;
            prev.Src = next.Src;
            prev.Fit = next.Fit;
            if (prev.IsTextInput)
            {
                var len = (prev.Text ?? string.Empty).Length;
                prev.CaretIndex = Math.Clamp(prev.CaretIndex, 0, len);
                prev.SelectionAnchor = Math.Clamp(prev.SelectionAnchor, 0, len);
            }
            layoutDirty = true;
            paintDirty = true;
            nodeChanged = true;
        }

        if (prev.IsChecked != next.IsChecked ||
            prev.IsDisabled != next.IsDisabled ||
            !string.Equals(prev.ExplicitErrorText, next.ExplicitErrorText, StringComparison.Ordinal) ||
            MathF.Abs(prev.NumericValue - next.NumericValue) > 0.0001f ||
            MathF.Abs(prev.Min - next.Min) > 0.0001f ||
            MathF.Abs(prev.Max - next.Max) > 0.0001f ||
            MathF.Abs(prev.Step - next.Step) > 0.0001f)
        {
            prev.IsChecked = next.IsChecked;
            prev.IsDisabled = next.IsDisabled;
            prev.ExplicitErrorText = next.ExplicitErrorText;
            prev.NumericValue = next.NumericValue;
            prev.Min = next.Min;
            prev.Max = next.Max;
            prev.Step = next.Step;
            paintDirty = true;
            nodeChanged = true;
        }

        if (prev.Style != next.Style)
        {
            if (!prev.Style.LayoutEquals(next.Style))
                layoutDirty = true;
            paintDirty = true;
            prev.Style = next.Style;
            nodeChanged = true;
        }

        if (prev.HoverStyle != next.HoverStyle ||
            prev.PressedStyle != next.PressedStyle ||
            prev.FocusStyle != next.FocusStyle ||
            prev.SmStyle != next.SmStyle ||
            prev.MdStyle != next.MdStyle ||
            prev.LgStyle != next.LgStyle)
        {
            prev.HoverStyle = next.HoverStyle;
            prev.PressedStyle = next.PressedStyle;
            prev.FocusStyle = next.FocusStyle;
            prev.SmStyle = next.SmStyle;
            prev.MdStyle = next.MdStyle;
            prev.LgStyle = next.LgStyle;
            layoutDirty = true;
            paintDirty = true;
            nodeChanged = true;
        }

        if (prev.Columns != next.Columns)
        {
            prev.Columns = next.Columns;
            layoutDirty = true;
            paintDirty = true;
        }

        prev.Options = next.Options;
        prev.Validation = next.Validation;
        if (prev.IsTouched && prev.Validation is not null && (prev.IsTextInput || prev.IsSelect))
        {
            var reval = prev.Validation.Validate(prev.Text);
            if (!string.Equals(prev.ValidationError, reval, StringComparison.Ordinal))
            {
                prev.ValidationError = reval;
                paintDirty = true;
            }
        }
        else if (prev.Validation is null && prev.ValidationError is not null)
        {
            prev.ValidationError = null;
            paintDirty = true;
        }

        prev.Bind = next.Bind;
        prev.OnClick = next.OnClick;
        prev.OnSubmit = next.OnSubmit;
        prev.OnClose = next.OnClose;
        prev.CompiledOnClick = next.CompiledOnClick;
        prev.CompiledOnClickAsync = next.CompiledOnClickAsync;
        prev.CompiledOnSubmit = next.CompiledOnSubmit;
        prev.CompiledOnSubmitAsync = next.CompiledOnSubmitAsync;
        prev.CompiledOnClose = next.CompiledOnClose;
        prev.CompiledOnCloseAsync = next.CompiledOnCloseAsync;
        prev.CompiledBindSetter = next.CompiledBindSetter;
        prev.Scope = next.Scope;
        prev.Props = next.Props;
        prev.NodeId = next.NodeId;
        prev.Key = next.Key;
        prev.SourceLine = next.SourceLine;

        if (nodeChanged)
            updated++;

        var prevByKey = new Dictionary<string, UiNode>(StringComparer.Ordinal);
        foreach (var child in prev.Children)
        {
            var matchKey = child.Key is not null ? $"k:{child.Key}" : $"id:{child.NodeId}";
            prevByKey.TryAdd(matchKey, child);
        }

        var matchedPrev = new HashSet<UiNode>(ReferenceEqualityComparer.Instance);
        var reconciledChildren = new List<UiNode>(next.Children.Count);

        for (int i = 0; i < next.Children.Count; i++)
        {
            var nextChild = next.Children[i];
            var matchKey = nextChild.Key is not null ? $"k:{nextChild.Key}" : $"id:{nextChild.NodeId}";

            if (prevByKey.TryGetValue(matchKey, out var prevChild) && matchedPrev.Add(prevChild))
            {
                var diffed = DiffNode(prevChild, nextChild, ref layoutDirty, ref paintDirty, ref added, ref updated, ref removed);
                reconciledChildren.Add(diffed);
            }
            else
            {
                layoutDirty = true;
                paintDirty = true;
                added += CountNodes(nextChild);
                InitializeAnimatedDefaults(nextChild);
                reconciledChildren.Add(nextChild);
            }
        }

        foreach (var oldChild in prev.Children)
        {
            if (!matchedPrev.Contains(oldChild))
            {
                layoutDirty = true;
                paintDirty = true;
                removed += CountNodes(oldChild);
            }
        }

        if (prev.Children.Count != reconciledChildren.Count)
        {
            layoutDirty = true;
            paintDirty = true;
        }
        else
        {
            for (int i = 0; i < reconciledChildren.Count; i++)
            {
                if (!ReferenceEquals(prev.Children[i], reconciledChildren[i]))
                {
                    layoutDirty = true;
                    paintDirty = true;
                    break;
                }
            }
        }

        prev.Children.Clear();
        prev.Children.AddRange(reconciledChildren);
        return prev;
    }

    private static int CountNodes(UiNode node)
    {
        int total = 1;
        foreach (var c in node.Children)
            total += CountNodes(c);
        return total;
    }
}
