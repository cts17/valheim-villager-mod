using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 3: what each settlement holds, kept in one place so every villager doesn't scan for it again.
    /// The building pieces inside a banner's radius are listed once and refreshed when a piece is built or
    /// removed nearby (or every 30 s anyway). 0.102.2: the refresh after a change is done from the plugin's frame tick,
    /// one settlement per frame, not by whichever villager asks first. Chests, cooking stations, smelters and role signs come from
    /// that list. Each game keeps its own copy; nothing here is saved or sent.
    /// </summary>
    internal class Settlement
    {
        private static readonly Dictionary<Vector3Int, Settlement> s_all = new Dictionary<Vector3Int, Settlement>();
        private static float s_sweep;

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_all.Clear();
            s_sweep = 0f;
            s_compOf.Clear(); // 0.109.4
            PieceInfo.ResetWorld(); // 0.103.0
        }


        public readonly Vector3 Center;
        public readonly float Radius;
        public readonly List<Piece> Pieces = new List<Piece>();
        public readonly List<Container> AllChests = new List<Container>();
        public readonly List<RoleSign> Signs = new List<RoleSign>();
        public int Refreshes;

        private bool m_dirty = true;
        private float m_minNext;
        private float m_lastUsed;
        // 0.97.0: every piece seen here this session, by its id, with where it stood
        // 0.124.4: B is measured only for pieces that were built after the first read (or once they move); the first read
        // of a settlement measured all 10,000 pieces in one frame (47 ms). Unmeasured, a small box where it stands.
        private class Seen
        {
            public Vector3 At; public Bounds B; public bool Measured;
            public Bounds Box => Measured ? B : new Bounds(At, new Vector3(6f, 6f, 6f));
        }
        private readonly Dictionary<ZDOID, Seen> m_known = new Dictionary<ZDOID, Seen>();
        private bool m_knownOnce;
        private readonly List<Bounds> m_lastChanges = new List<Bounds>();
        public int RealChanges;
        private SettlementMap m_map;

        /// <summary>0.46.0: this settlement's own map of floors, stairs, doors and ladders (built when first asked).</summary>
        public SettlementMap Map => m_map ?? (m_map = new SettlementMap(this));

        private Settlement(Vector3 center, float radius)
        {
            Center = center;
            Radius = radius;
        }

        private static Vector3Int Key(Vector3 c, float r) =>
            new Vector3Int(Mathf.RoundToInt(c.x), Mathf.RoundToInt(c.z), Mathf.RoundToInt(r));

        /// <summary>The settlement around a villager's home (the banner position) with its radius.</summary>
        public static Settlement For(Vector3 center, float radius)
        {
            Vector3Int key = Key(center, radius);
            if (!s_all.TryGetValue(key, out Settlement s))
            {
                s = new Settlement(center, radius);
                s_all[key] = s;
            }
            s.m_lastUsed = Time.time;
            // 0.102.2: a new settlement lists its pieces at once (callers need its chests now); after that a refresh is
            // queued and done by TickAll, so no villager's job run pays for re-reading a whole base.
            if (s.Refreshes == 0) s.RefreshIfNeeded(whole: true);
            return s;
        }

        /// <summary>
        /// 0.102.2: called every frame from the plugin. Re-reads at most one changed settlement per frame (one that a
        /// villager asked for in the last minute), and forgets settlements nobody asked for in two minutes.
        /// </summary>
        internal static void TickAll()
        {
            if (s_all.Count == 0) return;
            float now = Time.time;
            Settlement next = null;
            foreach (Settlement s in s_all.Values)
            {
                if (s.m_pos >= 0) { next = s; break; } // 0.109.2: one under way goes on first
                if (next == null && s.m_dirty && now >= s.m_minNext && now - s.m_lastUsed <= 60f) next = s;
            }
            next?.RefreshIfNeeded();
            Sweep();
        }

        public static IEnumerable<Settlement> Loaded => s_all.Values;

        /// <summary>A piece was built or removed here: settlements that cover it list their pieces again.</summary>
        public static void PieceChanged(Vector3 pos)
        {
            foreach (Settlement s in s_all.Values)
                if (Vector3.Distance(s.Center, pos) <= s.Radius + 20f) s.m_dirty = true;
        }

        private static void Sweep()
        {
            if (Time.time < s_sweep) return;
            s_sweep = Time.time + 60f;
            s_unused.Clear(); // 0.102.2: a reused list instead of LINQ
            foreach (KeyValuePair<Vector3Int, Settlement> kv in s_all)
                // 0.124.4: 15 minutes (was 2): a trip out and back (an Eikthyr fight) no longer forgets the settlement, so
                // coming home doesn't read all its pieces again and build its walking map from scratch (7.9 s, a 200 ms frame).
                if (Time.time - kv.Value.m_lastUsed > 900f) s_unused.Add(kv.Key);
            foreach (Vector3Int k in s_unused) s_all.Remove(k);
            s_unused.Clear();
        }

        private static readonly List<Vector3Int> s_unused = new List<Vector3Int>();

        private static Bounds BoundsOf(Piece p)
        {
            Vector3 at = p.transform.position;
            Bounds b = new Bounds(at, Vector3.one);
            foreach (Collider c in p.GetComponentsInChildren<Collider>())
                if (c != null && !c.isTrigger && c.enabled) b.Encapsulate(c.bounds);
            return b;
        }

        // ---------- 0.109.2: a refresh is done a slice at a time ----------
        // Reading 10,000 pieces took tens of milliseconds in one frame. Now the piece list is gathered in one frame, then
        // RefreshMsPerFrame of each later frame works through it, and the lists everyone reads (Pieces, AllChests, Signs)
        // are swapped for the new ones only at the end. The first refresh of a settlement is still done whole (its callers
        // need its chests at once).

        private const double RefreshMsPerFrame = 1.5;
        private readonly List<Piece> m_next = new List<Piece>();
        private readonly List<Container> m_nextChests = new List<Container>();
        private readonly List<RoleSign> m_nextSigns = new List<RoleSign>();
        private int m_pos = -1; // -1: no refresh under way

        private void BeginRefresh()
        {
            m_next.Clear();
            Piece.GetAllPiecesInRadius(Center, Radius, m_next);
            m_pos = 0;
            m_measured = 0;
            m_nowIds.Clear();
            m_lastChanges.Clear();
            m_nextChests.Clear();
            m_nextSigns.Clear();
        }

        /// <summary>Works through the gathered pieces until 'ms' is used (no limit when ms &lt;= 0). True when all are done.</summary>
        private bool StepRefresh(double ms)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            double freq = System.Diagnostics.Stopwatch.Frequency;
            while (m_pos < m_next.Count)
            {
                if (ms > 0 && (m_pos & 63) == 0 && (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / freq >= ms) return false;
                Piece p = m_next[m_pos];
                if (p == null || p.m_nview == null || !p.m_nview.IsValid()) { m_next[m_pos++] = null; continue; }
                m_pos++;
                TrackPiece(p);
                // 0.103.0: what kind of piece each is was worked out once (PieceInfo), not asked of Unity again every refresh.
                PieceInfo info = PieceInfo.Of(p);
                if (info.Chest != null) m_nextChests.Add(info.Chest);
                if (info.Sign != null) m_nextSigns.Add(info.Sign);
            }
            return true;
        }

        /// <summary>One piece: seen before where it stands now, moved, or new (each change is passed to the map as a place).</summary>
        private void TrackPiece(Piece p)
        {
            // 0.96.0: ships rock and carts roll: they don't change the buildings or the walking map.
            if ((PieceInfo.Of(p).Kind & PieceKind.Moves) != 0) return;
            ZDO z = p.m_nview.GetZDO();
            if (z == null) return;
            m_nowIds.Add(z.m_uid);
            Vector3 at = p.transform.position;
            if (m_known.TryGetValue(z.m_uid, out Seen was))
            {
                if ((was.At - at).sqrMagnitude < 0.01f) return;
                Bounds b = BoundsOf(p);
                m_measured++;
                m_lastChanges.Add(was.Box); m_lastChanges.Add(b);
                was.At = at; was.B = b; was.Measured = true;
                return;
            }
            if (!m_knownOnce)
            {
                m_known[z.m_uid] = new Seen { At = at }; // 0.124.4: the first read only notes where each piece stands
                return;
            }
            Bounds nb = BoundsOf(p);
            m_measured++;
            m_known[z.m_uid] = new Seen { At = at, B = nb, Measured = true };
            m_lastChanges.Add(nb); // first seen: built now, or its area loaded in for the first time
        }

        private void FinishRefresh()
        {
            m_pos = -1;
            // Gone while its area is loaded: taken down. Gone with its area: only unloaded, still standing.
            List<ZDOID> gone = m_goneIds;
            gone.Clear();
            foreach (KeyValuePair<ZDOID, Seen> kv in m_known)
            {
                if (m_nowIds.Contains(kv.Key)) continue;
                bool unloaded = ZoneSystem.instance == null || !ZoneSystem.instance.IsZoneLoaded(kv.Value.At)
                                || (ZDOMan.instance != null && ZDOMan.instance.GetZDO(kv.Key) != null);
                if (unloaded) continue;
                gone.Add(kv.Key);
                m_lastChanges.Add(kv.Value.Box);
            }
            foreach (ZDOID id in gone) m_known.Remove(id);
            gone.Clear();
            m_nowIds.Clear();

            // The new lists, swapped in at once.
            Pieces.Clear();
            foreach (Piece p in m_next) if (p != null) Pieces.Add(p);
            m_next.Clear();
            AllChests.Clear(); AllChests.AddRange(m_nextChests); m_nextChests.Clear();
            Signs.Clear(); Signs.AddRange(m_nextSigns); m_nextSigns.Clear();
            m_with.Clear(); // 0.109.4: the PiecesWith lists are made again from the new pieces (0.109.2 left this out)
            Refreshes++;

            // 0.97.0: what was really built, taken down or moved is mended in the map, there. Pieces that only loaded in
            // or out with their area (walking about a big settlement) change nothing, so the map isn't built again for them.
            bool first = !m_knownOnce;
            m_knownOnce = true;
            if (first) m_map?.MarkStale();
            else if (m_lastChanges.Count > 0)
            {
                RealChanges += m_lastChanges.Count;
                if (m_map != null) foreach (Bounds b in m_lastChanges) m_map.Changed(b);
            }

            foreach (RoleSign rs in Signs)
            {
                rs.MarkStale(false); // contents read again; the outline is kept (0.97.0)
                if (m_lastChanges.Count > 0) rs.PiecesChanged(m_lastChanges);
            }

            // 0.42.0: pieces behind another player's ward are left alone, as a player would have to.
            Owner = Wards.SettlementOwner(Pieces, Center);
            Warded.Clear();
            if (Owner != 0L)
                foreach (Piece p in Pieces)
                    if ((PieceInfo.Of(p).Kind & PieceKind.Guarded) != 0 && Wards.Blocks(p.transform.position, Owner))
                        Warded.Add(p);
            if (Warded.Count > 0 && VLog.On) Plugin.Log.LogInfo($"[Villagers] settlement at {Center:F0}: {Warded.Count} chests, stations or doors are behind another player's ward and left alone");
        }

        /// <summary>
        /// Starts a refresh if something changed (at most every 2 s), or goes on with one under way. 'whole': all of it now
        /// (a new settlement); otherwise a slice of this frame.
        /// </summary>
        private void RefreshIfNeeded(bool whole = false)
        {
            if (m_pos < 0)
            {
                if (!m_dirty) return; // only once something was built, removed or loaded in around here
                if (Time.time < m_minNext) return; // pieces loading in can mark it often: list at most every 2 s
                m_minNext = Time.time + 2f;
                m_dirty = false;
            }
            long t0 = PerfMeter.Begin(); // 0.102.0: villager_perf times each refresh (0.109.2: each slice of one)
            try
            {
                if (m_pos < 0) BeginRefresh();
                if (StepRefresh(whole ? 0.0 : RefreshMsPerFrame)) FinishRefresh();
            }
            finally
            {
                PerfMeter.End(PerfMeter.Slot.SettlementRefresh, t0);
                PerfMeter.RefreshRun(t0, Center, m_pos < 0 ? Pieces.Count : m_next.Count, m_measured);
            }
        }

        public bool Refreshing => m_pos >= 0;

        private int m_measured; // 0.102.0: pieces measured for size in the last refresh (for villager_perf)
        private readonly HashSet<ZDOID> m_nowIds = new HashSet<ZDOID>();
        private readonly List<ZDOID> m_goneIds = new List<ZDOID>();

        /// <summary>0.42.0: the banner's builder, whose ward permission the settlement goes by (0 = none found).</summary>
        public long Owner;
        /// <summary>0.42.0: chests, stations and doors behind another player's ward, refreshed with the piece list.</summary>
        public readonly HashSet<Piece> Warded = new HashSet<Piece>();

        public bool IsWarded(Component c)
        {
            if (Warded.Count == 0 || c == null) return false;
            Piece p = c.GetComponent<Piece>();
            if (p == null) p = c.GetComponentInParent<Piece>();
            return p != null && Warded.Contains(p);
        }

        // ---------- buildings ----------

        public bool HasSigns => Signs.Count > 0;

        /// <summary>
        /// True once the settlement has a sign for a work or storage building (anything but a House or Guardhouse).
        /// Only then do chests have to be inside a signed building; a House sign alone leaves every other chest usable.
        /// </summary>
        public bool HasWorkSigns
        {
            get
            {
                for (int i = 0; i < Signs.Count; i++) if (Signs[i] && !Houses.IsHomeRole(Signs[i].CurrentRole)) return true;
                return false;
            }
        }

        public bool HasRole(RoleSign.Role role) => SignOf(role) != null;

        /// <summary>0.102.5: the first sign with this role, or null (a loop, where LINQ made garbage on every call).</summary>
        public RoleSign SignOf(RoleSign.Role role)
        {
            for (int i = 0; i < Signs.Count; i++) if (Signs[i] && Signs[i].CurrentRole == role) return Signs[i];
            return null;
        }

        /// <summary>The sign whose building holds this point, or null.</summary>
        public RoleSign BuildingAt(Vector3 pos) => RoleSign.Owning(pos);

        /// <summary>0.125.0: inside this settlement's ring (flat distance).</summary>
        public bool Contains(Vector3 pos) { Vector3 d = pos - Center; d.y = 0f; return d.magnitude <= Radius; }

        /// <summary>
        /// Chests villagers may use. With no role signs in the settlement, every usable chest counts (as before).
        /// A chest in a House never counts (those are homes). Once there are signs for work or storage buildings,
        /// only chests inside a signed building count. (0.7.1: a House sign alone used to switch every other chest off.)
        /// </summary>
        // 0.98.1: the usable chests and the building each is in, worked out at most once a second (and again after the
        // piece list is read), instead of for every chest search of every villager.
        private readonly List<Container> m_chests = new List<Container>();
        private readonly Dictionary<Container, RoleSign> m_chestIn = new Dictionary<Container, RoleSign>();
        private readonly HashSet<ZDOID> m_ownChests = new HashSet<ZDOID>();
        private float m_chestsUntil = -1f;
        private int m_chestsAs = -1;

        /// <summary>Shared: read it, never change it.</summary>
        public List<Container> Chests()
        {
            if (Time.time < m_chestsUntil && m_chestsAs == Refreshes)
            {
                // A chest taken down since: look again.
                bool gone = false;
                foreach (Container c in m_chests) if (!c) { gone = true; break; }
                if (!gone) return m_chests;
            }
            m_chestsUntil = Time.time + 1f;
            m_chestsAs = Refreshes;
            m_chests.Clear();
            m_chestIn.Clear();
            m_ownChests.Clear();
            if (VillagerConfig.Houses.Value)
                foreach (Villager v in Villager.Instances)
                    if (v && v.IsValid) { ZDOID id = Houses.ChestId(v); if (!id.IsNone()) m_ownChests.Add(id); }
            bool workSigns = HasWorkSigns;
            foreach (Container c in AllChests)
            {
                if (!ChestUtil.IsUsableChest(c)) continue;
                if (DiningTable.Is(c)) continue; // 0.124.4: a dining table is set by the cook, never a store
                if (ChestLabels.On && ChestLabels.IsKept(c)) continue; // 0.125.0: a player's own chest
                if (IsWarded(c)) continue; // 0.42.0
                RoleSign b = HasSigns ? BuildingAt(c.transform.position) : null;
                if (HasSigns)
                {
                    if (b != null && b.CurrentRole == RoleSign.Role.House) continue;
                    if (b == null && workSigns) continue;
                }
                // A chest that is a villager's own (phase 4) is theirs, not the settlement's.
                if (m_ownChests.Count > 0 && m_ownChests.Contains(Houses.IdOf(c))) continue;
                m_chests.Add(c);
                m_chestIn[c] = b;
            }
            return m_chests;
        }

        /// <summary>The building a settlement chest is in (null for none, or a chest that isn't one of Chests()).</summary>
        public RoleSign BuildingOfChest(Container c)
        {
            Chests();
            return c != null && m_chestIn.TryGetValue(c, out RoleSign b) ? b : null;
        }

        /// <summary>Chests inside buildings with one of these roles, in the order given.</summary>
        public List<Container> ChestsIn(params RoleSign.Role[] roles)
        {
            var list = new List<Container>();
            foreach (Container c in Chests())
            {
                RoleSign b = m_chestIn.TryGetValue(c, out RoleSign r) ? r : null;
                if (b != null && Array.IndexOf(roles, b.CurrentRole) >= 0) list.Add(c);
            }
            return list;
        }

        /// <summary>
        /// The pieces' T components (ones behind another player's ward left out). 0.103.0: worked out once per piece list,
        /// not on every call; looked for again when one of them is gone. Shared: read it, never change it. Each new piece
        /// list gets a new list, so one being read when the pieces are listed again isn't changed under the reader.
        /// </summary>
        public List<T> PiecesWith<T>() where T : Component
        {
            if (m_with.TryGetValue(typeof(T), out object had))
            {
                List<T> cached = (List<T>)had;
                bool gone = false;
                for (int i = 0; i < cached.Count; i++) if (!cached[i]) { gone = true; break; }
                if (!gone) return cached;
            }
            var list = new List<T>();
            var seen = new HashSet<int>();
            // 0.109.4: what each piece holds of this type is asked of Unity once per piece, not again after every refresh
            // (10,000 GetComponentInChildren calls in one frame each time the list was made again).
            if (!s_compOf.TryGetValue(typeof(T), out Dictionary<int, Component> of)) s_compOf[typeof(T)] = of = new Dictionary<int, Component>();
            if (of.Count > 200000) of.Clear();
            foreach (Piece p in Pieces)
            {
                if (p == null || Warded.Contains(p)) continue; // 0.42.0
                int id = p.GetInstanceID();
                if (!of.TryGetValue(id, out Component found)) { found = p.GetComponentInChildren<T>(); of[id] = found; }
                T c = found as T;
                if (c != null && seen.Add(c.GetInstanceID())) list.Add(c);
            }
            m_with[typeof(T)] = list;
            return list;
        }

        // 0.103.0: PiecesWith lists by type, emptied whenever the pieces are listed again.
        private readonly Dictionary<Type, object> m_with = new Dictionary<Type, object>();
        private static readonly Dictionary<Type, Dictionary<int, Component>> s_compOf = new Dictionary<Type, Dictionary<int, Component>>(); // 0.109.4

        // ---------- stock (for the scheduler) ----------

        private readonly Dictionary<string, int> m_stock = new Dictionary<string, int>();
        private float m_stockAt;

        /// <summary>
        /// How much of each item (by prefab name) the settlement has: in its chests, plus what is on its way
        /// (ore in smelters and kilns counts as the bar it becomes, raw food on a cooking station as the cooked food).
        /// Counted at most every 5 s.
        /// </summary>
        public Dictionary<string, int> Stock()
        {
            if (Time.time < m_stockAt) return m_stock;
            m_stockAt = Time.time + 5f;
            m_stock.Clear();
            foreach (Container c in Chests())
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    Add(ItemUtil.PrefabName(it), it.m_stack);

            foreach (Smelter s in PiecesWith<Smelter>())
            {
                if (!s.m_nview || !s.m_nview.IsValid()) continue;
                try
                {
                    ZDO z = s.m_nview.GetZDO();
                    int queued = z.GetInt("queued", 0);
                    for (int i = 0; i < queued; i++)
                    {
                        string from = z.GetString(ZKeys.Numbered("item", i), "");
                        Smelter.ItemConversion conv = null;
                        foreach (Smelter.ItemConversion x in s.m_conversion)
                            if (x.m_from && x.m_from.gameObject.name == from) { conv = x; break; }
                        if (conv != null && conv.m_to) Add(conv.m_to.gameObject.name, 1);
                    }
                }
                catch (Exception e) { VLog.Once("stock-smelter", "couldn't read a smelter's queue: " + e.Message); }
            }

            foreach (CookingStation st in PiecesWith<CookingStation>())
            {
                if (!st.m_nview || !st.m_nview.IsValid()) continue;
                try
                {
                    ZDO z = st.m_nview.GetZDO();
                    for (int i = 0; i < st.m_slots.Length; i++)
                    {
                        string item = z.GetString(ZKeys.Numbered("slot", i), "");
                        if (item.Length == 0) continue;
                        CookingStation.ItemConversion conv = null;
                        foreach (CookingStation.ItemConversion x in st.m_conversion)
                            if (x.m_from && x.m_from.gameObject.name == item) { conv = x; break; }
                        Add(conv != null && conv.m_to ? conv.m_to.gameObject.name : item, 1);
                    }
                }
                catch (Exception e) { VLog.Once("stock-cook", "couldn't read a cooking station: " + e.Message); }
            }
            return m_stock;
        }

        private void Add(string name, int n)
        {
            m_stock.TryGetValue(name, out int have);
            m_stock[name] = have + n;
        }

        /// <summary>Stock targets: the Storehouse sign's list if there is one, else the config default.</summary>
        public Dictionary<string, int> Targets(out string from)
        {
            RoleSign store = null;
            for (int i = 0; i < Signs.Count && store == null; i++)
                if (Signs[i] && Signs[i].CurrentRole == RoleSign.Role.Storehouse && Signs[i].TargetsText.Length > 0) store = Signs[i];
            if (store != null)
            {
                string named = store.BuildingName;
                from = named.Length > 0 ? "the Storehouse sign " + named : "the Storehouse sign";
                return store.ListOrDefault(); // 0.103.1: parsed once per change of the sign's text
            }
            from = "the config default";
            return VillagerConfig.DefaultTargets;
        }
    }

    /// <summary>0.103.0: what sort of piece something is, as far as settlements care.</summary>
    [Flags]
    internal enum PieceKind
    {
        None = 0,
        /// <summary>A ship or a cart: it moves, so it changes neither the buildings nor the walking map.</summary>
        Moves = 1,
        /// <summary>Has a Container.</summary>
        Chest = 2,
        /// <summary>Has a RoleSign.</summary>
        Sign = 4,
        /// <summary>A chest, crafting or cooking station, smelter, fermenter or door: left alone behind another player's ward.</summary>
        Guarded = 8
    }

    /// <summary>
    /// 0.103.0: each piece's kind and the components settlements read from it, worked out once and kept by the piece's
    /// id, so a settlement listing its pieces again doesn't ask Unity for six components of every piece each time.
    /// Forgotten when the piece goes (PieceWatch) or the world is left; looked at afresh every five minutes anyway, in
    /// case another mod gives a piece a part later.
    /// </summary>
    internal sealed class PieceInfo
    {
        public PieceKind Kind;
        public Container Chest;
        public RoleSign Sign;
        private float m_until;

        private const float Keep = 300f;
        private static readonly Dictionary<int, PieceInfo> s_byId = new Dictionary<int, PieceInfo>();
        public static int Made, Reused;

        public static PieceInfo Of(Piece p)
        {
            int id = p.GetInstanceID();
            if (s_byId.TryGetValue(id, out PieceInfo info) && Time.time < info.m_until)
            {
                Reused++;
                return info;
            }
            if (info == null)
            {
                info = new PieceInfo();
                s_byId[id] = info;
            }
            Made++;
            info.m_until = Time.time + Keep;
            info.Chest = p.GetComponent<Container>();
            info.Sign = p.GetComponent<RoleSign>();
            PieceKind k = PieceKind.None;
            if (p.GetComponent<Ship>() != null || p.GetComponent<Vagon>() != null) k |= PieceKind.Moves;
            if (info.Chest != null) k |= PieceKind.Chest | PieceKind.Guarded;
            if (info.Sign != null) k |= PieceKind.Sign;
            if (p.GetComponent<CraftingStation>() != null || p.GetComponent<CookingStation>() != null || p.GetComponent<Smelter>() != null
                || p.GetComponent<Fermenter>() != null || p.GetComponent<Door>() != null)
                k |= PieceKind.Guarded;
            info.Kind = k;
            return info;
        }

        public static void Forget(Piece p) => s_byId.Remove(p.GetInstanceID());

        public static int Count => s_byId.Count;

        internal static void ResetWorld()
        {
            s_byId.Clear();
            Made = Reused = 0;
        }
    }

    /// <summary>Phase 3: caps how many area searches all villagers together start in one frame.</summary>
    internal static class SearchBudget
    {
        private static int s_frame = -1;
        private static int s_used;
        public static int Granted, Deferred;

        public static bool TryTake()
        {
            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_used = 0; }
            if (s_used >= Mathf.Max(1, VillagerConfig.SearchesPerFrame.Value)) { Deferred++; return false; }
            s_used++;
            Granted++;
            return true;
        }
    }

    /// <summary>
    /// Marks settlements stale when a building piece appears or goes, or a ward is switched on or off. Patched by hand, so
    /// a game update that renames these methods only costs the refresh, not the whole mod.
    /// </summary>
    internal static class PieceWatch
    {
        public static void Patch(Harmony h)
        {
            TryPatch(h, "Awake");
            TryPatch(h, "OnDestroy");
            try // a ward switched on or off changes which pieces villagers may use
            {
                var m = AccessTools.Method(typeof(PrivateArea), "Interact");
                if (m != null) h.Patch(m, postfix: new HarmonyMethod(typeof(PieceWatch), nameof(WardChanged)));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't watch wards: {e.Message}"); }
        }

        private static void WardChanged(PrivateArea __instance)
        {
            if (__instance != null) Settlement.PieceChanged(__instance.transform.position);
        }

        private static void TryPatch(Harmony h, string method)
        {
            try
            {
                var m = AccessTools.Method(typeof(Piece), method);
                if (m == null) { Plugin.Log.LogWarning($"Piece.{method} not found; settlements won't notice new building"); return; }
                h.Patch(m, postfix: new HarmonyMethod(typeof(PieceWatch), method == "OnDestroy" ? nameof(Destroyed) : nameof(Changed)));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't watch Piece.{method}: {e.Message}"); }
        }

        private static void Changed(Piece __instance)
        {
            if (__instance != null) Settlement.PieceChanged(__instance.transform.position);
        }

        // 0.103.0: a piece going also drops what was known about it.
        private static void Destroyed(Piece __instance)
        {
            if (__instance is null) return;
            PieceInfo.Forget(__instance);
            if (__instance != null) Settlement.PieceChanged(__instance.transform.position);
        }
    }
}
