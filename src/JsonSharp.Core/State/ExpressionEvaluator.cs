using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace JsonSharp.Core.State;

public sealed record ForDirective(string ItemName, string? IndexName, string CollectionExpression);

public static class ExpressionEvaluator
{
    public static string Interpolate(string template, object? rootState, IReadOnlyDictionary<string, object?>? scope = null)
    {
        if (string.IsNullOrEmpty(template) || !template.Contains("{{", StringComparison.Ordinal))
            return template;

        var sb = new StringBuilder(template.Length);
        int pos = 0;

        while (pos < template.Length)
        {
            var open = template.IndexOf("{{", pos, StringComparison.Ordinal);
            if (open < 0)
            {
                sb.Append(template, pos, template.Length - pos);
                break;
            }

            sb.Append(template, pos, open - pos);
            var close = template.IndexOf("}}", open + 2, StringComparison.Ordinal);
            if (close < 0)
            {
                sb.Append(template, open, template.Length - open);
                break;
            }

            var expr = template.Substring(open + 2, close - open - 2).Trim();
            var value = Evaluate(expr, rootState, scope);
            sb.Append(FormatValue(value));
            pos = close + 2;
        }

        return sb.ToString();
    }

    public static bool EvaluateBool(string expression, object? rootState, IReadOnlyDictionary<string, object?>? scope = null)
    {
        var value = Evaluate(expression, rootState, scope);
        return IsTruthy(value);
    }

    public static object? Evaluate(string expression, object? rootState, IReadOnlyDictionary<string, object?>? scope = null)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return null;

        var tokens = Tokenize(expression);
        var parser = new Parser(tokens, rootState, scope);
        return UnwrapSignal(parser.ParseExpression());
    }

    public static ForDirective ParseForDirective(string directive)
    {
        var inIdx = directive.IndexOf(" in ", StringComparison.OrdinalIgnoreCase);
        if (inIdx < 0)
            throw new FormatException($"Invalid 'for' directive '{directive}'. Expected 'item in collection' or '(item, index) in collection'.");

        var lhs = directive[..inIdx].Trim();
        var rhs = directive[(inIdx + 4)..].Trim();

        if (lhs.StartsWith('(') && lhs.EndsWith(')'))
        {
            var parts = lhs[1..^1].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2)
                return new ForDirective(parts[0], parts[1], rhs);
            if (parts.Length == 1)
                return new ForDirective(parts[0], null, rhs);
            throw new FormatException($"Invalid loop variables '{lhs}' in 'for' directive.");
        }

        return new ForDirective(lhs, null, rhs);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Dynamic JSON binding fallback uses reflection; use Roslyn $model or C# Fluent Builder for zero-reflection NativeAOT.")]
    public static bool SetMemberValue(string path, object? value, object? rootState, IReadOnlyDictionary<string, object?>? scope = null)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var parts = path.Trim().Split('.', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return false;

        object? target = rootState;
        int startIndex = 0;

        if (parts.Length > 1 && scope is not null && scope.TryGetValue(parts[0], out var scopedRoot))
        {
            target = UnwrapSignal(scopedRoot);
            startIndex = 1;
        }

        for (int i = startIndex; i < parts.Length - 1; i++)
        {
            if (target is null) return false;
            target = ResolveMember(target, parts[i]);
        }

        if (target is null)
            return false;

        var member = parts[^1];
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase;
        var type = target.GetType();

        var prop = type.GetProperty(member, flags);
        if (prop is not null && prop.GetIndexParameters().Length == 0)
        {
            if (typeof(IReactiveSignal).IsAssignableFrom(prop.PropertyType))
            {
                if (prop.GetValue(target) is IReactiveSignal signal)
                    return signal.TrySetBoxedValue(value);
                return false;
            }
            if (prop.CanWrite && TryConvertArgument(value, prop.PropertyType, out var conv))
            {
                prop.SetValue(target, conv);
                return true;
            }
        }

        var field = type.GetField(member, flags);
        if (field is not null)
        {
            if (typeof(IReactiveSignal).IsAssignableFrom(field.FieldType))
            {
                if (field.GetValue(target) is IReactiveSignal signal)
                    return signal.TrySetBoxedValue(value);
                return false;
            }
            if (!field.IsInitOnly && TryConvertArgument(value, field.FieldType, out var conv))
            {
                field.SetValue(target, conv);
                return true;
            }
        }

        return false;
    }

    public static bool InvokeAction(string actionExpr, object? rootState, IReadOnlyDictionary<string, object?>? scope = null) =>
        InvokeActionWithResult(actionExpr, rootState, scope, out _);

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Dynamic JSON action dispatch fallback uses reflection; use Roslyn $model or C# Fluent Builder for zero-reflection NativeAOT.")]
    public static bool InvokeActionWithResult(string actionExpr, object? rootState, IReadOnlyDictionary<string, object?>? scope, out object? returnValue)
    {
        returnValue = null;
        if (rootState is null || string.IsNullOrWhiteSpace(actionExpr))
            return false;

        var trimmed = actionExpr.Trim();
        string methodName;
        var args = new List<object?>();

        var openParen = trimmed.IndexOf('(');
        if (openParen >= 0 && trimmed.EndsWith(')'))
        {
            methodName = trimmed[..openParen].Trim();
            var argsRaw = trimmed[(openParen + 1)..^1].Trim();
            if (!string.IsNullOrEmpty(argsRaw))
            {
                foreach (var argExpr in SplitArguments(argsRaw))
                    args.Add(Evaluate(argExpr, rootState, scope));
            }
        }
        else
        {
            methodName = trimmed;
        }

        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase;
        var methods = rootState.GetType()
            .GetMethods(flags)
            .Where(m => m.Name.Equals(methodName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var method in methods)
        {
            var parameters = method.GetParameters();
            if (parameters.Length != args.Count)
                continue;

            var converted = new object?[parameters.Length];
            var match = true;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (!TryConvertArgument(args[i], parameters[i].ParameterType, out converted[i]))
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                returnValue = method.Invoke(rootState, converted);
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<string> SplitArguments(string raw)
    {
        int depth = 0;
        bool inQuotes = false;
        char quoteChar = '\0';
        int start = 0;

        for (int i = 0; i < raw.Length; i++)
        {
            var c = raw[i];
            if (inQuotes)
            {
                if (c == quoteChar) inQuotes = false;
                continue;
            }

            if (c is '\'' or '"')
            {
                inQuotes = true;
                quoteChar = c;
            }
            else if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == ',' && depth == 0)
            {
                yield return raw[start..i].Trim();
                start = i + 1;
            }
        }

        if (start < raw.Length)
            yield return raw[start..].Trim();
    }

    private static bool TryConvertArgument(object? value, Type targetType, out object? converted)
    {
        if (value is null)
        {
            converted = null;
            return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) is not null;
        }

        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (underlying.IsInstanceOfType(value))
        {
            converted = value;
            return true;
        }

        try
        {
            if (underlying == typeof(string))
            {
                converted = FormatValue(value);
                return true;
            }

            if (underlying.IsEnum && value is string s)
            {
                converted = Enum.Parse(underlying, s, ignoreCase: true);
                return true;
            }

            converted = Convert.ChangeType(value, underlying, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            converted = null;
            return false;
        }
    }

    private static object? UnwrapSignal(object? val) =>
        val is IReactiveSignal sig ? sig.BoxedValue : val;

    private static string FormatValue(object? val) => val switch
    {
        null => string.Empty,
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => val.ToString() ?? string.Empty
    };

    private static bool IsTruthy(object? value) => value switch
    {
        null => false,
        bool b => b,
        string s => s.Length > 0,
        int i => i != 0,
        long l => l != 0,
        float f => f != 0f,
        double d => d != 0d,
        decimal m => m != 0m,
        ICollection c => c.Count > 0,
        _ => true
    };

    private static bool TryAsDouble(object? value, out double d)
    {
        switch (value)
        {
            case double v: d = v; return true;
            case float v: d = v; return true;
            case int v: d = v; return true;
            case long v: d = v; return true;
            case decimal v: d = (double)v; return true;
            case short v: d = v; return true;
            case byte v: d = v; return true;
            default: d = 0; return false;
        }
    }

    private static object? ResolveIdentifier(string name, object? rootState, IReadOnlyDictionary<string, object?>? scope)
    {
        if (scope is not null && scope.TryGetValue(name, out var scoped))
            return UnwrapSignal(scoped);

        if (rootState is not null)
            return ResolveMember(rootState, name);

        return null;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Dynamic JSON expression member lookup uses reflection; use Roslyn $model or C# Fluent Builder for zero-reflection NativeAOT.")]
    private static object? ResolveMember(object target, string member)
    {
        target = UnwrapSignal(target) ?? target;

        if (target is IDictionary<string, object?> dict && dict.TryGetValue(member, out var dv))
            return UnwrapSignal(dv);

        if (target is IReadOnlyDictionary<string, object?> roDict && roDict.TryGetValue(member, out var rdv))
            return UnwrapSignal(rdv);

        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase;
        var type = target.GetType();

        var prop = type.GetProperty(member, flags);
        if (prop is not null && prop.GetIndexParameters().Length == 0)
            return UnwrapSignal(prop.GetValue(target));

        var field = type.GetField(member, flags);
        if (field is not null)
            return UnwrapSignal(field.GetValue(target));

        // Convenience aliases: .length on collections/strings
        if (member.Equals("length", StringComparison.OrdinalIgnoreCase) ||
            member.Equals("count", StringComparison.OrdinalIgnoreCase))
        {
            if (target is string str) return str.Length;
            if (target is ICollection col) return col.Count;
            if (target is IEnumerable en) return en.Cast<object?>().Count();
        }

        return null;
    }

    private enum TokenKind
    {
        Number, String, Identifier, True, False, Null,
        Dot, LParen, RParen, Question, Colon,
        Plus, Minus, Star, Slash, Percent,
        Bang, EqEq, BangEq, Lt, LtEq, Gt, GtEq, AndAnd, OrOr,
        Eof
    }

    private readonly record struct Token(TokenKind Kind, string Text);

    private static List<Token> Tokenize(string input)
    {
        var tokens = new List<Token>();
        int i = 0;

        while (i < input.Length)
        {
            var c = input[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }

            if (char.IsDigit(c))
            {
                int start = i;
                while (i < input.Length && (char.IsDigit(input[i]) || input[i] == '.')) i++;
                tokens.Add(new(TokenKind.Number, input[start..i]));
                continue;
            }

            if (c is '\'' or '"')
            {
                char quote = c;
                i++;
                var sb = new StringBuilder();
                while (i < input.Length && input[i] != quote)
                {
                    if (input[i] == '\\' && i + 1 < input.Length)
                    {
                        i++;
                        sb.Append(input[i]);
                    }
                    else sb.Append(input[i]);
                    i++;
                }
                if (i < input.Length) i++;
                tokens.Add(new(TokenKind.String, sb.ToString()));
                continue;
            }

            if (char.IsLetter(c) || c == '_' || c == '$')
            {
                int start = i;
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] == '_' || input[i] == '$')) i++;
                var word = input[start..i];
                var kind = word switch
                {
                    "true" => TokenKind.True,
                    "false" => TokenKind.False,
                    "null" => TokenKind.Null,
                    _ => TokenKind.Identifier
                };
                tokens.Add(new(kind, word));
                continue;
            }

            var next = i + 1 < input.Length ? input[i + 1] : '\0';
            switch (c)
            {
                case '.': tokens.Add(new(TokenKind.Dot, ".")); i++; break;
                case '(': tokens.Add(new(TokenKind.LParen, "(")); i++; break;
                case ')': tokens.Add(new(TokenKind.RParen, ")")); i++; break;
                case '?': tokens.Add(new(TokenKind.Question, "?")); i++; break;
                case ':': tokens.Add(new(TokenKind.Colon, ":")); i++; break;
                case '+': tokens.Add(new(TokenKind.Plus, "+")); i++; break;
                case '-': tokens.Add(new(TokenKind.Minus, "-")); i++; break;
                case '*': tokens.Add(new(TokenKind.Star, "*")); i++; break;
                case '/': tokens.Add(new(TokenKind.Slash, "/")); i++; break;
                case '%': tokens.Add(new(TokenKind.Percent, "%")); i++; break;
                case '=' when next == '=': tokens.Add(new(TokenKind.EqEq, "==")); i += 2; break;
                case '!' when next == '=': tokens.Add(new(TokenKind.BangEq, "!=")); i += 2; break;
                case '!': tokens.Add(new(TokenKind.Bang, "!")); i++; break;
                case '<' when next == '=': tokens.Add(new(TokenKind.LtEq, "<=")); i += 2; break;
                case '<': tokens.Add(new(TokenKind.Lt, "<")); i++; break;
                case '>' when next == '=': tokens.Add(new(TokenKind.GtEq, ">=")); i += 2; break;
                case '>': tokens.Add(new(TokenKind.Gt, ">")); i++; break;
                case '&' when next == '&': tokens.Add(new(TokenKind.AndAnd, "&&")); i += 2; break;
                case '|' when next == '|': tokens.Add(new(TokenKind.OrOr, "||")); i += 2; break;
                default:
                    throw new FormatException($"Unexpected character '{c}' in expression '{input}'.");
            }
        }

        tokens.Add(new(TokenKind.Eof, string.Empty));
        return tokens;
    }

    private sealed class Parser
    {
        private readonly List<Token> _tokens;
        private readonly object? _rootState;
        private readonly IReadOnlyDictionary<string, object?>? _scope;
        private int _pos;

        public Parser(List<Token> tokens, object? rootState, IReadOnlyDictionary<string, object?>? scope)
        {
            _tokens = tokens;
            _rootState = rootState;
            _scope = scope;
        }

        private Token Current => _tokens[_pos];
        private Token Advance() => _tokens[_pos++];
        private bool Match(TokenKind kind)
        {
            if (Current.Kind != kind) return false;
            _pos++;
            return true;
        }

        public object? ParseExpression() => ParseTernary();

        private object? ParseTernary()
        {
            var cond = ParseOr();
            if (Match(TokenKind.Question))
            {
                var whenTrue = ParseExpression();
                Match(TokenKind.Colon);
                var whenFalse = ParseExpression();
                return IsTruthy(cond) ? whenTrue : whenFalse;
            }
            return cond;
        }

        private object? ParseOr()
        {
            var left = ParseAnd();
            while (Match(TokenKind.OrOr))
            {
                var right = ParseAnd();
                left = IsTruthy(left) || IsTruthy(right);
            }
            return left;
        }

        private object? ParseAnd()
        {
            var left = ParseEquality();
            while (Match(TokenKind.AndAnd))
            {
                var right = ParseEquality();
                left = IsTruthy(left) && IsTruthy(right);
            }
            return left;
        }

        private object? ParseEquality()
        {
            var left = ParseComparison();
            while (Current.Kind is TokenKind.EqEq or TokenKind.BangEq)
            {
                var op = Advance().Kind;
                var right = ParseComparison();
                var eq = AreEqual(left, right);
                left = op == TokenKind.EqEq ? eq : !eq;
            }
            return left;
        }

        private object? ParseComparison()
        {
            var left = ParseAdditive();
            while (Current.Kind is TokenKind.Lt or TokenKind.LtEq or TokenKind.Gt or TokenKind.GtEq)
            {
                var op = Advance().Kind;
                var right = ParseAdditive();
                if (TryAsDouble(left, out var a) && TryAsDouble(right, out var b))
                {
                    left = op switch
                    {
                        TokenKind.Lt => a < b,
                        TokenKind.LtEq => a <= b,
                        TokenKind.Gt => a > b,
                        TokenKind.GtEq => a >= b,
                        _ => false
                    };
                }
                else
                {
                    left = false;
                }
            }
            return left;
        }

        private object? ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (Current.Kind is TokenKind.Plus or TokenKind.Minus)
            {
                var op = Advance().Kind;
                var right = ParseMultiplicative();
                if (op == TokenKind.Plus && (left is string || right is string))
                {
                    left = FormatValue(left) + FormatValue(right);
                }
                else if (TryAsDouble(left, out var a) && TryAsDouble(right, out var b))
                {
                    var res = op == TokenKind.Plus ? a + b : a - b;
                    left = NormalizeNumber(res);
                }
            }
            return left;
        }

        private object? ParseMultiplicative()
        {
            var left = ParseUnary();
            while (Current.Kind is TokenKind.Star or TokenKind.Slash or TokenKind.Percent)
            {
                var op = Advance().Kind;
                var right = ParseUnary();
                if (TryAsDouble(left, out var a) && TryAsDouble(right, out var b))
                {
                    var res = op switch
                    {
                        TokenKind.Star => a * b,
                        TokenKind.Slash => b != 0 ? a / b : 0,
                        TokenKind.Percent => b != 0 ? a % b : 0,
                        _ => 0
                    };
                    left = NormalizeNumber(res);
                }
            }
            return left;
        }

        private object? ParseUnary()
        {
            if (Match(TokenKind.Bang))
                return !IsTruthy(ParseUnary());
            if (Match(TokenKind.Minus))
            {
                var val = ParseUnary();
                return TryAsDouble(val, out var d) ? NormalizeNumber(-d) : 0;
            }
            return ParsePostfix();
        }

        private object? ParsePostfix()
        {
            var value = ParsePrimary();
            while (Match(TokenKind.Dot))
            {
                var member = Advance().Text;
                value = value is not null ? ResolveMember(value, member) : null;
            }
            return value;
        }

        private object? ParsePrimary()
        {
            var tok = Advance();
            return tok.Kind switch
            {
                TokenKind.Number => double.Parse(tok.Text, CultureInfo.InvariantCulture) is var d ? NormalizeNumber(d) : 0,
                TokenKind.String => tok.Text,
                TokenKind.True => true,
                TokenKind.False => false,
                TokenKind.Null => null,
                TokenKind.Identifier => ResolveIdentifier(tok.Text, _rootState, _scope),
                TokenKind.LParen => ParseGrouped(),
                _ => null
            };
        }

        private object? ParseGrouped()
        {
            var expr = ParseExpression();
            Match(TokenKind.RParen);
            return expr;
        }

        private static bool AreEqual(object? left, object? right)
        {
            if (left is null && right is null) return true;
            if (left is null || right is null) return false;
            if (TryAsDouble(left, out var a) && TryAsDouble(right, out var b))
                return Math.Abs(a - b) < 1e-9;
            return Equals(left, right) || string.Equals(FormatValue(left), FormatValue(right), StringComparison.Ordinal);
        }

        private static object NormalizeNumber(double value) =>
            Math.Abs(value - Math.Truncate(value)) < 1e-9 && value is >= int.MinValue and <= int.MaxValue
                ? (int)Math.Truncate(value)
                : value;
    }
}
