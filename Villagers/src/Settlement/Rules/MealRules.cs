using System.Collections.Generic;

namespace Villagers
{
    /// <summary>What a settlement that serves only its Tavern menu lets its workers eat. No game is in here, so the tests can run it.</summary>
    internal static class MealRules
    {
        /// <summary>A food the cook may set out and workers may eat: anything ticked on the menu, or everything while nothing is.</summary>
        public static bool OnMenu(ICollection<string> menu, string prefab) => menu == null || menu.Count == 0 || menu.Contains(prefab);

        /// <summary>Food in their own pack. With meals from the table only, just what a player put in a quick slot.</summary>
        public static bool FromPack(bool tableOnly, bool quickSlot) => !tableOnly || quickSlot;

        /// <summary>
        /// Whether the rule counts for a villager now: it's on, there's a table to eat from, and they work here and are at home.
        /// Companions and workers out at a camp eat what they carry.
        /// </summary>
        public static bool TableOnly(bool on, bool table, bool works, bool atHome) => on && table && works && atHome;
    }
}
