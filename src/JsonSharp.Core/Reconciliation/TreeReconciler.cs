using System.Collections;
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

    public ReconcileResult Reconcile(ElementTemplate template, object? rootState, UiNode? previousRoot)
    {
        var emptyScope = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var built = BuildNodes(template, rootState, emptyScope, "root", 0);
        var newRoot = built.Count > 0
            ? built[0]
            : new UiNode { NodeId = "root", Type = "Box" };

        if (previousRoot is null)
        {
            return new ReconcileResult(newRoot, LayoutDirty: true, PaintDirty: true, CountNodes(newRoot), 0, 0);
        }

        int added = 0, updated = 0, removed = 0;
        bool layoutDirty = false, paintDirty = false;

        var reconciled = DiffNode(previousRoot, newRoot, ref layoutDirty, ref paintDirty, ref added, ref updated, ref removed);
        return new ReconcileResult(reconciled, layoutDirty, paintDirty, added, updated, removed);
    }

    private List<UiNode> BuildNodes(
        ElementTemplate template,
        object? rootState,
        IReadOnlyDictionary<string, object?> scope,
        string pathPrefix,
        int siblingIndex)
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

                    var node = BuildSingleNode(singleTemplate, rootState, itemScope, $"{pathPrefix}[{siblingIndex}]#{itemKey}", itemKey);
                    if (node is not null)
                        result.Add(node);
                    idx++;
                }
            }
            return result;
        }

        var single = BuildSingleNode(template, rootState, scope, $"{pathPrefix}/{siblingIndex}", template.Key);
        if (single is not null)
            result.Add(single);

        return result;
    }

    private UiNode? BuildSingleNode(
        ElementTemplate template,
        object? rootState,
        IReadOnlyDictionary<string, object?> scope,
        string defaultNodeId,
        string? explicitKey)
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

        var evaluatedStyle = EvaluateDynamicStyle(template.Style, template.DynamicStyle, rootState, activeScope);

        string? textValue;
        if (template.Type.Equals("TextInput", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(template.Bind))
        {
            var bound = ExpressionEvaluator.Evaluate(template.Bind, rootState, activeScope);
            textValue = bound?.ToString() ?? string.Empty;
        }
        else
        {
            textValue = template.Text is not null
                ? ExpressionEvaluator.Interpolate(template.Text, rootState, activeScope)
                : null;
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
            OnClick = template.OnClick,
            OnSubmit = template.OnSubmit,
            Scope = activeScope,
            Style = evaluatedStyle,
            HoverStyle = template.HoverStyle,
            PressedStyle = template.PressedStyle,
            FocusStyle = template.FocusStyle,
            Props = template.Props,
            SourceLine = template.SourceLine
        };

        for (int i = 0; i < template.Children.Count; i++)
        {
            var childNodes = BuildNodes(template.Children[i], rootState, activeScope, nodeId, i);
            node.Children.AddRange(childNodes);
        }

        return node;
    }

    private static object? EvaluatePropValue(string raw, object? rootState, IReadOnlyDictionary<string, object?> scope)
    {
        var trimmed = raw.Trim();
        // Pure expression like "{{filter == 'active'}}" preserves bool/number/object types!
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
        IReadOnlyDictionary<string, object?> scope)
    {
        if (dynamicStyle is null || dynamicStyle.Count == 0)
            return baseStyle;

        var result = baseStyle;
        foreach (var kv in dynamicStyle)
        {
            var evaluated = ExpressionEvaluator.Interpolate(kv.Value, rootState, scope);
            result = StylePropertyApplier.Apply(result, kv.Key, evaluated);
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
            return next;
        }

        bool nodeChanged = false;

        if (!string.Equals(prev.Text, next.Text, StringComparison.Ordinal) ||
            !string.Equals(prev.Label, next.Label, StringComparison.Ordinal) ||
            !string.Equals(prev.Placeholder, next.Placeholder, StringComparison.Ordinal))
        {
            prev.Text = next.Text;
            prev.Label = next.Label;
            prev.Placeholder = next.Placeholder;
            if (prev.IsFocusable)
                prev.CaretIndex = Math.Clamp(prev.CaretIndex, 0, (prev.Text ?? string.Empty).Length);
            layoutDirty = true;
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
            prev.FocusStyle != next.FocusStyle)
        {
            prev.HoverStyle = next.HoverStyle;
            prev.PressedStyle = next.PressedStyle;
            prev.FocusStyle = next.FocusStyle;
            if (prev.IsHovered || prev.IsPressed || prev.IsFocused)
            {
                layoutDirty = true;
                paintDirty = true;
            }
            nodeChanged = true;
        }

        prev.Bind = next.Bind;
        prev.OnClick = next.OnClick;
        prev.OnSubmit = next.OnSubmit;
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
