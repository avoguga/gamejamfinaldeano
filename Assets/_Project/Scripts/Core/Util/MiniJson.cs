using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Parser JSON pequeno e tolerante (aceita comentarios // e /* */, virgula sobrando, chaves sem aspas e
    /// strings com aspas simples, para ler tambem literais JS simples dos dados do protoF).
    /// Devolve Dictionary&lt;string, object&gt;, List&lt;object&gt;, double, string, bool ou null.
    /// </summary>
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            if (text == null) return null;
            var p = new Parser(text);
            var v = p.Value();
            return v;
        }

        sealed class Parser
        {
            readonly string s; int i;
            public Parser(string s) { this.s = s; }

            void Ws()
            {
                while (i < s.Length)
                {
                    char c = s[i];
                    if (char.IsWhiteSpace(c)) { i++; continue; }
                    if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; continue; }
                    if (c == '/' && i + 1 < s.Length && s[i + 1] == '*') { i += 2; while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/')) i++; i += 2; continue; }
                    break;
                }
            }

            Exception Err(string m) => new FormatException($"MiniJson: {m} (pos {i})");

            public object Value()
            {
                Ws();
                if (i >= s.Length) throw Err("fim inesperado");
                char c = s[i];
                if (c == '{') return Obj();
                if (c == '[') return Arr();
                if (c == '"' || c == '\'') return Str();
                if (c == '-' || c == '+' || c == '.' || char.IsDigit(c)) return Num();
                string id = Ident();
                switch (id)
                {
                    case "true": return true;
                    case "false": return false;
                    case "null": case "undefined": return null;
                    case "Infinity": return double.PositiveInfinity;
                }
                throw Err("valor desconhecido '" + id + "'");
            }

            Dictionary<string, object> Obj()
            {
                var d = new Dictionary<string, object>();
                i++;
                while (true)
                {
                    Ws();
                    if (i >= s.Length) throw Err("objeto sem fim");
                    if (s[i] == '}') { i++; return d; }
                    string key = (s[i] == '"' || s[i] == '\'') ? Str() : Ident();
                    Ws();
                    if (i >= s.Length || s[i] != ':') throw Err("esperava ':'");
                    i++;
                    d[key] = Value();
                    Ws();
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Ws();
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    throw Err("esperava ',' ou '}'");
                }
            }

            List<object> Arr()
            {
                var l = new List<object>();
                i++;
                while (true)
                {
                    Ws();
                    if (i >= s.Length) throw Err("lista sem fim");
                    if (s[i] == ']') { i++; return l; }
                    l.Add(Value());
                    Ws();
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    Ws();
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    throw Err("esperava ',' ou ']'");
                }
            }

            string Str()
            {
                char q = s[i++];
                var sb = new StringBuilder();
                while (i < s.Length && s[i] != q)
                {
                    char c = s[i++];
                    if (c != '\\') { sb.Append(c); continue; }
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                        default: sb.Append(e); break;
                    }
                }
                i++;
                return sb.ToString();
            }

            double Num()
            {
                int st = i;
                while (i < s.Length && ("+-.eE".IndexOf(s[i]) >= 0 || char.IsDigit(s[i]))) i++;
                return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            string Ident()
            {
                int st = i;
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == '$')) i++;
                if (i == st) throw Err("caractere inesperado '" + s[i] + "'");
                return s.Substring(st, i - st);
            }
        }

        // ------------------------------------------------------------ leitura confortavel
        public static Dictionary<string, object> AsObj(this object o) => o as Dictionary<string, object>;
        public static List<object> AsList(this object o) => o as List<object> ?? new List<object>();

        public static object Get(this Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v : null;
        public static bool Has(this Dictionary<string, object> d, string k) => d != null && d.ContainsKey(k) && d[k] != null;

        public static double Num(this Dictionary<string, object> d, string k, double def = 0)
        {
            var v = d.Get(k);
            if (v is double x) return x;
            if (v is bool b) return b ? 1 : 0;
            if (v is List<object> l && l.Count > 0 && l[0] is double f) return f;   // [a, b] -> a
            return def;
        }

        public static string Str(this Dictionary<string, object> d, string k, string def = null) => d.Get(k) as string ?? def;
        public static bool Bool(this Dictionary<string, object> d, string k, bool def = false) { var v = d.Get(k); return v is bool b ? b : v is double x ? x != 0 : def; }

        public static double ToNum(this object o, double def = 0) => o is double x ? x : o is bool b ? (b ? 1 : 0) : def;
    }
}
