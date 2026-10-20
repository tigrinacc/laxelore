using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LaxeLore.Core.Data
{
    /// <summary>
    /// Leitor/escritor JSON mínimo, sem dependências (Unity e Godot não compartilham
    /// uma biblioteca JSON). Objetos viram Dictionary&lt;string, object&gt;, listas viram
    /// List&lt;object&gt;, números viram double.
    /// </summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            var v = ReadValue(text, ref i);
            return v;
        }

        static void Skip(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static object ReadValue(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON terminou cedo");
            char c = s[i];
            if (c == '{') return ReadObject(s, ref i);
            if (c == '[') return ReadArray(s, ref i);
            if (c == '"') return ReadString(s, ref i);
            if (c == 't' && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (c == 'f' && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (c == 'n' && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            return ReadNumber(s, ref i);
        }

        static Dictionary<string, object> ReadObject(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++;
            Skip(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Skip(s, ref i);
                string k = ReadString(s, ref i);
                Skip(s, ref i);
                i++; // :
                d[k] = ReadValue(s, ref i);
                Skip(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // }
                return d;
            }
        }

        static List<object> ReadArray(string s, ref int i)
        {
            var l = new List<object>();
            i++;
            Skip(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(ReadValue(s, ref i));
                Skip(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++;
                return l;
            }
        }

        static string ReadString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;
            while (true)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
        }

        static double ReadNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------- escrita
        public static string Write(object v, bool pretty = false)
        {
            var sb = new StringBuilder();
            WriteValue(sb, v, pretty ? 0 : -1);
            return sb.ToString();
        }

        static void Indent(StringBuilder sb, int level)
        {
            if (level < 0) return;
            sb.Append('\n');
            sb.Append(' ', level * 2);
        }

        static void WriteValue(StringBuilder sb, object v, int level)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case string str: WriteString(sb, str); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case IDictionary<string, object> d:
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in d)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Indent(sb, level < 0 ? -1 : level + 1);
                        WriteString(sb, kv.Key);
                        sb.Append(':');
                        WriteValue(sb, kv.Value, level < 0 ? -1 : level + 1);
                    }
                    if (!first) Indent(sb, level);
                    sb.Append('}');
                    break;
                case System.Collections.IEnumerable e:
                    sb.Append('[');
                    bool f2 = true;
                    foreach (var x in e)
                    {
                        if (!f2) sb.Append(',');
                        f2 = false;
                        WriteValue(sb, x, level < 0 ? -1 : level + 1);
                    }
                    sb.Append(']');
                    break;
                case float fl: sb.Append(fl.ToString("R", CultureInfo.InvariantCulture)); break;
                case double db: sb.Append(db.ToString("R", CultureInfo.InvariantCulture)); break;
                default: sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); break;
            }
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }

    /// <summary>Atalhos para ler o resultado de Json.Parse sem casts por todo lado.</summary>
    public static class J
    {
        public static Dictionary<string, object> Obj(object o, string k)
            => (o as Dictionary<string, object>) != null && ((Dictionary<string, object>)o).TryGetValue(k, out var v) ? v as Dictionary<string, object> : null;
        public static List<object> Arr(object o, string k)
            => (o as Dictionary<string, object>) != null && ((Dictionary<string, object>)o).TryGetValue(k, out var v) ? v as List<object> : null;
        public static string Str(object o, string k, string def = "")
        {
            if (o is Dictionary<string, object> d && d.TryGetValue(k, out var v) && v != null)
                return v is string s ? s : Convert.ToString(v, CultureInfo.InvariantCulture);
            return def;
        }
        public static double Num(object o, string k, double def = 0)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) && v is double x ? x : def;
        public static int Int(object o, string k, int def = 0) => (int)Num(o, k, def);
        public static bool Bool(object o, string k, bool def = false)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) && v is bool b ? b : def;
        public static bool Has(object o, string k) => o is Dictionary<string, object> d && d.ContainsKey(k);
        public static List<int> Ints(object o, string k)
        {
            var r = new List<int>();
            var a = Arr(o, k);
            if (a != null) foreach (var x in a) if (x is double d) r.Add((int)d);
            return r;
        }
        /// <summary>Lista de números que já é o próprio valor (ex.: um item de "effects": [[10, 0], ...]).</summary>
        public static List<int> IntsOf(object a)
        {
            var r = new List<int>();
            if (a is List<object> l) foreach (var x in l) if (x is double d) r.Add((int)d);
            return r;
        }
        public static List<string> Strs(object o, string k)
        {
            var r = new List<string>();
            var a = Arr(o, k);
            if (a != null) foreach (var x in a) if (x != null) r.Add(Convert.ToString(x, CultureInfo.InvariantCulture));
            return r;
        }
    }
}
