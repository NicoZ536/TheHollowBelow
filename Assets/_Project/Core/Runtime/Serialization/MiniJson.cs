using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HollowBelow.Core.Serialization
{
    /// <summary>Thrown when JSON text is malformed. Contains the character position of the error.</summary>
    public sealed class JsonParseException : Exception
    {
        public JsonParseException(string message, int position)
            : base(message + " (at character " + position + ")")
        {
            Position = position;
        }

        public int Position { get; }
    }

    /// <summary>
    /// Small, strict JSON reader/writer without engine or third-party dependencies.
    /// Parsed values map to: <see cref="Dictionary{TKey,TValue}"/> (string, object), <see cref="List{T}"/> (object),
    /// <see cref="string"/>, <see cref="double"/>, <see cref="bool"/> and <c>null</c>.
    /// Used for save games and settings; not intended for large data sets.
    /// </summary>
    public static class MiniJson
    {
        public const int MaxDepth = 64;

        public static object Parse(string json)
        {
            if (json == null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            var parser = new Parser(json);
            object value = parser.ParseValue(0);
            parser.SkipWhitespace();
            if (!parser.AtEnd)
            {
                throw new JsonParseException("Unexpected trailing characters", parser.Position);
            }

            return value;
        }

        public static void WriteString(StringBuilder builder, string value)
        {
            if (value == null)
            {
                builder.Append("null");
                return;
            }

            builder.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(c);
                        }

                        break;
                }
            }

            builder.Append('"');
        }

        public static void WriteNumber(StringBuilder builder, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentException("JSON cannot represent NaN or Infinity.", nameof(value));
            }

            builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        public static void WriteNumber(StringBuilder builder, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentException("JSON cannot represent NaN or Infinity.", nameof(value));
            }

            builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        public static void WriteNumber(StringBuilder builder, int value)
        {
            builder.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _position;

            public Parser(string text)
            {
                _text = text;
            }

            public int Position => _position;

            public bool AtEnd => _position >= _text.Length;

            public void SkipWhitespace()
            {
                while (_position < _text.Length)
                {
                    char c = _text[_position];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                    {
                        _position++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            public object ParseValue(int depth)
            {
                if (depth > MaxDepth)
                {
                    throw new JsonParseException("Maximum nesting depth exceeded", _position);
                }

                SkipWhitespace();
                if (AtEnd)
                {
                    throw new JsonParseException("Unexpected end of input", _position);
                }

                char c = _text[_position];
                switch (c)
                {
                    case '{': return ParseObject(depth);
                    case '[': return ParseArray(depth);
                    case '"': return ParseString();
                    case 't': ExpectLiteral("true"); return true;
                    case 'f': ExpectLiteral("false"); return false;
                    case 'n': ExpectLiteral("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ParseNumber();
                        }

                        throw new JsonParseException("Unexpected character '" + c + "'", _position);
                }
            }

            private Dictionary<string, object> ParseObject(int depth)
            {
                var result = new Dictionary<string, object>(StringComparer.Ordinal);
                _position++; // {
                SkipWhitespace();
                if (Peek() == '}')
                {
                    _position++;
                    return result;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (Peek() != '"')
                    {
                        throw new JsonParseException("Expected property name", _position);
                    }

                    string key = ParseString();
                    SkipWhitespace();
                    Expect(':');
                    object value = ParseValue(depth + 1);
                    if (result.ContainsKey(key))
                    {
                        throw new JsonParseException("Duplicate property '" + key + "'", _position);
                    }

                    result.Add(key, value);
                    SkipWhitespace();
                    char next = Peek();
                    if (next == ',')
                    {
                        _position++;
                        continue;
                    }

                    if (next == '}')
                    {
                        _position++;
                        return result;
                    }

                    throw new JsonParseException("Expected ',' or '}'", _position);
                }
            }

            private List<object> ParseArray(int depth)
            {
                var result = new List<object>();
                _position++; // [
                SkipWhitespace();
                if (Peek() == ']')
                {
                    _position++;
                    return result;
                }

                while (true)
                {
                    result.Add(ParseValue(depth + 1));
                    SkipWhitespace();
                    char next = Peek();
                    if (next == ',')
                    {
                        _position++;
                        continue;
                    }

                    if (next == ']')
                    {
                        _position++;
                        return result;
                    }

                    throw new JsonParseException("Expected ',' or ']'", _position);
                }
            }

            private string ParseString()
            {
                Expect('"');
                var builder = new StringBuilder();
                while (true)
                {
                    if (AtEnd)
                    {
                        throw new JsonParseException("Unterminated string", _position);
                    }

                    char c = _text[_position++];
                    if (c == '"')
                    {
                        return builder.ToString();
                    }

                    if (c < 0x20)
                    {
                        throw new JsonParseException("Control character in string", _position - 1);
                    }

                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }

                    if (AtEnd)
                    {
                        throw new JsonParseException("Unterminated escape", _position);
                    }

                    char escape = _text[_position++];
                    switch (escape)
                    {
                        case '"': builder.Append('"'); break;
                        case '\\': builder.Append('\\'); break;
                        case '/': builder.Append('/'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'u':
                            if (_position + 4 > _text.Length)
                            {
                                throw new JsonParseException("Incomplete unicode escape", _position);
                            }

                            string hex = _text.Substring(_position, 4);
                            if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                            {
                                throw new JsonParseException("Invalid unicode escape", _position);
                            }

                            builder.Append((char)code);
                            _position += 4;
                            break;
                        default:
                            throw new JsonParseException("Invalid escape '\\" + escape + "'", _position - 1);
                    }
                }
            }

            private double ParseNumber()
            {
                int start = _position;
                if (Peek() == '-')
                {
                    _position++;
                }

                while (!AtEnd)
                {
                    char c = _text[_position];
                    if ((c >= '0' && c <= '9') || c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-')
                    {
                        _position++;
                    }
                    else
                    {
                        break;
                    }
                }

                string token = _text.Substring(start, _position - start);
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                {
                    throw new JsonParseException("Invalid number '" + token + "'", start);
                }

                return value;
            }

            private void ExpectLiteral(string literal)
            {
                if (string.CompareOrdinal(_text, _position, literal, 0, literal.Length) != 0)
                {
                    throw new JsonParseException("Expected '" + literal + "'", _position);
                }

                _position += literal.Length;
            }

            private void Expect(char expected)
            {
                if (Peek() != expected)
                {
                    throw new JsonParseException("Expected '" + expected + "'", _position);
                }

                _position++;
            }

            private char Peek()
            {
                return AtEnd ? '\0' : _text[_position];
            }
        }
    }
}
