using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Mining expeditions. You build a Work camp near ore deposits somewhere you've travelled to. Whenever the camp's area
    /// is loaded, it notes the deposits around it and how much ore each holds. A miner whose owner has an open camp with ore
    /// their pickaxe can break needs a way there: a karve or longship moored at the settlement's Dock (a building sign set
    /// to Dock), or else a cart in the settlement. They walk to it and leave with it: they, their pack and the vehicle move
    /// out to the camp, where nobody's game runs them unless you go there. After ExpeditionMinutes the server brings them
    /// and the vehicle back to where they left, with a load of ore taken from the camp's deposits (a deposit worked out is
    /// removed from the world). The ore stays in the vehicle until the miner has carried it all to the chests.
    /// Work in the Swamp or a later biome takes guards in good armor along, its ore the biome's own item too, and the
    /// Ashlands a drakkar (CampRules): a trip like that is a trek here, named by its biome.
    /// </summary>
    internal static class Expedition
    {
        public const string CampPrefab = "VLG_WorkCamp";
        private const string CampsRpc = "VLG_Camps";
        private const string K_PackLink = "vlg_pack";

        public const int Home = 0, Away = 1, Back = 2;
        internal static readonly int K_State = "vlg_exp".GetStableHashCode();
        internal static readonly int K_Camp = "vlg_exp_camp".GetStableHashCode();
        internal static readonly int K_BackAt = "vlg_exp_back".GetStableHashCode();
        internal static readonly int K_Load = "vlg_exp_load".GetStableHashCode();
        internal static readonly int K_Tier = "vlg_exp_tier".GetStableHashCode();
        internal static readonly int K_DockAt = "vlg_exp_dock".GetStableHashCode(); // where they left from, and come back to
        internal static readonly int K_Haul = "vlg_exp_haul".GetStableHashCode();   // the whole load, for the saga
        private const string K_VehicleLink = "vlg_exp_vehicle";
        internal static readonly int K_VehAway = "vlg_veh_away".GetStableHashCode();  // on the vehicle: out at a camp
        internal static readonly int K_VehHome = "vlg_veh_home".GetStableHashCode();
        internal static readonly int K_VehRot = "vlg_veh_rot".GetStableHashCode();
        // on the vehicle, from 1.1.0: when this trip ends. It comes home then even when nobody is left to bring it.
        internal static readonly int K_VehBack = "vlg_veh_back".GetStableHashCode();
        internal static readonly int K_PackAway = "vlg_away".GetStableHashCode();
        internal static readonly int K_Escort = "vlg_exp_escort".GetStableHashCode(); // a guard along on a crypt run
        internal static readonly int K_CryptTrip = "vlg_exp_crypt".GetStableHashCode();
        // what a trip has guards for (CampRules.Mark). 0 is a trip from before 1.3.4, which brings back anything. On the worker,
        // and on a ship that has sailed for the rest of its crew.
        internal static readonly int K_Trek = "vlg_exp_mark".GetStableHashCode();
        private static readonly int K_WantTrek = "vlg_crew_trek".GetStableHashCode(); // on a worker at home: the biome they mean to go for
        // on a fisher away: the bait they took, each "fish:bait:count" with commas between
        private static readonly int K_Bait = "vlg_exp_bait".GetStableHashCode();
        // on a worker at home: the camp that waits for something, what it is, and when they said so (for the camp's window)
        private static readonly int K_WaitCamp = "vlg_wait_camp".GetStableHashCode(), K_WaitFor = "vlg_wait_for".GetStableHashCode(),
            K_WaitAt = "vlg_wait_at".GetStableHashCode();
        internal static readonly int K_Crypt = "vlg_camp_crypt".GetStableHashCode(); // the camp stands by a sunken crypt
        internal const string EscortRpc = "VLG_Escort";
        internal const string SailsRpc = "VLG_CrewSails"; // to each of a ship's crew, from the captain's game
        // ship crews. On a miner: the ship they're crewing (its id, kept raw: the ship moves, so a ZdoLinks link
        // would go looking for it) and when they got to the Dock (0 while walking there). On the ship, once it sails: the
        // camp and when it comes back, so the rest of the crew go too. On a miner away: whether the trip was by sea.
        private static readonly int K_CrewU = "vlg_crew_u".GetStableHashCode(), K_CrewI = "vlg_crew_i".GetStableHashCode();
        internal static readonly int K_AboardAt = "vlg_crew_at".GetStableHashCode();
        private static readonly int K_CrewFor = "vlg_crew_for".GetStableHashCode(); // the camp they want to go to: a crew shares one
        internal static readonly int K_CrewCamp = "vlg_crew_camp".GetStableHashCode();
        internal static readonly int K_CrewBack = "vlg_crew_back".GetStableHashCode();
        internal static readonly int K_BySea = "vlg_exp_sea".GetStableHashCode();
        internal static readonly int K_NoPick = "vlg_exp_nopick".GetStableHashCode(); // when they last couldn't go (no pickaxe, or none for the camp's ore)

        internal static readonly int K_Veins = "vlg_camp_veins".GetStableHashCode();
        internal static readonly int K_Rocks = "vlg_camp_rocks".GetStableHashCode(); // it has looked since deposits shrink (CampRocks)
        internal static readonly int K_Closed = "vlg_camp_closed".GetStableHashCode();

        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public static bool On => VillagerConfig.Expeditions.Value;

        // ---------- a villager's state ----------

        public static int State(Villager v) => v != null && v.IsValid ? v.Zdo.GetInt(K_State, Home) : Home;
        public static bool IsAway(Villager v) => State(v) == Away;

        /// <summary>Where they belong just now: the camp while they're out at one, else home.</summary>
        internal static Vector3 Base(Villager v) => IsAway(v) ? v.Zdo.GetVec3(K_Camp, v.transform.position) : v.Center;

        /// <summary>Out at a camp, and this spot is further from it than they go in a fight: a little past the sources they work.</summary>
        internal static bool PastCamp(Villager v, Vector3 at)
        {
            if (!IsAway(v)) return false;
            Vector3 d = at - Base(v);
            float reach = Mathf.Max(20f, VillagerConfig.ExpeditionCampRadius.Value) + 10f;
            return d.x * d.x + d.z * d.z > reach * reach;
        }

        /// <summary>Out at a camp, they can't be called along or sent elsewhere: half the trip is on their boat. Says when they're due.</summary>
        internal static bool Refuse(Villager v, Player p)
        {
            if (!IsAway(v)) return false;
            float left = MinutesLeft(v.Zdo);
            p?.Message(MessageHud.MessageType.Center, left > 0f
                ? $"{v.VName}: back in {Mathf.CeilToInt(left)} min"
                : $"{v.VName} is packing up");
            return true;
        }

        private static float MinutesLeft(ZDO z) =>
            Mathf.Max(0f, (z.GetLong(K_BackAt, 0L) - Orders.Now) / (float)TimeSpan.TicksPerMinute);

        // ---------- camps, as the server tells every game ----------

        internal class Camp
        {
            public Vector3 Pos;
            public long Creator;
            public bool Open;
            public int Miners;
            public float NextBack = -1f;
            public bool Crypt;
            public int Kinds; // the kinds it's kept to (bits; 0: all)
            public List<string> NotYet = new List<string>(); // ore here that its builder hasn't picked up yet: not counted below
            public string Waiting = ""; // what a worker of the camp's builder is short of for the trip
            // what's ready now of each kind, by the tool (or ground) tier it needs
            private readonly int[][] m_all = new int[KindCount][];
            // and of that, what lies in a biome that takes guards: by kind, then biome (null: none), then tier
            private readonly int[][][] m_held = new int[KindCount][][];
            public readonly List<FishHere> Fish = new List<FishHere>();
            public readonly List<string>[] Gives = new List<string>[KindCount]; // what a trip of each kind is for (null: not known)

            /// <summary>Every chest at home labelled for what this kind of trip brings is full.</summary>
            public bool HomeIsFull(int kind, Settlement home) =>
                kind >= 0 && kind < KindCount && Gives[kind] != null && GatherRules.LeaveIt(Gives[kind], home.LabelsFull);

            public Camp()
            {
                for (int k = 0; k < KindCount; k++) { m_all[k] = new int[8]; m_held[k] = new int[8][]; }
            }

            public void Add(int kind, int tier, int n)
            {
                if (kind >= 0 && kind < KindCount && tier >= 0 && tier < 8) m_all[kind][tier] += n;
            }

            /// <summary>Part of what Add was told of, in a biome that takes guards.</summary>
            public void AddHeld(int kind, int biome, int tier, int n)
            {
                if (kind < 0 || kind >= KindCount || biome < 1 || biome > 7 || tier < 0 || tier > 7) return;
                (m_held[kind][biome] ?? (m_held[kind][biome] = new int[8]))[tier] += n;
            }

            private static int Sum(int[] by, int tier)
            {
                if (by == null) return 0;
                int n = 0;
                for (int i = 0; i <= Mathf.Clamp(tier, 0, 7); i++) n += by[i];
                return n;
            }

            public bool Allows(int kind) => Kinds == 0 || (Kinds & (1 << kind)) != 0;

            /// <summary>How much of this kind a worker of this tier could bring back now, guards or not.</summary>
            public int Amount(int kind, int tier) => Allows(kind) ? Sum(m_all[kind], tier) : 0;

            /// <summary>Of that, what lies in one guarded biome.</summary>
            public int Held(int kind, int biome, int tier) => Allows(kind) && biome > 0 && biome < 8 ? Sum(m_held[kind][biome], tier) : 0;

            /// <summary>And what takes no guards.</summary>
            public int Free(int kind, int tier)
            {
                int n = Amount(kind, tier);
                for (int b = 1; b < 8; b++) n -= Held(kind, b, tier);
                return n;
            }

            /// <summary>What a trip with this mark (CampRules.Mark) can bring back.</summary>
            public int On(int kind, int tier, int mark)
            {
                int n = Amount(kind, tier);
                for (int b = 1; b < 8; b++) if (!CampRules.Covers(mark, kind == KindOre, b)) n -= Held(kind, b, tier);
                return n;
            }

            /// <summary>The weakest tool that does for what a trip to this biome (0: none that takes guards) is for.</summary>
            public int LeastTier(int kind, int biome)
            {
                for (int i = 0; i < 8; i++) if ((biome > 0 ? Held(kind, biome, i) : Free(kind, i)) > 0) return i;
                return 0;
            }
        }

        /// <summary>Fish ready at a camp: which, how many, and the biome that takes guards they're in (0: none).</summary>
        internal struct FishHere { public string Fish; public int N, Needs; }

        private static List<Camp> s_camps = new List<Camp>();
        internal static List<Camp> Camps => s_camps; // for the camp's window

        /// <summary>A trip there's everything for: the camp, the guarded biome it's for (0: none), and whether it's a crypt run.</summary>
        internal class Trek
        {
            public Camp Camp;
            public int Biome;
            public bool Crypt;
        }

        /// <summary>
        /// The nearest open camp of this worker's owner with something of their kind they can go for now: a crypt or work that
        /// takes guards when the guards, the item and the ship for it are here, else work that needs none. waits: what the
        /// nearest camp that can't be served is short of ("" for nothing), and that camp. more: what else the job needs for a
        /// camp and biome ("" when it's here).
        /// </summary>
        public static Trek PlanTrek(Villager v, int kind, int tier, Func<Camp, int, string> more, out string waits, out Camp waitsAt)
        {
            waits = "";
            waitsAt = null;
            if (!On || v == null || !KindOn(kind)) return null;
            Settlement home = Settlement.For(v.Center, v.Radius);
            foreach (Camp c in s_camps.Where(x => x.Open && x.Creator == v.OwnerId && x.Allows(kind)).OrderBy(x => Vector3.Distance(x.Pos, v.Center)))
            {
                Trek best = null;
                if (kind == KindOre && c.Crypt && !home.LabelsFull("IronScrap") && Can(v, c, 2, kind, true, null, ref waits, ref waitsAt)) best = new Trek { Camp = c, Biome = 2, Crypt = true };
                if (best == null && c.HomeIsFull(kind, home))
                {
                    if (waitsAt == null) { waits = $"every chest at home labelled for {string.Join(" or ", c.Gives[kind].Select(Name))} is full"; waitsAt = c; }
                    continue;
                }
                for (int b = 7; b > 0 && best == null; b--)
                    if (c.Held(kind, b, tier) > 0 && Can(v, c, b, kind, false, more, ref waits, ref waitsAt)) best = new Trek { Camp = c, Biome = b };
                if (best == null && c.Free(kind, tier) > 0 && Can(v, c, 0, kind, false, more, ref waits, ref waitsAt)) best = new Trek { Camp = c };
                if (best != null) return best;
                if (kind == KindOre && waitsAt == null && c.NotYet.Count > 0) { waits = CampRules.WaitsForFind(c.NotYet.Select(Name).ToList()); waitsAt = c; }
            }
            return null;
        }

        /// <summary>Everything a trek takes is at home. When it isn't, the first such camp's list is kept in waits.</summary>
        private static bool Can(Villager v, Camp c, int biome, int kind, bool crypt, Func<Camp, int, string> more, ref string waits, ref Camp waitsAt)
        {
            CampNeed need = CampRules.Of(biome);
            string missing = need == null ? "" : Short(v, c, need, kind, crypt);
            if (missing.Length == 0 && more != null) missing = more(c, biome);
            if (missing.Length == 0) return true;
            if (waitsAt == null) { waits = missing; waitsAt = c; }
            return false;
        }

        private static string Short(Villager v, Camp c, CampNeed need, int kind, bool crypt)
        {
            List<Villager> guards = FreeGuards(v);
            return CampRules.Missing(need, Tiers.Of(v) >= Tiers.Homestead, GuardsNeeded, guards.Count, guards.Count(g => InArmor(g, need.ArmorTier)),
                kind != KindOre || need.Item.Length == 0 || HasItem(v, c, need.Item), !need.Drakkar || FindRide(v, c, crypt, true) != null);
        }

        /// <summary>In their own pack, in a settlement chest they may take from, or with someone crewing a ship to this camp.</summary>
        private static bool HasItem(Villager v, Camp c, string item) =>
            v.HasInPack(item)
            || (VillagerConfig.ToolsFromChests.Value && ChestUtil.FindChestWith(v.Center, v.Radius, it => ItemUtil.PrefabName(it) == item, v.transform.position) != null)
            || Villager.Instances.Any(w => w && w != v && w.IsValid && w.HasHome && Vector3.Distance(w.HomePos, v.HomePos) < 3f && State(w) == Home
                && !CrewShip(w).IsNone() && (w.Zdo.GetVec3(K_CrewFor, Vector3.zero) - c.Pos).sqrMagnitude < 4f && w.HasInPack(item));

        /// <summary>Someone else in this ship's crew for this camp has it along.</summary>
        public static bool CrewHas(Villager v, ZNetView ship, Camp c, string item) =>
            ship != null && ship.IsValid() && Crew(ship.GetZDO().m_uid).Any(w => w != v && WantsCamp(w, c.Pos) && w.HasInPack(item));

        /// <summary>
        /// Just before setting off, and again once out of the dock: what this trip really has guards for, as a mark (the hardest
        /// biome a worker aboard means to go for that they're here for), and those guards (null when it takes none).
        /// </summary>
        public static int TrekNow(Villager captain, Ride ride, Camp camp, out List<Villager> guards)
        {
            guards = null;
            var aboard = new List<Villager> { captain };
            if (ride.Sea) // whichever game runs them
                aboard.AddRange(Crew(ride.Vehicle.GetZDO().m_uid).Where(c => c != captain && c.Zdo.GetLong(K_AboardAt, 0L) > 0L && WantsCamp(c, camp.Pos)));
            foreach (int biome in aboard.Select(w => w.Zdo.GetInt(K_WantTrek, 0)).Where(b => b > 0).Distinct().OrderByDescending(b => b))
            {
                CampNeed need = CampRules.Of(biome);
                if (need == null || Tiers.Of(captain) < Tiers.Homestead || !Fits(ride, biome)) continue;
                bool item = need.Item.Length == 0 || aboard.Any(w => w.HasInPack(need.Item));
                if (!item && aboard.All(w => KindOfJob(w.MainJob) == KindOre || w.Zdo.GetInt(K_WantTrek, 0) != biome)) continue; // only miners meant to
                List<Villager> along = Escorts(captain, need.ArmorTier).Take(GuardsNeeded).ToList();
                if (along.Count < GuardsNeeded) continue;
                guards = along;
                return CampRules.Mark(biome, item);
            }
            return CampRules.Mark(0, true);
        }

        /// <summary>For the worker's job: the biome this trip is for, so the rest of a ship's crew can tell.</summary>
        public static void Means(Villager v, int biome)
        {
            if (v.IsRunHere && v.Zdo.GetInt(K_WantTrek, 0) != biome) v.Zdo.Set(K_WantTrek, biome);
        }

        /// <summary>Notes what a camp waits for on the worker, for the camp's window ("" and null: nothing). Written again now and then, so an old note runs out.</summary>
        public static void NoteWaiting(Villager v, Camp c, string what)
        {
            if (!v.IsRunHere) return;
            ZDO z = v.Zdo;
            if (c == null) what = "";
            if (what.Length == 0) { if (z.GetString(K_WaitFor, "").Length > 0) z.Set(K_WaitFor, ""); return; }
            if (z.GetString(K_WaitFor, "") == what && (z.GetVec3(K_WaitCamp, Vector3.zero) - c.Pos).sqrMagnitude < 1f
                && Orders.Now - z.GetLong(K_WaitAt, 0L) < 4L * TimeSpan.TicksPerMinute) return;
            z.Set(K_WaitCamp, c.Pos);
            z.Set(K_WaitFor, what);
            z.Set(K_WaitAt, Orders.Now);
        }

        public static bool AnyCampFor(Villager v) => On && v != null && s_camps.Any(c => c.Open && c.Creator == v.OwnerId && c.Allows(KindOre) && (c.Crypt || c.NotYet.Count > 0 || c.Amount(KindOre, 7) > 0));

        public static bool AnyCampFor(Villager v, int kind) => On && v != null && KindOn(kind) && s_camps.Any(c => c.Open && c.Creator == v.OwnerId && c.Amount(kind, 7) > 0);

        public static bool KindOn(int kind) =>
            kind == KindOre || (kind == KindWood ? VillagerConfig.CampWood.Value : kind == KindGather ? VillagerConfig.CampGathering.Value
                : kind == KindFish ? VillagerConfig.CampFish.Value : VillagerConfig.CampGame.Value);

        // ---------- the guards who go along ----------

        // each biome's own heavy set, to measure armor from other mods by
        private static readonly string[] s_chests = { "", "ArmorBronzeChest", "ArmorIronChest", "ArmorWolfChest", "ArmorPaddedCuirass", "ArmorCarapaceChest", "ArmorFlametalChest", "ArmorDeepNorthHeavyChest" };
        private static readonly string[] s_legs = { "", "ArmorBronzeLegs", "ArmorIronLegs", "ArmorWolfLegs", "ArmorPaddedGreaves", "ArmorCarapaceLegs", "ArmorFlametalLegs", "ArmorDeepNorthHeavyLegs" };

        private static float ArmorOf(string prefab)
        {
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
            return d != null ? d.m_itemData.m_shared.m_armor : 0f;
        }

        private static bool WillDo(ItemDrop.ItemData it, int tier, string[] heavy)
        {
            if (tier <= 0) return true;
            if (it == null) return false;
            string p = ItemUtil.PrefabName(it);
            int listed = CampRules.ArmorTierOf(p);
            if (listed >= 0) return CampRules.WillDo(tier, listed, -1, false);
            float asGood = ArmorOf(heavy[Mathf.Min(tier, heavy.Length - 1)]);
            return CampRules.WillDo(tier, -1, TraderValues.TierOf(p), asGood > 0f && it.m_shared.m_armor >= asGood);
        }

        /// <summary>A guard wearing (really, not for looks) a chest and legs from this biome or a later one. Light sets count as heavy ones do.</summary>
        public static bool InArmor(Villager g, int tier) =>
            g != null && g.IsValid && WillDo(g.ShownIn(GearSlots.Chest), tier, s_chests) && WillDo(g.ShownIn(GearSlots.Legs), tier, s_legs);

        /// <summary>Guards of this settlement who could go along on a trip: at work, at home, and not promised to another that's setting off.</summary>
        public static List<Villager> FreeGuards(Villager miner) =>
            Villager.Instances.Where(g => g && g != miner && g.IsValid && g.OnDuty(Villager.JobType.Guard) && g.CurrentMode == Villager.Mode.Work
                    && g.HasHome && Vector3.Distance(g.HomePos, miner.Center) < 3f && State(g) == Home && !g.InCombat
                    && !s_launches.Any(l => l.V != miner && l.Guards != null && l.Guards.Contains(g)))
                .OrderBy(g => Vector3.Distance(g.transform.position, miner.transform.position)).ToList();

        /// <summary>Those of them in armor from this biome or a later one.</summary>
        public static List<Villager> Escorts(Villager miner, int armorTier) => FreeGuards(miner).Where(g => InArmor(g, armorTier)).ToList();

        public static int GuardsNeeded => Mathf.Max(0, VillagerConfig.ExpeditionCryptGuards.Value);

        /// <summary>A guard told to go along: moves out to the camp with the miner (on the game that runs the guard).</summary>
        internal static void RPC_Escort(Villager g, Vector3 camp, long backAt, Vector3 board)
        {
            if (!g.IsRunHere || State(g) != Home || !g.PackReady) return; // its pack goes too: not while it's open
            g.Zdo.Set(K_Escort, true);
            g.Zdo.Set(K_DockAt, board);
            Speech.Say(g, "I'll watch your back out there.");
            SendAway(g, camp, backAt);
        }

        /// <summary>What a ship's crew is told as it sails. Their own game may not hear of the ship again once it's far off.</summary>
        private sealed class Sailed { public ZDOID Ship; public int Prefab, Mark; public Vector3 Park, Camp; public long BackAt; public float At; }
        private static readonly Dictionary<ZDOID, Sailed> s_sailed = new Dictionary<ZDOID, Sailed>(); // by crew member

        /// <summary>The ship they crew has sailed: they follow on their job's next run (FollowCrew), which knows what tools they have.</summary>
        internal static void RPC_Sails(Villager v, ZPackage pkg)
        {
            if (!v.IsRunHere || pkg == null || State(v) != Home) return;
            Sailed s;
            try
            {
                s = new Sailed { Ship = new ZDOID(pkg.ReadLong(), (uint)pkg.ReadLong()), Prefab = pkg.ReadInt(), Park = pkg.ReadVector3(),
                    Camp = pkg.ReadVector3(), BackAt = pkg.ReadLong(), Mark = pkg.ReadInt(), At = Time.time };
            }
            catch { return; } // a malformed message
            s_sailed[v.Zdo.m_uid] = s;
        }

        private static Sailed Told(Villager v)
        {
            if (s_sailed.Count == 0 || v == null || !v.IsValid || !s_sailed.TryGetValue(v.Zdo.m_uid, out Sailed s)) return null;
            if (Time.time - s.At < 120f) return s;
            s_sailed.Remove(v.Zdo.m_uid);
            return null;
        }

        /// <summary>In a ship's crew, or just told that it has sailed.</summary>
        public static bool InCrew(Villager v) => !CrewShip(v).IsNone() || Told(v) != null;

        public static Camp CampAt(Vector3 pos) => s_camps.FirstOrDefault(c => (c.Pos - pos).sqrMagnitude < 4f);

        // ---------- registration ----------

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<string>(CampsRpc, RPC_Camps);
            ZRoutedRpc.instance.Register<ZDOID>(CampNoticeRpc, RPC_CampNotice);
            ZRoutedRpc.instance.Register<long, string>(NotYetRpc, RPC_NotYet);
        }

        internal static void ResetWorld()
        {
            s_camps = new List<Camp>();
            s_campScan.Reset();
            s_campList.Clear();
            s_campListed = false;
            s_notYet.Clear();
            s_notYetSent = null;
            s_notYetAt = 0f;
            s_sendAt = 0f;
            s_launches.Clear();
            s_sailed.Clear();
            s_needAt.Clear();
            foreach (ZdoScan s in s_vehScans) s.Reset();
        }

        public static void RegisterPieces()
        {
            // the work camp is a campfire with a sitting log (corewood) beside it and a chopping block (the axe in a
            // stump) nearby, all drawn from the game's own pieces.
            // the piece itself is a copy of the campfire (it was a banner copy, which only went on walls), so it
            // goes on the ground like a campfire, and the fire is the game's own, ring of stones and all. It burns for
            // show: no wood to add, no going out.
            GameObject camp = PrefabManager.Instance.CreateClonedPrefab(CampPrefab, "fire_pit");
            if (camp != null)
            {
                try
                {
                    LightFire(camp);
                    Blueprint.Build(camp, Blueprint.Parse(CampLayout), 0, false);
                }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: the work camp's log and chopping block didn't build: " + e.Message); }
                camp.AddComponent<WorkCamp>();
                GroundSettler.Add(camp, "work camp", true); // the fire, the log and the block each on the ground
                PieceKit.RenderIcon(camp);
                PieceManager.Instance.AddPiece(new CustomPiece(camp, false, new PieceConfig
                {
                    Name = "Work camp",
                    Description = "A far-off camp. Workers bring home what's around it. Visit it once so it can see what's there.",
                    PieceTable = "Hammer",
                    Category = "Misc",
                    Requirements = new[]
                    {
                        new RequirementConfig { Item = "Wood", Amount = 10, Recover = true },
                        new RequirementConfig { Item = "Stone", Amount = 4, Recover = true },
                    }
                }));
            }
        }

        /// <summary>The camp's pieces around the campfire: the log south of it, the block east.</summary>
        private const string CampLayout =
            "fire_pit;Misc;0;0;0;0;0;0;1;null;1;1;1\n" +
            "piece_logbench01;Furniture;0;0;-1.9;0;0;0;1;null;1;1;1\n" +
            "piece_workbench_ext1;Crafting;2.6;0;1.2;0;0.258819;0;0.9659258;null;1;1;1";

        /// <summary>
        /// The copied campfire's flame shown for good, and its fuel workings taken out (the camp's own hover and
        /// interact take their place).
        /// </summary>
        private static void LightFire(GameObject camp)
        {
            Fireplace fp = camp.GetComponent<Fireplace>();
            if (fp == null) return;
            void Set(GameObject o, bool on) { if (o != null) o.SetActive(on); }
            Set(fp.m_enabledObject, true); Set(fp.m_enabledObjectHigh, true); Set(fp.m_enabledObjectLow, false);
            Set(fp.m_fullObject, true); Set(fp.m_halfObject, false); Set(fp.m_emptyObject, false);
            Set(fp.m_playerBaseObject, true); // like any lit campfire: nothing spawns right on top of the camp
            UnityEngine.Object.DestroyImmediate(fp);
        }

        // ---------- the miner's side (whoever runs the villager) ----------

        // ---------- vehicles: a karve or longship at the dock, or a cart ----------

        private static readonly int[] s_ships = { "Karve".GetStableHashCode(), "VikingShip".GetStableHashCode(), "VikingShip_Ashlands".GetStableHashCode() };
        private static readonly int s_cart = "Cart".GetStableHashCode();
        private static System.Reflection.FieldInfo s_carts;

        /// <summary>How a miner gets to the camp: the vehicle, where to board it, and what walking there times out on.</summary>
        internal class Ride
        {
            public ZNetView Vehicle;
            public bool Sea;
            public Vector3 Board;
            public UnityEngine.Object Key;
            public bool Drakkar => Sea && Vehicle.GetZDO().GetPrefab() == s_ships[2];
            public string Name => !Sea ? "cart" : Drakkar ? "drakkar" : Vehicle.GetZDO().GetPrefab() == s_ships[0] ? "karve" : "longship";
        }

        /// <summary>Will this vehicle do for a trip to this biome? Only a drakkar goes to the Ashlands.</summary>
        public static bool Fits(Ride r, int biome) => r != null && (CampRules.Of(biome)?.Drakkar != true || r.Drakkar);

        private static bool Free(ZNetView nv) => nv != null && nv.IsValid() && !nv.GetZDO().GetBool(K_VehAway, false);

        private static IEnumerable<Vagon> Carts()
        {
            if (s_carts == null) s_carts = HarmonyLib.AccessTools.Field(typeof(Vagon), "m_instances");
            return (s_carts?.GetValue(null) as List<Vagon>) ?? Enumerable.Empty<Vagon>();
        }

        /// <summary>
        /// A free karve or longship moored at one of the settlement's Docks, else a free cart in the settlement; or null. Not a
        /// ship whose crew is off to another camp, and for a crypt run (alone) not one with a crew at all. drakkar: nothing else will do.
        /// </summary>
        public static Ride FindRide(Villager v, Camp camp, bool alone, bool drakkar = false)
        {
            bool ships = Tiers.Of(v) >= Tiers.Homestead; // ships from the Dock open at Village; carts at Hamlet
            if (ships)
            foreach (RoleSign sign in DockSigns.In(v.Center, v.Radius).OrderBy(x => Vector3.Distance(x.transform.position, v.transform.position)))
                foreach (IMonoUpdater u in Ship.Instances)
                {
                    if (!(u is Ship ship) || !ship || !ship.CanBeRemoved()) continue; // nobody aboard
                    ZNetView nv = ship.GetComponent<ZNetView>();
                    if (!Free(nv) || Array.IndexOf(s_ships, nv.GetZDO().GetPrefab()) < 0) continue;
                    if (drakkar && nv.GetZDO().GetPrefab() != s_ships[2]) continue;
                    List<Villager> others = Crew(nv.GetZDO().m_uid);
                    others.Remove(v);
                    if (others.Count >= Seats(nv)) continue; // a full crew
                    if (others.Count > 0 && (alone || others.Any(o => !WantsCamp(o, camp.Pos)))) continue;
                    if (Vector3.Distance(ship.transform.position, sign.transform.position) > sign.Reach + 15f) continue;
                    FishSpots.Spot edge = DockSigns.Spots(sign).OrderBy(e => Vector3.Distance(e.Stand, ship.transform.position)).FirstOrDefault();
                    return new Ride
                    {
                        Vehicle = nv, Sea = true,
                        Board = edge != null ? edge.Stand : sign.transform.position,
                        Key = edge != null && edge.Key ? (UnityEngine.Object)edge.Key : sign,
                    };
                }
            if (drakkar) return null;
            foreach (Vagon cart in Carts())
            {
                if (!cart || cart.InUse()) continue;
                ZNetView nv = cart.GetComponent<ZNetView>();
                if (!Free(nv) || nv.GetZDO().GetPrefab() != s_cart || Vector3.Distance(cart.transform.position, v.Center) > v.Radius) continue;
                return new Ride { Vehicle = nv, Sea = false, Board = cart.transform.position, Key = cart };
            }
            return null;
        }

        /// <summary>Still there, free and near where the miner boards it.</summary>
        public static bool StillOk(Ride r) =>
            r != null && Free(r.Vehicle) && Vector3.Distance(r.Vehicle.transform.position, r.Board) < (r.Sea ? 40f : 4f) && !InUse(r);

        /// <summary>A player aboard the ship, or someone pulling the cart: it can't vanish to the camp under them.</summary>
        private static bool InUse(Ride r) =>
            (r.Sea && r.Vehicle.GetComponent<Ship>() is Ship s && !s.CanBeRemoved())
            || (!r.Sea && r.Vehicle.GetComponent<Vagon>() is Vagon c && c.InUse());

        // ---------- setting off ----------
        // Before vanishing to the camp, they're seen to go: a boat sails out about 30 m from the dock with the miner aboard
        // (stopping early before shallows), a cart is pulled about 30 m towards the camp. Runs every frame on the game that
        // runs the miner; the miner's job waits for it to finish, then departs as before.

        internal class Launch
        {
            public Villager V;
            public Ride Ride;
            public Vector3 Dir, Start, WalkTo;
            public Vector3 Deck;   // the boat's deck, in the boat's own space
            public Quaternion StartRot;
            public float Speed, Began;
            public float SeenAt;   // when the captain's job last asked after it
            public bool Done;      // far enough out: the job departs
            public bool Taken;     // the job has seen that, and departs
            public bool Aborted;   // called off: the vehicle is back where it stood
            public readonly List<Villager> Crew = new List<Villager>(); // the rest of a ship's crew, riding on deck
            public List<Villager> Guards;  // promised to this trip, so another doesn't count on them too

            /// <summary>For the captain's job, every run: true while still under way.</summary>
            public bool Watch()
            {
                SeenAt = Time.time;
                if (!Done && !Aborted) return true;
                Taken = true;
                return false;
            }
        }

        /// <summary>On a trip that isn't over: in a ship's crew, riding out, or back with a load to carry in.</summary>
        public static bool MidTrip(Villager v) => State(v) == Back || InCrew(v) || RidingOut(v);

        /// <summary>This miner is riding out on deck in someone else's launch.</summary>
        public static bool RidingOut(Villager v)
        {
            for (int i = 0; i < s_launches.Count; i++) if (!s_launches[i].Taken && s_launches[i].Crew.Contains(v)) return true;
            return false;
        }

        private static readonly List<Launch> s_launches = new List<Launch>();
        private const float LaunchDistance = 30f;

        public static Launch StartLaunch(Villager v, Ride ride, Vector3 campPos)
        {
            ZNetView nv = ride.Vehicle;
            nv.ClaimOwnership();
            Rigidbody rb = nv.GetComponent<Rigidbody>();
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
            Transform t = nv.transform;
            var l = new Launch { V = v, Ride = ride, Start = t.position, StartRot = t.rotation, Began = Time.time, SeenAt = Time.time };
            Vector3 dir;
            if (ride.Sea)
            {
                dir = t.position - ride.Board; // out from the dock
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) { dir = t.forward; dir.y = 0f; }
                // The deck: the highest part of the boat under its middle.
                l.Deck = new Vector3(0f, 1f, 0f);
                float best = float.MinValue;
                foreach (RaycastHit h in Physics.RaycastAll(t.position + Vector3.up * 8f, Vector3.down, 12f))
                    if (h.collider != null && h.collider.GetComponentInParent<ZNetView>() == nv && !h.collider.isTrigger && h.point.y > best)
                    { best = h.point.y; l.Deck = t.InverseTransformPoint(h.point); }
            }
            else
            {
                dir = campPos - t.position;
                dir.y = 0f;
                l.WalkTo = v.transform.position + dir.normalized * LaunchDistance;
            }
            l.Dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            s_launches.Add(l);
            return l;
        }

        private static void LaunchTick()
        {
            for (int i = s_launches.Count - 1; i >= 0; i--)
            {
                Launch l = s_launches[i];
                ZNetView nv = l.Ride != null ? l.Ride.Vehicle : null;
                if (l.Taken || nv == null || !nv.IsValid()) { l.Done = true; s_launches.RemoveAt(i); continue; }
                // only the captain's job sends them off at the end. Called into a party, given another job, down, or run by
                // another game now: nobody would, and the boat lay out there with its crew in the water.
                if (l.V == null || !l.V.IsRunHere || l.V.CurrentMode != Villager.Mode.Work || l.V.IsDown || Time.time - l.SeenAt > 12f)
                {
                    s_launches.RemoveAt(i);
                    try { CallOff(l, nv); }
                    catch (Exception e) { VLog.Once("launch-off", "Villagers: couldn't put a vehicle back where it stood: " + e.Message); }
                    continue;
                }
                if (l.Done) continue; // out there: the job departs on its next run
                try { if (l.Ride.Sea ? Sail(l, nv) : Pull(l, nv)) l.Done = true; }
                catch (Exception e) { VLog.Once("launch", "Villagers: setting off went wrong, they leave at once: " + e.Message); l.Done = true; }
            }
        }

        /// <summary>For the captain's job, when they couldn't go after all (someone has their pack open, say).</summary>
        public static void CallOff(Launch l)
        {
            ZNetView nv = l?.Ride != null ? l.Ride.Vehicle : null;
            if (nv != null && nv.IsValid() && !nv.GetZDO().GetBool(K_VehAway, false)) CallOff(l, nv);
        }

        /// <summary>Setting off is called off: the vehicle back where it stood, and everyone aboard back ashore and off the crew.</summary>
        private static void CallOff(Launch l, ZNetView nv)
        {
            l.Aborted = true;
            nv.ClaimOwnership();
            nv.transform.position = l.Start;
            nv.transform.rotation = l.StartRot;
            nv.GetZDO().SetPosition(l.Start);
            nv.GetZDO().SetRotation(l.StartRot);
            Rigidbody rb = nv.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = false; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            var aboard = new List<Villager>(l.Crew);
            if (l.V != null) aboard.Add(l.V);
            foreach (Villager c in aboard)
            {
                if (c == null || !c.IsRunHere) continue;
                LeaveCrew(c);
                if (l.Ride.Sea) c.TeleportTo(l.Ride.Board + Vector3.up * 0.3f);
            }
        }

        /// <summary>A vehicle that's setting off, on this game: moved by the launch, not by the waves.</summary>
        private static bool Launching(ZNetView nv)
        {
            for (int i = 0; i < s_launches.Count; i++) if (s_launches[i].Ride != null && s_launches[i].Ride.Vehicle == nv) return true;
            return false;
        }

        /// <summary>
        /// Somewhere of its own by the camp for each vehicle. They were all parked on one spot, and after a restart, when
        /// links are found again by what stands where, two ships there were taken for one: the other never came home.
        /// </summary>
        private static Vector3 ParkAt(Vector3 camp, int prefab)
        {
            Vector3 at = camp;
            for (int i = 0; i < 12; i++)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2f, r = UnityEngine.Random.Range(6f, 14f);
                at = camp + new Vector3(Mathf.Cos(a) * r, 0.5f, Mathf.Sin(a) * r);
                if (ZdoLinks.FindAt(prefab, at).IsNone()) break;
            }
            return at;
        }

        /// <summary>True when they're far enough out.</summary>
        private static bool Sail(Launch l, ZNetView nv)
        {
            float dt = Time.deltaTime;
            Transform t = nv.transform;
            l.Speed = Mathf.MoveTowards(l.Speed, 5f, 1.5f * dt);
            Vector3 next = t.position + l.Dir * l.Speed * dt;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : t.position.y;
            bool shallow = ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(next + l.Dir * 6f, out float g) && g > water - 1.2f;
            if (!shallow)
            {
                t.position = next;
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(l.Dir, Vector3.up), 25f * dt);
                nv.GetZDO().SetPosition(next);
                nv.GetZDO().SetRotation(t.rotation);
            }
            // The miner rides on the deck, and the rest of the crew beside them, a step apart along the boat.
            OnDeck(l.V, t.TransformPoint(l.Deck) + Vector3.up * 0.1f);
            for (int i = 0; i < l.Crew.Count; i++)
            {
                Villager c = l.Crew[i];
                if (c == null || !c.IsRunHere) continue;
                float along = (i / 2 + 1) * 1.2f * (i % 2 == 0 ? 1f : -1f);
                OnDeck(c, t.TransformPoint(l.Deck + new Vector3(0f, 0f, along)) + Vector3.up * 0.1f);
            }
            Vector3 moved = t.position - l.Start; moved.y = 0f;
            return shallow || moved.magnitude >= LaunchDistance || Time.time - l.Began > 25f;
        }

        private static void OnDeck(Villager v, Vector3 deck)
        {
            v.StopMoving();
            v.transform.position = deck;
            Rigidbody body = v.GetComponent<Rigidbody>();
            if (body) { body.position = deck; body.linearVelocity = Vector3.zero; }
        }

        /// <summary>The cart follows the miner a couple of metres behind; true when they've walked far enough (or got stuck).</summary>
        private static bool Pull(Launch l, ZNetView nv)
        {
            Transform t = nv.transform;
            Vector3 me = l.V.transform.position;
            Vector3 behind = me - l.Dir * 2.4f;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(behind, out float h, 1000)) behind.y = h + 0.1f;
            t.position = Vector3.Lerp(t.position, behind, 8f * Time.deltaTime);
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(l.Dir, Vector3.up), 90f * Time.deltaTime);
            nv.GetZDO().SetPosition(t.position);
            nv.GetZDO().SetRotation(t.rotation);
            Vector3 moved = me - l.Start; moved.y = 0f;
            return moved.magnitude >= LaunchDistance - 3f || Time.time - l.Began > 30f;
        }

        /// <summary>Sends the villager, their pack and the vehicle to the camp. Runs on the game that runs the villager.</summary>
        /// <summary>A hunter whose armor is under what the camp's hardest ground they'll hunt asks for (8 a biome tier).</summary>
        private static bool Underarmed(Villager v, Camp camp, int tier, int mark)
        {
            int hardest = 0;
            for (int i = 0; i <= Mathf.Clamp(tier, 0, 7); i++)
                if (camp.Amount(KindGame, i) > (i > 0 ? camp.Amount(KindGame, i - 1) : 0) && CampRules.Covers(mark, false, NeedOf(i))) hardest = i;
            return v.m_humanoid.GetBodyArmor() < hardest * 8f;
        }

        /// <param name="mark">What the trip has guards for (TrekNow).</param>
        public static bool Depart(Villager v, Camp camp, int tier, Ride ride, List<Villager> escorts, int mark, bool crypt, bool launched = false)
        {
            if (!v.IsRunHere || !(launched ? ride != null && ride.Vehicle != null && ride.Vehicle.IsValid() && !InUse(ride) : StillOk(ride))) return false;
            // the pack goes along: not while someone has it open, or another game runs it
            if (!v.PackReady) return false;
            ZDO z = v.Zdo;
            int kind = KindOfJob(v.MainJob);
            z.Set(K_Kind, kind);
            z.Set(K_Weak, kind == KindGame && Underarmed(v, camp, tier, mark));
            float minutes = Mathf.Max(1f, VillagerConfig.ExpeditionMinutes.Value);
            if (ride.Sea && !crypt) minutes *= LevelPerks.SeaTrip(v); // a level 10 miner's ship crew is 15 % quicker
            long backAt = Orders.Now + (long)(minutes * TimeSpan.TicksPerMinute);
            z.Set(K_Tier, tier);
            z.Set(K_Load, "");
            z.Set(K_Haul, "");
            z.Set(K_CryptTrip, crypt);
            z.Set(K_Trek, mark);
            z.Set(K_Bait, kind == KindFish ? TakeBait(v, camp, mark) : "");
            z.Set(K_TripNotYet, string.Join(",", camp.NotYet));
            z.Set(K_TripFull, FullAtHome(v));
            NoteWaiting(v, null, "");
            z.Set(K_DockAt, ride.Board);
            z.Set(K_BySea, ride.Sea); // ShipOre or CartOre
            LeaveCrew(v);

            // The vehicle goes too: noted where it stood, then out to the camp.
            ZNetView nv = ride.Vehicle;
            nv.ClaimOwnership();
            ZDO vz = nv.GetZDO();
            List<Villager> crew = ride.Sea && !crypt ? Crew(vz.m_uid).Where(c => c != v && c.Zdo.GetLong(K_AboardAt, 0L) > 0L && WantsCamp(c, camp.Pos)).ToList() : null;
            vz.Set(K_VehHome, nv.transform.position);
            vz.Set(K_VehRot, nv.transform.rotation.eulerAngles);
            vz.Set(K_VehAway, true);
            vz.Set(K_CrewCamp, ride.Sea && !crypt ? camp.Pos : Vector3.zero); // the rest of the crew follow
            vz.Set(K_CrewBack, ride.Sea && !crypt ? backAt : 0L);
            vz.Set(K_Trek, mark);
            vz.Set(K_VehBack, backAt); // every trip, carts and crypt runs too
            Vector3 park = ParkAt(camp.Pos, vz.GetPrefab());
            Rigidbody rb = nv.GetComponent<Rigidbody>();
            if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
            nv.transform.position = park;
            vz.SetPosition(park);
            ZdoLinks.Set(z, K_VehicleLink, vz.m_uid);
            if (crew != null)
                foreach (Villager c in crew)
                {
                    var pkg = new ZPackage();
                    pkg.Write(vz.m_uid.UserID); pkg.Write((long)vz.m_uid.ID); pkg.Write(vz.GetPrefab()); pkg.Write(park);
                    pkg.Write(camp.Pos); pkg.Write(backAt); pkg.Write(mark);
                    c.m_nview.InvokeRPC(SailsRpc, pkg);
                }
            vz.SetOwner(0L);

            Speech.Say(v, crypt ? $"Down into the crypt for iron. Guards, to the {ride.Name}!"
                : (CampRules.BiomeOf(mark) > 0 ? $"Off to the {CampRules.Of(CampRules.BiomeOf(mark))?.Place} camp. Guards, to the {ride.Name}! " : $"Off to the camp by {ride.Name}. ") + $"Back with {(kind == KindOre ? "ore" : kind == KindWood ? "timber" : kind == KindGather ? "a full basket" : kind == KindFish ? "a good catch" : "meat and hides")}!");
            if (escorts != null) foreach (Villager g in escorts) g.m_nview.InvokeRPC(EscortRpc, camp.Pos, backAt, ride.Board); // hunters' guards too
            SendAway(v, camp.Pos, backAt);
            return true;
        }

        // ---------- ship crews ----------
        // A karve takes 2 miners and a longship 4. Miners walking to a ship join its crew; it sails when everyone who can go
        // is at the Dock, up to a full crew. The crew member with the lowest id is the captain: they launch it, and the
        // rest are told that it has left, whichever game runs them. Crypt runs keep to one miner and their guards.

        public static int Seats(ZNetView ship) => ship != null && ship.IsValid() && ship.GetZDO().GetPrefab() == s_ships[0] ? 2 : 4;

        public static ZDOID CrewShip(Villager v)
        {
            if (v == null || !v.IsValid) return ZDOID.None;
            ZDO z = v.Zdo;
            long u = z.GetLong(K_CrewU, 0L), i = z.GetLong(K_CrewI, 0L);
            return u == 0L && i == 0L ? ZDOID.None : new ZDOID(u, (uint)i);
        }

        /// <summary>Goes to this camp, or hasn't said where yet.</summary>
        private static bool WantsCamp(Villager v, Vector3 camp)
        {
            Vector3 want = v.Zdo.GetVec3(K_CrewFor, Vector3.zero);
            return want == Vector3.zero || (want - camp).sqrMagnitude < 4f;
        }

        /// <summary>Joins the ship's crew for this camp (walking to it), or notes they're at the Dock.</summary>
        public static void JoinCrew(Villager v, ZNetView ship, Camp camp, bool atDock)
        {
            if (v == null || !v.IsRunHere || ship == null || !ship.IsValid() || camp == null) return;
            ZDO z = v.Zdo;
            ZDOID id = ship.GetZDO().m_uid;
            if (z.GetVec3(K_CrewFor, Vector3.zero) != camp.Pos) z.Set(K_CrewFor, camp.Pos);
            if (CrewShip(v) != id)
            {
                z.Set(K_CrewU, id.UserID);
                z.Set(K_CrewI, (long)id.ID);
                z.Set(K_AboardAt, 0L);
            }
            if (atDock && z.GetLong(K_AboardAt, 0L) == 0L)
            {
                z.Set(K_AboardAt, Orders.Now);
                z.Set(K_DockAt, v.transform.position); // where they come back to
            }
        }

        public static void LeaveCrew(Villager v)
        {
            if (v == null || !v.IsRunHere || CrewShip(v).IsNone()) return;
            ClearCrew(v.Zdo);
        }

        internal static void ClearCrew(ZDO z)
        {
            z.Set(K_CrewU, 0L);
            z.Set(K_CrewI, 0L);
            z.Set(K_AboardAt, 0L);
            z.Set(K_CrewFor, Vector3.zero);
        }

        /// <summary>
        /// A new job or order: someone else may have their place on the ship, and it doesn't wait for them. Riding out on deck
        /// already, they're put back ashore. (The captain's own launch is called off when their job stops asking after it.)
        /// </summary>
        public static void GiveUpPlace(Villager v)
        {
            if (v == null || !v.IsRunHere) return;
            if (s_sailed.Count > 0) s_sailed.Remove(v.Zdo.m_uid);
            if (CrewShip(v).IsNone()) return;
            foreach (Launch l in s_launches)
                if (l.V != v && l.Crew.Remove(v) && !l.Taken) v.TeleportTo(l.Ride.Board + Vector3.up * 0.3f);
            ClearCrew(v.Zdo);
        }

        /// <summary>Their day job is one that goes on trips: miners, woodcutters, gatherers, hunters and fishers.</summary>
        private static bool GoesOut(Villager v)
        {
            Villager.JobType j = v.MainJob;
            return j == Villager.JobType.Miner || KindOfJob(j) != KindOre;
        }

        /// <summary>Those at home crewing this ship (loaded on this game), captain first.</summary>
        public static List<Villager> Crew(ZDOID ship)
        {
            var list = new List<Villager>();
            if (ship.IsNone()) return list;
            foreach (Villager w in Villager.Instances)
                if (w && w.IsValid && w.CurrentMode == Villager.Mode.Work && State(w) == Home && CrewShip(w) == ship && GoesOut(w)) list.Add(w);
            list.Sort((a, b) => a.Zdo.m_uid.UserID != b.Zdo.m_uid.UserID ? a.Zdo.m_uid.UserID.CompareTo(b.Zdo.m_uid.UserID) : a.Zdo.m_uid.ID.CompareTo(b.Zdo.m_uid.ID));
            return list;
        }

        /// <summary>
        /// How many the ship waits for: a full crew, or every miner of this owner at this settlement who could go to this
        /// camp now if that's fewer (at home, at work as a miner, and not short of a pickaxe lately).
        /// </summary>
        public static int CrewWanted(Villager v, ZNetView ship, Camp camp)
        {
            int could = 0;
            long noPickSince = Orders.Now - 2L * TimeSpan.TicksPerMinute;
            foreach (Villager w in Villager.Instances)
            {
                if (!w || !w.IsValid || w.OwnerId != v.OwnerId || w.CurrentMode != Villager.Mode.Work || State(w) != Home) continue;
                if (!w.HasHome || Vector3.Distance(w.HomePos, v.HomePos) > 3f) continue;
                ZDOID other = CrewShip(w);
                if (other == ship.GetZDO().m_uid) { if (GoesOut(w) && WantsCamp(w, camp.Pos)) could++; continue; } // already crewing it, whichever of the jobs that go out
                if (w.ActiveJob != Villager.JobType.Miner) continue;
                if (w.Zdo.GetLong(K_NoPick, 0L) > noPickSince) continue;
                // the nearest with ore for them: this one, unless one that takes no guards is nearer
                if (s_camps.Any(c => c.Open && c.Creator == w.OwnerId && c.Free(KindOre, 7) > 0
                    && (c.Pos - camp.Pos).sqrMagnitude > 4f && Vector3.Distance(c.Pos, w.Center) < Vector3.Distance(camp.Pos, w.Center))) continue;
                if (camp.Amount(KindOre, 7) <= 0) continue;
                if (!other.IsNone() && other != ship.GetZDO().m_uid) continue; // crewing another ship
                could++;
            }
            return Mathf.Clamp(could, 1, Seats(ship));
        }

        private const float CrewWaitMinutes = 3f;

        /// <summary>
        /// At the Dock: everyone the ship waits for is here, or whoever is has waited long enough. crew: those at the Dock
        /// for this camp, the captain first.
        /// </summary>
        public static bool CrewReady(Villager v, ZNetView ship, Camp camp, out List<Villager> crew, out int wanted)
        {
            crew = Crew(ship.GetZDO().m_uid).Where(c => c.Zdo.GetLong(K_AboardAt, 0L) > 0L && WantsCamp(c, camp.Pos)).ToList();
            wanted = CrewWanted(v, ship, camp);
            if (crew.Count == 0) return false;
            if (crew.Count < wanted)
            {
                long first = crew.Min(c => c.Zdo.GetLong(K_AboardAt, 0L));
                if (Orders.Now - first < (long)(CrewWaitMinutes * TimeSpan.TicksPerMinute)) return false;
                wanted = crew.Count;
            }
            return crew[0] == v;
        }

        /// <summary>The ship this miner crews has sailed: they go to its camp too. On the game that runs the miner.</summary>
        public static bool FollowCrew(Villager v, int tier)
        {
            if (!v.IsRunHere || ZDOMan.instance == null) return false;
            // told by the captain's game, or (run by that game too) seen from the ship
            Sailed told = Told(v);
            if (told != null) s_sailed.Remove(v.Zdo.m_uid);
            ZDOID id = told != null ? told.Ship : CrewShip(v);
            if (id.IsNone()) return false;
            ZDO ship = ZDOMan.instance.GetZDO(id);
            if (told == null && (ship == null || !ship.GetBool(K_VehAway, false))) return false;
            Vector3 camp = told != null ? told.Camp : ship.GetVec3(K_CrewCamp, Vector3.zero);
            long backAt = told != null ? told.BackAt : ship.GetLong(K_CrewBack, 0L);
            Camp c = CampAt(camp);
            int kind = KindOfJob(v.MainJob);
            bool aboard = told != null || v.Zdo.GetLong(K_AboardAt, 0L) > 0L; // else it sailed without them
            int mark = told != null ? told.Mark : ship.GetInt(K_Trek, 0); // what it has guards for
            if (!aboard || camp == Vector3.zero || backAt <= Orders.Now || c == null || !c.Open || c.Creator != v.OwnerId || !KindOn(kind)
                || c.On(kind, tier, mark) <= 0)
            {
                // nothing for them there: they stay home (and off the deck, if they had sailed out on it)
                LeaveCrew(v);
                Vector3 dock = v.Zdo.GetVec3(K_DockAt, Vector3.zero);
                if (aboard && dock != Vector3.zero && Vector3.Distance(dock, v.transform.position) is float d && d > 12f && d < 60f) v.TeleportTo(dock + Vector3.up * 0.3f);
                return false;
            }
            ZDO z = v.Zdo;
            z.Set(K_Tier, tier);
            z.Set(K_Load, "");
            z.Set(K_Haul, "");
            z.Set(K_CryptTrip, false);
            z.Set(K_Trek, mark);
            z.Set(K_Bait, kind == KindFish ? TakeBait(v, c, mark) : "");
            z.Set(K_TripNotYet, string.Join(",", c.NotYet));
            z.Set(K_TripFull, FullAtHome(v));
            NoteWaiting(v, null, "");
            z.Set(K_BySea, true);
            z.Set(K_Kind, kind);
            z.Set(K_Weak, false);
            if (told != null) ZdoLinks.Set(z, K_VehicleLink, id, told.Prefab, told.Park);
            else ZdoLinks.Set(z, K_VehicleLink, id);
            LeaveCrew(v);
            SendAway(v, camp, backAt);
            return true;
        }

        // ---------- fishers' bait ----------

        /// <summary>Bait for one kind of fish at a camp: how much it takes to land all that's there.</summary>
        internal class BaitNeed { public string Fish, Bait, Shared; public int N; }

        /// <summary>The bait for everything a trip to this camp may fish for.</summary>
        internal static List<BaitNeed> BaitPlan(Camp c, int mark)
        {
            var list = new List<BaitNeed>();
            foreach (FishHere f in c.Fish)
            {
                if (f.N <= 0 || !CampRules.Covers(mark, false, f.Needs)) continue;
                FishSpots.Catch k = FishSpots.Table.Values.FirstOrDefault(x => x.Fish == f.Fish && x.BaitShared.Length > 0);
                if (k == null) continue;
                int n = CampRules.BaitFor(f.N, VillagerConfig.FishChance.Value);
                BaitNeed had = list.FirstOrDefault(x => x.Fish == f.Fish);
                if (had != null) had.N += n;
                else list.Add(new BaitNeed { Fish = k.Fish, Bait = k.Bait, Shared = k.BaitShared, N = n });
            }
            return list;
        }

        /// <summary>Out of their pack as they go. The server lands the fish with it at the end, and what's left comes home in the load.</summary>
        private static string TakeBait(Villager v, Camp c, int mark)
        {
            var took = new List<string>();
            if (v.PackReady)
                foreach (BaitNeed b in BaitPlan(c, mark))
                {
                    int n = Mathf.Min(b.N, v.Pack.CountItems(b.Shared));
                    if (n <= 0) continue;
                    v.Pack.RemoveItem(b.Shared, n);
                    took.Add($"{b.Fish}:{b.Bait}:{n}");
                }
            return string.Join(",", took);
        }

        /// <summary>The bait a fisher took, by fish.</summary>
        private static Dictionary<string, BaitNeed> BaitOf(ZDO v)
        {
            var d = new Dictionary<string, BaitNeed>();
            foreach (string part in v.GetString(K_Bait, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = part.Split(':');
                if (f.Length == 3 && int.TryParse(f[2], NumberStyles.Integer, CI, out int n) && n > 0) d[f[0]] = new BaitNeed { Fish = f[0], Bait = f[1], N = n };
            }
            return d;
        }

        /// <summary>Moves a villager and their pack out to the camp, with nobody running them.</summary>
        private static void SendAway(Villager v, Vector3 campPos, long backAt)
        {
            ZDO z = v.Zdo;
            z.Set(K_State, Away);
            z.Set(K_Camp, campPos);
            z.Set(K_BackAt, backAt);
            Vector2 r = UnityEngine.Random.insideUnitCircle * 3f;
            Vector3 at = campPos + new Vector3(r.x, 0.2f, r.y);
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, K_PackLink));
            if (pack != null)
            {
                pack.Set(K_PackAway, true);
                pack.SetPosition(at + Vector3.up);
                GameObject pgo = ZNetScene.instance.FindInstance(pack.m_uid);
                if (pgo) pgo.transform.position = at + Vector3.up;
                pack.SetOwner(0L);
            }
            v.StopMoving();
            z.SetPosition(at);
            v.transform.position = at;
            z.SetOwner(0L); // nobody runs them out there unless a player goes to the camp
        }

        /// <summary>What's still in the vehicle, by item.</summary>
        public static Dictionary<string, int> LoadLeft(Villager v) => ParseLoad(v.Zdo.GetString(K_Load, "")).ToDictionary(kv => kv.Key, kv => kv.Value);

        public static void SetLoadLeft(Villager v, Dictionary<string, int> load) =>
            v.Zdo.Set(K_Load, string.Join(",", load.Where(kv => kv.Value > 0).Select(kv => kv.Key + ":" + kv.Value)));

        /// <summary>The vehicle they came back with, if it's loaded here (for walking to it).</summary>
        public static GameObject VehicleOf(Villager v)
        {
            ZDOID id = ZdoLinks.Get(v.Zdo, K_VehicleLink);
            return Net.Find(id);
        }

        /// <summary>The trip is over: everything carried in. Says so and notes it in the saga.</summary>
        public static void FinishTrip(Villager v)
        {
            if (!v.IsRunHere || State(v) != Back) return;
            string haul = v.Zdo.GetString(K_Haul, "");
            var got = ParseLoad(haul).Select(kv => $"{kv.Value} {UiKit.ItemName(kv.Key)}").ToList();
            v.Zdo.Set(K_State, Home);
            v.Zdo.Set(K_Load, "");
            v.Zdo.Set(K_Haul, "");
            ZdoLinks.Clear(v.Zdo, K_VehicleLink);
            WorkLog.Add(v, "#expedition", 1);
            if (v.Zdo.GetInt(K_Kind, KindOre) == KindOre) foreach (KeyValuePair<string, int> kv in ParseLoad(haul)) WorkLog.Add(v, "#expore", kv.Value);
            Leveling.Work(v, 3f);
            string what = got.Count > 0 ? string.Join(", ", got) : "nothing: the camp had nothing ready";
            Speech.Say(v, got.Count > 0 ? $"That's the last of it: {what}." : "Nothing left out there for now.");
            Saga.Note(v.Center, $"{v.FullName} came back from the work camp with {what}");
            Supplies.Tell(v.Center, $"{v.VName} is back: {what}"); // the Bard brings it to the Tavern
        }

        /// <summary>Back with a different job than miner: the load goes into their pack (what doesn't fit, at their feet).</summary>
        public static void Unload(Villager v)
        {
            if (!v.IsRunHere || State(v) != Back || !v.PackReady) return;
            // miners, woodcutters, gatherers, hunters and fishers carry their load in themselves (CarryIn)
            Villager.JobType j = v.MainJob;
            if (j == Villager.JobType.Miner || ((j == Villager.JobType.Woodcutter || j == Villager.JobType.Gatherer || j == Villager.JobType.Hunter || j == Villager.JobType.Fisher)
                && v.Zdo.GetInt(K_Kind, KindOre) == KindOfJob(j))) return;
            foreach (KeyValuePair<string, int> kv in LoadLeft(v)) ItemUtil.AddOrDrop(v.Pack, kv.Key, kv.Value, v.transform.position);
            FinishTrip(v);
        }

        /// <summary>From the villager's AI while away (only when a player's game has the camp loaded): they work the camp.</summary>
        public static void AwayTick(Villager v, float dt)
        {
            float left = MinutesLeft(v.Zdo);
            if (left <= 0f)
            {
                v.StopMoving();
                v.SetStatus("packing up at the camp; sails home once you leave");
                return;
            }
            if (v.m_campWork == null) v.m_campWork = new CampWork(v);
            v.m_campWork.Tick(dt, $"back in {Mathf.CeilToInt(left)} min");
        }

        // ---------- the server ----------

        // the server lists the camps once when the world starts (for camps from before a restart); after that each
        // camp tells it when it's placed or loaded and after it looks at its deposits (Notice), and camps taken down drop out.
        private static readonly ZdoScan s_campScan = new ZdoScan(CampPrefab, float.PositiveInfinity);
        private static readonly List<ZDO> s_campList = new List<ZDO>();
        private static bool s_campListed;
        private const string CampNoticeRpc = "VLG_CampNotice";

        /// <summary>From a camp's own game: this camp is here (or its deposits changed).</summary>
        internal static void Notice(ZNetView nv)
        {
            if (nv == null || !nv.IsValid() || ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), CampNoticeRpc, nv.GetZDO().m_uid);
        }

        private static void RPC_CampNotice(long sender, ZDOID id)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            AddCamp(ZDOMan.instance.GetZDO(id));
            s_sendAt = Mathf.Min(s_sendAt, Time.time + 1f); // tell everyone soon
        }

        private static void AddCamp(ZDO z)
        {
            if (!IsCamp(z)) return;
            for (int i = 0; i < s_campList.Count; i++) if (s_campList[i] == z) return;
            s_campList.Add(z);
        }

        /// <summary>
        /// Still a camp: the game reuses a destroyed object's record for the next new one, so a camp taken down could come back
        /// as an open, empty one where someone had just put up a wall.
        /// </summary>
        private static bool IsCamp(ZDO z) => z != null && z.IsValid() && z.GetPrefab() == s_campHash;
        private static readonly int s_campHash = CampPrefab.GetStableHashCode();
        private static float s_sendAt, s_returnAt;
        private static readonly HashSet<ZoneSystem.SectorIndex> s_visited = new HashSet<ZoneSystem.SectorIndex>();

        internal static void Tick()
        {
            ClientTick();
            LaunchTick();
            if (!Net.IsServer || ZDOMan.instance == null || ZRoutedRpc.instance == null) return;
            if (!s_campListed)
            {
                s_campScan.Step();
                if (!s_campScan.Ready) return;
                foreach (ZDO z in s_campScan.Last) AddCamp(z);
                s_campListed = true;
            }
            if (Time.time >= s_returnAt)
            {
                s_returnAt = Time.time + 2f;
                ReturnDue();
            }
            VehiclesDue();
            if (Time.time >= s_sendAt)
            {
                s_sendAt = Time.time + 10f;
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, CampsRpc, CampsText());
            }
        }

        // ---------- ore you've found yourself ----------

        // What a player has ever picked up is kept with their character, so only their own game can tell. It sends the server the
        // ores they haven't, and the server writes them on the camps they built, for when they're away. A camp with none
        // written (its builder hasn't played since 1.3.4) sends miners for everything, as before.
        private const string NotYetRpc = "VLG_CampNotYet";
        internal static readonly int K_NotYet = "vlg_camp_notyet".GetStableHashCode(); // on a camp: those ores (a,b,c)
        private static readonly int K_TripNotYet = "vlg_exp_notyet".GetStableHashCode(); // on a miner away: those they were told to leave as they set off
        private static readonly int K_TripFull = "vlg_exp_full".GetStableHashCode(); // on a worker away: what the labelled chests at home had no room for as they set off
        private static string FullAtHome(Villager v) => string.Join(",", Settlement.For(v.Center, v.Radius).FullLabels());
        private static readonly Dictionary<long, string> s_notYet = new Dictionary<long, string>(); // on the server, by player
        private static string s_notYetSent;
        private static float s_notYetAt, s_notYetAgain;

        internal static string Name(string prefab) => UiKit.ItemName(prefab);

        private static HashSet<string> NotYetAt(ZDO z, int key) =>
            new HashSet<string>(z.GetString(key, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>The ores this camp's builder hasn't picked up yet.</summary>
        internal static HashSet<string> NotYet(ZDO camp) => NotYetAt(camp, K_NotYet);

        /// <summary>On your own game: tells the server when you've found something new, and once a minute anyway.</summary>
        private static void SendNotYet()
        {
            Player p = Player.m_localPlayer;
            if (p == null) { s_notYetSent = null; return; }
            if (Time.time < s_notYetAt || ZRoutedRpc.instance == null || ObjectDB.instance == null) return;
            s_notYetAt = Time.time + 5f;
            bool Held(string prefab)
            {
                GameObject go = prefab.Length > 0 ? ObjectDB.instance.GetItemPrefab(prefab) : null;
                ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
                return d != null && p.IsMaterialKnown(d.m_itemData.m_shared.m_name);
            }
            string text = string.Join(",", VillagerConfig.MineSet.Where(IsOre).Union(new[] { "IronScrap" }) // a crypt's iron, whatever miners are set to pick up
                .Where(o => CampRules.FindFirst(o) && ObjectDB.instance.GetItemPrefab(o) && !Held(o) && !Held(CampRules.BarOf(o))).OrderBy(o => o, StringComparer.Ordinal));
            if (text == s_notYetSent && Time.time < s_notYetAgain) return;
            s_notYetSent = text;
            s_notYetAgain = Time.time + 60f;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), NotYetRpc, p.GetPlayerID(), text);
        }

        private static void RPC_NotYet(long sender, long player, string ores)
        {
            if (!Net.IsServer || player == 0L) return;
            ores = ores ?? "";
            if (s_notYet.TryGetValue(player, out string had) && had == ores) return;
            s_notYet[player] = ores;
            s_sendAt = Mathf.Min(s_sendAt, Time.time + 1f);
        }

        /// <summary>On the server: what the builder's game last said, onto the camp.</summary>
        private static void WriteNotYet(ZDO camp)
        {
            if (!s_notYet.TryGetValue(camp.GetLong(ZDOVars.s_creator, 0L), out string ores) || camp.GetString(K_NotYet, "") == ores) return;
            long owner = camp.GetOwner();
            camp.SetOwner(Net.MyUid);
            camp.Set(K_NotYet, ores);
            camp.SetOwner(owner); // back to the game that has it loaded, if one does
        }

        private static string CampsText()
        {
            List<ZDO> villagers = Ownership.AllVillagers ?? new List<ZDO>();
            var sb = new StringBuilder();
            s_campList.RemoveAll(z => !IsCamp(z)); // taken down
            foreach (ZDO c in s_campList)
            {
                if (c == null || !c.IsValid()) continue;
                WriteNotYet(c);
                HashSet<string> notYet = NotYet(c);
                var lacking = new SortedSet<string>(StringComparer.Ordinal); // of those, what's here
                Vector3 p = c.GetPosition();
                var byTier = new int[8];
                var wood = new int[8];
                var game = new int[8];
                int gather = 0;
                var fish = new Dictionary<int, Dictionary<string, int>>(); // by the guarded biome they're in (0: none)
                double now = ZNet.instance.GetTimeSeconds();
                var ores = new Dictionary<string, int>();
                var held = new SortedDictionary<int, int[]>(); // by kind * 8 + the guarded biome
                HashSet<string> skip = Skipped(c);
                var amounts = new SortedDictionary<int, Dictionary<string, float>>(); // of each kind, how much of what
                foreach (Vein vein in ParseVeins(c.GetString(K_Veins, "")))
                {
                    vein.Refill(now); // what has grown back counts
                    if (Gone(vein)) continue;
                    int needs = NeedOf(vein);
                    foreach (KeyValuePair<string, float> kv in vein.Ore)
                    {
                        if (skip.Contains(kv.Key)) continue; // left where it is
                        int n = Mathf.FloorToInt(kv.Value);
                        int t = Mathf.Clamp(vein.Tier, 0, 7);
                        if (vein.Kind == KindOre && notYet.Contains(kv.Key)) { if (n > 0) lacking.Add(kv.Key); continue; }
                        if (!amounts.TryGetValue(vein.Kind, out Dictionary<string, float> of)) amounts[vein.Kind] = of = new Dictionary<string, float>();
                        of.TryGetValue(kv.Key, out float sum);
                        of[kv.Key] = sum + kv.Value;
                        if (vein.Kind == KindFish)
                        {
                            if (!fish.TryGetValue(needs, out Dictionary<string, int> here)) fish[needs] = here = new Dictionary<string, int>();
                            here.TryGetValue(kv.Key, out int hadFish);
                            here[kv.Key] = hadFish + n;
                            continue;
                        }
                        if (needs > 0)
                        {
                            int slot = vein.Kind * 8 + needs;
                            if (!held.TryGetValue(slot, out int[] by)) held[slot] = by = new int[8];
                            by[t] += n;
                        }
                        if (vein.Kind == KindWood) { wood[t] += n; continue; }
                        if (vein.Kind == KindGather) { gather += n; continue; }
                        if (vein.Kind == KindGame) { game[t] += n; continue; }
                        byTier[t] += n;
                        ores.TryGetValue(kv.Key, out int had);
                        ores[kv.Key] = had + n;
                    }
                }
                bool crypt = c.GetBool(K_Crypt, false) && !skip.Contains("IronScrap");
                if (crypt && notYet.Contains("IronScrap")) { crypt = false; lacking.Add("IronScrap"); }
                int miners = 0;
                float next = -1f;
                string waiting = "";
                long recent = Orders.Now - 10L * TimeSpan.TicksPerMinute;
                foreach (ZDO v in villagers)
                {
                    if (v != null && v.IsValid() && v.GetInt(K_State, Home) == Home && v.GetString(K_WaitFor, "").Length > waiting.Length // the longest list says most
                        && v.GetLong(K_WaitAt, 0L) > recent && (v.GetVec3(K_WaitCamp, Vector3.zero) - p).sqrMagnitude < 4f)
                        waiting = v.GetString(K_WaitFor, "").Replace(';', ',').Replace('|', '/');
                    if (v == null || !v.IsValid() || v.GetInt(K_State, Home) != Away || v.GetBool(K_Escort, false)
                        || (v.GetVec3(K_Camp, Vector3.zero) - p).sqrMagnitude > 4f) continue;
                    miners++;
                    float left = MinutesLeft(v);
                    if (next < 0f || left < next) next = left;
                }
                sb.Append(p.x.ToString("0.##", CI)).Append(',').Append(p.y.ToString("0.##", CI)).Append(',').Append(p.z.ToString("0.##", CI)).Append('|')
                  .Append(c.GetLong(ZDOVars.s_creator, 0L)).Append('|').Append(c.GetBool(K_Closed, false) ? 0 : 1).Append('|')
                  .Append(string.Join(",", byTier)).Append('|')
                  .Append(string.Join("+", ores.Where(kv => kv.Value > 0).Select(kv => kv.Key + "=" + kv.Value))).Append('|')
                  .Append(miners).Append('|').Append(next.ToString("0.#", CI)).Append('|').Append(crypt ? 1 : 0)
                  .Append('|').Append(string.Join(",", wood)).Append('|').Append(gather).Append('|').Append(string.Join(",", game))
                  .Append('|').Append(c.GetInt(K_Kinds, 0))
                  .Append('|').Append(string.Join("/", held.Select(kv => kv.Key + ":" + string.Join(",", kv.Value)))) // ore's slots are its biomes
                  .Append('|').Append(waiting)
                  .Append('|').Append(string.Join("/", fish.Select(kv => kv.Key + ":" + string.Join("+", kv.Value.Select(x => x.Key + "=" + x.Value)))))
                  .Append('|').Append(string.Join(",", lacking))
                  .Append('|').Append(string.Join("/", amounts.Select(kv => kv.Key + ":" + string.Join("+", TripIsFor(kv.Key, kv.Value)))))
                  .Append(';');
            }
            return sb.ToString();
        }

        /// <summary>What a trip of this kind goes for: a forest's wood, a deposit's ore, and any plant, game or fish.</summary>
        private static List<string> TripIsFor(int kind, Dictionary<string, float> amounts) =>
            GatherRules.WorkedFor(kind == KindWood ? GatherRules.Plenty(amounts) : amounts.Where(kv => kv.Value >= 1f).Select(kv => kv.Key).ToList(), x => true,
                x => kind == KindOre && GatherRules.Filler(x));

        private static void RPC_Camps(long sender, string text)
        {
            var list = new List<Camp>();
            foreach (string row in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = row.Split('|');
                if (f.Length < 12) continue;
                try
                {
                    string[] p = f[0].Split(',');
                    var c = new Camp
                    {
                        Pos = new Vector3(float.Parse(p[0], CI), float.Parse(p[1], CI), float.Parse(p[2], CI)),
                        Creator = long.Parse(f[1], CI),
                        Open = f[2] == "1",
                        Miners = int.Parse(f[5], CI),
                        NextBack = float.Parse(f[6], CI),
                    };
                    c.Crypt = f[7] == "1";
                    string[] w = f[8].Split(','), g = f[10].Split(',');
                    for (int i = 0; i < w.Length && i < 8; i++) c.Add(KindWood, i, int.Parse(w[i], CI));
                    for (int i = 0; i < g.Length && i < 8; i++) c.Add(KindGame, i, int.Parse(g[i], CI));
                    c.Add(KindGather, 0, int.Parse(f[9], CI));
                    c.Kinds = int.Parse(f[11], CI);
                    string[] t = f[3].Split(',');
                    for (int i = 0; i < t.Length && i < 8; i++) c.Add(KindOre, i, int.Parse(t[i], CI));
                    if (f.Length > 13) // from 1.3.4
                    {
                        foreach (string part in f[12].Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string[] kv = part.Split(':');
                            if (kv.Length != 2) continue;
                            int slot = int.Parse(kv[0], CI);
                            string[] o = kv[1].Split(',');
                            for (int i = 0; i < o.Length && i < 8; i++) c.AddHeld(slot / 8, slot % 8, i, int.Parse(o[i], CI));
                        }
                        c.Waiting = f[13];
                    }
                    if (f.Length > 14)
                        foreach (string part in f[14].Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string[] kv = part.Split(':');
                            if (kv.Length != 2) continue;
                            int needs = int.Parse(kv[0], CI);
                            foreach (string x in kv[1].Split('+'))
                            {
                                string[] fn = x.Split('=');
                                if (fn.Length != 2) continue;
                                int n = int.Parse(fn[1], CI);
                                c.Fish.Add(new FishHere { Fish = fn[0], N = n, Needs = needs });
                                c.Add(KindFish, 0, n);
                                c.AddHeld(KindFish, needs, 0, n);
                            }
                        }
                    if (f.Length > 16)
                        foreach (string part in f[16].Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string[] kv = part.Split(':');
                            if (kv.Length == 2 && int.TryParse(kv[0], out int k) && k >= 0 && k < KindCount)
                                c.Gives[k] = kv[1].Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                        }
                    if (f.Length > 15) c.NotYet.AddRange(f[15].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                    list.Add(c);
                }
                catch (FormatException) { }
            }
            s_camps = list;
        }

        /// <summary>Brings home every miner whose time is up and whom no player's game is running out at the camp.</summary>
        private static void ReturnDue()
        {
            List<ZDO> villagers = Ownership.AllVillagers;
            if (villagers == null) return;
            long now = Orders.Now;
            foreach (ZDO v in villagers)
            {
                if (v == null || !v.IsValid() || v.GetInt(K_State, Home) != Away || v.GetLong(K_BackAt, 0L) > now) continue;
                if (Net.RunsThere(v) || InTrouble(v)) continue; // a player is at the camp with them: once they leave
                try { Return(v); }
                catch (Exception e) { VLog.Once("exp-return", "Villagers: an expedition couldn't come back: " + e.Message); }
            }
        }

        /// <summary>Run by this game (single player, or the host's) and in a fight or knocked out: not in the middle of that.</summary>
        private static bool InTrouble(ZDO z)
        {
            Villager v = Net.Find<Villager>(z.m_uid);
            return v != null && v.IsRunHere && (v.IsDown || (v.m_combat != null && v.m_combat.Engaged));
        }

        // the ships and carts of the world, read one kind after another, a little each frame, once a minute or so
        private static readonly ZdoScan[] s_vehScans =
            { new ZdoScan("Karve", 60f), new ZdoScan("VikingShip", 60f), new ZdoScan("VikingShip_Ashlands", 60f), new ZdoScan("Cart", 60f) };
        private static float s_vehAt;

        /// <summary>
        /// Brings home a vehicle whose trip is over with nobody left to bring it: its worker died out there, or it was taken for
        /// another ship. It used to stay at the camp for good, held still, so you couldn't sail it home either.
        /// </summary>
        private static void VehiclesDue()
        {
            foreach (ZdoScan s in s_vehScans) s.Step();
            if (Time.time < s_vehAt) return;
            s_vehAt = Time.time + 20f;
            List<ZDO> villagers = Ownership.AllVillagers;
            if (villagers == null) return;
            HashSet<ZDOID> theirs = null;
            long now = Orders.Now;
            foreach (ZdoScan s in s_vehScans)
            {
                if (!s.Ready) continue;
                foreach (ZDO veh in s.Last)
                {
                    if (veh == null || !veh.IsValid() || !veh.GetBool(K_VehAway, false)) continue;
                    // one parked before 1.1.0 has no time of its own (0): it's due once no worker away is linked to it
                    long back = Math.Max(veh.GetLong(K_VehBack, 0L), veh.GetLong(K_CrewBack, 0L));
                    if (back + TimeSpan.TicksPerMinute > now) continue; // its workers first
                    if (theirs == null)
                    {
                        theirs = new HashSet<ZDOID>();
                        foreach (ZDO v in villagers)
                            if (v != null && v.IsValid() && v.GetInt(K_State, Home) == Away) theirs.Add(ZdoLinks.Get(v, K_VehicleLink));
                    }
                    if (theirs.Contains(veh.m_uid) || Net.RunsThere(veh) || Aboard(veh)) continue; // comes home with them, or once the player there leaves
                    BringHome(veh, veh.GetPosition());
                    Plugin.Log.LogInfo("Villagers: a vehicle left at a work camp came home without its workers");
                }
            }
        }

        /// <summary>Loaded in this game with a player on it.</summary>
        private static bool Aboard(ZDO veh) => Net.Find<Ship>(veh.m_uid) is Ship s && s && !s.CanBeRemoved();

        /// <summary>A vehicle back where it stood before its trip.</summary>
        private static void BringHome(ZDO veh, Vector3 otherwise)
        {
            veh.SetOwner(Net.MyUid);
            veh.SetPosition(veh.GetVec3(K_VehHome, otherwise));
            veh.SetRotation(Quaternion.Euler(veh.GetVec3(K_VehRot, Vector3.zero)));
            veh.Set(K_VehAway, false);
            veh.Set(K_VehBack, 0L);
            veh.Set(K_CrewCamp, Vector3.zero);
            veh.Set(K_CrewBack, 0L);
            veh.SetOwner(0L);
        }

        private static void Return(ZDO v)
        {
            Vector3 campPos = v.GetVec3(K_Camp, Vector3.zero);
            ZDO camp = s_campList.FirstOrDefault(c => IsCamp(c) && (c.GetPosition() - campPos).sqrMagnitude < 4f);
            var load = new Dictionary<string, int>();
            bool escort = v.GetBool(K_Escort, false), crypt = v.GetBool(K_CryptTrip, false);
            Dictionary<string, BaitNeed> bait = BaitOf(v);
            if (escort) { } // a guard brings nothing back
            else if (crypt && camp != null) // a crypt run: scrap iron, and no deposit is touched
                load["IronScrap"] = Mathf.Max(1, Mathf.RoundToInt(VillagerConfig.ExpeditionCryptIron.Value));
            else if (camp != null)
            {
                int tier = v.GetInt(K_Tier, 0);
                int level = Mathf.Max(1, v.GetInt(Leveling.K_Level, 1));
                int kind = v.GetInt(K_Kind, KindOre);
                // by ship or by cart, each +5% a level above 1 (the old ExpeditionOre was one number for both)
                float baseOre = v.GetBool(K_BySea, false) ? VillagerConfig.ShipOre.Value : VillagerConfig.CartOre.Value;
                float want = Mathf.Max(1f, baseOre) * (1f + 0.05f * (level - 1));
                if (kind == KindWood) want *= 2f; // logs: light and plenty
                bool weak = kind == KindGame && v.GetBool(K_Weak, false);
                if (weak) want *= 0.5f; // hunting ground too hard for their gear: half, and home hurt
                double now = ZNet.instance.GetTimeSeconds();
                List<Vein> veins = ParseVeins(camp.GetString(K_Veins, ""));
                HashSet<string> skip = Skipped(camp);
                if (kind == KindOre) // and what they set off without leave to bring, unless the builder has found it since
                {
                    HashSet<string> told = NotYetAt(v, K_TripNotYet);
                    told.IntersectWith(NotYet(camp));
                    skip.UnionWith(told);
                }
                skip.UnionWith(NotYetAt(v, K_TripFull)); // no room for it at home
                int mark = v.GetInt(K_Trek, 0); // what it had guards for (0: a trip from before 1.3.4, for anything)
                // metal first, whichever deposit it's in, and then the stone that fills up the rest
                var worked = new HashSet<Vein>();
                var took = new Dictionary<Vein, float>(); // ore: how much, for the rock itself (CampRocks)
                for (int pass = 0; pass < 2 && want > 0f; pass++)
                    foreach (Vein vein in veins)
                    {
                        if (want <= 0f) break;
                        if (vein.Kind != kind || vein.Done) continue;
                        vein.Refill(now);
                        if (vein.Tier > tier) continue;
                        if (Gone(vein)) { vein.Done = true; continue; }
                        if (!CampRules.Covers(mark, kind == KindOre, NeedOf(vein))) continue;
                        worked.Add(vein);
                        foreach (string ore in vein.Ore.Keys.ToList())
                        {
                            if (want <= 0f) break;
                            if (CampRules.Filler(ore) != (pass == 1)) continue;
                            if (skip.Contains(ore)) continue; // the builder said not to bring it
                            float take = Mathf.Min(want, vein.Ore[ore]);
                            if (kind == KindFish) // no more than their bait lands
                            {
                                bait.TryGetValue(ore, out BaitNeed b);
                                take = CampRules.Catch(take, b != null ? b.N : 0, VillagerConfig.FishChance.Value, out int used);
                                if (b != null) b.N -= used;
                            }
                            if (take <= 0f) continue;
                            vein.Ore[ore] -= take;
                            if (kind == KindOre) { took.TryGetValue(vein, out float t); took[vein] = t + take; }
                            want -= take;
                            load.TryGetValue(ore, out int had);
                            load[ore] = had + Mathf.RoundToInt(take);
                        }
                    }
                foreach (Vein vein in worked)
                {
                    if (!vein.Ore.Values.All(x => x < 1f))
                    {
                        if (took.TryGetValue(vein, out float t)) CampRocks.Took(FindDeposit(vein), t); // it shrinks by that much
                        continue;
                    }
                    if (vein.Renews) { if (vein.ReadyAt <= 0.0) vein.ReadyAt = now + vein.Renew; } // grows back
                    else { vein.Done = true; RemoveDeposit(vein); } // ore, and trees
                }
                if (weak)
                {
                    float max = v.GetFloat(ZDOVars.s_maxHealth, 0f);
                    if (max > 0f) v.Set(ZDOVars.s_health, max * 0.4f);
                    v.Set(K_Weak, false);
                    Saga.Note(v.GetVec3(Villager.K_Home, v.GetPosition()), $"{v.GetString(Villager.K_Name, "A hunter")} came back from the hunting ground hurt: the game there was too much for their gear");
                }
                if (!camp.IsOwner()) camp.SetOwner(Net.MyUid);
                camp.Set(K_Veins, VeinsText(veins.Where(x => !x.Done)));
                if (camp.GetOwner() == Net.MyUid) camp.SetOwner(0L);
            }

            // Back where they left (the dock's edge, or by the cart), else beside their stone.
            Vector3 dockAt = v.GetVec3(K_DockAt, Vector3.zero);
            Vector3 to = dockAt != Vector3.zero ? dockAt : v.GetVec3(Villager.K_Home, v.GetPosition()) + new Vector3(2.5f, 0f, 2.5f);
            Vector2 r = UnityEngine.Random.insideUnitCircle * 0.5f;
            to += new Vector3(r.x, 0.3f, r.y);

            // The vehicle comes back to where it stood.
            ZDO veh = escort ? null : ZDOMan.instance.GetZDO(ZdoLinks.Get(v, K_VehicleLink));
            if (veh != null)
            {
                bool out_ = veh.GetBool(K_VehAway, false);
                long trip = veh.GetLong(K_VehBack, 0L);
                // the rest of its crew may have brought it home already, and it may be out again: only this trip's vehicle is moved
                bool ours = out_ && (trip == 0L || trip == v.GetLong(K_BackAt, 0L));
                if (ours) BringHome(veh, to);
                if (!v.IsOwner()) v.SetOwner(Net.MyUid);
                if (ours || !out_) ZdoLinks.Set(v, K_VehicleLink, veh.m_uid); // now where it stands at home
                else ZdoLinks.Clear(v, K_VehicleLink); // gone again: the load is waiting at the dock
            }

            v.SetOwner(Net.MyUid);
            if (v.GetLong(KnockOut.K_DownAt, 0L) != 0L) // knocked out there when the player left: the others got them on their feet
            {
                v.Set(KnockOut.K_DownAt, 0L);
                float max = v.GetFloat(ZDOVars.s_maxHealth, 0f);
                if (max > 0f) v.Set(ZDOVars.s_health, Mathf.Max(1f, max * Mathf.Clamp01(VillagerConfig.ReviveHealth.Value)));
            }
            v.Set(K_Escort, false);
            v.Set(K_CryptTrip, false);
            v.Set(K_Trek, 0);
            v.Set(K_BySea, false);
            v.Set(K_State, escort ? Home : Back);
            string haul = string.Join(",", load.Where(kv => kv.Value > 0).Select(kv => kv.Key + ":" + kv.Value));
            foreach (BaitNeed b in bait.Values) // the bait they didn't use, carried in with the rest but nothing to boast of
            {
                load.TryGetValue(b.Bait, out int had);
                load[b.Bait] = had + b.N;
            }
            v.Set(K_Bait, "");
            string loadText = string.Join(",", load.Where(kv => kv.Value > 0).Select(kv => kv.Key + ":" + kv.Value));
            v.Set(K_Load, loadText);
            v.Set(K_Haul, haul);
            v.SetPosition(to);
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(v, K_PackLink));
            if (pack != null)
            {
                pack.SetOwner(Net.MyUid);
                pack.Set(K_PackAway, false);
                pack.SetPosition(to + Vector3.up);
                pack.SetOwner(0L);
            }
            v.SetOwner(0L);
        }

        private static void RemoveDeposit(Vein vein)
        {
            ZDO z = FindDeposit(vein);
            if (z == null) return;
            z.SetOwner(Net.MyUid);
            ZDOMan.instance.DestroyZDO(z);
        }

        /// <summary>
        /// The deposit in the world, also once its first hit has turned it into the rock it breaks into. It may have settled as the
        /// ground under it was dug away, and a spire bobs up and down, so its height hardly counts.
        /// </summary>
        private static ZDO FindDeposit(Vein vein)
        {
            float reach = Sinks(vein.Prefab) ? 4f : 1f, best = float.MaxValue;
            ZDO found = null;
            foreach (ZDO z in AllNear(ZoneSystem.GetZone(vein.Pos)))
            {
                if (z == null || !z.IsValid()) continue;
                int prefab = z.GetPrefab();
                if (prefab != vein.Prefab && !(vein.Kind == KindOre && CampRocks.Same(vein.Prefab, prefab))) continue;
                Vector3 d = z.GetPosition() - vein.Pos;
                if (d.x * d.x + d.z * d.z > reach || Mathf.Abs(d.y) > 25f || d.sqrMagnitude >= best) continue;
                best = d.sqrMagnitude;
                found = z;
            }
            return found;
        }

        // everything in a zone and those around it, read once a frame however many deposits are looked up there
        private static readonly Dictionary<Vector2s, List<ZDO>> s_nearZones = new Dictionary<Vector2s, List<ZDO>>();
        private static int s_nearFrame = -1;

        private static List<ZDO> AllNear(Vector2s zone)
        {
            if (s_nearFrame != Time.frameCount) { s_nearFrame = Time.frameCount; s_nearZones.Clear(); }
            if (s_nearZones.TryGetValue(zone, out List<ZDO> list)) return list;
            list = new List<ZDO>();
            s_visited.Clear();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    ZDOMan.instance.FindObjects(new Vector2s(zone.x + dx, zone.y + dy), list, s_visited);
            return s_nearZones[zone] = list;
        }

        private static readonly Dictionary<int, bool> s_sinks = new Dictionary<int, bool>();

        /// <summary>A flametal spire: it stands on a creature in the lava, which dives for good once it's been hit enough.</summary>
        internal static bool Sinks(int prefab)
        {
            if (s_sinks.TryGetValue(prefab, out bool sinks)) return sinks;
            GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab) : null;
            if (go == null) return false;
            return s_sinks[prefab] = go.GetComponentInChildren<Leviathan>(true) != null;
        }

        /// <summary>On the server: a deposit the camp counted that isn't there any more (players mined it out, or a spire went under).</summary>
        private static bool Gone(Vein vein) => vein.Kind == KindOre && FindDeposit(vein) == null;

        /// <summary>The biome of this spot when work there takes guards (CampRules), else 0. The sea takes none.</summary>
        internal static int NeedAt(Vector3 pos)
        {
            if (WorldGenerator.instance == null) return 0;
            var at = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.z));
            if (s_needAt.TryGetValue(at, out int known)) return known;
            if (s_needAt.Count > 5000) s_needAt.Clear();
            return s_needAt[at] = WorldGenerator.instance.GetBiome(pos) == Heightmap.Biome.Ocean ? 0 : NeedOf(CampSources.BiomeTier(pos));
        }

        private static readonly Dictionary<Vector2, int> s_needAt = new Dictionary<Vector2, int>(); // the land doesn't change

        private static int NeedOf(int biome) => CampRules.Of(biome) != null ? biome : 0;

        /// <summary>The same for any source: game goes by the ground it was seen on, its tier.</summary>
        internal static int NeedOf(Vein vein) => vein.Kind == KindGame ? NeedOf(vein.Tier) : NeedAt(vein.Pos);

        /// <summary>For the camp's window and hover: what trips there take, a line for each biome that asks for something.</summary>
        internal static List<string> NeedsOf(ZDO camp, IEnumerable<Vein> veins)
        {
            HashSet<string> skip = Skipped(camp);
            int kinds = camp.GetInt(K_Kinds, 0);
            bool Serves(int kind) => KindOn(kind) && (kinds == 0 || (kinds & (1 << kind)) != 0);
            var ore = new SortedDictionary<int, bool>(); // by biome: is some of it ore?
            if (camp.GetBool(K_Crypt, false) && !skip.Contains("IronScrap") && Serves(KindOre)) ore[2] = true;
            foreach (Vein v in veins)
            {
                if (!Serves(v.Kind) || v.Ore.Keys.All(skip.Contains)) continue;
                int b = NeedOf(v);
                if (b <= 0) continue;
                ore.TryGetValue(b, out bool had);
                ore[b] = had || v.Kind == KindOre;
            }
            List<string> lines = ore.Select(kv => CampRules.Takes(CampRules.Of(kv.Key), GuardsNeeded, kv.Value)).Where(x => x.Length > 0).ToList();
            HashSet<string> notYet = NotYet(camp);
            if (notYet.Count > 0 && Serves(KindOre))
            {
                IEnumerable<string> here = veins.Where(v => v.Kind == KindOre).SelectMany(v => v.Ore.Where(kv => kv.Value >= 1f).Select(kv => kv.Key));
                if (camp.GetBool(K_Crypt, false)) here = here.Concat(new[] { "IronScrap" });
                List<string> left = here.Where(o => notYet.Contains(o) && !skip.Contains(o)).Distinct().Select(Name).ToList();
                Player me = Player.m_localPlayer;
                if (left.Count > 0) lines.Add(CampRules.LeftForFind(left, me != null && me.GetPlayerID() == camp.GetLong(ZDOVars.s_creator, 0L)));
            }
            return lines;
        }

        // ---------- veins (a camp's deposits) ----------

        internal class Vein
        {
            public int Prefab;
            public Vector3 Pos;
            public int Tier;
            public Dictionary<string, float> Ore = new Dictionary<string, float>();
            public bool Done;
            // what kind of source (Kind*), and for those that grow back: when it's full again, what full is, how
            // long it takes, and (game) the most animals of this kind seen at once
            public int Kind;
            public double ReadyAt;
            public Dictionary<string, float> Full = new Dictionary<string, float>();
            public float Renew;
            public int Count;
            public bool Renews => Renew > 0f;

            /// <summary>Full again once its time has come.</summary>
            public void Refill(double now)
            {
                if (!Renews || ReadyAt <= 0.0 || now < ReadyAt) return;
                Ore = new Dictionary<string, float>(Full);
                ReadyAt = 0.0;
            }
        }

        // the kinds of source a work camp can hold, and who works each
        public const int KindOre = 0, KindWood = 1, KindGather = 2, KindGame = 3, KindFish = 4, KindCount = 5;
        internal static readonly int K_Kind = "vlg_exp_kind".GetStableHashCode();   // on a villager: the kind of this trip
        internal static readonly int K_Weak = "vlg_exp_weak".GetStableHashCode();   // a hunter gone with weaker gear than the ground needs
        internal static readonly int K_Kinds = "vlg_camp_kinds".GetStableHashCode(); // on a camp: the kinds it's kept to (bits; none = all)
        internal static readonly int K_Skip = "vlg_camp_skip".GetStableHashCode();   // on a camp: items not to bring back (a,b,c)

        /// <summary>The items the camp's builder said not to bring back.</summary>
        internal static HashSet<string> Skipped(ZDO camp) =>
            new HashSet<string>((camp?.GetString(K_Skip, "") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        public const int AllKinds = (1 << KindCount) - 1;
        internal static readonly string[] KindNames = { "ore", "wood", "gathering", "game", "fish" };
        internal static readonly string[] KindWorkers = { "Miners", "Woodcutters", "Gatherers", "Hunters", "Fishers" };

        public static int KindOfJob(Villager.JobType j) =>
            j == Villager.JobType.Woodcutter ? KindWood : j == Villager.JobType.Gatherer ? KindGather : j == Villager.JobType.Hunter ? KindGame
            : j == Villager.JobType.Fisher ? KindFish : KindOre;

        private static string Amounts(Dictionary<string, float> d) => string.Join("+", d.Select(kv => kv.Key + "=" + kv.Value.ToString("0.#", CI)));

        private static void ParseAmounts(string text, Dictionary<string, float> into)
        {
            foreach (string o in (text ?? "").Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = o.Split('=');
                if (kv.Length == 2 && float.TryParse(kv[1], NumberStyles.Float, CI, out float x)) into[kv[0]] = x;
            }
        }

        internal static List<Vein> ParseVeins(string s)
        {
            var list = new List<Vein>();
            foreach (string row in (s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = row.Split(',');
                if (f.Length < 6) continue;
                try
                {
                    var v = new Vein
                    {
                        Prefab = int.Parse(f[0], CI),
                        Pos = new Vector3(float.Parse(f[1], CI), float.Parse(f[2], CI), float.Parse(f[3], CI)),
                        Tier = int.Parse(f[4], CI),
                    };
                    foreach (string o in f[5].Split('+'))
                    {
                        string[] kv = o.Split('=');
                        if (kv.Length == 2) v.Ore[kv[0]] = float.Parse(kv[1], CI);
                    }
                    // before 1.1.0 a deposit of ore was saved without these five, and then never read back
                    if (f.Length >= 11)
                    {
                        v.Kind = int.Parse(f[6], CI);
                        v.ReadyAt = double.Parse(f[7], CI);
                        ParseAmounts(f[8], v.Full);
                        v.Renew = float.Parse(f[9], CI);
                        v.Count = int.Parse(f[10], CI);
                    }
                    if (v.Kind == KindGame) // camps counted before 1.3.4 may still have black metal on their list
                    {
                        foreach (string k in v.Ore.Keys.Where(CampRules.NeverHunted).ToList()) v.Ore.Remove(k);
                        foreach (string k in v.Full.Keys.Where(CampRules.NeverHunted).ToList()) v.Full.Remove(k);
                        if (v.Ore.Count == 0 && v.Full.Count == 0) continue;
                    }
                    list.Add(v);
                }
                catch (FormatException) { }
            }
            return list;
        }

        internal static string VeinsText(IEnumerable<Vein> veins)
        {
            var sb = new StringBuilder();
            foreach (Vein v in veins)
            {
                sb.Append(v.Prefab).Append(',').Append(v.Pos.x.ToString("0.##", CI)).Append(',').Append(v.Pos.y.ToString("0.##", CI)).Append(',')
                  .Append(v.Pos.z.ToString("0.##", CI)).Append(',').Append(v.Tier).Append(',')
                  .Append(string.Join("+", v.Ore.Select(kv => kv.Key + "=" + kv.Value.ToString("0.#", CI)))).Append(',')
                  .Append(v.Kind).Append(',').Append(v.ReadyAt.ToString("0", CI)).Append(',').Append(Amounts(v.Full)).Append(',')
                  .Append(v.Renew.ToString("0", CI)).Append(',').Append(v.Count).Append(';');
            }
            return sb.ToString();
        }

        private static IEnumerable<KeyValuePair<string, int>> ParseLoad(string s)
        {
            foreach (string part in (s ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split(':');
                if (kv.Length == 2 && int.TryParse(kv[1], NumberStyles.Integer, CI, out int n) && n > 0) yield return new KeyValuePair<string, int>(kv[0], n);
            }
        }

        /// <summary>The metal a deposit's drops count as (what miners store, less stone and flint).</summary>
        internal static bool IsOre(string prefab) =>
            VillagerConfig.MineSet.Contains(prefab) && prefab != "Stone" && prefab != "Flint";

        /// <summary>Roughly how much of each ore a drop table gives, times as many times as it drops.</summary>
        internal static void AddDrops(DropTable t, float times, Dictionary<string, float> into)
        {
            if (t == null || t.m_drops == null || t.m_drops.Count == 0 || times <= 0f) return;
            float rolls = (t.m_oneOfEach ? 1f : (t.m_dropMin + t.m_dropMax) / 2f) * Mathf.Clamp01(t.m_dropChance);
            float total = t.m_drops.Sum(d => Mathf.Max(0f, d.m_weight));
            foreach (DropTable.DropData d in t.m_drops)
            {
                if (d.m_item == null || !IsOre(d.m_item.name)) continue;
                float share = t.m_oneOfEach ? 1f : total > 0f ? Mathf.Max(0f, d.m_weight) / total : 0f;
                float stack = (Mathf.Max(1, d.m_stackMin) + Mathf.Max(1, d.m_stackMax)) / 2f;
                into.TryGetValue(d.m_item.name, out float had);
                into[d.m_item.name] = had + times * rolls * share * stack;
            }
        }

        // ---------- vehicles out at a camp ----------

        private static float s_clientAt;

        /// <summary>
        /// A vehicle parked out at a camp is held still while its area is loaded (a ship on dry land would otherwise slide
        /// and knock itself about); back home it's let go again.
        /// </summary>
        private static void ClientTick()
        {
            if (Time.time < s_clientAt) return;
            s_clientAt = Time.time + 1f;
            SendNotYet();
            foreach (IMonoUpdater u in Ship.Instances)
                if (u is Ship ship && ship) Hold(ship.GetComponent<ZNetView>());
            foreach (Vagon cart in Carts())
                if (cart) Hold(cart.GetComponent<ZNetView>());
        }

        private static void Hold(ZNetView nv)
        {
            if (nv == null || !nv.IsValid() || Launching(nv)) return;
            Rigidbody rb = nv.GetComponent<Rigidbody>();
            if (rb == null) return;
            bool away = nv.GetZDO().GetBool(K_VehAway, false);
            if (rb.isKinematic != away) rb.isKinematic = away;
        }

    }

    /// <summary>
    /// The work camp: notes the ore deposits around it when its area is loaded: twice (once the nearest have loaded, and
    /// again once the rest of the area has), then not again until the next time the area loads.
    /// </summary>
    public class WorkCamp : MonoBehaviour, Hoverable, Interactable
    {
        private ZNetView m_nview;
        private Piece m_piece;
        private float m_scanAt;
        private int m_scans;
        private float m_rocksAt;      // the next look at the rocks counted, and whether any was mined since
        private string m_rocksFor;    // the list the rocks here were last checked against
        private readonly List<KeyValuePair<Component, int>> m_rocks = new List<KeyValuePair<Component, int>>(); // and their pieces
        private bool m_noticed;

        internal bool IsValid => m_nview != null && m_nview.IsValid();
        internal ZNetView View => m_nview;
        internal Sprite PieceIcon => m_piece != null ? m_piece.m_icon : null;

        /// <summary>Only whoever built the camp may change it (anyone may look).</summary>
        internal bool MayChange(Player p) => p != null && (m_piece == null || m_piece.GetCreator() == 0L || m_piece.GetCreator() == p.GetPlayerID());

        /// <summary>From the camp's window: change it, telling the server so the camps are sent again.</summary>
        internal void Change(System.Action<ZDO> set)
        {
            if (!IsValid) return;
            if (!m_nview.IsOwner()) m_nview.ClaimOwnership();
            set(m_nview.GetZDO());
            Expedition.Notice(m_nview);
        }

        /// <summary>"Look again" in the window: counts what's around the camp now.</summary>
        internal void ScanNow()
        {
            if (!IsValid) return;
            if (!m_nview.IsOwner()) m_nview.ClaimOwnership();
            try { Scan(); Expedition.Notice(m_nview); }
            catch (Exception e) { VLog.Once("camp-scan", "Villagers: the work camp couldn't look at its deposits: " + e.Message); }
        }

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_piece = GetComponent<Piece>();
            m_scanAt = Time.time + 3f;
        }

        private void Update()
        {
            if (!m_noticed && IsValid) { m_noticed = true; Expedition.Notice(m_nview); } // placed or loaded
            if (IsValid && Time.time >= m_rocksAt) RocksTick();
            if (m_scans >= 2 || !IsValid || !m_nview.IsOwner() || Time.time < m_scanAt) return;
            if (!Net.AreaLoaded(transform.position, Mathf.Max(5f, VillagerConfig.ExpeditionCampRadius.Value)))
            {
                m_scanAt = Time.time + 3f; // a tree or deposit not loaded yet was forgotten, and came back full later
                return;
            }
            m_scans++;
            m_scanAt = Time.time + 20f;
            try { Scan(); }
            catch (Exception e) { VLog.Once("camp-scan", "Villagers: the work camp couldn't look at its deposits: " + e.Message); }
        }

        /// <summary>
        /// Every 15 s while it's loaded: a trip that came home may have left something to take off the rocks here, and what
        /// players mine comes off the camp's list.
        /// </summary>
        private void RocksTick()
        {
            m_rocksAt = Time.time + 15f;
            try
            {
                string list = m_nview.GetZDO().GetString(Expedition.K_Veins, "");
                if (list != m_rocksFor)
                {
                    m_rocksFor = list;
                    foreach (Component rock in RocksWithin(Mathf.Max(5f, VillagerConfig.ExpeditionCampRadius.Value))) CampRocks.Watch(rock.GetComponentInParent<ZNetView>());
                }
                if (m_scans < 1 || !m_nview.IsOwner() || !m_rocks.Any(r => !r.Key || CampRocks.Alive(r.Key, out _) != r.Value)) return;
                if (Net.AreaLoaded(transform.position, Mathf.Max(5f, VillagerConfig.ExpeditionCampRadius.Value))) Scan();
            }
            catch (Exception e) { VLog.Once("camp-rocks", "Villagers: the work camp couldn't look at its rocks: " + e.Message); }
        }

        /// <summary>Everything within r that can be mined: rocks in pieces, and whole ones.</summary>
        private List<Component> RocksWithin(float r)
        {
            Vector3 c = transform.position;
            var all = new List<Component>();
            foreach (MineRock5 m in FindObjectsByType<MineRock5>(FindObjectsSortMode.None)) if (m && Vector3.Distance(m.transform.position, c) <= r) all.Add(m);
            foreach (MineRock m in FindObjectsByType<MineRock>(FindObjectsSortMode.None)) if (m && Vector3.Distance(m.transform.position, c) <= r) all.Add(m);
            foreach (Destructible d in FindObjectsByType<Destructible>(FindObjectsSortMode.None))
                if (d && d.m_destructibleType != DestructibleType.Tree && d.GetComponent<Piece>() == null && Vector3.Distance(d.transform.position, c) <= r) all.Add(d);
            return all;
        }

        /// <summary>The deposits within ExpeditionCampRadius, how much ore each holds; a deposit already worked, by miners or players, has what's left.</summary>
        private void Scan()
        {
            float r = Mathf.Max(5f, VillagerConfig.ExpeditionCampRadius.Value);
            Vector3 c = transform.position;
            Dictionary<string, Expedition.Vein> old = Expedition.ParseVeins(m_nview.GetZDO().GetString(Expedition.K_Veins, ""))
                .GroupBy(v => VeinKey(v.Prefab, v.Pos)).ToDictionary(g => g.Key, g => g.First());
            var veins = new List<Expedition.Vein>();

            // the first look since deposits shrink: what miners took before still has to come off the rocks
            bool first = !m_nview.GetZDO().GetBool(Expedition.K_Rocks, false);
            m_rocks.Clear();
            foreach (Component d in RocksWithin(r))
            {
                ZNetView nv = d.GetComponentInParent<ZNetView>(); // a flametal spire's rock may sit under it
                if (nv == null || !nv.IsValid()) continue;
                int prefab = nv.GetZDO().GetPrefab(), tier;
                if (d is MineRock5 m5) tier = m5.m_minToolTier;
                else if (d is MineRock m1) tier = m1.m_minToolTier;
                else
                {
                    // an untouched deposit (copper, tin, silver...) is a whole rock that turns into the minable one on the
                    // first hit and drops no ore itself: Full counts what the rock it turns into holds.
                    var whole = (Destructible)d;
                    GameObject next = whole.m_spawnWhenDestroyed;
                    MineRock5 n5 = next ? next.GetComponent<MineRock5>() : null;
                    MineRock n1 = next && n5 == null ? next.GetComponent<MineRock>() : null;
                    tier = Mathf.Max(whole.m_minToolTier, n5 != null ? n5.m_minToolTier : n1 != null ? n1.m_minToolTier : 0);
                }
                Dictionary<string, float> full = CampRocks.Full(prefab);
                if (full.Count == 0 || full.Values.Sum() < 1f) continue;
                m_rocks.Add(new KeyValuePair<Component, int>(d, CampRocks.Alive(d, out _)));
                Vector3 at = nv.transform.position;
                if (!old.TryGetValue(VeinKey(prefab, at), out Expedition.Vein was)) // or as it was listed before its first hit
                    was = old.Values.FirstOrDefault(v => v.Kind == Expedition.KindOre && CampRocks.Same(v.Prefab, prefab)
                                                         && (v.Pos.x - at.x) * (v.Pos.x - at.x) + (v.Pos.z - at.z) * (v.Pos.z - at.z) <= 1f);
                Dictionary<string, float> ore = CampRules.Left(full, was?.Ore, CampRocks.Share(d, nv), out float unpaid);
                if (first && unpaid > 0f) CampRocks.TookBefore(nv, unpaid);
                if (ore.Values.Sum() < 1f) continue;
                veins.Add(new Expedition.Vein { Prefab = prefab, Pos = at, Tier = tier, Ore = ore });
            }
            if (first) m_nview.GetZDO().Set(Expedition.K_Rocks, true);
            // the nearest 40, those with metal before those with only stone (cliffs of grausten would leave no room for it)
            veins = veins.OrderBy(v => v.Ore.Keys.All(CampRules.Filler)).ThenBy(v => Vector3.Distance(v.Pos, c)).Take(40).ToList();
            // trees, what grows back, and game
            int before = veins.Count;
            try { veins.AddRange(CampSources.Scan(c, r, old)); }
            catch (Exception e) { VLog.Once("camp-sources", "Villagers: the work camp couldn't look at its trees, plants or game: " + e.Message); }
            if (veins.Count > before && Player.m_localPlayer != null && Vector3.Distance(Player.m_localPlayer.transform.position, c) < 40f) Hugin.Tip(Hugin.CampKinds);
            // a sunken crypt's entrance close by (its inside is built far overhead, so its scrap piles aren't counted above).
            bool crypt = false;
            foreach (Location l in FindObjectsByType<Location>(FindObjectsSortMode.None))
            {
                if (!l || !l.name.StartsWith("SunkenCrypt", StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 d = l.transform.position - c;
                d.y = 0f;
                if (d.magnitude <= Mathf.Max(30f, l.m_exteriorRadius + 10f)) { crypt = true; break; }
            }
            if (crypt != m_nview.GetZDO().GetBool(Expedition.K_Crypt, false)) m_nview.GetZDO().Set(Expedition.K_Crypt, crypt);
            string text = Expedition.VeinsText(veins);
            if (text != m_nview.GetZDO().GetString(Expedition.K_Veins, "")) m_nview.GetZDO().Set(Expedition.K_Veins, text);
            Expedition.Notice(m_nview); // what it found reaches the server's list now
        }

        private static string VeinKey(int prefab, Vector3 p) => $"{prefab}:{Mathf.RoundToInt(p.x)}:{Mathf.RoundToInt(p.z)}";

        public string GetHoverName() => "Work camp";
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            if (!IsValid) return "Work camp";
            Hugin.Tip(Hugin.Camp);
            ZDO z = m_nview.GetZDO();
            bool closed = z.GetBool(Expedition.K_Closed, false);
            Expedition.Camp camp = Expedition.CampAt(transform.position);
            int here = camp != null ? camp.Miners : 0;
            var sb = new StringBuilder("Work camp");
            sb.Append($"\n<color={KitLook.HexSoft}>In the {CampSources.BiomeName(transform.position)}, ").Append(here == 0 ? "empty" : $"{here} here, next back in {Mathf.CeilToInt(Mathf.Max(0f, camp.NextBack))} min").Append("</color>");
            string bad = !Expedition.On ? "Trips are off" : closed ? "Closed" : camp != null ? VillagerPanel.Sure(camp.Waiting) : "";
            if (bad.Length > 0) sb.Append($"\n<color={KitLook.HexNeeds}>{bad}</color>");
            sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Open");
            return Localization.instance.Localize(sb.ToString());
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || alt || !IsValid || !(user is Player p) || p != Player.m_localPlayer) return false;
            CampWindow.Open(this); // the camp's own window, as a building sign has
            return true;
        }

        /// <summary>Ore, wood, something gathered or hunted, or a fish keeps the camp to that kind (again: not).</summary>
        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (!IsValid || !(user is Player p) || item == null) return false;
            string prefab = ItemUtil.PrefabName(item);
            int kind = Expedition.IsOre(prefab) || prefab == "IronScrap" ? Expedition.KindOre
                : VillagerConfig.WoodSet.Contains(prefab) ? Expedition.KindWood
                : VillagerConfig.GatherSet.Contains(prefab) ? Expedition.KindGather
                : VillagerConfig.HuntSet.Contains(prefab) ? Expedition.KindGame
                : FisherJob.IsFish(item) ? Expedition.KindFish : -1;
            if (kind < 0) return false;
            if (m_piece != null && m_piece.GetCreator() != 0L && m_piece.GetCreator() != p.GetPlayerID())
            {
                p.Message(MessageHud.MessageType.Center, "Builder only");
                return true;
            }
            if (!m_nview.IsOwner()) m_nview.ClaimOwnership();
            int kinds = m_nview.GetZDO().GetInt(Expedition.K_Kinds, 0) ^ (1 << kind);
            if (kinds == Expedition.AllKinds) kinds = 0;
            m_nview.GetZDO().Set(Expedition.K_Kinds, kinds);
            Expedition.Notice(m_nview);
            p.Message(MessageHud.MessageType.Center, kinds == 0 ? "Open to all work"
                : (kinds & (1 << kind)) != 0 ? $"Now for {Expedition.KindWorkers[kind].ToLowerInvariant()}" : $"No more {Expedition.KindWorkers[kind].ToLowerInvariant()}");
            return true;
        }
    }
}
