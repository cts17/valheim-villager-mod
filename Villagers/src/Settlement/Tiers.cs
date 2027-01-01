using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Settlement tiers: Camp, Outpost, Homestead, Hamlet, Settlement, Village, Town. A settlement starts as a Camp and is
    /// raised a tier at a time, each after a boss (TierBosses) and a short checklist, or by a companion's prestige (PrestigeRaises).
    /// With SettlementRenown on, the settlement's own renown takes the place of that list (Renown). With SettlementTree on,
    /// it chooses for itself what opens (Tree). Without, each tier opens jobs and building
    /// roles, more villagers at work, a bigger Range, and some of the settlement's systems (newcomers and evenings at
    /// Outpost; patrol routes, the Dock with every trip sent from it, and the first trader at Homestead; the Priest, the Bard, a second trader
    /// and better Bailiff training at Hamlet). A tier never goes down.
    ///
    /// Kept on the settlement stone (vlg_tier) and written by the stone's game; anyone who may raise it asks by RPC. With
    /// SettlementTiers off every settlement counts as a Town with no worker limit.
    /// </summary>
    internal static class Tiers
    {
        public const int Camp = 0, Outpost = 1, Homestead = 2, Hamlet = 3, Settled = 4, Village = 5, Town = 6, Top = Town;
        public const int Count = Top + 1;
        internal static readonly int K_Tier = "vlg_tier".GetStableHashCode();
        internal const string RaiseRpc = "VLG_RaiseTier";

        private static readonly string[] s_names = { "Camp", "Outpost", "Homestead", "Hamlet", "Settlement", "Village", "Town" };
        public static string Name(int tier) => s_names[Mathf.Clamp(tier, 0, Top)];

        public static bool On => VillagerConfig.SettlementTiers != null && VillagerConfig.SettlementTiers.Value;

        // ---------- what each tier opens ----------

        /// <summary>The tier a job opens at. Folded jobs go with the job they fold into.</summary>
        public static int JobTier(Villager.JobType j)
        {
            switch (j)
            {
                case Villager.JobType.Woodcutter:
                case Villager.JobType.Gatherer:
                case Villager.JobType.Hunter:
                case Villager.JobType.Cook:
                    return Camp;
                case Villager.JobType.Farmer:
                case Villager.JobType.Fisher:
                case Villager.JobType.Miner:
                case Villager.JobType.Tanner:
                case Villager.JobType.Blacksmith:
                case Villager.JobType.Stoker:
                case Villager.JobType.Keeper:
                case Villager.JobType.Apothecary:
                    return Outpost;
                case Villager.JobType.Brewer:
                case Villager.JobType.Trader:
                case Villager.JobType.Bailiff:
                case Villager.JobType.Guard:
                    return Homestead;
                default:
                    return Hamlet; // Priest, Bard
            }
        }

        /// <summary>The tier a building sign's role opens at.</summary>
        public static int RoleTier(RoleSign.Role r)
        {
            switch (r)
            {
                case RoleSign.Role.House:
                case RoleSign.Role.Storehouse:
                    return Camp;
                case RoleSign.Role.Tavern:
                case RoleSign.Role.Blacksmith:
                case RoleSign.Role.Smelter:
                case RoleSign.Role.Tannery:
                case RoleSign.Role.Farm:
                case RoleSign.Role.Apothecary:
                    return Outpost;
                case RoleSign.Role.GreatHall:
                case RoleSign.Role.Market:
                case RoleSign.Role.Dock:
                case RoleSign.Role.Barracks:
                    return Homestead;
                default:
                    return Hamlet; // Religious site
            }
        }

        public static bool JobOpen(Villager.JobType j, int tier) => !On || JobTier(j) <= tier;
        public static bool RoleOpen(RoleSign.Role r, int tier) => !On || RoleTier(r) <= tier;

        /// <summary>Whether this settlement has the job open: by its tier, or by its tree with that on. True outside a settlement.</summary>
        public static bool JobOpen(Villager.JobType j, SettlementBanner b) => !On || (Tree.On ? Tree.HasJob(b, j) : JobOpen(j, Of(b)));
        public static bool RoleOpen(RoleSign.Role r, SettlementBanner b) => !On || (Tree.On ? Tree.HasRole(b, r) : RoleOpen(r, Of(b)));
        /// <summary>The same for a feature: its choice on the tree, or the tier it opens at without one.</summary>
        public static bool Opens(SettlementBanner b, string id, int tier) => !On || (Tree.On ? Tree.Has(b, id) : Of(b) >= tier);
        public static string JobWhen(Villager.JobType j) => Tree.On ? Tree.OnTheTree : OpensAt(JobTier(j));
        public static string RoleWhen(RoleSign.Role r) => Tree.On ? Tree.OnTheTree : OpensAt(RoleTier(r));

        /// <summary>"Opens at Village", for greyed buttons and refusals.</summary>
        public static string OpensAt(int tier) => "Opens at " + Name(tier);

        // ---------- a settlement's tier ----------

        /// <summary>The stone's tier (Town when tiers are off; a missing stone locks nothing).</summary>
        public static int Of(SettlementBanner b)
        {
            if (!On || b == null) return Top;
            ZNetView nv = b.NView;
            if (nv == null || !nv.IsValid()) return Top;
            return Mathf.Clamp(nv.GetZDO().GetInt(K_Tier, Camp), Camp, Top);
        }

        /// <summary>The stone's own tier with tiers on or off (for the panel's card).</summary>
        public static int Stored(SettlementBanner b)
        {
            ZNetView nv = b != null ? b.NView : null;
            return nv != null && nv.IsValid() ? Mathf.Clamp(nv.GetZDO().GetInt(K_Tier, Camp), Camp, Top) : Camp;
        }

        public static SettlementBanner HomeOf(Villager v) => v != null && v.IsValid && v.HasHome ? SettlementBanner.FindAtHome(v.HomePos) : null;

        /// <summary>The tier of the settlement a villager lives in (Town when they have none).</summary>
        public static int Of(Villager v) => Of(HomeOf(v));

        /// <summary>The tier of the settlement covering this spot (Town outside any).</summary>
        public static int At(Vector3 pos) => Of(BannerAt(pos));

        public static SettlementBanner BannerAt(Vector3 pos) => SettlementBanner.FindAtHome(pos) ?? SettlementBanner.FindCovering(pos);

        // ---------- limits ----------

        // Parsed once for each value of the setting: Range is asked for every villager, often.
        private static string s_capsText, s_rangeText;
        private static int[] s_caps, s_ranges;

        private static string s_renownCapsText;
        private static int[] s_renownCaps;

        private static int[] RenownCaps()
        {
            string t = VillagerConfig.RenownWorkerCaps.Value;
            if (s_renownCaps == null || t != s_renownCapsText) { s_renownCapsText = t; s_renownCaps = Numbers(t, new[] { 3, 6, 9, 12, 16, 20, 25 }); }
            return s_renownCaps;
        }

        private static int[] Caps()
        {
            string t = VillagerConfig.TierWorkerCaps.Value;
            if (s_caps == null || t != s_capsText) { s_capsText = t; s_caps = Numbers(t, new[] { 3, 6, 9, 12, 15, 18, 21 }); }
            return s_caps;
        }

        private static int[] Ranges()
        {
            string t = VillagerConfig.TierRanges.Value;
            if (s_ranges == null || t != s_rangeText) { s_rangeText = t; s_ranges = Numbers(t, new[] { 40, 60, 80, 100, 115, 130, 150 }); }
            return s_ranges;
        }

        private static int[] Numbers(string text, int[] fallback)
        {
            var list = new List<int>();
            foreach (string part in (text ?? "").Split(','))
                if (int.TryParse(part.Trim(), out int n)) list.Add(n);
            if (list.Count == 0) return fallback;
            while (list.Count < Count) list.Add(list[list.Count - 1]);
            return list.ToArray();
        }

        private static readonly string[] s_lateBosses = { "defeated_dragon", "defeated_goblinking", "defeated_queen", "defeated_fader" };

        /// <summary>Later bosses beaten (Moder, Yagluth, the Queen, Fader).</summary>
        public static int LateBosses()
        {
            int n = 0;
            // a boss needed to raise a tier counts there, not again here (by default only Fader is left)
            var used = new HashSet<string>();
            for (int t = Outpost; t <= Top; t++) { BossFor(t, out _, out string key); if (key.Length > 0) used.Add(key); }
            foreach (string k in s_lateBosses) if (!used.Contains(k) && Progression.Has(k)) n++;
            return n;
        }

        /// <summary>Villagers who may be at work in a settlement of this tier.</summary>
        public static int WorkerCap(int tier)
        {
            if (!On) return int.MaxValue;
            if (Renown.On) return Mathf.Max(1, RenownCaps()[Mathf.Clamp(tier, 0, Top)]); // bosses give renown instead of places
            int[] caps = Caps();
            int cap = Mathf.Max(1, caps[Mathf.Clamp(tier, 0, Top)]);
            if (tier >= Town) cap += Mathf.Max(0, VillagerConfig.LateBossWorkers.Value) * LateBosses();
            return cap;
        }

        /// <summary>The top of the Range slider at this tier.</summary>
        public static float RangeCap(int tier)
        {
            if (!On) return SettlementBanner.MaxRange;
            int[] r = Ranges();
            return Mathf.Clamp(r[Mathf.Clamp(tier, 0, Top)], SettlementBanner.MinRange, SettlementBanner.MaxRange);
        }

        /// <summary>Traders who may work in a settlement of this tier: one where traders open, and one more each tier after.</summary>
        public static int TraderCap(int tier)
        {
            if (!On) return int.MaxValue;
            int from = JobTier(Villager.JobType.Trader);
            return tier < from ? 0 : tier - from + 1;
        }

        public static int TraderCap(SettlementBanner b) => On && Tree.On ? Tree.Traders(b) : TraderCap(Of(b));


        // ---------- who works here ----------

        /// <summary>Villagers at work at this stone (loaded on this game).</summary>
        public static List<Villager> Workers(SettlementBanner b)
        {
            var list = new List<Villager>();
            if (b == null) return list;
            Vector3 at = b.transform.position;
            foreach (Villager v in Villager.Instances)
                if (v && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.HasHome && Vector3.Distance(v.HomePos, at) < 3f)
                    list.Add(v);
            return list;
        }

        private class Ranks { public float Until; public readonly List<ZDOID> Ids = new List<ZDOID>(); }
        private static readonly Dictionary<SettlementBanner, Ranks> s_ranks = new Dictionary<SettlementBanner, Ranks>();

        internal static void ResetWorld() { s_ranks.Clear(); s_traderRanks.Clear(); }

        /// <summary>
        /// A villager's place among the stone's workers, the same on every game (by their ids), so the ones past the
        /// worker limit are always the same ones. Worked out at most every 2 s per stone.
        /// </summary>
        private static int Rank(SettlementBanner b, Villager v, System.Func<Villager, bool> which, Dictionary<SettlementBanner, Ranks> cache)
        {
            if (!cache.TryGetValue(b, out Ranks r)) cache[b] = r = new Ranks();
            if (Time.time >= r.Until)
            {
                r.Until = Time.time + 2f;
                r.Ids.Clear();
                foreach (Villager w in Workers(b)) if (which(w)) r.Ids.Add(w.Zdo.m_uid);
                r.Ids.Sort((x, y) => x.UserID != y.UserID ? x.UserID.CompareTo(y.UserID) : x.ID.CompareTo(y.ID));
            }
            return r.Ids.IndexOf(v.Zdo.m_uid);
        }

        private static readonly Dictionary<SettlementBanner, Ranks> s_traderRanks = new Dictionary<SettlementBanner, Ranks>();

        /// <summary>
        /// Why this worker may not work now, or "". Past the stone's worker limit, a job not open yet, or a trader past the
        /// trader limit.
        /// </summary>
        public static string Blocked(Villager v, Villager.JobType job)
        {
            if (!On) return "";
            SettlementBanner b = HomeOf(v);
            if (b == null) return "";
            int tier = Of(b);
            int cap = WorkerCap(tier);
            int rank = Rank(b, v, w => true, s_ranks);
            if (rank >= cap) return $"{Name(tier)} limit: {cap}";
            if (!JobOpen(job, b)) return Tree.On ? $"{Villager.JobName(job)} isn't unlocked on the Tree" : $"{Villager.JobName(job)} opens at {Name(JobTier(job))}";
            if (job == Villager.JobType.Trader)
            {
                int traders = TraderCap(b);
                int at = Rank(b, v, w => w.Holds(Villager.JobType.Trader), s_traderRanks);
                if (traders <= 0 || at >= traders) return traders <= 0 ? "Traders open at " + Name(JobTier(Villager.JobType.Trader)) : $"{Name(tier)}: {traders} trader{(traders == 1 ? "" : "s")}";
            }
            return "";
        }

        // ---------- raising ----------

        /// <summary>The boss's game key for a name in TierBosses ("" for none).</summary>
        public static string BossKey(string name)
        {
            switch ((name ?? "").Trim().ToLowerInvariant())
            {
                case "": case "none": return "";
                case "eikthyr": return "defeated_eikthyr";
                case "elder": case "theelder": case "the elder": return "defeated_gdking";
                case "bonemass": return "defeated_bonemass";
                case "moder": return "defeated_dragon";
                case "yagluth": return "defeated_goblinking";
                case "queen": case "seekerqueen": case "the queen": return "defeated_queen";
                case "fader": return "defeated_fader";
                default: return name.Trim();
            }
        }

        private static readonly string[] s_bossDefault = { "eikthyr", "elder", "bonemass", "moder", "yagluth", "queen" };

        /// <summary>The boss for raising to this tier (1 to 6), as a name and a key.</summary>
        public static void BossFor(int next, out string name, out string key)
        {
            string[] parts = (VillagerConfig.TierBosses.Value ?? "").Split(',');
            int i = Mathf.Clamp(next - 1, 0, s_bossDefault.Length - 1);
            string raw = i < parts.Length && parts[i].Trim().Length > 0 ? parts[i].Trim() : s_bossDefault[i];
            key = BossKey(raw);
            switch (key)
            {
                case "": name = ""; break;
                case "defeated_eikthyr": name = "Eikthyr"; break;
                case "defeated_gdking": name = "the Elder"; break;
                case "defeated_bonemass": name = "Bonemass"; break;
                case "defeated_dragon": name = "Moder"; break;
                case "defeated_goblinking": name = "Yagluth"; break;
                case "defeated_queen": name = "the Queen"; break;
                case "defeated_fader": name = "Fader"; break;
                default: name = raw; break;
            }
        }

        public struct Item { public string Text; public bool Done; }

        /// <summary>What raising this stone to the next tier needs, ticked or not.</summary>
        public static List<Item> Checklist(SettlementBanner b, int next)
        {
            var list = new List<Item>();
            if (b == null || next < Outpost || next > Top) return list;
            if (Renown.On)
            {
                // no building by name: each new one gives renown instead, so every settlement may grow its own way
                int need = Renown.NeedOf(next), have = Renown.Of(b);
                if (need > 0) list.Add(new Item { Text = $"Renown {have}/{need}", Done = have >= need });
                List<Villager> here = Workers(b);
                here.AddRange(Party.Visiting(b)); // companions who live here count too, as below
                int want = RenownRules.WorkersFor(next);
                if (VillagerConfig.TierChecklist.Value) list.Add(new Item { Text = $"Workers {here.Count}/{want}", Done = here.Count >= want });
                return list;
            }
            BossFor(next, out string boss, out string key);
            if (key.Length > 0) list.Add(new Item { Text = $"{boss} beaten", Done = Progression.Has(key) });
            if (!VillagerConfig.TierChecklist.Value) return list;

            Settlement s = Settlement.For(b.transform.position, b.Range);
            List<Villager> workers = Workers(b);
            workers.AddRange(Party.Visiting(b)); // companions who live here, home with you: they count too
            int Count(Villager.JobType j) { int n = 0; foreach (Villager w in workers) if (w.Holds(j)) n++; return n; }
            void Need(string text, bool done) => list.Add(new Item { Text = text, Done = done });
            void Happy(int pct)
            {
                float happy = 0f;
                foreach (Villager w in workers) happy += Needs.Happiness(w);
                int avg = workers.Count > 0 ? Mathf.RoundToInt(happy / workers.Count) : 0;
                Need($"Happiness {avg}/{pct} %", VillagerConfig.NeedsOn.Value ? workers.Count > 0 && avg >= pct : true);
            }

            switch (next)
            {
                case Outpost:
                {
                    int beds = 0;
                    foreach (RoleSign sign in s.Signs) if (sign && sign.CurrentRole == RoleSign.Role.House) beds += sign.BedCount;
                    Need($"House, beds {beds}/4", beds >= 4);
                    Need($"Workers {workers.Count}/3", workers.Count >= 3);
                    break;
                }
                case Homestead:
                {
                    Need("Tavern", s.HasRole(RoleSign.Role.Tavern));
                    Need("Blacksmith, forge", HasForge(s));
                    Need($"Workers {workers.Count}/6", workers.Count >= 6);
                    Happy(60);
                    break;
                }
                case Hamlet:
                {
                    Need("Market, trader", s.HasRole(RoleSign.Role.Market) && Count(Villager.JobType.Trader) > 0);
                    int guards = Count(Villager.JobType.Guard);
                    Need($"Barracks, guards {guards}/2", s.HasRole(RoleSign.Role.Barracks) && guards >= 2);
                    Need($"Workers {workers.Count}/10", workers.Count >= 10);
                    break;
                }
                // the three new tiers
                case Settled:
                {
                    Need("Religious site, Priest", s.HasRole(RoleSign.Role.ReligiousSite) && Count(Villager.JobType.Priest) > 0);
                    Need("Bard", Count(Villager.JobType.Bard) > 0);
                    Need($"Workers {workers.Count}/12", workers.Count >= 12);
                    Happy(65);
                    break;
                }
                case Village:
                {
                    int traders = Count(Villager.JobType.Trader), guards = Count(Villager.JobType.Guard);
                    Need($"Traders {traders}/3", traders >= 3);
                    Need($"Guards {guards}/3", guards >= 3);
                    Need("Dock", s.HasRole(RoleSign.Role.Dock));
                    Need($"Workers {workers.Count}/14", workers.Count >= 14);
                    break;
                }
                case Town:
                {
                    int guards = Count(Villager.JobType.Guard);
                    Need($"Guards {guards}/4", guards >= 4);
                    Need($"Workers {workers.Count}/16", workers.Count >= 16);
                    Happy(75);
                    break;
                }
            }
            return list;
        }

        private static bool HasForge(Settlement s)
        {
            foreach (CraftingStation c in s.PiecesWith<CraftingStation>())
            {
                if (!c || Utils.GetPrefabName(c.gameObject) != "forge") continue;
                foreach (RoleSign sign in s.Signs)
                    if (sign && sign.CurrentRole == RoleSign.Role.Blacksmith && sign.Covers(c.transform.position)) return true;
            }
            return false;
        }

        public static bool Ready(SettlementBanner b, int next)
        {
            if (next > Top) return false;
            foreach (Item i in Checklist(b, next)) if (!i.Done) return false;
            return true;
        }

        // ---------- raising by a companion's prestige ----------

        public static bool ByPrestigeOn => On && Prestige.On && VillagerConfig.PrestigeRaises.Value;

        /// <summary>The highest prestige among this player's villagers who follow them or work at this stone.</summary>
        public static int BestPrestige(Player p, SettlementBanner b)
        {
            int best = 0;
            if (p == null || b == null) return best;
            Vector3 at = b.transform.position;
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || !v.IsMine(p)) continue;
                if (v.CurrentMode == Villager.Mode.Follow || (v.CurrentMode == Villager.Mode.Work && v.HasHome && Vector3.Distance(v.HomePos, at) < 3f))
                    best = Mathf.Max(best, Prestige.Count(v));
            }
            return best;
        }

        /// <summary>The one line that stands in for the whole checklist: a companion's prestige, and from Settlement on the boss. With renown on, only for the villagers.</summary>
        public static Item PrestigeItem(Player p, SettlementBanner b, int next)
        {
            int need = PrestigeRules.Needed(next);
            string text = $"Prestige {Prestige.Roman(need)} companion";
            bool done = ByPrestigeOn && BestPrestige(p, b) >= need;
            if (Renown.On)
            {
                // at every tier: else a companion would be a way round it
                int mark = Renown.NeedOf(next), have = Renown.Of(b);
                if (mark > 0)
                {
                    text += $", renown {have}/{mark}";
                    done &= have >= mark;
                }
                return new Item { Text = text, Done = done };
            }
            BossFor(next, out string boss, out string key);
            if (PrestigeRules.BossToo(next) && key.Length > 0)
            {
                text += $", {boss} beaten";
                done &= Progression.Has(key);
            }
            return new Item { Text = text, Done = done };
        }

        /// <summary>Ready for the next tier, by the checklist or by this player's companion.</summary>
        public static bool ReadyFor(Player p, SettlementBanner b, int next) =>
            next <= Top && (Ready(b, next) || (ByPrestigeOn && PrestigeItem(p, b, next).Done));

        /// <summary>Who may raise it: whoever has a villager working here, or whoever built the stone.</summary>
        public static bool CanRaise(Player p, SettlementBanner b)
        {
            if (p == null || b == null) return false;
            Piece piece = b.GetComponent<Piece>();
            if (piece != null && piece.GetCreator() == p.GetPlayerID()) return true;
            foreach (Villager v in Workers(b)) if (v.IsMine(p)) return true;
            return false;
        }

        /// <summary>The Raise button: checks, asks the stone's game to write it, and tells the settlement.</summary>
        public static void RequestRaise(Player p, SettlementBanner b)
        {
            if (p == null || b == null || b.NView == null || !b.NView.IsValid()) return;
            int now = Stored(b), next = now + 1;
            if (!On) { p.Message(MessageHud.MessageType.Center, "Settlement tiers are off (SettlementTiers)"); return; }
            if (next > Top) { p.Message(MessageHud.MessageType.Center, $"Already a {Name(Top)}"); return; }
            if (!CanRaise(p, b)) { p.Message(MessageHud.MessageType.Center, "Builder or employers only"); return; }
            if (!ReadyFor(p, b, next)) { p.Message(MessageHud.MessageType.Center, $"Not ready for {Name(next)}"); return; }

            b.NView.InvokeRPC(ZNetView.Everybody, RaiseRpc, next);
            Saga.Note(b.transform.position, $"{p.GetPlayerName()}: now a {Name(next)}");
            if (p == Player.m_localPlayer) Hugin.Tip(Hugin.Tier);
            p.Message(MessageHud.MessageType.Center, $"Now a {Name(next)}!");
            foreach (Villager v in Workers(b)) Emotes.Play(v, "cheer|thumbsup|wave");
        }

        /// <summary>On the stone's game: writes the new tier when it is the next one up (never down).</summary>
        internal static void RPC_Raise(SettlementBanner b, int to)
        {
            if (b == null || b.NView == null || !b.NView.IsValid() || !b.NView.IsOwner()) return;
            ZDO z = b.NView.GetZDO();
            int now = Mathf.Clamp(z.GetInt(K_Tier, Camp), Camp, Top);
            if (to == now + 1 && to <= Top)
            {
                z.Set(K_Tier, to);
                Renown.Raised(b, to);
                Tree.Raised(b, to);
                Mood.AddAll(b.transform.position, Mood.Tier, $"the settlement became a {Name(to)}", 8f, 3f);
            }
        }

        /// <summary>The stone's hover line: "Outpost, tier 2 of 7", and "Ready to raise" when the checklist is done.</summary>
        public static string HoverLine(SettlementBanner b)
        {
            if (!On || b == null) return "";
            int t = Stored(b);
            string line = $"{Name(t)}, tier {t + 1} of {Top + 1}";
            if (t < Top && ReadyFor(Player.m_localPlayer, b, t + 1)) line += $"  <color=#88dd88>Ready to raise to {Name(t + 1)}</color>";
            return line;
        }
    }
}
