using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Three food slots like a player's. Each slot adds max health and healing until it runs out. A worker eats three foods
    /// a day (EatRules): each lasts a whole day, home dishes a day and a half.
    /// Also stamina (base plus each food's stamina; running and tool swings use it), being rested after a night
    /// in bed (faster stamina and health regen), and meads picked by need.
    /// Runs only on the client that simulates the villager; everything is saved to the villager's ZDO.
    /// </summary>
    internal class VillagerFood
    {
        private class Slot
        {
            public string Item;     // prefab name
            public string Display;  // localized name
            public float Time, Burn, Health, Regen, Stamina;
        }

        private static readonly int K_Food = "vlg_food".GetStableHashCode();
        private static readonly int K_Stamina = "vlg_stam".GetStableHashCode();
        private static readonly int K_RestedUntil = "vlg_rested_until".GetStableHashCode(); // ZNet time in ticks
        // a companion's share of your Rested bonus (0 = their own rest, from a night in bed)
        private static readonly int K_RestStamina = "vlg_rest_stam".GetStableHashCode(), K_RestHealth = "vlg_rest_hp".GetStableHashCode(),
                                    K_RestEitr = "vlg_rest_eitr".GetStableHashCode(), K_RestLearn = "vlg_rest_learn".GetStableHashCode();
        private const int MaxSlots = 3;

        private readonly Villager m_v;
        private List<Slot> m_slots;
        private float m_regenTimer;
        private float m_calm;            // seconds out of combat since the last of its healing
        private float m_meadTimer;
        private float m_saveTimer;
        private float m_stamina = -1f;   // -1 = not read from the ZDO yet
        private float m_lastStaminaUse;
        private float m_eitr = -1f;      // eitr from food, for mages (not saved: it refills quickly)
        private float m_lastEitrUse;
        private static readonly Dictionary<string, float> s_foodEitr = new Dictionary<string, float>();
        private bool m_winded;           // ran out: walks until stamina is back to 75%

        public VillagerFood(Villager v) { m_v = v; }

        public void ForgetCache() { m_slots = null; m_stamina = -1f; }

        public bool IsHungry => Load().Count == 0;
        public int SlotCount => Load().Count;
        /// <summary>They eat only from the dining tables now (TableMeals), looked at once a second.</summary>
        public bool TableOnly { get { LookAtTables(); return m_tableOnly; } }

        /// <summary>They work where there's a dining table: they eat what's set out on it, and only the cook may eat from the chests.</summary>
        public bool HasTable { get { LookAtTables(); return m_hasTable; } }

        private void LookAtTables()
        {
            if (UnityEngine.Time.time < m_tablesAt) return;
            m_tablesAt = UnityEngine.Time.time + 1f;
            m_tableOnly = TableMeals.For(m_v);
            m_hasTable = m_tableOnly || (Works && m_v.IsValid && m_v.HasHome && DiningTable.Any(Settlement.For(m_v.Center, m_v.Radius), m_v.Center, m_v.Radius));
        }
        private bool m_tableOnly, m_hasTable;
        private float m_tablesAt;

        /// <summary>The settlement's cook (MealRules.IsCook), looked at every 5 s.</summary>
        public bool IsCook
        {
            get
            {
                if (UnityEngine.Time.time < m_cookAt) return m_cook;
                m_cookAt = UnityEngine.Time.time + 5f;
                bool helps = m_v.HelpNow == (int)Villager.JobType.Cook;
                return m_cook = MealRules.IsCook(m_v.MainJob == Villager.JobType.Cook, m_v.OnDuty(Villager.JobType.Cook), helps, helps && OtherCook());
            }
        }
        private bool m_cook;
        private float m_cookAt;

        private bool OtherCook()
        {
            foreach (Villager o in Villager.Instances)
                if (o && o != m_v && o.IsValid && o.CurrentMode == Villager.Mode.Work && o.Holds(Villager.JobType.Cook)
                    && Vector3.Distance(o.Center, m_v.Center) < 1f) return true;
            return false;
        }

        /// <summary>Food in their pack they'd eat now.</summary>
        public bool MayEatFromPack(ItemDrop.ItemData it) =>
            ItemUtil.IsFood(it) && MealRules.FromPack(TableOnly, TableOnly && QuickSlots.Has(m_v, it));

        /// <summary>A worker: a food lasts them a day, and one kind of home dish will do for all three slots.</summary>
        private bool Works => m_v.CurrentMode == Villager.Mode.Work;

        /// <summary>This food could go in a slot now, as far as what's in the others goes.</summary>
        public bool Fits(string prefab) => Fits(Load(), prefab);

        private bool Fits(List<Slot> slots, string prefab) => EatRules.FitsSlot(slots.Count(s => s.Item == prefab), Works, HomeMenu.IsDish(prefab));

        /// <summary>How many kinds of food they have in them.</summary>
        public int Kinds => Load().Select(s => s.Item).Distinct().Count();

        /// <summary>What their food does for their mood, besides how many kinds there are.</summary>
        public float MealMood => EatRules.MealMood(Load().Select(s => HomeFoods.KindOf(s.Item)));

        /// <summary>Workers eat home dishes first and leave the rest for those who fight: guards and companions take the best there is.</summary>
        public bool HomeFirst(ItemDrop.ItemData it) => Works && HomeFoods.IsDish(it) && !m_v.Holds(Villager.JobType.Guard);

        private Slot Eaten(ItemDrop.ItemData food)
        {
            string prefab = ItemUtil.PrefabName(food);
            ItemDrop.ItemData.SharedData sh = food.m_shared;
            float lasts = EatRules.Lasts(sh.m_foodBurnTime, Works, HomeMenu.IsDish(prefab));
            return new Slot { Item = prefab, Display = Loc.Of(sh.m_name), Burn = lasts, Time = lasts, Health = sh.m_food, Regen = sh.m_foodRegen, Stamina = sh.m_foodStamina };
        }

        public void Tick(float dt)
        {
            List<Slot> slots = Load();
            bool changed = false;
            float burnScale = Mathf.Max(0.01f, VillagerConfig.FoodDurationMultiplier.Value) / Traits.FoodBurnFactor(m_v); // light eater, glutton

            for (int i = slots.Count - 1; i >= 0; i--)
            {
                slots[i].Time -= dt / burnScale;
                if (slots[i].Time <= 0f) { slots.RemoveAt(i); changed = true; }
            }

            changed |= TryEat(slots);

            Humanoid h = m_v.m_humanoid;
            float max = (VillagerConfig.BaseHealth.Value + slots.Sum(s => s.Health) * VillagerConfig.FoodHealthMultiplier.Value
                         + EpicLootEffects.Health(m_v)) // Epic Loot's Increase Health, as on a player's base health
                        * Traits.HealthFactor(m_v); // tough and frail
            if (Mathf.Abs(h.GetMaxHealth() - max) > 0.5f) h.SetMaxHealth(max);

            m_regenTimer += dt;
            if (m_regenTimer >= 10f)
            {
                m_regenTimer = 0f;
                float regen = EpicLootEffects.Regen(m_v, slots.Sum(s => s.Regen) * VillagerConfig.RegenMultiplier.Value); // Epic Loot's regen
                regen *= RestFactor(K_RestHealth, 1.25f) * Winter.Heals(m_v);
                if (regen > 0f && h.GetHealth() < max && !m_v.IsDown) h.Heal(regen, true); // no healing while knocked out
            }

            // out of combat: a share of their health for every 10 seconds of it, whatever food, rest and gear give besides
            if (m_v.InCombat || m_v.IsDown) m_calm = 0f;
            else if ((m_calm += dt) >= 10f)
            {
                m_calm = 0f;
                float calm = max * Mathf.Clamp01(VillagerConfig.CalmRegen.Value) * Winter.Heals(m_v);
                if (calm > 0f && h.GetHealth() < max) h.Heal(calm, true);
            }

            RegenStamina(dt);
            RegenEitr(dt);

            m_meadTimer += dt;
            if (m_meadTimer >= 2f)
            {
                m_meadTimer = 0f;
                TryDrinkMead();
            }

            m_saveTimer += dt;
            if (changed || m_saveTimer >= 30f) // each save goes out to every player (eating still saves at once)
            {
                m_saveTimer = 0f;
                Save(slots);
            }
        }

        /// <summary>Eats this now (a feast's portion, or a meal at the dining table): a slot of its own, the weakest one making way when all are full.</summary>
        public void EatNow(ItemDrop.ItemData food)
        {
            if (food == null || food.m_shared.m_food <= 0f) return;
            List<Slot> slots = Load();
            string prefab = ItemUtil.PrefabName(food);
            if (!Fits(slots, prefab)) slots.Remove(slots.Where(s => s.Item == prefab).OrderBy(s => s.Time).First());
            if (slots.Count >= MaxSlots) slots.Remove(slots.OrderBy(s => s.Health * (s.Time / Mathf.Max(1f, s.Burn))).First());
            slots.Add(Eaten(food));
            Save(slots);
        }

        private bool TryEat(List<Slot> slots)
        {
            if (!m_v.PackReady) return false; // the pack is open or not loaded: wait, don't eat from a stand-in
            Inventory inv = m_v.Pack;
            bool ate = false;

            // Top up a slot that is nearly gone with the same food, like a player can.
            foreach (Slot s in slots)
            {
                if (!EatRules.TopUp(s.Time, s.Burn, Works)) continue;
                ItemDrop.ItemData same = inv.GetAllItems().FirstOrDefault(it => ItemUtil.PrefabName(it) == s.Item && MayEatFromPack(it));
                if (same == null) continue;
                inv.RemoveOneItem(same);
                WorkLog.Add(m_v, "e:" + s.Item, 1);
                s.Time = s.Burn;
                ate = true;
            }

            while (slots.Count < MaxSlots)
            {
                ItemDrop.ItemData best = inv.GetAllItems()
                    .Where(it => MayEatFromPack(it) && !Feasts.IsFeast(it) && Fits(slots, ItemUtil.PrefabName(it)))
                    .OrderByDescending(it => QuickSlots.Has(m_v, it)) // what you put in a quick slot first
                    .ThenByDescending(HomeFirst)
                    .ThenByDescending(it => it.m_shared.m_food)
                    .FirstOrDefault();
                if (best == null) break;

                slots.Add(Eaten(best));
                WorkLog.Add(m_v, "e:" + ItemUtil.PrefabName(best), 1);
                inv.RemoveOneItem(best);
                ate = true;
            }
            return ate;
        }

        // ---------- stamina and rest ----------

        private static bool StaminaOn => VillagerConfig.Stamina.Value;
        // ---------- eitr ----------

        /// <summary>Eitr from the foods eaten, like a player's. A mage casts only while it has some.</summary>
        public float MaxEitr => Load().Sum(x => FoodEitr(x.Item));

        public float Eitr
        {
            get
            {
                if (m_eitr < 0f) m_eitr = MaxEitr;
                return Mathf.Min(m_eitr, MaxEitr);
            }
        }

        public bool UseEitr(float amount)
        {
            if (amount <= 0f) return true;
            if (Eitr < amount) return false;
            m_eitr = Eitr - amount;
            m_lastEitrUse = UnityEngine.Time.time;
            return true;
        }

        private void RegenEitr(float dt)
        {
            float max = MaxEitr;
            if (max <= 0f) { m_eitr = 0f; return; }
            if (UnityEngine.Time.time - m_lastEitrUse < 1f) return;
            m_eitr = Mathf.Min(max, Eitr + VillagerConfig.EitrRegen.Value * RestFactor(K_RestEitr, 1f) * dt);
        }

        private static float FoodEitr(string prefab)
        {
            if (string.IsNullOrEmpty(prefab)) return 0f;
            if (s_foodEitr.TryGetValue(prefab, out float e)) return e;
            e = 0f;
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            if (d != null) e = d.m_itemData.m_shared.m_foodEitr;
            if (ObjectDB.instance != null) s_foodEitr[prefab] = e;
            return e;
        }

        public float MaxStamina => VillagerConfig.BaseStamina.Value + Load().Sum(x => x.Stamina);

        public float Stamina
        {
            get
            {
                KeepFresh();
                if (m_stamina < 0f) m_stamina = m_v.IsValid ? m_v.Zdo.GetFloat(K_Stamina, MaxStamina) : MaxStamina;
                return m_stamina;
            }
        }

        /// <summary>Takes stamina for a tool swing. False when too tired (the worker waits a moment).</summary>
        public bool UseStamina(float amount)
        {
            if (!StaminaOn) return true;
            if (Stamina < amount) { m_winded = true; return false; }
            m_stamina -= amount;
            m_lastStaminaUse = UnityEngine.Time.time;
            return true;
        }

        /// <summary>Stamina given back (a level 5 villager's block), up to the most they can have.</summary>
        public void AddStamina(float amount)
        {
            if (!StaminaOn || amount <= 0f) return;
            m_stamina = Mathf.Min(MaxStamina, Stamina + amount);
        }

        /// <summary>Eitr poured in by an Apothecary, up to the most they can have.</summary>
        public void AddEitr(float amount)
        {
            if (amount <= 0f) return;
            m_eitr = Mathf.Min(MaxEitr, Eitr + amount);
        }

        /// <summary>Called by the mover each frame it wants to run. Running uses stamina; a winded villager walks.</summary>
        public bool CanRun(float dt)
        {
            if (!StaminaOn) return true;
            if (CatchUpSprint.On(m_v)) return true; // catching up costs no stamina
            if (VillagerConfig.FollowerFreeRunning.Value && m_v.CurrentMode == Villager.Mode.Follow) { m_winded = false; return true; }
            if (m_winded && Stamina < MaxStamina * 0.75f) return false;
            m_winded = false;
            float cost = VillagerConfig.RunStaminaPerSecond.Value * dt;
            if (Stamina < cost + 1f) { m_winded = true; return false; }
            m_stamina -= cost;
            m_lastStaminaUse = UnityEngine.Time.time;
            return true;
        }

        private void RegenStamina(float dt)
        {
            if (!StaminaOn) return;
            float max = MaxStamina;
            if (UnityEngine.Time.time - m_lastStaminaUse < 1f) { m_stamina = Mathf.Min(Stamina, max); return; }
            float rate = VillagerConfig.StaminaRegen.Value * RestFactor(K_RestStamina, 1.5f);
            m_stamina = Mathf.Min(max, Stamina + rate * dt);
        }

        public bool Rested => m_v.IsValid && ZNet.instance != null && m_v.Zdo.GetLong(K_RestedUntil, 0L) > ZNet.instance.GetTime().Ticks;

        /// <summary>After a night in bed: rested for RestedMinutes of game time.</summary>
        public void MakeRested()
        {
            if (!m_v.IsRunHere || ZNet.instance == null) return;
            long until = ZNet.instance.GetTime().AddSeconds(VillagerConfig.RestedMinutes.Value * 60f).Ticks;
            m_v.Zdo.Set(K_RestedUntil, until);
            m_v.Zdo.Set(K_RestStamina, 0f);
            m_v.Zdo.Set(K_RestHealth, 0f);
            m_v.Zdo.Set(K_RestEitr, 0f);
            m_v.Zdo.Set(K_RestLearn, 0f);
        }

        /// <summary>Your own Rested bonus, for the time you have left (SharedRest).</summary>
        internal void ShareRest(float seconds, float stamina, float health, float eitr, float learn)
        {
            if (!m_v.IsRunHere || ZNet.instance == null || seconds <= 0f) return;
            m_v.Zdo.Set(K_RestedUntil, ZNet.instance.GetTime().AddSeconds(seconds).Ticks);
            m_v.Zdo.Set(K_RestStamina, Mathf.Clamp(stamina, 0.1f, 10f));
            m_v.Zdo.Set(K_RestHealth, Mathf.Clamp(health, 0.1f, 10f));
            m_v.Zdo.Set(K_RestEitr, Mathf.Clamp(eitr, 0.1f, 10f));
            m_v.Zdo.Set(K_RestLearn, Mathf.Clamp(learn, 0.1f, 10f));
        }

        /// <summary>While rested: what you shared, or else what their own rest gives. 1 when not rested.</summary>
        private float RestFactor(int key, float own)
        {
            if (!Rested) return 1f;
            float shared = m_v.Zdo.GetFloat(key, 0f);
            return shared > 0f ? shared : own;
        }

        /// <summary>Experience from work and fights, times this (your Rested bonus speeds up learning).</summary>
        internal float RestLearning => RestFactor(K_RestLearn, 1f);

        private int RestMinutesLeft => ZNet.instance == null ? 0
            : Mathf.CeilToInt((m_v.Zdo.GetLong(K_RestedUntil, 0L) - ZNet.instance.GetTime().Ticks) / (float)System.TimeSpan.TicksPerMinute);

        // ---------- meads by need ----------

        private static readonly Dictionary<string, FieldInfo> s_fields = new Dictionary<string, FieldInfo>();

        /// <summary>Reads a float field of a status effect by name, so a field missing in some game version can't break the mod.</summary>
        private static float Field(object o, string name, float fallback)
        {
            if (o == null) return fallback;
            string key = o.GetType().FullName + "." + name;
            if (!s_fields.TryGetValue(key, out FieldInfo f)) s_fields[key] = f = AccessTools.Field(o.GetType(), name);
            if (f == null) return fallback;
            object val = f.GetValue(o);
            return val is float x ? x : fallback;
        }

        internal static bool Heals(SE_Stats se) => Field(se, "m_healthOverTime", 0f) > 0f || Field(se, "m_healthUpFront", 0f) > 0f;
        /// <summary>All the health a mead gives, up front and over time.</summary>
        internal static float HealthGiven(SE_Stats se) => Field(se, "m_healthUpFront", 0f) + Field(se, "m_healthOverTime", 0f);
        /// <summary>All the stamina (or eitr) a mead gives, up front and over time.</summary>
        internal static float Restores(SE_Stats se, bool eitr) => eitr
            ? Field(se, "m_eitrUpFront", 0f) + Field(se, "m_eitrOverTime", 0f)
            : Field(se, "m_staminaUpFront", 0f) + Field(se, "m_staminaOverTime", 0f);
        private static bool RestoresStamina(SE_Stats se) => Field(se, "m_staminaOverTime", 0f) > 0f || Field(se, "m_staminaUpFront", 0f) > 0f;
        private static bool BoostsAttack(SE_Stats se) => Field(se, "m_damageModifier", 1f) > 1.01f;

        internal static bool Resists(SE_Stats se, HitData.DamageType type)
        {
            if (se.m_mods == null) return false;
            foreach (HitData.DamageModPair m in se.m_mods)
            {
                if (m.m_type != type) continue;
                if (m.m_modifier == HitData.DamageModifier.Resistant || m.m_modifier == HitData.DamageModifier.VeryResistant
                    || m.m_modifier == HitData.DamageModifier.Immune) return true;
            }
            return false;
        }

        /// <summary>
        /// Every 2 s: drinks the mead that fits what is going on, reading what each mead does from the mead itself.
        /// Healing when hurt, a resistance mead against the element it was just hurt by (or, in a fight, the element its
        /// enemy's kind hurt a villager with before), an attack mead in a fight, stamina when nearly out (at work or in a
        /// fight), and eitr for a mage in a fight. Never two of one kind at once.
        /// </summary>
        private float m_forceHealUntil;

        /// <summary>The wheel's "drink a healing mead": the next mead check counts the villager as hurt.</summary>
        public void DrinkHealingSoon()
        {
            m_forceHealUntil = Time.time + 3f;
            m_meadTimer = 2f;
        }

        private void TryDrinkMead()
        {
            Humanoid h = m_v.m_humanoid;
            if (!m_v.PackReady || h.GetMaxHealth() <= 0f || m_v.IsDown) return;
            // "Drink meads on their own" off in their panel: only when you tell them to (the wheel or the panel).
            if (Time.time >= m_forceHealUntil && Orders.IsOff(m_v, Orders.K_NoMeads)) return;

            bool hurt = h.GetHealth() / h.GetMaxHealth() <= VillagerConfig.MeadHealthThreshold.Value
                || (Time.time < m_forceHealUntil && h.GetHealth() < h.GetMaxHealth());
            bool inFight = m_v.InCombat;
            bool tired = StaminaOn && MaxStamina > 0f && Stamina / MaxStamina < 0.25f && (m_v.CurrentMode == Villager.Mode.Work || inFight);
            bool burning = UnityEngine.Time.time - m_v.LastElementAt < 8f;
            bool fighting = inFight && VillagerConfig.FightMeads.Value;
            // a mage short of eitr in a fight
            bool lowEitr = inFight && MaxEitr > 0f && Eitr / MaxEitr < 0.25f && m_v.m_combat != null && m_v.m_combat.Role == CombatRole.Role.Mage;
            // in a fight with a kind of creature that hurt a villager with an element before: its resistance, before the hit
            HitData.DamageType coming = HitData.DamageType.Fire;
            bool expecting = fighting && !burning && m_v.m_combat != null && DamageWatch.ElementOf(m_v.m_combat.Target, out coming);
            if (!hurt && !tired && !burning && !fighting && !lowEitr) return;

            SEMan seman = h.GetSEMan();
            ItemDrop.ItemData pick = null;
            SE_Stats pickSe = null;
            int pickScore = 0;
            string why = "";
            foreach (ItemDrop.ItemData it in m_v.Pack.GetAllItems())
            {
                if (!(it.m_shared.m_consumeStatusEffect is SE_Stats se)) continue;
                if (seman.HaveStatusEffect(se.NameHash())) continue;
                if (!string.IsNullOrEmpty(se.m_category) && seman.HaveStatusEffectCategory(se.m_category)) continue;

                int score = 0; string w = "";
                if (hurt && Heals(se)) { score = 4; w = "hurt"; }
                else if (burning && Resists(se, m_v.LastElement)) { score = 3; w = $"taking {m_v.LastElement} damage"; }
                else if (expecting && Resists(se, coming)) { score = 3; w = $"expecting {coming} damage"; }
                else if (fighting && BoostsAttack(se)) { score = 2; w = "fighting"; }
                else if (tired && RestoresStamina(se)) { score = 1; w = "out of stamina"; }
                else if (lowEitr && Restores(se, true) > 0f) { score = 1; w = "out of eitr"; }
                if (score == 0) continue;
                score = score * 2 + (QuickSlots.Has(m_v, it) ? 1 : 0); // a quick-slot mead first, among those of the same use
                if (score > pickScore) { pick = it; pickSe = se; pickScore = score; why = w; }
            }
            if (pick == null) return;

            seman.AddStatusEffect(pickSe, true);
            if (why == "out of stamina") m_stamina = Mathf.Min(MaxStamina, Stamina + Field(pickSe, "m_staminaUpFront", 0f));
            else if (why == "out of eitr") AddEitr(Field(pickSe, "m_eitrUpFront", 0f));
            FightLog.GuardStep(m_v, "drank a mead: " + why);
            m_v.Pack.RemoveOneItem(pick);
            if (Heals(pickSe)) m_v.NoteMeadUsed();
        }

        /// <summary>What they've eaten and how long each lasts, for the villager panel.</summary>
        internal struct FoodNow { public string Item, Display; public float MinutesLeft, Frac, Health, Stamina; }

        internal List<FoodNow> Current()
        {
            float scale = Mathf.Max(0.01f, VillagerConfig.FoodDurationMultiplier.Value);
            return ReadZdo().Select(s => new FoodNow
            {
                Item = s.Item,
                Display = s.Display,
                MinutesLeft = s.Time * scale / 60f,
                Frac = s.Burn > 0f ? Mathf.Clamp01(s.Time / s.Burn) : 0f,
                Health = s.Health,
                Stamina = s.Stamina
            }).ToList();
        }

        /// <summary>Stamina and rest, for the hover text.</summary>
        public string DescribeStamina()
        {
            string rest = Rested ? $", <color=#88dd88>rested ({RestMinutesLeft} min)</color>" : "";
            if (!StaminaOn) return Rested ? $"Rested ({RestMinutesLeft} min)" : "";
            float st = m_v.IsValid ? m_v.Zdo.GetFloat(K_Stamina, MaxStamina) : 0f;
            return $"{st:0}/{MaxStamina:0} stamina{rest}";
        }

        // ---------- storage ----------

        /// <summary>
        /// On a game that only looks at them, what they've eaten and their stamina are read again, at most once a second:
        /// kept, they stayed as they were at the first look, and were saved over the real ones once this game ran them.
        /// </summary>
        private void KeepFresh()
        {
            if (m_v.IsRunHere || (UnityEngine.Time.time < m_lookedAt + 1f && UnityEngine.Time.time >= m_lookedAt)) return;
            m_lookedAt = UnityEngine.Time.time;
            ForgetCache();
        }
        private float m_lookedAt = -10f;

        private List<Slot> Load()
        {
            KeepFresh();
            if (m_slots == null) m_slots = ReadZdo();
            return m_slots;
        }

        private List<Slot> ReadZdo()
        {
            var list = new List<Slot>();
            if (!m_v.IsValid) return list;
            string data = m_v.Zdo.GetString(K_Food, "");
            foreach (string line in data.Split('\n'))
            {
                string[] f = line.Split('\t');
                if (f.Length < 7) continue;
                list.Add(new Slot
                {
                    Item = f[0],
                    Display = f[1],
                    Time = ParseF(f[2]),
                    Burn = ParseF(f[3]),
                    Health = ParseF(f[4]),
                    Regen = ParseF(f[5]),
                    Stamina = ParseF(f[6])
                });
            }
            return list;
        }

        private void Save(List<Slot> slots)
        {
            string data = string.Join("\n", slots.Select(s => string.Join("\t",
                s.Item, s.Display, F(s.Time), F(s.Burn), F(s.Health), F(s.Regen), F(s.Stamina))));
            m_v.Zdo.Set(K_Food, data);
            if (m_stamina >= 0f) m_v.Zdo.Set(K_Stamina, m_stamina);
        }

        private static string F(float x) => x.ToString("0.###", CultureInfo.InvariantCulture);
        private static float ParseF(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
    }

    /// <summary>
    /// A worker with an empty food slot and no food in the pack walks to a settlement chest for some. Where there's a dining
    /// table they go to that instead, and only the cook goes on to the chests once the tables have nothing (MealRules). Where
    /// meals are from the menu only, they eat at the table and carry nothing off.
    /// </summary>
    internal class FoodErrand
    {
        private readonly Villager m_v;
        private Container m_chest;
        private float m_retry;
        private float m_since;
        private Vector3? m_spot;
        private bool m_looked;
        private bool m_cooks; // the cook, at a chest because the tables have nothing

        public FoodErrand(Villager v) { m_v = v; }

        private bool Wanted(ItemDrop.ItemData it) => ItemUtil.IsFood(it) && !Feasts.IsFeast(it) && m_v.m_food.Fits(ItemUtil.PrefabName(it));
        private bool WantedHome(ItemDrop.ItemData it) => m_v.m_food.HomeFirst(it) && Wanted(it);

        /// <summary>Found nothing at the last look, and it isn't time for the next.</summary>
        public bool Waiting => m_chest == null && Time.time < m_retry;

        /// <summary>The cook works on between looks, hungry or not: nobody else can fill the tables.</summary>
        public bool WorksHungry => MealRules.WorksHungry(m_v.m_food.HasTable, m_v.m_food.IsCook);

        public bool Needed()
        {
            if (m_v.m_food.SlotCount >= 3 || !m_v.PackReady) return false;
            return !m_v.Pack.GetAllItems().Any(it => Wanted(it) && m_v.m_food.MayEatFromPack(it));
        }

        /// <summary>
        /// Its own chest first, then the Tavern's, then any settlement chest. Once the settlement has a dining table, only the
        /// tables (the cook sets them): what's on them is what the player gave their people to eat. A cook with nothing in them
        /// goes on to the chests, or nobody would set the tables again. A worker looks for home dishes in all of those before
        /// any other food.
        /// </summary>
        private Container PickChest()
        {
            m_cooks = false;
            Settlement s = Settlement.For(m_v.Center, m_v.Radius);
            bool table = DiningTable.Any(s, m_v.Center, m_v.Radius);
            System.Func<ItemDrop.ItemData, bool> menu = m_v.m_food.TableOnly ? TableMeals.Menu(s) : null;
            bool Home(ItemDrop.ItemData it) => WantedHome(it) && (menu == null || menu(it));
            bool Any(ItemDrop.ItemData it) => Wanted(it) && (menu == null || menu(it));
            if (table)
            {
                List<Container> tables = DiningTable.In(s, m_v.Center, m_v.Radius);
                Container set = DiningTable.NearestWith(tables, Home, m_v.transform.position) ?? DiningTable.NearestWith(tables, Any, m_v.transform.position);
                if (set != null) return set;
            }
            if (!MealRules.FromChests(table, m_v.m_food.IsCook, m_v.m_food.IsHungry)) return null;
            Container c = InChests(s, Home) ?? InChests(s, Any);
            m_cooks = table && c != null;
            return c;
        }

        private Container InChests(Settlement s, System.Func<ItemDrop.ItemData, bool> wanted)
        {
            Container own = Houses.ChestOf(m_v);
            if (own != null && own.GetInventory().GetAllItems().Any(wanted)) return own;
            Container tavern = s.ChestsIn(RoleSign.Role.Tavern)
                .Where(c => c.GetInventory().GetAllItems().Any(it => wanted(it) && StockControl.MayUse(s, it)))
                .OrderBy(c => Vector3.Distance(c.transform.position, m_v.transform.position))
                .FirstOrDefault();
            if (tavern != null) return tavern;
            return ChestUtil.FindChestWith(m_v.Center, m_v.Radius, wanted, m_v.transform.position);
        }

        /// <summary>Returns true while busy with the errand.</summary>
        public bool Tick(float dt)
        {
            if (m_chest == null)
            {
                if (Time.time < m_retry) return false;
                m_chest = PickChest();
                m_since = Time.time;
                if (m_chest == null) { m_retry = Time.time + 20f; return false; }
                m_spot = null;
                m_looked = false;
            }
            if (!ChestUtil.IsUsableChest(m_chest) || Time.time - m_since > 30f)
            {
                m_chest = null;
                m_retry = Time.time + 10f;
                return false;
            }

            m_v.SetStatus("fetching food");
            if (!ChestWalk.Reach(m_v, m_chest, ref m_spot, ref m_looked, dt)) return true;

            m_v.StopMoving();
            if (m_v.m_food.TableOnly || m_cooks)
            {
                // at the table; or the cook at a chest, who eats there and then goes back to cooking
                Done(DiningTable.Is(m_chest) || m_cooks ? EatHere(m_v.m_food.TableOnly) : 0);
                return true;
            }
            // Up to three kinds of food, a few of each: only home dishes where there are any for a worker.
            var kinds = new HashSet<string>();
            bool home = m_chest.GetInventory().GetAllItems().Any(WantedHome);
            int took = ChestUtil.Take(m_chest, m_v.Pack, it =>
            {
                if (home ? !WantedHome(it) : !Wanted(it)) return false;
                string n = ItemUtil.PrefabName(it);
                if (kinds.Count >= 3 && !kinds.Contains(n)) return false;
                kinds.Add(n);
                return true;
            }, 9);
            // no room in the pack: they eat where they stand, or they'd be at this chest for good
            if (took <= 0) Done(EatHere(false));
            else m_chest = null;
            return true;
        }

        /// <summary>After eating at a chest or table: the next look comes a while later, whether there was anything or not.</summary>
        private void Done(int ate)
        {
            m_chest = null;
            m_retry = Time.time + (ate > 0 ? 20f : 10f);
        }

        /// <summary>
        /// Something from this table or chest for every empty slot: a worker's home dishes first, then the most filling. What's
        /// set aside for someone and what the Stock tab keeps back stay. Returns how many they ate.
        /// </summary>
        private int EatHere(bool menuOnly)
        {
            if (!ChestUtil.Claim(m_chest)) return 0;
            System.Func<ItemDrop.ItemData, bool> menu = menuOnly ? TableMeals.Menu(Settlement.For(m_v.Center, m_v.Radius)) : null;
            Settlement limits = StockControl.Guarding(m_chest);
            Inventory from = m_chest.GetInventory();
            int ate = 0;
            while (m_v.m_food.SlotCount < 3)
            {
                ItemDrop.ItemData best = from.GetAllItems().Where(it => Wanted(it) && !Pickup.Reserved(it) && (menu == null || menu(it)) && (limits == null || StockControl.MayUse(limits, it)))
                    .OrderByDescending(m_v.m_food.HomeFirst).ThenByDescending(it => it.m_shared.m_food).FirstOrDefault();
                if (best == null) break;
                WorkLog.Add(m_v, "e:" + ItemUtil.PrefabName(best), 1);
                m_v.m_food.EatNow(best);
                from.RemoveItem(best, 1);
                ate++;
            }
            return ate;
        }
    }
}
