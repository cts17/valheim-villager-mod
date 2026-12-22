using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Specialisations for the five combat roles. Each role has four paths. A villager picks one path for a
    /// role at SpecFirstLevel (7) and a second at SpecSecondLevel (14), in the Paths window (the helmet button in
    /// their settings). Picks are for good. Each role keeps its own picks, so switching role and back keeps them. Auto has
    /// none: choose a role first.
    ///
    /// Picks are saved on the villager, one number per role ("vlg_spec0" to "vlg_spec4"): four bits for the level 7
    /// pick, four for the level 14 pick (0 = none, else the path's place in its role + 1), and four kept for later (a
    /// pick kept for good, for prestige, which would count at any level). A pick counts only while the villager is at
    /// or above its slot's level and plays that role.
    ///
    /// The paths change how a villager fights and give a bonus tied to that play. Bonuses of one kind multiply with each
    /// other and with level perks. Everything here uses what the mod and the game already do: the damage roll, the hit
    /// path (DamagePath), blocks and parries, rolls, the healer's meads and support staff, and the knock-out.
    /// </summary>
    internal static class Specialisations
    {
        /// <summary>Who helped them up, when nobody did (Holdfast).</summary>
        internal const string OwnGrit = "their own grit";

        public enum Path
        {
            Berserker, Duelist, Skirmisher, Brawler,            // Melee
            Bulwark, Vanguard, Protector, Holdfast,             // Tank
            Sharpshooter, Ranger, Bowfighter, Spotter,          // Archer
            Stormcaller, Frostbinder, Battlemage, Spellguard,   // Mage
            Medic, Warder, Reviver, Apothecary,                 // Healer
        }

        public const int PerRole = 4;
        public const int Slots = 2; // picks that can be made at levels 7 and 14
        public const int AllSlots = 4; // slots 2 and 3 (bits 8 to 15) hold paths kept for good by a prestige
        public const string PickRpc = "VLG_Spec";

        internal static readonly string[] KeyNames = { "vlg_spec0", "vlg_spec1", "vlg_spec2", "vlg_spec3", "vlg_spec4" };
        private static readonly int[] s_keys =
        {
            "vlg_spec0".GetStableHashCode(), "vlg_spec1".GetStableHashCode(), "vlg_spec2".GetStableHashCode(),
            "vlg_spec3".GetStableHashCode(), "vlg_spec4".GetStableHashCode(),
        };

        public static bool On => VillagerConfig.Specialisations.Value && VillagerConfig.SmartCombat.Value && Leveling.On;

        public static CombatRole.Role RoleOf(Path p) => (CombatRole.Role)((int)p / PerRole);
        public static Path PathOf(CombatRole.Role r, int i) => (Path)((int)r * PerRole + Mathf.Clamp(i, 0, PerRole - 1));

        /// <summary>The level a slot opens at: 7, 14, and the prestige slot at any level.</summary>
        public static int SlotLevel(int slot) =>
            slot == 0 ? Mathf.Clamp(VillagerConfig.SpecFirstLevel.Value, 1, Leveling.MaxLevel)
            : slot == 1 ? Mathf.Clamp(VillagerConfig.SpecSecondLevel.Value, 1, Leveling.MaxLevel)
            : 1;

        // ---------- the picks ----------

        private static int Packed(Villager v, CombatRole.Role r) => v != null && v.IsValid ? v.Zdo.GetInt(s_keys[(int)r], 0) : 0;

        /// <summary>The path in this slot of this role (-1 for none).</summary>
        public static int Picked(Villager v, CombatRole.Role r, int slot)
        {
            int n = (Packed(v, r) >> (4 * slot)) & 15;
            return n == 0 || n > PerRole ? -1 : (int)r * PerRole + n - 1;
        }

        /// <summary>The role whose paths count now: the role chosen by hand (none on Auto).</summary>
        public static bool ActiveRole(Villager v, out CombatRole.Role r)
        {
            r = CombatRole.Role.Melee;
            if (!On || v == null || !v.IsValid || CombatRole.IsAuto(v)) return false;
            r = CombatRole.Chosen(v); // not on Auto, so the role set by hand (Melee when never set and Auto is off)
            return true;
        }

        /// <summary>True when the villager plays this path's role and has picked the path in a slot their level reaches.</summary>
        public static bool Has(Villager v, Path p)
        {
            if (!ActiveRole(v, out CombatRole.Role r) || r != RoleOf(p)) return false;
            int packed = v.Zdo.GetInt(s_keys[(int)r], 0);
            if (packed == 0) return false;
            int want = (int)p % PerRole + 1;
            int level = Leveling.Level(v);
            for (int slot = 0; slot < AllSlots; slot++)
                if (((packed >> (4 * slot)) & 15) == want && level >= SlotLevel(slot)) return true;
            return false;
        }

        /// <summary>The first slot of the chosen role that their level has opened and that's still empty (-1 for none).</summary>
        public static int OpenSlot(Villager v)
        {
            if (!ActiveRole(v, out CombatRole.Role r)) return -1;
            int level = Leveling.Level(v);
            for (int slot = 0; slot < Slots; slot++)
                if (level >= SlotLevel(slot) && Picked(v, r, slot) < 0) return slot;
            return -1;
        }

        /// <summary>Asks the game that runs the villager to make this pick.</summary>
        public static void Request(Villager v, Path p)
        {
            if (v != null && v.IsValid) v.m_nview.InvokeRPC(PickRpc, (int)p);
        }

        /// <summary>On the game that runs the villager: the pick, if the role, level and slot allow it.</summary>
        internal static void RPC_Pick(Villager v, long sender, int path)
        {
            if (v == null || !v.m_nview.IsOwner() || path < 0 || path >= CombatRole.Count * PerRole) return;
            Path p = (Path)path;
            if (!ActiveRole(v, out CombatRole.Role r) || r != RoleOf(p)) return;
            for (int s = 0; s < AllSlots; s++) if (Picked(v, r, s) == path) return; // already theirs (or kept for good)
            int slot = OpenSlot(v);
            if (slot < 0) return;
            int packed = v.Zdo.GetInt(s_keys[(int)r], 0);
            packed |= ((int)p % PerRole + 1) << (4 * slot);
            v.Zdo.Set(s_keys[(int)r], packed);
        }

        /// <summary>Paths kept for good by a prestige, in every role.</summary>
        public static int KeptCount(Villager v)
        {
            int n = 0;
            for (int r = 0; r < CombatRole.Count; r++)
                for (int s = Slots; s < AllSlots; s++)
                    if (Picked(v, (CombatRole.Role)r, s) >= 0) n++;
            return n;
        }

        /// <summary>Paths picked at 7 and 14 (not kept ones) in every role, that a prestige could keep.</summary>
        public static System.Collections.Generic.List<Path> Keepable(Villager v)
        {
            var l = new System.Collections.Generic.List<Path>();
            for (int r = 0; r < CombatRole.Count; r++)
                for (int s = 0; s < Slots; s++)
                {
                    int p = Picked(v, (CombatRole.Role)r, s);
                    if (p >= 0) l.Add((Path)p);
                }
            return l;
        }

        /// <summary>
        /// A prestige, on the game that runs the villager: the 7 and 14 picks of every role are forgotten, and
        /// this path (when one of them, -1 for none) is kept for good in a free kept slot of its role.
        /// </summary>
        internal static void Prestige(Villager v, int keep)
        {
            if (v == null || !v.IsRunHere) return;
            for (int r = 0; r < CombatRole.Count; r++)
            {
                int packed = v.Zdo.GetInt(s_keys[r], 0);
                int kept = packed & ~0xFF; // slots 2 and 3
                if (keep >= 0 && (int)RoleOf((Path)keep) == r)
                {
                    int want = keep % PerRole + 1;
                    bool had = ((packed & 15) == want) || (((packed >> 4) & 15) == want);
                    if (had)
                    {
                        if (((kept >> 8) & 15) == 0) kept |= want << 8;
                        else if (((kept >> 12) & 15) == 0) kept |= want << 12;
                    }
                }
                v.Zdo.Set(s_keys[r], kept);
            }
        }

        /// <summary>For the level-up message: a path to choose at this level ("" when none).</summary>
        public static string Unlocked(Villager v, int level)
        {
            if (!ActiveRole(v, out CombatRole.Role r)) return "";
            for (int slot = 0; slot < Slots; slot++)
                if (level == SlotLevel(slot) && Picked(v, r, slot) < 0)
                    return $"a {CombatRole.Name(r)} path to choose (Paths, in their settings)";
            return "";
        }

        // ---------- what each path is ----------

        private static readonly string[] s_names =
        {
            "Berserker", "Duelist", "Skirmisher", "Brawler",
            "Bulwark", "Vanguard", "Protector", "Holdfast",
            "Sharpshooter", "Ranger", "Bowfighter", "Spotter",
            "Stormcaller", "Frostbinder", "Battlemage", "Spellguard",
            "Medic", "Warder", "Reviver", "Apothecary",
        };

        private static readonly string[] s_does =
        {
            "Fights on until 10 % health instead of backing off at 25 %.",
            "Stays on one enemy until it falls. Parries 25 points more often.",
            "Rolls away from swings twice as often.",
            "Uses the weapon's wide secondary attack when 2 or more enemies are within 3 m.",
            "Blocks 95 % of swings.",
            "Goes out 5 m further to meet enemies.",
            "Raises its shield when an enemy swings at a friend within 6 m.",
            "Blocks more below 30 % health.",
            "Sees and shoots 50 % further.",
            "Steps aside after every shot.",
            "Never swaps to a melee weapon.",
            "Its target becomes the group's target, as when you hit something.",
            "Aims at the enemy with the most others around it.",
            "Holds its ground instead of backing off.",
            "Fights from 6 m instead of far off.",
            "Every 20 s, goes to a friend below 50 % health and casts a protection staff (needs one).",
            "Pours meads for friends below 70 % health (not 50 %), from 60 m (not 30).",
            "Casts its support staff every 15 s instead of 20.",
            "Goes to knocked-out friends before anything else, and helps them up in 1 s instead of 2.",
            "Also pours stamina and eitr meads for friends below 30 % of either.",
        };

        private static readonly string[] s_buff =
        {
            "Hits up to 30 % harder as its health falls (all of it at 25 %). Below 25 %, each hit heals 2.5 % of its health.",
            "The hit after a parry lands 30 % harder and staggers twice as much.",
            "For 3 s after a roll: hits land 25 % harder and swings cost 25 % less stamina.",
            "With 2 or more enemies within 3 m: hits land 15 % harder and stagger 50 % more.",
            "Blocks cost 25 % less stamina, and Guard up (level 5) gives back 50 % more.",
            "Takes 15 % less damage while above half health.",
            "While it blocks, friends within 6 m take 15 % less damage.",
            "Takes 25 % less damage below 30 % health. Once a fight, gets back up by itself at 25 % health.",
            "Hits from over 15 m land 25 % harder.",
            "Hits land 20 % harder on an enemy that's after someone else.",
            "Hits from within 8 m land 25 % harder. Rolls 50 % more often from enemies within 3 m.",
            "You and your villagers hit its target 10 % harder.",
            "With 3 or more enemies within 6 m of its target: hits land 20 % harder and casts cost 12.5 % less eitr.",
            "Hits on an enemy within 4 m of a friend land 15 % harder and knock it back twice as far.",
            "Within 6 m of its target: hits land 15 % harder and casts cost 25 % less eitr.",
            "The shield it casts covers the friend it went to.",
            "Waits 45 s for each friend (not 60). Each mead heals 10 more.",
            "With Ambush (level 10), about every 11 s.",
            "Gets them up at 50 % health instead of 25 %.",
            "A quarter of the time, a mead it pours isn't used up.",
        };

        public static string Name(Path p) => s_names[(int)p];
        public static string Does(Path p) => s_does[(int)p];
        public static string Buff(Path p) => s_buff[(int)p];

        // ---------- local timers (on the game that runs the villager) ----------

        private static readonly Dictionary<int, float> s_parryAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> s_staggerNext = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> s_dodgeAt = new Dictionary<int, float>();
        private static readonly HashSet<int> s_gotUp = new HashSet<int>();
        private static readonly Dictionary<int, Vector3> s_stepTo = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, float> s_stepUntil = new Dictionary<int, float>();

        internal static void ResetWorld()
        {
            s_parryAt.Clear();
            s_staggerNext.Clear();
            s_spotAsked.Clear();
            s_dodgeAt.Clear();
            s_gotUp.Clear();
            s_stepTo.Clear();
            s_stepUntil.Clear();
        }

        private static void Keep<T>(Dictionary<int, T> d) { if (d.Count > 300) d.Clear(); }

        private static float HealthShare(Character c) => c != null && c.GetMaxHealth() > 0f ? c.GetHealth() / c.GetMaxHealth() : 1f;

        // ---------- Melee ----------

        /// <summary>Berserker: the health share it backs off at (10 % in place of 25 %).</summary>
        public static float RetreatAt(Villager v, float usual) => Has(v, Path.Berserker) ? Mathf.Min(usual, 0.10f) : usual;

        /// <summary>A parry landed (from the block patch).</summary>
        internal static void OnBlocked(Villager v, bool parry)
        {
            if (!parry || !Has(v, Path.Duelist)) return;
            Keep(s_parryAt);
            s_parryAt[v.GetInstanceID()] = Time.time;
        }

        /// <summary>Duelist: parries this much more often (0.25).</summary>
        public static float ParryBonus(Villager v) => Has(v, Path.Duelist) ? 0.25f : 0f;

        /// <summary>Skirmisher and Bowfighter: their rolls times this.</summary>
        public static float DodgeFactor(Villager v, Character attacker)
        {
            if (Has(v, Path.Skirmisher)) return 2f;
            if (attacker != null && Has(v, Path.Bowfighter) && Vector3.Distance(v.transform.position, attacker.transform.position) <= 3f) return 1.5f;
            return 1f;
        }

        /// <summary>A roll started (Skirmisher's 3 s).</summary>
        internal static void NoteDodge(Villager v)
        {
            if (!Has(v, Path.Skirmisher)) return;
            Keep(s_dodgeAt);
            s_dodgeAt[v.GetInstanceID()] = Time.time;
        }

        private static bool AfterDodge(Villager v) =>
            s_dodgeAt.TryGetValue(v.GetInstanceID(), out float at) && Time.time - at <= 3f && Has(v, Path.Skirmisher);

        /// <summary>A swing's stamina times this (Skirmisher after a roll: 0.75).</summary>
        public static float SwingStamina(Villager v) => AfterDodge(v) ? 0.75f : 1f;

        /// <summary>Brawler: two or more enemies within 3 m.</summary>
        public static bool Crowded(Villager v) => Has(v, Path.Brawler) && Threats.CountNear(v.transform.position, 3f) >= 2;

        /// <summary>
        /// The damage roll of a villager's hit times this (the game that runs the attacker): Berserker's low health,
        /// Duelist's hit after a parry (used up, and the stagger that goes with it is noted), Skirmisher after a roll.
        /// </summary>
        public static float DealtFactor(Villager v)
        {
            if (!On || v == null || !v.IsValid) return 1f;
            float f = 1f;
            if (Has(v, Path.Berserker))
                f *= 1f + 0.3f * Mathf.Clamp01((1f - HealthShare(v.m_humanoid)) / 0.75f);
            int id = v.GetInstanceID();
            if (s_parryAt.TryGetValue(id, out float at))
            {
                s_parryAt.Remove(id);
                if (Time.time - at <= 2f && Has(v, Path.Duelist))
                {
                    f *= 1.3f;
                    Keep(s_staggerNext);
                    s_staggerNext[id] = Time.time + 1f;
                }
            }
            if (AfterDodge(v)) f *= 1.25f;
            return f;
        }

        // ---------- Tank ----------

        /// <summary>Bulwark always, Holdfast below 30 % health: the chance a swing is blocked.</summary>
        public static float BlockChance(Villager v, float usual)
        {
            if (Has(v, Path.Bulwark)) return Mathf.Max(usual, 0.95f);
            if (Has(v, Path.Holdfast) && HealthShare(v.m_humanoid) < 0.3f) return Mathf.Max(usual, 0.9f);
            return usual;
        }

        /// <summary>Bulwark: a block's stamina times this.</summary>
        public static float BlockStamina(Villager v) => Has(v, Path.Bulwark) ? 0.75f : 1f;

        /// <summary>Bulwark: Guard up's stamina back times this.</summary>
        public static float GuardUp(Villager v) => Has(v, Path.Bulwark) ? 1.5f : 1f;

        /// <summary>Vanguard: metres added to how far it goes to meet enemies.</summary>
        public static float EngageBonus(Villager v) => Has(v, Path.Vanguard) ? 5f : 0f;

        /// <summary>Damage a villager takes times this (Vanguard above half health, Holdfast below 30 %).</summary>
        private static float TakenFactor(Villager v)
        {
            if (!ActiveRole(v, out CombatRole.Role r) || r != CombatRole.Role.Tank) return 1f;
            float hp = HealthShare(v.m_humanoid);
            float f = 1f;
            if (hp > 0.5f && Has(v, Path.Vanguard)) f *= 0.85f;
            if (hp < 0.3f && Has(v, Path.Holdfast)) f *= 0.75f;
            return f;
        }

        /// <summary>A Protector within 6 m of this friend has its shield up (not the one hit).</summary>
        private static bool Shielded(Character hurt, long ownerId)
        {
            if (hurt == null || ownerId == 0L) return false;
            Vector3 at = hurt.transform.position;
            foreach (Villager o in Villager.Instances)
            {
                if (o == null || !o.IsValid || o.m_humanoid == hurt || o.OwnerId != ownerId || o.IsDown) continue;
                if ((o.transform.position - at).sqrMagnitude > 36f) continue;
                if (!o.m_humanoid.IsBlocking() || !Has(o, Path.Protector)) continue;
                return true;
            }
            return false;
        }

        /// <summary>Holdfast: once a fight, gets back up by itself after 3 s down (from the knocked-out layer).</summary>
        public static bool TryGetUp(Villager v)
        {
            if (v == null || !v.IsRunHere || !v.IsDown || KnockOut.DownFor(v) < 3f || !Has(v, Path.Holdfast)) return false;
            int id = v.GetInstanceID();
            if (s_gotUp.Contains(id)) return false;
            if (s_gotUp.Count > 300) s_gotUp.Clear();
            s_gotUp.Add(id);
            KnockOut.Revive(v, OwnGrit, 0.25f);
            return true;
        }

        /// <summary>No enemy left: Holdfast can get up again next fight.</summary>
        public static void FightOver(Villager v) { if (v != null) s_gotUp.Remove(v.GetInstanceID()); }

        // ---------- Archer ----------

        /// <summary>Sharpshooter: how far it looks for enemies, times this.</summary>
        public static float SightFactor(Villager v) => Has(v, Path.Sharpshooter) ? 1.5f : 1f;

        /// <summary>Bowfighter: keeps its bow up close.</summary>
        public static bool KeepsBow(Villager v) => Has(v, Path.Bowfighter);

        /// <summary>
        /// Where a ranged fighter stands: far (the distance it keeps), backOff (closer than this it steps away) and slack
        /// (how much further than far it lets the enemy be before closing in). Sharpshooter shoots from further,
        /// Frostbinder never backs off, Battlemage fights from 6 m.
        /// </summary>
        public static void Spacing(Villager v, float usualFar, out float far, out float backOff, out float slack)
        {
            far = usualFar;
            backOff = 6f;
            slack = 6f;
            if (!ActiveRole(v, out CombatRole.Role r)) return;
            if (r == CombatRole.Role.Archer && Has(v, Path.Sharpshooter)) far = usualFar * 1.5f;
            if (r != CombatRole.Role.Mage) return;
            if (Has(v, Path.Battlemage)) { far = 6f; backOff = 3f; slack = 1f; }
            if (Has(v, Path.Frostbinder)) backOff = 0f;
        }

        /// <summary>Ranger: a shot went off; step 3 m aside over clear ground.</summary>
        internal static void NoteShot(Villager v, Character target)
        {
            if (target == null || !Has(v, Path.Ranger)) return;
            Vector3 me = v.transform.position;
            Vector3 to = target.transform.position - me; to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            Vector3 side = Vector3.Cross(Vector3.up, to.normalized);
            if (Random.value < 0.5f) side = -side;
            foreach (Vector3 d in new[] { side, -side })
            {
                Vector3 spot = me + d * 3f;
                if (!Mover.Clear(me, spot)) continue;
                Keep(s_stepTo); Keep(s_stepUntil);
                s_stepTo[v.GetInstanceID()] = spot;
                s_stepUntil[v.GetInstanceID()] = Time.time + 1.2f;
                return;
            }
        }

        /// <summary>Ranger: the spot it is stepping to after a shot, while it's on the way.</summary>
        public static bool Stepping(Villager v, out Vector3 to)
        {
            to = Vector3.zero;
            int id = v.GetInstanceID();
            if (!s_stepUntil.TryGetValue(id, out float until) || Time.time > until) return false;
            if (!s_stepTo.TryGetValue(id, out to)) return false;
            if ((v.transform.position - to).sqrMagnitude < 0.36f) { s_stepUntil.Remove(id); return false; }
            return true;
        }

        private static readonly int K_SpotBy = "vlg_spot_by".GetStableHashCode();
        private static readonly int K_SpotAt = "vlg_spot_at".GetStableHashCode();
        private static readonly long SpotWindow = System.TimeSpan.FromSeconds(10).Ticks;
        private static long Now => ZNet.instance != null ? ZNet.instance.GetTime().Ticks : 0L;

        /// <summary>Spotter: marks its target as the group's (your focus) and for the bonus, on the game that runs the enemy.</summary>
        public static void Spot(Villager v, Character target)
        {
            if (target == null || target.IsPlayer() || !Has(v, Path.Spotter)) return;
            ZNetView nv = target.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return;
            if (nv.IsOwner()) { MarkSpotted(target, nv, v.OwnerId); return; }
            // another game runs it: that game is asked to mark it, every 3 s (the mark holds 10)
            if (ZRoutedRpc.instance == null) return;
            ZDOID e = nv.GetZDO().m_uid;
            int id = v.GetInstanceID();
            if (s_spotAsked.TryGetValue(id, out KeyValuePair<ZDOID, float> was) && was.Key == e && Time.time < was.Value) return;
            Keep(s_spotAsked);
            s_spotAsked[id] = new KeyValuePair<ZDOID, float>(e, Time.time + 3f);
            ZRoutedRpc.instance.InvokeRoutedRPC(nv.GetZDO().GetOwner(), SpotRpc, e.UserID, (long)e.ID, v.Zdo.m_uid.UserID, (long)v.Zdo.m_uid.ID);
        }

        private static readonly Dictionary<int, KeyValuePair<ZDOID, float>> s_spotAsked = new Dictionary<int, KeyValuePair<ZDOID, float>>();
        public const string SpotRpc = "VLG_Spot";

        /// <summary>On the game that runs the enemy: a Spotter on another game marks it.</summary>
        internal static void RPC_Spot(long sender, long enemyUser, long enemyId, long spotterUser, long spotterId)
        {
            if (ZNetScene.instance == null) return;
            GameObject eo = ZNetScene.instance.FindInstance(new ZDOID(enemyUser, (uint)enemyId));
            GameObject so = ZNetScene.instance.FindInstance(new ZDOID(spotterUser, (uint)spotterId));
            Character enemy = eo != null ? eo.GetComponent<Character>() : null;
            Villager v = so != null ? so.GetComponent<Villager>() : null;
            if (enemy == null || v == null || !v.IsValid || enemy.IsDead() || enemy.IsPlayer() || !Has(v, Path.Spotter)) return;
            ZNetView nv = eo.GetComponent<ZNetView>();
            if (nv != null && nv.IsValid() && nv.IsOwner()) MarkSpotted(enemy, nv, v.OwnerId);
        }

        private static void MarkSpotted(Character target, ZNetView nv, long ownerId)
        {
            ZDO z = nv.GetZDO();
            long now = Now; // one time for both marks: FocusFire tells a Spotter's from your own by it
            z.Set(K_SpotBy, ownerId);
            z.Set(K_SpotAt, now);
            FocusFire.Mark(target, ownerId, now);
        }

        /// <summary>When a Spotter of this player last marked it (0: never), for telling its marks from your own hits.</summary>
        internal static long SpottedAt(ZDO z, long ownerId) => z.GetLong(K_SpotBy, 0L) == ownerId ? z.GetLong(K_SpotAt, 0L) : 0L;

        private static bool SpottedFor(Character target, long ownerId)
        {
            if (ownerId == 0L) return false;
            ZNetView nv = target.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return false;
            ZDO z = nv.GetZDO();
            return z.GetLong(K_SpotBy, 0L) == ownerId && Now - z.GetLong(K_SpotAt, 0L) < SpotWindow;
        }

        // ---------- Mage ----------

        /// <summary>A cast's eitr times this: Stormcaller into a crowd (0.875), Battlemage within 6 m (0.75).</summary>
        public static float EitrFactor(Villager v, Character target)
        {
            if (!ActiveRole(v, out CombatRole.Role r) || r != CombatRole.Role.Mage || target == null) return 1f;
            float f = 1f;
            if (Has(v, Path.Stormcaller) && Threats.CountNear(target.transform.position, 6f) >= 3) f *= 0.875f;
            if (Has(v, Path.Battlemage) && Vector3.Distance(v.transform.position, target.transform.position) <= 6.5f) f *= 0.75f;
            return f;
        }

        /// <summary>Frostbinder and Battlemage keep casting up close.</summary>
        public static bool StaffUpClose(Villager v) => Has(v, Path.Frostbinder) || Has(v, Path.Battlemage);

        /// <summary>Spellguard's staff: a blood magic staff that casts a shield (the game's Staff of protection).</summary>
        public static ItemDrop.ItemData ShieldStaff(List<ItemDrop.ItemData> items)
        {
            foreach (ItemDrop.ItemData it in items)
            {
                if (it == null || !it.IsWeapon() || it.m_shared.m_skillType != Skills.SkillType.BloodMagic) continue;
                if (it.m_shared.m_useDurability && it.m_durability <= 0f) continue;
                string n = it.m_dropPrefab != null ? it.m_dropPrefab.name : it.m_shared.m_name;
                if (n != null && n.IndexOf("shield", System.StringComparison.OrdinalIgnoreCase) >= 0) return it;
            }
            return null;
        }

        // ---------- Healer ----------

        /// <summary>Medic: pours meads below this share of health.</summary>
        public static float HealBelow(Villager v, float usual) => Has(v, Path.Medic) ? Mathf.Max(usual, 0.7f) : usual;

        /// <summary>How far a healer notices a hurt friend: 30 m, a Medic 60, and never less than its staff reaches.</summary>
        public static float HealRange(Villager v) => Mathf.Max(Has(v, Path.Medic) ? 60f : 30f, EirStaffs.Reach(v));

        /// <summary>Medic: health added to each mead it pours.</summary>
        public static float MeadBonus(Villager v) => Has(v, Path.Medic) ? 10f : 0f;

        /// <summary>Medic: its wait for each friend, times this (60 s becomes 45).</summary>
        public static float MeadWait(Villager v) => Has(v, Path.Medic) ? 0.75f : 1f;

        /// <summary>Warder: the support staff's wait, times this.</summary>
        public static float SupportWait(Villager v) => Has(v, Path.Warder) ? 0.75f : 1f;

        /// <summary>Apothecary: true when this mead isn't used up (a quarter of the time).</summary>
        public static bool KeepsMead(Villager v) => Has(v, Path.Apothecary) && Random.value < 0.25f;

        // ---------- the hit (DamagePath) ----------

        /// <summary>
        /// A hit on a creature (not a villager or a player), on the game that runs it: the Spotter's mark, for anyone of
        /// that group. The attacker's own paths were added to the hit already, where it was made (OnVillagerStrike).
        /// </summary>
        internal static void OnCreatureHit(Character target, HitData hit)
        {
            if (!On || target == null || hit == null || target.IsPlayer() || hit.GetTotalDamage() <= 0f) return;
            Character a = hit.GetAttacker();
            if (a == null) return;
            long owner = a is Player p ? p.GetPlayerID() : a.GetComponent<Villager>() is Villager v && v.IsValid ? v.OwnerId : 0L;
            if (SpottedFor(target, owner)) hit.ApplyModifier(1.1f);
        }

        /// <summary>
        /// A villager's hit on a creature, on the game where it's made (FocusFire's patch on Character.Damage), before it's
        /// sent to the game that runs the creature: the attacker's paths. Worked out over there, a Brawler's and a
        /// Stormcaller's enemies weren't counted, and a Berserker's heal and a Duelist's stagger were skipped, so these
        /// paths did nothing beside a friend whose game ran the enemy.
        /// </summary>
        internal static void OnVillagerStrike(Character target, HitData hit, Character a)
        {
            if (!On || target == null || hit == null || a == null || target.IsPlayer() || hit.GetTotalDamage() <= 0f) return;
            Villager v = a.GetComponent<Villager>();
            if (v == null || !v.IsValid || target.GetComponent<Villager>() != null) return;
            if (!ActiveRole(v, out CombatRole.Role r)) return;
            float f = 1f;
            float d = Vector3.Distance(v.transform.position, target.transform.position);
            bool ranged = hit.m_skill == Skills.SkillType.Bows || hit.m_skill == Skills.SkillType.Crossbows;
            bool magic = hit.m_skill == Skills.SkillType.ElementalMagic;
            switch (r)
            {
                case CombatRole.Role.Melee:
                    if (Has(v, Path.Brawler) && Threats.CountNear(v.transform.position, 3f) >= 2) { f *= 1.15f; hit.m_staggerMultiplier *= 1.5f; }
                    if (v.IsRunHere)
                    {
                        int id = v.GetInstanceID();
                        if (s_staggerNext.TryGetValue(id, out float until))
                        {
                            s_staggerNext.Remove(id);
                            if (Time.time <= until) hit.m_staggerMultiplier *= 2f;
                        }
                        if (Has(v, Path.Berserker) && HealthShare(v.m_humanoid) < 0.25f)
                            v.m_humanoid.Heal(v.m_humanoid.GetMaxHealth() * 0.025f, true);
                    }
                    break;
                case CombatRole.Role.Archer:
                    if (ranged && d > 15f && Has(v, Path.Sharpshooter)) f *= 1.25f;
                    if (ranged && d <= 8f && Has(v, Path.Bowfighter)) f *= 1.25f;
                    if (Has(v, Path.Ranger))
                    {
                        Character after = EnemyTargets.TargetOf(target); // also when another game runs it
                        if (after != null && after != a) f *= 1.2f;
                    }
                    break;
                case CombatRole.Role.Mage:
                    if (magic && Has(v, Path.Stormcaller) && Threats.CountNear(target.transform.position, 6f) >= 3) f *= 1.2f;
                    if (magic && d <= 6.5f && Has(v, Path.Battlemage)) f *= 1.15f;
                    if (Has(v, Path.Frostbinder) && FriendNear(target.transform.position, v, 4f)) { f *= 1.15f; hit.m_pushForce *= 2f; }
                    break;
            }
            if (f != 1f) hit.ApplyModifier(f);
        }

        /// <summary>A friend of this villager's (you or one of your villagers, not itself) within r of a point.</summary>
        private static bool FriendNear(Vector3 at, Villager v, float r)
        {
            float r2 = r * r;
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == v.OwnerId && !p.IsDead() && (p.transform.position - at).sqrMagnitude <= r2) return true;
            foreach (Villager o in Villager.Instances)
                if (o != null && o != v && o.IsValid && o.OwnerId == v.OwnerId && !o.IsDown && (o.transform.position - at).sqrMagnitude <= r2) return true;
            return false;
        }

        /// <summary>A hit on one of your villagers, on the game that runs them: Vanguard, Holdfast and a Protector nearby.</summary>
        internal static void OnVillagerHit(Villager hurt, HitData hit)
        {
            if (!On || hurt == null || hit == null || !hurt.IsRunHere) return;
            float f = TakenFactor(hurt);
            if (Shielded(hurt.m_humanoid, hurt.OwnerId)) f *= 0.85f;
            if (f != 1f) hit.ApplyModifier(f);
        }

        /// <summary>A hit on a player: a Protector of theirs nearby with its shield up.</summary>
        internal static void OnPlayerHit(Player p, HitData hit)
        {
            if (!On || p == null || hit == null) return;
            Character a = hit.GetAttacker();
            if (a == null || a.IsPlayer()) return; // not for one player hitting another
            if (Shielded(p, p.GetPlayerID())) hit.ApplyModifier(0.85f);
        }
    }
}
