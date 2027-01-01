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
        StyleSheet? styleSheet = null,
        Action<UiNode>? postBuild = null)
    {
        var emptyScope = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var built = BuildNodes(template, rootState, emptyScope, "root", 0, theme, styleSheet);
        var newRoot = built.Count > 0
            ? built[0]
            : new UiNode { NodeId = "root", Type = "Box" };

        postBuild?.Invoke(newRoot);
        return ReconcileBuiltTree(newRoot, previousRoot);
    }

    public List<UiNode> BuildSubtree(
        ElementTemplate template,
        object? rootState,
        UiTheme? theme = null,
        StyleSheet? styleSheet = null,
        string pathPrefix = "override",
        int siblingIndex = 0)
    {
        var emptyScope = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        return BuildNodes(template, rootState, emptyScope, pathPrefix, siblingIndex, theme, styleSheet);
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

        UiStyle? EvaluateLayered(
            UiStyle? classStatic, IReadOnlyDictionary<string, string>? classDynamic,
            UiStyle? inlineStatic, IReadOnlyDictionary<string, string>? inlineDynamic,
            bool alwaysReturnStyle = false)
        {
            var hasClass = classStatic is not null || classDynamic is not null;
            var hasInline = inlineStatic is not null || inlineDynamic is not null;
            if (!hasClass && !hasInline)
                return alwaysReturnStyle ? UiStyle.Empty : null;

            var acc = hasClass
                ? EvaluateDynamicStyle(classStatic ?? UiStyle.Empty, classDynamic, rootState, activeScope, theme)
                : UiStyle.Empty;

            if (inlineStatic is not null)
                acc = acc.Merge(inlineStatic);

            if (inlineDynamic is not null)
                acc = EvaluateDynamicStyle(acc, inlineDynamic, rootState, activeScope, theme);

            return acc;
        }

        var evaluatedStyle = EvaluateLayered(classLayers.Style, classLayers.DynamicStyle, template.Style, template.DynamicStyle, alwaysReturnStyle: true)!;
        var evaluatedHover = EvaluateLayered(classLayers.HoverStyle, classLayers.DynamicHoverStyle, template.HoverStyle, template.DynamicHoverStyle);
        var evaluatedPressed = EvaluateLayered(classLayers.PressedStyle, classLayers.DynamicPressedStyle, template.PressedStyle, template.DynamicPressedStyle);
        var evaluatedFocus = EvaluateLayered(classLayers.FocusStyle, classLayers.DynamicFocusStyle, template.FocusStyle, template.DynamicFocusStyle);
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

        if ((typeLower is "textinput" or "textarea" or "passwordinput" or "select" or "radiogroup" or "tabs") && !string.IsNullOrWhiteSpace(template.Bind))
        {
            var bound = ExpressionEvaluator.Evaluate(template.Bind, rootState, activeScope);
            textValue = bound?.ToString() ?? string.Empty;
        }
        else if (typeLower is "toggle" or "checkbox" && !string.IsNullOrWhiteSpace(template.Bind))
        {
            isChecked = ExpressionEvaluator.EvaluateBool(template.Bind, rootState, activeScope);
        }
        else if (typeLower is "slider" or "progressbar" or "numberinput")
        {
            object? bound = null;
            if (!string.IsNullOrWhiteSpace(template.Bind))
                bound = ExpressionEvaluator.Evaluate(template.Bind, rootState, activeScope);
            else if (!string.IsNullOrWhiteSpace(template.ValueExpr))
            {
                var rawVal = template.ValueExpr.Trim();
                bound = rawVal.StartsWith("{{", StringComparison.Ordinal) && rawVal.EndsWith("}}", StringComparison.Ordinal)
                    ? ExpressionEvaluator.Evaluate(rawVal[2..^2], rootState, activeScope)
                    : rawVal;
            }

            if (bound is IConvertible conv && float.TryParse(Convert.ToString(conv, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedNum))
                numericValue = parsedNum;

            if (typeLower == "numberinput")
                textValue = !string.IsNullOrWhiteSpace(template.Format)
                    ? numericValue.ToString(template.Format, CultureInfo.InvariantCulture)
                    : numericValue.ToString("G", CultureInfo.InvariantCulture);
        }
        else
        {
            textValue = template.Text is not null
                ? ExpressionEvaluator.Interpolate(template.Text, rootState, activeScope)
                : null;
        }

        bool isIndeterminate = false;
        if (!string.IsNullOrWhiteSpace(template.Indeterminate))
        {
            var trimmedInd = template.Indeterminate.Trim();
            if (trimmedInd.StartsWith("{{", StringComparison.Ordinal) && trimmedInd.EndsWith("}}", StringComparison.Ordinal))
                isIndeterminate = ExpressionEvaluator.EvaluateBool(trimmedInd[2..^2], rootState, activeScope);
            else
                isIndeterminate = ExpressionEvaluator.EvaluateBool(trimmedInd, rootState, activeScope);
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

        IReadOnlyList<object?> tableItems = [];
        if (typeLower == "table" && !string.IsNullOrWhiteSpace(template.Items))
        {
            var evaluatedItems = ExpressionEvaluator.Evaluate(template.Items, rootState, activeScope);
            tableItems = VirtualWindowContext.MaterializeList(evaluatedItems);
        }

        var sortBy = template.SortBy is not null ? ExpressionEvaluator.Interpolate(template.SortBy, rootState, activeScope) : null;
        var sortDir = template.SortDir is not null ? ExpressionEvaluator.Interpolate(template.SortDir, rootState, activeScope) : null;
        var selectedRowKey = template.SelectedRow is not null ? ExpressionEvaluator.Interpolate(template.SelectedRow, rootState, activeScope) : null;

        bool isDraggable = false;
        if (!string.IsNullOrWhiteSpace(template.Draggable))
        {
            var trimmedDrag = template.Draggable.Trim();
            if (trimmedDrag.StartsWith("{{", StringComparison.Ordinal) && trimmedDrag.EndsWith("}}", StringComparison.Ordinal))
                isDraggable = ExpressionEvaluator.EvaluateBool(trimmedDrag[2..^2], rootState, activeScope);
            else
                isDraggable = ExpressionEvaluator.EvaluateBool(trimmedDrag, rootState, activeScope);
        }

        IReadOnlyList<ContextMenuItem> evaluatedMenu = template.ContextMenu;
        if (template.ContextMenu.Count > 0)
        {
            var list = new List<ContextMenuItem>(template.ContextMenu.Count);
            foreach (var mi in template.ContextMenu)
            {
                list.Add(mi with { Label = ExpressionEvaluator.Interpolate(mi.Label, rootState, activeScope) });
            }
            evaluatedMenu = list;
        }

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
            SvgPath = template.SvgPath is not null ? ExpressionEvaluator.Interpolate(template.SvgPath, rootState, activeScope) : null,
            ViewBox = template.ViewBox,
            StrokeWidth = template.StrokeWidth,
            FillSvg = template.FillSvg,
            Columns = template.Columns ?? 2,
            TableColumns = template.TableColumns,
            TableItems = tableItems,
            ItemHeight = template.ItemHeight ?? (typeLower == "table" ? 38f : 40f),
            HeaderHeight = template.HeaderHeight ?? 40f,
            Overscan = template.Overscan ?? 3,
            RowKey = template.RowKey,
            SortBy = string.IsNullOrWhiteSpace(sortBy) ? null : sortBy,
            SortDir = string.IsNullOrWhiteSpace(sortDir) ? null : sortDir,
            SelectedRowKey = string.IsNullOrWhiteSpace(selectedRowKey) ? null : selectedRowKey,
            Options = template.Options,
            OnClick = template.OnClick,
            OnSubmit = template.OnSubmit,
            OnClose = template.OnClose,
            OnSort = template.OnSort,
            OnRowClick = template.OnRowClick,
            OnDrop = template.OnDrop,
            IsDraggable = isDraggable,
            DragData = template.DragData is not null ? ExpressionEvaluator.Interpolate(template.DragData, rootState, activeScope) : null,
            Tooltip = template.Tooltip is not null ? ExpressionEvaluator.Interpolate(template.Tooltip, rootState, activeScope) : null,
            ContextMenu = evaluatedMenu,
            Shortcuts = template.Shortcuts,
            Role = template.Role,
            AriaLabel = template.AriaLabel is not null ? ExpressionEvaluator.Interpolate(template.AriaLabel, rootState, activeScope) : null,
            IsDisabled = isDisabled,
            Validation = template.Validation,
            ExplicitErrorText = explicitError,
            IsChecked = isChecked,
            ToggleProgress = isChecked ? 1f : 0f,
            NumericValue = numericValue,
            Min = template.Min ?? (typeLower == "numberinput" ? float.NegativeInfinity : 0f),
            Max = template.Max ?? (typeLower == "numberinput" ? float.PositiveInfinity : 100f),
            Step = template.Step ?? 1f,
            IsIndeterminate = isIndeterminate,
            Direction = template.Direction,
            Orientation = template.Orientation ?? template.Direction,
            Rows = template.Rows ?? 4,
            MaxLength = template.MaxLength,
            WrapText = template.Wrap ?? true,
            RevealToggle = template.RevealToggle ?? true,
            Format = template.Format,
            ShowLabel = template.ShowLabel ?? false,
            ControlSize = template.Size ?? 24f,
            Variant = template.Variant,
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

        if (typeLower == "virtuallist")
        {
            BuildVirtualizedChildren(node, template, rootState, activeScope, theme, styleSheet);
        }
        else
        {
            for (int i = 0; i < template.Children.Count; i++)
            {
                var childNodes = BuildNodes(template.Children[i], rootState, activeScope, nodeId, i, theme, styleSheet);
                node.Children.AddRange(childNodes);
            }
        }

        return node;
    }

    private void BuildVirtualizedChildren(
        UiNode listNode,
        ElementTemplate listTemplate,
        object? rootState,
        IReadOnlyDictionary<string, object?> scope,
        UiTheme? theme,
        StyleSheet? styleSheet)
    {
        var (scrollY, viewportH) = VirtualWindowContext.GetWindow(listNode.NodeId);
        var gap = listNode.Style.Gap ?? 0f;

        for (int i = 0; i < listTemplate.Children.Count; i++)
        {
            var childTemplate = listTemplate.Children[i];
            if (!string.IsNullOrWhiteSpace(childTemplate.For))
            {
                var loop = ExpressionEvaluator.ParseForDirective(childTemplate.For);
                var collectionVal = ExpressionEvaluator.Evaluate(loop.CollectionExpression, rootState, scope);
                var items = VirtualWindowContext.MaterializeList(collectionVal);
                var slice = VirtualWindowContext.ComputeSlice(items.Count, listNode.ItemHeight, gap, listNode.Overscan, scrollY, viewportH);

                listNode.VirtualTotalCount = slice.TotalCount;
                listNode.VirtualStartIndex = slice.StartIndex;
                listNode.VirtualTopOffset = slice.TopOffset;
                listNode.ScrollContentHeight = slice.TotalHeight;

                var singleTemplate = childTemplate with { For = null };
                for (int idx = slice.StartIndex; idx <= slice.EndIndex; idx++)
                {
                    var itemScope = new Dictionary<string, object?>(scope, StringComparer.OrdinalIgnoreCase)
                    {
                        [loop.ItemName] = items[idx]
                    };
                    if (!string.IsNullOrEmpty(loop.IndexName))
                        itemScope[loop.IndexName] = idx;

                    var itemKey = !string.IsNullOrEmpty(childTemplate.Key)
                        ? ExpressionEvaluator.Interpolate(childTemplate.Key, rootState, itemScope)
                        : idx.ToString(CultureInfo.InvariantCulture);

                    var rowNode = BuildSingleNode(singleTemplate, rootState, itemScope, $"{listNode.NodeId}[{i}]#{itemKey}", itemKey, theme, styleSheet);
                    if (rowNode is not null)
                        listNode.Children.Add(rowNode);
                }
            }
            else
            {
                var childNodes = BuildNodes(childTemplate, rootState, scope, listNode.NodeId, i, theme, styleSheet);
                listNode.Children.AddRange(childNodes);
            }
        }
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
            !string.Equals(prev.Fit, next.Fit, StringComparison.Ordinal) ||
            !string.Equals(prev.SvgPath, next.SvgPath, StringComparison.Ordinal) ||
            !string.Equals(prev.ViewBox, next.ViewBox, StringComparison.Ordinal) ||
            prev.StrokeWidth != next.StrokeWidth ||
            prev.FillSvg != next.FillSvg)
        {
            prev.Text = next.Text;
            prev.Label = next.Label;
            prev.Placeholder = next.Placeholder;
            prev.Src = next.Src;
            prev.Fit = next.Fit;
            prev.SvgPath = next.SvgPath;
            prev.ViewBox = next.ViewBox;
            prev.StrokeWidth = next.StrokeWidth;
            prev.FillSvg = next.FillSvg;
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
            prev.IsIndeterminate != next.IsIndeterminate ||
            prev.IsDisabled != next.IsDisabled ||
            !string.Equals(prev.ExplicitErrorText, next.ExplicitErrorText, StringComparison.Ordinal) ||
            MathF.Abs(prev.NumericValue - next.NumericValue) > 0.0001f ||
            prev.Min != next.Min ||
            prev.Max != next.Max ||
            MathF.Abs(prev.Step - next.Step) > 0.0001f ||
            prev.Rows != next.Rows ||
            prev.ShowLabel != next.ShowLabel ||
            MathF.Abs(prev.ControlSize - next.ControlSize) > 0.01f ||
            !string.Equals(prev.Variant, next.Variant, StringComparison.Ordinal) ||
            !string.Equals(prev.Direction, next.Direction, StringComparison.Ordinal) ||
            !string.Equals(prev.Orientation, next.Orientation, StringComparison.Ordinal))
        {
            prev.IsChecked = next.IsChecked;
            prev.IsIndeterminate = next.IsIndeterminate;
            prev.IsDisabled = next.IsDisabled;
            prev.ExplicitErrorText = next.ExplicitErrorText;
            prev.NumericValue = next.NumericValue;
            prev.Min = next.Min;
            prev.Max = next.Max;
            prev.Step = next.Step;
            prev.Rows = next.Rows;
            prev.MaxLength = next.MaxLength;
            prev.WrapText = next.WrapText;
            prev.RevealToggle = next.RevealToggle;
            prev.Format = next.Format;
            prev.ShowLabel = next.ShowLabel;
            prev.ControlSize = next.ControlSize;
            prev.Variant = next.Variant;
            prev.Direction = next.Direction;
            prev.Orientation = next.Orientation;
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

        if (prev.Columns != next.Columns ||
            prev.VirtualTotalCount != next.VirtualTotalCount ||
            prev.VirtualStartIndex != next.VirtualStartIndex ||
            MathF.Abs(prev.VirtualTopOffset - next.VirtualTopOffset) > 0.01f ||
            MathF.Abs(prev.ItemHeight - next.ItemHeight) > 0.01f ||
            MathF.Abs(prev.HeaderHeight - next.HeaderHeight) > 0.01f)
        {
            prev.Columns = next.Columns;
            prev.VirtualTotalCount = next.VirtualTotalCount;
            prev.VirtualStartIndex = next.VirtualStartIndex;
            prev.VirtualTopOffset = next.VirtualTopOffset;
            prev.ItemHeight = next.ItemHeight;
            prev.HeaderHeight = next.HeaderHeight;
            layoutDirty = true;
            paintDirty = true;
        }

        if (prev.IsTable)
        {
            if (prev.TableItems.Count != next.TableItems.Count ||
                !ReferenceEquals(prev.TableItems, next.TableItems) ||
                !string.Equals(prev.SortBy, next.SortBy, StringComparison.Ordinal) ||
                !string.Equals(prev.SortDir, next.SortDir, StringComparison.Ordinal) ||
                !string.Equals(prev.SelectedRowKey, next.SelectedRowKey, StringComparison.Ordinal))
            {
                prev.TableItems = next.TableItems;
                prev.SortBy = next.SortBy;
                prev.SortDir = next.SortDir;
                prev.SelectedRowKey = next.SelectedRowKey;
                layoutDirty = true;
                paintDirty = true;
                nodeChanged = true;
            }
            prev.TableColumns = next.TableColumns;
            prev.RowKey = next.RowKey;
            prev.OnSort = next.OnSort;
            prev.OnRowClick = next.OnRowClick;
            prev.CompiledOnSort = next.CompiledOnSort;
            prev.CompiledOnRowClick = next.CompiledOnRowClick;
        }

        prev.Overscan = next.Overscan;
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
        prev.OnDrop = next.OnDrop;
        prev.IsDraggable = next.IsDraggable;
        prev.DragData = next.DragData;
        prev.Tooltip = next.Tooltip;
        prev.ContextMenu = next.ContextMenu;
        prev.Shortcuts = next.Shortcuts;
        prev.Role = next.Role;
        prev.AriaLabel = next.AriaLabel;
        prev.CompiledOnClick = next.CompiledOnClick;
        prev.CompiledOnClickAsync = next.CompiledOnClickAsync;
        prev.CompiledOnSubmit = next.CompiledOnSubmit;
        prev.CompiledOnSubmitAsync = next.CompiledOnSubmitAsync;
        prev.CompiledOnClose = next.CompiledOnClose;
        prev.CompiledOnCloseAsync = next.CompiledOnCloseAsync;
        prev.CompiledOnDrop = next.CompiledOnDrop;
        prev.CompiledShortcuts = next.CompiledShortcuts;
        prev.CompiledBindSetter = next.CompiledBindSetter;
        prev.HasExternalClickHandler = next.HasExternalClickHandler;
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
