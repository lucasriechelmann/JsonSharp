using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace JsonSharp.Core.State;

/// <summary>
/// Optional zero-reflection interface allowing NativeAOT state models to expose <see cref="IReactiveSignal"/> members.
/// </summary>
public interface IReactiveSignalProvider
{
    IEnumerable<IReactiveSignal> GetReactiveSignals();
}

public interface IReactiveSignal
{
    event Action? Changed;
    object? BoxedValue { get; }
    bool TrySetBoxedValue(object? value);
}

public sealed class State<T> : IReactiveSignal
{
    private T _value;

    public State(T initialValue)
    {
        _value = initialValue;
    }

    public event Action? Changed;

    public T Value
    {
        get => _value;
        set
        {
            if (EqualityComparer<T>.Default.Equals(_value, value))
                return;
            _value = value;
            Changed?.Invoke();
        }
    }

    public object? BoxedValue => _value;

    public bool TrySetBoxedValue(object? value)
    {
        if (value is T typed)
        {
            Value = typed;
            return true;
        }
        if (value is null && default(T) is null)
        {
            Value = default!;
            return true;
        }
        try
        {
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            Value = (T)Convert.ChangeType(value, target, System.Globalization.CultureInfo.InvariantCulture)!;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Update(Func<T, T> updater) => Value = updater(_value);

    public static implicit operator T(State<T> state) => state.Value;

    public override string ToString() => _value?.ToString() ?? string.Empty;
}

/// <summary>
/// Observes State&lt;T&gt; fields/properties and INotifyPropertyChanged on a root state object
/// so any mutation automatically triggers UI invalidation.
/// </summary>
public sealed class ReactiveStateSubscription : IDisposable
{
    private readonly List<Action> _unsubscribers = [];

    public event Action? StateChanged;

    public ReactiveStateSubscription(object? rootState)
    {
        if (rootState is null)
            return;

        if (rootState is INotifyPropertyChanged inpc)
        {
            PropertyChangedEventHandler handler = (_, _) => StateChanged?.Invoke();
            inpc.PropertyChanged += handler;
            _unsubscribers.Add(() => inpc.PropertyChanged -= handler);
        }

        if (rootState is IReactiveSignalProvider provider)
        {
            var seen = new HashSet<IReactiveSignal>(ReferenceEqualityComparer.Instance);
            foreach (var signal in provider.GetReactiveSignals())
            {
                if (signal is not null && seen.Add(signal))
                    Attach(signal);
            }
            return;
        }

        SubscribeSignalsViaReflection(rootState);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Fallback reactive signal discovery for non-IReactiveSignalProvider state models; AOT apps may implement INotifyPropertyChanged or IReactiveSignalProvider.")]
    private void SubscribeSignalsViaReflection(object rootState)
    {
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var type = rootState.GetType();
        var seen = new HashSet<IReactiveSignal>(ReferenceEqualityComparer.Instance);

        foreach (var prop in type.GetProperties(flags))
        {
            if (prop.GetIndexParameters().Length > 0 || !prop.CanRead)
                continue;
            if (!typeof(IReactiveSignal).IsAssignableFrom(prop.PropertyType))
                continue;
            if (prop.GetValue(rootState) is IReactiveSignal signal && seen.Add(signal))
                Attach(signal);
        }

        foreach (var field in type.GetFields(flags))
        {
            if (!typeof(IReactiveSignal).IsAssignableFrom(field.FieldType))
                continue;
            if (field.GetValue(rootState) is IReactiveSignal signal && seen.Add(signal))
                Attach(signal);
        }
    }

    private void Attach(IReactiveSignal signal)
    {
        Action handler = () => StateChanged?.Invoke();
        signal.Changed += handler;
        _unsubscribers.Add(() => signal.Changed -= handler);
    }

    public void Dispose()
    {
        foreach (var unsub in _unsubscribers)
            unsub();
        _unsubscribers.Clear();
    }
}
