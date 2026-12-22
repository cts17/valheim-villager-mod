using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace Villagers
{
    /// <summary>
    /// Stairs and ladders joined into the villager walking map, so the game's own path search (ours and the
    /// game's AI) goes up and down them instead of finding no way, or a way that ends at the bottom.
    ///
    /// - Stair and ladder pieces are noted as they come into the world (by name, then looked at properly).
    /// - Every 4 s, ones within 64 m of a villager get a "this connects" link from the floor at one end to the floor at
    ///   the other, both ways, on the villager walking map only. A piece whose ends can't be found yet (the map there
    ///   isn't built yet) is tried again later, at most 5 times, and again after the next building change.
    /// - A pass looks at up to 30 pieces as before, but spread over frames within a time limit per frame
    ///   (0.5 ms on Balanced), instead of all in one frame (that was the 7 ms "stairs and ladders" stutter). A piece that
    ///   failed is tried again after a growing wait (8 s, 16 s, ... up to 2 minutes) and at once when something is built
    ///   or taken down within 8 m of it, instead of every piece starting over whenever any piece anywhere loaded in.
    /// - A ladder on a path is climbed by the mover (the game's ladders only take you up; villagers use them both ways).
    /// - Building or taking down a piece also makes the walking map under it be built again at the next search, rather
    ///   than up to 5 s later (the game's own rule).
    /// </summary>
    internal static class NavLinks
    {
        private class Link { public NavMeshLinkInstance Inst; public Vector3 A, B; public Ladder Ladder; }

        private static readonly List<Piece> s_candidates = new List<Piece>();
        private static readonly HashSet<Piece> s_known = new HashSet<Piece>();
        private static readonly Dictionary<Piece, Link> s_links = new Dictionary<Piece, Link>();
        // failed tries per piece and when it may be tried again
        private class Tries { public int N; public float Next; }
        private static readonly Dictionary<Piece, Tries> s_tries = new Dictionary<Piece, Tries>();
        private static readonly List<Piece> s_gone = new List<Piece>();
        private static int s_agentId = int.MinValue;
        private static float s_at;
        private static int s_cursor, s_passLeft; // where this pass is, and how many tries it has left
        private const int TriesPerPass = 30;
        private const float RetryNear = 8f;
        private static readonly System.Diagnostics.Stopwatch s_watch = new System.Diagnostics.Stopwatch();
        private static int s_mask;
        public static int Ladders;

        internal static void ResetWorld()
        {
            RemoveAll();
            s_candidates.Clear();
            s_known.Clear();
            s_tries.Clear();
            s_hooked.Clear();
            s_noticed.Clear();
            s_at = 0f;
            s_cursor = s_passLeft = 0;
        }

        private static void RemoveAll()
        {
            foreach (Link l in s_links.Values) NavMesh.RemoveLink(l.Inst);
            s_links.Clear();
        }

        [HarmonyPatch(typeof(Piece), "Awake")]
        private static class Seen
        {
            private static void Postfix(Piece __instance)
            {
                string n = __instance.gameObject.name;
                if (n.IndexOf("stair", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("ladder", StringComparison.OrdinalIgnoreCase) < 0) return;
                if (s_known.Add(__instance)) s_candidates.Add(__instance);
            }
        }

        // The game calls these only where the piece was built and where it is run, which needn't be the game running the
        // villagers. In a settlement the others learn of it from its piece list (Noticed); outside one, only these.
        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.OnPlaced))]
        private static class Placed { private static void Postfix(WearNTear __instance) => Here(__instance.transform.position); }

        [HarmonyPatch(typeof(WearNTear), "Destroy")]
        private static class Gone { private static void Prefix(WearNTear __instance) => Here(__instance.transform.position); }

        private const float HookedFor = 8f;
        private static readonly Dictionary<Vector3Int, float> s_hooked = new Dictionary<Vector3Int, float>(); // seen by the hooks: when
        private static readonly Queue<Vector3> s_noticed = new Queue<Vector3>();

        private static Vector3Int Spot(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));

        private static void Here(Vector3 pos)
        {
            if (s_hooked.Count > 500) s_hooked.Clear();
            s_hooked[Spot(pos)] = Time.time;
            Refresh(pos);
        }

        /// <summary>
        /// A settlement's piece list found a piece built, moved or taken down here, whichever game did it. Done from Tick, a
        /// few a frame, and left out when the hooks above have just seen it.
        /// </summary>
        internal static void Noticed(Vector3 pos)
        {
            if (s_hooked.TryGetValue(Spot(pos), out float at) && Time.time - at < HookedFor) return;
            s_noticed.Enqueue(pos);
        }

        private static void TakeNoticed()
        {
            if (s_noticed.Count == 0) return;
            s_watch.Reset();
            s_watch.Start();
            do Refresh(s_noticed.Dequeue());
            while (s_noticed.Count > 0 && s_watch.Elapsed.TotalMilliseconds < BudgetMs);
        }

        /// <summary>The walking map's tile here is built again at the next search; old paths through here are forgotten.</summary>
        private static void Refresh(Vector3 pos)
        {
            try
            {
                Pathfinding pf = Pathfinding.instance;
                if (pf == null) return;
                RefreshTile(pf, pos, Pathfinding.AgentType.Humanoid);
                if (VillagerNavMesh.Ready) RefreshTile(pf, pos, VillagerNavMesh.Agent);
                PathBudget.ForgetNear(pos, RetryNear); // only ways that pass near the change
                RetryAround(pos);                      // stairs here that failed may link now
                WayGraph.Changed(pos);                 // the way graph's walks near it are looked at again
            }
            catch (Exception e) { VLog.Once("nav-refresh", "Couldn't refresh the walking map after building: " + e.Message); }
        }

        private static void RefreshTile(Pathfinding pf, Vector3 pos, Pathfinding.AgentType agent)
        {
            if (pf.m_tiles.TryGetValue(pf.GetTile(pos, agent), out Pathfinding.NavMeshTile t)) { t.m_buildTime = -1000f; }
        }

        internal static void Tick()
        {
            try
            {
                TakeNoticed();
                if (Time.time >= s_at) { s_at = Time.time + 4f; StartPass(); }
                if (s_passLeft > 0) ScanSome(BudgetMs);
            }
            catch (Exception e) { s_passLeft = 0; VLog.Once("nav-links", "Couldn't join stairs and ladders into the walking map: " + e.Message); }
        }

        /// <summary>Milliseconds of a frame the stair and ladder checks may take (at least one check runs).</summary>
        private static double BudgetMs => Perf.High ? 1.0 : Perf.Low ? 0.25 : 0.5;

        /// <summary>Every 4 s: drop links whose piece is gone, then start a pass over the candidates.</summary>
        private static void StartPass()
        {
            s_passLeft = 0;
            if (!VillagerNavMesh.Ready || !VillagerConfig.StairLinks.Value || !VillagerConfig.VillagerNavMesh.Value)
            {
                if (s_links.Count > 0) RemoveAll();
                return;
            }
            if (VillagerNavMesh.AgentId != s_agentId) { RemoveAll(); s_agentId = VillagerNavMesh.AgentId; s_tries.Clear(); }

            s_gone.Clear();
            foreach (var kv in s_links)
                if (kv.Key == null) s_gone.Add(kv.Key);
            foreach (Piece p in s_gone)
            {
                Link l = s_links[p];
                NavMesh.RemoveLink(l.Inst);
                if (!ReferenceEquals(l.Ladder, null)) Ladders--;
                s_links.Remove(p);
            }
            s_gone.Clear();
            foreach (var kv in s_tries)
                if (kv.Key == null) s_gone.Add(kv.Key);
            foreach (Piece p in s_gone) s_tries.Remove(p);
            s_gone.Clear();
            s_candidates.RemoveAll(IsGone);
            s_known.RemoveWhere(IsGone);
            if (Villager.Instances.Count == 0) return;
            s_cursor = 0;
            s_passLeft = TriesPerPass;
        }

        private static readonly Predicate<Piece> IsGone = p => p == null;

        /// <summary>Goes on with this pass until the frame's time is spent (one try at least).</summary>
        private static void ScanSome(double budgetMs)
        {
            s_watch.Reset();
            s_watch.Start();
            float now = Time.time;
            while (s_passLeft > 0 && s_cursor < s_candidates.Count)
            {
                if (s_watch.Elapsed.TotalMilliseconds >= budgetMs) return;
                Piece p = s_candidates[s_cursor++];
                if (p == null || s_links.ContainsKey(p)) continue;
                s_tries.TryGetValue(p, out Tries t);
                if (t != null && now < t.Next) continue;
                if (p.m_nview == null || !p.m_nview.IsValid() || !NearVillager(p.transform.position)) continue;
                s_passLeft--;
                if (Make(p)) { s_tries.Remove(p); continue; }
                if (t == null) s_tries[p] = t = new Tries();
                t.N++;
                t.Next = now + Mathf.Min(120f, 4f * (1 << Mathf.Min(t.N, 5))); // 8, 16, 32, 64, 120 s
            }
            s_passLeft = 0; // went through every candidate
        }

        /// <summary>Something was built or taken down here: stairs and ladders near it that failed are tried again soon.</summary>
        private static void RetryAround(Vector3 pos)
        {
            if (s_tries.Count == 0) return;
            float r2 = RetryNear * RetryNear;
            foreach (var kv in s_tries)
                if (kv.Key != null && (kv.Key.transform.position - pos).sqrMagnitude < r2) kv.Value.Next = 0f;
        }

        private static bool NearVillager(Vector3 pos)
        {
            foreach (Villager v in Villager.Instances)
                if (v != null && (v.transform.position - pos).sqrMagnitude < 64f * 64f) return true;
            return false;
        }

        private static bool Make(Piece p)
        {
            Vector3 a, b;
            Ladder ladder = p.GetComponentInChildren<Ladder>();
            if (ladder != null)
            {
                if (ladder.m_targetPos == null) return false;
                WayGraph.Lift(p, ladder.transform.position, ladder.m_targetPos.position, ladder); // the graph keeps it even if the map can't
                if (!Snap(ladder.transform.position, 1.5f, out a) || !Snap(ladder.m_targetPos.position, 1.5f, out b)) return false;
            }
            else
            {
                if (!StairEnds(p, out Vector3 low, out Vector3 high)) return false;
                WayGraph.Lift(p, low, high, null); // the graph keeps it even if the map can't
                if (!Snap(low, 1f, out a) || !Snap(high, 1f, out b)) return false;
            }
            if (b.y - a.y < 0.9f) return false;
            NavMeshLinkInstance inst = NavMesh.AddLink(new NavMeshLinkData
            {
                startPosition = a,
                endPosition = b,
                width = 0f,
                bidirectional = true,
                agentTypeID = s_agentId,
                area = 0,
                costModifier = -1f,
            });
            if (!NavMesh.IsLinkValid(inst)) return false;
            s_links[p] = new Link { Inst = inst, A = a, B = b, Ladder = ladder };
            if (ladder != null) Ladders++;
            return true;
        }

        private static bool Snap(Vector3 p, float range, out Vector3 at)
        {
            at = p;
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, range, new NavMeshQueryFilter { agentTypeID = s_agentId, areaMask = NavMesh.AllAreas }))
                return false;
            if (Mathf.Abs(hit.position.y - p.y) > 0.8f) return false;
            at = hit.position;
            return true;
        }

        /// <summary>
        /// The floor just past the bottom and the top of a stair piece. Looks down along the piece's two flat axes for
        /// where its own surface starts and ends; the axis that rises most is the way up.
        /// </summary>
        // a stair piece's shape, kept per prefab in the piece's own space, so the next stair of the same kind is
        // checked with four rays instead of measured with about seventy. Kept only from a stair measured whole (its
        // surface rose nearly its full height, and floor was found past both ends).
        private sealed class StairShape
        {
            public Vector3 LowTop, HighTop; // the first and last points of its own surface along the way up, local
        }

        private static readonly Dictionary<string, StairShape> s_shapes = new Dictionary<string, StairShape>();

        private static bool StairEnds(Piece p, out Vector3 low, out Vector3 high)
        {
            low = high = Vector3.zero;
            if (s_mask == 0) s_mask = LayerMask.GetMask("piece", "terrain", "static_solid", "Default", "piece_nonsolid");
            string kind = Utils.GetPrefabName(p.gameObject);
            if (s_shapes.TryGetValue(kind, out StairShape shape) && QuickEnds(p, shape, out low, out high))
            {
                return true;
            }
            return MeasureEnds(p, kind, out low, out high);
        }

        /// <summary>The kept shape placed on this stair: both ends confirmed on its own surface, floor past both.</summary>
        private static bool QuickEnds(Piece p, StairShape shape, out Vector3 low, out Vector3 high)
        {
            low = high = Vector3.zero;
            Transform tr = p.transform;
            Vector3 lo = tr.TransformPoint(shape.LowTop), hi = tr.TransformPoint(shape.HighTop);
            if (!OnOwnSurface(p, lo) || !OnOwnSurface(p, hi)) return false;
            Vector3 dir = hi - lo; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return false;
            dir.Normalize();
            Vector3? h = Floor(hi + dir * 0.45f, hi.y, 0.5f, 0.4f);
            Vector3? l = Floor(lo - dir * 0.45f, lo.y, 0.4f, 0.8f);
            if (h == null || l == null) return false; // something odd here: measure it the long way
            high = h.Value;
            low = l.Value;
            return true;
        }

        /// <summary>True when a ray down onto this point meets this piece's own surface within 0.3 m of it.</summary>
        private static bool OnOwnSurface(Piece p, Vector3 at)
        {
            Vector3 from = at + Vector3.up * 0.6f;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 1.2f, s_mask, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(hit.point.y - at.y) > 0.3f) return false;
            return hit.collider.GetComponentInParent<Piece>() == p;
        }

        private static bool MeasureEnds(Piece p, string kind, out Vector3 low, out Vector3 high)
        {
            low = high = Vector3.zero;
            Bounds bb = default;
            bool any = false;
            foreach (Collider c in p.GetComponentsInChildren<Collider>())
            {
                if (c == null || c.isTrigger) continue;
                if (!any) { bb = c.bounds; any = true; } else bb.Encapsulate(c.bounds);
            }
            if (!any || bb.size.y < 0.9f) return false;
            float reach = Mathf.Min(4f, Mathf.Max(bb.extents.x, bb.extents.z) + 0.5f);
            float top = bb.max.y + 0.3f;
            Vector3 centre = new Vector3(bb.center.x, 0f, bb.center.z);

            float bestRise = 0f;
            Vector3 bestAxis = Vector3.zero;
            float bestLoT = 0f, bestHiT = 0f, bestLoY = 0f, bestHiY = 0f;
            Vector3 fwd = p.transform.forward; fwd.y = 0f;
            Vector3 right = p.transform.right; right.y = 0f;
            s_axes[0] = fwd; s_axes[1] = right;
            foreach (Vector3 axis0 in s_axes)
            {
                if (axis0.sqrMagnitude < 0.01f) continue;
                Vector3 axis = axis0.normalized;
                float firstT = 0f, lastT = 0f, firstY = 0f, lastY = 0f;
                bool seen = false;
                for (float t = -reach; t <= reach; t += 0.25f)
                {
                    Vector3 from = centre + axis * t; from.y = top;
                    if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, bb.size.y + 0.6f, s_mask, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider.GetComponentInParent<Piece>() != p) continue;
                    if (!seen) { firstT = t; firstY = hit.point.y; seen = true; }
                    lastT = t; lastY = hit.point.y;
                }
                if (!seen) continue;
                float rise = Mathf.Abs(lastY - firstY);
                if (rise <= bestRise) continue;
                bestRise = rise; bestAxis = axis;
                if (lastY >= firstY) { bestLoT = firstT; bestLoY = firstY; bestHiT = lastT; bestHiY = lastY; }
                else { bestLoT = lastT; bestLoY = lastY; bestHiT = firstT; bestHiY = firstY; }
            }
            if (bestRise < 0.9f) return false;

            float outSign = Mathf.Sign(bestHiT - bestLoT);
            Vector3 hiOut = centre + bestAxis * (bestHiT + outSign * 0.45f);
            Vector3 loOut = centre + bestAxis * (bestLoT - outSign * 0.45f);
            Vector3? hiFloor = Floor(hiOut, bestHiY, 0.5f, 0.4f), loFloor = Floor(loOut, bestLoY, 0.4f, 0.8f);
            Vector3 hiTop = centre + bestAxis * bestHiT + Vector3.up * bestHiY, loTop = centre + bestAxis * bestLoT + Vector3.up * bestLoY;
            high = hiFloor ?? hiTop;
            low = loFloor ?? loTop;
            // a stair measured whole gives its shape to the rest of its kind.
            if (hiFloor != null && loFloor != null && bestRise >= bb.size.y * 0.7f && !s_shapes.ContainsKey(kind))
                s_shapes[kind] = new StairShape { LowTop = p.transform.InverseTransformPoint(loTop), HighTop = p.transform.InverseTransformPoint(hiTop) };
            return true;
        }

        private static readonly Vector3[] s_axes = new Vector3[2];

        /// <summary>The floor at a flat spot, within 'above' over or 'below' under a height; null if none.</summary>
        private static Vector3? Floor(Vector3 flat, float y, float above, float below)
        {
            Vector3 from = new Vector3(flat.x, y + 1.2f, flat.z);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 1.2f + below, s_mask, QueryTriggerInteraction.Ignore)) return null;
            if (hit.point.y > y + above) return null;
            return hit.point;
        }

        /// <summary>For the mover: the ladder whose link joins these two corners of a path (either way), or null.</summary>
        internal static Ladder LadderBetween(Vector3 a, Vector3 b)
        {
            if (Ladders <= 0) return null;
            foreach (Link l in s_links.Values)
            {
                if (l.Ladder == null) continue;
                if (((a - l.A).sqrMagnitude < 1.44f && (b - l.B).sqrMagnitude < 1.44f) || ((a - l.B).sqrMagnitude < 1.44f && (b - l.A).sqrMagnitude < 1.44f))
                    return l.Ladder;
            }
            return null;
        }

        /// <summary>Fills one entry per corner: the ladder to climb from that corner to the next, or null. Empty if none.</summary>
        internal static void MarkLadders(List<Vector3> path, List<Component> into)
        {
            into.Clear();
            if (Ladders <= 0 || path.Count < 2) return;
            bool any = false;
            for (int i = 0; i < path.Count; i++)
            {
                Ladder l = i < path.Count - 1 ? LadderBetween(path[i], path[i + 1]) : null;
                into.Add(l);
                any |= l != null;
            }
            if (!any) into.Clear();
        }
    }
}
