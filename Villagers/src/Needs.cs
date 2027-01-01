using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A worker's four needs, their happiness, and what both do.
    ///
    /// The needs: food (something eaten that hasn't worn off), a drink (today or yesterday; each worker has one a day, a beer
    /// first, then a Tasty mead, from their pack, else a dining table, else a chest, the Tavern's first), a bed of their own,
    /// and pay (nothing owed; always met while DailyWage is 0). Healing, stamina and resistance meads are left for when
    /// they're needed.
    ///
    /// Happiness (0 to 100) drifts toward 20 + 20 for each need met, so a worker with all four met heads for 100 and one
    /// with none heads for 20. It is what makes them productive: at 75 or more their tool swings cost a fifth less
    /// stamina; under 35 they stop for a 30 s break now and then, more often the unhappier they are, and say what's missing.
    /// Skill gain from work depends on the needs themselves: 25% of the usual with none met, up to 125% with all
    /// of those that their settlement's tier expects.
    ///
    /// Runs every 10 s on the game that runs a working villager; kept on the villager (vlg_happy, vlg_drankday, vlg_lastbeer).
    /// Idea from Vikings for Hire's needs and morale; our own code. Cody chose meads as the drink.
    /// </summary>
    internal static class Needs
    {
        internal static readonly int K_Happy = "vlg_happy".GetStableHashCode();
        internal static readonly int K_DrankDay = "vlg_drankday".GetStableHashCode();
        internal static readonly int K_DrinksToday = "vlg_drinks".GetStableHashCode(); // drinks on K_DrankDay (heavy drinkers want two)
        internal static readonly int K_LastBeer = "vlg_lastbeer".GetStableHashCode(); // the last beer they had, by its prefab name
        private const float BeerChange = 2f;
        private static readonly Dictionary<int, float> s_lazyAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, string> s_breakWhy = new Dictionary<int, string>();
        private static readonly Dictionary<int, float> s_breakAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> s_breakUntil = new Dictionary<int, float>();

        public static bool On => VillagerConfig.NeedsOn.Value;

        /// <summary>A finished quest cheers a worker up; runs on the worker's owner.</summary>
        internal const string CheerRpc = "VLG_Cheer";

        internal static void RPC_Cheer(Villager v, float amount)
        {
            if (!On || !v.IsRunHere) return;
            // remembered for a while instead of a one-off jump
            if (amount >= 0f) Mood.Add(v, Mood.Quest, "a quest finished", Mathf.Clamp(amount, 0f, 30f), 2f);
            else Mood.Add(v, Mood.QuestLost, "a quest given up", Mathf.Clamp(amount, -30f, 0f), 1f);
        }

        // ---------- what happiness is made of ----------

        private const float Base = 10f, NeedsWeight = 72f, Extra = 3f;

        // ---------- needs, and which ones each settlement tier expects ----------

        public enum Need { Food, Clothing, Bed, Chest, Drink, Pay, Protection, Music, Religion }
        public static readonly Need[] All = { Need.Food, Need.Clothing, Need.Bed, Need.Chest, Need.Drink, Need.Pay, Need.Protection, Need.Music, Need.Religion };
        private static readonly string[] Word = { "food", "clothes", "a bed", "a chest", "a drink", "pay", "guards", "music", "a priest" };
        private static readonly string[] Good = { "fed", "clothed", "Own bed", "Own chest", "a drink", "paid", "guarded", "music", "Priest, site" };
        /// <summary>The tier from which each need is expected: Camp food, clothes and a bed; Outpost a chest; Homestead a drink and pay; Hamlet guards and music; Settlement a priest.</summary>
        private static readonly int[] From = { Tiers.Camp, Tiers.Camp, Tiers.Camp, Tiers.Outpost, Tiers.Homestead, Tiers.Homestead, Tiers.Hamlet, Tiers.Hamlet, Tiers.Settled };

        public static string NameOf(Need n) => Word[(int)n];
        public static int TierOf(Need n) => From[(int)n];

        /// <summary>With the tech tree, nobody misses what their settlement can't give them yet: the choice each of these waits for.</summary>
        private static string ChoiceOf(Need n) => n == Need.Drink ? "brewer" : n == Need.Protection ? "barracks" : n == Need.Music ? "bard" : n == Need.Religion ? "site" : "";
        public static bool ByTree(Need n) => Tree.On && ChoiceOf(n).Length > 0;

        public static List<Need> Expected(Villager v) => Expected(Tiers.HomeOf(v));

        public static List<Need> Expected(SettlementBanner b)
        {
            int tier = Tiers.Of(b);
            var l = new List<Need>();
            foreach (Need n in All) if (ByTree(n) ? Tree.Has(b, ChoiceOf(n)) : From[(int)n] <= tier) l.Add(n);
            return l;
        }

        public static bool IsMet(Villager v, Need n)
        {
            switch (n)
            {
                case Need.Food: return Fed(v);
                case Need.Clothing: return Clothed(v);
                case Need.Bed: return HasBed(v);
                case Need.Chest: return Houses.ChestOf(v) != null;
                case Need.Drink: return Drank(v);
                case Need.Pay: return PaidUp(v);
                case Need.Protection: return Around(v).Guarded;
                case Need.Music: return Around(v).Music;
                default: return Around(v).Religion;
            }
        }

        /// <summary>Wearing something on body and legs.</summary>
        public static bool Clothed(Villager v) => v.m_humanoid != null && v.m_humanoid.m_chestItem != null && v.m_humanoid.m_legItem != null;

        private class Place { public float Until; public bool Guarded, Music, Religion, NoWatch; }
        private static readonly Dictionary<Vector3Int, Place> s_places = new Dictionary<Vector3Int, Place>();

        /// <summary>Guards, a Bard and a Priest (with a Religious site) at work where they live, looked up every 30 s per settlement.</summary>
        private static Place Around(Villager v)
        {
            Vector3 c = v.Center;
            var key = new Vector3Int(Mathf.RoundToInt(c.x), 0, Mathf.RoundToInt(c.z));
            if (s_places.TryGetValue(key, out Place p) && Time.time < p.Until) return p;
            float r = v.Radius;
            p = new Place
            {
                Until = Time.time + 30f,
                Guarded = Requests.Around(c, r).Any(x => x.CurrentMode == Villager.Mode.Work && x.Holds(Villager.JobType.Guard) && !x.IsDown),
                NoWatch = NightWatch.Missing(c, r),
                Music = BardJob.Present(c, r),
                Religion = PriestJob.Present(c, r) && Settlement.For(c, r).SignOf(RoleSign.Role.ReligiousSite) != null,
            };
            s_places[key] = p;
            return p;
        }
        private static readonly Dictionary<int, KeyValuePair<float, int>> s_comfort = new Dictionary<int, KeyValuePair<float, int>>();

        /// <summary>The comfort round the worker's bed (the game's own count, as for a player resting there), looked up once a minute.</summary>
        public static int Comfort(Villager v)
        {
            Bed bed = Houses.BedOf(v);
            if (bed == null) return 0;
            int id = v.GetInstanceID();
            if (s_comfort.TryGetValue(id, out KeyValuePair<float, int> had) && Time.time < had.Key) return had.Value;
            int c = 0;
            try { c = SE_Rested.CalculateComfortLevel(true, bed.transform.position); }
            catch (System.Exception e) { VLog.Once("comfort", "Villagers: the comfort count failed: " + e.Message); }
            s_comfort[id] = new KeyValuePair<float, int>(Time.time + 60f, c);
            return c;
        }

        /// <summary>Kinds of food the worker has in them now (1 to 3).</summary>
        public static int Variety(Villager v) => v.m_food != null ? v.m_food.Kinds : 0;

        private const float NightBard = 10f;

        /// <summary>
        /// The lasting parts of happiness: a base, each need met, the comfort round their bed (up to +8), food of more than
        /// one kind (+3 for two, +6 for three), proper meals (up to +6; home dishes up to +3), their traits, a job that suits
        /// them. Moods (Mood) come on top.
        /// </summary>
        public static List<KeyValuePair<string, float>> Parts(Villager v)
        {
            var l = new List<KeyValuePair<string, float>>();
            void Add(string what, float n) { if (Mathf.Abs(n) >= 0.5f) l.Add(new KeyValuePair<string, float>(what, n)); }
            Add("settled", Base);
            // the needs this settlement's tier makes them expect share the weight; others met are a small extra
            List<Need> expected = Expected(v);
            float each = NeedsWeight / Mathf.Max(1, expected.Count);
            foreach (Need n in All)
            {
                bool met = IsMet(v, n), exp = expected.Contains(n);
                if (exp) Add(met ? Good[(int)n] : "no " + Word[(int)n], met ? each : 0f);
                else if (met) Add(Good[(int)n] + " (a bonus)", Extra);
            }
            int comfort = Comfort(v);
            Add($"comfort {comfort}", Mathf.Clamp(comfort - 1, 0, 8));
            int kinds = Variety(v);
            Add($"{kinds} food{(kinds == 1 ? "" : "s")}", kinds >= 3 ? 6f : kinds == 2 ? 3f : 0f);
            Add("cooked meals", v.m_food != null ? v.m_food.MealMood : 0f);
            Add("their nature", Traits.HappyBonus(v));
            if (Traits.IsNightBard(v)) Add("Night owl", NightBard);
            else if (v.Shifts.Evening >= 0 && !v.EveningsOff && !v.EveningIsTheirTrade && Routine.Enabled && Tiers.JobOpen((Villager.JobType)v.Shifts.Evening, Tiers.HomeOf(v)))
            {
                // an evening's work is an evening without a pastime: those who like the job don't mind
                if (v.WillEvening(v.Shifts.Evening, out _) == ShiftRules.Will.Keen) Add("Liked evening job", VillagerConfig.PastimeCheer.Value);
                else Add("no evening off", -VillagerConfig.EveningJobPenalty.Value);
            }
            if (Around(v).NoWatch) Add("no night watch", -NightWatch.Penalty);
            return l;
        }

        private static float Target(Villager v)
        {
            float t = 0f;
            foreach (KeyValuePair<string, float> kv in Parts(v)) t += kv.Value;
            return Mathf.Clamp(t + Mood.Sum(v), 0f, 100f);
        }

        internal static void ResetWorld() { s_breakAt.Clear(); s_breakUntil.Clear(); s_lazyAt.Clear(); s_breakWhy.Clear(); s_comfort.Clear(); s_places.Clear(); }

        public static bool Fed(Villager v) => !v.m_food.IsHungry;
        /// <summary>
        /// A drink today or yesterday. Always for a teetotaller; a heavy drinker needs two the same day (yesterday's
        /// two count until today's first).
        /// </summary>
        public static bool Drank(Villager v)
        {
            if (!v.IsValid) return false;
            if (Traits.Has(v, Traits.T.Teetotal)) return true;
            int day = v.Zdo.GetInt(K_DrankDay, -10);
            if (Wages.Today - day > 1) return false;
            return !Traits.Has(v, Traits.T.HeavyDrinker) || v.Zdo.GetInt(K_DrinksToday, 1) >= 2;
        }

        /// <summary>Drinks a day this villager wants.</summary>
        internal static int DrinksWanted(Villager v) => Traits.Has(v, Traits.T.Teetotal) ? 0 : Traits.Has(v, Traits.T.HeavyDrinker) ? 2 : 1;

        private static bool WantsDrink(Villager v)
        {
            int want = DrinksWanted(v);
            if (want <= 0) return false;
            int today = Wages.Today;
            if (v.Zdo.GetInt(K_DrankDay, -10) < today) return true;
            return v.Zdo.GetInt(K_DrinksToday, 1) < want;
        }

        /// <summary>Why the current break, for the status line.</summary>
        public static string BreakWhy(Villager v) => s_breakWhy.TryGetValue(v.GetInstanceID(), out string w) ? w : "taking a break";
        public static bool HasBed(Villager v) => Houses.BedOf(v) != null;
        public static bool PaidUp(Villager v) => Wages.Wage <= 0 || Wages.Owed(v) <= 0;

        /// <summary>How many of the needs their settlement's tier expects are met.</summary>
        public static int Met(Villager v) => Expected(v).Count(n => IsMet(v, n));

        /// <summary>The expected needs not met ("food, a chest"), for messages.</summary>
        public static string Missing(Villager v) => string.Join(", ", Expected(v).Where(n => !IsMet(v, n)).Select(NameOf).ToArray());

        public static float Happiness(Villager v) => v.IsValid ? v.Zdo.GetFloat(K_Happy, 60f) : 60f;

        /// <summary>Skill gain from work: 0.25 with no needs met, up to 1.25 with all that their settlement's tier expects.</summary>
        public static float SkillFactor(Villager v)
        {
            if (!On || !VillagerConfig.NeedsSkillGain.Value || v == null || v.CurrentMode != Villager.Mode.Work) return 1f;
            return 0.25f + Met(v) / (float)Mathf.Max(1, Expected(v).Count);
        }

        /// <summary>Tool swings cost a fifth less stamina for a happy worker.</summary>
        public static float StaminaFactor(Villager v) =>
            On && v.CurrentMode == Villager.Mode.Work && Happiness(v) >= 75f ? 0.8f : 1f;

        /// <summary>From WorkTick: an unhappy worker takes a break now and then. True while on one.</summary>
        public static bool OnBreak(Villager v)
        {
            if (!On || !VillagerConfig.UnhappyBreaks.Value) return false;
            int id = v.GetInstanceID();
            if (s_breakUntil.TryGetValue(id, out float until) && Time.time < until) return true;
            // a lazy worker takes a 30 s idle spell every 3 to 5 minutes, happy or not.
            if (Traits.Has(v, Traits.T.Lazy))
            {
                if (!s_lazyAt.TryGetValue(id, out float lazy)) s_lazyAt[id] = lazy = Time.time + Random.Range(180f, 300f);
                if (Time.time >= lazy)
                {
                    s_lazyAt[id] = Time.time + 30f + Random.Range(180f, 300f);
                    s_breakUntil[id] = Time.time + 30f;
                    s_breakWhy[id] = "taking it easy (lazy)";
                    return true;
                }
            }
            float h = Happiness(v);
            if (h >= 35f) { s_breakAt.Remove(id); return false; }
            float gap = Traits.BreakGapFactor(v); // patient workers stop half as often
            if (!s_breakAt.TryGetValue(id, out float at)) { s_breakAt[id] = Time.time + (60f + h * 4f) * gap; return false; }
            // a friend near on a break: theirs comes now, if it was due within a minute
            if (Time.time < at && !(at - Time.time < 60f && FriendOnBreak(v))) return false;
            float len = 30f * Traits.BreakLengthFactor(v); // hardworking and lazy
            s_breakUntil[id] = Time.time + len;
            s_breakAt[id] = Time.time + len + (60f + h * 4f) * gap; // 1 to 3 minutes of work between breaks
            s_breakWhy[id] = $"taking a break, unhappy (no {Missing(v)})";
            return true;
        }

        private static bool FriendOnBreak(Villager v)
        {
            foreach (Villager f in Bonds.Friends(v))
                if (Vector3.Distance(f.transform.position, v.transform.position) < 20f
                    && s_breakUntil.TryGetValue(f.GetInstanceID(), out float u) && Time.time < u) return true;
            return false;
        }

        /// <summary>Every 10 s on the runner, for a worker with a home.</summary>
        public static void Tick(Villager v)
        {
            if (!On || !v.IsRunHere || v.CurrentMode != Villager.Mode.Work || !v.HasHome) return;
            if (WantsDrink(v)) TryDrink(v); // one a day (none for a teetotaller, two for a heavy drinker)
            float h = Happiness(v);
            float target = Target(v); // needs, comfort, food, traits and moods
            float step = Mathf.Max(0.5f, Mathf.Abs(target - h) * 0.04f);
            if (target < h) step *= Traits.FallFactor(v); // patient and impatient
            float next = Mathf.MoveTowards(h, target, step);
            if (Mathf.Abs(next - h) > 0.05f) v.Zdo.Set(K_Happy, next);
            // too unhappy for a second shift: evenings off till they're better (a Bard plays on, it's their trade)
            v.SetEveningsOff(v.Shifts.Evening >= 0 && !v.EveningIsTheirTrade && ShiftRules.TakesEveningsOff(v.EveningsOff, next));
            Leaving.Tick(v, next);
            Bonds.Tick(v); // friends and rivals
        }

        private static string LastBeer(Villager v) => v.Zdo.GetString(K_LastBeer, "");

        internal static bool IsDrink(ItemDrop.ItemData it) => it != null && EatRules.DrinkRank(ItemUtil.PrefabName(it), "") >= 0;

        /// <summary>Today's drink: from the pack, else one taken from a settlement chest (the Tavern's first).</summary>
        private static void TryDrink(Villager v)
        {
            if (!v.PackReady || v.InCombat) return;
            string last = LastBeer(v);
            int Rank(ItemDrop.ItemData i) => EatRules.DrinkRank(ItemUtil.PrefabName(i), last);
            ItemDrop.ItemData it = v.Pack.GetAllItems().Where(IsDrink).OrderBy(Rank).FirstOrDefault();
            if (it == null)
            {
                Settlement s = Settlement.For(v.Center, v.Radius);
                List<Container> chests = DiningTable.In(s, v.Center, v.Radius); // what the cook set out for them first
                chests.AddRange(s.ChestsIn(RoleSign.Role.Tavern));
                chests.AddRange(s.Chests().Where(c => !chests.Contains(c)));
                foreach (Container c in chests)
                {
                    ItemDrop.ItemData Drink() => c.GetInventory().GetAllItems().Where(i => IsDrink(i) && (DiningTable.Is(c) || StockControl.MayUse(s, i))).OrderBy(Rank).FirstOrDefault();
                    if (Drink() == null || !ChestUtil.Claim(c)) continue;
                    ItemDrop.ItemData there = Drink();
                    if (there == null) continue; // another game had just taken it
                    string prefab = ItemUtil.PrefabName(there);
                    c.GetInventory().RemoveItem(there, 1);
                    Finish(v, prefab, there.m_shared.m_consumeStatusEffect);
                    return;
                }
                return;
            }
            string own = ItemUtil.PrefabName(it);
            StatusEffect se = it.m_shared.m_consumeStatusEffect;
            v.Pack.RemoveOneItem(it);
            Finish(v, own, se);
        }

        private static void Finish(Villager v, string prefab, StatusEffect se)
        {
            if (EatRules.Change(prefab, LastBeer(v))) Mood.Add(v, Mood.Beer, "a change of beer", BeerChange, 1f);
            if (HomeMenu.IsBeer(prefab)) v.Zdo.Set(K_LastBeer, prefab);
            SEMan seman = v.m_humanoid.GetSEMan();
            if (se != null && !seman.HaveStatusEffect(se.NameHash())) seman.AddStatusEffect(se, true);
            int today = Wages.Today;
            v.Zdo.Set(K_DrinksToday, v.Zdo.GetInt(K_DrankDay, -10) == today ? v.Zdo.GetInt(K_DrinksToday, 1) + 1 : 1);
            v.Zdo.Set(K_DrankDay, today);
        }

        /// <summary>Had their drinks on the last day of a time away (CatchUp). They still want today's.</summary>
        internal static void DrankYesterday(Villager v)
        {
            if (!v.IsRunHere || DrinksWanted(v) <= 0 || v.Zdo.GetInt(K_DrankDay, -10) >= Wages.Today - 1) return;
            v.Zdo.Set(K_DrinksToday, DrinksWanted(v));
            v.Zdo.Set(K_DrankDay, Wages.Today - 1);
        }

        public static string Describe(Villager v)
        {
            if (!On) return "";
            int met = Met(v), of = Expected(v).Count;
            string miss = Missing(v);
            return $"Needs met {met} of {of}{(miss.Length > 0 ? $" (no {miss})" : "")}; happiness {Happiness(v):0}";
        }
    }
}
