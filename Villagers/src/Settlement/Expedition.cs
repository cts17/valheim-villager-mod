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
    /// 0.85.0: mining expeditions. You build a Work camp near ore deposits somewhere you've travelled to. Whenever the camp's
    /// area is loaded, it notes the deposits around it and how much ore each holds. A miner whose owner has an open camp
    /// with ore their pickaxe can break walks to the settlement's Dock post (or the stone), and is away: they and their
    /// pack move to the camp, where nobody's game runs them unless you go there. After ExpeditionMinutes the server brings
    /// them back to the dock with a load of ore taken from the camp's deposits; a deposit worked out is removed from the
    /// world. A boat waits at the dock for a while as they come ashore (if the dock is by water), and they carry the ore
    /// to the chests. Miners without an open camp mine around the settlement as before.
    /// </summary>
    internal static class Expedition
    {
        public const string CampPrefab = "VLG_WorkCamp";
        public const string DockPrefab = "VLG_DockPost";
        public const string PierPrefab = "VLG_Dock"; // 0.87.0: the wooden dock

        /// <summary>0.87.0: the dock: four floors out over the water on posts, with a mooring post at the far end.</summary>
        private const string PierLook =
            "wood_floor;Misc;0;0;0;0;0;0;1;null;1;1;1\n" +
            "wood_floor;Misc;0;0;2;0;0;0;1;null;1;1;1\n" +
            "wood_floor;Misc;0;0;4;0;0;0;1;null;1;1;1\n" +
            "wood_floor;Misc;0;0;6;0;0;0;1;null;1;1;1\n" +
            "wood_pole2;Misc;-0.9;-1.1;1;0;0;0;1;null;1;1;1\n" +
            "wood_pole2;Misc;0.9;-1.1;1;0;0;0;1;null;1;1;1\n" +
            "wood_pole2;Misc;-0.9;-1.1;4;0;0;0;1;null;1;1;1\n" +
            "wood_pole2;Misc;0.9;-1.1;4;0;0;0;1;null;1;1;1\n" +
            "wood_pole2;Misc;-0.9;-1.1;6.9;0;0;0;1;null;1;1;1\n" +
            "wood_pole2;Misc;0.9;-1.1;6.9;0;0;0;1;null;1;1;1\n" +
            "wood_pole2;Misc;0.9;0.9;6.9;0;0;0;1;null;1;1;1";
        private const string CampsRpc = "VLG_Camps";
        private const string BoatRpc = "VLG_Boat";
        private const string K_PackLink = "vlg_pack";

        public const int Home = 0, Away = 1, Back = 2;
        internal static readonly int K_State = "vlg_exp".GetStableHashCode();
        internal static readonly int K_Camp = "vlg_exp_camp".GetStableHashCode();
        internal static readonly int K_BackAt = "vlg_exp_back".GetStableHashCode();
        internal static readonly int K_Load = "vlg_exp_load".GetStableHashCode();
        internal static readonly int K_Tier = "vlg_exp_tier".GetStableHashCode();
        internal static readonly int K_Arrived = "vlg_exp_arrived".GetStableHashCode();
        internal static readonly int K_DockAt = "vlg_exp_dock".GetStableHashCode(); // 0.88.0
        internal static readonly int K_PackAway = "vlg_away".GetStableHashCode();
        internal static readonly int K_Escort = "vlg_exp_escort".GetStableHashCode(); // 0.86.0: a guard along on a crypt run
        internal static readonly int K_CryptTrip = "vlg_exp_crypt".GetStableHashCode();
        internal static readonly int K_Crypt = "vlg_camp_crypt".GetStableHashCode(); // 0.86.0: the camp stands by a sunken crypt
        internal const string EscortRpc = "VLG_Escort";

        internal static readonly int K_Veins = "vlg_camp_veins".GetStableHashCode();
        internal static readonly int K_Closed = "vlg_camp_closed".GetStableHashCode();

        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public static bool On => VillagerConfig.Expeditions.Value;

        // ---------- a villager's state ----------

        public static int State(Villager v) => v != null && v.IsValid ? v.Zdo.GetInt(K_State, Home) : Home;
        public static bool IsAway(Villager v) => State(v) == Away;

        private static float MinutesLeft(ZDO z) =>
            Mathf.Max(0f, (z.GetLong(K_BackAt, 0L) - Orders.Now) / (float)TimeSpan.TicksPerMinute);

        // ---------- camps, as the server tells every game ----------

        internal class Camp
        {
            public Vector3 Pos;
            public long Creator;
            public bool Open;
            public int[] OreByTier = new int[8];
            public string Ores = "";
            public int Miners;
            public float NextBack = -1f;
            public bool Crypt; // 0.86.0

            public int OreFor(int tier)
            {
                int n = 0;
                for (int i = 0; i <= Mathf.Clamp(tier, 0, 7); i++) n += OreByTier[i];
                return n;
            }
        }

        private static List<Camp> s_camps = new List<Camp>();
        public static IReadOnlyList<Camp> Camps => s_camps;

        /// <summary>
        /// The nearest open camp of this villager's owner with ore their pickaxe tier can break, or (0.86.0) by a crypt
        /// when enough guards in bronze or better can go along.
        /// </summary>
        public static Camp CampFor(Villager v, int tier, bool guards)
        {
            if (!On || v == null) return null;
            Camp best = null;
            float bd = float.MaxValue;
            foreach (Camp c in s_camps)
            {
                if (!c.Open || c.Creator != v.OwnerId) continue;
                if (!(c.Crypt && guards) && c.OreFor(tier) <= 0) continue;
                float d = Vector3.Distance(c.Pos, v.Center);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        public static bool AnyCampFor(Villager v) => On && v != null && s_camps.Any(c => c.Open && c.Creator == v.OwnerId && (c.Crypt || c.OreFor(7) > 0));

        // ---------- 0.86.0: crypt runs and their guards ----------

        private static float s_bronzeChest = -1f, s_bronzeLegs = -1f;

        private static float ArmorOf(int hash)
        {
            if (hash == 0 || ObjectDB.instance == null) return 0f;
            GameObject go = ObjectDB.instance.GetItemPrefab(hash);
            ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
            return d != null ? d.m_itemData.m_shared.m_armor : 0f;
        }

        /// <summary>A guard wearing a chest and legs of bronze or better (as much armor as the bronze ones, or more).</summary>
        public static bool InBronze(Villager g)
        {
            if (g == null || !g.IsValid) return false;
            if (s_bronzeChest < 0f) { s_bronzeChest = ArmorOf("ArmorBronzeChest".GetStableHashCode()); s_bronzeLegs = ArmorOf("ArmorBronzeLegs".GetStableHashCode()); }
            if (s_bronzeChest <= 0f) return false;
            return ArmorOf(g.Zdo.GetInt(ZDOVars.s_chestItem, 0)) >= s_bronzeChest && ArmorOf(g.Zdo.GetInt(ZDOVars.s_legItem, 0)) >= s_bronzeLegs;
        }

        /// <summary>Guards of this settlement who can go along on a crypt run: at work, at home, in bronze or better.</summary>
        public static List<Villager> Escorts(Villager miner) =>
            Villager.Instances.Where(g => g && g != miner && g.IsValid && g.Job == Villager.JobType.Guard && g.CurrentMode == Villager.Mode.Work
                    && g.HasHome && Vector3.Distance(g.HomePos, miner.Center) < 3f && State(g) == Home && !g.InCombat && InBronze(g))
                .OrderBy(g => Vector3.Distance(g.transform.position, miner.transform.position)).ToList();

        public static int GuardsNeeded => Mathf.Max(0, VillagerConfig.ExpeditionCryptGuards.Value);

        /// <summary>A guard told to go along: moves out to the camp with the miner (on the game that runs the guard).</summary>
        internal static void RPC_Escort(Villager g, Vector3 camp, long backAt)
        {
            if (!g.IsRunHere || State(g) != Home) return;
            g.Zdo.Set(K_Escort, true);
            Speech.Say(g, "I'll watch your back down there.");
            SendAway(g, camp, backAt);
        }

        public static Camp CampAt(Vector3 pos) => s_camps.FirstOrDefault(c => (c.Pos - pos).sqrMagnitude < 4f);

        // ---------- registration ----------

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<string>(CampsRpc, RPC_Camps);
            ZRoutedRpc.instance.Register<Vector3, float>(BoatRpc, (s, at, secs) => ShowBoat(at, secs));
        }

        internal static void ResetWorld()
        {
            s_camps = new List<Camp>();
            s_campScan.Reset();
            s_dockScan.Reset();
            s_pierScan.Reset();
            s_sendAt = 0f;
            foreach (GameObject b in s_boats.Values) if (b) UnityEngine.Object.Destroy(b);
            s_boats.Clear();
        }

        public static void RegisterPieces()
        {
            // The work camp: a banner by a campfire.
            GameObject camp = PrefabManager.Instance.CreateClonedPrefab(CampPrefab, "piece_banner01");
            if (camp != null)
            {
                try { Blueprint.Build(camp, Blueprint.Parse("piece_banner01;Misc;0;0;0;0;0;0;1;null;1;1;1\nfire_pit;Misc;1.8;0;0.4;0;0;0;1;null;1;1;1"), 0); }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: the work camp's fire didn't build: " + e.Message); }
                camp.AddComponent<WorkCamp>();
                PieceManager.Instance.AddPiece(new CustomPiece(camp, false, new PieceConfig
                {
                    Name = "Work camp",
                    Description = "A camp for your miners, built near ore deposits anywhere in the world. Miners of yours go on expeditions to it " +
                                  "and come back with ore. Visit it once so it can see the deposits around it.",
                    PieceTable = "Hammer",
                    Category = "Misc",
                    Requirements = new[]
                    {
                        new RequirementConfig { Item = "Wood", Amount = 10, Recover = true },
                        new RequirementConfig { Item = "Stone", Amount = 4, Recover = true },
                    }
                }));
            }
            // The dock post (0.85.0): no longer built since the dock (0.87.0); kept so posts already standing still work.
            GameObject dock = PrefabManager.Instance.CreateClonedPrefab(DockPrefab, "wood_pole2");
            if (dock != null)
            {
                dock.AddComponent<DockPost>();
                Piece pc = dock.GetComponent<Piece>();
                if (pc != null) pc.m_name = "Dock post";
                PrefabManager.Instance.AddPrefab(new CustomPrefab(dock, false));
            }
            // 0.87.0: the dock: miners leave from its end and the boat moors beside it; fishers fish off it.
            GameObject pier = PrefabManager.Instance.CreateClonedPrefab(PierPrefab, "wood_floor");
            if (pier != null)
            {
                try { Blueprint.Build(pier, Blueprint.Parse(PierLook), 0, false); }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: the dock didn't build fully: " + e.Message); }
                WearNTear wn = pier.GetComponent<WearNTear>();
                if (wn != null) { wn.m_noSupportWear = false; wn.m_noRoofWear = false; } // it stands in the water on its own posts
                DockPost dp = pier.AddComponent<DockPost>();
                dp.m_pier = true;
                Piece pp = pier.GetComponent<Piece>();
                if (pp != null) pp.m_name = "Dock";
                PrefabManager.Instance.AddPrefab(new CustomPrefab(pier, false)); // 0.88.0: no longer built (a Dock sign instead); standing ones still work
            }
            Plugin.Log.LogInfo("Work camp and dock post registered");
        }

        // ---------- the miner's side (whoever runs the villager) ----------

        /// <summary>
        /// Where miners leave and arrive: the edge of a Dock (0.88.0: a building with a Dock sign), else an old dock piece,
        /// else beside the stone. The key is what walking there times out on; hasDock says whether a boat comes.
        /// </summary>
        public static Vector3 DockPoint(Villager v, out UnityEngine.Object key, out bool hasDock)
        {
            RoleSign sign = DockSigns.In(v.Center, v.Radius).OrderBy(s => Vector3.Distance(s.transform.position, v.Center)).FirstOrDefault();
            if (sign != null)
            {
                List<FishSpots.Spot> spots = DockSigns.Spots(sign);
                key = spots.Count > 0 && spots[0].Key ? (UnityEngine.Object)spots[0].Key : sign;
                hasDock = true;
                return DockSigns.Point(sign);
            }
            DockPost dock = DockPost.All.Where(d => d && Vector3.Distance(d.transform.position, v.Center) <= v.Radius)
                .OrderBy(d => d.m_pier ? 0 : 1).ThenBy(d => Vector3.Distance(d.transform.position, v.Center)).FirstOrDefault();
            key = dock != null ? (UnityEngine.Object)dock : v;
            hasDock = dock != null;
            return dock != null ? dock.Point : v.Center + new Vector3(2.5f, 0f, 2.5f);
        }

        /// <summary>Sends the villager (and their pack) to the camp. Runs on the game that runs them.</summary>
        public static void Depart(Villager v, Camp camp, int tier, Vector3 leaveAt, bool hasDock, List<Villager> escorts)
        {
            if (!v.IsRunHere) return;
            ZDO z = v.Zdo;
            long backAt = Orders.Now + (long)(Mathf.Max(1f, VillagerConfig.ExpeditionMinutes.Value) * TimeSpan.TicksPerMinute);
            bool crypt = escorts != null; // 0.86.0
            z.Set(K_Tier, tier);
            z.Set(K_Load, "");
            z.Set(K_CryptTrip, crypt);
            z.Set(K_DockAt, hasDock ? leaveAt : Vector3.zero); // 0.88.0: they come back where they left
            if (hasDock) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, BoatRpc, leaveAt, 25f);
            Speech.Say(v, crypt ? "Down into the crypt for iron. Guards, with me!" : "Off to the camp. Back with ore!");
            if (VLog.On) VLog.Job(v, "expedition", $"left for the work camp at {camp.Pos:F0}{(crypt ? $" (a crypt run, {escorts.Count} guards along)" : "")}");
            if (crypt) foreach (Villager g in escorts) g.m_nview.InvokeRPC(EscortRpc, camp.Pos, backAt);
            SendAway(v, camp.Pos, backAt);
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

        /// <summary>Back at the dock: puts the load in the pack. True once done (or nothing to do).</summary>
        public static bool Unload(Villager v)
        {
            if (!v.IsRunHere || State(v) != Back) return true;
            if (!v.PackReady) return false;
            string load = v.Zdo.GetString(K_Load, "");
            var got = new List<string>();
            foreach (KeyValuePair<string, int> kv in ParseLoad(load))
            {
                ItemUtil.AddOrDrop(v.Pack, kv.Key, kv.Value, v.transform.position);
                got.Add($"{kv.Value} {UiKit.ItemName(kv.Key)}");
                WorkLog.Add(v, "#expore", kv.Value);
            }
            v.Zdo.Set(K_State, Home);
            v.Zdo.Set(K_Load, "");
            WorkLog.Add(v, "#expedition", 1);
            Leveling.Work(v, 3f);
            string what = got.Count > 0 ? string.Join(", ", got) : "nothing: the camp's deposits were worked out";
            Speech.Say(v, got.Count > 0 ? $"Back from the camp with {string.Join(", ", got)}!" : "The camp's dry. Nothing left out there.");
            Saga.Note(v.Center, $"{v.FullName} came back from the work camp with {what}");
            return true;
        }

        /// <summary>From the villager's AI while away (only when a player's game has the camp loaded): they work the camp.</summary>
        public static void AwayTick(Villager v)
        {
            v.StopMoving();
            float left = MinutesLeft(v.Zdo);
            v.SetStatus(left > 0f ? $"working the camp; back in {Mathf.CeilToInt(left)} min" : "packing up at the camp; sails home once you leave");
        }

        // ---------- the server ----------

        private static readonly ZdoScan s_campScan = new ZdoScan(CampPrefab);
        private static readonly ZdoScan s_dockScan = new ZdoScan(DockPrefab);
        private static readonly ZdoScan s_pierScan = new ZdoScan(PierPrefab); // 0.87.0
        private static float s_sendAt, s_returnAt;
        private static readonly List<ZDO> s_temp = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_visited = new HashSet<ZoneSystem.SectorIndex>();

        internal static void Tick()
        {
            ClientTick();
            if (!Net.IsServer || ZDOMan.instance == null || ZRoutedRpc.instance == null) return;
            s_campScan.Step();
            s_dockScan.Step();
            s_pierScan.Step();
            if (!s_campScan.Ready) return;
            if (Time.time >= s_returnAt)
            {
                s_returnAt = Time.time + 2f;
                ReturnDue();
            }
            if (Time.time >= s_sendAt)
            {
                s_sendAt = Time.time + 10f;
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, CampsRpc, CampsText());
            }
        }

        private static string CampsText()
        {
            List<ZDO> villagers = Ownership.AllVillagers ?? new List<ZDO>();
            var sb = new StringBuilder();
            foreach (ZDO c in s_campScan.Last)
            {
                if (c == null || !c.IsValid()) continue;
                Vector3 p = c.GetPosition();
                var byTier = new int[8];
                var ores = new Dictionary<string, int>();
                foreach (Vein vein in ParseVeins(c.GetString(K_Veins, "")))
                    foreach (KeyValuePair<string, float> kv in vein.Ore)
                    {
                        int n = Mathf.FloorToInt(kv.Value);
                        byTier[Mathf.Clamp(vein.Tier, 0, 7)] += n;
                        ores.TryGetValue(kv.Key, out int had);
                        ores[kv.Key] = had + n;
                    }
                int miners = 0;
                float next = -1f;
                foreach (ZDO v in villagers)
                {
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
                  .Append(miners).Append('|').Append(next.ToString("0.#", CI)).Append('|').Append(c.GetBool(K_Crypt, false) ? 1 : 0).Append(';');
            }
            return sb.ToString();
        }

        private static void RPC_Camps(long sender, string text)
        {
            var list = new List<Camp>();
            foreach (string row in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = row.Split('|');
                if (f.Length < 7) continue;
                try
                {
                    string[] p = f[0].Split(',');
                    var c = new Camp
                    {
                        Pos = new Vector3(float.Parse(p[0], CI), float.Parse(p[1], CI), float.Parse(p[2], CI)),
                        Creator = long.Parse(f[1], CI),
                        Open = f[2] == "1",
                        Ores = f[4],
                        Miners = int.Parse(f[5], CI),
                        NextBack = float.Parse(f[6], CI),
                    };
                    c.Crypt = f.Length > 7 && f[7] == "1";
                    string[] t = f[3].Split(',');
                    for (int i = 0; i < t.Length && i < 8; i++) c.OreByTier[i] = int.Parse(t[i], CI);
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
                long owner = v.GetOwner();
                bool free = owner == 0L || owner == Net.MyUid || ZNet.instance.GetPeer(owner) == null;
                if (!free) continue; // a player is at the camp with them: once they leave
                try { Return(v); }
                catch (Exception e) { VLog.Once("exp-return", "Villagers: an expedition couldn't come back: " + e.Message); }
            }
        }

        private static void Return(ZDO v)
        {
            Vector3 campPos = v.GetVec3(K_Camp, Vector3.zero);
            ZDO camp = s_campScan.Last.FirstOrDefault(c => c != null && c.IsValid() && (c.GetPosition() - campPos).sqrMagnitude < 4f);
            var load = new Dictionary<string, int>();
            bool escort = v.GetBool(K_Escort, false), crypt = v.GetBool(K_CryptTrip, false);
            if (escort) { } // 0.86.0: a guard brings nothing back
            else if (crypt && camp != null) // 0.86.0: a crypt run: scrap iron, and no deposit is touched
                load["IronScrap"] = Mathf.Max(1, Mathf.RoundToInt(VillagerConfig.ExpeditionCryptIron.Value));
            else if (camp != null)
            {
                int tier = v.GetInt(K_Tier, 0);
                int level = Mathf.Max(1, v.GetInt(Leveling.K_Level, 1));
                float want = Mathf.Max(1f, VillagerConfig.ExpeditionOre.Value) * (1f + 0.05f * (level - 1));
                List<Vein> veins = ParseVeins(camp.GetString(K_Veins, ""));
                foreach (Vein vein in veins)
                {
                    if (want <= 0f) break;
                    if (vein.Tier > tier) continue;
                    foreach (string ore in vein.Ore.Keys.ToList())
                    {
                        if (want <= 0f) break;
                        float take = Mathf.Min(want, vein.Ore[ore]);
                        if (take <= 0f) continue;
                        vein.Ore[ore] -= take;
                        want -= take;
                        load.TryGetValue(ore, out int had);
                        load[ore] = had + Mathf.RoundToInt(take);
                    }
                    if (vein.Ore.Values.All(x => x < 1f)) { vein.Done = true; RemoveDeposit(vein); }
                }
                if (!camp.IsOwner()) camp.SetOwner(Net.MyUid);
                camp.Set(K_Veins, VeinsText(veins.Where(x => !x.Done)));
                if (camp.GetOwner() == Net.MyUid) camp.SetOwner(0L);
            }

            // Home: the dock post nearest their stone, else beside the stone.
            Vector3 home = v.GetVec3(Villager.K_Home, v.GetPosition());
            Vector3 to = home + new Vector3(2.5f, 0f, 2.5f);
            float bd = VillagerConfig.SettlementRadius.Value + 1f;
            foreach (ZDO d in s_dockScan.Last.Concat(s_pierScan.Last))
            {
                if (d == null || !d.IsValid()) continue;
                float dist = Vector3.Distance(d.GetPosition(), home);
                bool pier = d.GetPrefab() == PierPrefab.GetStableHashCode();
                Vector3 point = pier ? d.GetPosition() + d.GetRotation() * DockPost.EndOffset : d.GetPosition();
                if (pier) dist -= 0.5f; // a dock over a post, at the same distance
                if (dist < bd) { bd = dist; to = point; }
            }
            Vector3 dockAt = v.GetVec3(K_DockAt, Vector3.zero); // 0.88.0: the dock they left from
            if (dockAt != Vector3.zero) to = dockAt;
            Vector2 r = UnityEngine.Random.insideUnitCircle * (dockAt != Vector3.zero ? 0.5f : 1.5f);
            to += new Vector3(r.x, 0.3f, r.y);

            v.SetOwner(Net.MyUid);
            v.Set(K_Escort, false);
            v.Set(K_CryptTrip, false);
            v.Set(K_State, escort ? Home : Back);
            v.Set(K_Load, string.Join(",", load.Where(kv => kv.Value > 0).Select(kv => kv.Key + ":" + kv.Value)));
            v.Set(K_Arrived, Orders.Now);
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
            Plugin.Log.LogInfo($"Villagers: {v.GetString(Villager.K_Name, "a miner")} came back from the work camp with {(load.Count == 0 ? "nothing" : string.Join(", ", load.Select(kv => kv.Value + " " + kv.Key)))}");
        }

        private static void RemoveDeposit(Vein vein)
        {
            Vector2s sector = ZoneSystem.GetZone(vein.Pos);
            s_temp.Clear();
            s_visited.Clear();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    ZDOMan.instance.FindObjects(new Vector2s(sector.x + dx, sector.y + dy), s_temp, s_visited);
            foreach (ZDO z in s_temp)
            {
                if (z == null || !z.IsValid() || z.GetPrefab() != vein.Prefab || (z.GetPosition() - vein.Pos).sqrMagnitude > 1f) continue;
                z.SetOwner(Net.MyUid);
                ZDOMan.instance.DestroyZDO(z);
                return;
            }
        }

        // ---------- veins (a camp's deposits) ----------

        internal class Vein
        {
            public int Prefab;
            public Vector3 Pos;
            public int Tier;
            public Dictionary<string, float> Ore = new Dictionary<string, float>();
            public bool Done;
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
                  .Append(string.Join("+", v.Ore.Select(kv => kv.Key + "=" + kv.Value.ToString("0.#", CI)))).Append(';');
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

        // ---------- the boat (only a look: nothing of it is saved or sent) ----------

        private static readonly Dictionary<Vector3Int, GameObject> s_boats = new Dictionary<Vector3Int, GameObject>();
        private static readonly Dictionary<Vector3Int, float> s_boatUntil = new Dictionary<Vector3Int, float>();
        private static float s_clientAt;

        private static Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x), 0, Mathf.RoundToInt(p.z));

        private static void ClientTick()
        {
            if (Time.time < s_clientAt) return;
            s_clientAt = Time.time + 1f;
            // Boats whose time is up sail off.
            foreach (Vector3Int k in s_boatUntil.Where(kv => Time.time > kv.Value).Select(kv => kv.Key).ToList())
            {
                if (s_boats.TryGetValue(k, out GameObject b) && b) UnityEngine.Object.Destroy(b);
                s_boats.Remove(k);
                s_boatUntil.Remove(k);
            }
            // A miner just back from the camp: the boat they came on waits at the dock for a while.
            Player p = Player.m_localPlayer;
            if (p == null) return;
            long now = Orders.Now;
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || Vector3.Distance(v.transform.position, p.transform.position) > 120f) continue;
                long at = v.Zdo.GetLong(K_Arrived, 0L);
                if (at == 0L) continue;
                float ago = (now - at) / (float)TimeSpan.TicksPerSecond;
                if (ago < 0f || ago > 120f) continue;
                Vector3 dockAt = v.Zdo.GetVec3(K_DockAt, Vector3.zero); // 0.88.0
                if (dockAt != Vector3.zero && Vector3.Distance(dockAt, v.transform.position) < 30f) { ShowBoat(dockAt, 120f - ago); continue; }
                DockPost dock = DockPost.All.FirstOrDefault(d => d && Vector3.Distance(d.Point, v.transform.position) < 20f);
                if (dock != null) ShowBoat(dock.Point, 120f - ago);
            }
        }

        internal static void ShowBoat(Vector3 dock, float seconds)
        {
            if (seconds <= 0f || ZoneSystem.instance == null) return;
            Vector3Int k = Key(dock);
            float until = Time.time + seconds;
            if (s_boats.TryGetValue(k, out GameObject have) && have)
            {
                if (until > s_boatUntil[k]) s_boatUntil[k] = until;
                return;
            }
            if (!WaterBeside(dock, out Vector3 at, out Vector3 dir)) return;
            GameObject look = BoatLook();
            if (look == null) return;
            look.transform.position = at;
            look.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir), Vector3.up);
            s_boats[k] = look;
            s_boatUntil[k] = until;
        }

        /// <summary>Deep enough water 4 to 14 m from the dock, the nearest first.</summary>
        private static bool WaterBeside(Vector3 dock, out Vector3 at, out Vector3 dir)
        {
            float water = ZoneSystem.instance.m_waterLevel;
            for (float d = 4f; d <= 14f; d += 2f)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 p = dock + dir * d;
                    if (ZoneSystem.instance.GetGroundHeight(p, out float h) && h < water - 1f)
                    {
                        at = new Vector3(p.x, water - 0.3f, p.z);
                        return true;
                    }
                }
            at = dock;
            dir = Vector3.forward;
            return false;
        }

        private static GameObject BoatLook()
        {
            GameObject src = PrefabManager.Cache.GetPrefab<GameObject>("Karve") ?? PrefabManager.Cache.GetPrefab<GameObject>("Raft");
            if (src == null) return null;
            // Made under a sleeping holder so nothing on the copy wakes up (no network object, no physics), then stripped.
            var holder = new GameObject("vlg boat holder");
            holder.SetActive(false);
            GameObject go = UnityEngine.Object.Instantiate(src, holder.transform, false);
            foreach (Joint j in go.GetComponentsInChildren<Joint>(true)) UnityEngine.Object.DestroyImmediate(j);
            foreach (MonoBehaviour m in go.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(m);
            foreach (Rigidbody rb in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            go.name = "vlg expedition boat";
            go.transform.SetParent(null, false);
            UnityEngine.Object.Destroy(holder);
            go.SetActive(true);
            return go;
        }

        // ---------- villager_debug ----------

        internal static string Describe()
        {
            int away = 0, back = 0;
            List<ZDO> all = Ownership.AllVillagers;
            if (all != null)
                foreach (ZDO v in all)
                {
                    int st = v != null && v.IsValid() ? v.GetInt(K_State, Home) : Home;
                    if (st == Away) away++;
                    else if (st == Back) back++;
                }
            return $"Expeditions: {(On ? "on" : "off")}, {s_camps.Count} camp(s) known here, {away} miner(s) away, {back} back and unloading";
        }
    }

    /// <summary>0.85.0: the work camp: notes the ore deposits around it whenever its area is loaded.</summary>
    public class WorkCamp : MonoBehaviour, Hoverable, Interactable
    {
        private ZNetView m_nview;
        private Piece m_piece;
        private float m_scanAt;

        private bool IsValid => m_nview != null && m_nview.IsValid();

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_piece = GetComponent<Piece>();
            m_scanAt = Time.time + 3f;
        }

        private void Update()
        {
            if (!IsValid || !m_nview.IsOwner() || Time.time < m_scanAt) return;
            m_scanAt = Time.time + 15f;
            try { Scan(); }
            catch (Exception e) { VLog.Once("camp-scan", "Villagers: the work camp couldn't look at its deposits: " + e.Message); }
        }

        /// <summary>The deposits within ExpeditionCampRadius, how much ore each holds; a deposit already worked keeps what's left.</summary>
        private void Scan()
        {
            float r = Mathf.Max(5f, VillagerConfig.ExpeditionCampRadius.Value);
            Vector3 c = transform.position;
            Dictionary<string, Expedition.Vein> old = Expedition.ParseVeins(m_nview.GetZDO().GetString(Expedition.K_Veins, ""))
                .GroupBy(v => VeinKey(v.Prefab, v.Pos)).ToDictionary(g => g.Key, g => g.First());
            var veins = new List<Expedition.Vein>();

            void Add(Component d, int tier, DropTable t, float times)
            {
                ZNetView nv = d.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid() || Vector3.Distance(d.transform.position, c) > r) return;
                var ore = new Dictionary<string, float>();
                Expedition.AddDrops(t, times, ore);
                if (ore.Count == 0 || ore.Values.Sum() < 1f) return;
                var vein = new Expedition.Vein { Prefab = nv.GetZDO().GetPrefab(), Pos = d.transform.position, Tier = tier, Ore = ore };
                if (old.TryGetValue(VeinKey(vein.Prefab, vein.Pos), out Expedition.Vein was))
                    foreach (string k in vein.Ore.Keys.ToList())
                        if (was.Ore.TryGetValue(k, out float left)) vein.Ore[k] = Mathf.Min(vein.Ore[k], left);
                veins.Add(vein);
            }
            foreach (MineRock5 m in FindObjectsByType<MineRock5>(FindObjectsSortMode.None))
                if (m && Vector3.Distance(m.transform.position, c) <= r) Add(m, m.m_minToolTier, m.m_dropItems, Mathf.Max(1, m.GetComponentsInChildren<Collider>().Length));
            foreach (MineRock m in FindObjectsByType<MineRock>(FindObjectsSortMode.None))
                if (m && Vector3.Distance(m.transform.position, c) <= r) Add(m, m.m_minToolTier, m.m_dropItems, Mathf.Max(1, m.GetComponentsInChildren<Collider>().Length));
            foreach (Destructible d in FindObjectsByType<Destructible>(FindObjectsSortMode.None))
            {
                if (!d || d.m_destructibleType == DestructibleType.Tree || d.GetComponent<Piece>() != null || Vector3.Distance(d.transform.position, c) > r) continue;
                DropOnDestroyed drop = d.GetComponent<DropOnDestroyed>();
                if (drop != null) Add(d, d.m_minToolTier, drop.m_dropWhenDestroyed, 1f);
            }
            veins = veins.OrderBy(v => Vector3.Distance(v.Pos, c)).Take(40).ToList();
            // 0.86.0: a sunken crypt's entrance close by (its inside is built far overhead, so its scrap piles aren't counted above).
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
        }

        private static string VeinKey(int prefab, Vector3 p) => $"{prefab}:{Mathf.RoundToInt(p.x)}:{Mathf.RoundToInt(p.z)}";

        public string GetHoverName() => "Work camp";
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            if (!IsValid) return "Work camp";
            var sb = new StringBuilder("Work camp");
            ZDO z = m_nview.GetZDO();
            bool closed = z.GetBool(Expedition.K_Closed, false);
            var ores = new Dictionary<string, float>();
            int veins = 0;
            foreach (Expedition.Vein v in Expedition.ParseVeins(z.GetString(Expedition.K_Veins, "")))
            {
                veins++;
                foreach (KeyValuePair<string, float> kv in v.Ore) { ores.TryGetValue(kv.Key, out float had); ores[kv.Key] = had + kv.Value; }
            }
            sb.Append(closed ? "\n<color=orange>Closed: no expeditions come here</color>" : "\nOpen for your miners' expeditions");
            if (z.GetBool(Expedition.K_Crypt, false)) // 0.86.0
                sb.Append($"\nBy a sunken crypt: each miner brings back {VillagerConfig.ExpeditionCryptIron.Value:0} scrap iron, " +
                          $"with {Expedition.GuardsNeeded} guards in bronze armor or better along");
            sb.Append(veins == 0 ? "\nNo ore deposits seen within " + VillagerConfig.ExpeditionCampRadius.Value.ToString("0") + " m"
                : $"\n{veins} deposit{(veins == 1 ? "" : "s")}: " + string.Join(", ", ores.Select(kv => $"about {kv.Value:0} {UiKit.ItemName(kv.Key)}")));
            Expedition.Camp camp = Expedition.CampAt(transform.position);
            if (camp != null && camp.Miners > 0)
                sb.Append($"\n{camp.Miners} miner{(camp.Miners == 1 ? "" : "s")} here, the next back in {Mathf.CeilToInt(Mathf.Max(0f, camp.NextBack))} min");
            if (!Expedition.On) sb.Append("\n<color=orange>Expeditions are off (Expeditions in the config)</color>");
            sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] {(closed ? "Open" : "Close")} the camp");
            return Localization.instance.Localize(sb.ToString());
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || !(user is Player p)) return false;
            if (m_piece != null && m_piece.GetCreator() != 0L && m_piece.GetCreator() != p.GetPlayerID())
            {
                p.Message(MessageHud.MessageType.Center, "Only whoever built this camp can open or close it");
                return true;
            }
            if (!m_nview.IsOwner()) m_nview.ClaimOwnership();
            bool closed = !m_nview.GetZDO().GetBool(Expedition.K_Closed, false);
            m_nview.GetZDO().Set(Expedition.K_Closed, closed);
            p.Message(MessageHud.MessageType.Center, closed ? "The work camp is closed" : "The work camp is open for your miners");
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }

    /// <summary>0.85.0: where miners leave for the work camp and come back by boat.</summary>
    public class DockPost : MonoBehaviour, Hoverable
    {
        public static readonly List<DockPost> All = new List<DockPost>();
        private ZNetView m_nview;
        public bool m_pier; // 0.87.0: the wooden dock (else the old dock post)

        /// <summary>0.87.0: from the dock's origin (its first floor), the end where people stand: the boat moors and fishers cast there.</summary>
        public static readonly Vector3 EndOffset = new Vector3(0f, 0.15f, 6.3f);

        /// <summary>Where miners leave and come ashore.</summary>
        public Vector3 Point => m_pier ? transform.TransformPoint(EndOffset) : transform.position;

        private readonly FishSpots.Spot[] m_spots = new FishSpots.Spot[2];

        /// <summary>0.87.0: one of the two places at the end of the dock to fish from; null on a dock post or over dry ground.</summary>
        internal FishSpots.Spot FishSpot(int i)
        {
            if (!m_pier || ZoneSystem.instance == null) return null;
            i = Mathf.Clamp(i, 0, 1);
            if (m_spots[i] != null && m_spots[i].Key) { m_spots[i].Key.transform.position = m_spots[i].Stand; return m_spots[i]; }
            float side = i == 0 ? -0.55f : 0.55f;
            Vector3 stand = transform.TransformPoint(new Vector3(side, 0.15f, 6.6f));
            Vector3 w = transform.TransformPoint(new Vector3(side, 0f, 10f));
            float water = ZoneSystem.instance.m_waterLevel;
            if (!ZoneSystem.instance.GetGroundHeight(w, out float h) || h > water - 0.8f) return null;
            w.y = water;
            string biome = WorldGenerator.instance != null ? TraderConfig.NormBiome(WorldGenerator.instance.GetBiome(w).ToString()) : "meadows";
            var go = new GameObject("vlg_dockspot");
            go.transform.position = stand;
            m_spots[i] = new FishSpots.Spot { Stand = stand, Water = w, Biome = biome, Key = go };
            return m_spots[i];
        }

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            if (m_nview != null && m_nview.GetZDO() != null) All.Add(this);
        }

        private void OnDestroy()
        {
            All.Remove(this);
            foreach (FishSpots.Spot s in m_spots) if (s != null && s.Key) Destroy(s.Key);
        }

        public string GetHoverName() => m_pier ? "Dock" : "Dock post";
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            string t = m_pier ? "Dock\nMiners leave for the work camp from its end and come back by boat; fishers fish off it"
                : "Dock post\nMiners leave for the work camp from here and come back by boat";
            if (SettlementBanner.FindCovering(transform.position) == null) t += "\n<color=orange>Outside any settlement, so nobody uses it</color>";
            return t;
        }
    }
}
