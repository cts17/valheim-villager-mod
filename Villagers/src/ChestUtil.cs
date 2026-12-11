using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>Finding, taking from and filling player-built chests inside a settlement.</summary>
    internal static class ChestUtil
    {
        public static bool IsUsableChest(Container c)
        {
            if (c == null || c.m_nview == null || !c.m_nview.IsValid() || c.GetInventory() == null) return false;
            if (c.m_privacy == Container.PrivacySetting.Private) return false;
            if (c.IsInUse()) return false;
            if (c.GetComponent<Piece>() == null) return false;                // only things players built
            if (c.GetComponent<TombStone>() != null) return false;
            if (c.GetComponentInParent<Villager>() != null) return false;
            if (c.GetComponentInParent<Ship>() != null || c.GetComponentInParent<Vagon>() != null) return false;
            return true;
        }

        public static List<Container> ChestsAround(Vector3 center, float radius)
        {
            var list = new List<Container>();
            foreach (Collider col in Scan.Around(center, radius))
            {
                Container c = col.GetComponentInParent<Container>();
                if (c != null && !list.Contains(c) && IsUsableChest(c)) list.Add(c);
            }
            return list;
        }

        public static Container FindChestWith(Vector3 center, float radius, Func<ItemDrop.ItemData, bool> pred, Vector3 from)
        {
            return ChestsAround(center, radius)
                .Where(c => c.GetInventory().GetAllItems().Any(pred))
                .OrderBy(c => Vector3.Distance(from, c.transform.position))
                .FirstOrDefault();
        }

        public static Container FindChestWithRoom(Vector3 center, float radius, Inventory from, Func<ItemDrop.ItemData, bool> pred, Vector3 near)
        {
            List<ItemDrop.ItemData> toStore = from.GetAllItems().Where(it => !it.m_equipped && pred(it)).ToList();
            if (toStore.Count == 0) return null;
            List<Container> chests = ChestsAround(center, radius);
            // Prefer a chest that already holds the same kind of item, then the nearest with room.
            return chests
                .Where(c => toStore.Any(it => c.GetInventory().CanAddItem(it)))
                .OrderByDescending(c => toStore.Any(it => c.GetInventory().GetAllItems().Any(x => x.m_shared.m_name == it.m_shared.m_name)))
                .ThenBy(c => Vector3.Distance(near, c.transform.position))
                .FirstOrDefault();
        }

        public static int CountInChests(Vector3 center, float radius, Func<ItemDrop.ItemData, bool> pred)
        {
            return ChestsAround(center, radius).Sum(c => c.GetInventory().GetAllItems().Where(pred).Sum(it => it.m_stack));
        }

        private static bool Claim(Container c)
        {
            if (!IsUsableChest(c)) return false;
            if (!c.m_nview.IsOwner()) c.m_nview.ClaimOwnership();
            return c.m_nview.IsOwner();
        }

        /// <summary>Moves up to max items that match pred from the chest into the inventory.</summary>
        public static int Take(Container c, Inventory into, Func<ItemDrop.ItemData, bool> pred, int max)
        {
            if (!Claim(c)) return 0;
            Inventory chest = c.GetInventory();
            int moved = 0;
            foreach (ItemDrop.ItemData it in chest.GetAllItems().ToList())
            {
                if (moved >= max) break;
                if (!pred(it)) continue;
                int amount = Mathf.Min(it.m_stack, max - moved);
                ItemDrop.ItemData copy = it.Clone();
                copy.m_stack = amount;
                if (!into.CanAddItem(copy)) continue;
                if (!into.AddItem(copy)) continue;
                chest.RemoveItem(it, amount);
                moved += amount;
            }
            return moved;
        }

        /// <summary>Moves every unequipped item that matches pred into the chest, as far as it fits.</summary>
        public static int Deposit(Container c, Inventory from, Func<ItemDrop.ItemData, bool> pred)
        {
            if (!Claim(c)) return 0;
            Inventory chest = c.GetInventory();
            int moved = 0;
            foreach (ItemDrop.ItemData it in from.GetAllItems().ToList())
            {
                if (it.m_equipped || !pred(it)) continue;
                if (!chest.CanAddItem(it)) continue;
                int stack = it.m_stack;
                from.RemoveItem(it);
                if (chest.AddItem(it)) moved += stack;
                else from.AddItem(it); // put it back if the chest refused after all
            }
            return moved;
        }
    }

    internal static class Scan
    {
        private static int s_mask;

        // Every layer except ones that never hold a work target. Version 0.1.0 listed six layers by name,
        // and berry bushes and mushrooms aren't on any of them, so gatherers never saw them.
        private static int Mask
        {
            get
            {
                if (s_mask == 0)
                    s_mask = ~LayerMask.GetMask("UI", "terrain", "skybox", "Water", "WaterVolume", "effect", "ghost",
                                                "character", "character_net", "character_ghost", "character_trigger",
                                                "character_noenv", "hitbox", "weapon", "smoke", "pathblocker", "viewblock", "blocker");
                return s_mask;
            }
        }

        /// <summary>How many colliders the last scan returned, for the detailed log.</summary>
        public static int LastCount;

        /// <summary>Colliders around a point. Returns a fresh list, so callers may nest scans.</summary>
        public static List<Collider> Around(Vector3 center, float radius)
        {
            Collider[] hits = Physics.OverlapSphere(center, radius, Mask, QueryTriggerInteraction.Collide);
            LastCount = hits.Length;
            return new List<Collider>(hits);
        }

        /// <summary>Nearest component of type T (found on a collider or its parents) that passes the filter.</summary>
        public static T Nearest<T>(Vector3 center, float radius, Vector3 from, Func<T, bool> ok, out Collider hitCollider) where T : Component
        {
            T best = null;
            hitCollider = null;
            float bestDist = float.MaxValue;
            var verdict = new Dictionary<int, bool>();
            foreach (Collider col in Around(center, radius))
            {
                T comp = col.GetComponentInParent<T>();
                if (comp == null) continue;
                int id = comp.GetInstanceID();
                if (!verdict.TryGetValue(id, out bool good)) verdict[id] = good = ok(comp);
                if (!good) continue;
                float d = Vector3.Distance(from, col.ClosestPointOnBounds(from));
                if (d < bestDist) { bestDist = d; best = comp; hitCollider = col; }
            }
            return best;
        }
    }
}
