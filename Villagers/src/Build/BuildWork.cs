using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager building from a building: picks the next pieces they can carry the material for, fetches it from the chests,
    /// walks over and puts them up one by one, from the ground. It isn't a job of its own. The crew you pick for a site leave
    /// their own job for it during work hours; anyone else with nothing to do lends a hand, a load at a time. Companions you
    /// send build too, wherever the site is. Food, sleep, fights and calls come first, as with any work.
    ///
    /// The pieces someone is on are saved on them (K_On), so builders keep out of each other's way, also when different games
    /// run them.
    /// </summary>
    internal sealed class BuildWork : VillagerJob
    {
        internal const string SendRpc = "VLG_BuildSend";
        private static readonly int K_Site = "vlg_build_site".GetStableHashCode();   // the site they were picked for
        private static readonly int K_On = "vlg_build_on".GetStableHashCode();       // "site id:3-9,12"
        private static readonly int K_OnAt = "vlg_build_onat".GetStableHashCode();  // and when they were last at it: asleep or eating, they hold nothing up
        private static readonly int K_Back = "vlg_build_back".GetStableHashCode();   // followed you before: follows you again after

        private const int MostPieces = 30;
        private const float FreeAfter = 10f; // this long with nothing to do before they help

        public BuildWork(Villager v) : base(v) { }
        public override Villager.JobType Type => V.ActiveJob;
        public override void Tick(float dt) { }

        // ---------- who's on which site ----------

        internal static long SiteOf(Villager v) => v.Zdo.GetLong(K_Site, 0L);

        /// <summary>Puts someone on a site's crew, or with 0 off it. From any game.</summary>
        internal static void Send(Villager v, long site)
        {
            if (v == null || !v.IsValid || SiteOf(v) == site) return;
            v.m_nview.InvokeRPC(SendRpc, site);
        }

        internal static void RPC_Send(Villager v, long sender, long site)
        {
            if (!v.IsRunHere) return;
            ZDO z = v.Zdo;
            if (z.GetLong(K_Site, 0L) == site) return;
            z.Set(K_Site, site);
            if (site == 0L) { Back(v); return; }
            if (v.CurrentMode == Villager.Mode.Follow)
            {
                z.Set(K_Back, true);
                z.Set(Pointing.K_WasFollowing, true); // the call key has them follow you again
                v.SetModeHere(Villager.Mode.Wait);
            }
        }

        /// <summary>A new order of another kind: off the site. (Pointing.Forget, on the game that runs them.)</summary>
        internal static void Forget(Villager v)
        {
            if (v.Zdo.GetLong(K_Site, 0L) != 0L) v.Zdo.Set(K_Site, 0L);
            if (v.Zdo.GetBool(K_Back, false)) v.Zdo.Set(K_Back, false);
        }

        /// <summary>A companion who's done follows you again.</summary>
        private static void Back(Villager v)
        {
            if (!v.Zdo.GetBool(K_Back, false)) return;
            v.Zdo.Set(K_Back, false);
            if (v.CurrentMode != Villager.Mode.Wait) return;
            v.Zdo.Set(Pointing.K_WasFollowing, false);
            v.SetModeHere(Villager.Mode.Follow);
        }

        /// <summary>The ones this site may be built by: who lives there, and a player's own who are with them.</summary>
        internal static List<Villager> Hands(BuildSite s, Player p)
        {
            SettlementBanner stone = s.Stone;
            return Villager.Instances.Where(v => v && v.IsValid && (Lives(v, stone) || (v.IsMine(p) && Companion(v) && Vector3.Distance(v.transform.position, s.transform.position) < 60f)))
                .OrderByDescending(Companion).ThenBy(v => v.VName).ToList();
        }

        private static bool Lives(Villager v, SettlementBanner stone) =>
            stone != null && v.CurrentMode == Villager.Mode.Work && v.HasHome && SettlementBanner.FindAtHome(v.HomePos) == stone;

        internal static bool Companion(Villager v) => v.CurrentMode == Villager.Mode.Follow || v.CurrentMode == Villager.Mode.Wait;

        // ---------- each run ----------

        private BuildSite m_site;
        private List<int> m_load = new List<int>();
        private Dictionary<string, int> m_need; // still to fetch; null once they've started building
        private Container m_from;
        private float m_nextAt, m_lookAt, m_helpAt, m_waitAt, m_noWalk, m_touchAt;
        private int m_coins; // their own, before any for the building
        private int m_stoodBy = -1;
        private Vector3 m_stand;
        private string m_wait = "";

        /// <summary>
        /// A resident, before their own job. stays: a job that must be at its post (a trader, a healer), who only builds when
        /// picked. True while they're at it.
        /// </summary>
        internal bool Resident(float dt, bool stays)
        {
            if (!VillagerConfig.BuildForMe.Value || BuildSite.ByItself || BuildSite.All.Count == 0) return Quit();
            BuildSite s = BuildSite.Find(SiteOf(V));
            bool picked = s != null && s.Now == BuildSite.State.Building;
            if (!picked && m_load.Count > 0 && m_site != null && m_site && m_site.Now == BuildSite.State.Building) s = m_site; // a free hand sees a load through
            else if (!picked)
            {
                s = null;
                if (!stays && V.IdleSince >= 0f && Time.time - V.IdleSince >= FreeAfter && Time.time >= m_helpAt && (s = Near()) == null) m_helpAt = Time.time + 3f;
            }
            if (s == null) return Quit();
            if (Work(s, dt)) return true;
            if (!picked) m_helpAt = Time.time + (m_wait.Length > 0 ? 20f : 2f); // and back to see whether there's work of their own
            return false; // picked, but nothing to do for them there now: their own job meanwhile
        }

        /// <summary>A companion sent to a site, waiting otherwise. True while on it.</summary>
        internal bool Sent(float dt)
        {
            long id = SiteOf(V);
            if (id == 0L) return false;
            BuildSite s = VillagerConfig.BuildForMe.Value && !BuildSite.ByItself ? BuildSite.Find(id) : null;
            if (s == null || s.Now == BuildSite.State.Done || s.Now == BuildSite.State.None || s.Now == BuildSite.State.TakingDown)
            {
                if (s == null && Time.time < m_lookAt) return true;
                if (s == null && m_lookAt <= 0f) { m_lookAt = Time.time + 20f; return true; } // the sign may only not have loaded yet
                m_lookAt = 0f;
                Quit();
                V.Zdo.Set(K_Site, 0L);
                Back(V);
                return false;
            }
            m_lookAt = 0f;
            if (s.Now == BuildSite.State.Building && Work(s, dt)) return true;
            string why = s.Now == BuildSite.State.Paused ? "building is paused" : m_wait.Length > 0 ? m_wait : "waiting at the building site";
            if (StoreAt(s, dt)) return true;
            if (Vector3.Distance(V.transform.position, s.transform.position) > 6f) V.MoveTo(s.transform.position, 4f, dt);
            else V.StopMoving();
            V.SetStatus(why);
            return true;
        }

        private BuildSite Near()
        {
            SettlementBanner home = SettlementBanner.FindAtHome(V.HomePos);
            BuildSite best = null;
            float bestD = float.MaxValue;
            foreach (BuildSite s in BuildSite.All)
            {
                if (!s || s.Now != BuildSite.State.Building || !s.FreeHands || s.Stone != home) continue;
                float d = (s.At - V.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        /// <summary>Lets go of the pieces they were on. What they carry goes back to a chest when they're next idle (Goods).</summary>
        private bool Quit()
        {
            if (m_load.Count > 0 || m_site != null) { m_load.Clear(); m_need = null; m_site = null; m_from = null; On(); }
            return false;
        }

        public override void Leave() { Quit(); base.Leave(); }

        private void On()
        {
            string text = m_site != null && m_load.Count > 0 ? m_site.Id + ":" + PlanLoads.Write(m_load) : "";
            if (V.IsRunHere && V.Zdo.GetString(K_On, "") != text) { V.Zdo.Set(K_On, text); m_touchAt = 0f; }
            Touch();
        }

        private static long Clock => ZNet.instance != null ? (long)ZNet.instance.GetTimeSeconds() : 0L;

        private void Touch()
        {
            if (Time.time < m_touchAt || m_load.Count == 0) return;
            m_touchAt = Time.time + 20f;
            V.Zdo.Set(K_OnAt, Clock);
        }

        private static HashSet<int> OnOf(Villager v, long site)
        {
            string t = v.Zdo.GetString(K_On, "");
            if (t.Length == 0 || Math.Abs(Clock - v.Zdo.GetLong(K_OnAt, 0L)) > 45L) return null;
            int colon = t.IndexOf(':');
            return colon > 0 && t.Substring(0, colon) == site.ToString() ? PlanLoads.Read(t.Substring(colon + 1)) : null;
        }

        /// <summary>What the others are on.</summary>
        private HashSet<int> Taken(BuildSite s, bool onlyFirst)
        {
            var set = new HashSet<int>();
            foreach (Villager v in Villager.Instances)
            {
                if (!v || v == V || !v.IsValid || v.IsDown) continue;
                if (onlyFirst && !Before(v.Zdo.m_uid, V.Zdo.m_uid)) continue;
                HashSet<int> on = OnOf(v, s.Id);
                if (on != null) set.UnionWith(on);
            }
            return set;
        }

        private static bool Before(ZDOID a, ZDOID b) => a.UserID != b.UserID ? a.UserID < b.UserID : a.ID < b.ID;

        /// <summary>One step at this site. False when there's nothing they can do now (m_wait says why).</summary>
        private bool Work(BuildSite s, float dt)
        {
            if (!V.PackReady) return false;
            if (m_site != s) { m_load.Clear(); m_need = null; m_site = s; m_waitAt = 0f; }
            if (m_load.Count == 0 && !Pick(s)) return false;
            Touch();
            m_load.RemoveAll(i => BuildMarks.Of(s.Id).Stands.ContainsKey(i));
            if (m_load.Count == 0) { m_need = null; On(); GoodsDone(); return Pick(s); }
            if (m_need != null)
            {
                if (Fetch(s, dt)) return true;
                if (m_load.Count == 0) { On(); return false; }
            }
            Build(s, dt);
            return true;
        }

        /// <summary>A coin in their pack may be their own pay; of anything else the pack is the settlement's.</summary>
        private int Carried(string shared) => Mathf.Max(0, V.Pack.CountItems(shared) - (shared == Coins ? m_coins : 0));
        private const string Coins = "$item_coins";

        private bool Pick(BuildSite s)
        {
            if (Time.time < m_waitAt) return false;
            m_wait = "";
            if (!s.Loaded) { m_waitAt = Time.time + 3f; m_wait = "waiting at the building site"; return false; } // what isn't seen may only be late
            HashSet<int> taken = Taken(s, false);
            var stock = new Dictionary<string, int>(s.InChests());
            foreach (ItemDrop.ItemData it in V.Pack.GetAllItems())
                if (!it.m_equipped && it.m_shared.m_name != Coins && !Pickup.Reserved(it)) { stock.TryGetValue(it.m_shared.m_name, out int n); stock[it.m_shared.m_name] = n + it.m_stack; }
            float room = Mathf.Max(20f, GearSlots.CarryLimit(V.Pack) - V.Pack.GetTotalWeight());
            int kinds = Mathf.Max(1, GearSlots.EmptySlots(V.Pack) - 1);
            List<int> load = PlanLoads.Next(s.View(taken.Contains), stock, PlanParts.Weight, room, kinds, MostPieces, out KeyValuePair<string, int>? lacks);
            if (load.Count == 0)
            {
                m_waitAt = Time.time + (lacks.HasValue ? 8f : 3f); // the others may soon be done with what the rest waits for
                m_wait = lacks.HasValue ? $"{s.PlanName} waits for {Loc.Of(lacks.Value.Key)}" : "";
                if (lacks.HasValue) JobReport.Blocked(V, m_wait);
                return false;
            }
            m_load = load;
            m_coins = V.Pack.CountItems(Coins);
            m_need = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in PlanLoads.Bill(load, s.Costs))
            {
                int more = kv.Value - Carried(kv.Key);
                if (more > 0) m_need[kv.Key] = more;
            }
            m_stoodBy = -1;
            On();
            return true;
        }

        /// <summary>To the chests until they have it all, or no chest has more. True while on the way.</summary>
        private bool Fetch(BuildSite s, float dt)
        {
            bool Wanted(ItemDrop.ItemData it) => m_need.TryGetValue(it.m_shared.m_name, out int n) && n > 0;
            if (m_need.Values.Sum() > 0)
            {
                if (m_from == null || !ChestUtil.IsUsableChest(m_from)) m_from = ChestWith(s, Wanted);
                if (m_from != null)
                {
                    V.SetStatus($"fetching material for {s.PlanName}");
                    Go g = GoTo(m_from, m_from.transform.position, 2f, dt);
                    if (g == Go.Moving) return true;
                    if (g == Go.Arrived)
                    {
                        Container c = m_from;
                        int took = 0;
                        foreach (string item in m_need.Keys.ToList())
                        {
                            if (m_need[item] <= 0) continue;
                            int n = TakeGoods(c, it => it.m_shared.m_name == item, m_need[item]);
                            m_need[item] -= n;
                            took += n;
                        }
                        if (took > 0) { Progress(); s.StockChanged(); if (V.HasHome) Here.StockChanged(); }
                        else Ignore(c, 15f); // someone was first, or there's no room in the pack
                    }
                    m_from = null;
                    return true;
                }
            }
            // with what they have; the rest of the load is for another time
            var have = new Dictionary<string, int>();
            var go = new List<int>();
            bool all = m_need.Values.All(n => n <= 0);
            foreach (int i in m_load)
            {
                bool ok = true;
                foreach (KeyValuePair<string, int> n in s.Costs[i]?.Needs ?? s_nothing)
                {
                    if (!have.ContainsKey(n.Key)) have[n.Key] = Carried(n.Key);
                    if (have[n.Key] < n.Value) ok = false;
                }
                if (s.Costs[i] == null || !ok) continue;
                foreach (KeyValuePair<string, int> n in s.Costs[i].Needs) have[n.Key] -= n.Value;
                go.Add(i);
            }
            m_need = null;
            m_load = go;
            if (!all) { s.StockChanged(); if (go.Count == 0) m_waitAt = Time.time + 8f; }
            On();
            return false;
        }

        private static readonly List<KeyValuePair<string, int>> s_nothing = new List<KeyValuePair<string, int>>();

        private Container ChestWith(BuildSite s, Func<ItemDrop.ItemData, bool> wanted)
        {
            Container best = null;
            float bestD = float.MaxValue;
            foreach (Container c in s.Chests())
            {
                if (!ChestUtil.IsUsableChest(c) || IsIgnored(c)) continue;
                float d = (c.transform.position - V.transform.position).sqrMagnitude;
                if (d >= bestD) continue;
                Settlement guard = StockControl.Guarding(c);
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    if (!Pickup.Reserved(it) && wanted(it) && (guard == null || StockControl.MayUse(guard, it))) { best = c; bestD = d; break; }
            }
            return best;
        }

        private void Build(BuildSite s, float dt)
        {
            int i = m_load[0];
            V.SetStatus($"building {s.PlanName}");
            V.HurryUntil = Time.time + 1f;
            Vector3 at = s.PosOf(i);
            if (!Close(at) && Time.time >= m_noWalk)
            {
                if (m_stoodBy != i) { m_stoodBy = i; m_stand = Beside(s, at); }
                // along the ground near enough is enough: a wall or a roof in between doesn't stop them, they'd have no ladder
                Go g = GoTo(null, m_stand, 1.5f, dt);
                if (g == Go.Moving) return;
                // can't get nearer: from here, then, if it isn't across the map. A building never waits for a path
                if (g == Go.GaveUp) m_noWalk = Time.time + 60f;
                Vector3 d = at - V.transform.position; d.y = 0f;
                if (d.magnitude > s.Reach * 2f + 15f) { m_load.Clear(); On(); m_waitAt = Time.time + 20f; JobReport.Problem(V, $"couldn't get to {s.PlanName}", true); return; }
            }
            V.StopMoving();
            V.TurnTo(at);
            if (Time.time < m_nextAt) return;
            float every = PlanLoads.Seconds(VillagerConfig.BuildForMeSeconds.Value, Leveling.Level(V));
            m_nextAt = Mathf.Max(m_nextAt + every, Time.time + every - 0.3f);
            if (Taken(s, true).Contains(i)) { m_load.RemoveAt(0); On(); return; } // on another game someone had picked it too
            PlanCost cost = s.Costs[i];
            if (cost == null || s.Stands(i)) { m_load.RemoveAt(0); return; }
            if (!cost.Needs.All(n => Carried(n.Key) >= n.Value)) { m_load.Clear(); On(); return; } // taken out of their pack
            Hammer();
            if (!s.Put(i))
            {
                m_load.RemoveAt(0); m_load.Add(i); // a player stands there: the others first
                V.SetStatus("waiting for someone to step aside");
                return;
            }
            foreach (KeyValuePair<string, int> n in cost.Needs) V.Pack.RemoveItem(n.Key, n.Value);
            m_load.RemoveAt(0);
            Progress();
            WorkLog.Add(V, "#built", 1);
            Leveling.Work(V, 0.5f);
            if (m_load.Count != 0) return;
            GoodsDone();
            On();
            if (SiteOf(V) != s.Id) m_helpAt = Time.time + 2f; // a free hand looks for work of their own between loads
        }

        private bool Close(Vector3 at)
        {
            Vector3 d = at - V.transform.position;
            return new Vector2(d.x, d.z).sqrMagnitude <= 4.5f * 4.5f;
        }

        /// <summary>Where to stand for a piece: on the ground or a floor under it, or just outside the building.</summary>
        private Vector3 Beside(BuildSite s, Vector3 at)
        {
            Vector3 me = V.transform.position;
            Vector3 to = me - at; to.y = 0f;
            Vector3 near = at + (to.sqrMagnitude > 0.5f ? to.normalized : Vector3.forward) * 1.8f;
            near.y = Mathf.Max(at.y, s.At.y + 0.5f);
            return Floors.Under(near, me.y);
        }

        // ---------- the swing ----------

        private static string s_swing;

        /// <summary>The hammer's own swing, as an animation alone.</summary>
        private void Hammer()
        {
            if (s_swing == null)
            {
                GameObject h = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("Hammer") : null;
                ItemDrop d = h != null ? h.GetComponent<ItemDrop>() : null;
                s_swing = d?.m_itemData.m_shared.m_attack?.m_attackAnimation ?? "";
            }
            if (s_swing.Length > 0 && V.m_humanoid.m_zanim != null && !V.m_humanoid.InAttack()) V.m_humanoid.m_zanim.SetTrigger(s_swing);
        }

        // ---------- leftovers, for a companion away from home ----------

        /// <summary>What a companion still carries of the material goes back into a chest at the site. True while busy.</summary>
        private bool StoreAt(BuildSite s, float dt)
        {
            if (m_load.Count > 0 || !V.PackReady || V.Zdo.GetString(K_Goods, "").Length == 0) return false;
            GoodsDone();
            if (V.HasHome && V.CurrentMode == Villager.Mode.Work) return StoreGoods(dt);
            var mine = new HashSet<string>(V.Zdo.GetString(K_Goods, "").Split(';').Select(x => x.Split('@')[0]).Where(x => x.Length > 0));
            if (mine.Count == 0 || Time.time < m_helpAt) return false;
            bool Loose(ItemDrop.ItemData it) => !it.m_equipped && mine.Contains(it.m_shared.m_name);
            Container to = s.Chests().Where(c => ChestUtil.IsUsableChest(c) && !IsIgnored(c) && V.Pack.GetAllItems().Any(it => Loose(it) && c.GetInventory().CanAddItem(it)))
                .OrderBy(c => (c.transform.position - V.transform.position).sqrMagnitude).FirstOrDefault();
            if (to == null) { m_helpAt = Time.time + 30f; return false; }
            V.SetStatus("putting material back");
            Go g = GoTo(to, to.transform.position, 2f, dt);
            if (g == Go.Moving) return true;
            if (g == Go.Arrived && ChestUtil.Deposit(to, V.Pack, Loose) > 0) { GoodsDone(); s.StockChanged(); }
            else m_helpAt = Time.time + 30f;
            return true;
        }
    }

    public partial class Villager
    {
        private BuildWork m_build;
        /// <summary>Their part in putting up buildings.</summary>
        internal BuildWork Building => m_build ?? (m_build = new BuildWork(this));
    }
}
