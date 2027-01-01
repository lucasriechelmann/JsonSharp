using System.Globalization;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Markup;

public sealed record ChartPoint(string Label, float Value, UiColor? Color = null);

/// <summary>
/// Parses declarative chart series specs ("Mon:12,Tue:18,Wed:25", "10,20,30", or "Core:45:#89B4FA,Skia:30:#CBA6F7")
/// and formats strongly-typed points for LineChart, BarChart, PieChart, and Gauge widgets.
/// </summary>
public static class ChartData
{
    public static IReadOnlyList<ChartPoint> Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];

        var list = new List<ChartPoint>();
        int idx = 1;
        foreach (var entry in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = entry.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length == 1)
            {
                if (float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
                    list.Add(new ChartPoint(idx.ToString(CultureInfo.InvariantCulture), val));
            }
            else if (parts.Length >= 2 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            {
                UiColor? col = null;
                if (parts.Length >= 3 && UiColor.TryParse(parts[2], out var parsedCol))
                    col = parsedCol;
                list.Add(new ChartPoint(parts[0], val, col));
            }
            idx++;
        }
        return list;
    }

    public static string Serialize(IEnumerable<ChartPoint> points)
    {
        var parts = new List<string>();
        foreach (var p in points)
        {
            var valStr = p.Value.ToString("G9", CultureInfo.InvariantCulture);
            if (p.Color.HasValue)
            {
                var c = p.Color.Value;
                parts.Add($"{p.Label}:{valStr}:#{c.R:X2}{c.G:X2}{c.B:X2}");
            }
            else
            {
                parts.Add($"{p.Label}:{valStr}");
            }
        }
        return string.Join(",", parts);
    }
}
