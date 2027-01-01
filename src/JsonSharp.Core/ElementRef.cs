using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core;

internal sealed class ElementOverrides
{
    public string? Text { get; set; }
    public string? Label { get; set; }
    public string? Placeholder { get; set; }
    public string? Tooltip { get; set; }
    public string? ErrorText { get; set; }
    public bool? IsDisabled { get; set; }
    public bool? IsVisible { get; set; }
    public bool? IsChecked { get; set; }
    public float? NumericValue { get; set; }
    public UiStyle? StyleOverlay { get; set; }
    public Dictionary<string, string>? DynamicStyles { get; set; }
    public IReadOnlyList<ElementTemplate>? OverrideTemplates { get; set; }
    public Func<UiTheme?, StyleSheet?, ComponentRegistry?, object?, List<UiNode>>? OverrideNodeChildrenFactory { get; set; }

    public List<Action>? ClickHandlers { get; set; }
    public List<Func<Task>>? ClickAsyncHandlers { get; set; }
    public List<Action>? SubmitHandlers { get; set; }
    public List<Func<Task>>? SubmitAsyncHandlers { get; set; }
    public List<Action<string>>? TextChangedHandlers { get; set; }

    public bool HasAnyClickHandler =>
        (ClickHandlers is { Count: > 0 }) || (ClickAsyncHandlers is { Count: > 0 });
}

/// <summary>
/// Lightweight code-behind handle to a UI element identified by its <c>id</c>.
/// Supports imperative actions (<see cref="Focus"/>, <see cref="SelectAll"/>, <see cref="ScrollIntoView"/>),
/// runtime event hooks (<see cref="Click"/>, <see cref="Submit"/>, <see cref="TextChanged"/>),
/// and persistent property/style overrides that survive reconciliation passes.
/// </summary>
public sealed class ElementRef
{
    private readonly UiSession _session;

    public string Id { get; }

    internal ElementRef(UiSession session, string id)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _session = session;
        Id = id;
    }

    /// <summary>Current live <see cref="UiNode"/> in the rendered tree, or <c>null</c> if not currently mounted.</summary>
    public UiNode? Node => _session.FindById(Id);

    /// <summary>Whether an element with this ID currently exists in the rendered tree.</summary>
    public bool Exists => Node is not null;

    /// <summary>Computed layout bounds of this element (or an empty <see cref="Rect"/> if not mounted/laid out).</summary>
    public Rect Bounds => Node?.Bounds ?? default;

    /// <summary>Whether this element currently has keyboard focus.</summary>
    public bool IsFocused => Node?.IsFocused ?? false;

    public string? Text
    {
        get => _session.TryGetOverrides(Id)?.Text ?? Node?.Text;
        set => _session.MutateOverride(Id, o => o.Text = value);
    }

    public string? Label
    {
        get => _session.TryGetOverrides(Id)?.Label ?? Node?.Label;
        set => _session.MutateOverride(Id, o => o.Label = value);
    }

    public string? Placeholder
    {
        get => _session.TryGetOverrides(Id)?.Placeholder ?? Node?.Placeholder;
        set => _session.MutateOverride(Id, o => o.Placeholder = value);
    }

    public string? Tooltip
    {
        get => _session.TryGetOverrides(Id)?.Tooltip ?? Node?.Tooltip;
        set => _session.MutateOverride(Id, o => o.Tooltip = value);
    }

    public string? ErrorText
    {
        get => _session.TryGetOverrides(Id)?.ErrorText ?? Node?.EffectiveError;
        set => _session.MutateOverride(Id, o => o.ErrorText = value);
    }

    public bool IsDisabled
    {
        get => _session.TryGetOverrides(Id)?.IsDisabled ?? Node?.IsDisabled ?? false;
        set => _session.MutateOverride(Id, o => o.IsDisabled = value);
    }

    public bool IsVisible
    {
        get => _session.TryGetOverrides(Id)?.IsVisible ?? true;
        set => _session.MutateOverride(Id, o => o.IsVisible = value);
    }

    public bool IsChecked
    {
        get => _session.TryGetOverrides(Id)?.IsChecked ?? Node?.IsChecked ?? false;
        set => _session.MutateOverride(Id, o => o.IsChecked = value);
    }

    public float NumericValue
    {
        get => _session.TryGetOverrides(Id)?.NumericValue ?? Node?.NumericValue ?? 0f;
        set => _session.MutateOverride(Id, o => o.NumericValue = value);
    }

    /// <summary>Sets or reads the background color override (supports hex like <c>#22C55E</c> or theme tokens like <c>@danger</c>).</summary>
    public string? Background
    {
        get => GetDynamicStyle("background");
        set => SetOrClearDynamicStyle("background", value);
    }

    /// <summary>Sets or reads the foreground text color override (supports hex or <c>@token</c>).</summary>
    public string? Color
    {
        get => GetDynamicStyle("color");
        set => SetOrClearDynamicStyle("color", value);
    }

    /// <summary>Sets or reads the border color override (supports hex or <c>@token</c>).</summary>
    public string? BorderColor
    {
        get => GetDynamicStyle("borderColor");
        set => SetOrClearDynamicStyle("borderColor", value);
    }

    public float? FontSize
    {
        get => float.TryParse(GetDynamicStyle("fontSize"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : Node?.Style.FontSize;
        set => SetOrClearDynamicStyle("fontSize", value?.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public float? Opacity
    {
        get => float.TryParse(GetDynamicStyle("opacity"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : Node?.Style.Opacity;
        set => SetOrClearDynamicStyle("opacity", value?.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public string? Width
    {
        get => GetDynamicStyle("width");
        set => SetOrClearDynamicStyle("width", value);
    }

    public string? Height
    {
        get => GetDynamicStyle("height");
        set => SetOrClearDynamicStyle("height", value);
    }

    public string? Padding
    {
        get => GetDynamicStyle("padding");
        set => SetOrClearDynamicStyle("padding", value);
    }

    /// <summary>Sets any style property by name (supports <c>@theme</c> tokens, hex colors, percentages, and arrays like <c>[8, 16]</c>).</summary>
    public ElementRef SetStyle(string propertyName, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        _session.MutateOverride(Id, o =>
        {
            o.DynamicStyles ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            o.DynamicStyles[propertyName] = value;
        });
        return this;
    }

    /// <summary>Merges a strongly-typed <see cref="UiStyle"/> overlay on top of this element's resolved style.</summary>
    public ElementRef SetStyle(UiStyle overlay)
    {
        ArgumentNullException.ThrowIfNull(overlay);
        _session.MutateOverride(Id, o =>
            o.StyleOverlay = o.StyleOverlay is null ? overlay : o.StyleOverlay.Merge(overlay));
        return this;
    }

    /// <summary>Removes a previously set dynamic style property override.</summary>
    public ElementRef ClearStyle(string propertyName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
        _session.MutateOverride(Id, o => o.DynamicStyles?.Remove(propertyName));
        return this;
    }

    /// <summary>Replaces this container's children with template elements built in code-behind.</summary>
    public ElementRef SetChildren(IEnumerable<ElementTemplate> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        var list = children.ToList();
        _session.MutateOverride(Id, o =>
        {
            o.OverrideTemplates = list;
            o.OverrideNodeChildrenFactory = null;
        });
        return this;
    }

    /// <summary>Replaces this container's children using the C# Fluent UI Builder (ideal for hybrid JSON + C# layouts).</summary>
    public ElementRef SetChildren(params Builder.ElementBuilder?[] children)
    {
        var list = children.Where(static c => c is not null).Cast<Builder.ElementBuilder>().ToList();
        var targetId = Id;
        _session.MutateOverride(targetId, o =>
        {
            o.OverrideTemplates = null;
            o.OverrideNodeChildrenFactory = (theme, styles, reg, state) =>
            {
                var built = new List<UiNode>(list.Count);
                for (int i = 0; i < list.Count; i++)
                    built.Add(list[i].Build(theme, styles, reg, state, $"{targetId}/child", i));
                return built;
            };
        });
        return this;
    }

    /// <summary>Clears any code-behind children override so markup children resume rendering.</summary>
    public ElementRef ClearChildrenOverride()
    {
        _session.MutateOverride(Id, o =>
        {
            o.OverrideTemplates = null;
            o.OverrideNodeChildrenFactory = null;
        });
        return this;
    }

    /// <summary>Subscribes or unsubscribes a code-behind click handler on this element.</summary>
    public event Action Click
    {
        add => _session.MutateOverride(Id, o => { o.ClickHandlers ??= []; o.ClickHandlers.Add(value); });
        remove => _session.MutateOverride(Id, o => o.ClickHandlers?.Remove(value));
    }

    /// <summary>Subscribes or unsubscribes a code-behind submit handler (e.g. Enter on a <c>TextInput</c>).</summary>
    public event Action Submit
    {
        add => _session.MutateOverride(Id, o => { o.SubmitHandlers ??= []; o.SubmitHandlers.Add(value); });
        remove => _session.MutateOverride(Id, o => o.SubmitHandlers?.Remove(value));
    }

    /// <summary>Subscribes or unsubscribes a code-behind text change handler for inputs.</summary>
    public event Action<string> TextChanged
    {
        add => _session.MutateOverride(Id, o => { o.TextChangedHandlers ??= []; o.TextChangedHandlers.Add(value); });
        remove => _session.MutateOverride(Id, o => o.TextChangedHandlers?.Remove(value));
    }

    public ElementRef OnClick(Action handler)
    {
        Click += handler;
        return this;
    }

    public ElementRef OnClick(Func<Task> asyncHandler)
    {
        ArgumentNullException.ThrowIfNull(asyncHandler);
        _session.MutateOverride(Id, o => { o.ClickAsyncHandlers ??= []; o.ClickAsyncHandlers.Add(asyncHandler); });
        return this;
    }

    public ElementRef OnSubmit(Action handler)
    {
        Submit += handler;
        return this;
    }

    public ElementRef OnSubmit(Func<Task> asyncHandler)
    {
        ArgumentNullException.ThrowIfNull(asyncHandler);
        _session.MutateOverride(Id, o => { o.SubmitAsyncHandlers ??= []; o.SubmitAsyncHandlers.Add(asyncHandler); });
        return this;
    }

    public ElementRef OnTextChanged(Action<string> handler)
    {
        TextChanged += handler;
        return this;
    }

    /// <summary>Moves keyboard focus to this element.</summary>
    public bool Focus() => _session.FocusElement(Id);

    /// <summary>Clears keyboard focus if this element is currently focused.</summary>
    public bool Blur()
    {
        var node = Node;
        if (node is null || !node.IsFocused)
            return false;
        return _session.ClearFocus();
    }

    /// <summary>Focuses a <c>TextInput</c> and selects all of its text.</summary>
    public bool SelectAll() => _session.SelectAllText(Id);

    /// <summary>Clears a <c>TextInput</c>'s text (updating its bound state as well).</summary>
    public bool Clear()
    {
        var node = Node;
        if (node is null || !node.IsTextInput)
            return false;
        return _session.UpdateInputText(node, string.Empty);
    }

    /// <summary>Sets the vertical scroll offset on a scrollable element (<c>ScrollView</c>, <c>VirtualList</c>, <c>Table</c>).</summary>
    public bool ScrollTo(float y) => _session.ScrollElementTo(Id, y);

    /// <summary>Scrolls the nearest enclosing scrollable ancestor so this element is visible.</summary>
    public bool ScrollIntoView() => _session.ScrollElementIntoView(Id);

    /// <summary>Clears all code-behind property, style, child, and event overrides for this ID.</summary>
    public void ClearOverrides() => _session.ClearOverrides(Id);

    private string? GetDynamicStyle(string prop)
    {
        var ov = _session.TryGetOverrides(Id);
        return ov?.DynamicStyles is not null && ov.DynamicStyles.TryGetValue(prop, out var val) ? val : null;
    }

    private void SetOrClearDynamicStyle(string prop, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            ClearStyle(prop);
        else
            SetStyle(prop, value);
    }
}
