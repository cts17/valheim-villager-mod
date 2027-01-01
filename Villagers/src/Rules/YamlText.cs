using System;

namespace Villagers
{
    /// <summary>The parts of reading a settings file's line that need nothing of the game (see YamlLines).</summary>
    internal static class YamlText
    {
        /// <summary>
        /// Where a comment starts, or -1: a '#' at the start or after a space, but not a #rrggbb colour (the looks
        /// file's colours are written that way, and were cut off as comments).
        /// </summary>
        public static int CommentAt(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '#') continue;
                if (i > 0 && !char.IsWhiteSpace(s[i - 1])) continue; // inside a word
                int n = 0;
                while (i + 1 + n < s.Length && Uri.IsHexDigit(s[i + 1 + n])) n++;
                int end = i + 1 + n;
                if (n == 6 && (end == s.Length || char.IsWhiteSpace(s[end]))) continue; // #rrggbb
                return i;
            }
            return -1;
        }

        public static string Unquote(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length >= 2 && ((s[0] == '"' && s[s.Length - 1] == '"') || (s[0] == '\'' && s[s.Length - 1] == '\'')))
                s = s.Substring(1, s.Length - 2);
            return s.Trim();
        }

        /// <summary>One line taken apart: false for an empty line, a comment, or one that isn't "key: value".</summary>
        public static bool Split(string raw, out int indent, out string key, out string value)
        {
            indent = 0; key = value = "";
            raw = (raw ?? "").Replace("\r", "").Replace("\t", "  ");
            int hash = CommentAt(raw);
            if (hash >= 0) raw = raw.Substring(0, hash);
            string body = raw.Trim();
            int colon = body.IndexOf(':');
            if (colon <= 0 || body[0] == '-' || body[0] == '{') return false;
            indent = raw.Length - raw.TrimStart(' ').Length;
            key = Unquote(body.Substring(0, colon));
            value = Unquote(body.Substring(colon + 1));
            return true;
        }
    }
}
