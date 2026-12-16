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
        public enum Role { House = 0, Tavern = 1, Blacksmith = 2, Market = 3, Farm = 4, Storehouse = 5, Guardhouse = 6, Smelter = 7, Brewery = 8, Dock = 9, ReligiousSite = 10, Tannery = 11 } // 0.25.0: smelter, brewery; 0.119.0: religious site; 0.120.0: tannery
        private const int RoleCount = 12; // 0.88.0: dock; 0.119.0: religious site; 0.120.0: tannery

        /// <summary>0.25.0: one line on who works in a building of this role, for the sign's hover.</summary>
        public static string WhoWorks(Role r)
        {
            switch (r)
            {
                case Role.Tavern: return "Cooks use only the cooking stations and cauldrons in a Tavern once there is one";
                case Role.Blacksmith: return "Blacksmiths craft at the forges in a Blacksmith (and the Tanner at its workbenches when there is no Tannery)";
                case Role.Tannery: return "Tanners craft leather, troll and fur gear at the workbenches in a Tannery and leave it in its pickup chest";
                case Role.Market: return "Traders stand and sell at the Market";
                case Role.Farm: return "Farmers and herders store their harvest here first";
                case Role.Storehouse: return "Everyone stores here when their own building has no room";
                case Role.Smelter: return "Stokers feed only the smelters, kilns and furnaces in a Smelter once there is one";
                case Role.Brewery: return "Brewers use only the fermenters and cauldrons in a Brewery once there is one";
                case Role.Dock: return "Fishers fish off its edges; miners leave from it for the work camp and come back here by boat";
                case Role.ReligiousSite: return "The Priest (Godi at a Nordic shrine) tends its fires, blesses players, leads the gathering every third morning and raises the fallen at dusk";
                default: return "";
            }
        }
        private static readonly float[] s_reach = { 6f, 10f, 15f };   // with no building to follow: a circle this wide
        private static readonly float[] s_spread = { 12f, 24f, 40f }; // 0.95.0: how far the building may spread from the sign
        private static readonly string[] s_reachName = { "small", "medium", "large" };

        private static readonly int K_Role = "vlg_role".GetStableHashCode();
        private static readonly int K_Name = "vlg_bname".GetStableHashCode();
        private static readonly int K_Reach = "vlg_reach".GetStableHashCode();
        private static readonly int K_Targets = "vlg_targets".GetStableHashCode();
        private static readonly int K_Outline = "vlg_outline".GetStableHashCode(); // 0.97.0: the building's kept outline (see EnsureBuilding)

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
        public bool NeedsRoof => CurrentRole != Role.Farm && CurrentRole != Role.Market && CurrentRole != Role.Dock && CurrentRole != Role.ReligiousSite; // 0.119.0: a shrine may stand in the open

        // 0.119.0: a Religious site's style (0 Nordic shrine, the default; 1 Church), which names the Priest and the gathering.
        private static readonly int K_Faith = "vlg_faith".GetStableHashCode();
        internal Faith.Style Style => IsValid && Zdo.GetInt(K_Faith, 0) == 1 ? Faith.Style.Church : Faith.Style.Nordic;

        internal bool SetStyle(Player p, Faith.Style style)
        {
            if (!IsValid || !CanEdit) { p?.Message(MessageHud.MessageType.Center, "You can't change that sign here (a ward keeps you out)"); return false; }
            if (style == Style) return true;
            Write(K_Faith, (int)style);
            WriteLabel();
            p?.Message(MessageHud.MessageType.Center, $"This Religious site is now a {Faith.Titles(style).Site}");
            return true;
        }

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

        // ---------- 0.97.0: the outline is kept on the sign ----------
        // Traced once from the connected pieces and saved on the sign ("t|minY|maxY|count|rows"), or drawn by hand on the
        // Zones map ("d|..."). A traced outline is traced again only when a piece is built, taken down or moved next to it
        // (or with Trace again on the Buildings tab, or a new spread size); a drawn one stays as drawn. Rows are
        // "z:x0-x1,x0-x1;" for the 1 m squares inside.

        private string m_parsed;          // the saved text the outline was read from
        private char m_kind;              // 't' traced, 'd' drawn, '\0' none (a circle)
        private int m_traced;             // pieces found when traced
        private float m_retraceAt;        // something was built next to it: trace again then
        private bool m_localTried;        // nothing saved and this game can't save: traced here once

        public bool Drawn { get { EnsureBuilding(); return m_kind == 'd'; } }
        /// <summary>Changes whenever the kept outline does (for the Zones map).</summary>
        public int OutlineVersion { get { EnsureBuilding(); return (m_parsed ?? "").GetHashCode() ^ m_cells.Count; } }

        // 0.103.1: the sign's saved data unchanged since the last look, and that look found a saved outline: nothing to do.
        private ZDO m_ensuredZdo;
        private uint m_ensuredRev;

        private void EnsureBuilding()
        {
            if (!IsValid) return;
            if (m_trace != null) { Trace(); return; } // 0.109.2: a trace under way goes on (the old outline is used meanwhile)
            ZDO z = Zdo;
            bool due = m_retraceAt > 0f && Time.time >= m_retraceAt;
            if (!due && ReferenceEquals(z, m_ensuredZdo) && z.DataRevision == m_ensuredRev) return;
            m_ensuredZdo = null;
            string saved = z.GetString(K_Outline, "");
            if (saved.Length > 0 && !due)
            {
                if (!ReferenceEquals(saved, m_parsed) && saved != m_parsed) ReadOutline(saved);
                m_ensuredZdo = z;
                m_ensuredRev = z.DataRevision;
                return;
            }
            if (saved.Length > 0 && saved[0] == 'd') { m_retraceAt = 0f; if (saved != m_parsed) ReadOutline(saved); return; }
            // Nothing saved yet (or due again): trace it.
            if (!due && !m_buildingStale && m_buildingAs == ReachIndex && m_localTried) return;
            m_buildingStale = false;
            m_buildingAs = ReachIndex;
            m_retraceAt = 0f;
            Trace();
        }

        private void Trace()
        {
            long t0 = PerfMeter.Begin();
            bool done;
            try { done = FindBuilding(); }
            catch (System.Exception e)
            {
                VLog.Once("sign-building", "Villagers: couldn't follow a building's pieces: " + e.Message);
                m_trace = null; m_members.Clear(); m_cells.Clear(); done = true;
            }
            PerfMeter.End(PerfMeter.Slot.Outline, t0);
            if (!done) return; // 0.109.2: more next frame
            m_traced = m_members.Count;
            m_kind = m_cells.Count > 0 ? 't' : '\0';
            m_insideStale = true;
            if (m_cells.Count > 0 && m_nview.IsOwner())
            {
                string text = OutlineText('t');
                Zdo.Set(K_Outline, text);
                m_parsed = text;
                m_localTried = false;
            }
            else m_localTried = true;
        }

        private string OutlineText(char kind)
        {
            var rows = new SortedDictionary<int, List<int>>();
            foreach (long k in m_cells)
            {
                int x = (int)(k >> 32), z = (int)(k & 0xffffffffL);
                if (!rows.TryGetValue(z, out List<int> xs)) rows[z] = xs = new List<int>();
                xs.Add(x);
            }
            var sb = new StringBuilder();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            sb.Append(kind).Append('|').Append(m_minY.ToString("0.##", ci)).Append('|').Append(m_maxY.ToString("0.##", ci)).Append('|').Append(m_traced).Append('|');
            foreach (KeyValuePair<int, List<int>> row in rows)
            {
                row.Value.Sort();
                sb.Append(row.Key).Append(':');
                int i = 0;
                bool first = true;
                while (i < row.Value.Count)
                {
                    int a = row.Value[i], b = a;
                    while (i + 1 < row.Value.Count && row.Value[i + 1] == b + 1) { i++; b++; }
                    i++;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(a).Append('-').Append(b);
                }
                sb.Append(';');
            }
            return sb.ToString();
        }

        private void ReadOutline(string text)
        {
            m_parsed = text;
            m_cells.Clear();
            m_members.Clear();
            m_insideStale = true;
            m_kind = '\0';
            try
            {
                string[] f = text.Split('|');
                if (f.Length < 5) return;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                m_minY = float.Parse(f[1], ci);
                m_maxY = float.Parse(f[2], ci);
                int.TryParse(f[3], out m_traced);
                foreach (string row in f[4].Split(';'))
                {
                    int colon = row.IndexOf(':');
                    if (colon <= 0) continue;
                    int z = int.Parse(row.Substring(0, colon), ci);
                    foreach (string run in row.Substring(colon + 1).Split(','))
                    {
                        int dash = run.IndexOf('-', 1); // the first may be a minus sign
                        if (dash < 0) continue;
                        int a = int.Parse(run.Substring(0, dash), ci), b = int.Parse(run.Substring(dash + 1), ci);
                        for (int x = a; x <= b; x++) m_cells.Add(CellKey(x, z));
                    }
                }
                m_kind = m_cells.Count > 0 ? f[0][0] : '\0';
            }
            catch (System.Exception e) { VLog.Once("sign-outline", "Villagers: a building's kept outline couldn't be read, it's traced again: " + e.Message); m_cells.Clear(); }
            Vector3 c = transform.position;
            m_extent = 0f;
            foreach (long k in m_cells)
            {
                int x = (int)(k >> 32), z = (int)(k & 0xffffffffL);
                float d = new Vector2(x + 0.5f - c.x, z + 0.5f - c.z).magnitude + 1f;
                if (d > m_extent) m_extent = d;
            }
        }

        /// <summary>The kept outline's world box (empty bounds when none).</summary>
        public bool OutlineBox(out Bounds box)
        {
            EnsureBuilding();
            box = default;
            if (m_cells.Count == 0) return false;
            int x0 = int.MaxValue, x1 = int.MinValue, z0 = int.MaxValue, z1 = int.MinValue;
            foreach (long k in m_cells)
            {
                int x = (int)(k >> 32), z = (int)(k & 0xffffffffL);
                if (x < x0) x0 = x; if (x > x1) x1 = x; if (z < z0) z0 = z; if (z > z1) z1 = z;
            }
            box.SetMinMax(new Vector3(x0, m_minY, z0), new Vector3(x1 + 1, m_maxY, z1 + 1));
            return true;
        }

        /// <summary>
        /// 0.97.0: from the settlement: pieces were built, taken down or moved here. A traced outline next to them is traced
        /// again in a few seconds (so a run of building is one trace); a drawn one is left as drawn.
        /// </summary>
        internal void PiecesChanged(List<Bounds> changes)
        {
            if (!IsValid || changes == null || changes.Count == 0) return;
            string saved = Zdo.GetString(K_Outline, "");
            if (saved.Length > 0 && saved[0] == 'd') return;
            Bounds near;
            if (OutlineBox(out Bounds box)) { near = box; near.Expand(new Vector3(4f, 4f, 4f)); }
            else near = new Bounds(transform.position, Vector3.one * (SpreadLimit * 2f));
            foreach (Bounds b in changes)
                if (near.Intersects(b)) { m_retraceAt = Time.time + 3f; m_buildingStale = true; return; }
        }

        /// <summary>0.97.0: Buildings tab: forget the outline (drawn or traced) and trace it again now.</summary>
        public void TraceAgain(Player p)
        {
            if (!IsValid || !PrivateArea.CheckAccess(transform.position)) return;
            m_nview.ClaimOwnership();
            m_trace = null; // 0.109.2: a trace under way starts over
            Zdo.Set(K_Outline, "");
            m_parsed = null;
            m_ensuredZdo = null; // 0.103.1
            m_buildingStale = true;
            m_localTried = false;
            m_kind = '\0';
            EnsureBuilding();
            Settlement.PieceChanged(transform.position);
            p?.Message(MessageHud.MessageType.Center, m_cells.Count > 0 ? $"Traced again: {m_traced} connected pieces" : "Found no building around the sign: it covers a circle");
        }

        /// <summary>0.97.0: Zones map: adds a drawn rectangle (world x/z corners) to the outline, which is then kept as drawn.</summary>
        public void DrawRect(Vector3 a, Vector3 b, bool startOver)
        {
            if (!IsValid || !PrivateArea.CheckAccess(transform.position)) return;
            EnsureBuilding();
            if (startOver || m_kind != 'd') m_cells.Clear();
            int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x)), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x));
            int z0 = Mathf.FloorToInt(Mathf.Min(a.z, b.z)), z1 = Mathf.FloorToInt(Mathf.Max(a.z, b.z));
            if ((long)(x1 - x0 + 1) * (z1 - z0 + 1) > 6400) return; // 80 x 80 m at most
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) m_cells.Add(CellKey(x, z));
            // Its height: what's built inside, else round the sign.
            float lo = float.MaxValue, hi = float.MinValue;
            var near = new List<Piece>();
            Vector3 mid = new Vector3((x0 + x1 + 1) / 2f, transform.position.y, (z0 + z1 + 1) / 2f);
            Piece.GetAllPiecesInRadius(mid, Mathf.Max(x1 - x0, z1 - z0) + 2f, near);
            foreach (Piece p in near)
            {
                if (p == null) continue;
                Vector3 q = p.transform.position;
                if (!m_cells.Contains(CellKey(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.z)))) continue;
                if (SolidBounds(p, out Bounds pb)) { lo = Mathf.Min(lo, pb.min.y); hi = Mathf.Max(hi, pb.max.y); }
            }
            if (lo > hi) { lo = transform.position.y - 2f; hi = transform.position.y + 8f; }
            if (m_kind == 'd' && !startOver) { lo = Mathf.Min(lo, m_minY); hi = Mathf.Max(hi, m_maxY); }
            m_minY = lo; m_maxY = hi;
            m_traced = 0;
            m_nview.ClaimOwnership();
            string text = OutlineText('d');
            Zdo.Set(K_Outline, text);
            ReadOutline(text);
            Settlement.PieceChanged(transform.position);
        }

        /// <summary>0.97.0: the outline as a picture for the Zones map (white squares inside), and the world area it covers.</summary>
        public Texture2D OutlinePicture(out Rect world)
        {
            world = default;
            if (!OutlineBox(out Bounds box)) return null;
            int w = Mathf.RoundToInt(box.size.x), h = Mathf.RoundToInt(box.size.z);
            if (w <= 0 || h <= 0 || w * h > 40000) return null;
            if (m_picture != null && ReferenceEquals(m_pictureOf, m_parsed) && m_parsed != null) { world = m_pictureRect; return m_picture; }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            int bx = Mathf.RoundToInt(box.min.x), bz = Mathf.RoundToInt(box.min.z);
            foreach (long k in m_cells)
            {
                int x = (int)(k >> 32) - bx, z = (int)(k & 0xffffffffL) - bz;
                if (x >= 0 && x < w && z >= 0 && z < h) px[z * w + x] = new Color32(255, 255, 255, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            world = new Rect(box.min.x, box.min.z, w, h);
            if (m_picture != null) Destroy(m_picture);
            m_picture = tex; m_pictureOf = m_parsed; m_pictureRect = world;
            return tex;
        }

        private Texture2D m_picture;
        private string m_pictureOf;
        private Rect m_pictureRect;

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

        // 0.109.2: a trace is followed a few pieces at a time, within TraceMsPerFrame of each frame shared by every sign
        // (it was done whole in one frame: up to 3,000 pieces with a physics check each). Until it's done the outline
        // found before stays in use.
        private class TraceState
        {
            public readonly HashSet<int> Seen = new HashSet<int>();
            public readonly Queue<Piece> Queue = new Queue<Piece>();
            public readonly List<Piece> Members = new List<Piece>();
        }

        private TraceState m_trace;
        private const double TraceMsPerFrame = 1.0;
        private static int s_traceFrame = -1;
        private static double s_traceUsed;

        /// <summary>True once the trace is finished and m_members and m_cells hold the result.</summary>
        private bool FindBuilding()
        {
            if (s_pieceMask == 0) s_pieceMask = LayerMask.GetMask("piece", "piece_nonsolid");
            Vector3 c = transform.position;
            float limit = SpreadLimit;
            TraceState t = m_trace;
            void Offer(Collider col)
            {
                if (col == null) return;
                Piece p = PieceOf(col);
                if (p == null || p.gameObject == gameObject || !t.Seen.Add(p.GetInstanceID())) return;
                if (p.GetComponent<RoleSign>() != null || p.m_nview == null || !p.m_nview.IsValid()) return;
                Vector3 d = p.transform.position - c; d.y = 0f;
                if (d.magnitude > limit) return;
                t.Queue.Enqueue(p);
            }
            int n;
            if (t == null)
            {
                m_trace = t = new TraceState();
                t.Seen.Add(GetInstanceID());
                // What the sign hangs on or stands by.
                n = Physics.OverlapSphereNonAlloc(c, 1.2f, s_touch, s_pieceMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) Offer(s_touch[i]);
            }
            if (Time.frameCount != s_traceFrame) { s_traceFrame = Time.frameCount; s_traceUsed = 0.0; }
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            double freq = System.Diagnostics.Stopwatch.Frequency;
            while (t.Queue.Count > 0 && t.Members.Count < 3000)
            {
                if (s_traceUsed + (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / freq >= TraceMsPerFrame)
                {
                    s_traceUsed += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / freq;
                    return false;
                }
                Piece p = t.Queue.Dequeue();
                if (!p) continue; // taken down meanwhile
                t.Members.Add(p);
                if (!SolidBounds(p, out Bounds b)) continue;
                n = Physics.OverlapBoxNonAlloc(b.center, b.extents + Vector3.one * 0.15f, s_touch, Quaternion.identity, s_pieceMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) Offer(s_touch[i]);
            }
            s_traceUsed += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / freq;
            m_trace = null;
            m_members.Clear();
            m_cells.Clear();
            foreach (Piece p in t.Members) if (p) m_members.Add(p);
            if (m_members.Count == 0) return true;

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
            if (covered.Count == 0) return true;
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
            return true;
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

        public static string RoleName(Role r) => r == Role.ReligiousSite ? "Religious site" : r.ToString(); // 0.119.0

        /// <summary>0.119.0: on the sign's face a Religious site reads as its style (Nordic shrine or Church).</summary>
        private string FaceName => CurrentRole == Role.ReligiousSite ? Faith.Titles(Style).Site : RoleName(CurrentRole);

        private string Label() => BuildingName.Length > 0 ? $"{FaceName}\n{BuildingName}" : FaceName;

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
            if (CurrentRole == Role.ReligiousSite) sb.Append($" ({Faith.Titles(Style).Site})"); // 0.119.0
            if (BuildingName.Length > 0) sb.Append($" \"{BuildingName}\"");
            EnsureBuilding();
            sb.Append(m_cells.Count > 0
                ? (m_kind == 'd' ? $"\nIts area: drawn on the Zones map ({m_cells.Count} m²){(NeedsRoof ? ", under a roof" : "")}"
                             : $"\nThe whole building it's on: traced from {m_traced} connected pieces (spreads up to {SpreadLimit:0} m, {s_reachName[ReachIndex]}){(NeedsRoof ? ", under a roof" : "")}")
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

            // 0.117.0: E opens the building's window (role, name, size, outline, menu, patrol); Shift+E does nothing.
            sb.Append(Patrol.Editing && CurrentRole == Role.Guardhouse
                ? "\n[<color=yellow><b>$KEY_Use</b></color>] Finish the patrol route"
                : "\n[<color=yellow><b>$KEY_Use</b></color>] Open");
            return Localization.instance.Localize(sb.ToString());
        }

        /// <summary>
        /// Signs that hold a list (Shift+E): the Storehouse's stock targets (phase 3), the Tavern's meals to keep
        /// and the Blacksmith's orders (phase 5). All are Item:amount lists, counted against the settlement's stock.
        /// </summary>
        /// 0.117.0: and the Brewery's meads and the Market's goods.
        public static bool HasList(Role r) => r == Role.Storehouse || r == Role.Tavern || IsArmory(r) || r == Role.Brewery || r == Role.Market;

        /// <summary>0.120.0: a building that keeps an Armory list: the Blacksmith (forge gear) and the Tannery (workbench gear).</summary>
        public static bool IsArmory(Role r) => r == Role.Blacksmith || r == Role.Tannery;

        /// <summary>0.117.0: lists kept in the menu window (KeepListWindow); the Storehouse's targets are typed.</summary>
        public static bool HasMenuWindow(Role r) => r == Role.Tavern || IsArmory(r) || r == Role.Brewery || r == Role.Market;

        /// <summary>0.117.0: what the role's list is called, for buttons' hover labels and the window's title.</summary>
        public static string ListAction(Role r) =>
            r == Role.Tavern ? "Tavern menu" : IsArmory(r) ? "Armory" : r == Role.Brewery ? "Brewery meads"
            : r == Role.Market ? "Market goods" : "Stock targets"; // 0.100.0: windows

        private static string ListPrompt(Role r) =>
            r == Role.Tavern ? "Meals to keep made, as Item:amount (for example CarrotSoup:10, QueensJam:10)"
            : IsArmory(r) ? "Orders, as Item:amount (for example ArmorBronzeChest:2, AxeBronze:1)"
            : "Stock targets, as Item:amount, Item:amount";

        /// <summary>This sign's list. The Storehouse falls back to the config's stock targets, the Tavern to its meals; the Blacksmith has none.</summary>
        /// 0.103.1: the parsed list is kept until the sign's text changes, and shared: read it, never change it.
        public Dictionary<string, int> ListOrDefault()
        {
            string text = TargetsText;
            if (text.Length > 0)
            {
                if (m_list == null || !(ReferenceEquals(text, m_listText) || text == m_listText))
                {
                    m_list = VillagerConfig.ParseTargets(text);
                    m_listText = text;
                }
                return m_list;
            }
            if (CurrentRole == Role.Storehouse) return VillagerConfig.DefaultTargets;
            if (CurrentRole == Role.Tavern) return VillagerConfig.DefaultMeals;
            return s_noList;
        }

        private string m_listText;
        private Dictionary<string, int> m_list;
        private static readonly Dictionary<string, int> s_noList = new Dictionary<string, int>();

        private string TargetsSummary()
        {
            SettlementBanner banner = SettlementBanner.FindCovering(transform.position);
            Dictionary<string, int> targets = ListOrDefault();
            string what = ListAction(CurrentRole);
            string head = TargetsText.Length > 0 ? $"{what}:"
                : IsArmory(CurrentRole) ? "Armory: nothing kept"
                : CurrentRole == Role.Brewery ? "Brewery meads: none picked (the brewer makes whatever's lowest)"
                : CurrentRole == Role.Market ? "Market goods: none picked (Storehouse surplus is sold)"
                : $"{what} (config default):";
            if (targets.Count == 0) return head;
            if (banner == null) return head + " " + VillagerConfig.TargetsToText(targets) + "\n<color=#ffaa55>Not inside a settlement stone's area</color>";
            Dictionary<string, int> stock = Settlement.For(banner.transform.position, banner.Range).Stock();
            var lines = targets.Take(8).Select(kv =>
            {
                stock.TryGetValue(kv.Key, out int have);
                string col = have >= kv.Value ? "#88dd88" : "#ffaa55";
                return $"<color={col}>{kv.Key} {have}/{kv.Value}</color>";
            });
            return head + "\n" + string.Join(", ", lines) + (targets.Count > 8 ? $" and {targets.Count - 8} more" : "");
        }

        // ---------- using it ----------

        /// <summary>
        /// 0.117.0: E opens the building's window (BuildingWindow), where its role, name, size, outline, menu and patrol
        /// routes are set. Shift+E does nothing. While a patrol route is being set, E on a Guardhouse sign finishes it.
        /// </summary>
        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || alt || !IsValid) return false;
            if (Patrol.Editing && CurrentRole == Role.Guardhouse && user is Player pp && pp == Player.m_localPlayer)
            {
                Patrol.Finish(pp);
                return true;
            }
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            BuildingWindow.Open(this);
            return true;
        }

        /// <summary>0.117.0: the number of roles there are, for the role pickers.</summary>
        public static int RoleTotal => RoleCount;

        /// <summary>
        /// 0.117.0: a new role, from the building window or the Buildings tab. The old role's list (a menu, the meads, the
        /// goods) is cleared with it: each role's list means something different. False when a ward keeps this player out.
        /// </summary>
        public bool SetRole(Player p, Role r)
        {
            if (!IsValid || !CanEdit) { p?.Message(MessageHud.MessageType.Center, "You can't change that sign here (a ward keeps you out)"); return false; }
            if (r == CurrentRole) return true;
            int tier = Tiers.At(transform.position); // 0.120.0
            if (!Tiers.RoleOpen(r, tier)) { p?.Message(MessageHud.MessageType.Center, $"{RoleName(r)}: {Tiers.OpensAt(Tiers.RoleTier(r))}"); return false; }
            Write(K_Role, (int)r);
            if (TargetsText.Length > 0) Write(K_Targets, "");
            WriteLabel();
            MarkStale(false);
            Settlement.PieceChanged(transform.position);
            p?.Message(MessageHud.MessageType.Center, $"This building is now a {RoleName(r)}");
            return true;
        }

        /// <summary>0.117.0: the next or previous role (by is 1 or -1).</summary>
        /// 0.120.0: roles the settlement's tier hasn't opened are skipped.
        public bool StepRole(Player p, int by)
        {
            int tier = Tiers.At(transform.position);
            int r = (int)CurrentRole;
            for (int i = 0; i < RoleCount; i++)
            {
                r = ((r + by) % RoleCount + RoleCount) % RoleCount;
                if (Tiers.RoleOpen((Role)r, tier)) break;
            }
            return SetRole(p, (Role)r);
        }

        /// <summary>0.117.0: asks for the building's name (the game's text box).</summary>
        public void Rename()
        {
            if (!IsValid || !CanEdit) return;
            m_editingTargets = false;
            TextInput.instance.RequestText(this, "Building name", 40);
        }

        /// <summary>0.117.0: what the building holds, as the sign counts it.</summary>
        public int PieceCount { get { ScanContents(); return m_pieces; } }
        public int ChestCount { get { ScanContents(); return m_chests; } }
        public int BedCount { get { ScanContents(); return m_beds; } }

        /// <summary>0.117.0: a short line on what the building's area is: traced, drawn, or a circle.</summary>
        public string AreaLine()
        {
            EnsureBuilding();
            if (m_cells.Count == 0) return $"Not on a building: everything within {s_reach[ReachIndex]:0} m";
            return m_kind == 'd' ? $"Area drawn on the Zones map ({m_cells.Count} m²)" : $"Traced from {m_traced} connected pieces";
        }

        public static string ReachName(int level) => s_reachName[Mathf.Clamp(level, 0, s_reachName.Length - 1)];

        /// <summary>Phase 8: opens the list editor (stock targets, meals, orders, meads or goods).</summary>
        public bool EditList()
        {
            if (!IsValid || !HasList(CurrentRole) || !PrivateArea.CheckAccess(transform.position)) return false;
            if (HasMenuWindow(CurrentRole)) return KeepListWindow.Open(this); // 0.100.0; 0.117.0: brewery and market too
            m_editingTargets = true;
            TextInput.instance.RequestText(this, ListPrompt(CurrentRole), 400);
            return true;
        }

        /// <summary>0.100.0: this player may change the sign (no ward keeps them out). Checked without flashing the ward.</summary>
        public bool CanEdit => IsValid && PrivateArea.CheckAccess(transform.position, 0f, false, false);

        /// <summary>0.100.0: the list from the Tavern menu or armory window. False when a ward keeps this player out.</summary>
        public bool SetList(Dictionary<string, int> list)
        {
            if (!CanEdit || !HasList(CurrentRole)) return false;
            Write(K_Targets, list != null && list.Count > 0 ? VillagerConfig.TargetsToText(list) : "");
            return true;
        }


        /// <summary>0.81.0: the reach by number (0 small, 1 medium, 2 large), for the settlement panel's Buildings tab.</summary>
        public int ReachLevel => ReachIndex;

        public void SetReach(Player p, int next)
        {
            if (!IsValid || !PrivateArea.CheckAccess(transform.position)) return;
            next = Mathf.Clamp(next, 0, s_reach.Length - 1);
            Write(K_Reach, next);
            // 0.97.0: a traced outline is traced again with the new spread; a drawn one stays.
            if (Zdo.GetString(K_Outline, "").StartsWith("t")) { Zdo.Set(K_Outline, ""); m_parsed = null; m_ensuredZdo = null; m_localTried = false; }
            MarkStale();
            Settlement.PieceChanged(transform.position);
            p.Message(MessageHud.MessageType.Center, Drawn ? "This building's area is drawn on the Zones map; the size only matters for tracing"
                : $"Building size: {s_reachName[next]} (spreads up to {s_spread[next]:0} m; {s_reach[next]:0} m circle when not on a building)");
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

        private void Write(int key, int value) { m_nview.ClaimOwnership(); Zdo.Set(key, value); }
        private void Write(int key, string value) { m_nview.ClaimOwnership(); Zdo.Set(key, value); }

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
