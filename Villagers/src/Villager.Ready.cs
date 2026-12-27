using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// "Get ready" (the companion wheel). A follower in a settlement mends its gear at the settlement's
    /// stations, fills its quiver, and packs healing meads, the resistance mead for the biome you named, what's in its
    /// quick slots and food, from the settlement's chests; then comes back to you. Its party card shows "getting ready",
    /// then "ready" or what it couldn't find.
    ///
    /// The result is kept on the villager (vlg_ready: "busy", "ok" or what's short; vlg_ready_at: when, server ticks),
    /// so every game's card shows it.
    /// </summary>
    public partial class Villager
    {
        internal static readonly int K_Ready = "vlg_ready".GetStableHashCode();
        internal static readonly int K_ReadyAt = "vlg_ready_at".GetStableHashCode();

        public enum ReadyFor { Anywhere = 0, Swamp = 1, Mountain = 2, Ashlands = 3 }
        internal static readonly string[] ReadyNames = { "Anywhere", "The Swamp", "The Mountains", "The Ashlands" };
        private static readonly string[] s_resist = { null, "MeadPoisonResist", "MeadFrostResist", "BarleyWine" };

        private class ReadyNeed { public string Label; public System.Func<ItemDrop.ItemData, bool> Is; public int Want; }

        private const float ReadySeconds = 120f;
        private float m_readyUntil;
        private ReadyFor m_readyFor;
        private bool m_readyMended;
        private readonly List<string> m_readyShort = new List<string>();
        private readonly HashSet<string> m_readyTried = new HashSet<string>();
        private Container m_readyChest;
        private CraftingStation m_readyStation;
        private ReadyNeed m_readyNeed;
        private Vector3? m_readySpot;
        private bool m_readyLooked;
        private SettlementBanner m_readyAt;
        private bool m_readyQuiet; // on a town visit: no "is ready" message, only what it couldn't find

        /// <summary>"busy", "ok", or what it's short of ("" when it hasn't been told to get ready lately).</summary>
        internal string ReadyState
        {
            get
            {
                if (!IsValid) return "";
                string s = Zdo.GetString(K_Ready, "");
                if (s.Length == 0) return s;
                // "busy" too: an errand takes ReadySeconds at most, so an older one was cut short by a change of game
                return Orders.SecondsSince(Zdo.GetLong(K_ReadyAt, 0L)) < ReadySeconds + (s == "busy" ? 5f : 0f) ? s : "";
            }
        }

        private void SetReady(string state)
        {
            Zdo.Set(K_Ready, state);
            Zdo.Set(K_ReadyAt, Orders.Now);
        }

        /// <summary>From the wheel's order, on the runner.</summary>
        internal void StartReady(int forBiome)
        {
            if (!IsRunHere || CurrentMode != Mode.Follow) return;
            SettlementBanner at = SettlementBanner.FindCovering(transform.position);
            if (at == null) { SetReady("not in a settlement"); return; }
            BeginReady(at, forBiome, false);
        }

        /// <summary>A town visit's errands (Villager.Town): the same as the wheel's, in that settlement, without the message.</summary>
        internal void StartReadyIn(SettlementBanner at)
        {
            if (!IsRunHere || CurrentMode != Mode.Follow || at == null) return;
            BeginReady(at, (int)m_readyFor, true);
        }

        /// <summary>Stops getting ready (you left town while it was still at it).</summary>
        internal void CancelReady()
        {
            if (m_readyUntil <= 0f) return;
            LoseReady();
            if (IsValid) SetReady("");
        }

        private void BeginReady(SettlementBanner at, int forBiome, bool quiet)
        {
            m_readyAt = at;
            m_readyQuiet = quiet;
            m_readyFor = (ReadyFor)Mathf.Clamp(forBiome, 0, 3);
            m_readyUntil = Time.time + ReadySeconds;
            m_readyMended = false;
            m_readyShort.Clear();
            m_readyTried.Clear();
            m_readyChest = null;
            m_readyStation = null;
            m_readyNeed = null;
            m_stowChest = null;
            m_stowTried = 0;
            SetReady("busy");
        }

        private List<ReadyNeed> ReadyNeeds()
        {
            var l = new List<ReadyNeed>();
            ItemDrop.ItemData bow = AmmoWeapon();
            if (bow != null)
            {
                string type = bow.m_shared.m_ammoType;
                l.Add(new ReadyNeed { Label = AmmoLabel(type), Is = it => IsAmmoFor(it, type), Want = ArrowsWanted });
            }
            l.Add(new ReadyNeed { Label = "healing meads", Is = it => ItemUtil.PrefabName(it).StartsWith("MeadHealth"), Want = 3 });
            string resist = s_resist[(int)m_readyFor];
            if (resist != null) l.Add(new ReadyNeed { Label = UiKit.ItemName(resist), Is = it => ItemUtil.PrefabName(it) == resist, Want = 3 });
            foreach (string q in QuickSlots.Of(this))
                if (q.Length > 0 && q != resist && !q.StartsWith("MeadHealth"))
                {
                    string want = q;
                    l.Add(new ReadyNeed { Label = UiKit.ItemName(want), Is = it => ItemUtil.PrefabName(it) == want, Want = 5 });
                }
            Vector3 at = m_readyAt.transform.position;
            System.Func<ItemDrop.ItemData, bool> menu = TableMeals.MenuIfOn(Settlement.For(at, m_readyAt.Range), at, m_readyAt.Range); // only what's on the menu there
            l.Add(new ReadyNeed { Label = "food", Is = it => ItemUtil.IsFood(it) && !Feasts.IsFeast(it) && (menu == null || menu(it)), Want = 12 });
            return l;
        }

        private int Have(ReadyNeed n) => Pack.GetAllItems().Where(n.Is).Sum(it => it.m_stack);

        /// <summary>From the follow layer. True while busy getting ready.</summary>
        internal bool ReadyTick(float dt)
        {
            if (m_readyUntil <= 0f) return false;
            if (!IsRunHere || CurrentMode != Mode.Follow) { LoseReady(); return false; }
            string stopped = IsDown ? "they were knocked out"
                : m_combat != null && m_combat.Target != null ? "a fight started"
                : !PackReady ? "someone opened their pack"
                : m_readyAt == null ? "the settlement is out of reach"
                : Time.time > m_readyUntil ? "it took too long" : null;
            if (stopped != null) { FinishReady(stopped); return false; }
            Vector3 c = m_readyAt.transform.position;
            float r = m_readyAt.Range;

            if (StowTick(c, r, dt)) return true; // straight from work: ore and the like into the chests first

            // 1. Mend: the nearest station in the settlement that can mend something worn.
            if (!m_readyMended)
            {
                if (m_readyStation == null)
                {
                    List<ItemDrop.ItemData> worn = Pack.GetAllItems().Where(RepairUtil.NeedsRepair).ToList();
                    List<CraftingStation> st = worn.Count == 0 ? new List<CraftingStation>() : RepairUtil.StationsIn(c, r);
                    st.RemoveAll(s => s == null || !s.m_canRepair || !worn.Any(w => RepairUtil.CanRepair(w, new List<CraftingStation> { s })));
                    m_readyStation = st.OrderBy(s => Vector3.Distance(s.transform.position, transform.position)).FirstOrDefault();
                    if (m_readyStation == null) { m_readyMended = true; if (worn.Count > 0) m_readyShort.Add("a station to mend at"); }
                }
                if (m_readyStation != null)
                {
                    SetStatus($"getting ready: mending gear at the {Loc.Of(m_readyStation.m_name)}");
                    if (Vector3.Distance(transform.position, m_readyStation.transform.position) > 2.5f) { MoveTo(m_readyStation.transform.position, 2f, dt); return true; }
                    StopMoving();
                    var one = new List<CraftingStation> { m_readyStation };
                    int n = 0;
                    foreach (ItemDrop.ItemData it in Pack.GetAllItems())
                        if (RepairUtil.CanRepair(it, one)) { it.m_durability = it.GetMaxDurability(); n++; }
                    if (n > 0) { Pack.Changed(); m_readyStation.m_repairItemDoneEffects.Create(m_readyStation.transform.position, Quaternion.identity); }
                    m_readyStation = null; // another station may mend the rest
                    if (n == 0) m_readyMended = true;
                    return true;
                }
            }

            // 2. Pack up: each thing it's short of, from the nearest chest that has it.
            if (m_readyNeed == null)
            {
                foreach (ReadyNeed n in ReadyNeeds())
                {
                    if (m_readyTried.Contains(n.Label) || Have(n) >= n.Want) continue;
                    m_readyTried.Add(n.Label);
                    Container chest = ChestUtil.FindChestWith(c, r, x => n.Is(x), transform.position);
                    if (chest == null) { m_readyShort.Add(n.Label); continue; }
                    m_readyNeed = n;
                    m_readyChest = chest;
                    m_readySpot = null;
                    m_readyLooked = false;
                    break;
                }
                if (m_readyNeed == null) { FinishReady(null); return false; }
            }
            if (!ChestUtil.IsUsableChest(m_readyChest)) { m_readyNeed = null; return true; }
            SetStatus($"getting ready: fetching {m_readyNeed.Label}");
            if (!ChestWalk.Reach(this, m_readyChest, ref m_readySpot, ref m_readyLooked, dt)) return true;
            StopMoving();
            ReadyNeed need = m_readyNeed;
            int took = ChestUtil.Take(m_readyChest, Pack, x => need.Is(x), Mathf.Max(1, need.Want - Have(need)));
            if (Have(need) < need.Want && took <= 0) m_readyShort.Add(need.Label);
            if (took > 0 && need.Label == AmmoLabel(AmmoWeapon()?.m_shared?.m_ammoType)) { NoteHasAmmo(); EquipBest(); }
            m_readyNeed = null;
            m_readyChest = null;
            return true;
        }

        /// <summary>Another game runs it now, and doesn't know of the errand: given up here, without a word.</summary>
        internal void LoseReady()
        {
            m_readyUntil = 0f;
            m_readyNeed = null;
            m_readyChest = null;
            m_readyStation = null;
            m_stowChest = null;
        }

        /// <param name="stopped">Why it stopped before it was through, or null when it has looked for everything.</param>
        private void FinishReady(string stopped)
        {
            LoseReady();
            string lacks = string.Join(", ", m_readyShort.Distinct());
            // the card reads "short of ...": of time too, when it was cut short
            SetReady(stopped != null ? (lacks.Length > 0 ? lacks + ", time" : "time") : lacks.Length > 0 ? lacks : "ok");
            if (stopped != null)
            {
                if (!m_readyQuiet) Net.Tell(OwnerId, $"{VName} didn't finish getting ready: {stopped}" + (lacks.Length > 0 ? $". Short of {lacks} so far" : ""));
            }
            else if (lacks.Length > 0) Net.Tell(OwnerId, $"{VName} is ready, short of {lacks}");
            else if (!m_readyQuiet) Net.Tell(OwnerId, $"{VName} is ready");
        }
    }
}
