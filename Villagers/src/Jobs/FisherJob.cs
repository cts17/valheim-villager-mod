using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Fishes from a spot on the shore within FishRange of the banner. The fisher needs a fishing rod and the
    /// bait the water there takes (FishTable: the biome of the water decides the fish and the bait), fetched from the
    /// settlement's chests or made by the fisher from what the chests hold (the Bait part below). Standing at the water with the rod, each cast takes FishSeconds and one bait, and lands a fish
    /// with FishChance. (The game's own reeling can't be played by a villager, so the catch is rolled.) With nothing to
    /// fish for at home, or with another fisher there, they go on work camp trips (CampTrips).
    /// </summary>
    internal class FisherJob : VillagerJob
    {
        public FisherJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Fisher;
        public override bool HoldsTool => true;

        private float m_castStart = -1f;
        private float m_wetSince = -1f;

        internal static bool IsFish(ItemDrop.ItemData it) =>
            VillagerConfig.Products.TryGetValue(Villager.JobType.Fisher, out List<string> fish) && fish.Contains(ItemUtil.PrefabName(it));

        public override void Leave()
        {
            m_castStart = -1f;
            m_homeBait = null;
            m_campBait = null;
            m_baitBy = 0f;
            DropCraft(0f);
            base.Leave();
        }

        private string AndTrip(string idle) => TripNote.Length > 0 ? idle + "; " + TripNote : idle;

        private List<AreaMarker> m_markers = new List<AreaMarker>();
        private float m_markerCheck;

        public override void Tick(float dt)
        {
            if (CampTrip(dt, IsFish)) // work camp trips
            {
                m_castStart = -1f;
                if (Crafting) DropCraft(5f); // off they go: the cauldron is free for others
                return;
            }
            if (HandleStore(dt, IsFish, false)) return;
            if (!Crafting && NoRoomLeft(dt, IsFish)) { m_castStart = -1f; return; } // before any bait is used
            if (MakeBait(dt)) { m_castStart = -1f; return; }

            // with fishing markers, only the shore around them.
            if (Time.time >= m_markerCheck)
            {
                m_markerCheck = Time.time + 10f;
                m_markers = AreaMarker.For(AreaMarker.Kind.Fishing, V.Center, V.Radius);
            }
            FishSpots.Spot spot = DockSpot(out bool dockLooking); // off a dock first
            bool searching = false;
            if (spot == null && dockLooking) { V.SetStatus("looking over the dock"); V.IdleNearHome(dt); return; }
            if (spot != null) { }
            else if (m_markers.Count == 0)
            {
                spot = FishSpots.For(V.Center);
                searching = spot == null && FishSpots.Searching(V.Center);
            }
            else
            {
                foreach (AreaMarker m in m_markers.Where(x => x).OrderBy(x => Vector3.Distance(x.transform.position, V.transform.position)))
                {
                    spot = FishSpots.For(m.transform.position, m.Radius);
                    if (spot != null) break;
                    if (FishSpots.Searching(m.transform.position)) searching = true;
                }
            }
            if (spot == null)
            {
                if (searching) { V.SetStatus("looking for water"); V.IdleNearHome(dt); return; }
                if (StoreWhenIdle(dt, IsFish)) return;
                NothingAtHome();
                Idle(AndTrip(m_markers.Count > 0 ? "no water by the fishing markers" : $"no water within {VillagerConfig.FishRange.Value:0} m"), dt);
                return;
            }

            ToolState rod = EnsureTool(dt, it => ItemUtil.PrefabName(it) == "FishingRod" ? 1f : 0f, "a fishing rod");
            if (rod == ToolState.Fetching) return;
            if (rod == ToolState.None)
            {
                Idle("needs a fishing rod in their pack or a settlement chest", dt);
                return;
            }

            FishSpots.Catch c = FishSpots.CatchFor(spot.Biome);
            if (c == null || c.BaitShared.Length == 0)
            {
                Idle("the fish table has nothing for this water", dt);
                return;
            }
            if (Unwanted(c.Fish))
            {
                if (StoreWhenIdle(dt, IsFish)) return;
                NothingAtHome();
                Idle(AndTrip(WhyNot(c.Fish)), dt);
                return;
            }
            if (V.Pack.CountItems(c.BaitShared) <= 0)
            {
                m_castStart = -1f;
                if (FetchFromChests(dt, c.BaitShared, Mathf.Max(1, VillagerConfig.FishBaitFetch.Value))) return;
                if (Time.time >= m_baitRetry) // none in the chests: make some
                {
                    m_baitRetry = Time.time + Perf.Wait(15f);
                    m_homeBait = new List<Expedition.BaitNeed>
                    {
                        new Expedition.BaitNeed { Fish = c.Fish, Bait = c.Bait, Shared = c.BaitShared, N = Mathf.Max(1, VillagerConfig.FishBaitFetch.Value) }
                    };
                    m_baitBy = Time.time + BaitWait;
                    return;
                }
                if (StoreWhenIdle(dt, IsFish)) return;
                NothingAtHome();
                Idle(AndTrip($"needs {Loc.Of(c.BaitShared)} in their pack or a chest{(m_baitWhy.Length > 0 ? " (to make some: " + m_baitWhy + ")" : "")}"), dt);
                return;
            }

            // fell in: after a few seconds in the water, they climb back up onto the spot (docks have no ladders).
            if (V.m_humanoid.InWater())
            {
                if (m_wetSince < 0f) m_wetSince = Time.time;
                else if (Time.time - m_wetSince > 3f && Vector3.Distance(V.transform.position, spot.Stand) < 25f)
                {
                    m_wetSince = -1f;
                    V.StopMoving();
                    V.TeleportTo(spot.Stand + Vector3.up * 0.2f);
                    return;
                }
            }
            else m_wetSince = -1f;

            Go g = GoTo(spot.Key, spot.Stand, spot.Key != null && spot.Key.name == "vlg_dockspot" ? 0.6f : 1.5f, dt);
            if (g == Go.GaveUp)
            {
                spot.BadUntil = Time.time + 600f;
                m_castStart = -1f;
                return;
            }
            if (g != Go.Arrived) { V.SetStatus("going fishing"); return; }
            V.StopMoving(); // stand still at the edge, not drifting over it

            V.m_ai.LookAt(spot.Water + Vector3.up * 0.5f);
            V.SetStatus($"fishing for {Loc.Of(c.FishShared)}");
            if (m_castStart < 0f) { m_castStart = Time.time; Progress(); return; }
            if (Time.time - m_castStart < CastSeconds()) return;

            m_castStart = Time.time;
            Progress();
            V.Pack.RemoveItem(c.BaitShared, 1);
            if (UnityEngine.Random.value < Mathf.Clamp01(VillagerConfig.FishChance.Value))
            {
                if (ItemUtil.Add(V.Pack, c.Fish, 1))
                {
                    OnCatch();
                    // from level 10 a catch now and then brings a second fish
                    if (UnityEngine.Random.value < LevelPerks.SecondFish(V)) ItemUtil.Add(V.Pack, c.Fish, 1);
                }
            }
        }

        // ---------- making bait ----------
        // Out of bait with none in the chests, they make a batch at the station its recipe asks for (the cauldron), with
        // recipes their owner knows. It stays in their pack. The bait has to be turned on, by an amount on the Stock tab or
        // with the default crafts. The Stock tab's minimum on a material is left alone.

        private const float BaitWait = 8f;             // longer than the wait between two crafts (CraftTick)
        private List<Expedition.BaitNeed> m_homeBait;  // for the water at home
        private List<Expedition.BaitNeed> m_campBait;  // for a work camp's
        private float m_baitBy;                        // the next batch is planned before then: stay for it
        private float m_baitRetry;
        private float m_campBaitTried = -1000f;
        private string m_baitWhy = "";

        /// <summary>True while making bait, or about to make more.</summary>
        private bool MakeBait(float dt)
        {
            if (!Crafting && m_homeBait == null && m_campBait == null) return false;
            if (m_campBait != null) NothingAtHome(); // still free to go once it's made
            if (CraftTick(dt, PlanBait)) return true;
            if (Time.time >= m_baitBy) { m_homeBait = null; m_campBait = null; return false; }
            V.SetStatus("making bait");
            V.StopMoving();
            return true;
        }

        private CraftPlan PlanBait()
        {
            CraftPlan p = NextBait(m_campBait) ?? NextBait(m_homeBait);
            if (p == null) { m_homeBait = null; m_campBait = null; m_baitBy = 0f; }
            return p;
        }

        protected override bool MakesCampBait(List<Expedition.BaitNeed> plan)
        {
            if (Crafting || Time.time < m_baitBy) return true; // the first list asked for is seen through
            // one go at it now and then: what can't be made doesn't keep them from a trip there's bait enough for
            if (Time.time - m_campBaitTried < 120f || NextBait(plan) == null) return false;
            m_campBaitTried = Time.time;
            m_campBait = plan;
            m_baitBy = Time.time + BaitWait;
            return true;
        }

        /// <summary>The next batch for the first bait there's too little of and that can be made, or null.</summary>
        private CraftPlan NextBait(List<Expedition.BaitNeed> needs)
        {
            if (needs == null || !V.PackReady) return null;
            m_baitWhy = "";
            Dictionary<string, int> have = null;
            foreach (Expedition.BaitNeed b in needs)
            {
                if (InReach(b.Shared) >= StockRules.Goal(b.N, StockControl.Max(Here, b.Bait))) continue;
                if (!StockControl.MayMake(Here, b.Bait)) { m_baitWhy = $"{Loc.Of(b.Shared)} is off on the Stock tab"; continue; }
                if (have == null) have = AllInReach();
                CraftPlan p = BaitPlanFor(b.Bait, have, true);
                if (p != null) return p;
            }
            return null;
        }

        /// <summary>One batch of a bait. Other waters' baits are made from plain bait: with too little of that, it's made first.</summary>
        private CraftPlan BaitPlanFor(string bait, Dictionary<string, int> have, bool deeper)
        {
            Recipe r = CraftUtil.RecipeFor(bait);
            if (!CraftUtil.Makes(r) || !KnownRecipes.Knows(V.OwnerId, r) || StockControl.AtMax(Here, bait)) return null;
            if (!CraftUtil.Affordable(r, have))
            {
                string why = $"{CraftUtil.Name(r)} is short of {CraftUtil.ShortText(r, have, s: Here)}";
                CraftPlan first = null;
                bool oneOf = CraftUtil.OneOf(r);
                foreach (Piece.Requirement req in r.m_resources)
                {
                    if (!CraftUtil.Paid(req)) continue;
                    have.TryGetValue(req.m_resItem.m_itemData.m_shared.m_name, out int n);
                    if (n >= req.GetAmount(1)) continue;
                    string part = CraftUtil.Prefab(req.m_resItem);
                    CraftPlan p = deeper && part != bait && FishSpots.Table.Values.Any(x => x.Bait == part) ? BaitPlanFor(part, have, false) : null;
                    if (p == null && oneOf) continue; // another one may do
                    if (p == null) { if (m_baitWhy.Length == 0 || deeper) m_baitWhy = why; return null; } // something they can't make
                    if (first == null) first = p;
                }
                if (first == null) m_baitWhy = why;
                return first;
            }
            CraftingStation st = CraftUtil.StationFor(Here, r, V.transform.position, RoleSign.Role.Tavern);
            if (st == null || !Free(st))
            {
                m_baitWhy = st == null ? $"{CraftUtil.Name(r)} needs {CraftUtil.StationText(r)}" : $"{CraftUtil.Name(r)}: the station is in use";
                return null;
            }
            return new CraftPlan { Recipe = r, Station = st, Why = "bait for fishing", Done = it => m_baitBy = Time.time + BaitWait };
        }

        /// <summary>A place at the end of a dock in this settlement (each fisher keeps to one side), or null.</summary>
        private FishSpots.Spot DockSpot(out bool looking)
        {
            looking = false;
            // Each fisher keeps to one of the dock's edges, by their id, while it's free.
            foreach (RoleSign sign in DockSigns.In(V.Center, V.Radius).OrderBy(s => Vector3.Distance(s.transform.position, V.transform.position)))
            {
                List<FishSpots.Spot> spots = DockSigns.Spots(sign).Where(s => Time.time >= s.BadUntil).ToList();
                if (spots.Count == 0) { if (DockSigns.Looking(sign)) looking = true; continue; }
                int pick = (int)((V.Zdo.m_uid.ID & 0x7fffffff) % spots.Count);
                return spots[pick];
            }
            return null;
        }

        /// <summary>Seconds per cast; Shorter at higher levels.</summary>
        private float CastSeconds()
        {
            float s = Mathf.Max(5f, VillagerConfig.FishSeconds.Value);
            if (Leveling.On && VillagerConfig.LevelsSpeedWork.Value) s *= Mathf.Lerp(1f, 0.5f, Leveling.Factor(V));
            return s;
        }

        private void OnCatch() => Leveling.Work(V, 3f);

        /// <summary>For catch-up: the fish whose bait the chests hold most of, or null.</summary>
        internal static FishSpots.Catch BestFromChests(List<Container> chests)
        {
            FishSpots.Catch best = null;
            int most = 0;
            foreach (FishSpots.Catch c in FishSpots.Table.Values)
            {
                int n = chests.Sum(ch => ch.GetInventory().GetAllItems().Where(i => ItemUtil.PrefabName(i) == c.Bait).Sum(i => i.m_stack));
                if (n > most) { most = n; best = c; }
            }
            return best;
        }
    }

    /// <summary>
    /// Spots on the shore near each settlement, found a little at a time (one of 16 directions per search):
    /// walking out from the banner, the last dry ground before water at least 0.8 m deep. Shared by all fishers of a settlement.
    /// </summary>
    internal static class FishSpots
    {
        internal class Spot
        {
            public Vector3 Stand;
            public Vector3 Water;
            public string Biome;
            public float BadUntil;
            public GameObject Key; // a plain object at the spot, so walking there has a give-up timer of its own
        }

        internal class Catch { public string Fish = ""; public string Bait = ""; public string FishShared = ""; public string BaitShared = ""; }

        private class Area
        {
            public int NextDir;
            public float RedoAt;
            public readonly List<Spot> Spots = new List<Spot>();
        }

        private const int Directions = 16;
        private static readonly Dictionary<Vector3Int, Area> s_areas = new Dictionary<Vector3Int, Area>();
        private static string s_tableText;
        private static Dictionary<string, Catch> s_table = new Dictionary<string, Catch>();

        private static Vector3Int KeyOf(Vector3 center) => new Vector3Int(Mathf.RoundToInt(center.x), 0, Mathf.RoundToInt(center.z));

        public static bool Searching(Vector3 center) => s_areas.TryGetValue(KeyOf(center), out Area a) && a.NextDir < Directions;

        /// <summary>The nearest usable spot, or null. While the search isn't finished, looks one more direction when the job gets a search.</summary>
        public static Spot For(Vector3 center, float range = -1f) // range for fishing markers
        {
            if (range <= 0f) range = Mathf.Max(10f, VillagerConfig.FishRange.Value);
            Vector3Int key = KeyOf(center);
            if (!s_areas.TryGetValue(key, out Area a)) { a = new Area(); s_areas[key] = a; }
            if (a.NextDir >= Directions && Time.time >= a.RedoAt)
            {
                foreach (Spot old in a.Spots) if (old.Key) UnityEngine.Object.Destroy(old.Key);
                a.Spots.Clear();
                a.NextDir = 0;
            }
            if (a.NextDir < Directions && SearchBudget.TryTake())
            {
                Look(center, a, a.NextDir++, range);
                if (a.NextDir >= Directions)
                {
                    a.RedoAt = Time.time + 600f;
                }
            }
            return a.Spots.Where(s => Time.time >= s.BadUntil)
                .OrderBy(s => Vector3.Distance(s.Stand, center)).FirstOrDefault();
        }

        private static void Look(Vector3 center, Area a, int dir, float range)
        {
            if (ZoneSystem.instance == null) return;
            float water = ZoneSystem.instance.m_waterLevel;
            float angle = dir * Mathf.PI * 2f / Directions;
            Vector3 step = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3? land = null;
            for (float d = 3f; d <= range; d += 3f)
            {
                Vector3 p = center + step * d;
                if (!ZoneSystem.instance.GetGroundHeight(p, out float h)) continue;
                if (h >= water + 0.3f) { p.y = h; land = p; continue; }
                if (h < water - 0.8f && land.HasValue)
                {
                    Vector3 w = new Vector3(p.x, water, p.z);
                    string biome = WorldGenerator.instance != null ? TraderConfig.NormBiome(WorldGenerator.instance.GetBiome(w).ToString()) : "meadows";
                    var go = new GameObject("vlg_fishspot");
                    go.transform.position = land.Value;
                    a.Spots.Add(new Spot { Stand = land.Value, Water = w, Biome = biome, Key = go });
                    return;
                }
            }
        }

        public static Dictionary<string, Catch> Table
        {
            get
            {
                string text = VillagerConfig.FishTable.Value ?? "";
                if (text == s_tableText) return s_table;
                if (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab("FishingRod") == null) return s_table; // items not loaded yet
                s_tableText = text;
                var t = new Dictionary<string, Catch>();
                foreach (string entry in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] kv = entry.Split('=');
                    if (kv.Length != 2) continue;
                    string[] fb = kv[1].Split('<');
                    var c = new Catch { Fish = fb[0].Trim(), Bait = fb.Length > 1 ? fb[1].Trim() : "" };
                    c.FishShared = SharedName(c.Fish);
                    c.BaitShared = SharedName(c.Bait);
                    if (c.FishShared.Length == 0) { Plugin.Log.LogWarning($"Villagers: FishTable has no item called {c.Fish}"); continue; }
                    t[TraderConfig.NormBiome(kv[0])] = c;
                }
                s_table = t;
                return t;
            }
        }

        public static Catch CatchFor(string biome)
        {
            Dictionary<string, Catch> t = Table;
            if (biome != null && t.TryGetValue(biome, out Catch c)) return c;
            return t.TryGetValue("meadows", out Catch m) ? m : null;
        }

        private static string SharedName(string prefab)
        {
            if (string.IsNullOrEmpty(prefab) || ObjectDB.instance == null) return "";
            GameObject go = ObjectDB.instance.GetItemPrefab(prefab);
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            return d != null ? d.m_itemData.m_shared.m_name : "";
        }

        /// <summary>Leaving a world.</summary>
        internal static void ResetWorld()
        {
            foreach (Area a in s_areas.Values)
                foreach (Spot s in a.Spots) if (s.Key) UnityEngine.Object.Destroy(s.Key);
            s_areas.Clear();
            s_tableText = null;
        }
    }
}
