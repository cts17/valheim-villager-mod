using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The animal keeper (the herder) looks after your tamed animals inside the settlement, or only those
    /// inside pens (pen markers and pen gates, fenced like a field gate's field) when the settlement has any.
    ///
    /// Breeding and butchering, per kind of animal (young ones count with their grown kind):
    /// (HerderMin and HerderMax are the server's numbers. A settlement may set its own for a kind on its Farm: HerdLimits.)
    ///   - fed animals breed as the game has them, up to HerderMax of each kind (the game's own limit is raised to it
    ///     inside settlements);
    ///   - past HerderMax, the herder butchers grown ones until there are HerderMax;
    ///   - between HerderMin and HerderMax, one every few minutes while the chests hold less meat than HerderMeatTarget;
    ///   - never below HerderMin, and only kinds in HerderButcher (not wolves, by default).
    /// Butchering needs a butcher knife (KnifeButcher) in the pack or the chests; the herder takes it out, kills the animal
    /// with one cut, then picks up and stores what it leaves (HerderDrops).
    ///
    /// Feeding: every few seconds they look for hungry tamed animals. For each, they pick a food that animal eats (the
    /// game's own list for it) that the settlement's chests hold the most of, fetch some, walk over and put one down at
    /// its feet for each hungry animal nearby. The animal eats it the way it eats anything you drop, so being fed works
    /// exactly as when you feed it yourself, breeding included.
    /// Collecting: they pick up what the animals leave (KeeperCollect, eggs by default) and store it, but leave eggs
    /// to hatch while there are fewer of that animal than KeeperHatch allows.
    /// They also empty the settlement's beehives and birds' nests (Hives.cs), as gatherers do.
    /// Food they put down is marked so gatherers on this game leave it alone for a minute.
    /// </summary>
    internal class KeeperJob : VillagerJob
    {
        // level 5, meat and hides from butchering only
        protected override float StoreBonusChance(string prefab) => VillagerConfig.HerderDropSet.Contains(prefab) ? LevelPerks.ButcherBonus(V) : 0f;

        public KeeperJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Keeper;


        private Character m_animal;
        private ItemDrop m_food;        // the food prefab chosen for m_animal
        private float m_planAt;
        private bool m_noFoodLastLook;

        // Food put down by a keeper, by instance id, with when it stops being reserved.
        private static readonly Dictionary<int, float> s_feed = new Dictionary<int, float>();

        internal static bool IsFeed(ItemDrop d)
        {
            if (d == null) return false;
            if (!s_feed.TryGetValue(d.GetInstanceID(), out float until)) return false;
            if (Time.time < until) return true;
            s_feed.Remove(d.GetInstanceID());
            return false;
        }

        internal static void ResetWorld()
        {
            s_feed.Clear();
        }

        private static bool IsProduct(string prefab) => VillagerConfig.KeeperCollectSet.Contains(prefab) || VillagerConfig.HerderDropSet.Contains(prefab);
        private bool IsProduct(ItemDrop.ItemData it) => IsProduct(ItemUtil.PrefabName(it)) || HiveGood(ItemUtil.PrefabName(it));

        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Farm, RoleSign.Role.Storehouse };
        protected override bool Busy => m_animal != null || m_cull != null;
        protected override string BusyWith => m_cull ? m_cull.m_name : m_animal ? m_animal.m_name : "an animal";

        protected override void Abandon()
        {
            if (m_animal) Ignore(m_animal, 120f);
            if (m_cull) Ignore(m_cull, 120f);
            m_cull = null;
            m_animal = null;
            m_food = null;
            base.Abandon();
        }

        public override void Tick(float dt)
        {
            if (HandleStore(dt, IsProduct, false)) return;
            if (CullTick(dt)) return; // butchering

            if (m_animal != null && (!m_animal || m_animal.IsDead() || !Hungry(m_animal))) { m_animal = null; m_food = null; Claims.Release(V); }
            if (m_animal == null && Time.time >= m_planAt)
            {
                m_planAt = Time.time + Perf.Wait(4f);
                Plan();
            }
            if (m_animal != null && m_food != null)
            {
                Feed(dt);
                return;
            }

            // What the animals leave (eggs), and for two minutes after a cut, what the butchered one left.
            if (HandlePickup(dt, n => !Full(n) && ((VillagerConfig.KeeperCollectSet.Contains(n) && !LeaveToHatch(n))
                                      || (HiveGood(n) && !Never(n))
                                      || (Time.time - m_lastCut < 120f && VillagerConfig.HerderDropSet.Contains(n))))) return;
            if (HandleHives(dt)) return; // beehives and birds' nests
            if (StoreWhenIdle(dt, IsProduct)) return;
            Idle(Animals().Count == 0 ? (InPens ? "no tamed animals in the pens" : "no tamed animals here")
                : m_noFoodLastLook ? "no food the animals eat in the chests"
                : m_noKnife ? "the animals are fed (needs a butcher knife to butcher)" : "the animals are fed", dt);
        }

        // ---------- which animals ----------

        private bool InPens => AreaMarker.In(AreaMarker.Kind.Pen, V.Center, V.Radius).Count > 0;

        /// <summary>Tamed animals this herder looks after: those in the settlement's pens, or with no pens, the settlement.</summary>
        internal List<Character> Animals() => AnimalsAt(V.Center, V.Radius);

        internal static List<Character> AnimalsAt(Vector3 center, float r)
        {
            List<AreaMarker> pens = AreaMarker.In(AreaMarker.Kind.Pen, center, r);
            var list = new List<Character>();
            List<Nearby.Entry> chars = Nearby.All;
            for (int i = 0; i < chars.Count; i++)
            {
                if (chars[i].Villager) continue;
                Character c = chars[i].C;
                if (!IsTame(c)) continue;
                Vector3 at = chars[i].Pos;
                if (pens.Count > 0 ? pens.Any(m => m.Covers(at)) : Vector3.Distance(at, center) <= r) list.Add(c);
            }
            return list;
        }

        private static bool IsTame(Character c) =>
            c != null && !c.IsPlayer() && !c.IsDead() && c.IsTamed() && c.GetComponent<Villager>() == null && c.GetComponent<Tameable>() != null;

        /// <summary>The kind an animal counts as: a young one counts with what it grows into.</summary>
        internal static string KindOf(Character c)
        {
            Growup g = c.GetComponent<Growup>();
            if (g != null && g.m_grownPrefab != null) return g.m_grownPrefab.name;
            if (g != null && g.m_altGrownPrefabs != null && g.m_altGrownPrefabs.Count > 0 && g.m_altGrownPrefabs[0].m_prefab != null)
                return g.m_altGrownPrefabs[0].m_prefab.name;
            return Utils.GetPrefabName(c.gameObject);
        }

        /// <summary>The tamed animals in a pen, by kind.</summary>
        internal static List<KeyValuePair<string, List<Character>>> InPen(AreaMarker pen) =>
            Character.GetAllCharacters().Where(c => IsTame(c) && pen.Covers(c.transform.position)).GroupBy(KindOf)
                .Select(g => new KeyValuePair<string, List<Character>>(g.Key, g.ToList())).OrderBy(g => g.Key).ToList();

        /// <summary>For a pen's hover text: "Boar 4, Hen 7 (2 young)".</summary>
        internal static string PenSummary(AreaMarker pen)
        {
            var count = new Dictionary<string, int>();
            int young = 0;
            foreach (Character c in Character.GetAllCharacters())
            {
                if (!IsTame(c) || !pen.Covers(c.transform.position)) continue;
                string k = KindOf(c);
                count.TryGetValue(k, out int n);
                count[k] = n + 1;
                if (c.GetComponent<Growup>() != null) young++;
            }
            if (count.Count == 0) return "";
            return string.Join(", ", count.Select(kv => $"{kv.Key} {kv.Value}")) + (young > 0 ? $" ({young} young)" : "");
        }

        // ---------- butchering ----------

        private Character m_cull;
        private float m_cullPlanAt, m_nextMeatCull, m_cutAt, m_lastCut = -999f;
        private bool m_noKnife;
        private static ItemDrop s_knife;

        private static ItemDrop Knife
        {
            get
            {
                if (s_knife == null && ObjectDB.instance != null)
                {
                    GameObject go = ObjectDB.instance.GetItemPrefab("KnifeButcher");
                    s_knife = go ? go.GetComponent<ItemDrop>() : null;
                }
                return s_knife;
            }
        }

        private static bool Butcherable(Character c) => Butcherable(KindOf(c));

        internal static bool Butcherable(string name)
        {
            foreach (string part in VillagerConfig.HerderButcher.Value.Split(new[] { ',', ' ', ';' }, System.StringSplitOptions.RemoveEmptyEntries))
                if (name.StartsWith(part, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private int MeatInChests()
        {
            int n = 0;
            foreach (KeyValuePair<string, int> kv in Settlement.For(V.Center, V.Radius).Stock())
                if (kv.Key.IndexOf("Meat", System.StringComparison.OrdinalIgnoreCase) >= 0 && VillagerConfig.HerderDropSet.Contains(kv.Key)) n += kv.Value;
            return n;
        }

        /// <summary>A grown animal to butcher now, or null: past HerderMax, or for meat between the two.</summary>
        private Character PickCull()
        {
            SettlementBanner home = SettlementBanner.FindAtHome(V.Center);
            bool wantMeat = VillagerConfig.HerderMeatTarget.Value > 0 && Time.time >= m_nextMeatCull && MeatInChests() < VillagerConfig.HerderMeatTarget.Value;
            foreach (IGrouping<string, Character> kind in Animals().Where(Butcherable).GroupBy(KindOf))
            {
                int count = kind.Count();
                HerdLimit keep = HerdLimits.Of(home, kind.Key);
                bool over = count > keep.Max, meat = wantMeat && count > keep.Min;
                if (!over && !meat) continue;
                Character pick = kind.Where(c => c.GetComponent<Growup>() == null && !IsIgnored(c) && !Claims.TakenByOther(V, c))
                    .OrderBy(c => Vector3.Distance(c.transform.position, V.transform.position)).FirstOrDefault();
                if (pick != null) return pick;
            }
            return null;
        }

        private bool CullTick(float dt)
        {
            if (m_cull != null && (!m_cull || m_cull.IsDead())) { m_cull = null; Claims.Release(V); }
            if (m_cull == null)
            {
                if (Time.time < m_cullPlanAt || !TakeSearch()) return false;
                m_cullPlanAt = Time.time + 6f;
                Character c = PickCull();
                if (c == null) return false;
                if (Knife == null) { m_noKnife = true; return false; }
                m_cull = c;
                m_cutAt = 0f;
                Claims.Claim(V, c);
                Progress();
            }

            // The knife: in the pack, else from the chests.
            string knife = Knife.m_itemData.m_shared.m_name;
            ItemDrop.ItemData blade = V.Pack.GetAllItems().FirstOrDefault(it => it.m_shared.m_name == knife);
            if (blade == null)
            {
                if (!FetchFromChests(dt, knife, 1))
                {
                    m_noKnife = true;
                    m_cull = null;
                    Claims.Release(V);
                    m_cullPlanAt = Time.time + 60f;
                }
                return true;
            }
            m_noKnife = false;

            string name = Loc.Of(m_cull.m_name);
            V.SetStatus("butchering " + name);
            Go g = GoTo(m_cull, m_cull.transform.position, 1.8f, dt);
            if (g == Go.GaveUp) { Ignore(m_cull, 60f); m_cull = null; Claims.Release(V); return false; }
            if (g != Go.Arrived) return true;

            if (m_cutAt <= 0f)
            {
                if (!V.m_humanoid.IsItemEquiped(blade)) V.m_humanoid.EquipItem(blade);
                Vector3 to = m_cull.transform.position - V.transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.01f) V.Face(to);
                // only the swing's animation. A real attack with the butcher knife (it hits only tamed animals)
                // could wound or kill the animal next to this one; the cut itself is ours, so it never misses.
                string anim = blade.m_shared.m_attack != null ? blade.m_shared.m_attack.m_attackAnimation : "";
                if (V.m_humanoid.m_zanim != null && !string.IsNullOrEmpty(anim)) V.m_humanoid.m_zanim.SetTrigger(anim);
                m_cutAt = Time.time + 0.45f;
                return true;
            }
            if (Time.time < m_cutAt) return true;

            var hit = new HitData { m_point = m_cull.GetCenterPoint(), m_dir = (m_cull.transform.position - V.transform.position).normalized };
            hit.m_damage.m_damage = m_cull.GetMaxHealth() * 10f + 1000f;
            m_cull.Damage(hit);
            m_lastCut = Time.time;
            Leveling.Work(V, 1f);
            if (VillagerConfig.HerderMeatTarget.Value > 0) m_nextMeatCull = Time.time + 180f;
            m_cull = null;
            Claims.Release(V);
            V.EquipBest(); // the knife goes back in the pack
            return true;
        }


        private static bool Hungry(Character c)
        {
            Tameable t = c ? c.GetComponent<Tameable>() : null;
            return t != null && t.IsHungry();
        }

        private void Plan()
        {
            if (!TakeSearch()) return;
            m_noFoodLastLook = false;
            List<Character> hungry = Animals().Where(c => Hungry(c) && !IsIgnored(c) && !Claims.TakenByOther(V, c))
                .OrderBy(c => Vector3.Distance(c.transform.position, V.transform.position)).ToList();
            foreach (Character c in hungry)
            {
                ItemDrop food = FoodFor(c);
                if (food == null) { m_noFoodLastLook = true; continue; }
                m_animal = c;
                m_food = food;
                Claims.Claim(V, c);
                Progress();
                return;
            }
        }

        /// <summary>A food this animal eats that the keeper carries, else the one the chests hold most of.</summary>
        private ItemDrop FoodFor(Character c)
        {
            MonsterAI ai = c.GetComponent<MonsterAI>();
            if (ai == null || ai.m_consumeItems == null || ai.m_consumeItems.Count == 0) return null;
            ItemDrop carried = ai.m_consumeItems.FirstOrDefault(d => d != null && V.Pack.CountItems(d.m_itemData.m_shared.m_name) > 0);
            if (carried != null) return carried;
            Dictionary<string, int> stock = Settlement.For(V.Center, V.Radius).Stock();
            ItemDrop best = null;
            int most = 0;
            foreach (ItemDrop d in ai.m_consumeItems)
            {
                if (d == null) continue;
                stock.TryGetValue(d.gameObject.name, out int have);
                have = Mathf.Min(have, StockControl.Spare(Here, d.m_itemData.m_shared.m_name)); // the Stock tab's minimum stays
                if (have > most) { most = have; best = d; }
            }
            return best;
        }

        // ---------- feeding ----------

        private void Feed(float dt)
        {
            string shared = m_food.m_itemData.m_shared.m_name;
            int carried = V.Pack.CountItems(shared);
            if (carried <= 0)
            {
                if (!FetchFromChests(dt, shared, Mathf.Max(1, VillagerConfig.KeeperFoodFetch.Value)))
                {
                    Ignore(m_animal, 30f);
                    m_animal = null;
                    m_food = null;
                    Claims.Release(V);
                }
                return;
            }

            V.SetStatus("feeding " + Loc.Of(m_animal.m_name));
            Go g = GoTo(m_animal, m_animal.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { m_animal = null; m_food = null; Claims.Release(V); return; }
            if (g != Go.Arrived) return;

            // One food for each hungry animal of the same kind standing close by.
            Vector3 at = m_animal.transform.position;
            string kind = Utils.GetPrefabName(m_animal.gameObject);
            int want = Animals().Count(c => Hungry(c) && Utils.GetPrefabName(c.gameObject) == kind && Vector3.Distance(c.transform.position, at) < 5f);
            int n = Mathf.Clamp(want, 1, carried);
            ItemDrop.ItemData it = V.Pack.GetAllItems().FirstOrDefault(x => x.m_shared.m_name == shared && !x.m_equipped);
            if (it == null) { m_animal = null; return; }
            Vector3 drop = at + (V.transform.position - at).normalized * 0.6f + Vector3.up * 0.3f;
            for (int i = 0; i < n; i++)
            {
                ItemDrop d = ItemDrop.DropItem(it, 1, drop + Random.insideUnitSphere * 0.3f, Quaternion.identity);
                if (d != null) s_feed[d.GetInstanceID()] = Time.time + 60f;
            }
            V.Pack.RemoveItem(it, n);
            Leveling.Work(V, n);
            Progress();
            Ignore(m_animal, 20f); // give it time to eat before looking at it again
            m_animal = null;
            m_food = null;
            Claims.Release(V);
        }

        // ---------- eggs ----------

        /// <summary>True for an egg whose animal is still under its KeeperHatch number here (leave it to hatch).</summary>
        private bool LeaveToHatch(string prefab)
        {
            if (!VillagerConfig.KeeperHatchRules.TryGetValue(prefab, out KeyValuePair<string[], int> rule)) return false;
            int count = Animals().Count(c => rule.Key.Any(part => KindOf(c).StartsWith(part)));
            int most = HerdLimits.ServerMax; // never past the most of that kind
            foreach (KeyValuePair<string, HerdLimit> own in HerdLimits.Own(SettlementBanner.FindAtHome(V.Center)))
                if (rule.Key.Any(part => own.Key.StartsWith(part))) most = Mathf.Min(most, HerdLimits.Of(SettlementBanner.FindAtHome(V.Center), own.Key).Max);
            return count < Mathf.Min(rule.Value, Mathf.Max(1, most));
        }
    }

    /// <summary>Inside a settlement, tamed animals breed up to HerderMax of their kind (the game's limit is lower).</summary>
    [HarmonyLib.HarmonyPatch(typeof(Procreation), "Procreate")]
    internal static class HerderBreedingPatch
    {
        private static void Prefix(Procreation __instance)
        {
            SettlementBanner home = __instance != null ? SettlementBanner.FindCovering(__instance.transform.position) : null;
            if (home == null) return;
            Character c = __instance.GetComponent<Character>();
            __instance.m_maxCreatures = Mathf.Max(2, HerdLimits.Of(home, c != null ? KeeperJob.KindOf(c) : null).Max);
        }
    }
}
