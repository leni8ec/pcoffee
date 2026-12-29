using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Pcoffee
{
    // Minimal flat-object JSON reader/writer for the lease protocol and settings.
    internal static class Json
    {
        public static string Quote(string value)
        {
            var sb = new StringBuilder("\"");
            if (value != null)
            {
                foreach (char c in value)
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            else sb.Append(c);
                            break;
                    }
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static Dictionary<string, object> ParseFlatObject(string text)
        {
            int i = 0;
            var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            SkipWhitespace(text, ref i);
            Expect(text, ref i, '{');
            SkipWhitespace(text, ref i);
            if (Peek(text, i) == '}')
            {
                i++;
                SkipTrailing(text, ref i);
                return result;
            }
            while (true)
            {
                SkipWhitespace(text, ref i);
                string key = ReadString(text, ref i);
                SkipWhitespace(text, ref i);
                Expect(text, ref i, ':');
                SkipWhitespace(text, ref i);
                object value = ReadValue(text, ref i);
                result[key] = value;
                SkipWhitespace(text, ref i);
                char end = Next(text, ref i);
                if (end == '}') break;
                if (end != ',') throw new FormatException("Expected ',' or '}'");
            }
            SkipTrailing(text, ref i);
            return result;
        }

        private static void SkipTrailing(string text, ref int i)
        {
            SkipWhitespace(text, ref i);
            if (i != text.Length) throw new FormatException("Trailing characters");
        }

        private static object ReadValue(string text, ref int i)
        {
            char c = Peek(text, i);
            if (c == '"') return ReadString(text, ref i);
            if (c == '{' || c == '[') throw new FormatException("Nested values are not supported");
            if (c == 't')
            {
                ExpectWord(text, ref i, "true");
                return true;
            }
            if (c == 'f')
            {
                ExpectWord(text, ref i, "false");
                return false;
            }
            if (c == 'n')
            {
                ExpectWord(text, ref i, "null");
                return null;
            }
            return ReadNumber(text, ref i);
        }

        private static double ReadNumber(string text, ref int i)
        {
            int start = i;
            if (Peek(text, i) == '-') i++;
            while (i < text.Length && char.IsDigit(text[i])) i++;
            if (i < text.Length && text[i] == '.')
            {
                i++;
                while (i < text.Length && char.IsDigit(text[i])) i++;
            }
            if (i < text.Length && (text[i] == 'e' || text[i] == 'E'))
            {
                i++;
                if (i < text.Length && (text[i] == '+' || text[i] == '-')) i++;
                while (i < text.Length && char.IsDigit(text[i])) i++;
            }
            if (i == start) throw new FormatException("Expected value");
            double value;
            if (!double.TryParse(text.Substring(start, i - start), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out value))
                throw new FormatException("Invalid number");
            return value;
        }

        private static void ExpectWord(string text, ref int i, string word)
        {
            if (i + word.Length > text.Length || string.CompareOrdinal(text, i, word, 0, word.Length) != 0)
                throw new FormatException("Expected " + word);
            i += word.Length;
        }

        private static void SkipWhitespace(string text, ref int i)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        }

        private static char Peek(string text, int i)
        {
            if (i >= text.Length) throw new FormatException("Unexpected end of JSON");
            return text[i];
        }

        private static char Next(string text, ref int i)
        {
            char c = Peek(text, i);
            i++;
            return c;
        }

        private static void Expect(string text, ref int i, char expected)
        {
            if (Next(text, ref i) != expected) throw new FormatException("Expected '" + expected + "'");
        }

        private static string ReadString(string text, ref int i)
        {
            Expect(text, ref i, '"');
            var sb = new StringBuilder();
            while (true)
            {
                char c = Next(text, ref i);
                if (c == '"') return sb.ToString();
                if (c != '\\')
                {
                    if (c < ' ') throw new FormatException("Control character in string");
                    sb.Append(c);
                    continue;
                }
                char esc = Next(text, ref i);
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
                    case 'u':
                        if (i + 4 > text.Length) throw new FormatException("Truncated \\u escape");
                        int code;
                        if (!int.TryParse(text.Substring(i, 4), NumberStyles.HexNumber,
                                CultureInfo.InvariantCulture, out code))
                            throw new FormatException("Invalid \\u escape");
                        sb.Append((char)code);
                        i += 4;
                        break;
                    default: throw new FormatException("Invalid JSON escape");
                }
            }
        }
    }
}
