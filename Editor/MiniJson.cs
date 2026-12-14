using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Vtcong.SheetImporter.Editor
{
    public static class MiniJson
    {
        // parse chuỗi JSON thành Dictionary, List, string, double, bool, null
        public static object Parse(string json)
        {
            int i = 0;
            var value = Value(json, ref i);
            return value;
        }

        // ghi Dictionary, List, string, bool, số thành chuỗi JSON
        public static string Write(object value)
        {
            var sb = new StringBuilder();
            Write(sb, value);
            return sb.ToString();
        }

        // ghi một giá trị bất kỳ
        static void Write(StringBuilder sb, object value)
        {
            switch (value)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case string s: WriteText(sb, s); break;
                case Dictionary<string, object> dict:
                    sb.Append('{');
                    foreach (var pair in dict)
                    {
                        if (sb[sb.Length - 1] != '{') sb.Append(',');
                        WriteText(sb, pair.Key);
                        sb.Append(':');
                        Write(sb, pair.Value);
                    }
                    sb.Append('}');
                    break;
                case List<object> list:
                    sb.Append('[');
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        Write(sb, list[i]);
                    }
                    sb.Append(']');
                    break;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
                default: sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture)); break;
            }
        }

        // ghi chuỗi có escape
        static void WriteText(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }

        // đọc một giá trị bất kỳ
        static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            switch (s[i])
            {
                case '{': return Object(s, ref i);
                case '[': return Array(s, ref i);
                case '"': return Text(s, ref i);
                case 't': i += 4; return true;
                case 'f': i += 5; return false;
                case 'n': i += 4; return null;
                default: return Number(s, ref i);
            }
        }

        // đọc object
        static Dictionary<string, object> Object(string s, ref int i)
        {
            var dict = new Dictionary<string, object>();
            i++;
            Skip(s, ref i);
            if (s[i] == '}')
            {
                i++;
                return dict;
            }
            while (true)
            {
                Skip(s, ref i);
                var key = Text(s, ref i);
                Skip(s, ref i);
                i++;
                dict[key] = Value(s, ref i);
                Skip(s, ref i);
                if (s[i++] == '}') return dict;
            }
        }

        // đọc mảng
        static List<object> Array(string s, ref int i)
        {
            var list = new List<object>();
            i++;
            Skip(s, ref i);
            if (s[i] == ']')
            {
                i++;
                return list;
            }
            while (true)
            {
                list.Add(Value(s, ref i));
                Skip(s, ref i);
                if (s[i++] == ']') return list;
            }
        }

        // đọc chuỗi có escape
        static string Text(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;
            while (s[i] != '"')
            {
                var c = s[i++];
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }
                c = s[i++];
                switch (c)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: sb.Append(c); break;
                }
            }
            i++;
            return sb.ToString();
        }

        // đọc số
        static double Number(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        // bỏ qua khoảng trắng
        static void Skip(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }
    }
}
