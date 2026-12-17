using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    // 0.106.0: part of Villager, split out of Villager.cs unchanged: the pack and gear.
    public partial class Villager
    {
        // ---------- the pack ----------

        private static readonly System.Reflection.FieldInfo s_invField = HarmonyLib.AccessTools.Field(typeof(Humanoid), "m_inventory");

        private void Hook(Inventory inv)
        {
            if (inv == null || m_hookedInv == inv) return;
            m_hookedInv = inv;
            inv.m_onChanged += () => { if (m_hookedInv == inv) { m_packDirty = true; m_fileDirty = true; } };
            // m_inventory is readonly in the game's code, so set it through reflection (fix found in the first real build of 0.2.1).
            s_invField.SetValue(m_humanoid, inv);
            m_packDirty = true;
            m_fileDirty = true;
            m_gearForce = true;
        }

        /// <summary>Once a second on whoever runs the villager: finds, makes or waits for its pack.</summary>
        private void UpdatePack()
        {
            if (!HasPackLink)
            {
                if (CurrentMode != Mode.Wild) CreatePack();
                return;
            }

            // 0.124.4: the pack loaded again (its area unloaded and came back) may have been found first by another lookup
            // (PackLoaded, ShownIn, OpenPack), which didn't hook it: the villager kept wearing and reading the old pack's
            // items, so every 10 s gear check found "old copies". Hook is a no-op for the pack already hooked.
            if (m_packObj != null && m_packObj.IsValid && m_hookedInv != m_packObj.Inventory)
            {
                if (VLog.On) VLog.Job(this, "pack", "its pack was loaded again: hooking the new one");
                Hook(m_packObj.Inventory);
            }
            if (m_packObj == null || !m_packObj.IsValid)
            {
                ZDOID id = ZdoLinks.Get(Zdo, K_Pack);
                m_packObj = Net.Find<VillagerPack>(id);
                if (m_packObj != null)
                {
                    m_packMissing = 0;
                    Hook(m_packObj.Inventory);
                }
                else if (ZDOMan.instance.GetZDO(id) == null && ++m_packMissing >= 30)
                {
                    // The pack has been gone for 30 seconds (not just loading). Make a new, empty one.
                    Plugin.Log.LogWarning($"{VName}'s pack is missing. Giving them a new, empty one.");
                    ZdoLinks.Clear(Zdo, K_Pack);
                    m_packMissing = 0;
                    return;
                }
            }

            bool ready = PackReady;
            if (ready && !m_packWasReady)
            {
                // Back in our hands (first load, or you closed it). 0.113.0: put on what sits in the gear cells, then
                // fix stale equip marks, then dress again.
                RestoreWorn();
                foreach (ItemDrop.ItemData it in Pack.GetAllItems())
                    if (it.m_equipped && !Wears(it)) it.m_equipped = false;
                m_packDirty = true;
                m_gearForce = true;
                int due = Zdo.GetInt(K_CoinsDue, 0);
                if (due > 0)
                {
                    ItemUtil.AddOrDrop(Pack, "Coins", due, transform.position); // 0.60.1: over 999 or a full pack no longer loses coins
                    Zdo.Set(K_CoinsDue, 0);
                }
                if (VLog.On) VLog.Job(this, "pack", "pack ready");
            }
            else if (!ready && m_packWasReady)
                { if (VLog.On) VLog.Job(this, "pack", m_packObj != null && m_packObj.IsOpen ? "pack opened by a player; waiting" : "pack not usable here; waiting"); }
            m_packWasReady = ready;
        }

        /// <summary>Gives a hired villager its own pack object and moves its things into it.</summary>
        private void CreatePack()
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPack.PrefabName);
            if (prefab == null) return;
            GameObject go = Instantiate(prefab, transform.position + Vector3.up, Quaternion.identity);
            VillagerPack vp = go.GetComponent<VillagerPack>();
            if (vp == null || !vp.IsValid) { Plugin.Log.LogError("The villager pack prefab is broken"); return; }
            vp.Link(this);
            ZdoLinks.Set(Zdo, K_Pack, vp.ZdoId);

            Inventory old = m_legacyPack.GetInventory();
            m_humanoid.UnequipAllItems();
            ClearExtras();
            vp.Inventory.MoveAll(old);
            m_packObj = vp;
            Hook(vp.Inventory);
            m_packWasReady = false;
            if (VLog.On) VLog.Job(this, "pack", $"got its own pack object ({vp.Inventory.NrOfItems()} stacks moved in, {old.NrOfItems()} left behind)");
        }

        /// <summary>0.114.0: true when the pack is there to open now (E opens it, with the villager's settings beside it).</summary>
        internal bool PackLoaded
        {
            get
            {
                if (!HasPackLink) return false;
                if (m_packObj == null || !m_packObj.IsValid) m_packObj = Net.Find<VillagerPack>(ZdoLinks.Get(Zdo, K_Pack));
                return m_packObj != null;
            }
        }

        /// <summary>Opens the pack for you. The server hands the pack (not the villager) to your PC while it's open.</summary>
        private bool OpenPack(Player p)
        {
            if (!HasPackLink)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} is still packing their things. Try again in a moment.");
                return true;
            }
            if (m_packObj == null || !m_packObj.IsValid)
            {
                m_packObj = Net.Find<VillagerPack>(ZdoLinks.Get(Zdo, K_Pack));
            }
            if (m_packObj == null)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName}'s pack hasn't loaded yet. Try again in a moment.");
                return true;
            }
            m_packObj.SetTitle(VName);
            return m_packObj.Container.Interact(p, false, false);
        }

        internal string PackLabel
        {
            get
            {
                if (!HasPackLink) return "built-in (not hired yet)";
                if (m_packObj == null || !m_packObj.IsValid)
                {
                    m_packObj = Net.Find<VillagerPack>(ZdoLinks.Get(Zdo, K_Pack));
                }
                if (m_packObj == null) return "not loaded here";
                return $"{(m_packObj.IsOpen ? "open" : "closed")}, run by {Net.RunnerLabel(m_packObj.Owner)}, {m_packObj.Inventory.NrOfItems()} stacks";
            }
        }

        // ---------- gear ----------

        private bool m_gearForce;
        private int m_gearSig;
        // 0.118.0: the gear check only works when something changed. m_fileDirty: the pack changed since gear was last
        // filed; m_wornKey: what they wore when it was; m_dressKey: everything the 10 s check dresses by, after the last dressing.
        private bool m_fileDirty = true;
        private int m_wornKey;
        private int m_dressKey;
        private bool m_dressKeySet;

        /// <summary>0.118.0: which items they wear right now (the game's slots and ours), by identity.</summary>
        private int WornKey()
        {
            int k = 17;
            unchecked
            {
                for (int i = 0; i < 8; i++) { ItemDrop.ItemData it = Worn(i); k = k * 31 + (it == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(it)); }
                for (int i = 0; i < m_extra.Length; i++) k = k * 31 + (m_extra[i] == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(m_extra[i]));
            }
            return k;
        }

        /// <summary>0.118.0: what the 10 s check would dress by. The same key as after the last dressing means it would change nothing.</summary>
        private int DressKey()
        {
            unchecked
            {
                return ((GearSig() * 31 + WornKey()) * 31 + (WantsLight() ? 1 : 0)) * 31
                    + (HoldingJobTool ? 1 : 0) * 7 + (int)CurrentMode * 3 + (int)Job;
            }
        }

        private ItemDrop.ItemData Worn(int i)
        {
            Humanoid h = m_humanoid;
            switch (i)
            {
                case 0: return h.m_rightItem; case 1: return h.m_leftItem; case 2: return h.m_chestItem; case 3: return h.m_legItem;
                case 4: return h.m_helmetItem; case 5: return h.m_shoulderItem; case 6: return h.m_utilityItem; default: return h.m_ammoItem;
            }
        }

        private void ValidateEquipment()
        {
            Inventory inv = Pack;
            for (int i = 0; i < 8; i++)
            {
                ItemDrop.ItemData it = Worn(i);
                if (it != null && !inv.ContainsItem(it)) m_humanoid.UnequipItem(it, false);
            }
            ValidateExtras(inv); // 0.113.0
        }

        /// <summary>
        /// 0.124.3: what they wear that isn't in the pack any more, but whose copy is (the same item, quality and place):
        /// worn again from the copy. True when anything was re-pointed. Says once a minute which item it was.
        /// </summary>
        private bool RepointWorn()
        {
            Inventory inv = Pack;
            bool any = false;
            for (int i = 0; i < 8; i++)
            {
                ItemDrop.ItemData it = Worn(i);
                if (it == null || inv.ContainsItem(it)) continue;
                ItemDrop.ItemData copy = null;
                foreach (ItemDrop.ItemData c in inv.GetAllItems())
                    if (c != null && c.m_shared.m_name == it.m_shared.m_name && c.m_quality == it.m_quality
                        && (c.m_gridPos.x == it.m_gridPos.x && c.m_gridPos.y == it.m_gridPos.y || copy == null)) copy = c;
                string name = Localization.instance.Localize(it.m_shared.m_name);
                if (copy == null)
                {
                    VLog.Once("worn-gone-" + GetInstanceID() + "-" + (int)(Time.time / 60f), $"{VName}: worn {name} is no longer in their pack (dressing again)");
                    continue;
                }
                // The copy goes on first (it takes the old one's place); only if that worked does anything come off,
                // so a refusal never leaves them with nothing in hand (0.124.4's first try left a tank unarmed).
                bool on = false;
                try { on = m_humanoid.EquipItem(copy, false); } catch { on = false; }
                if (!on || !m_humanoid.IsItemEquiped(copy))
                {
                    VLog.Once("worn-copy-fail-" + GetInstanceID() + "-" + (int)(Time.time / 60f), $"{VName}: couldn't wear the pack's copy of {name} (dressing again)");
                    continue;
                }
                if (m_humanoid.IsItemEquiped(it)) m_humanoid.UnequipItem(it, false);
                any = true;
                float since = PackReload.SinceReread(m_packObj != null ? m_packObj.Container : null);
                VLog.Once("worn-copy-" + GetInstanceID() + "-" + (int)(Time.time / 60f), $"{VName}: worn {name} was an old copy; wearing the pack's copy ("
                    + (since < 0f ? "the pack was never read again since the game started" : $"the pack was read again {since:0} s ago")
                    + (m_hookedInv != Pack ? ", and the villager was hooked to another pack's items" : "")
                    + WhereOldCopy(it) + ")"); // 0.124.4 test
            }
            return any;
        }

        /// <summary>0.124.4 test: for the equip trace: null when the item is in its own pack object, else where it is.</summary>
        internal string WhereItem(ItemDrop.ItemData it)
        {
            if (!HasPackLink) return null; // a wanderer: the built-in pack is its pack
            if (m_packObj != null && m_packObj.Inventory != null && m_packObj.Inventory.ContainsItem(it)) return null;
            if (m_legacyPack != null && m_legacyPack.GetInventory() != null && m_legacyPack.GetInventory().ContainsItem(it)) return "the built-in pack";
            if (m_placeholder != null && m_placeholder.ContainsItem(it)) return "the stand-in pack (pack not ready)";
            if (m_humanoid.GetInventory() != null && m_humanoid.GetInventory().ContainsItem(it)) return "its own inventory";
            return m_packObj == null ? "nowhere (its pack isn't loaded)" : "nowhere";
        }

        /// <summary>0.124.4 test: where a stray worn copy lives, for the old-copy warning.</summary>
        private string WhereOldCopy(ItemDrop.ItemData it)
        {
            try
            {
                string own = m_humanoid.GetInventory() != null && m_humanoid.GetInventory().ContainsItem(it) ? "in its own inventory" : "in no inventory of its own";
                return $"; the old copy was {own}, at {it.m_gridPos.x},{it.m_gridPos.y}, durability {it.m_durability:0}"
                    + (HoldingJobTool ? ", a job tool in hand" : "") + $", {Time.timeSinceLevelLoad:0} s into the game";
            }
            catch { return ""; }
        }

        /// <summary>0.99.0: something worn is no longer in the pack.</summary>
        private bool WornMissing()
        {
            Inventory inv = Pack;
            for (int i = 0; i < 8; i++)
            {
                ItemDrop.ItemData it = Worn(i);
                if (it != null && !inv.ContainsItem(it)) return true;
            }
            return ExtraMissing(inv); // 0.113.0
        }

        /// <summary>0.99.0: a fingerprint of the gear in the pack (what, how good, broken or not), in any order.</summary>
        private int GearSig()
        {
            int sig = 0;
            foreach (ItemDrop.ItemData it in Pack.GetAllItems())
            {
                if (it == null || !it.IsEquipable()) continue;
                unchecked
                {
                    int one = it.m_shared.m_name.GetHashCode() * 31 + it.m_quality * 7 + (it.m_shared.m_useDurability && it.m_durability <= 0f ? 1 : 0);
                    int magic = EpicLoot.MagicSig(it); // 0.101.1: a re-enchanted item counts as a change; plain items hash as before
                    if (magic != 0) one = one * 31 + magic;
                    sig += one * 16777619 ^ it.m_stack;
                }
            }
            return sig;
        }

        internal bool HoldingJobTool => CurrentMode == Mode.Work && m_job != null && m_job.HoldsTool;

        internal void EquipBest()
        {
            if (!m_nview.IsOwner() || !PackReady) return;
            List<ItemDrop.ItemData> items = Pack.GetAllItems();
            // Phase 6: the weapon that fits their fighting role (bow for archers, staff for mages, melee for the rest).
            if (!HoldingJobTool)
            {
                if (VillagerConfig.SmartCombat.Value) CombatDriver.EquipForRole(this);
                else GearUtil.EquipBestWeapon(m_humanoid, items);
            }
            GearUtil.EquipBestArmor(m_humanoid, items);
            EquipExtras(items);    // 0.113.0: utility, trinket, ring and belt
            GearLocks.Apply(this); // 0.33.0: what you picked in the villager panel
            FileGear();            // 0.113.0: worn gear to its gear cells
            m_dressKey = DressKey(); // 0.118.0
            m_dressKeySet = true;
        }
    }
}
