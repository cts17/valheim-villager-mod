using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The pieces villagers have put up from a blueprint. Each has saved on it which building site it's of and its number there,
    /// so what stands is what counts: after a reload, a crash or a troll, the site sees at once which pieces are missing. What's
    /// loaded in this game is kept in a list here, filled as the pieces load.
    ///
    /// A piece that's part of a building still going up needs no support, or half of it would fall down before its walls are
    /// there. Once the building is finished its pieces are checked (BuildSupport), and from then on they stand or fall like any
    /// other. What wouldn't hold by the game's own rules stays up, unless BlueprintsCanFall is on.
    /// </summary>
    internal static class BuildMarks
    {
        internal static readonly int K_Of = "vlg_bp_of".GetStableHashCode();      // the site
        internal static readonly int K_Part = "vlg_bp_part".GetStableHashCode();  // its number there, from 1
        internal static readonly int K_Holds = "vlg_bp_holds".GetStableHashCode(); // 0 not checked yet, 1 stands by itself, 2 doesn't, but is kept up
        internal static readonly int K_Size = "vlg_bp_size".GetStableHashCode(); // a stretched piece's size: most pieces don't save one themselves
        internal static readonly int K_Before = "vlg_bp_before".GetStableHashCode(); // it stood there already, a player's

        internal sealed class Set
        {
            public readonly Dictionary<int, Piece> Stands = new Dictionary<int, Piece>();
            public readonly List<Piece> Twice = new List<Piece>();
            public int Version;
        }

        private static readonly Dictionary<long, Set> s_sets = new Dictionary<long, Set>();
        private static readonly Dictionary<int, KeyValuePair<long, int>> s_of = new Dictionary<int, KeyValuePair<long, int>>();
        private static readonly Set s_none = new Set();

        internal static void ResetWorld() { s_sets.Clear(); s_of.Clear(); BuildSupport.ResetWorld(); }

        /// <summary>What's loaded here of a site. Read it, never change it.</summary>
        public static Set Of(long site) => site != 0L && s_sets.TryGetValue(site, out Set s) ? s : s_none;

        public static void Mark(Piece p, long site, int part, bool before = false)
        {
            ZNetView v = p != null ? p.m_nview : null;
            if (v == null || !v.IsValid()) return;
            v.ClaimOwnership();
            ZDO z = v.GetZDO();
            z.Set(K_Of, site);
            z.Set(K_Part, part + 1);
            if (before) { z.Set(K_Before, true); z.Set(K_Holds, 1); }
            Gone(p);
            Add(p);
        }

        /// <summary>No longer of any site: it stands on its own.</summary>
        public static void Unmark(Piece p)
        {
            ZNetView v = p != null ? p.m_nview : null;
            if (v == null || !v.IsValid()) return;
            v.ClaimOwnership();
            v.GetZDO().Set(K_Of, 0L);
            Gone(p);
        }

        private static readonly List<Piece> s_near = new List<Piece>();

        /// <summary>
        /// Takes in pieces that were marked on another game after they had loaded here (what stood already when a blueprint was
        /// put over it): without it they'd be built a second time.
        /// </summary>
        public static void LookAround(long site, Vector3 at, float r)
        {
            if (site == 0L) return;
            s_near.Clear();
            Piece.GetAllPiecesInRadius(at, r, s_near);
            foreach (Piece p in s_near)
                if (p && p.m_nview != null && p.m_nview.IsValid() && !s_of.ContainsKey(p.GetInstanceID()) && p.m_nview.GetZDO().GetLong(K_Of, 0L) == site) Add(p);
        }

        private static void Add(Piece p)
        {
            ZNetView v = p.m_nview;
            if (v == null || !v.IsValid()) return;
            ZDO z = v.GetZDO();
            int part = z.GetInt(K_Part, 0) - 1;
            if (part < 0) return;
            if (z.GetInt(K_Holds, 0) != 1)
            {
                WearNTear w = p.GetComponent<WearNTear>();
                if (w != null) w.m_noSupportWear = false; // the game's name for "falls when nothing holds it up"
            }
            Vector3 size = z.GetVec3(K_Size, Vector3.zero);
            if (size != Vector3.zero && p.transform.localScale != size) p.transform.localScale = size;
            long site = z.GetLong(K_Of, 0L);
            if (site == 0L) return;
            if (!s_sets.TryGetValue(site, out Set s)) s_sets[site] = s = new Set();
            s.Version++;
            s_of[p.GetInstanceID()] = new KeyValuePair<long, int>(site, part);
            if (s.Stands.TryGetValue(part, out Piece had) && had && had != p)
            {
                // two games put up the same one in the same moment: the one with the lower number stays, on every game
                bool first = Before(z.m_uid, had.m_nview != null && had.m_nview.IsValid() ? had.m_nview.GetZDO().m_uid : ZDOID.None);
                s.Twice.Add(first ? had : p);
                if (!first) return;
            }
            s.Stands[part] = p;
        }

        private static bool Before(ZDOID a, ZDOID b) => b.IsNone() || (a.UserID != b.UserID ? a.UserID < b.UserID : a.ID < b.ID);

        private static void Gone(Piece p)
        {
            int id = p.GetInstanceID();
            if (!s_of.TryGetValue(id, out KeyValuePair<long, int> at)) return;
            s_of.Remove(id);
            if (!s_sets.TryGetValue(at.Key, out Set s)) return;
            s.Version++;
            if (s.Stands.TryGetValue(at.Value, out Piece had) && ReferenceEquals(had, p)) s.Stands.Remove(at.Value);
            if (s.Stands.Count == 0) s_sets.Remove(at.Key);
        }

        /// <summary>Takes away the second of two (only one that's run here, and never a chest with something in it).</summary>
        public static void Tidy(Set s)
        {
            if (s.Twice.Count == 0) return;
            foreach (Piece p in s.Twice)
                if (p && p.m_nview != null && p.m_nview.IsValid() && p.m_nview.IsOwner() && !HoldsThings(p)) ZNetScene.instance.Destroy(p.gameObject);
            s.Twice.RemoveAll(p => !p || p.m_nview == null || !p.m_nview.IsValid() || p.m_nview.IsOwner());
        }

        /// <summary>A chest with things in it, a stand with something on it, a bed someone sleeps in.</summary>
        internal static bool HoldsThings(Piece p)
        {
            Container c = p.GetComponentInChildren<Container>();
            if (c != null && c.GetInventory() != null && c.GetInventory().NrOfItems() > 0) return true;
            ItemStand s = p.GetComponentInChildren<ItemStand>();
            return s != null && s.HaveAttachment();
        }

        [HarmonyPatch(typeof(Piece), "Awake")]
        private static class Loaded
        {
            private static void Postfix(Piece __instance)
            {
                ZNetView v = __instance.m_nview;
                if (v != null && v.IsValid() && v.GetZDO().GetInt(K_Part, 0) > 0) Add(__instance);
            }
        }

        [HarmonyPatch(typeof(Piece), "OnDestroy")]
        private static class Unloaded { private static void Prefix(Piece __instance) => Gone(__instance); }
    }

    /// <summary>
    /// Whether the pieces of a finished building hold by themselves. The game works out a piece's support from its neighbours',
    /// a step at a time, so all of them are asked again and again until nothing changes any more: about 1.5 ms of a frame, for
    /// half a minute or so with a big one.
    /// </summary>
    internal static class BuildSupport
    {
        private sealed class Look
        {
            public long Site, Tell;
            public string Name;
            public List<WearNTear> All;
            public int At, Round;
            public bool Changed;
        }

        private static readonly List<Look> s_looks = new List<Look>();
        private static Action<WearNTear> s_update;
        private static Func<WearNTear, bool> s_have;
        private static FieldInfo s_support;
        private static bool s_tried;
        private const int MostRounds = 80;
        private const double MsPerFrame = 1.5;

        internal static void ResetWorld() => s_looks.Clear();

        /// <summary>By name, so a game without them only means that everything is kept up.</summary>
        private static bool Can
        {
            get
            {
                if (s_tried) return s_update != null && s_have != null && s_support != null;
                s_tried = true;
                try
                {
                    MethodInfo u = AccessTools.Method(typeof(WearNTear), "UpdateSupport", new Type[0]), h = AccessTools.Method(typeof(WearNTear), "HaveSupport", new Type[0]);
                    if (u != null) s_update = (Action<WearNTear>)Delegate.CreateDelegate(typeof(Action<WearNTear>), u);
                    if (h != null) s_have = (Func<WearNTear, bool>)Delegate.CreateDelegate(typeof(Func<WearNTear, bool>), h);
                    s_support = AccessTools.Field(typeof(WearNTear), "m_support");
                }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: can't check what holds a building up, so blueprints are kept up: " + e.Message); }
                return s_update != null && s_have != null && s_support != null;
            }
        }

        public static void Start(long site, string name, long tell)
        {
            s_looks.RemoveAll(l => l.Site == site);
            var l2 = new Look { Site = site, Name = name, Tell = tell, All = new List<WearNTear>() };
            foreach (Piece p in BuildMarks.Of(site).Stands.Values)
            {
                WearNTear w = p ? p.GetComponent<WearNTear>() : null;
                if (w != null && w.m_nview != null && w.m_nview.IsValid() && w.m_nview.GetZDO().GetInt(BuildMarks.K_Holds, 0) != 1) l2.All.Add(w);
            }
            if (l2.All.Count > 0 && Can) s_looks.Add(l2);
        }

        public static void Tick()
        {
            if (s_looks.Count == 0) return;
            Look l = s_looks[0];
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            while ((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency < MsPerFrame)
            {
                if (l.At >= l.All.Count)
                {
                    if (l.Changed && ++l.Round < MostRounds) { l.At = 0; l.Changed = false; continue; }
                    s_looks.RemoveAt(0);
                    Finish(l);
                    return;
                }
                WearNTear w = l.All[l.At++];
                if (!w || w.m_nview == null || !w.m_nview.IsValid()) continue;
                if (!w.m_nview.IsOwner()) w.m_nview.ClaimOwnership(); // a neighbour's support is only known where it's run
                float before = (float)s_support.GetValue(w);
                s_update(w);
                if (Mathf.Abs((float)s_support.GetValue(w) - before) > 0.05f) l.Changed = true;
            }
        }

        private static void Finish(Look l)
        {
            int held = 0;
            bool fall = VillagerConfig.BlueprintsCanFall.Value;
            foreach (WearNTear w in l.All)
            {
                if (!w || w.m_nview == null || !w.m_nview.IsValid()) continue;
                bool ok = s_have(w);
                if (!ok) held++;
                if (!ok && !fall) { w.m_nview.GetZDO().Set(BuildMarks.K_Holds, 2); continue; }
                w.m_nview.GetZDO().Set(BuildMarks.K_Holds, 1);
                w.m_noSupportWear = true;
            }
            Plugin.Log.LogInfo($"Villagers: {l.Name}: {l.All.Count} pieces looked over in {l.Round + 1} rounds, {held} wouldn't hold by themselves" + (held > 0 ? fall ? " and fall" : " and are kept up" : ""));
        }
    }
}
