namespace Villagers
{
    /// <summary>
    /// 0.102.5: saved-data keys with a number on the end ("item0", "slot3"), made once and kept, so reading a smelter's
    /// queue or a cooking station's slots doesn't build a new string for every slot every time.
    /// </summary>
    internal static class ZKeys
    {
        private const int Kept = 64;
        private static readonly System.Collections.Generic.Dictionary<string, string[]> s_made =
            new System.Collections.Generic.Dictionary<string, string[]>();

        public static string Numbered(string stem, int i)
        {
            if (i < 0 || i >= Kept) return stem + i;
            if (!s_made.TryGetValue(stem, out string[] keys))
            {
                keys = new string[Kept];
                s_made[stem] = keys;
            }
            return keys[i] ?? (keys[i] = stem + i);
        }
    }
}
