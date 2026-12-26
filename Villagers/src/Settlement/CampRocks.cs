using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Deposits that shrink as a work camp's miners use them up. A trip's load is worked out on the server, usually with
    /// nobody near the rock, so the server only writes on the rock what share of it was taken (K_Owed). The first game that
    /// has the rock loaded and runs it takes that many pieces off, the highest first, and nothing drops from them. A deposit
    /// nobody has hit yet is one whole rock: it's changed for the one it breaks into first, as its first hit would do.
    ///
    /// The other way round, a camp counts the pieces a rock still has (WorkCamp.Scan), so what players mine comes off its
    /// list. What's still owed is taken off that count too, so nothing is subtracted twice.
    ///
    /// The game keeps a rock's pieces private, so they're read by name. Where a name isn't found, rocks stay as they are.
    /// </summary>
    internal static class CampRocks
    {
        private static readonly int K_Owed = "vlg_rock_owed".GetStableHashCode(); // the share of an unworked rock that's still to come off

        // ---------- what a rock holds when nobody has worked it ----------

        private sealed class Kind
        {
            public DropTable Drops;
            public float Times;   // how often it's rolled: once a piece
            public int Pieces;    // 1: it can't shrink
            public int Turned;    // what a whole deposit turns into on its first hit (0: nothing)
        }

        private static readonly Dictionary<int, Kind> s_kinds = new Dictionary<int, Kind>();

        private static Kind KindOf(int prefab)
        {
            if (s_kinds.TryGetValue(prefab, out Kind k)) return k;
            GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab) : null;
            if (go == null) return null;
            k = Rock(go);
            if (k == null)
            {
                k = new Kind { Pieces = 1, Times = 1f };
                Destructible d = go.GetComponentInChildren<Destructible>(true);
                GameObject next = d != null ? d.m_spawnWhenDestroyed : null;
                Kind turned = next ? Rock(next) : null;
                if (turned != null) { k = turned; k.Turned = next.name.GetStableHashCode(); }
                else if (go.GetComponentInChildren<DropOnDestroyed>(true) is DropOnDestroyed drop && drop) k.Drops = drop.m_dropWhenDestroyed;
            }
            return s_kinds[prefab] = k;
        }

        private static Kind Rock(GameObject go)
        {
            MineRock5 m5 = go.GetComponentInChildren<MineRock5>(true);
            MineRock m = m5 == null ? go.GetComponentInChildren<MineRock>(true) : null;
            if (m5 == null && m == null) return null;
            int n = Mathf.Max(1, PiecesUnder(m5 != null ? m5.gameObject : Root(m)));
            return new Kind { Drops = m5 != null ? m5.m_dropItems : m.m_dropItems, Pieces = n, Times = n };
        }

        /// <summary>The pieces of a prefab, less the parts it has switched off.</summary>
        private static int PiecesUnder(GameObject root)
        {
            int n = 0;
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            {
                bool on = true;
                for (Transform t = c.transform; on && t != null && t != root.transform; t = t.parent) on = t.gameObject.activeSelf;
                if (on) n++;
            }
            return n;
        }

        private static readonly FieldInfo s_areaRoot = AccessTools.Field(typeof(MineRock), "m_areaRoot");

        /// <summary>What a rock's pieces sit under: its own root when it has one (a spire's creature is no ore).</summary>
        private static GameObject Root(MineRock m)
        {
            GameObject root = s_areaRoot?.GetValue(m) as GameObject;
            return root ? root : m.gameObject;
        }

        /// <summary>How much ore an unworked rock of this kind holds, by item (empty: none).</summary>
        internal static Dictionary<string, float> Full(int prefab)
        {
            var ore = new Dictionary<string, float>();
            Kind k = KindOf(prefab);
            if (k != null) Expedition.AddDrops(k.Drops, k.Times, ore);
            return ore;
        }

        /// <summary>The rock a camp listed, or what that turned into on its first hit.</summary>
        internal static bool Same(int listed, int found) => listed == found || (KindOf(listed) is Kind k && k.Turned != 0 && k.Turned == found);

        // ---------- what a loaded rock still has ----------

        // MineRock5: a list of pieces, each with its health; the health is saved and the shape redrawn by the game's own methods
        private static readonly FieldInfo s_areas5 = AccessTools.Field(typeof(MineRock5), "m_hitAreas");
        private static readonly MethodInfo s_load5 = AccessTools.Method(typeof(MineRock5), "LoadHealth"),
            s_save5 = AccessTools.Method(typeof(MineRock5), "SaveHealth"), s_mesh5 = AccessTools.Method(typeof(MineRock5), "UpdateMesh");
        private static FieldInfo s_health5, s_collider5;
        // MineRock: an array of pieces; each one's health is saved under its number
        private static readonly FieldInfo s_areas = AccessTools.Field(typeof(MineRock), "m_hitAreas");
        private static readonly MethodInfo s_show = AccessTools.Method(typeof(MineRock), "UpdateVisability");

        private static int HealthKey(int piece) => ("Health" + piece).GetStableHashCode();

        private static IList Areas(MineRock5 m)
        {
            if (!(s_areas5?.GetValue(m) is IList areas) || areas.Count == 0) return null;
            Type t = areas[0].GetType();
            if (s_health5 == null) s_health5 = AccessTools.Field(t, "m_health");
            if (s_collider5 == null) s_collider5 = AccessTools.Field(t, "m_collider");
            return s_health5 != null && s_collider5 != null ? areas : null;
        }

        /// <summary>The pieces still there, and how many there were. A whole deposit counts as one piece of one.</summary>
        internal static int Alive(Component rock, out int of)
        {
            of = 1;
            if (rock is MineRock5 m5)
            {
                IList areas = Areas(m5);
                if (areas != null)
                {
                    of = areas.Count;
                    int n = 0;
                    foreach (object a in areas) if ((float)s_health5.GetValue(a) > 0f) n++;
                    return n;
                }
                int shown = m5.GetComponentsInChildren<Collider>().Length;
                of = Mathf.Max(1, shown, PiecesUnder(m5.gameObject));
                return shown;
            }
            if (rock is MineRock m && m.m_nview != null && m.m_nview.IsValid())
            {
                if (!(s_areas?.GetValue(m) is Collider[] parts) || parts.Length == 0) return 1; // not started yet
                of = parts.Length;
                ZDO z = m.m_nview.GetZDO();
                int n = 0;
                for (int i = 0; i < parts.Length; i++) if (z.GetFloat(HealthKey(i), 1f) > 0f) n++;
                return n;
            }
            return 1;
        }

        /// <summary>The share of an unworked rock that a camp's miners can still take: its pieces, less what's still owed.</summary>
        internal static float Share(Component rock, ZNetView nv)
        {
            int alive = Alive(rock, out int of);
            return CampRules.Share(alive, of, nv.GetZDO().GetFloat(K_Owed, 0f));
        }

        // ---------- what's owed ----------

        /// <summary>On the server: a trip took this much from the rock. What holds a single piece can't shrink, and stays whole until it's used up.</summary>
        internal static void Took(ZDO rock, float items)
        {
            if (rock == null || !rock.IsValid() || items <= 0f) return;
            Kind k = KindOf(rock.GetPrefab());
            float full = Full(rock.GetPrefab()).Values.Sum();
            if (k == null || k.Pieces <= 1 || full <= 0f) return;
            long owner = rock.GetOwner();
            rock.SetOwner(Net.MyUid);
            rock.Set(K_Owed, rock.GetFloat(K_Owed, 0f) + items / full);
            rock.SetOwner(owner); // back to the game that has it loaded, if one does
        }

        /// <summary>From a camp's first look since rocks shrink: miners took this share of it before.</summary>
        internal static void TookBefore(ZNetView nv, float share)
        {
            Kind k = KindOf(nv.GetZDO().GetPrefab());
            if (share <= 0f || k == null || k.Pieces <= 1) return;
            if (!nv.IsOwner()) nv.ClaimOwnership();
            nv.GetZDO().Set(K_Owed, nv.GetZDO().GetFloat(K_Owed, 0f) + share);
            Watch(nv);
        }

        /// <summary>A loaded rock with something owed takes it off in a moment.</summary>
        internal static void Watch(ZNetView nv)
        {
            if (nv == null || !nv.IsValid() || nv.GetZDO().GetFloat(K_Owed, 0f) <= 0f || nv.GetComponent<ShrinkingRock>() != null) return;
            nv.gameObject.AddComponent<ShrinkingRock>();
        }

        /// <summary>Takes off the pieces that are owed. False: not yet, another game runs the rock.</summary>
        internal static bool Settle(ZNetView nv)
        {
            if (nv == null || !nv.IsValid()) return true;
            ZDO z = nv.GetZDO();
            float owed = z.GetFloat(K_Owed, 0f);
            if (owed <= 0f) return true;
            if (!nv.HasOwner()) nv.ClaimOwnership();
            if (!nv.IsOwner()) return false;
            MineRock5 m5 = nv.GetComponentInChildren<MineRock5>();
            if (m5 != null) return Shrink(nv, m5, owed);
            MineRock m = nv.GetComponentInChildren<MineRock>();
            if (m != null) return Shrink(nv, m, owed);
            Turn(nv, owed);
            return true;
        }

        /// <summary>A whole deposit into the rock it breaks into, which then shrinks. Nothing drops and nothing sounds.</summary>
        private static void Turn(ZNetView nv, float owed)
        {
            Destructible d = nv.GetComponentInChildren<Destructible>();
            Kind k = KindOf(nv.GetZDO().GetPrefab());
            if (d == null || k == null || k.Turned == 0 || !d.m_spawnWhenDestroyed || owed * k.Pieces < 1f) return;
            Transform t = d.transform;
            GameObject rock = UnityEngine.Object.Instantiate(d.m_spawnWhenDestroyed, t.position, t.rotation);
            ZNetView nv2 = rock.GetComponent<ZNetView>();
            if (nv2 == null || !nv2.IsValid()) { UnityEngine.Object.Destroy(rock); return; }
            nv2.SetLocalScale(t.localScale);
            nv2.GetZDO().Set(K_Owed, owed);
            ZNetScene.instance.Destroy(nv.gameObject);
            Watch(nv2);
        }

        private static bool Shrink(ZNetView nv, MineRock5 m, float owed)
        {
            IList areas = Areas(m);
            if (areas == null || s_load5 == null || s_save5 == null || s_mesh5 == null) { CantShrink("MineRock5"); return true; }
            s_load5.Invoke(m, null);
            var alive = new List<object>();
            foreach (object a in areas) if ((float)s_health5.GetValue(a) > 0f) alive.Add(a);
            int off = CampRules.Break(owed, areas.Count, alive.Count, out float rest);
            if (off <= 0) return true;
            if (off >= alive.Count) { ZNetScene.instance.Destroy(nv.gameObject); return true; }
            foreach (object a in alive.OrderByDescending(a => Height(s_collider5.GetValue(a) as Collider)).Take(off)) s_health5.SetValue(a, 0f);
            s_save5.Invoke(m, null);
            s_mesh5.Invoke(m, null);
            nv.GetZDO().Set(K_Owed, rest);
            return true;
        }

        private static bool Shrink(ZNetView nv, MineRock m, float owed)
        {
            if (s_areas == null || s_show == null) { CantShrink("MineRock"); return true; }
            if (!(s_areas.GetValue(m) is Collider[] parts) || parts.Length == 0) return false; // it hasn't started yet
            ZDO z = nv.GetZDO();
            var alive = Enumerable.Range(0, parts.Length).Where(i => z.GetFloat(HealthKey(i), 1f) > 0f).ToList();
            int off = CampRules.Break(owed, parts.Length, alive.Count, out float rest);
            if (off <= 0) return true;
            if (off >= alive.Count) { ZNetScene.instance.Destroy(nv.gameObject); return true; }
            foreach (int i in alive.OrderByDescending(i => Height(parts[i])).Take(off)) z.Set(HealthKey(i), 0f);
            s_show.Invoke(m, null);
            z.Set(K_Owed, rest);
            return true;
        }

        // the highest first: what's left still stands on the ground
        private static float Height(Collider c) => c ? c.bounds.center.y : float.MinValue;

        private static void CantShrink(string kind) =>
            VLog.Once("rocks-" + kind, $"Villagers: this version of the game keeps the pieces of a {kind} another way; half-used deposits at work camps stay whole");

        // ---------- as they load ----------

        internal static void Patch(Harmony h)
        {
            foreach (MethodBase m in new MethodBase[]
                     {
                         AccessTools.Method(typeof(MineRock5), "Awake"),
                         AccessTools.Method(typeof(MineRock), "Start"),
                         AccessTools.Method(typeof(Destructible), "Awake"),
                     })
            {
                if (m == null) { Plugin.Log.LogWarning("A rock's start wasn't found; half-used deposits shrink only near their work camp"); continue; }
                h.Patch(m, postfix: new HarmonyMethod(typeof(CampRocks), nameof(Loaded)));
            }
        }

        private static void Loaded(Component __instance)
        {
            try { Watch(__instance.GetComponentInParent<ZNetView>()); }
            catch (Exception e) { VLog.Once("rocks-load", "Villagers: couldn't look at a rock: " + e.Message); }
        }
    }

    /// <summary>On a loaded rock with something owed to a work camp, until that's been taken off.</summary>
    internal class ShrinkingRock : MonoBehaviour
    {
        private float m_at;

        private void Awake() => m_at = Time.time + 1.5f;

        private void Update()
        {
            if (Time.time < m_at) return;
            m_at = Time.time + 3f;
            bool done = true;
            try { done = CampRocks.Settle(GetComponent<ZNetView>()); }
            catch (Exception e) { VLog.Once("rocks-settle", "Villagers: couldn't shrink a half-used deposit: " + e.Message); }
            if (done) Destroy(this);
        }
    }
}
