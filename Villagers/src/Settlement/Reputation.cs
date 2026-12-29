using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A settlement's reputation, which raises its tiers in place of bosses (SettlementReputation, off by default). Each
    /// settlement has its own. It gains from quests handed in at its board, raids held off, feasts and help for another mod's villages, together at most
    /// ReputationSeasonMax a season, and from each boss the first time it falls. It loses some when a worker leaves because
    /// they're unhappy. A tier never goes down; newcomers stay away while the reputation is under what the tier needs.
    ///
    /// The reputation takes only the boss's place on a tier's checklist. What traders sell, which quests are offered and how far
    /// villagers level quickly still go by bosses.
    ///
    /// Kept on the settlement stone (vlg_rep and the rest below) and written only by the game that holds the stone; other
    /// games send it what they saw (Rpc). With the setting off nothing here is read, written or shown. What a settlement had
    /// is kept for when it's on again. The arithmetic is in ReputationRules.
    /// </summary>
    internal static class Reputation
    {
        internal const string Rpc = "VLG_Rep", SetRpc = "VLG_RepSet", HelpedRpc = "VLG_RepHelped";
        private const string AskRpc = "VLG_RepAsk", HelpRpc = "VLG_RepHelp";

        private static readonly int K_Points = "vlg_rep".GetStableHashCode();
        private static readonly int K_Best = "vlg_rep_best".GetStableHashCode();
        private static readonly int K_TierSeen = "vlg_rep_tier".GetStableHashCode();
        private static readonly int K_Day = "vlg_rep_day".GetStableHashCode();       // a world day in the season K_Earned counts for
        private static readonly int K_Earned = "vlg_rep_earned".GetStableHashCode();
        private static readonly int K_Bosses = "vlg_rep_bosses".GetStableHashCode(); // the bosses it has had its share for
        private static readonly int K_RaidFrom = "vlg_rep_raid".GetStableHashCode(), K_RaidTo = "vlg_rep_raidto".GetStableHashCode();
        private const string NoBoss = "none"; // kept in place of an empty list, so it's never taken for one not made yet

        private enum What { Quest = 0, Left = 1 }

        private const float Every = 5f, Wait = 15f; // seconds; the wait is for the world's keys to be here after joining
        private static float s_at, s_from;
        private static readonly Dictionary<SettlementBanner, int> s_shown = new Dictionary<SettlementBanner, int>();

        public static bool On => VillagerConfig.SettlementReputation != null && VillagerConfig.SettlementReputation.Value && Tiers.On;

        internal static void ResetWorld() { s_at = s_from = 0f; s_shown.Clear(); }

        // ---------- the settings ----------

        private static string s_marksText;
        private static int[] s_marks;

        private static int[] Marks()
        {
            string t = VillagerConfig.ReputationMarks.Value;
            if (s_marks == null || t != s_marksText) { s_marksText = t; s_marks = ReputationRules.Marks(t); }
            return s_marks;
        }

        /// <summary>The reputation raising to this tier needs.</summary>
        public static int MarkOf(int tier) => Marks()[Mathf.Clamp(tier, 0, Tiers.Top)];

        private static int Days => Mathf.Clamp(VillagerConfig.ReputationSeasonDays.Value, 1, 1000);
        private static int Max => VillagerConfig.ReputationSeasonMax.Value;
        private static int Today => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;

        // ---------- reading ----------

        private static ReputationRules.Kept Load(ZDO z) => new ReputationRules.Kept
        {
            Points = z.GetInt(K_Points, -1), Best = z.GetInt(K_Best, 0), Tier = z.GetInt(K_TierSeen, 0), Day = z.GetInt(K_Day, 0), Earned = z.GetInt(K_Earned, 0),
        };

        /// <summary>As it stands: also right before the stone's game has looked at it for the first time.</summary>
        private static bool Now(SettlementBanner b, out ReputationRules.Kept k)
        {
            k = ReputationRules.Kept.None;
            if (b == null || b.NView == null || !b.NView.IsValid()) return false;
            k = ReputationRules.Settle(Load(b.NView.GetZDO()), Tiers.Stored(b), Marks());
            return true;
        }

        public static int Of(SettlementBanner b) => Now(b, out ReputationRules.Kept k) ? k.Points : 0;

        /// <summary>The reputation newcomers wait for, or 0 when they aren't put off (always 0 with the setting off).</summary>
        public static int NewcomersWant(SettlementBanner b) =>
            On && Now(b, out ReputationRules.Kept k) ? ReputationRules.NewcomersWant(k, Tiers.Stored(b), Marks()) : 0;

        /// <summary>"12/40", what this season has given of its most; "12" with no limit.</summary>
        public static string Season(SettlementBanner b)
        {
            int most = ReputationRules.SeasonMax(Max, Days), n = Now(b, out ReputationRules.Kept k) ? ReputationRules.EarnedNow(k, Today, Days) : 0;
            return most == int.MaxValue ? n.ToString() : $"{n}/{most}";
        }

        /// <summary>What gives reputation, for the mouseover.</summary>
        public static string Earns()
        {
            var l = new List<string>();
            void Add(string what, int n) { if (n > 0) l.Add($"{what} +{n}"); }
            Add("Quest", VillagerConfig.ReputationQuest.Value);
            Add("Raid held off", VillagerConfig.ReputationRaid.Value);
            Add("Feast", VillagerConfig.ReputationFeast.Value);
            if (Residents.Heard) Add("Helping a neighbour village", VillagerConfig.ReputationNeighbour.Value);
            Add("Boss, first time", VillagerConfig.ReputationBoss.Value);
            if (Winter.Wanted)
            {
                Add("Good winter day", VillagerConfig.WinterGoodDay.Value);
                if (VillagerConfig.WinterBadDay.Value > 0) l.Add($"A third cold or hungry -{VillagerConfig.WinterBadDay.Value}");
                if (VillagerConfig.WinterDeaths.Value && VillagerConfig.WinterDeathReputation.Value > 0) l.Add($"Died of cold or hunger -{VillagerConfig.WinterDeathReputation.Value}");
            }
            if (Tax.Wanted)
            {
                bool known = Seasons.Year(out YearRules.Now now, out _);
                Add("Spring tax paid", known ? Tax.Reward(now) : VillagerConfig.TaxPaid.Value);
                int not = known ? Tax.Penalty(now) : VillagerConfig.TaxUnpaid.Value;
                if (not > 0) l.Add($"Tax unpaid -{not}");
            }
            if (VillagerConfig.ReputationLeaver.Value > 0) l.Add($"Unhappy worker leaves -{VillagerConfig.ReputationLeaver.Value}");
            return string.Join("\n", l.ToArray());
        }

        public static string SeasonAbout()
        {
            int left = ReputationRules.DaysLeft(Today, Days);
            return $"From quests, raids, feasts{(Residents.Heard ? ", neighbours" : "")}\nCounts anew in {left} day{(left == 1 ? "" : "s")}";
        }

        // ---------- writing, on the stone's game ----------

        private static void Save(ZDO z, ReputationRules.Kept k)
        {
            void Set(int key, int value, int none) { if (z.GetInt(key, none) != value) z.Set(key, value); }
            Set(K_Points, k.Points, -1);
            Set(K_Best, k.Best, 0);
            Set(K_TierSeen, k.Tier, 0);
            Set(K_Day, k.Day, 0);
            Set(K_Earned, k.Earned, 0);
        }

        private static List<string> Beaten() =>
            BiomeInfo.BossKeys.Where(key => ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(key)).ToList();

        /// <summary>Its reputation, ready to change. The first time, the bosses beaten so far are noted: they don't count.</summary>
        private static ReputationRules.Kept Open(ZDO z)
        {
            if (z.GetString(K_Bosses, null) == null) z.Set(K_Bosses, ReputationRules.WithBosses(NoBoss, Beaten()));
            return ReputationRules.Settle(Load(z), Mathf.Clamp(z.GetInt(Tiers.K_Tier, Tiers.Camp), Tiers.Camp, Tiers.Top), Marks());
        }

        private static bool Mine(SettlementBanner b) => b != null && b.NView != null && b.NView.IsValid() && b.NView.IsOwner();

        private static void Earn(SettlementBanner b, int amount)
        {
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(z);
            ReputationRules.Earn(ref k, amount, Today, Days, Max);
            Save(z, k);
        }

        private static void Take(SettlementBanner b, What what)
        {
            if (what == What.Quest) { Earn(b, VillagerConfig.ReputationQuest.Value); return; }
            if (what != What.Left) return;
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(z);
            ReputationRules.Lose(ref k, VillagerConfig.ReputationLeaver.Value);
            Save(z, k);
        }

        /// <summary>From whichever game saw it to the one that holds the stone.</summary>
        private static void Send(SettlementBanner b, What what)
        {
            if (!On || b == null || b.NView == null || !b.NView.IsValid()) return;
            if (!b.NView.HasOwner()) b.NView.ClaimOwnership(); // nobody holds it just now: a message would go nowhere
            if (b.NView.IsOwner()) Take(b, what);
            else b.NView.InvokeRPC(Rpc, (int)what);
        }

        internal static void RPC_Saw(SettlementBanner b, int what)
        {
            if (On && Mine(b)) Take(b, (What)what);
        }

        /// <summary>A quest from this settlement's board was handed in (on the player's game).</summary>
        public static void QuestDone(SettlementBanner b) => Send(b, What.Quest);

        /// <summary>
        /// A worker left because they were unhappy (on the game that ran them). Only while their player is there to have seen it
        /// coming, as far as that game can tell: nobody loses reputation to a day they weren't in the world.
        /// </summary>
        public static void WorkerLeft(Villager v)
        {
            if (On && v != null && v.HasHome && Players.ZdoOf(v.OwnerId) != null) Send(SettlementBanner.FindAtHome(v.HomePos), What.Left);
        }

        // ---------- a village of another mod ----------

        /// <summary>
        /// A player did something for a village of another mod (Residents.Helped), on whichever game saw it. The server knows
        /// every stone, also those nobody is near: it picks that player's settlement nearest the village.
        /// </summary>
        internal static bool Help(Vector3 village, string name, long player, int times)
        {
            if (!On || player == 0L || times < 1 || VillagerConfig.ReputationNeighbour.Value <= 0 || ZRoutedRpc.instance == null) return false;
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, HelpRpc, village, NameRules.Clean(name ?? ""), player, Mathf.Min(times, 10));
            return true;
        }

        private static void RPC_Help(long sender, Vector3 village, string name, long player, int times)
        {
            if (!Net.IsServer || !On || times < 1 || times > 10) return;
            ZDO z = ZdoScan.All(SettlementBanner.PrefabName).Where(s => s != null && s.IsValid() && SendHome.IsYours(s, player))
                .OrderBy(s => Utils.DistanceXZ(s.GetPosition(), village)).FirstOrDefault();
            if (z == null) return; // no settlement to be known by
            long holder = z.GetOwner();
            if (holder != 0L && holder != Net.MyUid) { ZRoutedRpc.instance.InvokeRoutedRPC(holder, z.m_uid, HelpedRpc, player, name, times); return; }
            if (holder == 0L) z.SetOwner(Net.MyUid); // nobody is near it: written here, and given back
            Helped(z, player, name, times);
            if (holder == 0L) z.SetOwner(0L);
        }

        /// <summary>On the stone's game, from the server only.</summary>
        internal static void RPC_Helped(SettlementBanner b, long sender, long player, string name, int times)
        {
            if (sender != Net.ServerUid && !(Net.IsServer && sender == Net.MyUid)) return;
            if (On && Mine(b)) Helped(b.NView.GetZDO(), player, name, times);
        }

        private static void Helped(ZDO z, long player, string name, int times)
        {
            ReputationRules.Kept k = Open(z);
            int got = ReputationRules.Earn(ref k, VillagerConfig.ReputationNeighbour.Value * Mathf.Clamp(times, 1, 10), Today, Days, Max);
            Save(z, k);
            string place = z.GetString(SettlementBanner.K_Name, "");
            if (place.Length == 0) place = "Your settlement";
            if (name.Length == 0) name = "a neighbour";
            Net.Tell(player, got > 0 ? $"{place}: reputation +{got} for helping {name}" : $"{place}: no more reputation for this until next season");
        }

        /// <summary>The cook laid a feast (on the stone's game).</summary>
        internal static void FeastLaid(SettlementBanner b)
        {
            if (On && Mine(b)) Earn(b, VillagerConfig.ReputationFeast.Value);
        }

        /// <summary>A winter's day that's over, on the stone's game. The season's limit is for busywork: this isn't.</summary>
        internal static void WinterDay(SettlementBanner b, bool good)
        {
            if (good) Give(b, VillagerConfig.WinterGoodDay.Value);
            else Lose(b, VillagerConfig.WinterBadDay.Value);
        }

        /// <summary>Somebody died of cold or hunger (on the stone's game).</summary>
        internal static void WinterDeath(SettlementBanner b) => Lose(b, VillagerConfig.WinterDeathReputation.Value);

        /// <summary>The spring tax, paid (over 0) or not (under 0), on the stone's game. The season's limit doesn't count it.</summary>
        internal static void Taxed(SettlementBanner b, int amount)
        {
            if (amount > 0) Give(b, amount);
            else Lose(b, -amount);
        }

        private static void Give(SettlementBanner b, int amount)
        {
            if (!On || !Mine(b) || amount <= 0) return;
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(z);
            ReputationRules.Give(ref k, amount);
            Save(z, k);
        }

        private static void Lose(SettlementBanner b, int amount)
        {
            if (!On || !Mine(b) || amount <= 0) return;
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(z);
            ReputationRules.Lose(ref k, amount);
            Save(z, k);
        }

        /// <summary>Raised to a new tier (on the stone's game, just after it was written): its reputation stays what it was.</summary>
        internal static void Raised(SettlementBanner b, int to)
        {
            if (!On || !Mine(b)) return;
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = ReputationRules.Settle(Load(z), to - 1, Marks());
            k.Tier = to;
            Save(z, k);
        }

        // ---------- watching ----------

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + Every;
            if (!On || EnvMan.instance == null || ZoneSystem.instance == null || ZNet.instance == null) { s_from = 0f; s_shown.Clear(); return; }
            if (s_from <= 0f) s_from = Time.time + Wait;
            if (Time.time >= s_from)
                foreach (SettlementBanner b in SettlementBanner.All)
                {
                    if (!Mine(b)) continue;
                    try { Look(b); }
                    catch (Exception e) { VLog.Once("reputation", "Couldn't look after a settlement's reputation: " + e.Message); }
                }
            Show();
        }

        /// <summary>Bosses and raids, on the stone's game.</summary>
        private static void Look(SettlementBanner b)
        {
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(z);
            string had = z.GetString(K_Bosses, NoBoss);
            List<string> fresh = ReputationRules.NewBosses(had, Beaten());
            if (fresh.Count > 0)
            {
                z.Set(K_Bosses, ReputationRules.WithBosses(had, fresh));
                foreach (string boss in fresh) ReputationRules.Give(ref k, VillagerConfig.ReputationBoss.Value);
            }

            long from = z.GetLong(K_RaidFrom, 0L), to = z.GetLong(K_RaidTo, 0L), wasFrom = from, wasTo = to;
            if (ReputationRules.RaidLook(ref from, ref to, RaidOn(b), (long)ZNet.instance.GetTimeSeconds()))
                ReputationRules.Earn(ref k, VillagerConfig.ReputationRaid.Value, Today, Days, Max);
            if (from != wasFrom) z.Set(K_RaidFrom, from);
            if (to != wasTo) z.Set(K_RaidTo, to);
            Save(z, k);
        }

        /// <summary>One of the game's own raids is on here: not the alarm sounded by hand, nor a crowd of enemies you led in.</summary>
        private static bool RaidOn(SettlementBanner b)
        {
            RandomEvent ev = RandEventSystem.instance != null ? RandEventSystem.instance.m_randomEvent : null;
            return ev != null && Vector3.Distance(ev.m_pos, b.transform.position) < b.Range + 50f; // as the raid alarm has it
        }

        /// <summary>On each player's game: a line when the reputation of a settlement they're in changes, whoever's game changed it.</summary>
        private static void Show()
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            foreach (SettlementBanner gone in s_shown.Keys.Where(x => !x).ToList()) s_shown.Remove(gone);
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                if (!b || !Now(b, out ReputationRules.Kept k)) continue;
                bool known = s_shown.TryGetValue(b, out int was);
                s_shown[b] = k.Points;
                if (!known || was == k.Points || Vector3.Distance(p.transform.position, b.transform.position) > b.Range + 30f) continue;
                int want = NewcomersWant(b);
                p.Message(MessageHud.MessageType.TopLeft, $"{b.NameOr("Settlement")}: reputation {k.Points} ({(k.Points > was ? "+" : "")}{k.Points - was})"
                    + (k.Points < was && want > 0 ? $". No newcomers under {want}" : ""));
                if (k.Points > was) Hugin.Tip(Hugin.Reputation);
            }
        }

        // ---------- vlg_reputation, for testing ----------

        /// <summary>How it stands, for the console.</summary>
        internal static string Report(SettlementBanner b)
        {
            if (!On) return "Reputation is off (SettlementReputation, with SettlementTiers on).";
            if (!Now(b, out ReputationRules.Kept k)) return "Not in a settlement.";
            int tier = Tiers.Stored(b), left = ReputationRules.DaysLeft(Today, Days), want = NewcomersWant(b);
            string bosses = string.Join(", ", (b.NView.GetZDO().GetString(K_Bosses, "") ?? "").Split(',').Where(x => x.Length > 0 && x != NoBoss).Select(BiomeInfo.BossName).ToArray());
            return $"{b.NameOr("Settlement")}, {Tiers.Name(tier)}: reputation {k.Points}, the most so far {k.Best}."
                + (tier < Tiers.Top ? $" {Tiers.Name(tier + 1)} at {MarkOf(tier + 1)}." : "")
                + $" This season {Season(b)}, day {Today}, {left} left. Bosses counted: {(bosses.Length > 0 ? bosses : "none")}."
                + (want > 0 ? $" No newcomers under {want}." : "");
        }

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<ZDOID, int>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<Vector3, string, long, int>(HelpRpc, RPC_Help);
        }

        /// <summary>Through the server, which checks you're an admin, as vlg_level does (LevelAsk).</summary>
        internal static void AskSet(SettlementBanner b, int points)
        {
            if (b != null && b.NView != null && b.NView.IsValid() && ZRoutedRpc.instance != null)
                ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, b.NView.GetZDO().m_uid, points);
        }

        private static void RPC_Ask(long sender, ZDOID id, int points)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            if (!Net.SenderIsAdmin(sender))
            {
                Plugin.Log.LogWarning($"Villagers: {Net.PeerName(sender)} asked to set a settlement's reputation but isn't an admin");
                return;
            }
            ZDO z = ZDOMan.instance.GetZDO(id);
            if (z == null) return;
            long holder = z.GetOwner();
            ZRoutedRpc.instance.InvokeRoutedRPC(holder != 0L ? holder : Net.MyUid, id, SetRpc, points);
        }

        /// <summary>On the stone's game: only the server's word counts. The season's count and the bosses stay as they are.</summary>
        internal static void RPC_Set(SettlementBanner b, long sender, int points)
        {
            if (sender != Net.ServerUid && !(Net.IsServer && sender == Net.MyUid)) return;
            if (!On || !Mine(b)) return;
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(z);
            k.Points = Mathf.Clamp(points, 0, ReputationRules.Most);
            k.Best = Mathf.Max(k.Best, k.Points);
            Save(z, k);
        }
    }

    /// <summary>Shows or sets (admin) the reputation of the settlement you stand in.</summary>
    internal class ReputationCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "vlg_reputation";
        public override string Help => "Shows the reputation of the settlement you stand in, or sets it (admin). Usage: vlg_reputation [number]";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (args.Length == 0 || !Reputation.On || b == null) { global::Console.instance.Print(Reputation.Report(b)); return; }
            if (!(ZNet.instance.IsServer() || Jotunn.Managers.SynchronizationManager.Instance.PlayerIsAdmin))
            {
                global::Console.instance.Print("Only admins can set a settlement's reputation.");
                return;
            }
            if (!int.TryParse(args[0], out int points)) { global::Console.instance.Print(Help); return; }
            points = Mathf.Clamp(points, 0, ReputationRules.Most);
            Reputation.AskSet(b, points);
            global::Console.instance.Print($"{b.NameOr("Settlement")}'s reputation is set to {points}.");
        }
    }
}
