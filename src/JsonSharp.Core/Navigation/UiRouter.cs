using JsonSharp.Core.Builder;
using JsonSharp.Core.Components;
using JsonSharp.Core.Layout;
using JsonSharp.Core.Markup;
using JsonSharp.Core.Reconciliation;
using JsonSharp.Core.Styling;

namespace JsonSharp.Core.Navigation;

public sealed record RouteEntry(
    string Path,
    IReadOnlyDictionary<string, object?> Params)
{
    public T? GetParam<T>(string key, T? defaultValue = default)
    {
        if (!Params.TryGetValue(key, out var raw) || raw is null)
            return defaultValue;
        if (raw is T typed)
            return typed;
        try
        {
            return (T)Convert.ChangeType(raw, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch
        {
            return defaultValue;
        }
    }
}

public sealed record RouteContext(
    string FromPath,
    string ToPath,
    IReadOnlyDictionary<string, object?> Params);

/// <summary>
/// Built-in client-side navigation router with history stack, query/parameter parsing,
/// route guards, and seamless support for both C# Fluent Builder routes and <c>.jui.json</c> page components.
/// </summary>
public sealed class UiRouter
{
    private readonly record struct RouteTarget(
        Func<RouteEntry, ElementBuilder>? Builder,
        string? ComponentName,
        ElementTemplate? Template);

    private readonly Dictionary<string, RouteTarget> _routes = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Func<RouteContext, bool>> _guards = [];
    private readonly List<RouteEntry> _history = [];
    private int _historyIndex = -1;
    private RouteTarget? _fallback;

    public event Action<RouteEntry>? Navigated;

    public string CurrentPath => _historyIndex >= 0 && _historyIndex < _history.Count
        ? _history[_historyIndex].Path
        : "/";

    public IReadOnlyDictionary<string, object?> CurrentParams => _historyIndex >= 0 && _historyIndex < _history.Count
        ? _history[_historyIndex].Params
        : EmptyParams;

    public RouteEntry Current => _historyIndex >= 0 && _historyIndex < _history.Count
        ? _history[_historyIndex]
        : new RouteEntry("/", EmptyParams);

    public IReadOnlyList<RouteEntry> History => _history;
    public bool CanGoBack => _historyIndex > 0;
    public bool CanGoForward => _historyIndex >= 0 && _historyIndex < _history.Count - 1;

    /// <summary>Maps a route path (e.g. <c>"/settings"</c>) to a C# Fluent Builder view.</summary>
    public UiRouter Map(string path, Func<RouteEntry, ElementBuilder> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _routes[NormalizePath(path)] = new RouteTarget(builder, null, null);
        return this;
    }

    /// <summary>Maps a route path to a parameterless C# Fluent Builder view.</summary>
    public UiRouter Map(string path, Func<ElementBuilder> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return Map(path, _ => builder());
    }

    /// <summary>Maps a route path to a registered <c>.jui.json</c> or code component name (e.g. <c>"TasksPage"</c>).</summary>
    public UiRouter MapComponent(string path, string componentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componentName);
        _routes[NormalizePath(path)] = new RouteTarget(null, componentName, null);
        return this;
    }

    /// <summary>Maps a route path directly to an <see cref="ElementTemplate"/>.</summary>
    public UiRouter MapTemplate(string path, ElementTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        _routes[NormalizePath(path)] = new RouteTarget(null, null, template);
        return this;
    }

    /// <summary>Registers a fallback view rendered when navigating to an unmapped route.</summary>
    public UiRouter SetFallback(Func<RouteEntry, ElementBuilder> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _fallback = new RouteTarget(builder, null, null);
        return this;
    }

    public UiRouter SetFallbackComponent(string componentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componentName);
        _fallback = new RouteTarget(null, componentName, null);
        return this;
    }

    /// <summary>Adds a navigation guard. Return <c>false</c> from the guard to cancel navigation.</summary>
    public UiRouter AddGuard(Func<RouteContext, bool> guard)
    {
        ArgumentNullException.ThrowIfNull(guard);
        _guards.Add(guard);
        return this;
    }

    public bool Navigate(string path, IReadOnlyDictionary<string, object?>? parameters = null)
    {
        var (cleanPath, mergedParams) = ParseRouteAndQuery(path, parameters);
        if (!CheckGuards(CurrentPath, cleanPath, mergedParams))
            return false;

        if (_historyIndex < _history.Count - 1)
            _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);

        var entry = new RouteEntry(cleanPath, mergedParams);
        _history.Add(entry);
        _historyIndex = _history.Count - 1;

        Navigated?.Invoke(entry);
        return true;
    }

    public bool Replace(string path, IReadOnlyDictionary<string, object?>? parameters = null)
    {
        var (cleanPath, mergedParams) = ParseRouteAndQuery(path, parameters);
        if (!CheckGuards(CurrentPath, cleanPath, mergedParams))
            return false;

        var entry = new RouteEntry(cleanPath, mergedParams);
        if (_historyIndex >= 0 && _historyIndex < _history.Count)
            _history[_historyIndex] = entry;
        else
        {
            _history.Add(entry);
            _historyIndex = _history.Count - 1;
        }

        Navigated?.Invoke(entry);
        return true;
    }

    public bool GoBack()
    {
        if (!CanGoBack)
            return false;

        var target = _history[_historyIndex - 1];
        if (!CheckGuards(CurrentPath, target.Path, target.Params))
            return false;

        _historyIndex--;
        Navigated?.Invoke(target);
        return true;
    }

    public bool GoForward()
    {
        if (!CanGoForward)
            return false;

        var target = _history[_historyIndex + 1];
        if (!CheckGuards(CurrentPath, target.Path, target.Params))
            return false;

        _historyIndex++;
        Navigated?.Invoke(target);
        return true;
    }

    internal UiNode? BuildCurrentRoute(
        UiTheme? theme,
        StyleSheet? styleSheet,
        ComponentRegistry? registry,
        object? state,
        TreeReconciler reconciler,
        string pathPrefix)
    {
        var entry = Current;
        if (!_routes.TryGetValue(entry.Path, out var target))
        {
            if (_fallback is null)
                return null;
            target = _fallback.Value;
        }

        if (target.Builder is not null)
        {
            return target.Builder(entry).Build(theme, styleSheet, registry, state, $"{pathPrefix}:route({entry.Path})", 0);
        }

        var template = target.Template ?? (target.ComponentName is not null
            ? new ElementTemplate { Type = target.ComponentName }
            : null);

        if (template is null)
            return null;

        var nodes = reconciler.BuildSubtree(template, state, theme, styleSheet, $"{pathPrefix}:route({entry.Path})", 0);
        return nodes.Count > 0 ? nodes[0] : null;
    }

    private bool CheckGuards(string fromPath, string toPath, IReadOnlyDictionary<string, object?> parameters)
    {
        if (_guards.Count == 0)
            return true;

        var ctx = new RouteContext(fromPath, toPath, parameters);
        foreach (var guard in _guards)
        {
            if (!guard(ctx))
                return false;
        }
        return true;
    }

    private static (string CleanPath, IReadOnlyDictionary<string, object?> Params) ParseRouteAndQuery(
        string rawPath,
        IReadOnlyDictionary<string, object?>? extraParams)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var pathPart = rawPath ?? "/";
        var qIdx = pathPart.IndexOf('?');
        if (qIdx >= 0)
        {
            var query = pathPart[(qIdx + 1)..];
            pathPart = pathPart[..qIdx];
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = pair.IndexOf('=');
                if (eq > 0)
                {
                    var k = Uri.UnescapeDataString(pair[..eq]);
                    var v = Uri.UnescapeDataString(pair[(eq + 1)..]);
                    dict[k] = v;
                }
                else
                {
                    dict[Uri.UnescapeDataString(pair)] = true;
                }
            }
        }

        if (extraParams is not null)
        {
            foreach (var kv in extraParams)
                dict[kv.Key] = kv.Value;
        }

        return (NormalizePath(pathPart), dict);
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "/";
        var p = path.Trim();
        if (!p.StartsWith('/'))
            p = "/" + p;
        if (p.Length > 1 && p.EndsWith('/'))
            p = p.TrimEnd('/');
        return p;
    }

    private static readonly IReadOnlyDictionary<string, object?> EmptyParams =
        new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
}
