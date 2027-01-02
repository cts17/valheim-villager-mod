using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A building going up for a player who chose it at a building sign. It's kept on that sign: the whole plan (packed, so a later
    /// version of the mod that draws it differently doesn't change one that's begun), where it stands,
    /// who ordered it, which of its pieces they know how to make, and whether it's being built, waits, or is done. Which pieces
    /// stand isn't saved: the pieces themselves say so (BuildMarks).
    /// </summary>
    public class BuildSite : MonoBehaviour
    {
        internal enum State { None = 0, Building = 1, Paused = 2, Done = 3, TakingDown = 4 }

        private static readonly int K_Id = "vlg_bs_id".GetStableHashCode(), K_Plan = "vlg_bs_plan".GetStableHashCode(), K_Name = "vlg_bs_name".GetStableHashCode(),
            K_Kind = "vlg_bs_kind".GetStableHashCode(), K_At = "vlg_bs_at".GetStableHashCode(), K_Yaw = "vlg_bs_yaw".GetStableHashCode(), K_State = "vlg_bs_state".GetStableHashCode(),
            K_By = "vlg_bs_by".GetStableHashCode(), K_Known = "vlg_bs_known".GetStableHashCode(), K_Help = "vlg_bs_nohelp".GetStableHashCode(), K_Stood = "vlg_bs_stood".GetStableHashCode();

        /// <summary>How far from its sign a building may stand, and from the settlement for its people to come and build.</summary>
        internal const float Far = 50f, PastEdge = 60f, BoardChests = 20f;

        internal static readonly List<BuildSite> All = new List<BuildSite>();

        private ZNetView m_nview;
        private bool m_ghost;

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_ghost = m_nview == null || m_nview.GetZDO() == null;
            if (!m_ghost) All.Add(this);
        }

        private void OnDestroy() => All.Remove(this);

        internal static void ResetWorld() { All.RemoveAll(s => !s); s_lookAt = 0f; }

        internal static BuildSite Find(long id)
        {
            if (id != 0L) foreach (BuildSite s in All) if (s && s.Id == id) return s;
            return null;
        }

        // ---------- what's saved ----------

        internal bool IsValid => !m_ghost && m_nview != null && m_nview.IsValid();
        private ZDO Zdo => m_nview.GetZDO();
        internal long Id => IsValid ? Zdo.GetLong(K_Id, 0L) : 0L;
        internal State Now => IsValid && Zdo.GetLong(K_Id, 0L) != 0L ? (State)Zdo.GetInt(K_State, 0) : State.None;
        internal bool Has => Now != State.None;
        internal string PlanName => IsValid ? Zdo.GetString(K_Name, "") : "";
        internal int Kind => IsValid ? Zdo.GetInt(K_Kind, -1) : -1;
        internal Vector3 At => Zdo.GetVec3(K_At, transform.position);
        internal float Yaw => Zdo.GetFloat(K_Yaw, 0f);
        internal long By => IsValid ? Zdo.GetLong(K_By, 0L) : 0L;
        /// <summary>Whoever has nothing else to do lends a hand.</summary>
        internal bool FreeHands => IsValid && !Zdo.GetBool(K_Help, false);
        internal RoleSign Sign => GetComponent<RoleSign>();
        internal bool CanEdit => IsValid && PrivateArea.CheckAccess(transform.position, 0f, false, false);

        private ZDO Write() { m_nview.ClaimOwnership(); return Zdo; }

        // ---------- the plan, read once ----------

        private long m_readOf;
        private List<PlanPart> m_parts;
        private List<PlanSpot> m_spots = new List<PlanSpot>();
        private PlanParts.Info[] m_infos = new PlanParts.Info[0];
        private PlanCost[] m_costs;
        private string m_costsKnown; // what those were worked out from
        private bool m_costsPaid;
        private PlanParts.Unlocks m_costsUnlocks;
        private float m_reach;

        private void Read()
        {
            long id = Id;
            if (id == m_readOf && m_parts != null) return;
            if (!PlanParts.Ready) return;
            m_readOf = id;
            m_costs = null;
            m_countOf = -1;
            m_parts = id != 0L ? PlanPack.Unpack(Zdo.GetByteArray(K_Plan, null)) : null;
            if (m_parts == null)
            {
                if (id != 0L) VLog.Once("plan-unread-" + id, $"Villagers: the plan of {PlanName} can't be read");
                m_parts = new List<PlanPart>();
            }
            m_infos = m_parts.Select(p => PlanParts.Of(p.Prefab)).ToArray();
            m_spots = PlanParts.Spots(m_parts);
            m_reach = 0f;
            foreach (PlanPart p in m_parts) m_reach = Mathf.Max(m_reach, Mathf.Sqrt(p.X * p.X + p.Z * p.Z));
        }

        internal List<PlanPart> Parts { get { Read(); return m_parts ?? new List<PlanPart>(); } }
        internal PlanParts.Info InfoOf(int i) { Read(); return m_infos[i]; }
        internal float Reach { get { Read(); return m_reach + 3f; } }
        internal Vector3 PosOf(int i) => At + Quaternion.Euler(0f, Yaw, 0f) * PlanParts.Pos(m_parts[i]);
        internal Quaternion RotOf(int i) => Quaternion.Euler(0f, Yaw, 0f) * PlanParts.Rot(m_parts[i]);

        private static readonly PlanCost s_free = new PlanCost();

        /// <summary>What each piece takes, by number; null for one that isn't built (not in this game, or not known yet).</summary>
        internal PlanCost[] Costs
        {
            get
            {
                Read();
                if (m_parts == null) return new PlanCost[0];
                string known = Zdo.GetString(K_Known, "");
                bool paid = VillagerConfig.BuildForMeCost.Value;
                PlanParts.Unlocks unlocks = VillagerConfig.BuildForMeUnlocks.Value;
                if (m_costs != null && paid == m_costsPaid && unlocks == m_costsUnlocks && (ReferenceEquals(known, m_costsKnown) || known == m_costsKnown)) return m_costs;
                m_costsKnown = known; m_costsPaid = paid; m_costsUnlocks = unlocks;
                m_countOf = -1;
                var set = new HashSet<string>(known.Split('|'));
                bool all = unlocks == PlanParts.Unlocks.Off;
                m_costs = new PlanCost[m_parts.Count];
                for (int i = 0; i < m_costs.Length; i++)
                    m_costs[i] = m_infos[i].Why.Length > 0 || !(all || set.Contains(m_parts[i].Prefab)) ? null : paid ? m_infos[i].Cost : s_free;
                return m_costs;
            }
        }

        /// <summary>Adds what this player knows how to make to what may be built. More players who look know more together.</summary>
        internal void Learn(Player p)
        {
            if (!Has || p == null || !PlanParts.Ready) return;
            Read();
            var known = new HashSet<string>(Zdo.GetString(K_Known, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
            bool more = false;
            foreach (string prefab in m_parts.Select(x => x.Prefab).Distinct())
            {
                PlanParts.Info i = PlanParts.Of(prefab);
                if (i.Why.Length == 0 && !known.Contains(prefab) && PlanParts.Knows(p, i)) { known.Add(prefab); more = true; }
            }
            if (more) Write().Set(K_Known, string.Join("|", known.OrderBy(x => x, StringComparer.Ordinal)));
        }

        // ---------- how far it is ----------

        internal struct Count { public int Stand, Of, Out, Locked; }

        private int m_countOf = -1;
        private Count m_count;

        /// <summary>Everything that could stand of it is loaded here, so what isn't seen isn't there.</summary>
        internal bool Loaded => Has && Net.AreaLoaded(At, Reach);

        /// <summary>Pieces standing, of those to be built; left out for good; waiting until they're known.</summary>
        internal Count Counted
        {
            get
            {
                PlanCost[] costs = Costs;
                BuildMarks.Set set = BuildMarks.Of(Id);
                int v = set.Version * 31 + set.Stands.Count;
                if (v == m_countOf) return m_count;
                m_countOf = v;
                var c = new Count();
                for (int i = 0; i < costs.Length; i++)
                {
                    bool stands = set.Stands.ContainsKey(i);
                    if (costs[i] != null || stands) c.Of++;
                    else if (m_infos[i].Why.Length > 0) c.Out++;
                    else c.Locked++;
                    if (stands) c.Stand++;
                }
                return m_count = c;
            }
        }

        /// <summary>"212 of 2,192", also from afar, when not all of it is loaded.</summary>
        internal string Progress
        {
            get
            {
                Count c = Counted;
                int stand = Loaded ? c.Stand : Mathf.Max(c.Stand, Zdo.GetInt(K_Stood, 0));
                return $"{stand:N0} of {c.Of:N0}";
            }
        }

        internal float Done01 { get { Count c = Counted; return c.Of > 0 ? Mathf.Clamp01((float)(Loaded ? c.Stand : Mathf.Max(c.Stand, Zdo.GetInt(K_Stood, 0))) / c.Of) : 0f; } }

        internal PlanView View(Func<int, bool> taken)
        {
            PlanCost[] costs = Costs;
            BuildMarks.Set set = BuildMarks.Of(Id);
            return new PlanView { Spots = m_spots, Costs = costs, Stands = set.Stands.ContainsKey, Taken = taken };
        }

        /// <summary>What's still to be built takes this much.</summary>
        internal Dictionary<string, int> StillTakes()
        {
            PlanCost[] costs = Costs;
            BuildMarks.Set set = BuildMarks.Of(Id);
            return PlanLoads.Bill(Enumerable.Range(0, costs.Length).Where(i => !set.Stands.ContainsKey(i)), costs);
        }

        // ---------- whose chests ----------

        private float m_stoneAt, m_chestsAt, m_stockAt;
        private SettlementBanner m_stone;
        private List<Container> m_chests = new List<Container>();
        private Dictionary<string, int> m_stock = new Dictionary<string, int>();

        /// <summary>The settlement whose people build it: the one it stands in, else the nearest whose edge isn't far.</summary>
        internal SettlementBanner Stone
        {
            get
            {
                if (Time.time < m_stoneAt && (m_stone == null || m_stone)) return m_stone;
                m_stoneAt = Time.time + 5f;
                m_stone = SettlementBanner.FindCovering(transform.position);
                if (m_stone != null) return m_stone;
                float best = float.MaxValue;
                foreach (SettlementBanner b in SettlementBanner.All)
                {
                    if (!b) continue;
                    float d = Vector3.Distance(b.transform.position, transform.position) - b.Range;
                    if (d <= PastEdge && d < best) { best = d; m_stone = b; }
                }
                return m_stone;
            }
        }

        /// <summary>The settlement's chests, and for a site outside one those standing by its sign. Shared: only read it.</summary>
        internal List<Container> Chests()
        {
            if (Time.time < m_chestsAt) { m_chests.RemoveAll(c => !c); return m_chests; }
            m_chestsAt = Time.time + 3f;
            SettlementBanner b = Stone;
            m_chests = b != null ? new List<Container>(Settlement.For(b.transform.position, b.Range).Chests()) : new List<Container>();
            if (b == null || Vector3.Distance(b.transform.position, transform.position) > b.Range)
                foreach (Container c in Scan.Of<Container>(transform.position, BoardChests))
                    if (!m_chests.Contains(c) && ChestUtil.IsUsableChest(c) && !DiningTable.Is(c) && !(ChestLabels.On && ChestLabels.IsKept(c)) && !Wards.Blocks(c.transform.position, By)) m_chests.Add(c);
            return m_chests;
        }

        /// <summary>What those chests have to spare, by the items' $names. The Stock tab's minimums stay.</summary>
        internal Dictionary<string, int> InChests()
        {
            if (Time.time < m_stockAt) return m_stock;
            m_stockAt = Time.time + 2f;
            var d = new Dictionary<string, int>();
            foreach (Container c in Chests())
            {
                if (!ChestUtil.IsUsableChest(c)) continue;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    if (!Pickup.Reserved(it)) { d.TryGetValue(it.m_shared.m_name, out int n); d[it.m_shared.m_name] = n + it.m_stack; }
            }
            SettlementBanner b = Stone;
            if (b != null)
            {
                Settlement s = Settlement.For(b.transform.position, b.Range);
                foreach (string kept in StockControl.Minimums(s).Keys) if (d.TryGetValue(kept, out int n)) d[kept] = Mathf.Min(n, StockControl.Spare(s, kept));
            }
            return m_stock = d;
        }

        internal void StockChanged() => m_stockAt = 0f;

        private float m_lacksAt;
        private string m_lacks = "";

        /// <summary>What it waits for, when nothing more can be built with what there is: "Stone", or "".</summary>
        internal string Lacks()
        {
            if (Time.time < m_lacksAt) return m_lacks;
            m_lacksAt = Time.time + 3f;
            m_lacks = "";
            if (Now == State.Building && PlanLoads.Next(View(i => false), InChests(), PlanParts.Weight, float.MaxValue, 99, 1, out KeyValuePair<string, int>? lacks).Count == 0 && lacks.HasValue)
                m_lacks = Loc.Of(lacks.Value.Key);
            return m_lacks;
        }

        // ---------- who builds ----------

        internal IEnumerable<Villager> Crew => Villager.Instances.Where(v => v && v.IsValid && BuildWork.SiteOf(v) == Id);

        // ---------- orders ----------

        /// <summary>A new building. The pieces come in building order (PlanPlacer sees to that).</summary>
        internal void Begin(Player p, IList<PlanPart> ordered, string name, int kind, Vector3 at, float yaw, long id)
        {
            if (!IsValid) return;
            ZDO z = Write();
            z.Set(K_Plan, PlanPack.Pack(ordered));
            z.Set(K_Name, name);
            z.Set(K_Kind, kind);
            z.Set(K_At, at);
            z.Set(K_Yaw, yaw);
            z.Set(K_By, p.GetPlayerID());
            z.Set(K_Known, "");
            z.Set(K_Stood, 0);
            z.Set(K_State, (int)State.Building);
            z.Set(K_Id, id);
            Hold(true);
            Learn(p);
        }

        internal static long NewId()
        {
            long id;
            do id = ((long)UnityEngine.Random.Range(1, int.MaxValue) << 32) | (uint)UnityEngine.Random.Range(int.MinValue, int.MaxValue); while (id == 0L);
            return id;
        }

        internal void Pause(bool on) { if (Now == (on ? State.Building : State.Paused)) Write().Set(K_State, (int)(on ? State.Paused : State.Building)); }
        internal void SetFreeHands(bool on) { if (IsValid) Write().Set(K_Help, !on); }

        /// <summary>Forgets the plan. What stands stays, and is kept up where it wouldn't hold by itself.</summary>
        internal void Stop()
        {
            if (!Has) return;
            long id = Id;
            foreach (Villager v in Crew.ToList()) BuildWork.Send(v, 0L);
            bool nothing = Loaded && Counted.Stand == 0;
            bool done = Now == State.Done;
            foreach (Piece p in BuildMarks.Of(id).Stands.Values.ToList()) BuildMarks.Unmark(p);
            Forget();
            if (nothing && !done) Sign?.TraceAgain(null);
        }

        private void Forget()
        {
            ZDO z = Write();
            z.Set(K_State, 0);
            z.Set(K_Id, 0L);
            z.Set(K_Plan, new byte[0]);
            z.Set(K_Known, "");
            m_readOf = 0L;
            m_parts = null;
        }

        /// <summary>Down again, piece by piece from the top; what they took goes back into the chests.</summary>
        internal void TakeDown()
        {
            if (!Has) return;
            foreach (Villager v in Crew.ToList()) BuildWork.Send(v, 0L);
            Write().Set(K_State, (int)State.TakingDown);
        }

        // ---------- one piece ----------

        /// <summary>It's there already. Looks at the place itself too, for one another game has only just marked.</summary>
        internal bool Stands(int i)
        {
            if (BuildMarks.Of(Id).Stands.ContainsKey(i)) return true;
            BuildMarks.LookAround(Id, PosOf(i), 0.5f);
            return BuildMarks.Of(Id).Stands.ContainsKey(i);
        }

        /// <summary>Puts up one piece. False while a player stands in its place.</summary>
        internal bool Put(int i, Player helper = null)
        {
            PlanParts.Info info = InfoOf(i);
            Vector3 at = PosOf(i);
            Quaternion rot = RotOf(i);
            Vector3 mid = at + rot * info.Box.center;
            if (info.Piece == null || BuildMarks.Of(Id).Stands.ContainsKey(i)) return true;
            // nobody gets walled in; a player may lay the floor they stand on, as with the hammer itself
            if (!(helper != null && m_spots[i].Ground) && (Player.GetClosestPlayer(mid, 1.3f) != null || Player.GetClosestPlayer(mid - Vector3.up * 1.2f, 0.9f) != null)) return false;
            GameObject go = Instantiate(info.Go, at, rot);
            ZNetView v = go.GetComponent<ZNetView>();
            Piece p = go.GetComponent<Piece>();
            if (v == null || !v.IsValid()) { Destroy(go); return true; }
            PlanPart part = m_parts[i];
            if (part.Scaled) { v.GetZDO().Set(BuildMarks.K_Size, PlanParts.Scale(part)); go.transform.localScale = PlanParts.Scale(part); }
            p.SetCreator(By, Splatform.PlatformUserID.None);
            BuildMarks.Mark(p, Id, i);
            WearNTear w = go.GetComponent<WearNTear>();
            if (w != null) w.OnPlaced();
            try { p.m_placeEffect?.Create(at, rot, go.transform); }
            catch (Exception e) { VLog.Once("plan-effect-" + info.Prefab, $"Villagers: {info.Prefab}'s building sound failed: {e.Message}"); }
            return true;
        }

        // ---------- now and then ----------

        /// <summary>"Building, 212 of 436", "Waits for Stone", or "" with nothing going on.</summary>
        internal string Says
        {
            get
            {
                switch (Now)
                {
                    case State.Building:
                        string lacks = Lacks();
                        return lacks.Length > 0 ? $"Waits for {lacks}, {Progress}" : Counted.Of > 0 && Counted.Stand >= Counted.Of ? $"{Counted.Locked:N0} pieces aren't known yet" : $"Building, {Progress}";
                    case State.Paused: return $"Paused, {Progress}";
                    case State.Done: return "Finished";
                    case State.TakingDown: return "Coming down";
                    default: return "";
                }
            }
        }

        private static float s_lookAt;
        private float m_savedAt, m_aroundAt;
        private readonly Dictionary<string, int> m_back = new Dictionary<string, int>(); // from what's been taken down, by item prefab
        private float m_backAt;

        /// <summary>Every frame, on every game.</summary>
        internal static void TickAll()
        {
            BuildSupport.Tick();
            for (int i = All.Count - 1; i >= 0; i--)
            {
                BuildSite s = All[i];
                if (!s || !s.IsValid || !s.m_nview.IsOwner()) continue;
                State now = s.Now;
                if (now == State.TakingDown) s.DownFrame();
                else if (now == State.Building && ByItself && Time.time >= s.m_ownAt) s.OwnPiece();
            }
            if (Time.time < s_lookAt) return;
            s_lookAt = Time.time + 1f;
            for (int i = All.Count - 1; i >= 0; i--) if (All[i]) { bool has = All[i].Has; All[i].Hold(has); if (has) All[i].Second(); }
        }

        private bool m_held;

        /// <summary>The sign itself needs no support while it holds a plan: the ground or wall it's on may be changed under it.</summary>
        private void Hold(bool on)
        {
            if (on == m_held) return;
            m_held = on;
            WearNTear w = GetComponent<WearNTear>();
            if (w != null) w.m_noSupportWear = !on;
        }

        private void Second()
        {
            BuildMarks.Tidy(BuildMarks.Of(Id));
            if (Time.time >= m_aroundAt && Now != State.Done) { m_aroundAt = Time.time + 10f; BuildMarks.LookAround(Id, At, Reach + 2f); }
            Player me = Player.m_localPlayer;
            if (Now == State.Building && me != null && me.GetPlayerID() == By && Mathf.FloorToInt(Time.time) % 15 == 0 && Vector3.Distance(me.transform.position, transform.position) < 150f) Learn(me);
            if (!m_nview.IsOwner() || Now != State.Building || !Loaded) return;
            Count c = Counted;
            if (c.Of > 0 && c.Stand >= c.Of && c.Locked == 0) { Finished(c); return; }
            // not at every piece: the whole plan goes over the network again with it
            if (Time.time < m_savedAt) return;
            m_savedAt = Time.time + 90f;
            if (Zdo.GetInt(K_Stood, 0) != c.Stand) Zdo.Set(K_Stood, c.Stand);
        }

        private void Finished(Count c)
        {
            Zdo.Set(K_State, (int)State.Done);
            Zdo.Set(K_Stood, c.Stand);
            foreach (Villager v in Crew.ToList()) BuildWork.Send(v, 0L);
            BuildSupport.Start(Id, PlanName, By);
            Net.Tell(By, $"{PlanName} is finished", true);
            Saga.Note(transform.position, $"{PlanName} was built");
            Settlement.PieceChanged(At);
        }

        // ---------- without builders ----------

        internal enum Builders { Villagers, Nobody }

        /// <summary>Nobody has to build it: the pieces go up one by one, still out of the chests.</summary>
        internal static bool ByItself => VillagerConfig.BuildForMe.Value && VillagerConfig.BuildForMeBuilders.Value == Builders.Nobody;

        private float m_ownAt;

        private void OwnPiece()
        {
            m_ownAt = Time.time + Mathf.Max(0.1f, VillagerConfig.BuildForMeSeconds.Value);
            if (!Loaded) return;
            List<int> next = PlanLoads.Next(View(i => false), InChests(), PlanParts.Weight, float.MaxValue, 99, 1, out _);
            if (next.Count == 0) { m_ownAt = Time.time + 3f; return; }
            PlanCost cost = Costs[next[0]];
            if (cost == null || Stands(next[0])) return;
            if (!PutPaid(next[0], null)) m_ownAt = Time.time + 2f;
        }

        /// <summary>
        /// Puts up one piece and takes what it costs: out of the helper's own pack first, the rest out of the chests. False, with
        /// nothing taken, when there isn't enough or someone stands in its place.
        /// </summary>
        internal bool PutPaid(int i, Player helper)
        {
            PlanCost cost = Costs[i];
            if (cost == null) return false;
            Inventory pack = helper != null ? helper.GetInventory() : null;
            bool free = helper != null && helper.NoCostCheat();
            // taken first, and given back when it can't be put up: what it takes may be spread over several chests
            var hand = new Inventory("vlg_site", null, 8, 8);
            var own = new List<KeyValuePair<string, int>>();
            bool all = true;
            foreach (KeyValuePair<string, int> n in cost.Needs)
            {
                if (free) break;
                int left = n.Value, mine = pack != null ? Mathf.Min(left, pack.CountItems(n.Key)) : 0;
                if (mine > 0) own.Add(new KeyValuePair<string, int>(n.Key, mine));
                left -= mine;
                foreach (Container c in Chests())
                {
                    if (left <= 0) break;
                    Settlement guard = StockControl.Guarding(c);
                    if (ChestUtil.IsUsableChest(c)) left -= ChestUtil.Take(c, hand, it => it.m_shared.m_name == n.Key && !Pickup.Reserved(it) && (guard == null || StockControl.MayUse(guard, it)), left, false);
                }
                if (left > 0) { all = false; break; }
            }
            if (hand.NrOfItems() > 0) StockChanged();
            if (all && Put(i, helper))
            {
                foreach (KeyValuePair<string, int> n in own) pack.RemoveItem(n.Key, n.Value);
                return true;
            }
            foreach (ItemDrop.ItemData it in hand.GetAllItems()) if (it.m_dropPrefab != null) { m_back.TryGetValue(it.m_dropPrefab.name, out int had); m_back[it.m_dropPrefab.name] = had + it.m_stack; }
            GiveBack();
            return false;
        }

        // ---------- down again ----------

        private void DownFrame()
        {
            if (!Loaded) return;
            BuildMarks.Set set = BuildMarks.Of(Id);
            int n = 0;
            foreach (int i in set.Stands.Keys.OrderByDescending(k => k).Take(8).ToList())
            {
                if (!set.Stands.TryGetValue(i, out Piece p) || !p) continue;
                ZDO z = p.m_nview.GetZDO();
                if (z.GetBool(BuildMarks.K_Before, false) || BuildMarks.HoldsThings(p)) { BuildMarks.Unmark(p); continue; } // a player's own, or a chest with things in it
                p.m_nview.ClaimOwnership();
                if (VillagerConfig.BuildForMeCost.Value)
                    foreach (Piece.Requirement r in p.m_resources ?? new Piece.Requirement[0])
                        if (r?.m_resItem != null && r.m_recover && r.m_amount > 0) { string item = r.m_resItem.gameObject.name; m_back.TryGetValue(item, out int had); m_back[item] = had + r.m_amount; }
                if (n++ == 0) { WearNTear w = p.GetComponent<WearNTear>(); if (w != null) w.m_destroyedEffect?.Create(p.transform.position, p.transform.rotation); }
                ZNetScene.instance.Destroy(p.gameObject);
            }
            bool over = set.Stands.Count == 0;
            if (over || Time.time >= m_backAt) { m_backAt = Time.time + 1f; GiveBack(); }
            if (!over) return;
            Forget();
            Sign?.TraceAgain(null);
            Settlement.PieceChanged(transform.position);
        }

        private void GiveBack()
        {
            if (m_back.Count == 0) return;
            List<Container> chests = Chests();
            foreach (KeyValuePair<string, int> kv in m_back)
            {
                int left = kv.Value;
                foreach (Container c in chests)
                {
                    if (left <= 0) break;
                    if (ChestUtil.IsUsableChest(c) && !ChestLabelsSayNo(c, kv.Key)) left -= ChestUtil.Put(c, kv.Key, left, false);
                }
                if (left > 0) ItemUtil.AddOrDrop(null, kv.Key, left, transform.position + Vector3.up * 0.5f);
            }
            m_back.Clear();
            StockChanged();
        }

        private static bool ChestLabelsSayNo(Container c, string prefab) { List<string> l = ChestLabels.Labels(c); return ChestLabels.On && l.Count > 0 && !l.Contains(prefab); }
    }
}
