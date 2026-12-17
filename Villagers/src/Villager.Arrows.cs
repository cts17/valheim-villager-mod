using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.124.4: arrows (or bolts) for a villager with a bow or crossbow.
    /// - Out of them in a fight: tells you once and fights with a melee weapon from the pack (fists when there's none).
    /// - Fewer than half of ArcherArrows: asks the settlement for more (a gear request: the Tanner makes workbench arrows,
    ///   the Blacksmith forge arrows), in any mode, so a follower asks too.
    /// - A follower inside its settlement, out of a fight, fetches them: what the crafter left for it in the pickup chest
    ///   first, then arrows from any settlement chest, up to ArcherArrows. Working villagers already do this through their
    ///   pickup and request errands.
    /// </summary>
    public partial class Villager
    {
        private bool m_toldNoArrows;
        private Container m_arrowChest;
        private bool m_arrowReserved;
        private float m_arrowNext, m_arrowSince;
        private Vector3? m_arrowSpot;
        private bool m_arrowLooked;

        /// <summary>The bow or crossbow in the pack that wants ammo (the one in hand first), or null.</summary>
        internal ItemDrop.ItemData AmmoWeapon()
        {
            if (!PackReady) return null;
            ItemDrop.ItemData hand = m_humanoid != null ? m_humanoid.GetCurrentWeapon() : null;
            if (NeedsAmmo(hand)) return hand;
            return Pack.GetAllItems().FirstOrDefault(NeedsAmmo);
        }

        internal static bool NeedsAmmo(ItemDrop.ItemData it) =>
            it != null && CombatRole.IsRanged(it) && !string.IsNullOrEmpty(it.m_shared.m_ammoType);

        internal static bool IsAmmoFor(ItemDrop.ItemData it, string ammoType) =>
            it != null && it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Ammo && it.m_shared.m_ammoType == ammoType;

        internal int AmmoCount(string ammoType) =>
            PackReady ? Pack.GetAllItems().Where(it => IsAmmoFor(it, ammoType)).Sum(it => it.m_stack) : 0;

        internal static string AmmoLabel(string ammoType) => ammoType != null && ammoType.Contains("bolt") ? "bolts" : "arrows";

        private static int ArrowsWanted => Mathf.Max(10, VillagerConfig.ArcherArrows.Value);

        /// <summary>From the combat code: out of ammo with a bow. Tells the owner once per run out.</summary>
        internal void NoteOutOfAmmo(ItemDrop.ItemData bow)
        {
            if (m_toldNoArrows) return;
            m_toldNoArrows = true;
            string what = AmmoLabel(bow?.m_shared?.m_ammoType);
            ItemDrop.ItemData melee = PackReady ? CombatRole.BestMelee(Pack.GetAllItems()) : null;
            string with = melee != null ? Loc.Of(melee.m_shared.m_name) : "their fists";
            if (VLog.On) VLog.Job(this, "combat", $"out of {what}: fighting with {with}");
            Player local = Player.m_localPlayer;
            if (local != null && IsMine(local) && Vector3.Distance(local.transform.position, transform.position) < 80f)
                local.Message(MessageHud.MessageType.Center, $"{VName} is out of {what}! Fighting with {with}");
        }

        /// <summary>Has ammo again: the next run out is told again.</summary>
        internal void NoteHasAmmo() => m_toldNoArrows = false;

        /// <summary>For requests: "ammo:&lt;type&gt;" when this villager has fewer than half the arrows it should carry.</summary>
        internal string AmmoNeed(out int have)
        {
            have = 0;
            ItemDrop.ItemData bow = AmmoWeapon();
            if (bow == null) return null;
            have = AmmoCount(bow.m_shared.m_ammoType);
            return have < ArrowsWanted / 2 ? "ammo:" + bow.m_shared.m_ammoType : null;
        }

        /// <summary>A follower at home tops up its arrows from the settlement's chests. True while busy with it.</summary>
        internal bool FollowerArrowTick(float dt)
        {
            if (!IsRunHere || !PackReady || IsDown || (m_combat != null && m_combat.Target != null) || Time.time < m_lootCalmAt)
            {
                m_arrowChest = null;
                return false;
            }
            if (m_arrowChest == null)
            {
                if (Time.time < m_arrowNext) return false;
                m_arrowNext = Time.time + 10f;
                ItemDrop.ItemData bow = AmmoWeapon();
                if (bow == null) return false;
                string type = bow.m_shared.m_ammoType;
                if (Radius <= 0f || Vector3.Distance(transform.position, Center) > Radius) return false; // only at its settlement
                string id = Pickup.IdText(this);
                Settlement s = Settlement.For(Center, Radius);
                // Something the crafter left for it in a pickup chest: always worth collecting.
                m_arrowChest = Pickup.AllIn(s).FirstOrDefault(c => c.GetInventory().GetAllItems().Any(it => Pickup.IsFor(it, id)));
                m_arrowReserved = m_arrowChest != null;
                if (m_arrowChest == null)
                {
                    if (AmmoCount(type) >= ArrowsWanted / 2) return false;
                    m_arrowChest = ChestUtil.FindChestWith(Center, Radius, it => IsAmmoFor(it, type), transform.position);
                    if (m_arrowChest == null) return false;
                }
                m_arrowSince = Time.time;
                m_arrowSpot = null;
                m_arrowLooked = false;
            }
            if (!ChestUtil.IsUsableChest(m_arrowChest) || Time.time - m_arrowSince > 45f)
            {
                m_arrowChest = null;
                m_arrowNext = Time.time + 20f;
                return false;
            }
            ItemDrop.ItemData weapon = AmmoWeapon();
            if (weapon == null) { m_arrowChest = null; return false; }
            string ammo = weapon.m_shared.m_ammoType;
            SetStatus($"fetching {AmmoLabel(ammo)} from a chest");
            if (!ChestWalk.Reach(this, m_arrowChest, ref m_arrowSpot, ref m_arrowLooked, dt)) return true;
            StopMoving();
            int n;
            if (m_arrowReserved)
            {
                var got = new List<string>();
                n = ChestUtil.TakeReserved(m_arrowChest, Pack, Pickup.IdText(this), got);
                if (n > 0) SetStatus("got " + string.Join(", ", got) + " from the pickup chest");
            }
            else
            {
                n = ChestUtil.Take(m_arrowChest, Pack, it => IsAmmoFor(it, ammo), Mathf.Max(0, ArrowsWanted - AmmoCount(ammo)));
                if (n > 0) SetStatus($"took {n} {AmmoLabel(ammo)}");
            }
            if (VLog.On) VLog.Job(this, "arrows", $"took {n} from a chest");
            if (n > 0) { NoteHasAmmo(); EquipBest(); }
            m_arrowChest = null;
            m_arrowNext = Time.time + (n > 0 ? 2f : 20f);
            return n > 0;
        }
    }
}
