using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A settlement's reputation, which raises its tiers in place of bosses (SettlementReputation, off by default). Each
    /// settlement has its own. A tier asks for no building by name, only the reputation and enough villagers at work. Each new
    /// kind of building in use gives a good deal of it, and a second of a kind less. Ordinary days add to it: how many of its
    /// people are fed, housed and paid, how happy they are, and how many kinds of building are in use
    /// (ReputationRules.DayWorth). So do deeds: quests handed in at its board, raids held off and feasts, together at most
    /// ReputationSeasonMax a season. No tier needs its boss (TierBosses), but until that one is
    /// beaten the step to it costs many times as much (ReputationRules.Need). A worker who leaves because they're unhappy costs some. A tier never goes down;
    /// newcomers stay away while the reputation is under what it needs.
    ///
    /// The stone's game looks at the settlement every half minute, and each day that's over counts by the average of its
    /// looks. Days it wasn't loaded go by the last one that was seen, ReputationAwayDays of them at most.
    ///
    /// What traders sell, which quests are offered and how far villagers level quickly still go by bosses.
    ///
    /// Kept on the settlement stone (vlg_rep and the rest below) and written only by the game that holds the stone; other
    /// games send it what they saw (Rpc). With the setting off nothing here is read, written or shown. What a settlement had
    /// is kept for when it's on again. The arithmetic is in ReputationRules.
    /// </summary>
    internal static class Reputation
    {
        internal const string Rpc = "VLG_Rep", SetRpc = "VLG_RepSet";
        private const string AskRpc = "VLG_RepAsk";

        private static readonly int K_Points = "vlg_rep".GetStableHashCode();
        private static readonly int K_Best = "vlg_rep_best".GetStableHashCode();
        private static readonly int K_TierSeen = "vlg_rep_tier".GetStableHashCode();
        private static readonly int K_Day = "vlg_rep_day".GetStableHashCode();       // a world day in the season K_Earned counts for
        private static readonly int K_Earned = "vlg_rep_earned".GetStableHashCode();
        private static readonly int K_Part = "vlg_rep_part".GetStableHashCode(); // hundredths of its next point
        private static readonly int K_Built = "vlg_rep_built".GetStableHashCode(); // what its buildings have given
        private static readonly int K_LifeDay = "vlg_rep_life".GetStableHashCode(), K_LifeSum = "vlg_rep_lifesum".GetStableHashCode(),
            K_LifeLooks = "vlg_rep_lifelooks".GetStableHashCode(), K_LifeLast = "vlg_rep_lifelast".GetStableHashCode(); // ReputationRules.DayBook
        private static readonly int K_RaidFrom = "vlg_rep_raid".GetStableHashCode(), K_RaidTo = "vlg_rep_raidto".GetStableHashCode();

        private enum What { Quest = 0, Left = 1 }

        private const float Every = 5f, Wait = 15f; // seconds; the wait is for the world to be here after joining
        private static float s_at, s_from;
        private static readonly Dictionary<SettlementBanner, int> s_shown = new Dictionary<SettlementBanner, int>();
        private static readonly Dictionary<SettlementBanner, KeyValuePair<int, int>> s_price = new Dictionary<SettlementBanner, KeyValuePair<int, int>>(); // the next tier and what it takes

        private const float LifeEvery = 30f, LoadLeast = 15f, LoadWait = 60f; // the far side of a big settlement may never load from where a player stands
        private class Watch { public float Since, LifeAt; }
        private static readonly Dictionary<SettlementBanner, Watch> s_watch = new Dictionary<SettlementBanner, Watch>();

        public static bool On => VillagerConfig.SettlementReputation != null && VillagerConfig.SettlementReputation.Value && Tiers.On;

        internal static void ResetWorld() { s_at = s_from = 0f; s_shown.Clear(); s_price.Clear(); s_watch.Clear(); }

        // ---------- the settings ----------

        private static string s_marksText;
        private static int[] s_marks;

        private static int[] Marks()
        {
            string t = VillagerConfig.ReputationMarks.Value;
            if (s_marks == null || t != s_marksText) { s_marksText = t; s_marks = ReputationRules.Marks(t); }
            return s_marks;
        }

        /// <summary>The reputation raising to this tier usually needs, with the bosses up to it beaten.</summary>
        public static int MarkOf(int tier) => Marks()[Mathf.Clamp(tier, 0, Tiers.Top)];

        /// <summary>The reputation it needs now: much more while it's past the bosses beaten.</summary>
        public static int NeedOf(int tier)
        {
            var down = new bool[Tiers.Count];
            for (int t = Tiers.Outpost; t <= Tiers.Top; t++) down[t] = Alive(t).Length == 0;
            return ReputationRules.Need(Marks(), down, tier, VillagerConfig.ReputationAhead.Value, VillagerConfig.ReputationFurther.Value);
        }

        /// <summary>The name of this tier's boss while it isn't beaten, or "".</summary>
        private static string Alive(int tier)
        {
            Tiers.BossFor(tier, out string boss, out string key);
            return key.Length > 0 && !Progression.Has(key) ? boss : "";
        }

        /// <summary>"60 once the Elder is beaten", while a tier costs more than it usually does; else "".</summary>
        public static string Cheaper(int tier)
        {
            int mark = MarkOf(tier);
            if (NeedOf(tier) <= mark) return "";
            var alive = new List<string>();
            for (int t = Tiers.Outpost; t <= tier; t++) if (Alive(t).Length > 0 && !alive.Contains(Alive(t))) alive.Add(Alive(t));
            string last = alive[alive.Count - 1];
            alive.RemoveAt(alive.Count - 1);
            return alive.Count == 0 ? $"{mark} once {last} is beaten" : $"{mark} once {string.Join(", ", alive.ToArray())} and {last} are beaten";
        }

        private static int Days => Mathf.Clamp(VillagerConfig.ReputationSeasonDays.Value, 1, 1000);
        private static int Max => VillagerConfig.ReputationSeasonMax.Value;
        private static int Today => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;

        // ---------- reading ----------

        private static ReputationRules.Kept Load(ZDO z) => new ReputationRules.Kept
        {
            Points = z.GetInt(K_Points, -1), Best = z.GetInt(K_Best, 0), Tier = z.GetInt(K_TierSeen, 0), Day = z.GetInt(K_Day, 0), Earned = z.GetInt(K_Earned, 0),
            Part = z.GetInt(K_Part, 0), Built = z.GetInt(K_Built, -1),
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
            Add("New kind of building in use", First);
            Add("A second of a kind", Second);
            l.Add("Every day, by how life is here");
            Add("Quest", VillagerConfig.ReputationQuest.Value);
            Add("Raid held off", VillagerConfig.ReputationRaid.Value);
            Add("Feast", VillagerConfig.ReputationFeast.Value);
            if (VillagerConfig.ReputationLeaver.Value > 0) l.Add($"Unhappy worker leaves -{VillagerConfig.ReputationLeaver.Value}");
            return string.Join("\n", l.ToArray());
        }

        public static string SeasonAbout()
        {
            int left = ReputationRules.DaysLeft(Today, Days);
            return $"From quests, raids, feasts\nCounts anew in {left} day{(left == 1 ? "" : "s")}";
        }

        // ---------- a day's life ----------

        /// <summary>How the settlement is doing now, from what this game has loaded.</summary>
        private static ReputationRules.Life LifeOf(SettlementBanner b, out Dictionary<RoleSign.Role, int> use)
        {
            List<Villager> people = Tiers.Workers(b);
            var l = new ReputationRules.Life { People = people.Count };
            use = InUse(Settlement.For(b.transform.position, b.Range), people);
            if (people.Count == 0) return l;
            float happy = 0f;
            foreach (Villager v in people)
            {
                if (!VillagerConfig.WorkersNeedFood.Value || Needs.Fed(v)) l.Fed++;
                if (Needs.HasBed(v)) l.Housed++;
                if (Needs.PaidUp(v)) l.Paid++;
                happy += Needs.Happiness(v);
            }
            l.Happy = Needs.On ? happy / people.Count : 100f; // with needs off nobody is unhappy, as on the tier checklist
            l.Buildings = use.Values.Count(n => n > 0);
            return l;
        }

        /// <summary>
        /// The kinds of building there are, each with how many of it are in use: Houses somebody sleeps in, Storehouses with a
        /// chest, and as many of the rest as there are people who work in one. Nothing is in use where nobody works.
        /// </summary>
        private static Dictionary<RoleSign.Role, int> InUse(Settlement s, List<Villager> people)
        {
            var signs = new Dictionary<RoleSign.Role, List<RoleSign>>();
            foreach (RoleSign sign in s.Signs)
            {
                if (!sign) continue;
                if (!signs.TryGetValue(sign.CurrentRole, out List<RoleSign> same)) signs[sign.CurrentRole] = same = new List<RoleSign>();
                if (!same.Any(o => o.Covers(sign.transform.position) || sign.Covers(o.transform.position))) same.Add(sign); // two signs on one building are one
            }
            var use = new Dictionary<RoleSign.Role, int>();
            foreach (KeyValuePair<RoleSign.Role, List<RoleSign>> kind in signs)
            {
                int n;
                switch (kind.Key)
                {
                    case RoleSign.Role.House: n = kind.Value.Count(h => Houses.ResidentNames(h).Count > 0); break;
                    case RoleSign.Role.Storehouse:
                        List<Container> chests = s.ChestsIn(RoleSign.Role.Storehouse);
                        n = kind.Value.Count(h => chests.Any(c => c && h.Covers(c.transform.position)));
                        break;
                    case RoleSign.Role.Barracks: n = ReputationRules.InUse(kind.Value.Count, people.Count(v => !v.IsDown && v.Holds(Villager.JobType.Guard))); break;
                    default:
                        var jobs = new HashSet<Villager.JobType>(kind.Value.SelectMany(BuildingWindow.JobsAt));
                        n = ReputationRules.InUse(kind.Value.Count, people.Count(v => !v.IsDown && jobs.Any(v.Holds)));
                        break;
                }
                use[kind.Key] = people.Count > 0 ? n : 0;
            }
            return use;
        }

        private static int First => VillagerConfig.ReputationNewBuilding.Value;
        private static int Second => VillagerConfig.ReputationSecondBuilding.Value;

        /// <summary>"7": how many buildings are in use, and for the mouseover what each gave and what's still to be had.</summary>
        public static string Buildings(SettlementBanner b, out string about)
        {
            LifeOf(b, out Dictionary<RoleSign.Role, int> use);
            int tier = Tiers.Of(b);
            var l = new List<string>();
            foreach (KeyValuePair<RoleSign.Role, int> k in use.Where(x => x.Value > 0).OrderBy(x => (int)x.Key))
                l.Add($"{RoleSign.RoleName(k.Key)}{(k.Value > 1 ? " x" + k.Value : "")} +{ReputationRules.BuildingWorth(k.Value, First, Second)}");
            string Names(IEnumerable<RoleSign.Role> r) => string.Join(", ", r.Select(RoleSign.RoleName).ToArray());
            List<RoleSign.Role> idle = use.Where(x => x.Value == 0).Select(x => x.Key).ToList(), none = new List<RoleSign.Role>();
            for (int r = 0; r < RoleSign.RoleTotal; r++)
                if (!use.ContainsKey((RoleSign.Role)r) && Tiers.RoleOpen((RoleSign.Role)r, tier)) none.Add((RoleSign.Role)r);
            if (idle.Count > 0) l.Add("Not in use: " + Names(idle));
            if (none.Count > 0 && First > 0) l.Add($"Each new kind +{First}: {Names(none)}");
            about = l.Count > 0 ? string.Join("\n", l.ToArray()) : "None yet";
            return use.Values.Sum().ToString();
        }

        private static int WorthOf(ReputationRules.Life l) => ReputationRules.DayWorth(l, VillagerConfig.ReputationLife.Value, VillagerConfig.ReputationBuilding.Value);

        /// <summary>"+2.4": what a day like now gives, and for the mouseover what it's made of.</summary>
        public static string EachDay(SettlementBanner b, out string about)
        {
            ReputationRules.Life l = LifeOf(b, out _);
            about = l.People == 0 ? "Nobody works here yet" :
                $"Fed {l.Fed}/{l.People}\nBeds {l.Housed}/{l.People}{(Wages.Wage > 0 ? $"\nPaid {l.Paid}/{l.People}" : "")}\nHappiness {l.Happy:0}/{ReputationRules.HappyAll:0} %"
                + $"\nKinds of building in use {l.Buildings}";
            return "+" + ReputationRules.Say(WorthOf(l));
        }

        /// <summary>
        /// The days that are over, added in the morning, and a look at today and at the buildings. What can't be seen yet, with part of the
        /// settlement still on its way, isn't judged.
        /// </summary>
        private static void LookAtLife(SettlementBanner b, ZDO z, ref ReputationRules.Kept k)
        {
            if (!s_watch.TryGetValue(b, out Watch w)) s_watch[b] = w = new Watch { Since = Time.time };
            var was = new ReputationRules.DayBook { Day = z.GetInt(K_LifeDay, -1), Sum = z.GetInt(K_LifeSum, 0), Looks = z.GetInt(K_LifeLooks, 0), Last = z.GetInt(K_LifeLast, 0) };
            bool look = Time.time >= w.LifeAt;
            if (!look && was.Day == Today) return;
            int worth = -1;
            float here = Time.time - w.Since;
            if (look && here >= LoadLeast && (here >= LoadWait || Net.AreaLoaded(b.transform.position, b.Range)))
            {
                w.LifeAt = Time.time + LifeEvery;
                worth = WorthOf(LifeOf(b, out Dictionary<RoleSign.Role, int> use));
                ReputationRules.Build(ref k, ReputationRules.BuildingsWorth(use.Values, First, Second));
            }
            ReputationRules.DayBook now = was;
            int due = ReputationRules.LookAtDay(ref now, Today, worth, VillagerConfig.ReputationAwayDays.Value);
            if (due > 0) ReputationRules.Add(ref k, due);
            if (now.Day != was.Day) z.Set(K_LifeDay, now.Day);
            if (now.Sum != was.Sum) z.Set(K_LifeSum, now.Sum);
            if (now.Looks != was.Looks) z.Set(K_LifeLooks, now.Looks);
            if (now.Last != was.Last) z.Set(K_LifeLast, now.Last);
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
            Set(K_Part, k.Part, 0);
            Set(K_Built, k.Built, -1);
        }

        /// <summary>Its reputation, ready to change.</summary>
        private static ReputationRules.Kept Open(SettlementBanner b, ZDO z) => ReputationRules.Settle(Load(z), Tiers.Stored(b), Marks());

        private static bool Mine(SettlementBanner b) => b != null && b.NView != null && b.NView.IsValid() && b.NView.IsOwner();

        private static void Earn(SettlementBanner b, int amount)
        {
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(b, z);
            ReputationRules.Earn(ref k, amount, Today, Days, Max);
            Save(z, k);
        }

        private static void Take(SettlementBanner b, What what)
        {
            if (what == What.Quest) { Earn(b, VillagerConfig.ReputationQuest.Value); return; }
            if (what != What.Left) return;
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(b, z);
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

        /// <summary>The cook laid a feast (on the stone's game).</summary>
        internal static void FeastLaid(SettlementBanner b)
        {
            if (On && Mine(b)) Earn(b, VillagerConfig.ReputationFeast.Value);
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
            if (!On || EnvMan.instance == null || ZoneSystem.instance == null || ZNet.instance == null) { s_from = 0f; s_shown.Clear(); s_price.Clear(); s_watch.Clear(); return; }
            if (s_from <= 0f) s_from = Time.time + Wait;
            foreach (SettlementBanner gone in s_watch.Keys.Where(x => !x).ToList()) s_watch.Remove(gone);
            if (Time.time >= s_from)
                foreach (SettlementBanner b in SettlementBanner.All)
                {
                    if (!Mine(b)) { s_watch.Remove(b); continue; }
                    try { Look(b); }
                    catch (Exception e) { VLog.Once("reputation", "Couldn't look after a settlement's reputation: " + e.Message); }
                }
            Show();
        }

        /// <summary>Buildings, days and raids, on the stone's game.</summary>
        private static void Look(SettlementBanner b)
        {
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(b, z);
            LookAtLife(b, z, ref k);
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
            foreach (SettlementBanner gone in s_shown.Keys.Where(x => !x).ToList()) { s_shown.Remove(gone); s_price.Remove(gone); }
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                if (!b || !Now(b, out ReputationRules.Kept k)) continue;
                int next = Tiers.Stored(b) + 1;
                if (next <= Tiers.Top)
                {
                    var price = new KeyValuePair<int, int>(next, NeedOf(next));
                    if (s_price.TryGetValue(b, out KeyValuePair<int, int> before) && before.Key == next && price.Value < before.Value)
                        p.Message(MessageHud.MessageType.TopLeft, $"{b.NameOr("Settlement")}: {Tiers.Name(next)} now takes reputation {price.Value}, not {before.Value}"); // a boss fell, wherever you are
                    s_price[b] = price;
                }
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
            return $"{b.NameOr("Settlement")}, {Tiers.Name(tier)}: reputation {k.Points}, the most so far {k.Best}."
                + (tier < Tiers.Top ? $" {Tiers.Name(tier + 1)} at {NeedOf(tier + 1)}{(Cheaper(tier + 1).Length > 0 ? $" ({Cheaper(tier + 1)})" : "")}." : "")
                + $" A day like now gives {EachDay(b, out string life)} ({life.Replace("\n", "; ")})."
                + $" Buildings in use: {Buildings(b, out string what)} ({what.Replace("\n", "; ")})."
                + $" This season {Season(b)}, day {Today}, {left} left."
                + (want > 0 ? $" No newcomers under {want}." : "");
        }

        internal static void Register() => ZRoutedRpc.instance.Register<ZDOID, int>(AskRpc, RPC_Ask);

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

        /// <summary>On the stone's game: only the server's word counts. The season's count stays as it is.</summary>
        internal static void RPC_Set(SettlementBanner b, long sender, int points)
        {
            if (sender != Net.ServerUid && !(Net.IsServer && sender == Net.MyUid)) return;
            if (!On || !Mine(b)) return;
            ZDO z = b.NView.GetZDO();
            ReputationRules.Kept k = Open(b, z);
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
