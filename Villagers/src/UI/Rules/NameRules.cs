// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System.Text;

namespace Villagers
{
    /// <summary>What a villager may be called.</summary>
    internal static class NameRules
    {
        public const int MaxLength = 24;

        /// <summary>The name as it's kept: one line, single spaces, none of the marks lists and coloured text use. "" when nothing is left.</summary>
        public static string Clean(string typed)
        {
            var sb = new StringBuilder();
            foreach (char c in typed ?? "")
            {
                if (char.IsControl(c) || char.IsWhiteSpace(c))
                {
                    if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                    continue;
                }
                if ("|~;<>$".IndexOf(c) >= 0) continue;
                sb.Append(c);
            }
            string s = sb.ToString().Trim();
            return s.Length <= MaxLength ? s : s.Substring(0, MaxLength).Trim();
        }
    }
}
