using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Prestige. A level 20 villager can start again from PrestigeLevel (5) with no experience, and in return
    /// keep one of their paths for good (it counts at any level; at most MaxKeptSpecs) or swap one trait for another.
    /// Each prestige needs their settlement at a tier (PrestigeTiers: Hamlet, Settlement, Village, Town by default); a
    /// companion with no home uses the settlement you're standing in. With PrestigeRaises on, prestige can raise a
    /// settlement too, so each needs no more than the tier the one before it reaches (PrestigeRules). Boss kill counts start again, so each boss in their
    /// band pays in full once more. The number of prestiges shows after their name (I to IV) and is kept through death.
    /// Asked for from the Prestige window; done by the game that runs the villager.
    /// </summary>
    internal static class Prestige
    {
        internal const string K_Count = "vlg_prestige";
        private static readonly int K = K_Count.GetStableHashCode();
        internal const string Rpc = "VLG_Prestige";
        public const int KeepPath = 0, SwapTrait = 1, Nothing = 2;
        private static readonly string[] s_roman = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII" };

        public static bool On => Leveling.On && VillagerConfig.PrestigeOn.Value;

        public static int Count(Villager v) => v != null && v.IsValid ? Mathf.Max(0, v.Zdo.GetInt(K, 0)) : 0;

        /// <summary>" II" after their name, or "".</summary>
        public static string Mark(Villager v)
        {
            int n = Count(v);
            return n <= 0 ? "" : " " + (n < s_roman.Length ? s_roman[n] : n.ToString());
        }

        /// <summary>The settlement tier each prestige needs (0-based tiers), from PrestigeTiers (1-based).</summary>
        private static int[] Needs()
        {
            var l = new System.Collections.Generic.List<int>();
            foreach (string part in (VillagerConfig.PrestigeTiers.Value ?? "").Split(','))
                if (int.TryParse(part.Trim(), out int n)) l.Add(Mathf.Clamp(n - 1, 0, Tiers.Top));
            if (l.Count == 0) l.AddRange(new[] { Tiers.Hamlet, Tiers.Settled, Tiers.Village, Tiers.Town });
            return l.ToArray();
        }

        public static int Max => Needs().Length;

        /// <summary>The tier that counts for this villager: their home's, or for a companion without one the settlement you stand in.</summary>
        private static bool TierFor(Villager v, Player p, out int tier)
        {
            tier = Tiers.Top;
            if (!Tiers.On) return true;
            SettlementBanner b = Tiers.HomeOf(v);
            if (b == null && p != null) b = SettlementBanner.FindCovering(p.transform.position);
            if (b == null) return false;
            tier = Tiers.Of(b);
            return true;
        }

        /// <summary>Whether this player may prestige this villager now, and why not.</summary>
        public static bool Can(Villager v, Player p, out string why)
        {
            why = "";
            if (!On) { why = "Prestige is off (PrestigeOn)"; return false; }
            if (v == null || !v.IsValid) { why = "No villager"; return false; }
            if (p == null || !v.IsMine(p)) { why = "Only their owner can"; return false; }
            int n = Count(v);
            int[] needs = Needs();
            if (n >= needs.Length) { why = $"{v.VName} has prestiged as often as anyone can ({needs.Length})"; return false; }
            if (Leveling.Level(v) < Leveling.MaxLevel) { why = $"Reach level {Leveling.MaxLevel} first"; return false; }
            if (!TierFor(v, p, out int tier)) { why = "Stand in one of your settlements (they have no home)"; return false; }
            int need = PrestigeRules.TierForNext(n, needs[n], Tiers.ByPrestigeOn);
            if (tier < need) { why = $"Prestige {Roman(n + 1)} needs a {Tiers.Name(need)}"; return false; }
            return true;
        }

        public static string Roman(int n) => n > 0 && n < s_roman.Length ? s_roman[n] : n.ToString();

        public static void Request(Villager v, int choice, int a, int b)
        {
            Player p = Player.m_localPlayer;
            if (!Can(v, p, out string why)) { if (p != null) p.Message(MessageHud.MessageType.Center, why); return; }
            v.m_nview.InvokeRPC(Rpc, choice, a, b);
        }

        /// <summary>On the game that runs the villager.</summary>
        internal static void RPC_Prestige(Villager v, long sender, int choice, int a, int b)
        {
            if (!On || v == null || !v.IsRunHere) return;
            int n = Count(v);
            if (n >= Max || Leveling.Level(v) < Leveling.MaxLevel) return;

            string gift = "";
            if (choice == KeepPath && a >= 0 && Specialisations.KeptCount(v) < Mathf.Max(0, VillagerConfig.MaxKeptSpecs.Value)
                && Specialisations.Keepable(v).Contains((Specialisations.Path)a))
            {
                Specialisations.Prestige(v, a);
                gift = $"kept the {Specialisations.Name((Specialisations.Path)a)} path for good";
            }
            else
            {
                Specialisations.Prestige(v, -1);
                if (choice == SwapTrait && Traits.Swap(v, (Traits.T)a, (Traits.T)b))
                    gift = $"became {Traits.Name((Traits.T)b)} instead of {Traits.Name((Traits.T)a)}";
            }

            v.Zdo.Set(K, n + 1);
            foreach (string k in BossXp.CountKeys) v.Zdo.Set(k, 0);
            Leveling.Set(v, Mathf.Clamp(VillagerConfig.PrestigeLevel.Value, 1, Leveling.MaxLevel - 1));

            string news = $"{v.VName} took prestige {Roman(n + 1)}" + (gift.Length > 0 ? $" and {gift}" : "");
            if (v.HasHome) Saga.Note(v.HomePos, news);
            Mood.Add(v, Mood.Level, $"took prestige {Roman(n + 1)}", 10f, 2f);
            Net.Tell(v.OwnerId, news, true);
        }
    }
}
