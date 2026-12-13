using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace Villagers
{
    /// <summary>
    /// 0.67.0: stairs and ladders joined into the villager walking map, so the game's own path search (ours and the
    /// game's AI) goes up and down them instead of finding no way, or a way that ends at the bottom.
    ///
    /// - Stair and ladder pieces are noted as they come into the world (by name, then looked at properly).
    /// - Every 4 s, ones within 64 m of a villager get a "this connects" link from the floor at one end to the floor at
    ///   the other, both ways, on the villager walking map only. A piece whose ends can't be found yet (the map there
    ///   isn't built yet) is tried again later, at most 5 times, and again after the next building change.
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
        private static readonly Dictionary<Piece, int> s_tries = new Dictionary<Piece, int>();
        private static int s_agentId = int.MinValue, s_buildSeen = -1;
        private static float s_at;
        private static int s_mask;
        public static int Stairs, Ladders, TilesRefreshed;

        internal static void ResetWorld()
        {
            RemoveAll();
            s_candidates.Clear();
            s_known.Clear();
            s_tries.Clear();
            s_at = 0f;
        }

        private static void RemoveAll()
        {
            foreach (Link l in s_links.Values) NavMesh.RemoveLink(l.Inst);
            s_links.Clear();
            Stairs = Ladders = 0;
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

        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.OnPlaced))]
        private static class Placed { private static void Postfix(WearNTear __instance) => Refresh(__instance.transform.position); }

        [HarmonyPatch(typeof(WearNTear), "Destroy")]
        private static class Gone { private static void Prefix(WearNTear __instance) => Refresh(__instance.transform.position); }

        /// <summary>The walking map's tile here is built again at the next search; old paths through here are forgotten.</summary>
        private static void Refresh(Vector3 pos)
        {
            try
            {
                Pathfinding pf = Pathfinding.instance;
                if (pf == null) return;
                RefreshTile(pf, pos, Pathfinding.AgentType.Humanoid);
                if (VillagerNavMesh.Ready) RefreshTile(pf, pos, VillagerNavMesh.Agent);
                PathBudget.ForgetAll();
            }
            catch (Exception e) { VLog.Once("nav-refresh", "Couldn't refresh the walking map after building: " + e.Message); }
        }

        private static void RefreshTile(Pathfinding pf, Vector3 pos, Pathfinding.AgentType agent)
        {
            if (pf.m_tiles.TryGetValue(pf.GetTile(pos, agent), out Pathfinding.NavMeshTile t)) { t.m_buildTime = -1000f; TilesRefreshed++; }
        }

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + 4f;
            try { Scan(); }
            catch (Exception e) { VLog.Once("nav-links", "Couldn't join stairs and ladders into the walking map: " + e.Message); }
        }

        private static void Scan()
        {
            if (!VillagerNavMesh.Ready || !VillagerConfig.StairLinks.Value || !VillagerConfig.VillagerNavMesh.Value)
            {
                if (s_links.Count > 0) RemoveAll();
                return;
            }
            if (VillagerNavMesh.AgentId != s_agentId) { RemoveAll(); s_agentId = VillagerNavMesh.AgentId; s_tries.Clear(); }
            if (BuildWatch.Version != s_buildSeen) { s_buildSeen = BuildWatch.Version; s_tries.Clear(); }

            List<Piece> gone = null;
            foreach (var kv in s_links)
                if (kv.Key == null) (gone ?? (gone = new List<Piece>())).Add(kv.Key);
            if (gone != null)
                foreach (Piece p in gone)
                {
                    Link l = s_links[p];
                    NavMesh.RemoveLink(l.Inst);
                    if (!ReferenceEquals(l.Ladder, null)) Ladders--; else Stairs--;
                    s_links.Remove(p);
                }
            s_candidates.RemoveAll(p => p == null);
            s_known.RemoveWhere(p => p == null);
            if (Villager.Instances.Count == 0) return;

            int tries = 0;
            foreach (Piece p in s_candidates)
            {
                if (tries >= 30) break;
                if (s_links.ContainsKey(p) || (s_tries.TryGetValue(p, out int n) && n >= 5)) continue;
                if (p.m_nview == null || !p.m_nview.IsValid() || !NearVillager(p.transform.position)) continue;
                tries++;
                if (!Make(p)) s_tries[p] = n + 1;
            }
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
                if (!Snap(ladder.transform.position, 1.5f, out a) || !Snap(ladder.m_targetPos.position, 1.5f, out b)) return false;
            }
            else
            {
                if (!StairEnds(p, out Vector3 low, out Vector3 high)) return false;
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
            if (ladder != null) Ladders++; else Stairs++;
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
        private static bool StairEnds(Piece p, out Vector3 low, out Vector3 high)
        {
            low = high = Vector3.zero;
            if (s_mask == 0) s_mask = LayerMask.GetMask("piece", "terrain", "static_solid", "Default", "piece_nonsolid");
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
            foreach (Vector3 axis0 in new[] { fwd, right })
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
            high = Floor(hiOut, bestHiY, 0.5f, 0.4f) ?? (centre + bestAxis * bestHiT + Vector3.up * bestHiY);
            low = Floor(loOut, bestLoY, 0.4f, 0.8f) ?? (centre + bestAxis * bestLoT + Vector3.up * bestLoY);
            return true;
        }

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
