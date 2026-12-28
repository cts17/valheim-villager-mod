using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    // part of Villager: worn gear in its gear cells, and the trinket, ring and belt slots.
    public partial class Villager
    {
        // Our own slots (the game gives a character one utility slot). Kept by whoever runs the villager; the pack's
        // gear cells carry them across saves, games and players.
        private readonly ItemDrop.ItemData[] m_extra = new ItemDrop.ItemData[GearSlots.Extras];
        private readonly List<int> m_extraSE = new List<int>();
        private float m_adrenaline;
        private static readonly List<StatusEffect> s_wantSE = new List<StatusEffect>();
        private static readonly List<ItemDrop.ItemData> s_strays = new List<ItemDrop.ItemData>();

        internal ItemDrop.ItemData Extra(GearSlots.Extra e) => m_extra[(int)e];

        private bool WearsExtra(ItemDrop.ItemData it)
        {
            if (it == null) return false;
            for (int i = 0; i < m_extra.Length; i++) if (m_extra[i] == it) return true;
            return false;
        }

        /// <summary>Worn in any slot, the game's or ours.</summary>
        internal bool Wears(ItemDrop.ItemData it) => it != null && (m_humanoid.IsItemEquiped(it) || WearsExtra(it));

        /// <summary>What sits in a gear cell on whoever runs the villager.</summary>
        internal ItemDrop.ItemData WornIn(int cell)
        {
            Humanoid h = m_humanoid;
            switch (cell)
            {
                case GearSlots.Right: return h.m_rightItem;
                case GearSlots.Left: return h.m_leftItem;
                case GearSlots.Helmet: return h.m_helmetItem;
                case GearSlots.Chest: return h.m_chestItem;
                case GearSlots.Legs: return h.m_legItem;
                case GearSlots.Back: return h.m_shoulderItem;
                case GearSlots.Utility: return h.m_utilityItem;
                case GearSlots.Ammo: return h.m_ammoItem;
            }
            int e = cell - GearSlots.Natives;
            return e >= 0 && e < m_extra.Length ? m_extra[e] : null;
        }

        /// <summary>
        /// What shows in a gear cell on this game: the pack's gear cell where the pack is loaded here (that's what
        /// everyone sees), else what the villager wears here.
        /// </summary>
        internal ItemDrop.ItemData ShownIn(int cell)
        {
            if (HasPackLink)
            {
                if (m_packObj == null || !m_packObj.IsValid) m_packObj = Net.Find<VillagerPack>(ZdoLinks.Get(Zdo, K_Pack));
                if (m_packObj != null && m_packObj.IsValid && GearSlots.Is(m_packObj.Inventory)) return GearSlots.At(m_packObj.Inventory, cell);
            }
            return WornIn(cell);
        }

        /// <summary>This item is in their pack, worn or not, whichever game runs them.</summary>
        internal bool HasInPack(string prefab)
        {
            Inventory inv = PackToRead;
            if (inv == null) return false;
            foreach (ItemDrop.ItemData it in inv.GetAllItems()) if (ItemUtil.PrefabName(it) == prefab) return true;
            return false;
        }

        /// <summary>Puts an item in (or, with null, takes it out of) one of our own slots.</summary>
        internal void WearExtra(GearSlots.Extra e, ItemDrop.ItemData it)
        {
            int i = (int)e;
            ItemDrop.ItemData old = m_extra[i];
            if (old == it) return;
            if (it != null)
            {
                for (int j = 0; j < m_extra.Length; j++) if (m_extra[j] == it) m_extra[j] = null;
                if (m_humanoid.IsItemEquiped(it)) m_humanoid.UnequipItem(it, false);
                it.m_equipped = true;
            }
            m_extra[i] = it;
            if (old != null && !Wears(old)) old.m_equipped = false;
        }

        private void ClearExtras()
        {
            for (int i = 0; i < m_extra.Length; i++)
            {
                if (m_extra[i] != null) m_extra[i].m_equipped = false;
                m_extra[i] = null;
            }
            m_extraSE.Clear();
            m_adrenaline = 0f;
        }

        /// <summary>Our slots holding something that left the pack, or that the game's own slots took.</summary>
        /// <summary>
        /// In one of the game's own slots. Not IsItemEquiped: our trinket, ring and belt items carry the equipped
        /// mark too (they sit in gear cells), and if the game's check reads that mark they looked taken every second,
        /// which dressed the villager again on every pack change.
        /// </summary>
        private bool InGameSlot(ItemDrop.ItemData it)
        {
            Humanoid h = m_humanoid;
            return it != null && (it == h.m_rightItem || it == h.m_leftItem || it == h.m_chestItem || it == h.m_legItem
                || it == h.m_helmetItem || it == h.m_shoulderItem || it == h.m_utilityItem || it == h.m_ammoItem);
        }

        /// <summary>How many places EquippedAt reads: the game's eight slots, then our trinket, ring and belt cells.</summary>
        internal int EquippedSlots => 8 + m_extra.Length;

        /// <summary>What the villager has on in one place (null for nothing); each item once. Read by EpicLootEffects.</summary>
        internal ItemDrop.ItemData EquippedAt(int i)
        {
            if (i < 8)
            {
                ItemDrop.ItemData it = Worn(i);
                return i == 1 && it != null && it == m_humanoid.m_rightItem ? null : it; // a two-handed weapon is in one hand only
            }
            ItemDrop.ItemData extra = m_extra[i - 8];
            return extra != null && !InGameSlot(extra) ? extra : null;
        }

        private bool ExtraMissing(Inventory inv)
        {
            for (int i = 0; i < m_extra.Length; i++)
                if (m_extra[i] != null && (!inv.ContainsItem(m_extra[i]) || InGameSlot(m_extra[i]))) return true;
            return false;
        }

        private void ValidateExtras(Inventory inv)
        {
            for (int i = 0; i < m_extra.Length; i++)
            {
                ItemDrop.ItemData it = m_extra[i];
                if (it == null) continue;
                if (!inv.ContainsItem(it)) m_extra[i] = null;
                else if (InGameSlot(it)) m_extra[i] = null; // the game's utility slot has it now
            }
        }

        // ---------- the gear cells ----------

        /// <summary>
        /// When the pack comes back to us (first load, or you closed it): puts on what sits in the gear cells, since the
        /// cells are what was saved and what you may have changed while it was open.
        /// </summary>
        private void RestoreWorn()
        {
            Inventory inv = Pack;
            if (!GearSlots.Is(inv)) return;
            for (int i = 0; i < m_extra.Length; i++) m_extra[i] = null;
            for (int c = 0; c < GearSlots.Cells; c++)
            {
                ItemDrop.ItemData it = GearSlots.At(inv, c);
                if (it == null || !GearSlots.FitsCell(c, it)) continue;
                if (c < GearSlots.Natives) { if (!m_humanoid.IsItemEquiped(it)) m_humanoid.EquipItem(it, false); }
                else { m_extra[c - GearSlots.Natives] = it; it.m_equipped = true; }
            }
        }

        /// <summary>
        /// Once a second while the pack is ours: what they wear moves to its gear cell, and anything else in the gear
        /// rows goes back in the pack (it was taken off). With no room in the pack, it's set down at their feet.
        /// </summary>
        internal void FileGear()
        {
            if (!PackReady || m_packObj == null) return;
            Inventory inv = Pack;
            if (!GearSlots.Is(inv)) return;
            ValidateExtras(inv);
            bool changed = false;
            for (int c = 0; c < GearSlots.Cells; c++)
            {
                ItemDrop.ItemData it = WornIn(c);
                if (it == null || !inv.ContainsItem(it)) continue;
                if (c == GearSlots.Left && it == m_humanoid.m_rightItem) continue; // one item in both hands sits on the right
                Vector2i p = GearSlots.Pos(c);
                if (it.m_gridPos.x != p.x || it.m_gridPos.y != p.y) { it.m_gridPos = p; changed = true; }
                if (!it.m_equipped) { it.m_equipped = true; changed = true; }
            }
            s_strays.Clear();
            foreach (ItemDrop.ItemData it in inv.GetAllItems())
            {
                // anything outside the grid (a pack saved when it was 8 wide) goes back in the pack too.
                bool outside = it.m_gridPos.x < 0 || it.m_gridPos.x >= inv.GetWidth() || it.m_gridPos.y < 0 || it.m_gridPos.y >= inv.GetHeight();
                if (!outside && (it.m_gridPos.y < GearSlots.PackRows || GearSlots.QuickAt(it.m_gridPos) >= 0)) continue;
                int c = outside ? -1 : GearSlots.CellAt(it.m_gridPos);
                if (c < 0 || WornIn(c) != it) s_strays.Add(it);
            }
            foreach (ItemDrop.ItemData it in s_strays)
            {
                if (!Wears(it)) it.m_equipped = false;
                Vector2i free = GearSlots.FreeInPack(inv);
                if (free.x >= 0) { it.m_gridPos = free; changed = true; continue; }
                ItemDrop.DropItem(it, it.m_stack, transform.position + transform.forward * 0.6f + Vector3.up * 0.5f, Quaternion.identity);
                inv.RemoveItem(it);
                changed = true;
            }
            s_strays.Clear();
            if (GearSlots.FileQuick(inv, QuickSlots.Of(this), QuickSlots.Max, null)) changed = true;
            m_wornKey = WornKey();
            if (changed) inv.Changed();
        }

        // ---------- choosing ----------

        /// <summary>After the armor: the game's utility slot, then trinket, ring and belt.</summary>
        private void EquipExtras(List<ItemDrop.ItemData> items)
        {
            WearExtra(GearSlots.Extra.Belt, BestOf(items, GearSlots.Kind.Belt));
            WearExtra(GearSlots.Extra.Ring, BestOf(items, GearSlots.Kind.Ring));
            WearExtra(GearSlots.Extra.Trinket, BestOf(items, GearSlots.Kind.Trinket));

            // The utility slot takes any utility item they aren't wearing in a slot of ours: a light in mist or the dark
            // (Wisplight), otherwise anything else first (a spare belt such as Megingjord), and the light when that's all.
            bool light = WantsLight();
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (it.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Utility || !Usable(it) || WearsExtra(it)) continue;
                float score = ExtraScore(it) + (GearSlots.KindOf(it) == GearSlots.Kind.Utility ? 2f : 0f);
                if (GearSlots.IsLight(it)) score += light ? 100f : -20f;
                if (best == null || score > bestScore) { best = it; bestScore = score; }
            }
            if (best != null && !m_humanoid.IsItemEquiped(best)) m_humanoid.EquipItem(best, false);
        }

        private ItemDrop.ItemData BestOf(List<ItemDrop.ItemData> items, GearSlots.Kind kind)
        {
            ItemDrop.ItemData best = null;
            float bestScore = float.MinValue;
            foreach (ItemDrop.ItemData it in items)
            {
                if (GearSlots.KindOf(it) != kind || !Usable(it) || ChosenForUtility(it)) continue;
                float score = ExtraScore(it);
                if (m_extra[(int)ExtraFor(kind)] == it) score += 0.5f; // keep what they wear on a tie
                if (best == null || score > bestScore) { best = it; bestScore = score; }
            }
            return best;
        }

        /// <summary>You chose this item for the game's utility slot, so our slots leave it alone.</summary>
        private bool ChosenForUtility(ItemDrop.ItemData it)
        {
            string chosen = GearLocks.Of(this, GearLocks.Slot.Utility);
            return chosen.Length > 0 && chosen == ItemUtil.PrefabName(it);
        }

        private static GearSlots.Extra ExtraFor(GearSlots.Kind k) =>
            k == GearSlots.Kind.Ring ? GearSlots.Extra.Ring : k == GearSlots.Kind.Belt ? GearSlots.Extra.Belt : GearSlots.Extra.Trinket;

        private static bool Usable(ItemDrop.ItemData it) => !it.m_shared.m_useDurability || it.m_durability > 0f;

        private static float ExtraScore(ItemDrop.ItemData it) =>
            (it.m_shared.m_equipStatusEffect != null || GearSlots.FullAdrenalineSE(it) != null ? 10f : 0f) + GearUtil.ArmorScore(it) + it.m_quality * 0.1f;

        /// <summary>In the Mistlands, at night, or indoors (dungeons): where a light helps.</summary>
        private bool WantsLight()
        {
            try
            {
                if (m_humanoid.InInterior()) return true;
                float day = Routine.DayFraction();
                if (day < 0.25f || day > 0.75f) return true; // the game's night
                return WorldGenerator.instance != null && WorldGenerator.instance.GetBiome(transform.position) == Heightmap.Biome.Mistlands;
            }
            catch { return false; }
        }

        // ---------- what our slots do ----------

        /// <summary>
        /// Once a second on whoever runs them: the equip effect of each item in our slots, as the game's own slots give
        /// theirs (Megingjord's carry weight, a ring's buff). A trinket's effect comes when their adrenaline fills: it
        /// builds a point a second while they fight and drains slowly after.
        /// </summary>
        private void UpkeepExtras()
        {
            // nothing in our slots and no effect of theirs to take off: nothing to do.
            if (m_extraSE.Count == 0 && m_adrenaline <= 0f)
            {
                bool any = false;
                for (int i = 0; i < m_extra.Length; i++) if (m_extra[i] != null) { any = true; break; }
                if (!any) return;
            }
            SEMan se = m_humanoid.GetSEMan();
            if (se == null) return;
            s_wantSE.Clear();
            for (int i = 0; i < m_extra.Length; i++)
            {
                StatusEffect s = m_extra[i] != null ? m_extra[i].m_shared.m_equipStatusEffect : null;
                if (s != null && !s_wantSE.Contains(s)) s_wantSE.Add(s);
            }
            for (int j = m_extraSE.Count - 1; j >= 0; j--)
            {
                int hash = m_extraSE[j];
                if (Wanted(hash)) continue;
                if (!NativeGives(hash)) se.RemoveStatusEffect(hash, true);
                m_extraSE.RemoveAt(j);
            }
            foreach (StatusEffect s in s_wantSE)
            {
                int hash = s.NameHash();
                if (se.GetStatusEffect(hash) == null) se.AddStatusEffect(s);
                if (!m_extraSE.Contains(hash)) m_extraSE.Add(hash);
            }
            s_wantSE.Clear();

            ItemDrop.ItemData trinket = m_extra[(int)GearSlots.Extra.Trinket];
            StatusEffect full = GearSlots.FullAdrenalineSE(trinket);
            if (full == null || IsDown) { m_adrenaline = 0f; return; }
            m_adrenaline = InCombat ? m_adrenaline + 1f : Mathf.Max(0f, m_adrenaline - 0.25f);
            float max = GearSlots.MaxAdrenaline(trinket);
            if (max <= 0f) max = 20f;
            if (m_adrenaline < max) return;
            m_adrenaline = 0f;
            se.AddStatusEffect(full, true);
        }

        private static bool Wanted(int hash)
        {
            foreach (StatusEffect s in s_wantSE) if (s.NameHash() == hash) return true;
            return false;
        }

        private bool NativeGives(int hash)
        {
            for (int i = 0; i < 8; i++)
            {
                ItemDrop.ItemData it = Worn(i);
                if (it != null && it.m_shared.m_equipStatusEffect != null && it.m_shared.m_equipStatusEffect.NameHash() == hash) return true;
            }
            return false;
        }
    }
}
