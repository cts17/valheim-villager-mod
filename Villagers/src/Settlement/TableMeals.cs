using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Meals from the menu only, a switch on the Tavern's sign. The cook sets the dining tables with what's ticked on the Tavern
    /// menu, and workers at home eat from the tables, not from their packs, their own chests or the settlement's. Without a
    /// dining table the switch does nothing, so nobody starves for want of furniture. Off until a player turns it on.
    /// </summary>
    internal static class TableMeals
    {
        /// <summary>A Tavern here has the switch on.</summary>
        public static bool Chosen(Settlement s)
        {
            if (s == null) return false;
            foreach (RoleSign sign in s.Signs)
                if (sign && sign.CurrentRole == RoleSign.Role.Tavern && sign.MenuOnly) return true;
            return false;
        }

        /// <summary>It's on, and there's a table to eat from.</summary>
        public static bool On(Settlement s, Vector3 center, float radius) => Chosen(s) && DiningTable.Any(s, center, radius);

        /// <summary>Whether this villager eats only from the tables now.</summary>
        public static bool For(Villager v)
        {
            if (v == null || !v.IsValid || v.CurrentMode != Villager.Mode.Work || !v.HasHome) return false;
            Settlement s = Settlement.For(v.Center, v.Radius);
            return Chosen(s) && MealRules.TableOnly(true, DiningTable.Any(s, v.Center, v.Radius), true, !Expedition.IsAway(v) && s.Contains(v.transform.position));
        }

        /// <summary>What may be eaten here while it's on.</summary>
        public static Func<ItemDrop.ItemData, bool> Menu(Settlement s)
        {
            Dictionary<string, int> menu = KeepLists.SignList(s, RoleSign.Role.Tavern);
            return it => MealRules.OnMenu(menu.Keys, ItemUtil.PrefabName(it));
        }

        /// <summary>The same, or null while it's off: any food will do.</summary>
        public static Func<ItemDrop.ItemData, bool> MenuIfOn(Settlement s, Vector3 center, float radius) => On(s, center, radius) ? Menu(s) : null;

        /// <summary>The switch, from a Tavern's window: every Tavern of the settlement gets it.</summary>
        public static bool Set(RoleSign sign, bool on)
        {
            if (sign == null || !sign.SetMenuOnly(on)) return false;
            foreach (RoleSign other in PlaceOf(sign).Signs)
                if (other && other != sign && other.CurrentRole == RoleSign.Role.Tavern) other.SetMenuOnly(on);
            return true;
        }

        /// <summary>The settlement a sign stands in, as its workers see it (round the stone, not round the sign).</summary>
        public static Settlement PlaceOf(RoleSign sign)
        {
            Vector3 at = sign.transform.position;
            SettlementBanner b = SettlementBanner.FindCovering(at);
            return b != null ? Settlement.For(b.transform.position, b.Range) : Settlement.For(at, SettlementBanner.RangeAt(at));
        }
    }
}
