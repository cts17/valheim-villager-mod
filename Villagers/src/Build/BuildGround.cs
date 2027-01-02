using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The ground under a building: whether there's room, clearing what grows there, and levelling it the way the hoe does, so
    /// it's saved with the world like any hoeing. Done by the game of whoever places the building, a little each frame.
    /// </summary>
    internal static class BuildGround
    {
        internal static float Water => ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;

        internal static bool Height(float x, float z, out float y)
        {
            y = 0f;
            var at = new Vector3(x, 0f, z);
            Heightmap h = Heightmap.FindHeightmap(at);
            return h != null && h.GetWorldHeight(at, out y);
        }

        // ---------- is there room? ----------

        private static readonly Collider[] s_hits = new Collider[256];

        /// <summary>Why it can't stand here, or "". The pieces that stand here already just as the plan has them go in same, by number.</summary>
        internal static string Trouble(BuildSite site, IList<PlanPart> parts, List<PlanBox> boxes, Vector3 at, float yaw, Dictionary<int, Piece> same)
        {
            same.Clear();
            Player me = Player.m_localPlayer;
            if (Vector3.Distance(site.transform.position, at) > BuildSite.Far + Extent(parts)) return "Too far from the " + "sign";
            HashSet<long> cells = PlanGround.Cells(boxes);
            if (cells.Count == 0) return "Nothing of it can be built";
            float lo = boxes.Min(b => b.Bottom), hi = boxes.Max(b => b.Top);
            int n = 0;
            foreach (long k in cells)
            {
                if (n++ % 7 != 0) continue; // every few metres is enough for these
                var p = new Vector3(PlanGround.X(k) + 0.5f, at.y, PlanGround.Z(k) + 0.5f);
                if (!PrivateArea.CheckAccess(p, 0f, false, false) || Wards.Blocks(p, me.GetPlayerID())) return "Warded";
                if (Location.IsInsideNoBuildLocation(p)) return "Nothing may be built here";
                if (!Height(p.x, p.z, out _)) return "Too far away";
            }

            // what stands there
            var places = new Dictionary<long, List<int>>();
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < parts.Count; i++)
            {
                Vector3 p = at + turn * PlanParts.Pos(parts[i]);
                long k = PlanGround.Key(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
                if (!places.TryGetValue(k, out List<int> l)) places[k] = l = new List<int>();
                l.Add(i);
            }
            var near = new List<Piece>();
            Piece.GetAllPiecesInRadius(at, Extent(parts) + 4f, near);
            int inWay = 0;
            foreach (Piece p in near)
            {
                if (!p || p.gameObject == site.gameObject || p.m_nview == null || !p.m_nview.IsValid()) continue;
                int twin = Twin(p, parts, places, at, turn);
                if (twin >= 0 && !same.ContainsKey(twin)) { same[twin] = p; continue; }
                Vector3 q = p.transform.position;
                if (q.y < lo - 0.3f || q.y > hi + 0.3f || (q - site.transform.position).sqrMagnitude < 2.25f) continue;
                if (!cells.Contains(PlanGround.Key(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.z)))) continue;
                if (p.GetComponent<AreaMarker>() != null || p.GetComponent<RoleSign>() != null) continue;
                inWay++;
            }
            if (inWay > 0) return inWay == 1 ? "Something you built is in the way" : $"{inWay} pieces already stand in the way";
            return Rock(cells, lo, hi) ? "A big rock is in the way" : "";
        }

        internal static float Extent(IList<PlanPart> parts) { float r = 0f; foreach (PlanPart p in parts) r = Mathf.Max(r, Mathf.Sqrt(p.X * p.X + p.Z * p.Z)); return r; }

        /// <summary>The plan's piece that this one already is: of the same kind, within 15 cm, turned the same.</summary>
        private static int Twin(Piece p, IList<PlanPart> parts, Dictionary<long, List<int>> places, Vector3 at, Quaternion turn)
        {
            Vector3 q = p.transform.position;
            int x = Mathf.RoundToInt(q.x), z = Mathf.RoundToInt(q.z);
            string name = null;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!places.TryGetValue(PlanGround.Key(x + dx, z + dz), out List<int> l)) continue;
                    foreach (int i in l)
                    {
                        if ((at + turn * PlanParts.Pos(parts[i]) - q).sqrMagnitude > 0.15f * 0.15f) continue;
                        name = name ?? Utils.GetPrefabName(p.gameObject);
                        if (parts[i].Prefab == name && Quaternion.Angle(turn * PlanParts.Rot(parts[i]), p.transform.rotation) < 8f) return i;
                    }
                }
            return -1;
        }

        /// <summary>An ore vein or a boulder: too much to take away for nothing.</summary>
        private static bool Rock(HashSet<long> cells, float lo, float hi)
        {
            foreach (GameObject go in Growing(cells, lo, hi, true)) if (go != null) return true;
            return false;
        }

        /// <summary>What nature put on those squares: big rocks, or everything else (trees, bushes, stumps, stones).</summary>
        private static IEnumerable<GameObject> Growing(HashSet<long> cells, float lo, float hi, bool big)
        {
            var seen = new HashSet<GameObject>();
            int mask = ~LayerMask.GetMask("UI", "terrain", "skybox", "Water", "WaterVolume", "effect", "ghost", "character", "character_net", "character_ghost", "character_noenv", "hitbox", "weapon", "smoke", "item");
            foreach (long k in cells)
            {
                int x = PlanGround.X(k), z = PlanGround.Z(k);
                if ((x & 1) != 0 || (z & 1) != 0) continue; // looked at 2 m at a time
                int n = Physics.OverlapBoxNonAlloc(new Vector3(x + 1f, (lo + hi) / 2f, z + 1f), new Vector3(1f, Mathf.Max(0.5f, (hi - lo) / 2f), 1f), s_hits, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    ZNetView v = s_hits[i] ? s_hits[i].GetComponentInParent<ZNetView>() : null;
                    if (v == null || !v.IsValid() || !seen.Add(v.gameObject) || !Natural(v.gameObject)) continue;
                    if (IsBig(v.gameObject) == big) yield return v.gameObject;
                }
            }
        }

        private static bool Natural(GameObject go)
        {
            if (go.GetComponent<Piece>() != null || go.GetComponent<Character>() != null || go.GetComponent<ItemDrop>() != null || go.GetComponentInChildren<Container>() != null) return false;
            return go.GetComponent<TreeBase>() != null || go.GetComponent<TreeLog>() != null || go.GetComponentInChildren<MineRock>() != null || go.GetComponentInChildren<MineRock5>() != null
                || go.GetComponent<Destructible>() != null || go.GetComponent<Pickable>() != null;
        }

        private static bool IsBig(GameObject go)
        {
            if (go.GetComponentInChildren<MineRock>() != null || go.GetComponentInChildren<MineRock5>() != null) return true;
            Destructible d = go.GetComponent<Destructible>();
            return d != null && d.m_spawnWhenDestroyed != null && (d.m_spawnWhenDestroyed.GetComponentInChildren<MineRock5>() != null || d.m_spawnWhenDestroyed.GetComponentInChildren<MineRock>() != null);
        }

        // ---------- getting it ready ----------

        /// <summary>Clears and, when asked, levels the ground a building covers, over some seconds.</summary>
        internal static void Ready(List<PlanBox> boxes, float y, bool level)
        {
            if (Plugin.Instance != null) Plugin.Instance.StartCoroutine(Work(boxes, y, level));
        }

        private static IEnumerator Work(List<PlanBox> boxes, float y, bool level)
        {
            // what reaches down to the ground, and the rooms it walls in
            HashSet<long> foot = PlanGround.Cells(boxes.Where(b => b.Bottom < y + 1f));
            PlanGround.Fill(foot);
            HashSet<long> all = PlanGround.Cells(boxes);
            all.UnionWith(foot);
            float hi = boxes.Count > 0 ? boxes.Max(b => b.Top) : y + 4f;
            List<GameObject> gone = null;
            Safe(() => gone = Growing(all, y - 2f, hi, false).ToList());
            int n = 0;
            foreach (GameObject go in gone ?? new List<GameObject>())
            {
                Safe(() =>
                {
                    ZNetView v = go ? go.GetComponent<ZNetView>() : null;
                    if (v == null || !v.IsValid()) return;
                    v.ClaimOwnership();
                    ZNetScene.instance.Destroy(go);
                });
                if (++n % 4 == 0) yield return null;
            }
            if (!level) yield break;

            // never under or beside water: a quay stands in it
            foot.RemoveWhere(k => !Height(PlanGround.X(k) + 0.5f, PlanGround.Z(k) + 0.5f, out float h) || h < Water + 0.2f);
            if (foot.Count == 0) yield break;
            // the land round it first, as steps from the building's height to its own
            Dictionary<long, int> round = PlanGround.Around(foot, 5);
            var steps = new List<Vector3>();
            foreach (KeyValuePair<long, int> kv in round)
            {
                int x = PlanGround.X(kv.Key), z = PlanGround.Z(kv.Key);
                if (kv.Value < 3 || ((x + z) & 1) != 0 || x % 2 != 0 || !Height(x + 0.5f, z + 0.5f, out float h) || h < Water + 0.2f || Mathf.Abs(h - y) < 0.4f) continue;
                if (PieceGrid.AnyWithin(new Vector3(x + 0.5f, h, z + 0.5f), 3f)) continue; // not under what someone built beside it
                steps.Add(new Vector3(x + 0.5f, Mathf.Lerp(y, h, kv.Value / 6f), z + 0.5f));
            }
            n = 0;
            foreach (Vector3 s in steps) { Safe(() => Level(s, 2f)); if (++n % 2 == 0) yield return null; }
            foreach (KeyValuePair<float, float> c in PlanGround.Circles(foot, 2.5f))
            {
                Safe(() => Level(new Vector3(c.Key, y, c.Value), 2.5f));
                Safe(() => Bare(new Vector3(c.Key, y, c.Value), 2f));
                yield return null;
            }
        }

        private static void Safe(Action a)
        {
            try { a(); }
            catch (Exception e) { VLog.Once("plan-ground", "Villagers: getting the ground ready for a building failed somewhere, the building goes on: " + e); }
        }

        private static void Op(Vector3 at, Action<TerrainOp.Settings> set)
        {
            var op = new TerrainOp.Settings { m_level = false, m_raise = false, m_smooth = false, m_paintCleared = false };
            set(op);
            // straight to the land's own record: what the game sends round names a tool it knows, like the hoe, and drops any other
            var maps = new List<Heightmap>();
            Heightmap.FindHeightmap(at, op.GetRadius() + 1f, maps);
            foreach (Heightmap map in maps)
            {
                TerrainComp land = map != null ? map.GetAndCreateTerrainCompiler() : null;
                if (land == null || land.m_nview == null || !land.m_nview.IsValid()) continue;
                if (!land.m_nview.IsOwner()) land.m_nview.ClaimOwnership();
                land.DoOperation(at, Vector3.zero, op);
            }
        }

        private static void Level(Vector3 at, float r) => Op(at, s => { s.m_level = true; s.m_levelRadius = r; });

        /// <summary>Earth, so no grass grows through the floor.</summary>
        private static void Bare(Vector3 at, float r) => Op(at, s => { s.m_paintCleared = true; s.m_paintType = TerrainModifier.PaintType.Dirt; s.m_paintRadius = r; });
    }
}
