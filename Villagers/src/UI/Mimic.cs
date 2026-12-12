using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.55.0: "Do as I do". Turned on from the companion wheel, your followers copy what you're doing:
    ///  - swing an axe at a tree, log or stump and each free follower goes to chop another one near you (the same kind of
    ///    tree first), then comes back to follow you;
    ///  - swing a pickaxe at a rock or ore vein and they break others like it near you;
    ///  - pick a berry bush, mushroom or other pickable and they pick others of the same kind near you.
    /// Everything is sent from your PC as the pointing orders are (0.54.0), so it works the same on a server.
    /// Idea from Vikings for Hire's "do as I do"; our own code.
    /// </summary>
    internal static class Mimic
    {
        private static bool s_on;
        private static float s_next;
        private static readonly Dictionary<ZDOID, float> s_sent = new Dictionary<ZDOID, float>();
        private static readonly Collider[] s_cols = new Collider[32];

        public static bool On => s_on && VillagerConfig.MimicOrders.Value;

        public static void ResetWorld() { s_on = false; s_sent.Clear(); }

        public static void Toggle(Player p)
        {
            s_on = !s_on;
            p.Message(MessageHud.MessageType.Center, s_on
                ? "Your followers copy you: chop, mine or pick and they do the same nearby"
                : "Your followers stop copying you");
        }

        private static bool Recently(ZDOID id) => s_sent.TryGetValue(id, out float until) && Time.time < until;

        private static void Mark(ZDOID id)
        {
            if (s_sent.Count > 200)
                foreach (var k in s_sent.Where(kv => Time.time >= kv.Value).Select(kv => kv.Key).ToList()) s_sent.Remove(k);
            s_sent[id] = Time.time + 90f;
        }

        /// <summary>Followers free to copy you: following, not already busy with an order.</summary>
        private static List<Villager> Free(Player p) =>
            CompanionWheel.Companions(p).Where(v => v.CurrentMode == Villager.Mode.Follow && !Pointing.Busy(v) && !v.IsDown).ToList();

        private static ZDOID Id(Component c)
        {
            ZNetView nv = c != null ? c.GetComponentInParent<ZNetView>() : null;
            return nv != null && nv.IsValid() ? nv.GetZDO().m_uid : ZDOID.None;
        }

        // ---------- chopping and mining ----------

        /// <summary>Every frame from the plugin; looks twice a second while you swing a tool.</summary>
        public static void Tick(Player p)
        {
            if (!On || p == null || p.IsDead() || Time.time < s_next) return;
            s_next = Time.time + 0.5f;
            if (!p.InAttack()) return;
            ItemDrop.ItemData w = p.GetCurrentWeapon();
            if (w == null || (w.m_shared.m_damages.m_chop <= 0f && w.m_shared.m_damages.m_pickaxe <= 0f)) return;
            try { Copy(p); }
            catch (Exception e) { VLog.Once("mimic", "Do as I do failed: " + e.Message); }
        }

        private static void Copy(Player p)
        {
            Component mine = WhatYouHit(p);
            if (mine == null) return;
            List<Villager> free = Free(p);
            if (free.Count == 0) return;
            ZDOID mineId = Id(mine);
            Mark(mineId); // yours: nobody else is sent to it
            int kind = Kind(mine);
            string prefab = Utils.GetPrefabName(mine.gameObject);
            float range = VillagerConfig.MimicRange.Value;

            var found = new List<Component>();
            var seen = new HashSet<ZDOID>();
            foreach (Collider col in Scan.Around(p.transform.position, range))
            {
                Component c = Pointing.Workable(col);
                if (c == null || Kind(c) != kind) continue;
                ZDOID id = Id(c);
                if (id.IsNone() || !seen.Add(id) || Recently(id)) continue;
                if (Wards.Blocks(c.transform.position, p.GetPlayerID())) continue;
                found.Add(c);
            }
            if (found.Count == 0) return;
            Vector3 me = p.transform.position;
            // The same kind (birch for birch, copper for copper) first, then the nearest.
            var order = found.OrderBy(c => Utils.GetPrefabName(c.gameObject) == prefab ? 0 : 1)
                             .ThenBy(c => Vector3.Distance(me, c.transform.position)).ToList();
            int i = 0;
            foreach (Villager v in free)
            {
                if (i >= order.Count) break;
                Component t = order[i++];
                ZDOID id = Id(t);
                if (Orders.Send(p, v, Orders.Cmd.CopyWork, t.transform.position, id)) Mark(id);
            }
        }

        /// <summary>0 standing trees, 1 logs and stumps, 2 rock and ore.</summary>
        private static int Kind(Component c)
        {
            if (c is TreeBase) return 0;
            if (c is TreeLog || (c is Destructible d && d.m_destructibleType == DestructibleType.Tree)) return 1;
            return Pointing.Chopped(c) ? 1 : 2;
        }

        private static Component WhatYouHit(Player p)
        {
            Vector3 at = p.transform.position + p.transform.forward * 1.6f + Vector3.up * 1f;
            int n = Physics.OverlapSphereNonAlloc(at, 1.4f, s_cols, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            Component best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Component c = Pointing.Workable(s_cols[i]);
                if (c == null) continue;
                float d = Vector3.Distance(at, s_cols[i].ClosestPoint(at));
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        // ---------- picking ----------

        /// <summary>You picked something: free followers pick others of the same kind near you.</summary>
        internal static void Picked(Pickable mine)
        {
            Player p = Player.m_localPlayer;
            if (!On || p == null || mine == null) return;
            try
            {
                List<Villager> free = Free(p);
                if (free.Count == 0) return;
                string prefab = Utils.GetPrefabName(mine.gameObject);
                Vector3 me = p.transform.position;
                var found = new List<Pickable>();
                var seen = new HashSet<ZDOID>();
                foreach (Collider col in Scan.Around(me, VillagerConfig.MimicRange.Value))
                {
                    Pickable pk = col.GetComponentInParent<Pickable>();
                    if (pk == null || pk == mine || pk.m_picked || !pk.m_nview || !pk.m_nview.IsValid()) continue;
                    if (Utils.GetPrefabName(pk.gameObject) != prefab) continue;
                    ZDOID id = pk.m_nview.GetZDO().m_uid;
                    if (!seen.Add(id) || Recently(id) || Wards.Blocks(pk.transform.position, p.GetPlayerID())) continue;
                    found.Add(pk);
                }
                int i = 0;
                foreach (Pickable pk in found.OrderBy(x => Vector3.Distance(me, x.transform.position)))
                {
                    if (i >= free.Count) break;
                    ZDOID id = pk.m_nview.GetZDO().m_uid;
                    if (Orders.Send(p, free[i++], Orders.Cmd.CopyPick, pk.transform.position, id)) Mark(id);
                }
            }
            catch (Exception e) { VLog.Once("mimic", "Do as I do failed: " + e.Message); }
        }
    }

    /// <summary>0.55.0: tells "Do as I do" when you (not a villager) pick something.</summary>
    [HarmonyPatch(typeof(Pickable), nameof(Pickable.Interact))]
    internal static class MimicPickPatch
    {
        private static void Postfix(Pickable __instance, object[] __args, bool __result)
        {
            if (!__result || !Mimic.On || __args == null || __args.Length == 0) return;
            if (__args[0] is Player pl && pl == Player.m_localPlayer) Mimic.Picked(__instance);
        }
    }
}
