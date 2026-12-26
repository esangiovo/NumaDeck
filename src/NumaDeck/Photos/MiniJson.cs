using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Minimal JSON reader, enough for the GitHub and Wikimedia answers and for the translations.
    /// </summary>
    internal static class MiniJson
    {
        /// <summary>
        /// Reads the value at position i: Dictionary, List, string, double, bool or null. Moves i past it.
        /// </summary>
        public static object Parse(string s, ref int i)
        {
            SkipSpaces(s, ref i);
            if (i >= s.Length)
                return null;
            switch (s[i])
            {
                case '{':
                    return ParseObject(s, ref i);
                case '[':
                    return ParseList(s, ref i);
                case '"':
                    return ParseString(s, ref i);
                default:
                    return ParseWord(s, ref i);
            }
        }

        private static Dictionary<string, object> ParseObject(string s, ref int i)
        {
            var result = new Dictionary<string, object>();
            i++;
            while (HasMore(s, ref i, '}'))
            {
                if (s[i] != '"')
                    throw Unexpected();
                string key = ParseString(s, ref i);
                SkipSpaces(s, ref i);
                if (i >= s.Length || s[i] != ':')
                    throw Unexpected();
                i++;
                result[key] = Parse(s, ref i);
            }

            return result;
        }

        private static List<object> ParseList(string s, ref int i)
        {
            var result = new List<object>();
            i++;
            while (HasMore(s, ref i, ']'))
                result.Add(Parse(s, ref i));
            return result;
        }

        /// <summary>Skips spaces and commas. False at the closing character, which is also skipped.</summary>
        private static bool HasMore(string s, ref int i, char closing)
        {
            while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == ','))
                i++;
            if (i >= s.Length)
                throw Unexpected();
            if (s[i] != closing)
                return true;
            i++;
            return false;
        }

        private static string ParseString(string s, ref int i)
        {
            var result = new StringBuilder();
            for (i++; i < s.Length; i++)
            {
                if (s[i] == '"')
                {
                    i++;
                    return result.ToString();
                }

                if (s[i] != '\\')
                {
                    result.Append(s[i]);
                    continue;
                }

                i++;
                if (i < s.Length)
                    result.Append(ParseEscape(s, ref i));
            }

            throw Unexpected();
        }

        private static char ParseEscape(string s, ref int i)
        {
            switch (s[i])
            {
                case 'n':
                    return '\n';
                case 't':
                    return '\t';
                case 'r':
                    return '\r';
                case 'b':
                case 'f':
                    return ' ';
                case 'u':
                    ushort code;
                    if (i + 4 >= s.Length
                        || !ushort.TryParse(s.Substring(i + 1, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code))
                        throw Unexpected();
                    i += 4;
                    return (char)code;
                default:
                    return s[i];
            }
        }

        /// <summary>true, false, null or a number.</summary>
        private static object ParseWord(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && ",]} \r\n\t".IndexOf(s[i]) < 0)
                i++;
            string word = s.Substring(start, i - start);
            double number;
            if (word == "true")
                return true;
            if (word == "false")
                return false;
            if (word == "null")
                return null;
            if (double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                return number;
            throw Unexpected();
        }

        private static FormatException Unexpected() => new FormatException(T("unexpected answer from the site"));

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
