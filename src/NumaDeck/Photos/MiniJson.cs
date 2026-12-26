using System;
using System.Collections.Generic;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Minimal JSON reader, enough for the GitHub and Wikimedia answers and for the translations.
    /// </summary>
    internal static class MiniJson
    {
        public static object Parse(string s, ref int i)
        {
            SkipSpaces(s, ref i);
            if (i >= s.Length)
                return null;
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++;
                for (;;)
                {
                    SkipSpaces(s, ref i);
                    if (i >= s.Length)
                        return d;
                    if (s[i] == '}')
                    {
                        i++;
                        return d;
                    }

                    if (s[i] == ',')
                    {
                        i++;
                        continue;
                    }

                    var k = Parse(s, ref i) as string;
                    SkipSpaces(s, ref i);
                    if (k == null || i >= s.Length || s[i] != ':')
                        throw new FormatException(T("unexpected answer from the site"));
                    i++;
                    d[k] = Parse(s, ref i);
                }
            }

            if (c == '[')
            {
                var l = new List<object>();
                i++;
                for (;;)
                {
                    SkipSpaces(s, ref i);
                    if (i >= s.Length)
                        return l;
                    if (s[i] == ']')
                    {
                        i++;
                        return l;
                    }

                    if (s[i] == ',')
                    {
                        i++;
                        continue;
                    }

                    int previousIndex = i;
                    l.Add(Parse(s, ref i));
                    if (i == previousIndex)
                        throw new FormatException(T("unexpected answer from the site"));
                }
            }

            if (c == '"')
            {
                var b = new StringBuilder();
                i++;
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length)
                    {
                        i++;
                        char e = s[i];
                        if (e == 'u' && i + 4 < s.Length)
                        {
                            b.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16));
                            i += 4;
                        }
                        else
                            b.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e == 'b' || e == 'f' ? ' ' : e);
                    }
                    else
                        b.Append(s[i]);
                    i++;
                }

                i++;
                return b.ToString();
            }

            int z = i;
            while (i < s.Length && ",]} \r\n\t".IndexOf(s[i]) < 0)
                i++;
            string v = s.Substring(z, i - z);
            double x;
            if (v == "true")
                return true;
            if (v == "false")
                return false;
            if (v == "null")
                return null;
            if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x))
                return x;
            throw new FormatException(T("unexpected answer from the site"));
        }

        private static void SkipSpaces(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i]))
                i++;
        }

        public static object Get(object o, params string[] k)
        {
            foreach (var x in k)
            {
                var d = o as Dictionary<string, object>;
                if (d == null || !d.TryGetValue(x, out o))
                    return null;
            }

            return o;
        }

        public static double ToNumber(object o) => o is double ? (double)o : 0;
    }
}
