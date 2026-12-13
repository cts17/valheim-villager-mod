using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>
    /// 0.79.0: which version of a requested tool or piece of armor the Blacksmith makes (a Flint axe or a Bronze axe).
    /// Chosen per villager and request on the Requests tab ("Make:" button). Left on "best the chests can pay for",
    /// the Blacksmith makes the best one whose materials are in the settlement's chests, as before. With a version
    /// chosen, it makes that one, waits for its materials rather than make another, and only that version in the
    /// chests fills the request.
    /// </summary>
    internal static class GearChoice
    {
        public const string Rpc = "VLG_SetMake";

        private static int Key(string what) => ("vlg_make:" + what).GetStableHashCode();

        public static bool Choosable(string what) =>
            what == "tool:axe" || what == "tool:pickaxe" || (what != null && what.StartsWith("armor:"));

        /// <summary>The chosen item prefab, or "" for the best the chests can pay for.</summary>
        public static string Of(Villager v, string what) => v != null && v.IsValid && Choosable(what) ? v.Zdo.GetString(Key(what), "") : "";

        public static void RPC_Set(Villager v, string what, string prefab)
        {
            if (!v.IsRunHere || !Choosable(what)) return;
            v.Zdo.Set(Key(what), prefab ?? "");
        }

        public static bool Fits(string what, ItemDrop.ItemData.SharedData sh)
        {
            if (sh == null) return false;
            if (what == "tool:axe") return sh.m_skillType == Skills.SkillType.Axes;
            if (what == "tool:pickaxe") return sh.m_skillType == Skills.SkillType.Pickaxes;
            if (what.StartsWith("armor:") && System.Enum.TryParse(what.Substring(6), out ItemDrop.ItemData.ItemType t)) return sh.m_itemType == t;
            return false;
        }

        /// <summary>The versions the villager's owner knows how to make, weakest first.</summary>
        public static List<Recipe> Options(Villager v, string what)
        {
            var list = new List<Recipe>();
            if (ObjectDB.instance == null || v == null) return list;
            var seen = new HashSet<string>();
            foreach (Recipe r in ObjectDB.instance.m_recipes)
            {
                if (!r || !r.m_enabled || !r.m_item || !r.m_craftingStation) continue;
                if (!Fits(what, r.m_item.m_itemData.m_shared) || !KnownRecipes.Knows(v.OwnerId, r)) continue;
                if (seen.Add(r.m_item.gameObject.name)) list.Add(r);
            }
            return list.OrderBy(r => what.StartsWith("armor:") ? r.m_item.m_itemData.m_shared.m_armor : r.m_item.m_itemData.m_shared.m_toolTier)
                .ThenBy(r => r.m_minStationLevel).ToList();
        }

        /// <summary>The next choice after the current one: best, then each version, then best again.</summary>
        public static string Next(Villager v, string what)
        {
            List<Recipe> opts = Options(v, what);
            string now = Of(v, what);
            if (opts.Count == 0) return "";
            if (now == "") return opts[0].m_item.gameObject.name;
            int i = opts.FindIndex(r => r.m_item.gameObject.name == now);
            return i < 0 || i + 1 >= opts.Count ? "" : opts[i + 1].m_item.gameObject.name;
        }

        public static string Label(Villager v, string what)
        {
            string c = Of(v, what);
            return c == "" ? "Make: best in stock" : "Make: " + UiKit.ItemName(c);
        }

        /// <summary>The recipe for the chosen version, or null when none is chosen (or it's no longer known).</summary>
        public static Recipe Chosen(Villager v, string what)
        {
            string c = Of(v, what);
            if (c == "") return null;
            Recipe r = CraftUtil.RecipeFor(c);
            return r != null && KnownRecipes.Knows(v.OwnerId, r) ? r : null;
        }
    }
}
