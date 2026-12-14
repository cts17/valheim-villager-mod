using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// 0.98.1: item and piece names ("$item_wood") translated once and remembered. Status lines name items on every
    /// work step; asking the game to translate each time made new text for nothing. Anything else passes straight
    /// to the game. Forgotten on leaving a world (the language may change in the menu).
    /// </summary>
    internal static class Loc
    {
        private static readonly Dictionary<string, string> s_names = new Dictionary<string, string>();

        public static string Of(string token)
        {
            if (string.IsNullOrEmpty(token) || Localization.instance == null) return token ?? "";
            if (token[0] != '$' || token.Length > 64 || token.IndexOf(' ') >= 0) return Localization.instance.Localize(token);
            if (s_names.TryGetValue(token, out string s)) return s;
            if (s_names.Count > 2000) s_names.Clear();
            return s_names[token] = Localization.instance.Localize(token);
        }

        internal static void ResetWorld() => s_names.Clear();
    }
}
