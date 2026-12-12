namespace Villagers
{
    /// <summary>
    /// 0.30.0: how keen a follower is to fight. Idea from Innangard's follower stances; written fresh here.
    ///  - Normal: as before 0.30.0. Fights what's after you, your villagers or itself, then the nearest enemy.
    ///  - Aggressive: goes after every enemy in a wider ring, and chases a little further from you.
    ///  - Defensive: the old "hold back" order. Blocks, lets enemies come to it, and only fights what's after you,
    ///    your villagers or itself.
    ///  - Passive: starts no fights. When something comes at it, it backs off toward you and blocks.
    ///    A creature you point at with the wheel's "Attack my target" is still fought.
    /// The stance is kept on the villager's saved data, so it holds when another game runs the villager.
    /// It counts while the villager follows you or waits; at work, guards and workers fight as their job says.
    /// </summary>
    internal static class Stances
    {
        public enum Stance { Normal = 0, Aggressive = 1, Defensive = 2, Passive = 3 }

        public const string K_Stance = "vlg_stance";
        public const int Count = 4;

        public static readonly string[] Names = { "Normal", "Aggressive", "Defensive", "Passive" };

        public static readonly string[] Tips =
        {
            "Fights what's after you, the others or itself, then the nearest enemy",
            "Goes after every enemy nearby and chases a little further",
            "Blocks and lets enemies come; only fights what's after you, the others or itself",
            "Starts no fights; backs off toward you and blocks when something comes at it"
        };

        /// <summary>The game item that stands for each stance on the wheel.</summary>
        public static readonly string[] Icons = { "SwordIron", "AxeBronze", "ShieldWood", "Feathers" };

        /// <summary>This villager's stance. Before 0.30.0 "hold back" was its own order; that reads as Defensive.</summary>
        public static Stance Of(Villager v)
        {
            if (v == null || !v.IsValid) return Stance.Normal;
            int s = v.Zdo.GetInt(K_Stance, 0);
            if (s <= 0 || s >= Count) return v.Zdo.GetInt(Orders.K_HoldBack, 0) == 1 ? Stance.Defensive : Stance.Normal;
            return (Stance)s;
        }

        public static string Name(Stance s) => Names[(int)s];

        /// <summary>True while the stance counts: following or waiting.</summary>
        public static bool Applies(Villager v) =>
            v != null && v.IsValid && (v.CurrentMode == Villager.Mode.Follow || v.CurrentMode == Villager.Mode.Wait);

        /// <summary>The stance that counts now: Normal at work.</summary>
        public static Stance Active(Villager v) => Applies(v) ? Of(v) : Stance.Normal;
    }
}
