using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A building sign. Hang it in a building, then press E to say what the building is for.
    /// The building is every piece within the sign's reach that is under a roof (Farm and Market skip the roof check)
    /// and closer to this sign than to any other. Once a settlement has signs, villagers only use chests in signed
    /// buildings (never a House's), cooks cook in the Tavern, the trader stands at the Market, farmers store in the Farm,
    /// and the Storehouse sign holds the settlement's stock targets.
    /// It is a copy of the game's wooden sign, so the role and name show on its face.
    /// </summary>
    public class RoleSign : MonoBehaviour, TextReceiver
    {
        public const string PrefabName = "VLG_RoleSign";
        public enum Role { House = 0, Tavern = 1, Blacksmith = 2, Market = 3, Farm = 4, Storehouse = 5, Barracks = 6, Smelter = 7, Apothecary = 8, Dock = 9, ReligiousSite = 10, Tannery = 11, GreatHall = 12 }
        private const int RoleCount = 13;

        /// <summary>The kinds to choose from. The Smelter is part of the Blacksmith: a sign saved as one reads as a Blacksmith.</summary>
        public static bool Offered(Role r) => r != Role.Smelter;

        /// <summary>One line on who works in a building of this role, for the sign's hover.</summary>
        public static string WhoWorks(Role r)
        {
            switch (r)
            {
                case Role.Tavern: return "Cooks, Brewers, Bards work here";
                case Role.Blacksmith: return "Blacksmiths, Miners work here. Forges, smelters, kilns";
                case Role.Tannery: return "Tanners, Hunters work here";
                case Role.Market: return "Traders keep shop here";
                case Role.Farm: return "Holds the harvest. Fields, animals, compost";
                case Role.Storehouse: return "Holds everything else. Woodcutters, Gatherers, Hunters, Miners work here";
                case Role.Apothecary: return "Healing, meads, herbs. Apothecaries, Brewers, Gatherers work here";
                case Role.GreatHall: return "Holds the treasury. Bailiffs work here";
                case Role.Dock: return "Trips are sent from here, by ship or cart. Fishers, Traders work here";
                case Role.ReligiousSite: return "Blessings, gatherings, the dusk rite";
                default: return "";
            }
        }
        private static readonly float[] s_reach = { 6f, 10f, 15f };   // with no building to follow: a circle this wide
        private static readonly float[] s_spread = { 12f, 24f, 40f }; // how far the building may spread from the sign
        private static readonly string[] s_reachName = { "small", "medium", "large" };

        private static readonly int K_Role = "vlg_role".GetStableHashCode();
        private static readonly int K_Name = "vlg_bname".GetStableHashCode();
        private static readonly int K_Face = "text".GetStableHashCode(); // the game's own: what a sign says
        private static readonly int K_Reach = "vlg_reach".GetStableHashCode();
        private static readonly int K_Targets = "vlg_targets".GetStableHashCode();
        private static readonly int K_Meads = "vlg_tavern_meads".GetStableHashCode();
        private static readonly int K_MenuOnly = "vlg_menu_only".GetStableHashCode();
        private static readonly int K_Outline = "vlg_outline".GetStableHashCode(); // the building's kept outline (see EnsureBuilding)

        public static readonly List<RoleSign> All = new List<RoleSign>();

        private ZNetView m_nview;
        private Sign m_sign;
        private bool m_ghost;

        public bool IsValid => m_nview != null && m_nview.IsValid();
        public Role CurrentRole
        {
            get
            {
                if (!IsValid) return Role.House;
                var r = (Role)Mathf.Clamp(Zdo.GetInt(K_Role, 0), 0, RoleCount - 1);
                return r == Role.Smelter ? Role.Blacksmith : r;
            }
        }
        public string BuildingName => IsValid ? Zdo.GetString(K_Name, "") : "";
        public string TargetsText => IsValid ? Zdo.GetString(K_Targets, "") : "";
        /// <summary>A Tavern's meads, for the brewers of a settlement without an Apothecary (KeepLists.SignList).</summary>
        public string MeadsText => IsValid ? Zdo.GetString(K_Meads, "") : "";
        /// <summary>A Tavern's switch: workers eat only what's on the menu, from the dining tables (TableMeals).</summary>
        public bool MenuOnly => IsValid && Zdo.GetBool(K_MenuOnly, false);
        private int ReachIndex => IsValid ? Mathf.Clamp(Zdo.GetInt(K_Reach, 1), 0, 2) : 1;
        /// <summary>
        /// How far the building reaches from the sign: as far as its connected pieces go (see Building), or, when the
        /// sign isn't on a building, the old circle.
        /// </summary>
        public float Reach { get { EnsureBuilding(); return m_cells.Count > 0 ? m_extent : s_reach[ReachIndex]; } }
        public bool NeedsRoof => CurrentRole != Role.Farm && CurrentRole != Role.Market && CurrentRole != Role.Dock && CurrentRole != Role.ReligiousSite // a shrine may stand in the open
            && !(CurrentRole == Role.Storehouse && Stockyard);

        // a Religious site's style (0 Nordic shrine, the default; 1 Church), which names the Priest and the gathering.
        private static readonly int K_Faith = "vlg_faith".GetStableHashCode();
        internal Faith.Style Style => IsValid && Zdo.GetInt(K_Faith, 0) == 1 ? Faith.Style.Church : Faith.Style.Nordic;

        internal bool SetStyle(Player p, Faith.Style style)
        {
            if (!IsValid || !CanEdit) { p?.Message(MessageHud.MessageType.Center, "Warded"); return false; }
            if (style == Style) return true;
            Write(K_Faith, (int)style);
            FocalUntil = CountedUntil = 0f; // the centerpiece and the grade go by the style
            WriteLabel();
            p?.Message(MessageHud.MessageType.Center, $"Now a {Faith.Titles(style).Site}");
            return true;
        }

        // a Storage site's style: a Storehouse (the default) under a roof, or a Stockyard, which may stand in the open.
        private static readonly int K_Stockyard = "vlg_stockyard".GetStableHashCode();
        internal bool Stockyard => IsValid && Zdo.GetBool(K_Stockyard, false);

        internal bool SetStockyard(Player p, bool on)
        {
            if (!IsValid || !CanEdit) { p?.Message(MessageHud.MessageType.Center, "Warded"); return false; }
            if (on == Stockyard) return true;
            m_nview.ClaimOwnership();
            Zdo.Set(K_Stockyard, on);
            WriteLabel();
            MarkStale(false);
            Settlement.PieceChanged(transform.position);
            p?.Message(MessageHud.MessageType.Center, $"Now a {KindName}");
            return true;
        }

        // how well a Religious site is kept (Faith.LookOver), and the day the Priest last looked it over.
        private static readonly int K_Grade = "vlg_site_grade".GetStableHashCode(), K_GradeDay = "vlg_site_graded".GetStableHashCode();
        internal FaithRules.Grade SiteGrade => IsValid ? (FaithRules.Grade)Mathf.Clamp(Zdo.GetInt(K_Grade, 0), 0, (int)FaithRules.Grade.Hallowed) : FaithRules.Grade.Plain;
        internal int GradedDay => IsValid ? Zdo.GetInt(K_GradeDay, -1) : -1;

        internal void SetGrade(FaithRules.Grade grade, int day)
        {
            if (!IsValid) return;
            Write(K_Grade, (int)grade);
            Write(K_GradeDay, day);
        }

        // the boss trophy a Priest has dedicated here, and the one they've been asked to dedicate next ("" for none), by item name.
        private static readonly int K_Trophy = "vlg_site_trophy".GetStableHashCode(), K_TrophyNext = "vlg_site_trophy_next".GetStableHashCode();
        internal string Dedicated => IsValid ? Zdo.GetString(K_Trophy, "") : "";
        internal string DedicateNext => IsValid ? Zdo.GetString(K_TrophyNext, "") : "";

        /// <summary>From the window: the Priest sees to it when next at work here. "" calls it off.</summary>
        internal bool AskDedicate(string trophy)
        {
            if (!IsValid || !CanEdit) return false;
            if (trophy != DedicateNext) Write(K_TrophyNext, trophy);
            return true;
        }

        /// <summary>The Priest has dedicated this one, in place of any before it.</summary>
        internal void Dedicate(string trophy)
        {
            if (!IsValid) return;
            Write(K_Trophy, trophy);
            Write(K_TrophyNext, "");
            ShieldUntil = FocalUntil = CountedUntil = 0f;
        }

        public static void RegisterPiece()
        {
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, "sign");
            go.AddComponent<RoleSign>();
            go.AddComponent<BuildSite>(); // the building villagers put up for this sign
            var config = new PieceConfig
            {
                Name = "Building sign",
                Description = "Hang it in a building. Press E to say what it's for.",
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 2, Recover = true } }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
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

        /// <summary>Leaving a world (see WorldReset).</summary>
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
            // the roof may only not have loaded yet: asked again soon
            s_roof[key] = new KeyValuePair<float, bool>(Time.time + (roof || Net.AreaLoaded(pos, 5f) ? 30f : 3f), roof);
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

        // ---------- the building, as the pieces connected to the sign ----------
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
        /// <summary>The furthest any building spreads from its sign.</summary>
        internal static float MaxSpread => s_spread[s_spread.Length - 1];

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

        // ---------- the outline is kept on the sign ----------
        // Traced once from the connected pieces and saved on the sign ("t|minY|maxY|count|rows"), or drawn by hand on the
        // Zones map ("d|..."). A traced outline is traced again only when a piece is built, taken down or moved next to it
        // (or with Trace again on the Buildings tab, or a new spread size); a drawn one stays as drawn. Rows are
        // "z:x0-x1,x0-x1;" for the 1 m squares inside.

        private string m_parsed;          // the saved text the outline was read from
        private char m_kind;              // 't' traced, 'd' drawn, '\0' none (a circle)
        private int m_traced;             // pieces found when traced
        private float m_retraceAt;        // something was built next to it: trace again then
        private bool m_localTried;        // nothing saved and this game can't save: traced here once
        private float m_partWait;         // traced while part of it wasn't loaded: how long until the next try

        public bool Drawn { get { EnsureBuilding(); return m_kind == 'd'; } }
        /// <summary>Changes whenever the kept outline does (for the Zones map).</summary>
        public int OutlineVersion { get { EnsureBuilding(); return (m_parsed ?? "").GetHashCode() ^ m_cells.Count; } }

        // the sign's saved data unchanged since the last look, and that look found a saved outline: nothing to do.
        private ZDO m_ensuredZdo;
        private uint m_ensuredRev;

        private void EnsureBuilding()
        {
            if (!IsValid) return;
            if (m_trace != null) { Trace(); return; } // a trace under way goes on (the old outline is used meanwhile)
            ZDO z = Zdo;
            bool due = m_retraceAt > 0f && Time.time >= m_retraceAt;
            // Traced from half a building, a short outline used to be saved over the good one, for every game.
            if (due && !AllHere && z.GetString(K_Outline, "").Length > 0) { due = false; m_retraceAt = Time.time + 5f; }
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

        /// <summary>Everything a trace could reach is loaded.</summary>
        internal bool AllHere => Net.AreaLoaded(transform.position, SpreadLimit);

        private void Trace()
        {
            bool done;
            try { done = FindBuilding(); }
            catch (System.Exception e)
            {
                VLog.Once("sign-building", "Villagers: couldn't follow a building's pieces: " + e.Message);
                m_trace = null; m_members.Clear(); m_cells.Clear(); done = true;
            }
            if (!done) return; // more next frame
            bool whole = AllHere;
            string saved = Zdo.GetString(K_Outline, "");
            if (whole) m_partWait = 0f;
            else
            {
                m_partWait = Mathf.Clamp(m_partWait * 2f, 5f, 60f);
                m_retraceAt = Time.time + m_partWait;
                if (saved.Length > 0) { ReadOutline(saved); return; } // the kept one stands
            }
            m_traced = m_members.Count;
            m_kind = m_cells.Count > 0 ? 't' : '\0';
            m_insideStale = true;
            if (whole && m_cells.Count > 0 && m_nview.IsOwner())
            {
                string text = OutlineText('t');
                if (text != saved) Zdo.Set(K_Outline, text);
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
        /// From the settlement: pieces were built, taken down or moved here. A traced outline next to them is traced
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

        /// <summary>Buildings tab: forget the outline (drawn or traced) and trace it again now.</summary>
        public void TraceAgain(Player p)
        {
            if (!IsValid || !PrivateArea.CheckAccess(transform.position)) return;
            m_nview.ClaimOwnership();
            m_trace = null; // a trace under way starts over
            Zdo.Set(K_Outline, "");
            m_parsed = null;
            m_ensuredZdo = null;
            m_buildingStale = true;
            m_localTried = false;
            m_kind = '\0';
            EnsureBuilding();
            Settlement.PieceChanged(transform.position);
            p?.Message(MessageHud.MessageType.Center, m_cells.Count > 0 ? $"Rescanned: {m_traced} pieces" : "No building: using a circle");
        }

        /// <summary>The outline of a building that's still to come (BuildSite), kept as one drawn by hand.</summary>
        internal void KeepOutline(string text)
        {
            if (!IsValid || string.IsNullOrEmpty(text)) return;
            m_nview.ClaimOwnership();
            m_trace = null;
            m_retraceAt = 0f;
            Zdo.Set(K_Outline, text);
            ReadOutline(text);
            MarkStale();
            Settlement.PieceChanged(transform.position);
        }

        /// <summary>Zones map: adds a drawn rectangle (world x/z corners) to the outline, which is then kept as drawn.</summary>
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

        /// <summary>The outline as a picture for the Zones map (white squares inside), and the world area it covers.</summary>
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

        // a piece's solid bounds and a collider's piece are kept between traces (pieces rarely move), so tracing a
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

        // a trace is followed a few pieces at a time, within TraceMsPerFrame of each frame shared by every sign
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
        private int m_pieces, m_chests, m_beds, m_tables;

        /// <summary>A Religious site's focal piece (Faith.Focal), null for the sign itself, and until when that's good.</summary>
        internal Piece Focal;
        internal float FocalUntil;
        /// <summary>What stands in it (Faith.Count), and until when that's good.</summary>
        internal FaithRules.Site Counted;
        internal float CountedUntil;
        /// <summary>The biome its dedicated trophy protects from (Faith.ShieldOf), -1 for none, and until when that's good.</summary>
        internal int Shield = -1;
        internal float ShieldUntil;

        /// <summary>Goes up each time something was built or removed around the building (or its reach changed).</summary>
        public int Changes { get; private set; }

        /// <summary>Something was built or removed around here: look again when next asked. The building's contents are
        /// read again; with shape, its outline is traced again too (only when pieces were added, removed or moved, since
        /// tracing it is the costly part).</summary>
        public void MarkStale(bool shape = true) { m_stale = true; m_insideStale = true; FocalUntil = 0f; if (shape) m_buildingStale = true; Changes++; }

        private void ScanContents()
        {
            int scannedAs = (int)CurrentRole * 10 + ReachIndex;
            if (!m_stale && scannedAs == m_scannedAs) return;
            m_stale = false;
            m_scannedAs = scannedAs;
            m_pieces = m_chests = m_beds = m_tables = 0;
            foreach (Piece p in PiecesInside())
            {
                m_pieces++;
                if (p.GetComponent<DiningTable>()) m_tables++;
                else if (p.GetComponent<Container>()) m_chests++;
                if (p.GetComponent<Bed>()) m_beds++;
            }
        }

        /// <summary>The pieces this building holds: its connected pieces, else what's in reach and owned by it.</summary>
        // what's inside is kept until the building or its contents change (MarkStale), not gathered for every ask.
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
                    // joined to a neighbour with a sign of its own, or two signs in one longhouse: each counts what's its own
                    RoleSign its = Owning(p.transform.position);
                    if (its != null && its != this) continue;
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

        public static string RoleName(Role r) => r == Role.ReligiousSite ? "Religious site" : r == Role.Storehouse ? "Storage site" : r == Role.GreatHall ? "Great Hall" : r.ToString();

        /// <summary>What this one is called: a Religious site and a Storage site go by their style (Church, Stockyard).</summary>
        public string KindName => CurrentRole == Role.ReligiousSite ? Faith.Titles(Style).Site
            : CurrentRole == Role.Storehouse ? Stockyard ? "Stockyard" : "Storehouse" : RoleName(CurrentRole);

        private string Label() => BuildingName.Length > 0 ? $"{KindName}\n{BuildingName}" : KindName;

        /// <summary>Its name, what it is, one line when it misses something. The rest is in its window.</summary>
        public string HoverText()
        {
            if (!IsValid) return "";
            ScanContents();
            string kind = KindName;
            var sb = new StringBuilder(BuildingName.Length > 0 ? BuildingName : kind);
            if (BuildingName.Length > 0) sb.Append($"\n<color={KitLook.HexSoft}>{kind}</color>");
            BuildSite site = GetComponent<BuildSite>();
            if (site != null && site.Has && site.Now != BuildSite.State.Done) sb.Append($"\n{site.PlanName}\n<color={KitLook.HexSoft}>{site.Says}</color>");
            string bad = site != null && site.Has ? "" : m_pieces == 0 ? "Not on a building" : CurrentRole == Role.Tavern && TableCount == 0 ? "No dining table" : "";
            if (bad.Length > 0) sb.Append($"\n<color={KitLook.HexNeeds}>{bad}</color>");
            sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] ").Append(Patrol.Editing && CurrentRole == Role.Barracks ? "Finish route" : "Open");
            return Localization.instance.Localize(sb.ToString());
        }

        /// <summary>
        /// Signs that hold a list (a tab of their window): the Storehouse's stock targets, the Tavern's meals to keep
        /// and the Blacksmith's orders. All are Item:amount lists, counted against the settlement's stock.
        /// </summary>
        /// And the Apothecary's drinks and the Market's goods.
        public static bool HasList(Role r) => r == Role.Storehouse || r == Role.Tavern || IsArmory(r) || r == Role.Apothecary || r == Role.Market;

        /// <summary>A building that keeps an Armory list: the Blacksmith (forge gear) and the Tannery (workbench gear).</summary>
        public static bool IsArmory(Role r) => r == Role.Blacksmith || r == Role.Tannery;

        /// <summary>The words on a button that opens the role's list.</summary>
        public static string ListAction(Role r) =>
            r == Role.Tavern ? "Menu" : IsArmory(r) ? "Armory" : r == Role.Apothecary ? "Drinks"
            : r == Role.Market ? "Goods" : "Wanted";

        /// <summary>This sign's list. The Storehouse falls back to the config's stock targets, the Tavern to its meals; the Blacksmith has none.</summary>
        /// The parsed list is kept until the sign's text changes, and shared: read it, never change it.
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

        /// <summary>The list this sign holds for a role: its own, or a Tavern's meads. "" when it has none.</summary>
        public string ListText(Role list) =>
            list == CurrentRole ? TargetsText : list == Role.Apothecary && CurrentRole == Role.Tavern ? MeadsText : "";

        /// <summary>A Tavern keeps the list of drinks while the settlement has no Apothecary.</summary>
        public bool HoldsMeads => CurrentRole == Role.Tavern && !TableMeals.PlaceOf(this).HasRole(Role.Apothecary);

        /// <summary>The Tavern's switch. False when a ward keeps this player out.</summary>
        public bool SetMenuOnly(bool on)
        {
            if (!CanEdit || CurrentRole != Role.Tavern) return false;
            if (on == MenuOnly) return true;
            m_nview.ClaimOwnership();
            Zdo.Set(K_MenuOnly, on);
            return true;
        }

        private string m_listText;
        private Dictionary<string, int> m_list;
        private static readonly Dictionary<string, int> s_noList = new Dictionary<string, int>();

        // ---------- using it ----------

        /// <summary>
        /// E opens the building's window (BuildingWindow), where its role, name, size, outline, menu and patrol
        /// routes are set. Shift+E does nothing. While a patrol route is being set, E on the Barracks sign finishes it.
        /// </summary>
        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || alt || !IsValid) return false;
            if (Patrol.Editing && CurrentRole == Role.Barracks && user is Player pp && pp == Player.m_localPlayer)
            {
                Patrol.Finish(pp);
                return true;
            }
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            BuildingWindow.Open(this);
            return true;
        }

        /// <summary>The number of roles there are, for the role pickers.</summary>
        public static int RoleTotal => RoleCount;

        /// <summary>
        /// A new role, from the building window or the Buildings tab. The old role's list (a menu, the meads, the
        /// goods) is cleared with it: each role's list means something different. False when a ward keeps this player out.
        /// </summary>
        public bool SetRole(Player p, Role r)
        {
            if (!IsValid || !CanEdit) { p?.Message(MessageHud.MessageType.Center, "Warded"); return false; }
            if (r == CurrentRole) return true;
            if (!Tiers.RoleOpen(r, Tiers.BannerAt(transform.position))) { p?.Message(MessageHud.MessageType.Center, $"{RoleName(r)}: {(Tree.On ? "unlock it on the Tree" : Tiers.RoleWhen(r))}"); return false; }
            Write(K_Role, (int)r);
            if (TargetsText.Length > 0) Write(K_Targets, "");
            if (MeadsText.Length > 0) Write(K_Meads, "");
            if (MenuOnly) Zdo.Set(K_MenuOnly, false);
            WriteLabel();
            MarkStale(false);
            Settlement.PieceChanged(transform.position);
            p?.Message(MessageHud.MessageType.Center, $"Now {(r == Role.Apothecary ? "an" : "a")} {KindName}");
            return true;
        }

        /// <summary>Asks for the building's name (the game's text box).</summary>
        public void Rename()
        {
            if (!IsValid || !CanEdit) return;
            UiKit.AskText(this, "Building name", 40);
        }

        /// <summary>What the building holds, as the sign counts it.</summary>
        public int PieceCount { get { ScanContents(); return m_pieces; } }
        public int ChestCount { get { ScanContents(); return m_chests; } }
        public int BedCount { get { ScanContents(); return m_beds; } }
        public int TableCount { get { ScanContents(); return m_tables; } } // dining tables

        public static string ReachName(int level) => s_reachName[Mathf.Clamp(level, 0, s_reachName.Length - 1)];

        /// <summary>Opens the building's window on its list.</summary>
        public bool EditList() => IsValid && HasList(CurrentRole) && PrivateArea.CheckAccess(transform.position) && BuildingWindow.OpenList(this, CurrentRole);

        /// <summary>This player may change the sign (no ward keeps them out). Checked without flashing the ward.</summary>
        public bool CanEdit => IsValid && PrivateArea.CheckAccess(transform.position, 0f, false, false);

        /// <summary>The list from the building's window (a Farm's: what to compost, and how many of each to keep). False when a ward keeps this player out.</summary>
        public bool SetList(Dictionary<string, int> list, Role role)
        {
            bool meads = role == Role.Apothecary && CurrentRole == Role.Tavern;
            if (!CanEdit || !(meads || (role == CurrentRole && (HasList(role) || role == Role.Farm)))) return false;
            Write(meads ? K_Meads : K_Targets, list != null && list.Count > 0 ? VillagerConfig.TargetsToText(list) : "");
            return true;
        }

        /// <summary>The reach by number (0 small, 1 medium, 2 large), for the settlement panel's Buildings tab.</summary>
        public int ReachLevel => ReachIndex;

        public void SetReach(Player p, int next)
        {
            if (!IsValid || !PrivateArea.CheckAccess(transform.position)) return;
            next = Mathf.Clamp(next, 0, s_reach.Length - 1);
            Write(K_Reach, next);
            // a traced outline is traced again with the new spread; a drawn one stays.
            if (Zdo.GetString(K_Outline, "").StartsWith("t")) { Zdo.Set(K_Outline, ""); m_parsed = null; m_ensuredZdo = null; m_localTried = false; }
            MarkStale();
            Settlement.PieceChanged(transform.position);
            p.Message(MessageHud.MessageType.Center, Drawn ? "Drawn: size only matters for a rescan"
                : $"Size: {s_reachName[next]}");
        }

        public string GetText() => BuildingName;

        public void SetText(string text)
        {
            if (!IsValid) return;
            text = (text ?? "").Trim();
            Write(K_Name, text);
            WriteLabel();
        }

        /// <summary>A link to another object (the pickup chest), or None to clear it.</summary>
        internal void SetLink(string key, ZDOID id)
        {
            if (!IsValid) return;
            m_nview.ClaimOwnership();
            if (id.IsNone()) ZdoLinks.Clear(Zdo, key); else ZdoLinks.Set(Zdo, key, id);
        }

        internal ZDO Zdo => m_nview.GetZDO();

        private void Write(int key, int value) { m_nview.ClaimOwnership(); Zdo.Set(key, value); }
        internal void Write(int key, long value) { m_nview.ClaimOwnership(); Zdo.Set(key, value); }
        internal void Write(int key, string value) { m_nview.ClaimOwnership(); Zdo.Set(key, value); }

        private void WriteLabelIfMissing()
        {
            if (IsValid && m_nview.IsOwner() && m_sign != null && string.IsNullOrEmpty(Zdo.GetString("text", ""))) WriteLabel();
            else if (IsValid && m_nview.IsOwner() && CurrentRole == Role.Barracks)
            {
                // not through the game's sign: that asks the ward first, and puts another player's name to the text
                string face = TrophyRules.NewFace(Zdo.GetString("text", ""), Label());
                if (face != null) Zdo.Set(K_Face, face);
            }
            else if (IsValid && m_nview.IsOwner() && (CurrentRole == Role.Blacksmith || CurrentRole == Role.Apothecary))
            {
                string face = Zdo.GetString("text", "");
                if (face.StartsWith("Smelter") || face.StartsWith("Brewery")) Zdo.Set(K_Face, Label());
            }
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
            QuestBoard qb = __instance.GetComponent<QuestBoard>();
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
            if (__instance.GetComponent<QuestBoard>() != null) { __result = "Quest board"; return false; }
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
            QuestBoard qb = __instance.GetComponent<QuestBoard>();
            if (qb != null) { __result = qb.Interact(__0, __1, __2); return false; }
            RoleSign rs = __instance.GetComponent<RoleSign>();
            if (rs == null) return true;
            __result = rs.Interact(__0, __1, __2);
            return false;
        }
    }
}
