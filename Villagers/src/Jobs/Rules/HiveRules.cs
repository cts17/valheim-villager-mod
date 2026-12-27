// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
namespace Villagers
{
    /// <summary>When a beehive or birds' nest is worth the walk.</summary>
    internal static class HiveRules
    {
        /// <summary>Half full or more, so they don't come back for every drop.</summary>
        public static bool Ready(int level, int max) => level > 0 && level * 2 >= max;
    }
}
