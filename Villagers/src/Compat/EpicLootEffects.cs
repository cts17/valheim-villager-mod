using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Epic Loot's fighting enchantments, made to work on villagers.
    ///
    /// Epic Loot applies its effects only to a player: each one checks for one (most for the local player and the item that
    /// player has equipped), so on a villager they did nothing. Here Villagers applies the ones that matter in a fight
    /// itself, with the same numbers Epic Loot uses for a player, read from the item through Epic Loot's API (EpicLoot):
    ///  - weapon damage: Add Blunt / Slashing / Piercing (a share of the weapon's own damage of that kind, also its chop or
    ///    pickaxe damage for axes and pickaxes), Add Fire / Frost / Lightning (a share of its total damage; lightning with
    ///    Epic Loot's 0 to 2 roll), Add Poison (a share of 3x pierce + 2x slash + blunt), Add Spirit (a share of the
    ///    elemental damage), Modify Physical / Elemental Damage and Modify Damage. Applied to the weapon's damage while the
    ///    villager's own attack reads it, as Epic Loot does for a player.
    ///  - resistances: Add (type) Resistance %, Physical and Elemental: each damage type is cut by its own share plus its
    ///    group's, up to Epic Loot's cap for that effect (MaxResistance, 25% by default). In VillagerArmor, before armor.
    ///  - block: Modify Block Power, and Modify Parry on a parry: the blocking item's block power and block force.
    ///  - Life Steal (a share of the damage dealt) and Life Gain On Hit (flat): healed on the game where the hit lands,
    ///    which sends the heal to the villager's game. The numbers travel on the villager's saved object.
    ///  - Increase Health (flat, as on a player's base health), Add Health Regen (flat per regen tick), Modify Health Regen,
    ///    Modify Movement Speed.
    /// Effects sum over everything the villager has on, except the weapon's own (damage, life steal), which come from the
    /// weapon in hand. Config EpicLootEffects turns this off; EpicLootStrength scales every effect. Other effects (eitr,
    /// adrenaline, stamina costs, carry weight, the legendary powers and so on) don't apply to villagers.
    /// </summary>
    internal static class EpicLootEffects
    {
        // Epic Loot's effect names (its data names, stable from release to release)
        private const string AddBlunt = "AddBluntDamage", AddSlash = "AddSlashingDamage", AddPierce = "AddPiercingDamage";
        private const string AddFire = "AddFireDamage", AddFrost = "AddFrostDamage", AddLightning = "AddLightningDamage";
        private const string AddPoison = "AddPoisonDamage", AddSpirit = "AddSpiritDamage";
        private const string ModPhysical = "ModifyPhysicalDamage", ModElemental = "ModifyElementalDamage", ModAll = "ModifyDamage";
        private const string BlockPower = "ModifyBlockPower", Parry = "ModifyParry";
        private const string LifeSteal = "LifeSteal", LifeGainOnHit = "LifeGainOnHit";
        private const string IncreaseHealth = "IncreaseHealth", AddHealthRegen = "AddHealthRegen", ModHealthRegen = "ModifyHealthRegen";
        private const string MoveSpeed = "ModifyMovementSpeed";
        private const string ResPhysical = "AddPhysicalResistancePercentage", ResElemental = "AddElementalResistancePercentage";

        // resistance effects, in the order of Totals.Resist; the first four are physical, the rest elemental
        private static readonly string[] s_resist =
        {
            "AddBluntResistancePercentage", "AddSlashingResistancePercentage", "AddPiercingResistancePercentage", "AddChoppingResistancePercentage",
            "AddFireResistancePercentage", "AddFrostResistancePercentage", "AddLightningResistancePercentage",
            "AddPoisonResistancePercentage", "AddSpiritResistancePercentage",
        };
        private const int PhysicalTypes = 4;

        // on the villager's saved object, for the game where its hit lands (life steal is healed there)
        private static readonly int K_LifeSteal = "vlg_el_steal".GetStableHashCode();
        private static readonly int K_LifeGain = "vlg_el_gain".GetStableHashCode();

        private const float Refresh = 2f; // seconds between re-reading a villager's gear

        public static bool On => VillagerConfig.EpicLootEffects.Value && EpicLoot.Available;
        internal static float Strength => Mathf.Clamp(VillagerConfig.EpicLootStrength.Value, 0f, 3f);

        // ---------- what a villager has on, added up ----------

        private sealed class Totals
        {
            public float Next;
            public readonly float[] Resist = new float[9]; // each type's own share plus its group's, capped
            public float Health, RegenFlat, RegenPct, Speed, Block, Parry;
            public float Steal, Gain;                       // the weapon in hand
        }

        private static readonly Dictionary<int, Totals> s_totals = new Dictionary<int, Totals>();
        private static readonly Totals s_none = new Totals();
        private static readonly List<ItemDrop.ItemData> s_seen = new List<ItemDrop.ItemData>(12);

        private static Totals Of(Villager v)
        {
            if (v == null || v.m_humanoid == null || !On) return s_none;
            int key = v.GetInstanceID();
            if (!s_totals.TryGetValue(key, out Totals t)) s_totals[key] = t = new Totals();
            if (Time.time < t.Next) return t;
            t.Next = Time.time + Refresh;
            try { Read(v, t); }
            catch (Exception e) { Clear(t); Plugin.Log.LogWarning($"Villagers: couldn't read {v.VName}'s Epic Loot gear: {e.Message}"); }
            return t;
        }

        private static void Clear(Totals t)
        {
            Array.Clear(t.Resist, 0, t.Resist.Length);
            t.Health = t.RegenFlat = t.RegenPct = t.Speed = t.Block = t.Parry = t.Steal = t.Gain = 0f;
        }

        private static void Read(Villager v, Totals t)
        {
            Clear(t);
            float s = Strength;
            float phys = 0f, elem = 0f;
            s_seen.Clear();
            for (int i = 0; i < v.EquippedSlots; i++)
            {
                ItemDrop.ItemData it = v.EquippedAt(i);
                if (it == null || s_seen.Contains(it) || !EpicLoot.HasMagic(it)) continue;
                s_seen.Add(it);
                for (int r = 0; r < s_resist.Length; r++) t.Resist[r] += EpicLoot.Effect(it, s_resist[r]);
                phys += EpicLoot.Effect(it, ResPhysical);
                elem += EpicLoot.Effect(it, ResElemental);
                t.Health += EpicLoot.Flat(it, IncreaseHealth);
                t.RegenFlat += EpicLoot.Flat(it, AddHealthRegen);
                t.RegenPct += EpicLoot.Effect(it, ModHealthRegen);
                t.Speed += EpicLoot.Effect(it, MoveSpeed);
                t.Block += EpicLoot.Effect(it, BlockPower);
                t.Parry += EpicLoot.Effect(it, Parry);
            }
            s_seen.Clear();
            for (int r = 0; r < s_resist.Length; r++)
            {
                bool physical = r < PhysicalTypes;
                float cap = EpicLoot.ResistCap(s_resist[r], physical ? ResPhysical : ResElemental);
                t.Resist[r] = Mathf.Clamp((t.Resist[r] + (physical ? phys : elem)) * s, 0f, cap);
            }
            t.Health *= s; t.RegenFlat *= s; t.RegenPct *= s; t.Speed *= s; t.Block *= s; t.Parry *= s;

            ItemDrop.ItemData weapon = v.m_humanoid.GetCurrentWeapon();
            if (weapon != null && EpicLoot.HasMagic(weapon))
            {
                t.Steal = EpicLoot.Effect(weapon, LifeSteal) * s;
                t.Gain = EpicLoot.Flat(weapon, LifeGainOnHit) * s;
            }
            Publish(v, t.Steal, t.Gain);
        }

        /// <summary>The weapon's life steal on the villager's saved object, written only when it changes.</summary>
        private static void Publish(Villager v, float steal, float gain)
        {
            if (!v.IsRunHere) return;
            ZDO z = v.m_nview != null ? v.m_nview.GetZDO() : null;
            if (z == null) return;
            if (Mathf.Abs(z.GetFloat(K_LifeSteal, 0f) - steal) > 0.0001f) z.Set(K_LifeSteal, steal);
            if (Mathf.Abs(z.GetFloat(K_LifeGain, 0f) - gain) > 0.0001f) z.Set(K_LifeGain, gain);
        }

        // ---------- read by the villager's own systems ----------

        /// <summary>Flat health added to the villager's base, as Increase Health adds to a player's (VillagerFood).</summary>
        public static float Health(Villager v) => Of(v).Health;

        /// <summary>One regen tick, with Add Health Regen (flat) and Modify Health Regen (VillagerFood).</summary>
        public static float Regen(Villager v, float regen)
        {
            Totals t = Of(v);
            return (regen + t.RegenFlat) * Mathf.Max(0f, 1f + t.RegenPct);
        }

        /// <summary>What Modify Movement Speed multiplies the villager's speed by (GameRules' speed step).</summary>
        public static float SpeedFactor(Villager v) => Mathf.Max(0.5f, 1f + Of(v).Speed);

        /// <summary>Cuts each damage type of a hit by the villager's resistances (VillagerArmor, before armor).</summary>
        public static void Resist(Villager v, HitData hit)
        {
            Totals t = Of(v);
            if (t == s_none) return;
            float[] r = t.Resist;
            hit.m_damage.m_blunt *= 1f - r[0];
            hit.m_damage.m_slash *= 1f - r[1];
            hit.m_damage.m_pierce *= 1f - r[2];
            hit.m_damage.m_chop *= 1f - r[3];
            hit.m_damage.m_fire *= 1f - r[4];
            hit.m_damage.m_frost *= 1f - r[5];
            hit.m_damage.m_lightning *= 1f - r[6];
            hit.m_damage.m_poison *= 1f - r[7];
            hit.m_damage.m_spirit *= 1f - r[8];
        }

        /// <summary>The weapon's damage with its enchantments, as Epic Loot works it out for a player's weapon.</summary>
        /// <param name="roll">Lightning's 0 to 2 roll, as in a real swing; off (an even 1) for judging gear.</param>
        public static HitData.DamageTypes Damage(ItemDrop.ItemData it, HitData.DamageTypes d, bool roll)
        {
            if (!EpicLoot.HasMagic(it)) return d;
            float s = Strength;
            HitData.DamageTypes b = d;
            float total = b.GetTotalDamage();
            float slash = EpicLoot.Effect(it, AddSlash) * s, pierce = EpicLoot.Effect(it, AddPierce) * s;
            d.m_blunt += b.m_blunt * EpicLoot.Effect(it, AddBlunt) * s;
            d.m_slash += b.m_slash * slash;
            d.m_pierce += b.m_pierce * pierce;
            if (it.m_shared.m_skillType == Skills.SkillType.Axes) d.m_chop += b.m_chop * slash;
            else if (it.m_shared.m_skillType == Skills.SkillType.Pickaxes) d.m_pickaxe += b.m_pickaxe * pierce;
            d.m_fire += total * EpicLoot.Effect(it, AddFire) * s;
            d.m_frost += total * EpicLoot.Effect(it, AddFrost) * s;
            d.m_lightning += total * EpicLoot.Effect(it, AddLightning) * s * (roll ? UnityEngine.Random.Range(0f, 2f) : 1f);
            d.m_poison += (3f * b.m_pierce + 2f * b.m_slash + b.m_blunt) * EpicLoot.Effect(it, AddPoison) * s;
            d.m_spirit += (d.m_fire + d.m_frost + d.m_lightning + d.m_poison) * EpicLoot.Effect(it, AddSpirit) * s;
            float p = 1f + EpicLoot.Effect(it, ModPhysical) * s;
            if (p != 1f) { d.m_blunt *= p; d.m_slash *= p; d.m_pierce *= p; d.m_chop *= p; d.m_pickaxe *= p; }
            float e = 1f + EpicLoot.Effect(it, ModElemental) * s;
            if (e != 1f) { d.m_fire *= e; d.m_frost *= e; d.m_lightning *= e; d.m_poison *= e; d.m_spirit *= e; }
            float all = 1f + EpicLoot.Effect(it, ModAll) * s;
            if (all != 1f) d.Modify(Mathf.Max(0f, all));
            return d;
        }

        /// <summary>For judging a shield or blocking weapon: its block power with Modify Block Power.</summary>
        public static float BlockFactor(ItemDrop.ItemData it) => On ? Mathf.Max(0f, 1f + EpicLoot.Effect(it, BlockPower) * Strength) : 1f;

        // ---------- the game's own steps, for a villager ----------

        private static ItemDrop.ItemData s_attackWeapon;   // the weapon of a villager's attack being worked out now
        private static ItemDrop.ItemData s_blocker;        // the item a villager is blocking with now
        private static float s_blockFactor = 1f;

        public static void Patch(Harmony h)
        {
            try
            {
                Hook(h, AccessTools.Method(typeof(Attack), "DoMeleeAttack"), nameof(AttackPrefix), null, nameof(AttackFinalizer), "melee");
                Hook(h, AccessTools.Method(typeof(Attack), "DoAreaAttack"), nameof(AttackPrefix), null, nameof(AttackFinalizer), "area attack");
                Hook(h, AccessTools.Method(typeof(Attack), "FireProjectileBurst"), nameof(AttackPrefix), null, nameof(AttackFinalizer), "bow and staff");
                Hook(h, Overload(typeof(ItemDrop.ItemData), "GetDamage", 2), null, nameof(DamagePostfix), null, "weapon damage");
                Hook(h, AccessTools.Method(typeof(Humanoid), nameof(Humanoid.BlockAttack)), nameof(BlockPrefix), null, nameof(BlockFinalizer), "block");
                Hook(h, Overload(typeof(ItemDrop.ItemData), "GetBaseBlockPower", 1), null, nameof(BlockPostfix), null, "block power");
                Hook(h, Overload(typeof(ItemDrop.ItemData), "GetDeflectionForce", 1), null, nameof(BlockPostfix), null, "block force");
                MethodInfo apply = null;
                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(Character)))
                    if (m.Name == "ApplyDamage" && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(HitData)) { apply = m; break; }
                Hook(h, apply, null, nameof(ApplyDamagePostfix), null, "life steal");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't set up Epic Loot effects for villagers: {e.Message}"); }
        }

        private static MethodInfo Overload(Type t, string name, int args)
        {
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(t))
                if (m.Name == name && m.GetParameters().Length == args) return m;
            return null;
        }

        private static void Hook(Harmony h, MethodInfo target, string prefix, string postfix, string finalizer, string what)
        {
            if (target == null) { Plugin.Log.LogWarning($"Villagers: the game method for Epic Loot's {what} on villagers wasn't found; that part doesn't apply"); return; }
            h.Patch(target,
                prefix: prefix != null ? new HarmonyMethod(typeof(EpicLootEffects), prefix) : null,
                postfix: postfix != null ? new HarmonyMethod(typeof(EpicLootEffects), postfix) : null,
                finalizer: finalizer != null ? new HarmonyMethod(typeof(EpicLootEffects), finalizer) : null);
        }

        private static Villager RunHere(Character c)
        {
            if (c == null || c is Player) return null;
            Villager v = c.GetComponent<Villager>();
            return v != null && v.IsRunHere ? v : null;
        }

        // A villager's attack: while the game works out its hits, the weapon's damage includes its enchantments.
        private static void AttackPrefix(Attack __instance, out ItemDrop.ItemData __state)
        {
            __state = s_attackWeapon;
            if (__instance == null || __instance.m_weapon == null || !On || RunHere(__instance.m_character) == null) return;
            if (!EpicLoot.HasMagic(__instance.m_weapon)) return;
            s_attackWeapon = __instance.m_weapon;
        }

        private static Exception AttackFinalizer(ItemDrop.ItemData __state, Exception __exception)
        {
            s_attackWeapon = __state;
            return __exception;
        }

        private static void DamagePostfix(ItemDrop.ItemData __instance, ref HitData.DamageTypes __result)
        {
            if (s_attackWeapon == null || !ReferenceEquals(__instance, s_attackWeapon)) return;
            try { __result = Damage(__instance, __result, true); }
            catch (Exception) { } // the swing lands without the enchantments
        }

        // A villager's block: the blocking item's block power and force, with Modify Block Power (and Modify Parry on a parry).
        private static void BlockPrefix(Humanoid __instance, out ItemDrop.ItemData __state)
        {
            __state = s_blocker;
            if (!On) return;
            Villager v = RunHere(__instance);
            if (v == null) return;
            ItemDrop.ItemData blocker = __instance.GetCurrentBlocker();
            if (blocker == null) return;
            Totals t = Of(v);
            // the game's own test for a parry, read before the block resets the timer
            bool parry = blocker.m_shared.m_timedBlockBonus > 1f && __instance.m_blockTimer != -1f && __instance.m_blockTimer < 0.25f;
            float f = 1f + t.Block + (parry ? t.Parry : 0f);
            if (Mathf.Abs(f - 1f) < 0.0001f) return;
            s_blocker = blocker;
            s_blockFactor = Mathf.Max(0f, f);
        }

        private static Exception BlockFinalizer(ItemDrop.ItemData __state, Exception __exception)
        {
            s_blocker = __state;
            if (__state == null) s_blockFactor = 1f;
            return __exception;
        }

        private static void BlockPostfix(ItemDrop.ItemData __instance, ref float __result)
        {
            if (s_blocker != null && ReferenceEquals(__instance, s_blocker)) __result *= s_blockFactor;
        }

        // A hit by a villager landed (on the game that runs what it hit): life steal and life gain heal the villager.
        private static void ApplyDamagePostfix(Character __instance, HitData __0, bool __runOriginal)
        {
            if (!__runOriginal || __0 == null || !On) return;
            try
            {
                Character a = __0.GetAttacker();
                if (a == null || a == __instance || a is Player) return;
                Villager v = a.GetComponent<Villager>();
                ZDO z = v != null && v.m_nview != null ? v.m_nview.GetZDO() : null;
                if (z == null) return;
                float steal = z.GetFloat(K_LifeSteal, 0f), gain = z.GetFloat(K_LifeGain, 0f);
                if (steal <= 0f && gain <= 0f) return;
                float dealt = __0.GetTotalDamage();
                if (dealt <= 0f) return;
                float hp = dealt * steal + gain;
                if (hp > 0f && !v.IsDown) a.Heal(hp, true); // the game passes it on to the game that runs the villager
            }
            catch (Exception) { }
        }

        /// <summary>Leaving a world.</summary>
        internal static void ResetWorld()
        {
            s_totals.Clear();
            s_attackWeapon = null;
            s_blocker = null;
            s_blockFactor = 1f;
        }
    }
}
