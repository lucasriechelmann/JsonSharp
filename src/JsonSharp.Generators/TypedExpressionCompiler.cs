using System.Text;
using Microsoft.CodeAnalysis;

namespace JsonSharp.Generators;

internal sealed record ScopedVar(string CsExpr, ITypeSymbol? Type, bool IsPropLiteral = false);

internal sealed class TypedExpressionCompiler
{
    private readonly INamedTypeSymbol _modelSymbol;
    private readonly SourceProductionContext _spc;
    private readonly string _fileName;
    private readonly DiagnosticDescriptor _unknownMemberDiag;

    public TypedExpressionCompiler(
        INamedTypeSymbol modelSymbol,
        SourceProductionContext spc,
        string fileName,
        DiagnosticDescriptor unknownMemberDiag)
    {
        _modelSymbol = modelSymbol;
        _spc = spc;
        _fileName = fileName;
        _unknownMemberDiag = unknownMemberDiag;
    }

    public string CompileInterpolation(string template, Dictionary<string, ScopedVar> scope, int line)
    {
        if (!template.Contains("{{"))
            return JsonMarkupSourceGenerator.Quote(template);

        var parts = new List<string>();
        int pos = 0;

        while (pos < template.Length)
        {
            var open = template.IndexOf("{{", pos, StringComparison.Ordinal);
            if (open < 0)
            {
                parts.Add(JsonMarkupSourceGenerator.Quote(template.Substring(pos)));
                break;
            }

            if (open > pos)
                parts.Add(JsonMarkupSourceGenerator.Quote(template.Substring(pos, open - pos)));

            var close = template.IndexOf("}}", open + 2, StringComparison.Ordinal);
            if (close < 0)
            {
                parts.Add(JsonMarkupSourceGenerator.Quote(template.Substring(open)));
                break;
            }

            var expr = template.Substring(open + 2, close - open - 2).Trim();
            var (cs, _) = CompileExpression(expr, scope, line);
            parts.Add($"System.Convert.ToString({cs}, System.Globalization.CultureInfo.InvariantCulture)");
            pos = close + 2;
        }

        return parts.Count == 1 ? $"({parts[0]} ?? string.Empty)" : $"string.Concat({string.Join(", ", parts)})";
    }

    public (string CsExpr, ITypeSymbol? Type) CompileExpression(string expression, Dictionary<string, ScopedVar> scope, int line)
    {
        var tokens = Tokenize(expression);
        var p = new ExprParser(tokens, _modelSymbol, scope, _spc, _fileName, line, _unknownMemberDiag);
        return p.ParseExpression();
    }

    public string CompileBoolExpression(string expression, Dictionary<string, ScopedVar> scope, int line)
    {
        var (cs, type) = CompileExpression(expression, scope, line);
        if (type?.SpecialType == SpecialType.System_Boolean)
            return cs;
        return $"JsonSharp.Core.State.TypedRuntime.IsTruthy({cs})";
    }

    public (string? ActionLambda, bool IsAsync, bool Valid) CompileAction(string actionExpr, Dictionary<string, ScopedVar> scope, int line)
    {
        var trimmed = actionExpr.Trim();
        string methodName;
        var argExprs = new List<string>();

        var openParen = trimmed.IndexOf('(');
        if (openParen >= 0 && trimmed.EndsWith(")", StringComparison.Ordinal))
        {
            methodName = trimmed.Substring(0, openParen).Trim();
            var rawArgs = trimmed.Substring(openParen + 1, trimmed.Length - openParen - 2).Trim();
            if (!string.IsNullOrEmpty(rawArgs))
            {
                foreach (var a in SplitArgs(rawArgs))
                    argExprs.Add(CompileExpression(a, scope, line).CsExpr);
            }
        }
        else
        {
            methodName = trimmed;
        }

        var method = FindMethod(_modelSymbol, methodName, argExprs.Count);
        if (method is null)
        {
            _spc.ReportDiagnostic(Diagnostic.Create(_unknownMemberDiag, Location.None, $"{methodName}({argExprs.Count} args)", _modelSymbol.Name, _fileName, line));
            return (null, false, false);
        }

        var call = $"model.{method.Name}({string.Join(", ", argExprs)})";
        if (IsTaskType(method.ReturnType, out var isValueTask))
        {
            var asyncCall = isValueTask ? $"{call}.AsTask()" : call;
            return ($"() => {asyncCall}", true, true);
        }

        return ($"() => {call}", false, true);
    }

    public (string? Lambda, bool Valid) CompileUnaryCallback(string actionExpr, string paramName, bool castParamToMethodType, int line)
    {
        var methodName = actionExpr.Trim();
        var openParen = methodName.IndexOf('(');
        if (openParen >= 0)
            methodName = methodName.Substring(0, openParen).Trim();

        var method = FindMethod(_modelSymbol, methodName, 1);
        if (method is null)
        {
            _spc.ReportDiagnostic(Diagnostic.Create(_unknownMemberDiag, Location.None, $"{methodName}(1 arg)", _modelSymbol.Name, _fileName, line));
            return (null, false);
        }

        string argCs = paramName;
        if (castParamToMethodType)
        {
            var pt = method.Parameters[0].Type;
            var ptName = pt.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            argCs = pt.SpecialType == SpecialType.System_Object ? paramName : $"({ptName}){paramName}!";
        }

        return ($"{paramName} => model.{method.Name}({argCs})", true);
    }

    public (string? Lambda, bool Valid) CompileDropAction(string actionExpr, Dictionary<string, ScopedVar> scope, string targetDataCs, int line)
    {
        var trimmed = actionExpr.Trim();
        var dropScope = new Dictionary<string, ScopedVar>(scope, StringComparer.OrdinalIgnoreCase)
        {
            ["$dragData"] = new ScopedVar("__drag", null),
            ["dragData"] = new ScopedVar("__drag", null),
            ["$targetData"] = new ScopedVar(targetDataCs, null)
        };

        string methodName;
        var argExprs = new List<(string Cs, ITypeSymbol? Type)>();

        var openParen = trimmed.IndexOf('(');
        if (openParen >= 0 && trimmed.EndsWith(")", StringComparison.Ordinal))
        {
            methodName = trimmed.Substring(0, openParen).Trim();
            var rawArgs = trimmed.Substring(openParen + 1, trimmed.Length - openParen - 2).Trim();
            if (!string.IsNullOrEmpty(rawArgs))
            {
                foreach (var a in SplitArgs(rawArgs))
                    argExprs.Add(CompileExpression(a, dropScope, line));
            }
        }
        else
        {
            methodName = trimmed;
            argExprs.Add(("__drag", null));
            argExprs.Add((targetDataCs, null));
        }

        var method = FindMethod(_modelSymbol, methodName, argExprs.Count);
        if (method is null)
        {
            _spc.ReportDiagnostic(Diagnostic.Create(_unknownMemberDiag, Location.None, $"{methodName}({argExprs.Count} args)", _modelSymbol.Name, _fileName, line));
            return (null, false);
        }

        var finalArgs = new List<string>(argExprs.Count);
        for (int i = 0; i < argExprs.Count; i++)
        {
            var (cs, t) = argExprs[i];
            var pt = method.Parameters[i].Type;
            if (pt.SpecialType == SpecialType.System_Int32 && t?.SpecialType != SpecialType.System_Int32)
                finalArgs.Add($"System.Convert.ToInt32({cs}, System.Globalization.CultureInfo.InvariantCulture)");
            else if (pt.SpecialType == SpecialType.System_String && t?.SpecialType != SpecialType.System_String)
                finalArgs.Add($"System.Convert.ToString({cs}, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty");
            else
                finalArgs.Add(cs);
        }

        return ($"__drag => model.{method.Name}({string.Join(", ", finalArgs)})", true);
    }

    private static bool IsTaskType(ITypeSymbol? type, out bool isValueTask)
    {
        isValueTask = false;
        if (type is not INamedTypeSymbol named)
            return false;

        var ns = named.ContainingNamespace?.ToDisplayString();
        if (ns != "System.Threading.Tasks")
            return false;

        if (named.Name == "Task")
            return true;

        if (named.Name == "ValueTask")
        {
            isValueTask = true;
            return true;
        }

        return false;
    }

    public (string ReadCs, string WriteLambda, ITypeSymbol? ValueType)? CompileBind(string bindPath, int line)
    {
        var memberName = bindPath.Trim();
        var (csRead, valueType, writeTarget, isSignal) = ResolveModelMember(_modelSymbol, memberName);
        if (csRead is null)
        {
            _spc.ReportDiagnostic(Diagnostic.Create(_unknownMemberDiag, Location.None, memberName, _modelSymbol.Name, _fileName, line));
            return null;
        }

        string conversion = valueType?.SpecialType switch
        {
            SpecialType.System_String => "System.Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty",
            SpecialType.System_Boolean => "System.Convert.ToBoolean(v, System.Globalization.CultureInfo.InvariantCulture)",
            SpecialType.System_Int32 => "System.Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture)",
            SpecialType.System_Single => "System.Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture)",
            SpecialType.System_Double => "System.Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture)",
            _ => valueType is not null
                ? $"({valueType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})v!"
                : "v"
        };

        var writeCs = isSignal
            ? $"v => {writeTarget}.Value = {conversion}"
            : $"v => {writeTarget} = {conversion}";

        return (csRead, writeCs, valueType);
    }

    public static ITypeSymbol? GetEnumerableElementType(ITypeSymbol? collectionType)
    {
        if (collectionType is null) return null;
        if (collectionType is IArrayTypeSymbol arr) return arr.ElementType;

        if (collectionType is INamedTypeSymbol named)
        {
            if (named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T &&
                named.TypeArguments.Length == 1)
                return named.TypeArguments[0];

            foreach (var iface in named.AllInterfaces)
            {
                if (iface.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T &&
                    iface.TypeArguments.Length == 1)
                    return iface.TypeArguments[0];
            }
        }
        return null;
    }

    internal static (string? ReadCs, ITypeSymbol? UnwrappedType, string? TargetCs, bool IsSignal) ResolveModelMember(
        ITypeSymbol targetType,
        string memberName,
        string targetExpr = "model")
    {
        for (var cur = targetType; cur is not null; cur = cur.BaseType)
        {
            foreach (var member in cur.GetMembers())
            {
                if (!member.Name.Equals(memberName, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (member is IPropertySymbol prop && prop.DeclaredAccessibility == Accessibility.Public && !prop.IsIndexer)
                {
                    if (TryUnwrapStateSignal(prop.Type, out var innerType))
                        return ($"{targetExpr}.{prop.Name}.Value", innerType, $"{targetExpr}.{prop.Name}", true);
                    return ($"{targetExpr}.{prop.Name}", prop.Type, $"{targetExpr}.{prop.Name}", false);
                }

                if (member is IFieldSymbol field && field.DeclaredAccessibility == Accessibility.Public)
                {
                    if (TryUnwrapStateSignal(field.Type, out var innerType))
                        return ($"{targetExpr}.{field.Name}.Value", innerType, $"{targetExpr}.{field.Name}", true);
                    return ($"{targetExpr}.{field.Name}", field.Type, $"{targetExpr}.{field.Name}", false);
                }
            }
        }

        return (null, null, null, false);
    }

    private static bool TryUnwrapStateSignal(ITypeSymbol type, out ITypeSymbol? inner)
    {
        if (type is INamedTypeSymbol named &&
            named.Name == "State" &&
            named.ContainingNamespace.ToDisplayString() == "JsonSharp.Core.State" &&
            named.TypeArguments.Length == 1)
        {
            inner = named.TypeArguments[0];
            return true;
        }
        inner = null;
        return false;
    }

    private static IMethodSymbol? FindMethod(ITypeSymbol targetType, string name, int argCount)
    {
        for (var cur = targetType; cur is not null; cur = cur.BaseType)
        {
            foreach (var m in cur.GetMembers().OfType<IMethodSymbol>())
            {
                if (m.DeclaredAccessibility == Accessibility.Public &&
                    m.MethodKind == MethodKind.Ordinary &&
                    m.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                    m.Parameters.Length == argCount)
                    return m;
            }
        }
        return null;
    }

    private static IEnumerable<string> SplitArgs(string raw)
    {
        int depth = 0, start = 0;
        bool inQ = false;
        char q = '\0';
        for (int i = 0; i < raw.Length; i++)
        {
            var c = raw[i];
            if (inQ) { if (c == q) inQ = false; continue; }
            if (c is '\'' or '"') { inQ = true; q = c; }
            else if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == ',' && depth == 0)
            {
                yield return raw.Substring(start, i - start).Trim();
                start = i + 1;
            }
        }
        if (start < raw.Length) yield return raw.Substring(start).Trim();
    }

    private enum Tk { Num, Str, Id, True, False, Null, Dot, LP, RP, Q, Col, Plus, Minus, Star, Slash, Pct, Bang, Eq, Neq, Lt, Lte, Gt, Gte, And, Or, Eof }
    private readonly record struct Tok(Tk Kind, string Text);

    private static List<Tok> Tokenize(string s)
    {
        var list = new List<Tok>();
        int i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (char.IsDigit(c))
            {
                int st = i;
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                list.Add(new(Tk.Num, s.Substring(st, i - st)));
                continue;
            }
            if (c is '\'' or '"')
            {
                char q = c; i++;
                var sb = new StringBuilder();
                while (i < s.Length && s[i] != q)
                {
                    if (s[i] == '\\' && i + 1 < s.Length) { i++; sb.Append(s[i]); }
                    else sb.Append(s[i]);
                    i++;
                }
                if (i < s.Length) i++;
                list.Add(new(Tk.Str, sb.ToString()));
                continue;
            }
            if (char.IsLetter(c) || c == '_' || c == '$')
            {
                int st = i;
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == '$')) i++;
                var w = s.Substring(st, i - st);
                list.Add(new(w switch { "true" => Tk.True, "false" => Tk.False, "null" => Tk.Null, _ => Tk.Id }, w));
                continue;
            }
            var nx = i + 1 < s.Length ? s[i + 1] : '\0';
            switch (c)
            {
                case '.': list.Add(new(Tk.Dot, ".")); i++; break;
                case '(': list.Add(new(Tk.LP, "(")); i++; break;
                case ')': list.Add(new(Tk.RP, ")")); i++; break;
                case '?': list.Add(new(Tk.Q, "?")); i++; break;
                case ':': list.Add(new(Tk.Col, ":")); i++; break;
                case '+': list.Add(new(Tk.Plus, "+")); i++; break;
                case '-': list.Add(new(Tk.Minus, "-")); i++; break;
                case '*': list.Add(new(Tk.Star, "*")); i++; break;
                case '/': list.Add(new(Tk.Slash, "/")); i++; break;
                case '%': list.Add(new(Tk.Pct, "%")); i++; break;
                case '=' when nx == '=': list.Add(new(Tk.Eq, "==")); i += 2; break;
                case '!' when nx == '=': list.Add(new(Tk.Neq, "!=")); i += 2; break;
                case '!': list.Add(new(Tk.Bang, "!")); i++; break;
                case '<' when nx == '=': list.Add(new(Tk.Lte, "<=")); i += 2; break;
                case '<': list.Add(new(Tk.Lt, "<")); i++; break;
                case '>' when nx == '=': list.Add(new(Tk.Gte, ">=")); i += 2; break;
                case '>': list.Add(new(Tk.Gt, ">")); i++; break;
                case '&' when nx == '&': list.Add(new(Tk.And, "&&")); i += 2; break;
                case '|' when nx == '|': list.Add(new(Tk.Or, "||")); i += 2; break;
                default: i++; break;
            }
        }
        list.Add(new(Tk.Eof, string.Empty));
        return list;
    }

    private sealed class ExprParser
    {
        private readonly List<Tok> _t;
        private readonly INamedTypeSymbol _model;
        private readonly Dictionary<string, ScopedVar> _scope;
        private readonly SourceProductionContext _spc;
        private readonly string _fileName;
        private readonly int _line;
        private readonly DiagnosticDescriptor _diag;
        private int _pos;

        public ExprParser(List<Tok> t, INamedTypeSymbol model, Dictionary<string, ScopedVar> scope,
            SourceProductionContext spc, string fileName, int line, DiagnosticDescriptor diag)
        {
            _t = t; _model = model; _scope = scope; _spc = spc; _fileName = fileName; _line = line; _diag = diag;
        }

        private Tok Cur => _t[_pos];
        private Tok Adv() => _t[_pos++];
        private bool Match(Tk k) { if (Cur.Kind != k) return false; _pos++; return true; }

        public (string Cs, ITypeSymbol? Type) ParseExpression() => ParseTernary();

        private (string, ITypeSymbol?) ParseTernary()
        {
            var (cond, condType) = ParseOr();
            if (Match(Tk.Q))
            {
                var (a, ta) = ParseExpression();
                Match(Tk.Col);
                var (b, _) = ParseExpression();
                var condBool = condType?.SpecialType == SpecialType.System_Boolean
                    ? cond
                    : $"JsonSharp.Core.State.TypedRuntime.IsTruthy({cond})";
                return ($"({condBool} ? ({a}) : ({b}))", ta);
            }
            return (cond, condType);
        }

        private (string, ITypeSymbol?) ParseOr()
        {
            var (l, lt) = ParseAnd();
            while (Match(Tk.Or))
            {
                var (r, _) = ParseAnd();
                l = $"({l} || {r})";
                lt = null;
            }
            return (l, lt);
        }

        private (string, ITypeSymbol?) ParseAnd()
        {
            var (l, lt) = ParseEq();
            while (Match(Tk.And))
            {
                var (r, _) = ParseEq();
                l = $"({l} && {r})";
                lt = null;
            }
            return (l, lt);
        }

        private (string, ITypeSymbol?) ParseEq()
        {
            var (l, lt) = ParseCmp();
            while (Cur.Kind is Tk.Eq or Tk.Neq)
            {
                var op = Adv().Text;
                var (r, _) = ParseCmp();
                l = $"({l} {op} {r})";
                lt = null;
            }
            return (l, lt);
        }

        private (string, ITypeSymbol?) ParseCmp()
        {
            var (l, lt) = ParseAdd();
            while (Cur.Kind is Tk.Lt or Tk.Lte or Tk.Gt or Tk.Gte)
            {
                var op = Adv().Text;
                var (r, _) = ParseAdd();
                l = $"({l} {op} {r})";
                lt = null;
            }
            return (l, lt);
        }

        private (string, ITypeSymbol?) ParseAdd()
        {
            var (l, lt) = ParseMul();
            while (Cur.Kind is Tk.Plus or Tk.Minus)
            {
                var op = Adv().Text;
                var (r, _) = ParseMul();
                l = $"({l} {op} {r})";
            }
            return (l, lt);
        }

        private (string, ITypeSymbol?) ParseMul()
        {
            var (l, lt) = ParseUnary();
            while (Cur.Kind is Tk.Star or Tk.Slash or Tk.Pct)
            {
                var op = Adv().Text;
                var (r, _) = ParseUnary();
                l = $"({l} {op} {r})";
            }
            return (l, lt);
        }

        private (string, ITypeSymbol?) ParseUnary()
        {
            if (Match(Tk.Bang))
            {
                var (v, vt) = ParseUnary();
                return vt?.SpecialType == SpecialType.System_Boolean
                    ? ($"(!({v}))", vt)
                    : ($"(!JsonSharp.Core.State.TypedRuntime.IsTruthy({v}))", null);
            }
            if (Match(Tk.Minus))
            {
                var (v, vt) = ParseUnary();
                return ($"(-({v}))", vt);
            }
            return ParsePostfix();
        }

        private (string, ITypeSymbol?) ParsePostfix()
        {
            var (cs, type) = ParsePrimary();
            while (Match(Tk.Dot))
            {
                var mem = Adv().Text;
                if (type is not null)
                {
                    var (resolved, mType, _, _) = ResolveModelMember(type, mem, cs);
                    if (resolved is not null)
                    {
                        cs = resolved;
                        type = mType;
                    }
                    else
                    {
                        _spc.ReportDiagnostic(Diagnostic.Create(_diag, Location.None, mem, type.Name, _fileName, _line));
                        cs = $"{cs}.{mem}";
                        type = null;
                    }
                }
                else
                {
                    cs = $"{cs}.{mem}";
                }
            }
            return (cs, type);
        }

        private (string, ITypeSymbol?) ParsePrimary()
        {
            var tok = Adv();
            switch (tok.Kind)
            {
                case Tk.Num: return (tok.Text, null);
                case Tk.Str: return (JsonMarkupSourceGenerator.Quote(tok.Text), null);
                case Tk.True: return ("true", null);
                case Tk.False: return ("false", null);
                case Tk.Null: return ("null", null);
                case Tk.LP:
                    var inner = ParseExpression();
                    Match(Tk.RP);
                    return ($"({inner.Cs})", inner.Type);
                case Tk.Id:
                    if (_scope.TryGetValue(tok.Text, out var scoped))
                        return (scoped.CsExpr, scoped.Type);

                    var (resolved, mType, _, _) = ResolveModelMember(_model, tok.Text, "model");
                    if (resolved is not null)
                        return (resolved, mType);

                    _spc.ReportDiagnostic(Diagnostic.Create(_diag, Location.None, tok.Text, _model.Name, _fileName, _line));
                    return ($"model.{tok.Text}", null);
                default:
                    return ("null", null);
            }
        }
    }
}
