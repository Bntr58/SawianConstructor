using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json.Linq;

namespace CustomCharacters
{
    /// <summary>
    /// Читает ru.json / en.json. Помимо обычного JSON понимает списки реплик в фигурных скобках:
    ///   "eatGood": { "Вкусно!", "Ещё бы!" }
    /// Пустые скобки (или только комментарий внутри) = реплик нет, говорит база.
    /// Разрешены комментарии // и /* */ и лишняя запятая в конце.
    /// </summary>
    internal static class LangReader
    {
        public static CharacterLang Parse(string text)
        {
            JObject j = JObject.Parse(BraceListsToArrays(text));
            var lang = new CharacterLang
            {
                name = (string)j["name"],
                desc = (string)j["desc"],
                quirks = (string)j["quirks"],
            };
            if (j["skills"] is JObject sk)
            {
                foreach (var p in sk.Properties())
                    if (p.Value.Type == JTokenType.String) lang.skills[p.Name] = (string)p.Value;
            }
            if (j["lines"] is JObject lines)
            {
                foreach (var p in lines.Properties())
                {
                    var list = new List<string>();
                    if (p.Value is JArray arr)
                    {
                        foreach (var t in arr)
                            if (t.Type == JTokenType.String) list.Add((string)t);
                    }
                    else if (p.Value.Type == JTokenType.String)
                    {
                        list.Add((string)p.Value);
                    }
                    if (list.Count > 0) lang.lines[p.Name] = list;
                }
            }
            return lang;
        }

        /// <summary>
        /// { "a", "b" } -> [ "a", "b" ]. Скобка считается списком, если сразу после неё идёт строка,
        /// а за строкой — запятая или закрывающая скобка (а не двоеточие, как у объекта).
        /// Заодно убирает висячую запятую перед } и ].
        /// </summary>
        public static string BraceListsToArrays(string s)
        {
            var sb = new StringBuilder(s.Length);
            var stack = new Stack<bool>(); // true = эта { стала [
            int lastSignificant = -1;      // индекс в sb последнего значимого символа (не пробел, не комментарий)
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '"')
                {
                    int end = SkipString(s, i);
                    sb.Append(s, i, end - i);
                    lastSignificant = sb.Length - 1;
                    i = end;
                    continue;
                }
                if (c == '/' && i + 1 < s.Length && (s[i + 1] == '/' || s[i + 1] == '*'))
                {
                    int end = SkipComment(s, i);
                    sb.Append(s, i, end - i);
                    i = end;
                    continue;
                }
                if (c == '{')
                {
                    bool isList = LooksLikeList(s, i + 1);
                    stack.Push(isList);
                    sb.Append(isList ? '[' : '{');
                    lastSignificant = sb.Length - 1;
                    i++;
                    continue;
                }
                if (c == '}' || c == ']')
                {
                    if (lastSignificant >= 0 && sb[lastSignificant] == ',') sb[lastSignificant] = ' ';
                    char close = c;
                    if (c == '}' && stack.Count > 0) close = stack.Pop() ? ']' : '}';
                    sb.Append(close);
                    lastSignificant = sb.Length - 1;
                    i++;
                    continue;
                }
                if (c == '[')
                {
                    stack.Push(false);
                    sb.Append(c);
                    lastSignificant = sb.Length - 1;
                    i++;
                    continue;
                }
                sb.Append(c);
                if (!char.IsWhiteSpace(c)) lastSignificant = sb.Length - 1;
                i++;
            }
            return sb.ToString();
        }

        private static bool LooksLikeList(string s, int i)
        {
            i = SkipSpaceAndComments(s, i);
            if (i >= s.Length || s[i] != '"') return false;
            i = SkipString(s, i);
            i = SkipSpaceAndComments(s, i);
            return i < s.Length && (s[i] == ',' || s[i] == '}');
        }

        private static int SkipSpaceAndComments(string s, int i)
        {
            while (i < s.Length)
            {
                if (char.IsWhiteSpace(s[i])) { i++; continue; }
                if (s[i] == '/' && i + 1 < s.Length && (s[i + 1] == '/' || s[i + 1] == '*')) { i = SkipComment(s, i); continue; }
                break;
            }
            return i;
        }

        private static int SkipString(string s, int i)
        {
            i++; // открывающая "
            while (i < s.Length)
            {
                if (s[i] == '\\') { i += 2; continue; }
                if (s[i] == '"') return i + 1;
                i++;
            }
            return i;
        }

        private static int SkipComment(string s, int i)
        {
            if (s[i + 1] == '/')
            {
                int nl = s.IndexOf('\n', i);
                return nl < 0 ? s.Length : nl;
            }
            int end = s.IndexOf("*/", i + 2, System.StringComparison.Ordinal);
            return end < 0 ? s.Length : end + 2;
        }
    }
}
