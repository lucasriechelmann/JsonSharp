using JsonSharp.Core.Builder;
using JsonSharp.Core.Markup;

namespace JsonSharp.Core;

/// <summary>
/// Static entry point for the JsonSharp C# Fluent UI Builder.
/// Import with <c>using static JsonSharp.Core.UI;</c> to construct complete layouts
/// purely in C# without any JSON files, or to compose hybrid C# + JSON views.
/// </summary>
public static class UI
{
    // ── Layout Containers ────────────────────────────────────────────

    public static ElementBuilder Column(params ElementBuilder?[] children) =>
        new ElementBuilder("Column").Add(children);

    public static ElementBuilder Column(IEnumerable<ElementBuilder?> children) =>
        new ElementBuilder("Column").Add(children);

    public static ElementBuilder Row(params ElementBuilder?[] children) =>
        new ElementBuilder("Row").Add(children);

    public static ElementBuilder Row(IEnumerable<ElementBuilder?> children) =>
        new ElementBuilder("Row").Add(children);

    public static ElementBuilder Grid(int columns, params ElementBuilder?[] children) =>
        new ElementBuilder("Grid").Columns(columns).Add(children);

    public static ElementBuilder Wrap(params ElementBuilder?[] children) =>
        new ElementBuilder("Wrap").Add(children);

    public static ElementBuilder Box(params ElementBuilder?[] children) =>
        new ElementBuilder("Box").Add(children);

    public static ElementBuilder ScrollView(params ElementBuilder?[] children) =>
        new ElementBuilder("ScrollView").Add(children);

    public static ElementBuilder VirtualList(float itemHeight = 40f, params ElementBuilder?[] children) =>
        new ElementBuilder("VirtualList").ItemHeight(itemHeight).Add(children);

    public static ElementBuilder Modal(params ElementBuilder?[] children) =>
        new ElementBuilder("Modal").Add(children);

    public static ElementBuilder Spacer(float flex = 1f) =>
        new ElementBuilder("Spacer").Flex(flex);

    /// <summary>Renders the active page from <see cref="UiSession.Router"/>.</summary>
    public static ElementBuilder RouterOutlet() =>
        new ElementBuilder("RouterOutlet");

    // ── Controls ─────────────────────────────────────────────────────

    public static ElementBuilder Text(string text) =>
        new ElementBuilder("Text").Text(text);

    public static ElementBuilder Markdown(string markdown) =>
        new ElementBuilder("Markdown").Text(markdown);

    // ── Charts & Data Visualization ──────────────────────────────────

    public static ElementBuilder LineChart(IEnumerable<ChartPoint> points, string? title = null)
    {
        var b = new ElementBuilder("LineChart").Text(ChartData.Serialize(points));
        if (title is not null) b.Label(title);
        return b;
    }

    public static ElementBuilder BarChart(IEnumerable<ChartPoint> points, string? title = null)
    {
        var b = new ElementBuilder("BarChart").Text(ChartData.Serialize(points));
        if (title is not null) b.Label(title);
        return b;
    }

    public static ElementBuilder PieChart(IEnumerable<ChartPoint> points, string? title = null)
    {
        var b = new ElementBuilder("PieChart").Text(ChartData.Serialize(points));
        if (title is not null) b.Label(title);
        return b;
    }

    public static ElementBuilder Gauge(float value, float max = 100f, string? label = null)
    {
        var b = new ElementBuilder("Gauge").Value(value).Max(max);
        if (label is not null) b.Label(label);
        return b;
    }

    public static ElementBuilder Button(string label) =>
        new ElementBuilder("Button").Label(label);

    public static ElementBuilder Button(string label, Action onClick) =>
        new ElementBuilder("Button").Label(label).OnClick(onClick);

    public static ElementBuilder Button(string label, Func<Task> onClickAsync) =>
        new ElementBuilder("Button").Label(label).OnClick(onClickAsync);

    public static ElementBuilder Button(params ElementBuilder?[] children) =>
        new ElementBuilder("Button").Add(children);

    public static ElementBuilder TextInput(string? placeholder = null) =>
        placeholder is null ? new ElementBuilder("TextInput") : new ElementBuilder("TextInput").Placeholder(placeholder);

    public static ElementBuilder TextInput(string? value, Action<string> onChanged, string? placeholder = null)
    {
        var b = new ElementBuilder("TextInput").BindText(value, onChanged);
        if (placeholder is not null) b.Placeholder(placeholder);
        return b;
    }

    public static ElementBuilder Toggle(string? label = null) =>
        label is null ? new ElementBuilder("Toggle") : new ElementBuilder("Toggle").Label(label);

    public static ElementBuilder Toggle(string label, bool isChecked, Action<bool> onChanged) =>
        new ElementBuilder("Toggle").Label(label).BindChecked(isChecked, onChanged);

    public static ElementBuilder Checkbox(string? label = null) =>
        label is null ? new ElementBuilder("Checkbox") : new ElementBuilder("Checkbox").Label(label);

    public static ElementBuilder Checkbox(string label, bool isChecked, Action<bool> onChanged) =>
        new ElementBuilder("Checkbox").Label(label).BindChecked(isChecked, onChanged);

    public static ElementBuilder RadioGroup(IEnumerable<SelectOption> options, string direction = "column") =>
        new ElementBuilder("RadioGroup").Options(options).Direction(direction);

    public static ElementBuilder RadioGroup(string? selectedValue, Action<string> onChanged, IEnumerable<SelectOption> options, string direction = "column") =>
        new ElementBuilder("RadioGroup").Options(options).Direction(direction).BindText(selectedValue, onChanged);

    public static ElementBuilder TextArea(string? placeholder = null, int rows = 4)
    {
        var b = new ElementBuilder("TextArea").Rows(rows);
        if (placeholder is not null) b.Placeholder(placeholder);
        return b;
    }

    public static ElementBuilder TextArea(string? value, Action<string> onChanged, string? placeholder = null, int rows = 4)
    {
        var b = new ElementBuilder("TextArea").Rows(rows).BindText(value, onChanged);
        if (placeholder is not null) b.Placeholder(placeholder);
        return b;
    }

    public static ElementBuilder PasswordInput(string? placeholder = null, bool revealToggle = true)
    {
        var b = new ElementBuilder("PasswordInput").RevealToggle(revealToggle);
        if (placeholder is not null) b.Placeholder(placeholder);
        return b;
    }

    public static ElementBuilder PasswordInput(string? value, Action<string> onChanged, string? placeholder = null, bool revealToggle = true)
    {
        var b = new ElementBuilder("PasswordInput").RevealToggle(revealToggle).BindText(value, onChanged);
        if (placeholder is not null) b.Placeholder(placeholder);
        return b;
    }

    public static ElementBuilder NumberInput(float min = float.NegativeInfinity, float max = float.PositiveInfinity, float step = 1f) =>
        new ElementBuilder("NumberInput").Min(min).Max(max).Step(step);

    public static ElementBuilder NumberInput(float value, Action<float> onChanged, float min = float.NegativeInfinity, float max = float.PositiveInfinity, float step = 1f) =>
        new ElementBuilder("NumberInput").Min(min).Max(max).Step(step).BindValue(value, onChanged);

    public static ElementBuilder NumberInput(int value, Action<int> onChanged, int min = int.MinValue, int max = int.MaxValue, int step = 1) =>
        new ElementBuilder("NumberInput").Min(min).Max(max).Step(step).BindValue(value, onChanged);

    public static ElementBuilder ProgressBar(float value = 0f, float max = 100f, bool showLabel = false) =>
        new ElementBuilder("ProgressBar").Value(value).Max(max).ShowLabel(showLabel);

    public static ElementBuilder Spinner(float size = 24f, float strokeWidth = 3f) =>
        new ElementBuilder("Spinner").ControlSize(size).StrokeWidth(strokeWidth);

    public static ElementBuilder Tabs(IEnumerable<SelectOption> tabs, string variant = "underline") =>
        new ElementBuilder("Tabs").Options(tabs).Variant(variant);

    public static ElementBuilder Tabs(string? activeTab, Action<string> onChanged, IEnumerable<SelectOption> tabs, string variant = "underline") =>
        new ElementBuilder("Tabs").Options(tabs).Variant(variant).BindText(activeTab, onChanged);

    public static ElementBuilder Divider(string? label = null, string orientation = "horizontal")
    {
        var b = new ElementBuilder("Divider").Orientation(orientation);
        if (label is not null) b.Label(label);
        return b;
    }

    public static ElementBuilder Slider(float min = 0f, float max = 100f, float step = 1f) =>
        new ElementBuilder("Slider").Min(min).Max(max).Step(step);

    public static ElementBuilder Slider(float value, Action<float> onChanged, float min = 0f, float max = 100f, float step = 1f) =>
        new ElementBuilder("Slider").Min(min).Max(max).Step(step).BindValue(value, onChanged);

    public static ElementBuilder Select(IEnumerable<SelectOption> options, string? placeholder = null)
    {
        var b = new ElementBuilder("Select").Options(options);
        if (placeholder is not null) b.Placeholder(placeholder);
        return b;
    }

    public static ElementBuilder Select(string? selectedValue, Action<string> onChanged, IEnumerable<SelectOption> options, string? placeholder = null)
    {
        var b = new ElementBuilder("Select").Options(options).BindText(selectedValue, onChanged);
        if (placeholder is not null) b.Placeholder(placeholder);
        return b;
    }

    // ── Data & Media ─────────────────────────────────────────────────

    public static ElementBuilder Image(string src, string fit = "contain") =>
        new ElementBuilder("Image").Src(src).Fit(fit);

    public static ElementBuilder Svg(string path, string viewBox = "0 0 24 24") =>
        new ElementBuilder("Svg").SvgPath(path).ViewBox(viewBox);

    public static ElementBuilder Table(IEnumerable<TableColumn> columns, IEnumerable<object?>? items = null)
    {
        var b = new ElementBuilder("Table").TableColumns(columns);
        if (items is not null) b.Items(items);
        return b;
    }

    /// <summary>Instantiates any custom JSON, C#, or custom Skia widget by type name.</summary>
    public static ElementBuilder Component(string typeName, params ElementBuilder?[] children) =>
        new ElementBuilder(typeName).Add(children);

    // ── Control Flow Helpers ─────────────────────────────────────────

    /// <summary>Conditionally includes a child element when <paramref name="condition"/> is true.</summary>
    public static ElementBuilder? When(bool condition, Func<ElementBuilder?> factory) =>
        condition ? factory() : null;

    /// <summary>Conditionally includes a child element when <paramref name="condition"/> is true.</summary>
    public static ElementBuilder? When(bool condition, ElementBuilder? element) =>
        condition ? element : null;

    /// <summary>Expands an enumerable into flattened sibling elements inside any container.</summary>
    public static ElementBuilder ForEach<T>(IEnumerable<T> items, Func<T, ElementBuilder?> itemBuilder) =>
        ElementBuilder.CreateFragment(items.Select(itemBuilder));

    /// <summary>Expands an enumerable with index into flattened sibling elements inside any container.</summary>
    public static ElementBuilder ForEach<T>(IEnumerable<T> items, Func<T, int, ElementBuilder?> itemBuilder) =>
        ElementBuilder.CreateFragment(items.Select(itemBuilder));

    /// <summary>Groups multiple sibling elements without introducing an extra layout container.</summary>
    public static ElementBuilder Fragment(params ElementBuilder?[] children) =>
        ElementBuilder.CreateFragment(children);

    public static ElementBuilder Fragment(IEnumerable<ElementBuilder?> children) =>
        ElementBuilder.CreateFragment(children);
}
