using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>
    /// The gear you pick for a villager in the villager panel. Each slot is Auto (they pick the best, as before)
    /// or one item: whenever that item is in their pack (and not broken) they wear or hold it. A chosen weapon wins over
    /// their fighting role's pick, except while they hold a work tool. A chosen shield isn't used with a two-handed weapon.
    /// Kept on the villager as prefab names, so it still works after the item is repaired, swapped for a better copy of
    /// the same item, or they come back after dying.
    /// </summary>
    internal static class GearLocks
    {
        // Trinket, Ring and Belt, our own slots (see GearSlots).
        public enum Slot { Weapon = 0, Shield = 1, Helmet = 2, Chest = 3, Legs = 4, Cape = 5, Utility = 6, Trinket = 7, Ring = 8, Belt = 9 }
        public const int Count = 10;
        public static readonly string[] Names = { "Weapon", "Shield", "Helmet", "Chest", "Legs", "Cape", "Utility", "Trinket", "Ring", "Belt" };
        internal const string Rpc = "VLG_SetLock";

        public static string Key(Slot s) => "vlg_lock" + (int)s;

        public static string Of(Villager v, Slot s) => v.IsValid ? v.Zdo.GetString(Key(s), "") : "";

        public static bool Fits(Slot s, ItemDrop.ItemData it)
        {
            if (it == null) return false;
            var t = it.m_shared.m_itemType;
            switch (s)
            {
                case Slot.Weapon:
                    return t == ItemDrop.ItemData.ItemType.OneHandedWeapon || t == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                        || t == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft || t == ItemDrop.ItemData.ItemType.Bow;
                case Slot.Shield: return t == ItemDrop.ItemData.ItemType.Shield;
                case Slot.Helmet: return t == ItemDrop.ItemData.ItemType.Helmet;
                case Slot.Chest: return t == ItemDrop.ItemData.ItemType.Chest;
                case Slot.Legs: return t == ItemDrop.ItemData.ItemType.Legs;
                case Slot.Cape: return t == ItemDrop.ItemData.ItemType.Shoulder;
                case Slot.Utility: return t == ItemDrop.ItemData.ItemType.Utility;
                case Slot.Trinket: return GearSlots.KindOf(it) == GearSlots.Kind.Trinket;
                case Slot.Ring: return GearSlots.KindOf(it) == GearSlots.Kind.Ring;
                case Slot.Belt: return GearSlots.KindOf(it) == GearSlots.Kind.Belt;
            }
            return false;
        }

        /// <summary>The choices for a slot: "" (Auto) then each kind of item in their pack that fits, by name.</summary>
        public static List<string> Options(Villager v, Slot s)
        {
            var list = new List<string> { "" };
            if (!v.IsValid) return list;
            Inventory inv = v.Pack;
            if (inv == null) return list;
            list.AddRange(inv.GetAllItems().Where(it => Fits(s, it)).Select(it => ItemUtil.PrefabName(it)).Distinct()
                .OrderBy(p => UiKit.ItemName(p)));
            string cur = Of(v, s);
            if (cur.Length > 0 && !list.Contains(cur)) list.Add(cur); // chosen, but not in the pack right now
            return list;
        }

        /// <summary>The item to use for a chosen slot: the best copy in the pack that isn't broken.</summary>
        private static ItemDrop.ItemData Pick(Villager v, Slot s)
        {
            string want = Of(v, s);
            if (want.Length == 0) return null;
            return v.Pack.GetAllItems()
                .Where(it => ItemUtil.PrefabName(it) == want && Fits(s, it) && !(it.m_shared.m_useDurability && it.m_durability <= 0f))
                .OrderByDescending(it => it.m_quality).ThenByDescending(it => it.m_durability).FirstOrDefault();
        }

        /// <summary>The chosen weapon, if any and in the pack. True when it's now in their hand.</summary>
        public static bool ApplyWeapon(Villager v)
        {
            if (!v.PackReady || v.HoldingJobTool) return false;
            ItemDrop.ItemData it = Pick(v, Slot.Weapon);
            if (it == null) return false;
            // a picked bow or crossbow with no arrows or bolts in the pack isn't put in hand: the fight code would
            // take it off again at once, and dressing (on every pack change) put it back, 24 times in one fight.
            if (Villager.NeedsAmmo(it) && CombatRole.AmmoFor(v.Pack.GetAllItems(), it) == null) return false;
            Humanoid h = v.m_humanoid;
            if (!h.IsItemEquiped(it)) h.EquipItem(it, false);
            return h.IsItemEquiped(it);
        }

        /// <summary>After their own pick (EquipBest): puts on whatever you chose.</summary>
        public static void Apply(Villager v)
        {
            if (!v.PackReady) return;
            Humanoid h = v.m_humanoid;
            ApplyWeapon(v);
            for (int i = 1; i < Count; i++)
            {
                var s = (Slot)i;
                ItemDrop.ItemData it = Pick(v, s);
                if (it == null) continue;
                if (s >= Slot.Trinket) { v.WearExtra(ExtraOf(s), it); continue; } // our own slots
                if (h.IsItemEquiped(it)) continue;
                if (s == Slot.Shield && (TwoHanded(h.m_rightItem) || TwoHanded(h.m_leftItem))) continue;
                h.EquipItem(it, false);
            }
        }

        /// <summary>Takes both hands. A bow (and the game's left-handed two-handers) is held in the left hand, where the shield
        /// would push it out.</summary>
        private static bool TwoHanded(ItemDrop.ItemData it) =>
            it != null && (it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                           || it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft
                           || it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow);

        public static GearSlots.Extra ExtraOf(Slot s) =>
            s == Slot.Ring ? GearSlots.Extra.Ring : s == Slot.Belt ? GearSlots.Extra.Belt : GearSlots.Extra.Trinket;

        /// <summary>The lock that a gear cell sets, or -1 (ammo has none).</summary>
        public static int ForCell(int cell, ItemDrop.ItemData it)
        {
            switch (cell)
            {
                case GearSlots.Right: return (int)Slot.Weapon;
                case GearSlots.Left: return it != null && it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield ? (int)Slot.Shield : (int)Slot.Weapon;
                case GearSlots.Helmet: return (int)Slot.Helmet;
                case GearSlots.Chest: return (int)Slot.Chest;
                case GearSlots.Legs: return (int)Slot.Legs;
                case GearSlots.Back: return (int)Slot.Cape;
                case GearSlots.Utility: return (int)Slot.Utility;
                case GearSlots.Trinket: return (int)Slot.Trinket;
                case GearSlots.Ring: return (int)Slot.Ring;
                case GearSlots.Belt: return (int)Slot.Belt;
            }
            return -1;
        }

        /// <summary>Only the villager's owner, through the PC that runs them.</summary>
        public static bool Set(Player p, Villager v, Slot s, string prefab)
        {
            if (p == null || v == null || !v.IsMine(p) || v.CurrentMode == Villager.Mode.Wild) return false;
            v.SendLock((int)s, prefab ?? "");
            return true;
        }
    }
}
