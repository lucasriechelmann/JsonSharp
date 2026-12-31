using System.Collections;

namespace JsonSharp.Core.State;

/// <summary>
/// Tiny zero-reflection helper called by Roslyn source-generated typed views.
/// </summary>
public static class TypedRuntime
{
    public static bool IsTruthy(object? value) => value switch
    {
        null => false,
        bool b => b,
        string s => s.Length > 0,
        int i => i != 0,
        long l => l != 0,
        float f => f != 0f,
        double d => d != 0d,
        ICollection c => c.Count > 0,
        _ => true
    };
}
