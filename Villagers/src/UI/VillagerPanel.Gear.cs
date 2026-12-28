using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // The Gear tab: what they wear in each place, theirs to choose or yours.
    internal partial class VillagerPanel
    {
        private static readonly string[] s_emptyIcons =
        {
            "SwordBronze|AxeStone", "ShieldWood", "HelmetLeather", "ArmorLeatherChest", "ArmorLeatherLegs", "CapeDeerHide", "Wishbone|BeltStrength",
            "TrinketBronzeStamina|Amber", "Ruby|Amber", "BeltStrength|LeatherScraps"
        };

        private static readonly string[] s_places = { "Weapon", "Shield", "Helmet", "Chest", "Legs", "Back", "Utility", "Trinket", "Ring", "Belt" };

        private void GearTab(Page page)
        {
            Villager v = m_v;
            var ids = new List<string>();
            for (int i = 0; i < GearLocks.Count; i++) ids.Add("g" + i);
            ids.Add("looks");
            Settle("g" + (int)GearLocks.Slot.Chest, "g0", "g1", "g2", "g4", "g5", "g6", "g7", "g8", "g9", "looks");

            int[] order = { 2, 3, 4, 5, 0, 1, 6, 7, 8, 9 };
            page.Left.Cap("Wearing");
            foreach (int i in order)
            {
                var s = (GearLocks.Slot)i;
                string chosen = GearLocks.Of(v, s);
                ItemDrop.ItemData worn = Worn(v, s);
                bool missing = chosen.Length > 0 && (worn == null || ItemUtil.PrefabName(worn) != chosen);
                string right = chosen.Length == 0 ? worn == null ? "None" : "Auto" : missing ? "Missing" : "Yours";
                Line(page, "g" + i, worn != null ? worn.GetIcon() : VillagerIcons.Find(s_emptyIcons[i]), s_places[i], right, missing ? KitLook.Bad : chosen.Length > 0 ? KitLook.Needs : (Color?)null, "Auto wears the best. A lost piece is replaced");
            }
            page.Left.Cap("Looks");
            Line(page, "looks", "HelmetHat5|ArmorTunic4|CapeLinen", "Looks", "", null, "Outfit, dye, hair, skin. Armor is unchanged");

            Parts b = page.Body;
            string pick = s_pick[3];
            if (pick == "looks")
            {
                b.Head(VillagerIcons.Find("HelmetHat5|ArmorTunic4|CapeLinen"), "Looks");
                page.Foot.Big("Looks", () => Away(() => LooksWindow.Open(v)));
                return;
            }
            GearBody(page, (GearLocks.Slot)(pick[1] - '0'));
        }

        private void GearBody(Page page, GearLocks.Slot s)
        {
            Villager v = m_v;
            Parts b = page.Body;
            int i = (int)s;
            string chosen = GearLocks.Of(v, s);
            ItemDrop.ItemData worn = Worn(v, s);
            string wornIs = worn != null ? ItemUtil.PrefabName(worn) : "";
            b.Head(worn != null ? worn.GetIcon() : VillagerIcons.Find(s_emptyIcons[i]), s_places[i], worn != null ? EpicLootShow.NameOf(worn) : "Empty");
            Option(b, VillagerIcons.Find("piece:piece_chest_wood|piece:piece_chest"), "Auto", "Best available", chosen.Length == 0, () => GearLocks.Set(Me, v, s, ""));

            List<string> carries = GearLocks.Options(v, s).Where(x => x.Length > 0).ToList();
            Dictionary<string, int> stock = Stored(v, s);
            foreach (string prefab in carries.Concat(stock.Keys.Where(k => !carries.Contains(k))).OrderByDescending(Worth).ThenBy(UiKit.ItemName))
            {
                string it = prefab;
                bool inPack = v.PackReady && v.Pack.GetAllItems().Any(x => ItemUtil.PrefabName(x) == it);
                stock.TryGetValue(it, out int n);
                string where = it == wornIs ? "Worn" : inPack ? "In pack" : n > 0 ? $"{n} in stock" : "None";
                string says = Says(it);
                Row r = Option(b, UiKit.ItemIcon(it), UiKit.ItemName(it), "", chosen == it, () =>
                {
                    if (!GearLocks.Set(Me, v, s, it)) return;
                    if (!inPack && n > 0 && v.RequestFetch(Me, it)) Me?.Message(MessageHud.MessageType.Center, "Fetching");
                });
                r.Sub = says.Length > 0 ? $"{says}, {where}" : Sure(where);
                if (chosen == it && !inPack) r.SubColor = KitLook.Bad;
            }
            if (carries.Count == 0 && stock.Count == 0) { b.Space(4f); b.Text("None to wear"); }
            float armor = VillagerArmor.BodyArmor(v.m_humanoid);
            page.Foot.Add(new Fact { Name = "Armor", Value = armor.ToString("0") });
            if (m_beside == null) page.Foot.Small("Pack", () => Away(() =>
            {
                if (!v.OpenPackFor(Me)) Me?.Message(MessageHud.MessageType.Center, "Pack still loading");
            }));
        }

        /// <summary>What fits this place in the chests of the settlement they're in.</summary>
        private static Dictionary<string, int> Stored(Villager v, GearLocks.Slot s)
        {
            var found = new Dictionary<string, int>();
            SettlementBanner at = SettlementBanner.FindCovering(v.transform.position);
            if (at == null) return found;
            foreach (KeyValuePair<string, int> kv in Settlement.For(at.transform.position, at.Range).Stock())
                if (kv.Value > 0 && GearLocks.Fits(s, UiKit.ItemData(kv.Key))) found[kv.Key] = kv.Value;
            return found;
        }

        /// <summary>For putting the better piece first.</summary>
        private static float Worth(string prefab)
        {
            ItemDrop.ItemData it = UiKit.ItemData(prefab);
            if (it == null) return 0f;
            return it.IsWeapon() ? it.m_shared.m_damages.GetTotalDamage() : it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield ? it.m_shared.m_blockPower : it.m_shared.m_armor;
        }

        private static string Says(string prefab)
        {
            ItemDrop.ItemData it = UiKit.ItemData(prefab);
            float w = Worth(prefab);
            if (it == null || w <= 0f) return "";
            return it.IsWeapon() ? $"Damage {w:0}" : it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield ? $"Block {w:0}" : $"Armor {w:0}";
        }

        private static ItemDrop.ItemData Worn(Villager v, GearLocks.Slot s)
        {
            Humanoid h = v.m_humanoid;
            switch (s)
            {
                case GearLocks.Slot.Weapon: return h.m_rightItem ?? (h.m_leftItem != null && GearLocks.Fits(s, h.m_leftItem) ? h.m_leftItem : null);
                case GearLocks.Slot.Shield: return h.m_leftItem != null && GearLocks.Fits(s, h.m_leftItem) ? h.m_leftItem : null;
                case GearLocks.Slot.Helmet: return h.m_helmetItem;
                case GearLocks.Slot.Chest: return h.m_chestItem;
                case GearLocks.Slot.Legs: return h.m_legItem;
                case GearLocks.Slot.Cape: return h.m_shoulderItem;
                case GearLocks.Slot.Utility: return h.m_utilityItem;
                case GearLocks.Slot.Trinket: return v.ShownIn(GearSlots.Trinket);
                case GearLocks.Slot.Ring: return v.ShownIn(GearSlots.Ring);
                case GearLocks.Slot.Belt: return v.ShownIn(GearSlots.Belt);
            }
            return null;
        }
    }
}
