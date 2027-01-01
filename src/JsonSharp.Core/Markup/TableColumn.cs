using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Markup;

/// <summary>
/// Optional zero-reflection accessor interface for NativeAOT-friendly <c>Table</c> row models.
/// </summary>
public interface ITableRowAccessor
{
    object? GetCellValue(string columnKey);
}

public sealed record TableColumn(
    string Key,
    string Header,
    float? Width = null,
    float Flex = 0f,
    bool Sortable = true,
    TextAlign Align = TextAlign.Left);

public readonly record struct VirtualListSlice(
    int TotalCount,
    int StartIndex,
    int EndIndex,
    float TopOffset,
    float TotalHeight);

/// <summary>
/// Thread-local scroll/viewport state snapshot for VirtualList nodes so both TreeReconciler
/// and zero-reflection compiled views slice only visible rows per frame.
/// </summary>
public static class VirtualWindowContext
{
    [ThreadStatic]
    private static Dictionary<string, (float ScrollY, float ViewportH)>? _current;

    public static IDisposable Push(UiNode? previousRoot)
    {
        var prev = _current;
        var map = new Dictionary<string, (float ScrollY, float ViewportH)>(StringComparer.Ordinal);
        if (previousRoot is not null)
            Collect(previousRoot, map);
        _current = map;
        return new Scope(prev);
    }

    public static (float ScrollY, float ViewportH) GetWindow(string nodeId)
    {
        if (_current is not null && _current.TryGetValue(nodeId, out var val))
            return val;
        return (0f, 600f);
    }

    public static VirtualListSlice ComputeSlice(
        int totalCount,
        float itemHeight,
        float gap,
        int overscan,
        float scrollY,
        float viewportHeight)
    {
        if (totalCount <= 0)
            return new VirtualListSlice(0, 0, -1, 0f, 0f);

        var rowH = MathF.Max(8f, itemHeight);
        var g = MathF.Max(0f, gap);
        var stride = rowH + g;
        var totalHeight = totalCount * rowH + Math.Max(0, totalCount - 1) * g;
        var viewH = viewportHeight > 1f ? viewportHeight : 600f;
        var clampedScroll = Math.Clamp(scrollY, 0f, MathF.Max(0f, totalHeight - viewH));

        var firstVisible = (int)MathF.Floor(clampedScroll / stride);
        var start = Math.Max(0, firstVisible - Math.Max(0, overscan));
        var visibleRows = (int)MathF.Ceiling(viewH / stride) + Math.Max(0, overscan) * 2 + 1;
        var end = Math.Min(totalCount - 1, start + visibleRows - 1);
        var topOffset = start * stride;

        return new VirtualListSlice(totalCount, start, end, topOffset, totalHeight);
    }

    public static IReadOnlyList<object?> MaterializeList(object? collection)
    {
        if (collection is null || collection is string)
            return [];

        if (collection is IReadOnlyList<object?> roList)
            return roList;

        if (collection is IList list)
        {
            return new ListAdapter(list);
        }

        if (collection is IEnumerable enumerable)
        {
            var items = new List<object?>();
            foreach (var item in enumerable)
                items.Add(item);
            return items;
        }

        return [];
    }

    private sealed class ListAdapter(IList inner) : IReadOnlyList<object?>
    {
        public object? this[int index] => inner[index];
        public int Count => inner.Count;
        public IEnumerator<object?> GetEnumerator()
        {
            for (int i = 0; i < inner.Count; i++)
                yield return inner[i];
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static void Collect(UiNode node, Dictionary<string, (float ScrollY, float ViewportH)> map)
    {
        if (node.IsVirtualList)
        {
            var pad = node.Style.Padding ?? Thickness.Zero;
            var viewH = node.Bounds.Height > 1f ? MathF.Max(1f, node.Bounds.Height - pad.Vertical) : 600f;
            map[node.NodeId] = (node.ScrollOffsetY, viewH);
        }
        foreach (var child in node.Children)
            Collect(child, map);
    }

    private sealed class Scope(Dictionary<string, (float ScrollY, float ViewportH)>? previous) : IDisposable
    {
        public void Dispose() => _current = previous;
    }
}

/// <summary>
/// Fast cached accessor for Table cell values (supports POCOs, records, and dictionaries).
/// </summary>
public static class TableValueAccessor
{
    private static readonly ConcurrentDictionary<(Type, string), PropertyInfo?> PropCache = new();

    public static object? GetCellValue(object? row, string key)
    {
        if (row is null || string.IsNullOrEmpty(key))
            return null;

        if (row is ITableRowAccessor accessor)
            return accessor.GetCellValue(key);

        if (row is IDictionary<string, object?> dict)
        {
            if (dict.TryGetValue(key, out var dv)) return dv;
            foreach (var kv in dict)
            {
                if (kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            return null;
        }

        if (row is IReadOnlyDictionary<string, object?> roDict)
        {
            if (roDict.TryGetValue(key, out var rdv)) return rdv;
            foreach (var kv in roDict)
            {
                if (kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            return null;
        }

        var prop = GetCachedProperty(row.GetType(), key);
        return prop?.GetValue(row);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Dynamic Table row lookup falls back to reflection when ITableRowAccessor/IDictionary is not implemented.")]
    [UnconditionalSuppressMessage("Trimming", "IL2080", Justification = "Dynamic Table row lookup falls back to reflection when ITableRowAccessor/IDictionary is not implemented.")]
    private static PropertyInfo? GetCachedProperty(Type type, string key) =>
        PropCache.GetOrAdd((type, key), static k =>
            k.Item1.GetProperty(k.Item2, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase));

    public static string GetCellText(object? row, string key)
    {
        var val = GetCellValue(row, key);
        return val switch
        {
            null => string.Empty,
            bool b => b ? "Yes" : "No",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => val.ToString() ?? string.Empty
        };
    }

    public static float[] ComputeColumnWidths(IReadOnlyList<TableColumn> columns, float totalWidth)
    {
        var widths = new float[columns.Count];
        if (columns.Count == 0)
            return widths;

        float fixedSum = 0f;
        float flexSum = 0f;
        for (int i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            if (col.Width.HasValue && col.Width.Value > 0f)
            {
                widths[i] = col.Width.Value;
                fixedSum += col.Width.Value;
            }
            else
            {
                flexSum += col.Flex > 0f ? col.Flex : 1f;
            }
        }

        var remaining = MathF.Max(0f, totalWidth - fixedSum);
        if (flexSum > 0f)
        {
            for (int i = 0; i < columns.Count; i++)
            {
                var col = columns[i];
                if (!col.Width.HasValue || col.Width.Value <= 0f)
                {
                    var f = col.Flex > 0f ? col.Flex : 1f;
                    widths[i] = MathF.Max(40f, remaining * (f / flexSum));
                }
            }
        }

        return widths;
    }
}
