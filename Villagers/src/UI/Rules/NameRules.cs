// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System.Text;

namespace Villagers
{
    /// <summary>What a villager may be called.</summary>
    internal static class NameRules
    {
        public const int MaxLength = 24;

        /// <summary>
        /// The name as it's kept: one line, single spaces, none of the marks lists and coloured text use. "" when nothing is left.
        /// An emoji is two characters: both are kept or neither, for half of one isn't text, and can't be saved.
        /// </summary>
        public static string Clean(string typed)
        {
            var sb = new StringBuilder();
            string t = typed ?? "";
            for (int i = 0; i < t.Length; i++)
            {
                char c = t[i];
                if (char.IsSurrogate(c))
                {
                    if (i + 1 < t.Length && char.IsSurrogatePair(c, t[i + 1])) sb.Append(c).Append(t[++i]);
                    continue; // half of one, cut off by the box it was typed in
                }
                if (char.IsControl(c) || char.IsWhiteSpace(c))
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                    continue;
                }
                if ("|~;<>$".IndexOf(c) >= 0) continue;
                sb.Append(c);
            }
            string s = sb.ToString().Trim();
            if (s.Length <= MaxLength) return s;
            return s.Substring(0, char.IsHighSurrogate(s[MaxLength - 1]) ? MaxLength - 1 : MaxLength).Trim();
        }
    }
}
