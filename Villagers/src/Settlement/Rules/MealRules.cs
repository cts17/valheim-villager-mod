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

        // ---------- once there's a dining table ----------
        // What's on the tables is what the player gave their people to eat. When it runs out they stop until the player sees to
        // it. Only the cook goes to the chests then, so a settlement never stops for a cook too hungry to set the tables.

        /// <summary>
        /// Whether someone counts as the settlement's cook: it's their trade, they're on a cook's shift now, or they help out as
        /// one now in a settlement where nobody else holds the job.
        /// </summary>
        public static bool IsCook(bool trade, bool onShift, bool helps, bool otherCook) => trade || onShift || (helps && !otherCook);

        /// <summary>
        /// Whether someone may eat from the settlement's chests: everyone while there's no table, and after that only the cook
        /// with nothing in them, once the tables had nothing.
        /// </summary>
        public static bool FromChests(bool table, bool cook, bool hungry) => !table || (cook && hungry);

        /// <summary>Whether a worker with nothing in them gets on with their work between looks for food: the cook, who has to fill the tables.</summary>
        public static bool WorksHungry(bool table, bool cook) => table && cook;

        /// <summary>What a hungry worker says when their last look found nothing.</summary>
        public static string HungryWhy(bool table, bool menuOnly) =>
            menuOnly ? "hungry, nothing from the menu on the dining table" : table ? "hungry, nothing I may eat on the dining table" : "hungry, no food in the chests";
    }
}
