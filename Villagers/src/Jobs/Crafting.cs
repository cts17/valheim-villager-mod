using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Making things at the game's own crafting stations (cauldron, workbench, forge...) with the game's own recipes.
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
            // every item's recipe is filed in one pass (Fresh); before, each new item walked the whole recipe list.
            return s_recipeFor.TryGetValue(prefab, out Recipe known) ? known : null;
        }

        // the game's recipes looked at once, again when the recipe list changes (another world, a mod adding some).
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
                // a recipe that only upgrades isn't one to make the item new with; it's still the one to upgrade by.
                if (!r || !r.m_enabled || !r.m_item || !r.m_craftingStation || r.m_craftingStation.m_upgrader) continue;
                string name = Prefab(r.m_item);
                if (!s_recipeFor.TryGetValue(name, out Recipe had) || (had.m_noCraftOnlyUpgrade && !r.m_noCraftOnlyUpgrade))
                    s_recipeFor[name] = r;
            }
            return true;
        }

        /// <summary>Every recipe a villager may make an item new with (Makes), looked up once. Don't change the list.</summary>
        public static List<Recipe> Makeable => Fresh() ? s_makeable : new List<Recipe>();

        /// <summary>A recipe a villager may make an item new with: enabled, at an ordinary station, not upgrade-only.</summary>
        public static bool Makes(Recipe r) =>
            r && r.m_enabled && r.m_item && r.m_craftingStation && !r.m_craftingStation.m_upgrader && !r.m_noCraftOnlyUpgrade;

        /// <summary>
        /// An ingredient paid at an ordinary station. Upgrade materials (the game's idols, m_upgraderResource) are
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

        /// <summary>The station level a recipe needs to make (or upgrade to) this quality, as for a player.</summary>
        public static int StationLevel(Recipe r, int quality) => Mathf.Max(1, r.m_minStationLevel) + Mathf.Max(1, quality) - 1;

        public static bool CanMakeAt(Recipe r, CraftingStation st, int quality = 1) =>
            st && !st.m_upgrader && r.m_craftingStation && st.m_name == r.m_craftingStation.m_name && Level(st) >= StationLevel(r, quality) && HasFire(st);

        /// <summary>
        /// A station for this recipe in the settlement: in a building with one of these roles when the settlement has one,
        /// else anywhere in the settlement. Nearest to the given point.
        /// </summary>
        public static CraftingStation StationFor(Settlement s, Recipe r, Vector3 near, params RoleSign.Role[] roles) =>
            StationForQuality(s, r, 1, near, roles);

        /// <summary>The same, for a station that can make the item at this quality (an upgrade needs a higher level).</summary>
        public static CraftingStation StationForQuality(Settlement s, Recipe r, int quality, Vector3 near, params RoleSign.Role[] roles)
        {
            if (r == null || !r.m_craftingStation) return null;
            // from the settlement's station index (renewed each second) instead of every station, its level and the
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

        /// <summary>This settlement isn't used any more (Settlement.Sweep).</summary>
        internal static void Forget(Settlement s) { s_stations.Remove(s); s_counts.Remove(s); }

        // ---------- what the chests hold, read again only when a chest changed ----------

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
        /// <summary>The stamp of the settlement's chests (moves when any chest's contents change).</summary>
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

        /// <summary>How many of an item ($name) the settlement's chests hold, set aside for pickup or not.</summary>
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
            foreach (string kept in StockControl.Minimums(s).Keys) // the Stock tab's minimums aren't there to use
                if (have.TryGetValue(kept, out int free)) have[kept] = Mathf.Min(free, StockControl.Spare(s, kept));
            foreach (ItemDrop.ItemData it in pack.GetAllItems())
            {
                if (it.m_equipped) continue;
                string n = it.m_shared.m_name;
                have.TryGetValue(n, out int x);
                have[n] = x + it.m_stack;
            }
            return have;
        }

        /// <summary>A recipe that takes any one of its ingredients, not all of them (raw fish).</summary>
        public static bool OneOf(Recipe r) => r && r.m_requireOnlyOneIngredient;

        /// <summary>For a OneOf recipe: the ingredient to use of what there is, or null when there's too little of each.</summary>
        public static Piece.Requirement PickOne(Recipe r, Func<string, int> have, int times = 1, int quality = 1)
        {
            Piece.Requirement[] reqs = r.m_resources;
            var need = new int[reqs.Length];
            var held = new int[reqs.Length];
            for (int i = 0; i < reqs.Length; i++)
            {
                if (!Paid(reqs[i])) continue;
                need[i] = reqs[i].GetAmount(quality) * times;
                held[i] = have(reqs[i].m_resItem.m_itemData.m_shared.m_name);
            }
            int at = OneOfRules.Pick(need, held);
            return at < 0 ? null : reqs[at];
        }

        public static Piece.Requirement PickOne(Recipe r, Dictionary<string, int> have, int times = 1, int quality = 1) =>
            PickOne(r, n => have.TryGetValue(n, out int x) ? x : 0, times, quality);

        /// <summary>The ingredient a OneOf recipe uses from the pack: the one that was fetched, else any there's enough of.</summary>
        private static Piece.Requirement InPack(Recipe r, Inventory pack, int quality, Piece.Requirement picked) =>
            picked != null && pack.CountItems(picked.m_resItem.m_itemData.m_shared.m_name) >= picked.GetAmount(quality)
                ? picked : PickOne(r, n => pack.CountItems(n), 1, quality);

        /// <summary>
        /// Works a OneOf recipe from the pack, as Consume does for the others: takes one ingredient out, all of the same
        /// quality where there's enough, and says how many come out. 0 when the pack has none of them.
        /// </summary>
        public static int ConsumeOne(Recipe r, Inventory pack, Piece.Requirement picked, int quality = 1, float keep = 0f)
        {
            Piece.Requirement req = InPack(r, pack, quality, picked);
            if (req == null) return 0;
            ItemDrop.ItemData.SharedData sh = req.m_resItem.m_itemData.m_shared;
            int need = req.GetAmount(quality), of = -1;
            for (int q = 1; q <= sh.m_maxQuality && of < 0; q++) if (pack.CountItems(sh.m_name, q) >= need) of = q;
            int kept = keep >= 1f ? need : need > 1 && keep > 0f ? Mathf.Clamp(Mathf.RoundToInt(need * keep), 1, need - 1) : 0;
            if (need > kept) pack.RemoveItem(sh.m_name, need - kept, of);
            return OneOfRules.Made(r.m_amount, of, r.m_qualityResultAmountMultiplier, req.m_extraAmountOnlyOneIngredient);
        }

        public static bool Affordable(Recipe r, Dictionary<string, int> have, int times = 1, int quality = 1)
        {
            if (OneOf(r)) return PickOne(r, have, times, quality) != null;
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

        /// <summary>
        /// The first ingredient the pack is short of: its $name and how many more are needed. Null when it has everything.
        /// For a OneOf recipe that's the picked ingredient (else its first), unless the pack has enough of any of them.
        /// </summary>
        public static Piece.Requirement Missing(Recipe r, Inventory pack, out int more, int quality = 1, Piece.Requirement picked = null)
        {
            more = 0;
            if (OneOf(r))
            {
                if (InPack(r, pack, quality, picked) != null) return null;
                Piece.Requirement one = picked ?? r.m_resources.FirstOrDefault(q => Paid(q) && q.GetAmount(quality) > 0);
                if (one != null) more = one.GetAmount(quality) - pack.CountItems(one.m_resItem.m_itemData.m_shared.m_name);
                return one;
            }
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
        /// Takes a recipe's materials out of the pack. Keep is the share held back, for crafters' level perks.
        /// 1 keeps everything (a free craft). Below 1 each material keeps that share, the part of an item left over kept
        /// by chance (30 % of 2 keeps 1 six times in ten), and at least one item and never all are kept, so small recipes
        /// save something too. Returns how many items were kept back.
        /// </summary>
        public static int Consume(Recipe r, Inventory pack, int quality = 1, float keep = 0f)
        {
            if (OneOf(r)) { ConsumeOne(r, pack, null, quality, keep); return 0; }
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
            // the item as the game's item list has it, looked up by name as when a player crafts. A recipe can point at
            // another copy of it, which other mods' stack sizes never reach.
            GameObject listed = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(r.m_item.gameObject.name) : null;
            ItemDrop item = listed ? listed.GetComponent<ItemDrop>() : null;
            if (item == null) item = r.m_item;
            ItemDrop.ItemData it = item.m_itemData.Clone();
            it.m_dropPrefab = item.gameObject;
            it.m_quality = 1;
            it.m_stack = Mathf.Max(1, r.m_amount);
            it.m_durability = it.GetMaxDurability();
            it.m_crafterName = maker;
            return it;
        }

        /// <summary>What a recipe is short of, as "Honey 0/3, Barley 2/4" (up to three), or "" when it has everything.</summary>
        public static string ShortText(Recipe r, Dictionary<string, int> have, int times = 1, int quality = 1, Settlement s = null)
        {
            var parts = new List<string>();
            if (OneOf(r))
            {
                foreach (Piece.Requirement req in r.m_resources)
                {
                    if (!Paid(req) || req.GetAmount(quality) <= 0) continue;
                    int need = req.GetAmount(quality) * times;
                    parts.Add((need > 1 ? need + " " : "") + Loc.Of(req.m_resItem.m_itemData.m_shared.m_name));
                }
                int others = parts.Count - 3;
                return "any one of " + string.Join(", ", parts.Take(3)) + (others > 0 ? $" or {others} others" : "");
            }
            foreach (Piece.Requirement req in r.m_resources)
            {
                if (!Paid(req)) continue;
                int need = req.GetAmount(quality) * times;
                if (need <= 0) continue;
                string n = req.m_resItem.m_itemData.m_shared.m_name;
                have.TryGetValue(n, out int x);
                if (x < need && parts.Count < 3) parts.Add($"{Loc.Of(n)} {x}/{need}" + (s != null && StockControl.MinOf(s, n) > 0 && InChests(s, n) > 0 ? " (the rest is kept in stock)" : ""));
            }
            return string.Join(", ", parts);
        }

        /// <summary>The station a recipe needs, as "a Cauldron (level 2)".</summary>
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
            /// <summary>It's for someone: Done marks or carries the item itself, so it needs a stack of its own in the pack.</summary>
            public bool ForSomeone;
            /// <summary>For a recipe that takes any one of its ingredients: the one to fetch (CraftTick picks it).</summary>
            public Piece.Requirement Pick;
            /// <summary>Made in the hands, wherever they stand: there's no station.</summary>
            public bool ByHand;
            /// <summary>The quality the recipe is worked at (above 1 = an upgrade's cost and station level).</summary>
            public int Quality = 1;
            /// <summary>Set for work that doesn't make a new item (an upgrade): called when the work at the station
            /// is done, with the ingredients still in the pack. Nothing is used up or made.</summary>
            public Action Worked;
        }

        private CraftPlan m_craft;
        private float m_craftPlanAt;
        private float m_craftStarted = -1f;
        private Container m_craftChest;

        protected bool Crafting => m_craft != null;

        // a plan that found nothing to make isn't worked out again while nothing it reads has changed (the
        // job's PlanStamp), for up to NothingToMakeFor seconds. A job that returns 0 plans every time, as before.
        private long m_nullStamp;
        private float m_nullAt = -1000f;
        private const float NothingToMakeFor = 30f;
        protected virtual long PlanStamp() => 0L;

        protected void DropCraft(float retryIn)
        {
            if (m_craft != null && m_craft.Station) Claims.Release(V);
            m_craft = null;
            V.HandsOff();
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
                m_craftPlanAt = Time.time + Perf.Wait(5f);
                long stamp = PlanStamp();
                if (stamp != 0L && stamp == m_nullStamp && Time.time - m_nullAt < NothingToMakeFor) return false;
                m_craft = plan();
                if (m_craft == null) { m_nullStamp = stamp; m_nullAt = Time.time; return false; }
                m_nullStamp = 0L;
                m_craftStarted = -1f;
                if (CraftUtil.OneOf(m_craft.Recipe)) m_craft.Pick = CraftUtil.PickOne(m_craft.Recipe, AllInReach(), 1, m_craft.Quality);
                if (!m_craft.ByHand) Claims.Claim(V, m_craft.Station);
                Progress();
            }
            if (!m_craft.ByHand && (!m_craft.Station || !CraftUtil.CanMakeAt(m_craft.Recipe, m_craft.Station, m_craft.Quality))) { DropCraft(5f); return false; }

            // 1. Ingredients into the pack, one kind at a time.
            Piece.Requirement missing = CraftUtil.Missing(m_craft.Recipe, V.Pack, out int more, m_craft.Quality, m_craft.Pick);
            if (missing != null)
            {
                string shared = missing.m_resItem.m_itemData.m_shared.m_name;
                bool Same(ItemDrop.ItemData it) => it.m_shared.m_name == shared;
                Trip t = ChestTrip(dt, ref m_craftChest, Same, $"fetching {Loc.Of(shared)} for {CraftUtil.Name(m_craft.Recipe)}",
                    c =>
                    {
                        ItemDrop.ItemData sample = c.GetInventory().GetAllItems().FirstOrDefault(Same);
                        int took = TakeGoods(c, Same, more);
                        if (took > 0) Supplies.Fetched(V, c, sample); // for the Bard
                        return took;
                    });
                if (t == Trip.NoChest)
                {
                    JobReport.Problem(V, $"no {Loc.Of(shared)} left in the chests for {CraftUtil.Name(m_craft.Recipe)} (someone took it first?); tries again in 30 s");
                    DropCraft(30f);
                    return false;
                }
                if (t == Trip.Unreachable) { DropCraft(20f); return false; }
                return true;
            }

            // 2. To the station.
            CraftingStation st = m_craft.Station;
            if (st)
            {
                Go at = GoTo(st, st.transform.position, 2.5f, dt);
                if (at == Go.GaveUp) { DropCraft(20f); return false; }
                if (at != Go.Arrived) return true;
            }
            else V.StopMoving();

            // 3. Work at it for a few seconds, then make it.
            if (m_craftStarted < 0f) m_craftStarted = Time.time;
            if (st) { V.m_ai.LookAt(st.transform.position); V.WorkAt(st); }
            V.SetStatus(m_craft.Worked != null ? $"working on {m_craft.Why}" : $"making {CraftUtil.Name(m_craft.Recipe)}");
            if (st) Claims.Claim(V, st);
            if (Time.time - m_craftStarted < LevelPerks.CraftSeconds(V)) return true; // quicker with level

            if (m_craft.Worked != null)
            {
                Leveling.Work(V, 2f);
                Progress();
                Action worked = m_craft.Worked;
                DropCraft(1f);
                worked();
                return true;
            }

            // level 10: now and then a craft comes out doubled. Gear doesn't stack, so a piece of gear is made for free
            // instead (the materials stay in the pack): the same worth as a second one, without handing out spare gear.
            bool lucky = UnityEngine.Random.value < LevelPerks.DoubleCraft(V);
            bool stacks = m_craft.Recipe.m_item.m_itemData.m_shared.m_maxStackSize > 1;
            float keep = lucky && !stacks ? 1f : LevelPerks.KeepMaterials(V); // level 15: 15 % of crafts keep back 30 %
            ItemDrop.ItemData made = CraftUtil.Make(m_craft.Recipe, V.VName);
            if (CraftUtil.OneOf(m_craft.Recipe))
                made.m_stack = Mathf.Clamp(CraftUtil.ConsumeOne(m_craft.Recipe, V.Pack, m_craft.Pick, 1, keep), 1, Mathf.Max(1, made.m_shared.m_maxStackSize));
            else CraftUtil.Consume(m_craft.Recipe, V.Pack, 1, keep);
            bool doubled = lucky && stacks;
            if (doubled) made.m_stack = Mathf.Min(made.m_shared.m_maxStackSize, made.m_stack * 2);
            int batch = made.m_stack;
            Action<ItemDrop.ItemData> done = m_craft.Done;
            bool forSomeone = m_craft.ForSomeone;
            bool inPack = ItemUtil.AddWhole(V.Pack, made);
            if (!inPack)
            {
                // Pack full: drop it here rather than lose it.
                ItemDrop.DropItem(made, made.m_stack, (st ? st.transform : V.transform).position + Vector3.up, Quaternion.identity);
            }
            WorkLog.Add(V, "c:" + ItemUtil.PrefabName(made), batch);
            Leveling.Work(V, 2f);
            Progress();
            // something made for someone has to be in the pack, and not merged into a stack of the crafter's own. Without
            // that nothing got delivered, and the same batch was made again and again until the materials ran out.
            if (done != null && !(inPack && (!forSomeone || OwnStack(V.Pack, made, batch))))
            {
                JobReport.Problem(V, $"no free slot in the pack for the {Loc.Of(made.m_shared.m_name)} just made (makes nothing for 60 s)");
                DropCraft(60f);
                GoodsDone();
                return true;
            }
            DropCraft(1f);
            GoodsDone();
            done?.Invoke(made);
            return true;
        }
    }
}
