using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 3: a building sign. Hang it in a building and press E to say what the building is for.
    /// The building is every piece within the sign's reach that is under a roof (Farm and Market skip the roof check)
    /// and closer to this sign than to any other. Once a settlement has signs, villagers only use chests in signed
    /// buildings (never a House's), cooks cook in the Tavern, the trader stands at the Market, farmers store in the Farm,
    /// and the Storehouse sign holds the settlement's stock targets.
    /// It is a copy of the game's wooden sign, so the role and name show on its face.
    /// </summary>
    public class RoleSign : MonoBehaviour, TextReceiver
    {
        public const string PrefabName = "VLG_RoleSign";
        public enum Role { House = 0, Tavern = 1, Blacksmith = 2, Market = 3, Farm = 4, Storehouse = 5, Guardhouse = 6, Smelter = 7, Brewery = 8, Dock = 9 } // 0.25.0: smelter, brewery
        private const int RoleCount = 10; // 0.88.0: dock

        /// <summary>0.25.0: one line on who works in a building of this role, for the sign's hover.</summary>
        public static string WhoWorks(Role r)
        {
            switch (r)
            {
                case Role.Tavern: return "Cooks use only the cooking stations and cauldrons in a Tavern once there is one";
                case Role.Blacksmith: return "Blacksmiths craft only at the forges and workbenches in a Blacksmith";
                case Role.Market: return "Traders stand and sell at the Market";
                case Role.Farm: return "Farmers and herders store their harvest here first";
                case Role.Storehouse: return "Everyone stores here when their own building has no room";
                case Role.Smelter: return "Stokers feed only the smelters, kilns and furnaces in a Smelter once there is one";
                case Role.Brewery: return "Brewers use only the fermenters and cauldrons in a Brewery once there is one";
                case Role.Dock: return "Fishers fish off its edges; miners leave from it for the work camp and come back here by boat";
                default: return "";
            }
        }
        private static readonly float[] s_reach = { 6f, 10f, 15f };   // with no building to follow: a circle this wide
        private static readonly float[] s_spread = { 12f, 24f, 40f }; // 0.95.0: how far the building may spread from the sign
        private static readonly string[] s_reachName = { "small", "medium", "large" };

        private const string K_Role = "vlg_role";
        private const string K_Name = "vlg_bname";
        private const string K_Reach = "vlg_reach";
        private const string K_Targets = "vlg_targets";

        public static readonly List<RoleSign> All = new List<RoleSign>();

        private ZNetView m_nview;
        private Sign m_sign;
        private bool m_ghost;
        private bool m_editingTargets;

        public bool IsValid => m_nview != null && m_nview.IsValid();
        public Role CurrentRole => IsValid ? (Role)Mathf.Clamp(Zdo.GetInt(K_Role, 0), 0, RoleCount - 1) : Role.House;
        public string BuildingName => IsValid ? Zdo.GetString(K_Name, "") : "";
        public string TargetsText => IsValid ? Zdo.GetString(K_Targets, "") : "";
        private int ReachIndex => IsValid ? Mathf.Clamp(Zdo.GetInt(K_Reach, 1), 0, 2) : 1;
        /// <summary>
        /// 0.95.0: how far the building reaches from the sign: as far as its connected pieces go (see Building), or, when the
        /// sign isn't on a building, the old circle.
        /// </summary>
        public float Reach { get { EnsureBuilding(); return m_cells.Count > 0 ? m_extent : s_reach[ReachIndex]; } }
        public bool NeedsRoof => CurrentRole != Role.Farm && CurrentRole != Role.Market && CurrentRole != Role.Dock;

        public static void RegisterPiece()
        {
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, "sign");
            go.AddComponent<RoleSign>();
            var config = new PieceConfig
            {
                Name = "Building sign",
                Description = "Hang it in a building and press E to say what it's for: House, Tavern, Blacksmith, Market, Farm, Storehouse or Guardhouse. " +
                              "Villagers then use that building's chests and stations for the right jobs.",
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 2, Recover = true } }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
            Plugin.Log.LogInfo("Building sign registered");
        }

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_sign = GetComponent<Sign>();
            m_ghost = m_nview == null || m_nview.GetZDO() == null;
            if (!m_ghost) All.Add(this);
        }

        private void Start()
        {
            if (!m_ghost) Invoke(nameof(WriteLabelIfMissing), 1f);
            Settlement.PieceChanged(transform.position);
        }

        private void OnDestroy()
        {
            All.Remove(this);
            Settlement.PieceChanged(transform.position);
        }

        // ---------- which building a point belongs to ----------

        private static readonly Dictionary<Vector3Int, KeyValuePair<float, bool>> s_roof = new Dictionary<Vector3Int, KeyValuePair<float, bool>>();

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_roof.Clear();
        }


        /// <summary>Under a roof? Asked of the game's own cover check (the one beds and fires use), remembered for 30 s.</summary>
        public static bool UnderRoof(Vector3 pos)
        {
            var key = new Vector3Int(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y), Mathf.RoundToInt(pos.z));
            if (s_roof.TryGetValue(key, out var hit) && Time.time < hit.Key) return hit.Value;
            bool roof = false;
            try { Cover.GetCoverForPoint(pos + Vector3.up * 0.5f, out float _, out roof); }
            catch (System.Exception e) { VLog.Once("roof", "The roof check failed, so every piece counts as under a roof: " + e.Message); roof = true; }
            if (s_roof.Count > 4000) s_roof.Clear();
            s_roof[key] = new KeyValuePair<float, bool>(Time.time + 30f, roof);
            return roof;
        }

        /// <summary>Inside the building (or, with none, within reach), and under a roof where this role needs one.</summary>
        public bool Covers(Vector3 pos)
        {
            if (!IsValid) return false;
            EnsureBuilding();
            if (m_cells.Count > 0) { if (!InFootprint(pos)) return false; }
            else if (Vector3.Distance(transform.position, pos) > s_reach[ReachIndex]) return false;
            return !NeedsRoof || UnderRoof(pos);
        }

        // ---------- 0.95.0: the building, as the pieces connected to the sign ----------
        // From the piece the sign hangs on, every piece touching it, every piece touching those, and so on, up to
        // SpreadLimit from the sign; furniture standing on the floors counts as it touches them. The building's footprint
        // is the 1 m squares its pieces cover, with the squares they enclose (walled in along both the x and z lines).
        // Worked out again when something is built or removed nearby, when next asked.

        private bool m_buildingStale = true;
        private bool m_insideStale = true;
        private int m_buildingAs = -1;
        private readonly List<Piece> m_members = new List<Piece>();
        private readonly HashSet<long> m_cells = new HashSet<long>();
        private float m_minY, m_maxY, m_extent;
        private static int s_pieceMask;
        private static readonly Collider[] s_touch = new Collider[128];

        public float SpreadLimit => s_spread[ReachIndex];

        /// <summary>The pieces of this building (empty when the sign isn't on one).</summary>
        public List<Piece> Members { get { EnsureBuilding(); return m_members; } }

        private static long CellKey(int x, int z) => ((long)x << 32) ^ (uint)z;

        private bool InFootprint(Vector3 p)
        {
            if (p.y < m_minY - 1.5f || p.y > m_maxY + 1f) return false;
            return m_cells.Contains(CellKey(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z)));
        }

        /// <summary>The middles of the building's footprint squares, at the sign's height.</summary>
        public List<Vector3> FootprintPoints()
        {
            EnsureBuilding();
            var list = new List<Vector3>(m_cells.Count);
            foreach (long k in m_cells)
            {
                int x = (int)(k >> 32), z = (int)(k & 0xffffffffL);
                list.Add(new Vector3(x + 0.5f, transform.position.y, z + 0.5f));
            }
            return list;
        }

        private void EnsureBuilding()
        {
            int asNow = ReachIndex;
            if (!m_buildingStale && asNow == m_buildingAs) return;
            m_buildingStale = false;
            m_buildingAs = asNow;
            long t0 = PerfMeter.Begin();
            try { FindBuilding(); }
            catch (System.Exception e) { VLog.Once("sign-building", "Villagers: couldn't follow a building's pieces: " + e.Message); m_members.Clear(); m_cells.Clear(); }
            PerfMeter.End(PerfMeter.Slot.Outline, t0);
        }

        // 0.96.2: a piece's solid bounds and a collider's piece are kept between traces (pieces rarely move), so tracing a
        // big building no longer gathers every piece's colliders again each time.
        private class Solid { public Vector3 At; public bool Any; public Bounds B; }
        private static readonly Dictionary<int, Solid> s_solid = new Dictionary<int, Solid>();
        private static readonly Dictionary<int, Piece> s_colPiece = new Dictionary<int, Piece>();

        internal static void ResetCaches() { s_solid.Clear(); s_colPiece.Clear(); }

        private static bool SolidBounds(Piece p, out Bounds b)
        {
            int id = p.GetInstanceID();
            Vector3 at = p.transform.position;
            if (s_solid.TryGetValue(id, out Solid known) && (known.At - at).sqrMagnitude < 0.0001f) { b = known.B; return known.Any; }
            if (s_solid.Count > 20000) s_solid.Clear();
            bool any = SolidBoundsNow(p, out b);
            s_solid[id] = new Solid { At = at, Any = any, B = b };
            return any;
        }

        private static Piece PieceOf(Collider col)
        {
            int id = col.GetInstanceID();
            if (s_colPiece.TryGetValue(id, out Piece p) && p != null) return p;
            if (s_colPiece.Count > 40000) s_colPiece.Clear();
            p = col.GetComponentInParent<Piece>();
            s_colPiece[id] = p;
            return p;
        }

        private static bool SolidBoundsNow(Piece p, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (Collider c in p.GetComponentsInChildren<Collider>())
            {
                if (c == null || c.isTrigger || !c.enabled) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            return any;
        }

        private void FindBuilding()
        {
            m_members.Clear();
            m_cells.Clear();
            if (s_pieceMask == 0) s_pieceMask = LayerMask.GetMask("piece", "piece_nonsolid");
            Vector3 c = transform.position;
            float limit = SpreadLimit;
            var seen = new HashSet<int> { GetInstanceID() };
            var queue = new Queue<Piece>();
            void Offer(Collider col)
            {
                if (col == null) return;
                Piece p = PieceOf(col);
                if (p == null || p.gameObject == gameObject || !seen.Add(p.GetInstanceID())) return;
                if (p.GetComponent<RoleSign>() != null || p.m_nview == null || !p.m_nview.IsValid()) return;
                Vector3 d = p.transform.position - c; d.y = 0f;
                if (d.magnitude > limit) return;
                queue.Enqueue(p);
            }
            // What the sign hangs on or stands by.
            int n = Physics.OverlapSphereNonAlloc(c, 1.2f, s_touch, s_pieceMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) Offer(s_touch[i]);
            while (queue.Count > 0 && m_members.Count < 3000)
            {
                Piece p = queue.Dequeue();
                m_members.Add(p);
                if (!SolidBounds(p, out Bounds b)) continue;
                n = Physics.OverlapBoxNonAlloc(b.center, b.extents + Vector3.one * 0.15f, s_touch, Quaternion.identity, s_pieceMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) Offer(s_touch[i]);
            }
            if (m_members.Count == 0) return;

            // The footprint: the squares the pieces cover, then the squares they enclose.
            var covered = new HashSet<long>();
            m_minY = float.MaxValue; m_maxY = float.MinValue;
            int x0 = int.MaxValue, x1 = int.MinValue, z0 = int.MaxValue, z1 = int.MinValue;
            foreach (Piece p in m_members)
            {
                if (!SolidBounds(p, out Bounds b)) { Vector3 q = p.transform.position; b = new Bounds(q, Vector3.one * 0.5f); }
                m_minY = Mathf.Min(m_minY, b.min.y); m_maxY = Mathf.Max(m_maxY, b.max.y);
                int bx0 = Mathf.FloorToInt(b.min.x), bx1 = Mathf.FloorToInt(b.max.x), bz0 = Mathf.FloorToInt(b.min.z), bz1 = Mathf.FloorToInt(b.max.z);
                if ((bx1 - bx0 + 1) * (bz1 - bz0 + 1) > 400) continue; // something huge (a long beam): leave it out of the footprint
                for (int x = bx0; x <= bx1; x++)
                    for (int z = bz0; z <= bz1; z++) covered.Add(CellKey(x, z));
                x0 = Mathf.Min(x0, bx0); x1 = Mathf.Max(x1, bx1); z0 = Mathf.Min(z0, bz0); z1 = Mathf.Max(z1, bz1);
            }
            if (covered.Count == 0) return;
            var rowMin = new Dictionary<int, int>(); var rowMax = new Dictionary<int, int>();
            var colMin = new Dictionary<int, int>(); var colMax = new Dictionary<int, int>();
            foreach (long k in covered)
            {
                int x = (int)(k >> 32), z = (int)(k & 0xffffffffL);
                rowMin[z] = rowMin.TryGetValue(z, out int a) ? Mathf.Min(a, x) : x;
                rowMax[z] = rowMax.TryGetValue(z, out int bb) ? Mathf.Max(bb, x) : x;
                colMin[x] = colMin.TryGetValue(x, out int cc) ? Mathf.Min(cc, z) : z;
                colMax[x] = colMax.TryGetValue(x, out int dd) ? Mathf.Max(dd, z) : z;
            }
            m_extent = 0f;
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    long k = CellKey(x, z);
                    bool inside = covered.Contains(k)
                        || (rowMin.TryGetValue(z, out int r0) && x > r0 && x < rowMax[z] && colMin.TryGetValue(x, out int c0) && z > c0 && z < colMax[x]);
                    if (!inside) continue;
                    m_cells.Add(k);
                    float d = new Vector2(x + 0.5f - c.x, z + 0.5f - c.z).magnitude + 1f;
                    if (d > m_extent) m_extent = d;
                }
        }

        /// <summary>The sign whose building holds this point: the nearest sign that covers it.</summary>
        public static RoleSign Owning(Vector3 pos)
        {
            RoleSign best = null;
            float bestDist = float.MaxValue;
            foreach (RoleSign s in All)
            {
                if (!s || !s.IsValid) continue;
                float d = Vector3.Distance(s.transform.position, pos);
                if (d < bestDist && s.Covers(pos)) { best = s; bestDist = d; }
            }
            return best;
        }

        // ---------- what the building holds (for the hover text) ----------

        private bool m_stale = true;
        private int m_scannedAs = -1; // role and reach at the last look
        private int m_pieces, m_chests, m_beds, m_cooking, m_crafting, m_smelters, m_fires;

        /// <summary>Goes up each time something was built or removed around the building (or its reach changed).</summary>
        public int Changes { get; private set; }

        /// <summary>Something was built or removed around here: look again when next asked.</summary>
        /// <summary>The building's contents are read again; with shape, its outline is traced again too (0.96.0: only when
        /// pieces were added, removed or moved, since tracing it is the costly part).</summary>
        public void MarkStale(bool shape = true) { m_stale = true; m_insideStale = true; if (shape) m_buildingStale = true; Changes++; }

        private void ScanContents()
        {
            int scannedAs = (int)CurrentRole * 10 + ReachIndex;
            if (!m_stale && scannedAs == m_scannedAs) return;
            m_stale = false;
            m_scannedAs = scannedAs;
            m_pieces = m_chests = m_beds = m_cooking = m_crafting = m_smelters = m_fires = 0;
            foreach (Piece p in PiecesInside())
            {
                m_pieces++;
                if (p.GetComponent<Container>()) m_chests++;
                if (p.GetComponent<Bed>()) m_beds++;
                if (p.GetComponentInChildren<CookingStation>()) m_cooking++;
                if (p.GetComponent<CraftingStation>()) m_crafting++;
                if (p.GetComponent<Smelter>()) m_smelters++;
                if (p.GetComponent<Fireplace>()) m_fires++;
            }
        }

        /// <summary>0.95.0: the pieces this building holds: its connected pieces, else what's in reach and owned by it.</summary>
        // 0.96.0: what's inside is kept until the building or its contents change (MarkStale), not gathered for every ask.
        private List<Piece> m_inside;
        private int m_insideAs = -1;
        private float m_insideAt;

        public List<Piece> PiecesInside()
        {
            EnsureBuilding();
            int asNow = (int)CurrentRole * 10 + ReachIndex;
            if (m_inside != null && !m_insideStale && asNow == m_insideAs && Time.time - m_insideAt < 30f)
            {
                m_inside.RemoveAll(p => p == null);
                return m_inside;
            }
            m_insideStale = false;
            m_insideAs = asNow;
            m_insideAt = Time.time;
            var list = new List<Piece>();
            var seen = new HashSet<Piece>();
            if (m_cells.Count > 0)
            {
                foreach (Piece p in m_members)
                {
                    if (p == null) continue;
                    seen.Add(p);
                    if (!NeedsRoof || UnderRoof(p.transform.position)) list.Add(p);
                }
                // Loose furniture inside the walls that touches nothing of the building.
                var near = new List<Piece>();
                Piece.GetAllPiecesInRadius(transform.position, m_extent, near);
                foreach (Piece p in near)
                    if (p != null && p.gameObject != gameObject && seen.Add(p) && InFootprint(p.transform.position) && Owning(p.transform.position) == this) list.Add(p);
            }
            else
            {
                var around = new List<Piece>();
                Piece.GetAllPiecesInRadius(transform.position, s_reach[ReachIndex], around);
                foreach (Piece p in around)
                    if (p != null && p.gameObject != gameObject && Owning(p.transform.position) == this) list.Add(p);
            }
            m_inside = list;
            return list;
        }

        public static string RoleName(Role r) => r.ToString();

        private string Label() => BuildingName.Length > 0 ? $"{RoleName(CurrentRole)}\n{BuildingName}" : RoleName(CurrentRole);

        /// <summary>0.96.0: where gear made for villagers waits for them.</summary>
        public string PickupText()
        {
            Container c = Pickup.ChestOf(this);
            if (c == null) return "<color=#ffaa55>Pickup chest: none (put a chest in the building); gear is carried to them</color>";
            float d = Vector3.Distance(c.transform.position, transform.position);
            return Pickup.IsChosen(this) ? $"Pickup chest: the one you chose, {d:0} m from the sign"
                                         : $"Pickup chest: the one nearest the sign ({d:0} m); choose another on the Buildings tab";
        }

        public string HoverText()
        {
            if (!IsValid) return "";
            ScanContents();
            var sb = new StringBuilder();
            sb.Append($"Building sign: {RoleName(CurrentRole)}");
            if (BuildingName.Length > 0) sb.Append($" \"{BuildingName}\"");
            EnsureBuilding();
            sb.Append(m_cells.Count > 0
                ? $"\nThe whole building it's on: {m_members.Count} connected pieces (spreads up to {SpreadLimit:0} m, {s_reachName[ReachIndex]}){(NeedsRoof ? ", under a roof" : "")}"
                : $"\nNot on a building: everything within {s_reach[ReachIndex]:0} m ({s_reachName[ReachIndex]}){(NeedsRoof ? ", under a roof" : "")}");
            if (m_pieces == 0) sb.Append("\n<color=#ffaa55>Found no pieces. Hang it on a wall or post inside a building with a roof.</color>");
            else
            {
                var parts = new List<string>();
                void Add(int n, string one, string many) { if (n > 0) parts.Add($"{n} {(n == 1 ? one : many)}"); }
                Add(m_chests, "chest", "chests"); Add(m_beds, "bed", "beds"); Add(m_cooking, "cooking station", "cooking stations");
                Add(m_crafting, "workbench or forge", "workbenches or forges"); Add(m_smelters, "smelter or kiln", "smelters or kilns");
                Add(m_fires, "fire", "fires");
                sb.Append($"\nFound {m_pieces} pieces{(parts.Count > 0 ? ": " + string.Join(", ", parts) : "")}");
            }
            if (Houses.IsHomeRole(CurrentRole) || (Houses.IsWorkBedRole(CurrentRole) && m_beds > 0)) // 0.79.0: work buildings with beds
            {
                if (VillagerConfig.Houses.Value) sb.Append("\n" + Villagers.Houses.Residents(this));
                if (m_chests > 0 && Houses.IsHomeRole(CurrentRole)) sb.Append("\n<color=#bbbbbb>Chests here belong to the villagers who sleep here</color>");
            }
            if (HasList(CurrentRole)) sb.Append("\n" + TargetsSummary());
            if (Pickup.HasPickup(this)) sb.Append("\n" + PickupText()); // 0.96.0
            string who = WhoWorks(CurrentRole);
            if (who.Length > 0) sb.Append($"\n<color=#bbbbbb>{who}</color>"); // 0.25.0

            sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Change role");
            sb.Append(HasList(CurrentRole)
                ? $"\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] {ListAction(CurrentRole)}"
                : "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Name it");
            sb.Append($"\n[<color=yellow><b>{VillagerConfig.JobKey.Value}</b></color>] Change reach");
            return Localization.instance.Localize(sb.ToString());
        }

        /// <summary>
        /// Signs that hold a list (Shift+E): the Storehouse's stock targets (phase 3), the Tavern's meals to keep
        /// and the Blacksmith's orders (phase 5). All are Item:amount lists, counted against the settlement's stock.
        /// </summary>
        public static bool HasList(Role r) => r == Role.Storehouse || r == Role.Tavern || r == Role.Blacksmith;

        private static string ListAction(Role r) =>
            r == Role.Tavern ? "Set meals to keep" : r == Role.Blacksmith ? "Set orders" : "Set stock targets";

        private static string ListPrompt(Role r) =>
            r == Role.Tavern ? "Meals to keep made, as Item:amount (for example CarrotSoup:10, QueensJam:10)"
            : r == Role.Blacksmith ? "Orders, as Item:amount (for example ArmorBronzeChest:2, AxeBronze:1)"
            : "Stock targets, as Item:amount, Item:amount";

        /// <summary>This sign's list. The Storehouse falls back to the config's stock targets, the Tavern to its meals; the Blacksmith has none.</summary>
        public Dictionary<string, int> ListOrDefault()
        {
            if (TargetsText.Length > 0) return VillagerConfig.ParseTargets(TargetsText);
            if (CurrentRole == Role.Storehouse) return VillagerConfig.DefaultTargets;
            if (CurrentRole == Role.Tavern) return VillagerConfig.DefaultMeals;
            return new Dictionary<string, int>();
        }

        private string TargetsSummary()
        {
            SettlementBanner banner = SettlementBanner.FindCovering(transform.position);
            Dictionary<string, int> targets = ListOrDefault();
            string what = CurrentRole == Role.Tavern ? "Meals to keep" : CurrentRole == Role.Blacksmith ? "Orders" : "Stock targets";
            string head = TargetsText.Length > 0 ? $"{what} (this sign):" : CurrentRole == Role.Blacksmith ? "No orders" : $"{what} (config default):";
            if (targets.Count == 0) return head;
            if (banner == null) return head + " " + VillagerConfig.TargetsToText(targets) + "\n<color=#ffaa55>Not inside a settlement stone's area</color>";
            Dictionary<string, int> stock = Settlement.For(banner.transform.position, SettlementBanner.Radius).Stock();
            var lines = targets.Take(8).Select(kv =>
            {
                stock.TryGetValue(kv.Key, out int have);
                string col = have >= kv.Value ? "#88dd88" : "#ffaa55";
                return $"<color={col}>{kv.Key} {have}/{kv.Value}</color>";
            });
            return head + "\n" + string.Join(", ", lines) + (targets.Count > 8 ? $" and {targets.Count - 8} more" : "");
        }

        // ---------- using it ----------

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            if (alt)
            {
                m_editingTargets = HasList(CurrentRole);
                TextInput.instance.RequestText(this, m_editingTargets ? ListPrompt(CurrentRole) : "Building name", m_editingTargets ? 400 : 40);
                return true;
            }
            Role next = (Role)(((int)CurrentRole + 1) % RoleCount);
            Write(K_Role, (int)next);
            WriteLabel();
            user.Message(MessageHud.MessageType.Center, $"This building is now a {RoleName(next)}");
            return true;
        }

        /// <summary>Phase 8: opens the list editor (stock targets, meals or orders) from the settlement panel.</summary>
        public bool EditList()
        {
            if (!IsValid || !HasList(CurrentRole) || !PrivateArea.CheckAccess(transform.position)) return false;
            m_editingTargets = true;
            TextInput.instance.RequestText(this, ListPrompt(CurrentRole), 400);
            return true;
        }

        public void CycleReach(Player p) => SetReach(p, (ReachIndex + 1) % s_reach.Length);

        /// <summary>0.81.0: the reach by number (0 small, 1 medium, 2 large), for the settlement panel's Buildings tab.</summary>
        public int ReachLevel => ReachIndex;
        public static string ReachLabel(int i) => $"{char.ToUpper(s_reachName[i][0])}{s_reachName[i].Substring(1)} ({s_reach[i]:0} m)";

        public void SetReach(Player p, int next)
        {
            if (!IsValid || !PrivateArea.CheckAccess(transform.position)) return;
            next = Mathf.Clamp(next, 0, s_reach.Length - 1);
            Write(K_Reach, next);
            MarkStale();
            Settlement.PieceChanged(transform.position);
            p.Message(MessageHud.MessageType.Center, $"Building reach: {s_reachName[next]} ({s_reach[next]:0} m)");
        }

        public string GetText() => m_editingTargets ? VillagerConfig.TargetsToText(ListOrDefault()) : BuildingName;

        public void SetText(string text)
        {
            if (!IsValid) return;
            text = (text ?? "").Trim();
            if (m_editingTargets)
            {
                Dictionary<string, int> parsed = VillagerConfig.ParseTargets(text);
                string clean = parsed.Count > 0 ? VillagerConfig.TargetsToText(parsed) : "";
                Write(K_Targets, clean);
                string what = CurrentRole == Role.Tavern ? "meals to keep" : CurrentRole == Role.Blacksmith ? "orders" : "stock targets";
                Player.m_localPlayer?.Message(MessageHud.MessageType.Center,
                    parsed.Count > 0 ? $"{parsed.Count} {what} set" : CurrentRole == Role.Blacksmith ? "Orders cleared" : $"Cleared; the config default {what} apply");
            }
            else
            {
                Write(K_Name, text);
                WriteLabel();
            }
        }

        /// <summary>0.96.0: a link to another object (the pickup chest), or None to clear it.</summary>
        internal void SetLink(string key, ZDOID id)
        {
            if (!IsValid) return;
            m_nview.ClaimOwnership();
            if (id.IsNone()) ZdoLinks.Clear(Zdo, key); else ZdoLinks.Set(Zdo, key, id);
        }

        internal ZDO Zdo => m_nview.GetZDO();

        private void Write(string key, int value) { m_nview.ClaimOwnership(); Zdo.Set(key, value); }
        private void Write(string key, string value) { m_nview.ClaimOwnership(); Zdo.Set(key, value); }

        private void WriteLabelIfMissing()
        {
            if (IsValid && m_nview.IsOwner() && m_sign != null && string.IsNullOrEmpty(Zdo.GetString("text", ""))) WriteLabel();
        }

        /// <summary>Shows the role and name on the sign's face, through the game's own sign.</summary>
        private void WriteLabel()
        {
            if (m_sign == null) return;
            try { m_sign.SetText(Label()); }
            catch (System.Exception e) { VLog.Once("signlabel", "Couldn't write the building sign's label: " + e.Message); }
        }
    }

    // The building sign is the game's sign with our component added: these hand its hover text and E to ours.
    [HarmonyPatch(typeof(Sign), nameof(Sign.GetHoverText))]
    internal static class Sign_GetHoverText_Patch
    {
        private static bool Prefix(Sign __instance, ref string __result)
        {
            QuestBoard qb = __instance.GetComponent<QuestBoard>(); // 0.60.0
            if (qb != null) { __result = qb.GetHoverText(); return false; }
            RoleSign rs = __instance.GetComponent<RoleSign>();
            if (rs == null) return true;
            __result = rs.HoverText();
            return false;
        }
    }

    [HarmonyPatch(typeof(Sign), nameof(Sign.GetHoverName))]
    internal static class Sign_GetHoverName_Patch
    {
        private static bool Prefix(Sign __instance, ref string __result)
        {
            if (__instance.GetComponent<QuestBoard>() != null) { __result = "Quest board"; return false; } // 0.60.0
            if (__instance.GetComponent<RoleSign>() == null) return true;
            __result = "Building sign";
            return false;
        }
    }

    [HarmonyPatch(typeof(Sign), nameof(Sign.Interact))]
    internal static class Sign_Interact_Patch
    {
        // Arguments by position (__0, __1, __2), so a renamed parameter in a game update can't break the patch.
        private static bool Prefix(Sign __instance, Humanoid __0, bool __1, bool __2, ref bool __result)
        {
            QuestBoard qb = __instance.GetComponent<QuestBoard>(); // 0.60.0
            if (qb != null) { __result = qb.Interact(__0, __1, __2); return false; }
            RoleSign rs = __instance.GetComponent<RoleSign>();
            if (rs == null) return true;
            __result = rs.Interact(__0, __1, __2);
            return false;
        }
    }
}
