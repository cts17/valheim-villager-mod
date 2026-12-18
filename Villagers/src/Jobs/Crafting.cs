using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 5: making things at the game's own crafting stations (cauldron, workbench, forge...) with the game's own recipes.
    /// The villager fetches every ingredient from the settlement chests into its pack, walks to the station, works at it for
    /// a few seconds, and the ingredients turn into the item. Stations that need a fire under them (the cauldron) only
    /// count while it burns.
    /// </summary>
    internal static class CraftUtil
    {
        public static string Prefab(ItemDrop d) => d ? d.gameObject.name : "";

        /// <summary>The game's recipe that makes this item at a station, or null.</summary>
        public static Recipe RecipeFor(string prefab)
        {
            if (!Fresh() || prefab == null) return null;
            // 0.100.4: every item's recipe is filed in one pass (Fresh); before, each new item walked the whole recipe list.
            return s_recipeFor.TryGetValue(prefab, out Recipe known) ? known : null;
        }

        // 0.99.0: the game's recipes looked at once, again when the recipe list changes (another world, a mod adding some).
        private static ObjectDB s_db;
        private static int s_dbCount = -1;
        private static readonly List<Recipe> s_makeable = new List<Recipe>();
        private static readonly Dictionary<string, Recipe> s_recipeFor = new Dictionary<string, Recipe>();

        private static bool Fresh()
        {
            ObjectDB db = ObjectDB.instance;
            if (db == null) return false;
            if (ReferenceEquals(db, s_db) && db.m_recipes.Count == s_dbCount) return true;
            s_db = db;
            s_dbCount = db.m_recipes.Count;
            s_recipeFor.Clear();
            s_makeable.Clear();
            foreach (Recipe r in db.m_recipes)
            {
                if (Makes(r)) s_makeable.Add(r);
                // 0.96.0: a recipe that only upgrades isn't one to make the item new with; it's still the one to upgrade by.
                if (!r || !r.m_enabled || !r.m_item || !r.m_craftingStation || r.m_craftingStation.m_upgrader) continue;
                string name = Prefab(r.m_item);
                if (!s_recipeFor.TryGetValue(name, out Recipe had) || (had.m_noCraftOnlyUpgrade && !r.m_noCraftOnlyUpgrade))
                    s_recipeFor[name] = r;
            }
            return true;
        }

        /// <summary>0.99.0: every recipe a villager may make an item new with (Makes), looked up once. Don't change the list.</summary>
        public static List<Recipe> Makeable => Fresh() ? s_makeable : new List<Recipe>();

        /// <summary>0.96.0: a recipe a villager may make an item new with: enabled, at an ordinary station, not upgrade-only.</summary>
        public static bool Makes(Recipe r) =>
            r && r.m_enabled && r.m_item && r.m_craftingStation && !r.m_craftingStation.m_upgrader && !r.m_noCraftOnlyUpgrade;

        /// <summary>
        /// 0.96.0: an ingredient paid at an ordinary station. Upgrade materials (the game's idols, m_upgraderResource) are
        /// only for the Refinement Forge's upgrades, which villagers leave to players, as the game skips them at other stations.
        /// </summary>
        public static bool Paid(Piece.Requirement req) => req != null && req.m_resItem && !req.m_upgraderResource;

        public static IEnumerable<Recipe> RecipesAtStation(string stationName)
        {
            return Makeable.Where(r => r.m_craftingStation.m_name == stationName);
        }

        public static int Level(CraftingStation st)
        {
            try { return st.GetLevel(); }
            catch { return 1; }
        }

        private static FieldInfo s_haveFire;

        /// <summary>A cauldron needs a lit fire under it, like for a player.</summary>
        public static bool HasFire(CraftingStation st)
        {
            if (!st.m_craftRequireFire) return true;
            if (s_haveFire == null) s_haveFire = AccessTools.Field(typeof(CraftingStation), "m_haveFire");
            if (s_haveFire == null) return true;
            return s_haveFire.GetValue(st) is bool b && b;
        }

        /// <summary>0.28.0: the station level a recipe needs to make (or upgrade to) this quality, as for a player.</summary>
        public static int StationLevel(Recipe r, int quality) => Mathf.Max(1, r.m_minStationLevel) + Mathf.Max(1, quality) - 1;

        public static bool CanMakeAt(Recipe r, CraftingStation st, int quality = 1) =>
            st && !st.m_upgrader && r.m_craftingStation && st.m_name == r.m_craftingStation.m_name && Level(st) >= StationLevel(r, quality) && HasFire(st);

        /// <summary>
        /// A station for this recipe in the settlement: in a building with one of these roles when the settlement has one,
        /// else anywhere in the settlement. Nearest to the given point.
        /// </summary>
        public static CraftingStation StationFor(Settlement s, Recipe r, Vector3 near, params RoleSign.Role[] roles) =>
            StationForQuality(s, r, 1, near, roles);

        /// <summary>0.28.0: the same, for a station that can make the item at this quality (an upgrade needs a higher level).</summary>
        public static CraftingStation StationForQuality(Settlement s, Recipe r, int quality, Vector3 near, params RoleSign.Role[] roles)
        {
            if (r == null || !r.m_craftingStation) return null;
            // 0.100.4: from the settlement's station index (renewed each second) instead of every station, its level and the
            // building it stands in looked up again for every recipe a plan weighs.
            if (!StationIndex(s).TryGetValue(r.m_craftingStation.m_name, out List<StationInfo> list)) return null;
            bool byRole = false;
            for (int i = 0; i < roles.Length; i++) if (s.HasRole(roles[i])) { byRole = true; break; }
            int need = StationLevel(r, quality);
            CraftingStation best = null;
            float bd = float.MaxValue;
            foreach (StationInfo si in list)
            {
                if (!si.Station || si.Level < need || !HasFire(si.Station)) continue;
                if (byRole && (si.Role == null || Array.IndexOf(roles, si.Role.Value) < 0)) continue;
                float d = (si.Station.transform.position - near).sqrMagnitude;
                if (d < bd) { bd = d; best = si.Station; }
            }
            return best;
        }

        private sealed class StationInfo { public CraftingStation Station; public int Level; public RoleSign.Role? Role; }
        private sealed class StationSet { public float Until; public readonly Dictionary<string, List<StationInfo>> ByName = new Dictionary<string, List<StationInfo>>(); }
        private static readonly Dictionary<Settlement, StationSet> s_stations = new Dictionary<Settlement, StationSet>();

        private static Dictionary<string, List<StationInfo>> StationIndex(Settlement s)
        {
            if (s_stations.TryGetValue(s, out StationSet set) && Time.time < set.Until) return set.ByName;
            if (set == null)
            {
                if (s_stations.Count > 32) s_stations.Clear();
                s_stations[s] = set = new StationSet();
            }
            set.Until = Time.time + 1f;
            set.ByName.Clear();
            foreach (CraftingStation st in s.PiecesWith<CraftingStation>())
            {
                if (!st || st.m_upgrader) continue;
                RoleSign b = RoleSign.Owning(st.transform.position);
                if (!set.ByName.TryGetValue(st.m_name, out List<StationInfo> l)) set.ByName[st.m_name] = l = new List<StationInfo>();
                l.Add(new StationInfo { Station = st, Level = Level(st), Role = b != null ? b.CurrentRole : (RoleSign.Role?)null });
            }
            return set.ByName;
        }

        internal static void ResetStations() { s_stations.Clear(); s_counts.Clear(); }

        // ---------- 0.101.0: what the chests hold, read again only when a chest changed ----------

        /// <summary>Bumped whenever an item is marked or unmarked for pickup (that changes what's free, not the chest's data).</summary>
        public static int MarksVersion;

        private sealed class ChestCounts
        {
            public long Stamp = long.MinValue;
            public float At;
            public int Frame = -1; // checked this frame already
            public readonly Dictionary<string, int> Free = new Dictionary<string, int>(); // not set aside for pickup
            public readonly Dictionary<string, int> All = new Dictionary<string, int>();
        }

        private static readonly Dictionary<Settlement, ChestCounts> s_counts = new Dictionary<Settlement, ChestCounts>();

        /// <summary>
        /// A number that changes whenever any of the settlement's chests changes: the game raises a chest's data revision
        /// each time its contents are saved (here or on another PC), and the chest list itself is in it too.
        /// </summary>
        private static long ChestStamp(List<Container> chests)
        {
            long st = MarksVersion * 1000003L + chests.Count;
            foreach (Container c in chests)
            {
                ZDO z = c != null && c.m_nview != null ? c.m_nview.GetZDO() : null;
                st = st * 31 + (z == null ? 0 : (long)z.DataRevision * 7919 + z.m_uid.GetHashCode());
            }
            return st;
        }

        /// <summary>The settlement's chests' counts, by $name, read again when the stamp moves (or after 15 s anyway).</summary>
        /// <summary>0.118.0: the stamp of the settlement's chests (moves when any chest's contents change).</summary>
        public static long ChestStampOf(Settlement s) => s == null ? 0L : Counts(s).Stamp;

        private static ChestCounts Counts(Settlement s)
        {
            if (!s_counts.TryGetValue(s, out ChestCounts cc)) s_counts[s] = cc = new ChestCounts();
            if (cc.Frame == Time.frameCount) return cc;
            cc.Frame = Time.frameCount;
            List<Container> chests = s.Chests();
            long stamp = ChestStamp(chests);
            if (stamp == cc.Stamp && Time.time - cc.At < 15f) return cc;
            cc.Stamp = stamp;
            cc.At = Time.time;
            cc.Free.Clear();
            cc.All.Clear();
            foreach (Container c in chests)
            {
                if (c == null) continue;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                {
                    string n = it.m_shared.m_name;
                    cc.All.TryGetValue(n, out int a);
                    cc.All[n] = a + it.m_stack;
                    if (Pickup.Reserved(it)) continue;
                    cc.Free.TryGetValue(n, out int f);
                    cc.Free[n] = f + it.m_stack;
                }
            }
            return cc;
        }

        /// <summary>0.101.0: how many of an item ($name) the settlement's chests hold, set aside for pickup or not.</summary>
        public static int InChests(Settlement s, string sharedName, bool free = false)
        {
            ChestCounts cc = Counts(s);
            (free ? cc.Free : cc.All).TryGetValue(sharedName, out int n);
            return n;
        }

        /// <summary>What the settlement's chests hold, by item name ($name), plus what is already in the pack.</summary>
        public static Dictionary<string, int> Available(Settlement s, Inventory pack)
        {
            var have = new Dictionary<string, int>(Counts(s).Free);
            foreach (ItemDrop.ItemData it in pack.GetAllItems())
            {
                if (it.m_equipped) continue;
                string n = it.m_shared.m_name;
                have.TryGetValue(n, out int x);
                have[n] = x + it.m_stack;
            }
            return have;
        }

        public static bool Affordable(Recipe r, Dictionary<string, int> have, int times = 1, int quality = 1)
        {
            foreach (Piece.Requirement req in r.m_resources)
            {
                if (!Paid(req)) continue;
                int need = req.GetAmount(quality) * times;
                if (need <= 0) continue;
                have.TryGetValue(req.m_resItem.m_itemData.m_shared.m_name, out int x);
                if (x < need) return false;
            }
            return true;
        }

        /// <summary>The first ingredient the pack is short of: its $name and how many more are needed. Null when it has everything.</summary>
        public static Piece.Requirement Missing(Recipe r, Inventory pack, out int more, int quality = 1)
        {
            more = 0;
            foreach (Piece.Requirement req in r.m_resources)
            {
                if (!Paid(req)) continue;
                int need = req.GetAmount(quality);
                int has = pack.CountItems(req.m_resItem.m_itemData.m_shared.m_name);
                if (has < need) { more = need - has; return req; }
            }
            return null;
        }

        /// <summary>
        /// Takes a recipe's materials out of the pack. 0.122.0: keep is the share held back, for crafters' level perks.
        /// 1 keeps everything (a free craft). Below 1 each material keeps that share, the part of an item left over kept
        /// by chance (30 % of 2 keeps 1 six times in ten), and at least one item and never all are kept, so small recipes
        /// save something too. Returns how many items were kept back.
        /// </summary>
        public static int Consume(Recipe r, Inventory pack, int quality = 1, float keep = 0f)
        {
            List<string> names = new List<string>();
            List<int> needs = new List<int>(), kept = new List<int>();
            foreach (Piece.Requirement req in r.m_resources)
            {
                if (!Paid(req)) continue;
                int need = req.GetAmount(quality);
                if (need <= 0) continue;
                int k = 0;
                if (keep >= 1f) k = need;
                else if (keep > 0f)
                {
                    float x = need * keep;
                    k = Mathf.FloorToInt(x);
                    if (UnityEngine.Random.value < x - k) k++;
                }
                names.Add(req.m_resItem.m_itemData.m_shared.m_name);
                needs.Add(need);
                kept.Add(Mathf.Min(k, need));
            }
            if (keep > 0f && keep < 1f && names.Count > 0)
            {
                int total = 0, all = 0;
                for (int i = 0; i < names.Count; i++) { total += kept[i]; all += needs[i]; }
                if (all > 1)
                {
                    int most = 0; // the material used most
                    for (int i = 1; i < names.Count; i++) if (needs[i] > needs[most]) most = i;
                    if (total == 0) kept[most] = 1;
                    else if (total >= all) kept[most] = needs[most] - 1;
                }
            }
            int saved = 0;
            for (int i = 0; i < names.Count; i++)
            {
                saved += kept[i];
                int take = needs[i] - kept[i];
                if (take > 0) pack.RemoveItem(names[i], take);
            }
            return saved;
        }

        /// <summary>The finished item, quality 1, at full durability, with the maker's name on it.</summary>
        public static ItemDrop.ItemData Make(Recipe r, string maker)
        {
            ItemDrop.ItemData it = r.m_item.m_itemData.Clone();
            it.m_dropPrefab = r.m_item.gameObject;
            it.m_quality = 1;
            it.m_stack = Mathf.Max(1, r.m_amount);
            it.m_durability = it.GetMaxDurability();
            it.m_crafterName = maker;
            return it;
        }

        /// <summary>0.41.0: what a recipe is short of, as "Honey 0/3, Barley 2/4" (up to three), or "" when it has everything.</summary>
        public static string ShortText(Recipe r, Dictionary<string, int> have, int times = 1, int quality = 1)
        {
            var parts = new List<string>();
            foreach (Piece.Requirement req in r.m_resources)
            {
                if (!Paid(req)) continue;
                int need = req.GetAmount(quality) * times;
                if (need <= 0) continue;
                string n = req.m_resItem.m_itemData.m_shared.m_name;
                have.TryGetValue(n, out int x);
                if (x < need && parts.Count < 3) parts.Add($"{Loc.Of(n)} {x}/{need}");
            }
            return string.Join(", ", parts);
        }

        /// <summary>0.41.0: the station a recipe needs, as "a Cauldron (level 2)".</summary>
        public static string StationText(Recipe r, int quality = 1)
        {
            if (!r || !r.m_craftingStation) return "no station";
            int lvl = StationLevel(r, quality);
            return $"a {Loc.Of(r.m_craftingStation.m_name)}{(lvl > 1 ? $" (level {lvl})" : "")} with any fire it needs";
        }

        public static string Name(Recipe r) => r && r.m_item ? Loc.Of(r.m_item.m_itemData.m_shared.m_name) : "something";
    }

    internal abstract partial class VillagerJob
    {
        /// <summary>One thing to make: the recipe, the station, and what happens to the item afterwards (null = keep it in the pack).</summary>
        protected class CraftPlan
        {
            public Recipe Recipe;
            public CraftingStation Station;
            public string Why = "";
            public Action<ItemDrop.ItemData> Done;
            /// <summary>0.28.0: the quality the recipe is worked at (above 1 = an upgrade's cost and station level).</summary>
            public int Quality = 1;
            /// <summary>0.28.0: set for work that doesn't make a new item (an upgrade): called when the work at the station
            /// is done, with the ingredients still in the pack. Nothing is used up or made.</summary>
            public Action Worked;
        }

        private CraftPlan m_craft;
        private float m_craftPlanAt;
        private float m_craftStarted = -1f;
        private Container m_craftChest;
        public int Crafted;

        protected bool Crafting => m_craft != null;

        // 0.118.0: a plan that found nothing to make isn't worked out again while nothing it reads has changed (the
        // job's PlanStamp), for up to NothingToMakeFor seconds. A job that returns 0 plans every time, as before.
        private long m_nullStamp;
        private float m_nullAt = -1000f;
        private const float NothingToMakeFor = 30f;
        protected virtual long PlanStamp() => 0L;

        protected void DropCraft(float retryIn)
        {
            if (m_craft != null && m_craft.Station) Claims.Release(V);
            m_craft = null;
            m_craftChest = null;
            m_craftStarted = -1f;
            m_craftPlanAt = Time.time + retryIn;
        }

        /// <summary>
        /// Runs a craft from start to end: plan (every 5 s while there's nothing to make), fetch each ingredient from the
        /// settlement chests, walk to the station, work at it, make the item. True while busy.
        /// </summary>
        protected bool CraftTick(float dt, Func<CraftPlan> plan)
        {
            if (m_craft == null)
            {
                if (Time.time < m_craftPlanAt) return false;
                m_craftPlanAt = Time.time + Perf.Wait(5f); // 0.63.0
                long stamp = PlanStamp();
                if (stamp != 0L && stamp == m_nullStamp && Time.time - m_nullAt < NothingToMakeFor) return false;
                long tp = PerfMeter.Begin();
                m_craft = plan();
                PerfMeter.End(PerfMeter.Slot.Crafting, tp);
                if (m_craft == null) { m_nullStamp = stamp; m_nullAt = Time.time; return false; }
                m_nullStamp = 0L;
                m_craftStarted = -1f;
                Claims.Claim(V, m_craft.Station);
                Progress();
                if (VLog.On) VLog.Job(V, "craft", $"making {CraftUtil.Name(m_craft.Recipe)} at {m_craft.Station.name} ({m_craft.Why})");
            }
            if (!m_craft.Station || !CraftUtil.CanMakeAt(m_craft.Recipe, m_craft.Station, m_craft.Quality)) { DropCraft(5f); return false; }

            // 1. Ingredients into the pack, one kind at a time.
            Piece.Requirement missing = CraftUtil.Missing(m_craft.Recipe, V.Pack, out int more, m_craft.Quality);
            if (missing != null)
            {
                string shared = missing.m_resItem.m_itemData.m_shared.m_name;
                bool Same(ItemDrop.ItemData it) => it.m_shared.m_name == shared;
                Trip t = ChestTrip(dt, ref m_craftChest, Same, $"fetching {Loc.Of(shared)} for {CraftUtil.Name(m_craft.Recipe)}",
                    c =>
                    {
                        ItemDrop.ItemData sample = c.GetInventory().GetAllItems().FirstOrDefault(Same);
                        int took = ChestUtil.Take(c, V.Pack, Same, more);
                        if (took > 0) Supplies.Fetched(V, c, sample); // 0.125.0: for the Bard
                        return took;
                    });
                if (t == Trip.NoChest)
                {
                    if (VLog.On) VLog.Job(V, "craft", $"no {shared} in the chests for {CraftUtil.Name(m_craft.Recipe)}; giving up for now");
                    JobReport.Problem(V, $"no {Loc.Of(shared)} left in the chests for {CraftUtil.Name(m_craft.Recipe)} (someone took it first?); tries again in 30 s"); // 0.41.0
                    DropCraft(30f);
                    return false;
                }
                if (t == Trip.Unreachable) { DropCraft(20f); return false; }
                return true;
            }

            // 2. To the station.
            CraftingStation st = m_craft.Station;
            Go at = GoTo(st, st.transform.position, 2.5f, dt);
            if (at == Go.GaveUp) { DropCraft(20f); return false; }
            if (at != Go.Arrived) return true;

            // 3. Work at it for a few seconds, then make it.
            if (m_craftStarted < 0f) m_craftStarted = Time.time;
            V.m_ai.LookAt(st.transform.position);
            V.SetStatus(m_craft.Worked != null ? $"working on {m_craft.Why}" : $"making {CraftUtil.Name(m_craft.Recipe)}");
            Claims.Claim(V, st);
            if (Time.time - m_craftStarted < LevelPerks.CraftSeconds(V)) return true; // 0.122.0: quicker with level

            if (m_craft.Worked != null)
            {
                Leveling.Work(V, 2f);
                Progress();
                Action worked = m_craft.Worked;
                DropCraft(1f);
                worked();
                return true;
            }

            // 0.122.0, level 10: now and then a craft comes out doubled. Gear doesn't stack, so a piece of gear is made for free
            // instead (the materials stay in the pack): the same worth as a second one, without handing out spare gear.
            bool lucky = UnityEngine.Random.value < LevelPerks.DoubleCraft(V);
            bool stacks = m_craft.Recipe.m_item.m_itemData.m_shared.m_maxStackSize > 1;
            float keep = lucky && !stacks ? 1f : LevelPerks.KeepMaterials(V); // level 15: 15 % of crafts keep back 30 %
            int saved = CraftUtil.Consume(m_craft.Recipe, V.Pack, 1, keep);
            ItemDrop.ItemData made = CraftUtil.Make(m_craft.Recipe, V.VName);
            bool doubled = lucky && stacks;
            if (doubled) made.m_stack = Mathf.Min(made.m_shared.m_maxStackSize, made.m_stack * 2);
            if (VLog.On && (doubled || saved > 0))
                VLog.Job(V, "craft", doubled ? "made double" : keep >= 1f ? "made it without using up the materials" : $"kept back {saved} of the materials");
            if (!V.Pack.AddItem(made))
            {
                // Pack full: drop it at the station rather than lose it.
                ItemDrop.DropItem(made, made.m_stack, st.transform.position + Vector3.up, Quaternion.identity);
            }
            Crafted++;
            WorkLog.Add(V, "c:" + ItemUtil.PrefabName(made), made.m_stack); // 0.33.0
            Leveling.Work(V, 2f); // 0.20.0
            Progress();
            if (VLog.On) VLog.Job(V, "craft", $"made {made.m_stack} {CraftUtil.Name(m_craft.Recipe)}");
            Action<ItemDrop.ItemData> done = m_craft.Done;
            DropCraft(1f);
            done?.Invoke(made);
            return true;
        }
    }
}
