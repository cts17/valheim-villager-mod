using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Short orders from the settlement panel and the companion wheel. Each lives on the villager's
    /// saved data, set by the game that runs it (through the VLG_Command message), so it holds when the runner changes.
    /// </summary>
    internal static class Orders
    {
        public static readonly int K_GatherAt = "vlg_gather_at".GetStableHashCode();   // ticks; "come here" for 20 s
        public static readonly int K_GatherPos = "vlg_gather_pos".GetStableHashCode();

        // the companion wheel.
        public static readonly int K_AttackUser = "vlg_attack_u".GetStableHashCode();  // the creature you pointed at (its ZDOID in two parts)
        public static readonly int K_AttackId = "vlg_attack_i".GetStableHashCode();
        public static readonly int K_AttackAt = "vlg_attack_at".GetStableHashCode();   // ticks; the order holds 30 s or until it dies
        public const string K_Form = "vlg_form";            // 0 auto, 1 wedge, 2 column, 3 ring, 4 spread out

        public static readonly int K_BreakAt = "vlg_break_at".GetStableHashCode();     // ticks; "break off" from the wheel or G

        public enum Cmd { Gather = 0, Attack = 1, ClearAttack = 2, DrinkHeal = 3, BreakOff = 4, GoTo = 5, Sit = 6, Store = 7, Work = 8, CopyWork = 9, CopyPick = 10, GetReady = 11 } // pointing

        public const float AttackSeconds = 30f;

        /// <summary>The creature you told this villager to attack, while the order is fresh and it's alive and loaded.</summary>
        public static Character AttackTarget(Villager v)
        {
            if (v == null || !v.IsValid) return null;
            if (SecondsSince(v.Zdo.GetLong(K_AttackAt, 0L)) > AttackSeconds) return null;
            var id = new ZDOID(v.Zdo.GetLong(K_AttackUser, 0L), (uint)v.Zdo.GetLong(K_AttackId, 0L));
            Character c = Net.Find<Character>(id);
            return c != null && !c.IsDead() ? c : null;
        }

        /// <summary>True for `BreakOffSeconds` after you told them to break off (the wheel, or calling them back with G).</summary>
        public static bool BreakingOff(Villager v) =>
            v != null && v.IsValid && SecondsSince(v.Zdo.GetLong(K_BreakAt, 0L)) < Mathf.Max(0f, VillagerConfig.BreakOffSeconds.Value);

        /// <summary>The Defensive stance: holding back.</summary>
        public static bool HoldBack(Villager v) => Stances.Of(v) == Stances.Stance.Defensive;
        // switches in a villager's panel (0 or unset = on; 1 = off).
        public const string K_NoMeads = "vlg_nomeads";      // they don't drink meads on their own
        public const string K_NoThrow = "vlg_nothrow";      // they don't throw their spear
        public const string K_NoCatchUp = "vlg_nocatchup";  // they aren't brought to you when left far behind
        public const string K_WaitForYou = "vlg_waitforyou"; // they start no fight: they wait for your first hit (or an attack)

        /// <summary>True when one of the panel's switches above is turned off for this villager.</summary>
        public static bool IsOff(Villager v, string key) => v != null && v.IsValid && v.Zdo.GetInt(key, 0) != 0;

        public static int Form(Villager v) => v != null && v.IsValid ? Mathf.Clamp(v.Zdo.GetInt(K_Form, 0), 0, 4) : 0;

        /// <summary>Sets a standing order (hold back, formation) on one of your villagers.</summary>
        public static bool Set(Player p, Villager v, string key, int value)
        {
            if (v == null || !v.IsValid || p == null || !v.IsMine(p) || v.CurrentMode == Villager.Mode.Wild) return false;
            if (!Settable(key)) return false;
            v.m_nview.InvokeRPC("VLG_SetOrder", key, value);
            return true;
        }

        /// <summary>The standing orders the wheel and the panel may set (a trader's biome, the stance).</summary>
        internal static bool Settable(string key) =>
            key == K_Form || key == TraderBiomes.K_Biome || key == Stances.K_Stance
            || key == K_NoMeads || key == K_NoThrow || key == K_NoCatchUp || key == K_WaitForYou;

        public const float GatherSeconds = 20f;

        internal static long Now => ZNet.instance != null ? ZNet.instance.GetTime().Ticks : 0L;
        internal static float SecondsSince(long ticks) => ticks == 0L ? float.MaxValue : (Now - ticks) / 10000000f;

        /// <summary>True while a "come here" order is fresh; pos is where to go.</summary>
        public static bool GatherActive(Villager v, out Vector3 pos)
        {
            pos = Vector3.zero;
            if (v == null || !v.IsValid) return false;
            if (SecondsSince(v.Zdo.GetLong(K_GatherAt, 0L)) > GatherSeconds) return false;
            pos = v.Zdo.GetVec3(K_GatherPos, v.transform.position);
            return true;
        }

        /// <summary>Asks the villager's runner to carry out an order. Only your own villagers take orders.</summary>
        public static bool Send(Player p, Villager v, Cmd cmd, Vector3 pos, ZDOID target)
        {
            if (v == null || !v.IsValid || p == null) return false;
            if (!v.IsMine(p) || v.CurrentMode == Villager.Mode.Wild) return false;
            v.m_nview.InvokeRPC("VLG_Command", (int)cmd, target.UserID, (long)target.ID, pos);
            return true;
        }
    }
}
