using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScrapLab.WorldMap
{
    // A narrow path for unescaped editor exports from the installed game.
    // Return the same dictionary, object[], int/long/decimal/double contract as
    // JavaScriptSerializer. For anything outside that subset, parse the whole
    // original document with the existing reader, including its error behavior.
    internal sealed class OfflineTemplateJson
    {
        private readonly string text;
        private int i;
        private static readonly object Yes = true, No = false;

        private OfflineTemplateJson(string value) { text = value; }

        internal static Dictionary<string, object> Read(string value)
        {
            Dictionary<string, object> result;
            if (TryEditor(value, out result)) return result;
            return WorldMapUtilities.CreateSerializer().DeserializeObject(value)
                as Dictionary<string, object>;
        }

        internal static bool TryEditor(string value, out Dictionary<string, object> result)
        {
            result = null;
            if (String.IsNullOrEmpty(value) || value.Length > 64 * 1024 * 1024 ||
                value.IndexOf('\\') >= 0) return false;
            var reader = new OfflineTemplateJson(value);
            try
            {
                var root = reader.Value(0) as Dictionary<string, object>;
                reader.Space();
                if (root == null || reader.i != value.Length) return false;
                result = root;
                return true;
            }
            catch (FormatException) { return false; }
        }

        private void Space()
        {
            while (i < text.Length)
            {
                char c = text[i];
                if (c != ' ' && c != '\n' && c != '\r' && c != '\t') return;
                i++;
            }
        }

        private bool Take(char c)
        {
            if (i == text.Length || text[i] != c) return false;
            i++;
            return true;
        }

        private object Value(int depth)
        {
            Space();
            if (i == text.Length || depth >= 64) throw new FormatException();
            switch (text[i])
            {
                case '{':
                    i++;
                    var map = new Dictionary<string, object>(StringComparer.Ordinal);
                    Space();
                    if (Take('}')) return map;
                    do
                    {
                        Space();
                        string key = Quoted();
                        Space();
                        if (key == "__type" || !Take(':') || map.ContainsKey(key)) throw new FormatException();
                        map.Add(key, Value(depth + 1));
                        Space();
                    } while (Take(','));
                    if (!Take('}')) throw new FormatException();
                    return map;
                case '[':
                    i++;
                    var items = new List<object>();
                    Space();
                    if (!Take(']'))
                    {
                        do
                        {
                            items.Add(Value(depth + 1));
                            Space();
                        } while (Take(','));
                        if (!Take(']')) throw new FormatException();
                    }
                    return items.ToArray();
                case '"': return Quoted();
                case 't': Literal("true"); return Yes;
                case 'f': Literal("false"); return No;
                case 'n': Literal("null"); return null;
                default: return Number();
            }
        }

        private void Literal(string word)
        {
            if (text.Length - i < word.Length || String.CompareOrdinal(text, i, word, 0, word.Length) != 0)
                throw new FormatException();
            i += word.Length;
        }

        private string Quoted()
        {
            if (!Take('"')) throw new FormatException();
            int start = i;
            while (i < text.Length)
            {
                char c = text[i++];
                if (c == '"') return text.Substring(start, i-start-1);
                if (c < ' ') break;
            }
            throw new FormatException();
        }

        private void Digits()
        {
            int start = i;
            while (i < text.Length && text[i] >= '0' && text[i] <= '9') i++;
            if (i == start) throw new FormatException();
        }

        private object Number()
        {
            int start = i;
            Take('-');
            if (!Take('0')) Digits();
            bool point = Take('.');
            if (point) Digits();
            bool exponent = Take('e') || Take('E');
            if (exponent)
            {
                if (!Take('-')) Take('+');
                Digits();
            }
            if (i - start > 64) throw new FormatException();
            string token = text.Substring(start, i-start);
            var locale = CultureInfo.InvariantCulture;
            if (!exponent)
            {
                int small;
                long large;
                decimal precise;
                if (!point && Int32.TryParse(token, NumberStyles.Integer, locale, out small)) return small;
                if (!point && Int64.TryParse(token, NumberStyles.Integer, locale, out large)) return large;
                if (Decimal.TryParse(token, NumberStyles.Number, locale, out precise)) return precise;
            }
            double real;
            if (!Double.TryParse(token, NumberStyles.Float, locale, out real) || Double.IsInfinity(real))
                throw new FormatException();
            return real;
        }
    }
}
