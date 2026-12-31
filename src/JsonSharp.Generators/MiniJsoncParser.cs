using System.Globalization;
using System.Text;

namespace JsonSharp.Generators;

internal enum JKind { Object, Array, String, Number, Bool, Null }

internal sealed class JVal
{
    public JKind Kind { get; }
    public string? Str { get; }
    public double Num { get; }
    public bool BoolVal { get; }
    public List<JVal>? Items { get; }
    public List<(string Key, JVal Value)>? Props { get; }
    public int Line { get; }

    public JVal(JKind kind, int line, string? str = null, double num = 0, bool boolVal = false,
        List<JVal>? items = null, List<(string, JVal)>? props = null)
    {
        Kind = kind;
        Line = line;
        Str = str;
        Num = num;
        BoolVal = boolVal;
        Items = items;
        Props = props;
    }
}

internal sealed class MiniJsoncException : Exception
{
    public int Line { get; }
    public MiniJsoncException(string message, int line) : base(message) => Line = line;
}

/// <summary>
/// Dependency-free JSONC parser (supports // comments, /* */ comments, and trailing commas)
/// so the Roslyn analyzer has zero external runtime dependencies.
/// </summary>
internal sealed class MiniJsoncParser
{
    private readonly string _src;
    private int _pos;
    private int _line = 1;

    private MiniJsoncParser(string src) => _src = src;

    public static JVal Parse(string src)
    {
        var p = new MiniJsoncParser(src);
        p.SkipWsAndComments();
        var val = p.ParseValue();
        p.SkipWsAndComments();
        if (p._pos < p._src.Length)
            throw new MiniJsoncException($"Unexpected trailing character '{p._src[p._pos]}'.", p._line);
        return val;
    }

    private char Peek => _pos < _src.Length ? _src[_pos] : '\0';

    private char Advance()
    {
        var c = _src[_pos++];
        if (c == '\n') _line++;
        return c;
    }

    private void SkipWsAndComments()
    {
        while (_pos < _src.Length)
        {
            var c = _src[_pos];
            if (char.IsWhiteSpace(c)) { Advance(); continue; }
            if (c == '/' && _pos + 1 < _src.Length)
            {
                if (_src[_pos + 1] == '/')
                {
                    _pos += 2;
                    while (_pos < _src.Length && _src[_pos] != '\n') _pos++;
                    continue;
                }
                if (_src[_pos + 1] == '*')
                {
                    _pos += 2;
                    while (_pos + 1 < _src.Length && !(_src[_pos] == '*' && _src[_pos + 1] == '/')) Advance();
                    if (_pos + 1 < _src.Length) _pos += 2;
                    continue;
                }
            }
            break;
        }
    }

    private JVal ParseValue()
    {
        SkipWsAndComments();
        if (_pos >= _src.Length)
            throw new MiniJsoncException("Unexpected end of JSON.", _line);

        var line = _line;
        return Peek switch
        {
            '{' => ParseObject(line),
            '[' => ParseArray(line),
            '"' => new JVal(JKind.String, line, str: ParseString()),
            't' => ParseLiteral("true", new JVal(JKind.Bool, line, boolVal: true)),
            'f' => ParseLiteral("false", new JVal(JKind.Bool, line, boolVal: false)),
            'n' => ParseLiteral("null", new JVal(JKind.Null, line)),
            '-' or >= '0' and <= '9' => ParseNumber(line),
            _ => throw new MiniJsoncException($"Unexpected character '{Peek}'.", line)
        };
    }

    private JVal ParseObject(int line)
    {
        Advance(); // '{'
        var props = new List<(string, JVal)>();
        while (true)
        {
            SkipWsAndComments();
            if (Peek == '}') { Advance(); break; }
            if (Peek != '"') throw new MiniJsoncException($"Expected property name string, found '{Peek}'.", _line);
            var key = ParseString();
            SkipWsAndComments();
            if (Peek != ':') throw new MiniJsoncException($"Expected ':' after property '{key}'.", _line);
            Advance();
            var val = ParseValue();
            props.Add((key, val));
            SkipWsAndComments();
            if (Peek == ',')
            {
                Advance();
                SkipWsAndComments();
                if (Peek == '}') { Advance(); break; } // trailing comma
                continue;
            }
            if (Peek == '}') { Advance(); break; }
            throw new MiniJsoncException($"Expected ',' or '}}' in object, found '{Peek}'.", _line);
        }
        return new JVal(JKind.Object, line, props: props);
    }

    private JVal ParseArray(int line)
    {
        Advance(); // '['
        var items = new List<JVal>();
        while (true)
        {
            SkipWsAndComments();
            if (Peek == ']') { Advance(); break; }
            items.Add(ParseValue());
            SkipWsAndComments();
            if (Peek == ',')
            {
                Advance();
                SkipWsAndComments();
                if (Peek == ']') { Advance(); break; } // trailing comma
                continue;
            }
            if (Peek == ']') { Advance(); break; }
            throw new MiniJsoncException($"Expected ',' or ']' in array, found '{Peek}'.", _line);
        }
        return new JVal(JKind.Array, line, items: items);
    }

    private string ParseString()
    {
        Advance(); // '"'
        var sb = new StringBuilder();
        while (_pos < _src.Length)
        {
            var c = Advance();
            if (c == '"') return sb.ToString();
            if (c == '\\')
            {
                if (_pos >= _src.Length) throw new MiniJsoncException("Unterminated escape sequence.", _line);
                var esc = Advance();
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u' when _pos + 4 <= _src.Length:
                        var hex = _src.Substring(_pos, 4);
                        _pos += 4;
                        sb.Append((char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        break;
                    default: sb.Append(esc); break;
                }
            }
            else sb.Append(c);
        }
        throw new MiniJsoncException("Unterminated string literal.", _line);
    }

    private JVal ParseNumber(int line)
    {
        var start = _pos;
        if (Peek == '-') Advance();
        while (_pos < _src.Length && (char.IsDigit(Peek) || Peek is '.' or 'e' or 'E' or '+' or '-'))
            Advance();
        var raw = _src.Substring(start, _pos - start);
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var num))
            throw new MiniJsoncException($"Invalid number '{raw}'.", line);
        return new JVal(JKind.Number, line, num: num);
    }

    private JVal ParseLiteral(string expected, JVal result)
    {
        if (_pos + expected.Length <= _src.Length && _src.Substring(_pos, expected.Length) == expected)
        {
            _pos += expected.Length;
            return result;
        }
        throw new MiniJsoncException($"Expected '{expected}'.", _line);
    }
}
