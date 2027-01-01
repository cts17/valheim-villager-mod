using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A settlement's renown, which raises its tiers (SettlementRenown, off by default). Each settlement has its own. A tier
    /// asks for no boss and no building by name, only the renown and enough villagers at work. Each of the tiers' bosses
    /// (TierBosses) beaten in this world gives a good deal of it, also when it fell before the stone was placed. So do buildings
    /// in use (one of each kind, and six Houses in all), the first worker in each job, and ordinary days, by how many of its
    /// people are fed, housed, paid and happy (RenownRules.DayWorth). Deeds add a little: quests handed in at its board, raids
    /// held off and feasts, together at most RenownDeedsMax in RenownDeedsDays. A worker who leaves because they're unhappy
    /// costs some. A tier never goes down; newcomers stay away while the renown is under what it needs.
    ///
    /// The stone's game looks at the settlement every half minute, and each day that's over counts by the average of its
    /// looks. Days it wasn't loaded go by the last one that was seen, RenownAwayDays of them at most.
    ///
    /// What traders sell, which quests are offered and how far villagers level quickly still go by bosses.
    ///
    /// Kept on the settlement stone (vlg_renown and the rest below) and written only by the game that holds the stone; other
    /// games send it what they saw (Rpc). With the setting off nothing here is read, written or shown. What a settlement had
    /// is kept for when it's on again. The arithmetic is in RenownRules.
    /// </summary>
    internal static class Renown
    {
        internal const string Rpc = "VLG_Renown", SetRpc = "VLG_RenownSet";
        private const string AskRpc = "VLG_RenownAsk";

        private static readonly int K_Points = "vlg_renown".GetStableHashCode();
        private static readonly int K_Best = "vlg_renown_best".GetStableHashCode();
        private static readonly int K_TierSeen = "vlg_renown_tier".GetStableHashCode();
        private static readonly int K_Day = "vlg_renown_day".GetStableHashCode();       // a world day in the season K_Earned counts for
        private static readonly int K_Earned = "vlg_renown_earned".GetStableHashCode();
        private static readonly int K_Bossed = "vlg_renown_bossed".GetStableHashCode(); // what bosses have given
        private static readonly int K_Part = "vlg_renown_part".GetStableHashCode(); // hundredths of its next point
        private static readonly int K_Built = "vlg_renown_built".GetStableHashCode(); // what its buildings and jobs have given
        private static readonly int K_LifeDay = "vlg_renown_life".GetStableHashCode(), K_LifeSum = "vlg_renown_lifesum".GetStableHashCode(),
            K_LifeLooks = "vlg_renown_lifelooks".GetStableHashCode(), K_LifeLast = "vlg_renown_lifelast".GetStableHashCode(); // RenownRules.DayBook
        private static readonly int K_RaidFrom = "vlg_renown_raid".GetStableHashCode(), K_RaidTo = "vlg_renown_raidto".GetStableHashCode();

        private enum What { Quest = 0, Left = 1 }

        private const float Every = 5f, Wait = 15f; // seconds; the wait is for the world to be here after joining
        private static float s_at, s_from;
        private static readonly Dictionary<SettlementBanner, int> s_shown = new Dictionary<SettlementBanner, int>();
        private static readonly Dictionary<SettlementBanner, int> s_points = new Dictionary<SettlementBanner, int>(); // for the tree

        private const float LifeEvery = 30f, LoadLeast = 15f, LoadWait = 60f; // the far side of a big settlement may never load from where a player stands
        private class Watch { public float Since, LifeAt; }
        private static readonly Dictionary<SettlementBanner, Watch> s_watch = new Dictionary<SettlementBanner, Watch>();

        /// <summary>The tech tree rests on renown, so that has it on too.</summary>
        public static bool On => Tiers.On && (VillagerConfig.SettlementRenown != null && VillagerConfig.SettlementRenown.Value || Tree.On);

        internal static void ResetWorld() { s_at = s_from = 0f; s_shown.Clear(); s_points.Clear(); s_watch.Clear(); }

        // ---------- the settings ----------

        private static string s_marksText;
        private static int[] s_marks;

        internal static int[] Marks()
        {
            string t = VillagerConfig.RenownMarks.Value;
            if (s_marks == null || t != s_marksText) { s_marksText = t; s_marks = RenownRules.Marks(t); }
            return s_marks;
        }

        /// <summary>The renown raising to this tier needs.</summary>
        public static int NeedOf(int tier) => Marks()[Mathf.Clamp(tier, 0, Tiers.Top)];

        // ---------- bosses ----------

        /// <summary>The tiers' bosses, each once, with whether it's beaten. Only what fell in this world counts, not what the player did in another.</summary>
        private static List<KeyValuePair<string, bool>> Bosses()
        {
            var l = new List<KeyValuePair<string, bool>>();
            var seen = new HashSet<string>();
            for (int t = Tiers.Outpost; t <= Tiers.Top; t++)
            {
                Tiers.BossFor(t, out string boss, out string key);
                if (key.Length > 0 && seen.Add(key)) l.Add(new KeyValuePair<string, bool>(boss, ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(key)));
            }
            return l;
        }

        private static int PerBoss => Mathf.Clamp(VillagerConfig.RenownBoss.Value, 0, 100000);
        private static int BossWorth() => Bosses().Count(x => x.Value) * PerBoss;

        /// <summary>"3/6", and for the mouseover which.</summary>
        public static string BossesBeaten(out string about)
        {
            List<KeyValuePair<string, bool>> all = Bosses();
            about = string.Join("\n", all.Select(x => x.Value ? $"{x.Key} +{PerBoss}" : $"{x.Key}: not beaten yet").ToArray());
            return $"{all.Count(x => x.Value)}/{all.Count}";
        }

        private static int Days => Mathf.Clamp(VillagerConfig.RenownDeedsDays.Value, 1, 1000);
        private static int Max => VillagerConfig.RenownDeedsMax.Value;
        private static int Today => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;

        // ---------- reading ----------

        private static RenownRules.Kept Load(ZDO z) => new RenownRules.Kept
        {
            Points = z.GetInt(K_Points, -1), Best = z.GetInt(K_Best, 0), Tier = z.GetInt(K_TierSeen, 0), Day = z.GetInt(K_Day, 0), Earned = z.GetInt(K_Earned, 0),
            Bossed = z.GetInt(K_Bossed, 0), Part = z.GetInt(K_Part, 0), Built = z.GetInt(K_Built, -1),
        };

        /// <summary>As it stands: also right before the stone's game has looked at it for the first time.</summary>
        private static bool Now(SettlementBanner b, out RenownRules.Kept k)
        {
            k = RenownRules.Kept.None;
            if (b == null || b.NView == null || !b.NView.IsValid()) return false;
            k = Now(b.NView.GetZDO());
            return true;
        }

        private static RenownRules.Kept Now(ZDO z)
        {
            RenownRules.Kept k = Load(z);
            return RenownRules.Settle(k, Mathf.Clamp(z.GetInt(Tiers.K_Tier, Tiers.Camp), Tiers.Camp, Tiers.Top), Marks(), k.Points < 0 ? BossWorth() : k.Bossed); // a boss that fell since is added by the stone's game (Look)
        }

        /// <summary>The most a settlement ever had, from its stone.</summary>
        internal static int BestOf(ZDO stone) => Now(stone).Best;

        public static int Of(SettlementBanner b) => Now(b, out RenownRules.Kept k) ? k.Points : 0;

        /// <summary>The renown newcomers wait for, or 0 when they aren't put off (always 0 with the setting off).</summary>
        public static int NewcomersWant(SettlementBanner b) =>
            On && Now(b, out RenownRules.Kept k) ? RenownRules.NewcomersWant(k, Tiers.Stored(b), Marks()) : 0;

        /// <summary>"12/40", what this season has given of its most; "12" with no limit.</summary>
        public static string Season(SettlementBanner b)
        {
            int most = RenownRules.SeasonMax(Max), n = Now(b, out RenownRules.Kept k) ? RenownRules.EarnedNow(k, Today, Days) : 0;
            return most == int.MaxValue ? n.ToString() : $"{n}/{most}";
        }

        /// <summary>What gives renown, for the mouseover.</summary>
        public static string Earns()
        {
            var l = new List<string>();
            void Add(string what, int n) { if (n > 0) l.Add($"{what} +{n}"); }
            Add("Boss beaten", PerBoss);
            Add("Building in use", PerBuilding);
            Add("First worker in a job", PerJob);
            l.Add($"Good day +{RenownRules.Say((int)Math.Round(VillagerConfig.RenownDay.Value * 100f))}");
            Add("Quest", VillagerConfig.RenownQuest.Value);
            Add("Raid held off", VillagerConfig.RenownRaid.Value);
            Add("Feast", VillagerConfig.RenownFeast.Value);
            if (VillagerConfig.RenownLeaver.Value > 0) l.Add($"Unhappy worker leaves -{VillagerConfig.RenownLeaver.Value}");
            return string.Join("\n", l.ToArray());
        }

        public static string SeasonAbout()
        {
            int left = RenownRules.DaysLeft(Today, Days);
            return $"From quests, raids, feasts\nCounts anew in {left} day{(left == 1 ? "" : "s")}";
        }

        // ---------- a day's life ----------

        /// <summary>How the settlement is doing now, from what this game has loaded.</summary>
        private static RenownRules.Life LifeOf(SettlementBanner b, out Dictionary<RoleSign.Role, int> use, out List<Villager.JobType> jobs)
        {
            List<Villager> people = Tiers.Workers(b);
            var l = new RenownRules.Life { People = people.Count };
            use = InUse(Settlement.For(b.transform.position, b.Range), people);
            jobs = new List<Villager.JobType>();
            for (int j = 0; j < Villager.JobCount; j++) if (Villager.Offered(j) && people.Any(v => v.Holds((Villager.JobType)j))) jobs.Add((Villager.JobType)j);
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
            // what each works in, a bit for each kind. A Storage site goes by its chests, so nobody is spent on one
            var works = new List<int>();
            foreach (Villager v in people)
            {
                if (v.IsDown) continue;
                int kinds = 0;
                for (int j = 0; j < Villager.JobCount; j++)
                    if (v.Holds((Villager.JobType)j))
                        foreach (RoleSign.Role r in Houses.WorkRoles((Villager.JobType)j)) if (r != RoleSign.Role.Storehouse) kinds |= 1 << (int)r;
                works.Add(kinds);
            }
            Dictionary<int, int> staffed = RenownRules.InUse(signs.Where(k => k.Key != RoleSign.Role.House && k.Key != RoleSign.Role.Storehouse).SelectMany(k => k.Value.Select(x => (int)k.Key)), works);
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
                    default: staffed.TryGetValue((int)kind.Key, out n); break;
                }
                use[kind.Key] = people.Count > 0 ? n : 0;
            }
            return use;
        }

        private static int PerBuilding => VillagerConfig.RenownBuildings.Value;
        private static int PerJob => VillagerConfig.RenownJob.Value;
        private static int MostHouses => VillagerConfig.RenownHouses.Value;

        private static int HousesIn(Dictionary<RoleSign.Role, int> use) => use.TryGetValue(RoleSign.Role.House, out int n) ? n : 0;

        /// <summary>The buildings that count, of those in use.</summary>
        private static int Counted(Dictionary<RoleSign.Role, int> use, int tier) =>
            RenownRules.Counted(use.Count(x => x.Key != RoleSign.Role.House && x.Value > 0), HousesIn(use), tier, MostHouses);

        /// <summary>"9/12": the buildings that count, of all that could at this tier. For the mouseover: which, and what's still to be had.</summary>
        public static string Buildings(SettlementBanner b, out string about)
        {
            LifeOf(b, out Dictionary<RoleSign.Role, int> use, out _);
            int tier = Tiers.Of(b), houses = RenownRules.HousesAt(tier, MostHouses), sleptIn = HousesIn(use), open = houses;
            var l = new List<string>();
            var have = new List<string>();
            var idle = new List<string>();
            var none = new List<string>();
            if (sleptIn > 0) have.Add(sleptIn > 1 ? $"House x{Mathf.Min(sleptIn, houses)}" : "House");
            if (sleptIn < houses) none.Add(houses - sleptIn > 1 ? $"House x{houses - sleptIn}" : "House");
            for (int r = 0; r < RoleSign.RoleTotal; r++)
            {
                var role = (RoleSign.Role)r;
                if (role == RoleSign.Role.House || !RoleSign.Offered(role)) continue;
                bool there = use.TryGetValue(role, out int n);
                if (!there && !Tiers.RoleOpen(role, b)) continue;
                open++;
                (n > 0 ? have : there ? idle : none).Add(RoleSign.RoleName(role));
            }
            if (have.Count > 0) l.Add($"+{PerBuilding} each: {string.Join(", ", have.ToArray())}");
            if (idle.Count > 0) l.Add("Not in use: " + string.Join(", ", idle.ToArray()));
            if (none.Count > 0) l.Add("Still to build: " + string.Join(", ", none.ToArray()));
            about = string.Join("\n", l.ToArray());
            return $"{Counted(use, tier)}/{open}";
        }

        /// <summary>"7/14": the jobs somebody has, of those open at this tier, and for the mouseover which.</summary>
        public static string Jobs(SettlementBanner b, out string about)
        {
            RenownRules.Life life = LifeOf(b, out _, out List<Villager.JobType> jobs);
            var none = new List<Villager.JobType>();
            for (int j = 0; j < Villager.JobCount; j++)
                if (Villager.Offered(j) && !jobs.Contains((Villager.JobType)j) && Tiers.JobOpen((Villager.JobType)j, b)) none.Add((Villager.JobType)j);
            string Names(List<Villager.JobType> of) => string.Join(", ", of.Select(Villager.JobName).ToArray());
            var l = new List<string>();
            if (jobs.Count > 0) l.Add($"+{PerJob} each: {Names(jobs)}");
            if (none.Count > 0) l.Add("Nobody yet: " + Names(none));
            int count = RenownRules.JobsCounted(jobs.Count, life.People);
            if (count < jobs.Count) l.Add($"Each needs a worker of its own: {count} count");
            about = string.Join("\n", l.ToArray());
            return $"{count}/{jobs.Count + none.Count}";
        }

        private static int WorthOf(RenownRules.Life l) => RenownRules.DayWorth(l, VillagerConfig.RenownDay.Value);

        /// <summary>"+0.35": what a day like now gives, and for the mouseover what it's made of.</summary>
        public static string EachDay(SettlementBanner b, out string about)
        {
            RenownRules.Life l = LifeOf(b, out _, out _);
            about = l.People == 0 ? "Nobody works here yet" :
                $"Fed {l.Fed}/{l.People}\nBeds {l.Housed}/{l.People}{(Wages.Wage > 0 ? $"\nPaid {l.Paid}/{l.People}" : "")}\nHappiness {l.Happy:0}/{RenownRules.HappyAll:0} %";
            return "+" + RenownRules.Say(WorthOf(l));
        }

        /// <summary>
        /// The days that are over, added in the morning, and a look at today and at the buildings. What can't be seen yet, with part of the
        /// settlement still on its way, isn't judged.
        /// </summary>
        private static void LookAtLife(SettlementBanner b, ZDO z, ref RenownRules.Kept k)
        {
            if (!s_watch.TryGetValue(b, out Watch w)) s_watch[b] = w = new Watch { Since = Time.time };
            var was = new RenownRules.DayBook { Day = z.GetInt(K_LifeDay, -1), Sum = z.GetInt(K_LifeSum, 0), Looks = z.GetInt(K_LifeLooks, 0), Last = z.GetInt(K_LifeLast, 0) };
            bool look = Time.time >= w.LifeAt;
            if (!look && was.Day == Today) return;
            int worth = -1;
            float here = Time.time - w.Since;
            if (look && here >= LoadLeast && (here >= LoadWait || Net.AreaLoaded(b.transform.position, b.Range)))
            {
                w.LifeAt = Time.time + LifeEvery;
                RenownRules.Life life = LifeOf(b, out Dictionary<RoleSign.Role, int> use, out List<Villager.JobType> jobs);
                worth = WorthOf(life);
                RenownRules.Build(ref k, RenownRules.TownWorth(Counted(use, Tiers.Stored(b)), RenownRules.JobsCounted(jobs.Count, life.People), PerBuilding, PerJob));
            }
            RenownRules.DayBook now = was;
            int due = RenownRules.LookAtDay(ref now, Today, worth, VillagerConfig.RenownAwayDays.Value);
            if (due > 0) RenownRules.Add(ref k, due);
            if (now.Day != was.Day) z.Set(K_LifeDay, now.Day);
            if (now.Sum != was.Sum) z.Set(K_LifeSum, now.Sum);
            if (now.Looks != was.Looks) z.Set(K_LifeLooks, now.Looks);
            if (now.Last != was.Last) z.Set(K_LifeLast, now.Last);
        }

        // ---------- writing, on the stone's game ----------

        private static void Save(ZDO z, RenownRules.Kept k)
        {
            void Set(int key, int value, int none) { if (z.GetInt(key, none) != value) z.Set(key, value); }
            Set(K_Points, k.Points, -1);
            Set(K_Best, k.Best, 0);
            Set(K_TierSeen, k.Tier, 0);
            Set(K_Day, k.Day, 0);
            Set(K_Earned, k.Earned, 0);
            Set(K_Bossed, k.Bossed, 0);
            Set(K_Part, k.Part, 0);
            Set(K_Built, k.Built, -1);
        }

        /// <summary>Its renown, ready to change.</summary>
        private static RenownRules.Kept Open(SettlementBanner b, ZDO z) => RenownRules.Settle(Load(z), Tiers.Stored(b), Marks(), BossWorth());

        private static bool Mine(SettlementBanner b) => b != null && b.NView != null && b.NView.IsValid() && b.NView.IsOwner();

        private static void Earn(SettlementBanner b, int amount)
        {
            ZDO z = b.NView.GetZDO();
            RenownRules.Kept k = Open(b, z);
            RenownRules.Earn(ref k, amount, Today, Days, Max);
            Save(z, k);
        }

        private static void Take(SettlementBanner b, What what)
        {
            if (what == What.Quest) { Earn(b, VillagerConfig.RenownQuest.Value); return; }
            if (what != What.Left) return;
            ZDO z = b.NView.GetZDO();
            RenownRules.Kept k = Open(b, z);
            RenownRules.Lose(ref k, VillagerConfig.RenownLeaver.Value);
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
        /// coming, as far as that game can tell: nobody loses renown to a day they weren't in the world.
        /// </summary>
        public static void WorkerLeft(Villager v)
        {
            if (On && v != null && v.HasHome && Players.ZdoOf(v.OwnerId) != null) Send(SettlementBanner.FindAtHome(v.HomePos), What.Left);
        }

        /// <summary>The cook laid a feast (on the stone's game).</summary>
        internal static void FeastLaid(SettlementBanner b)
        {
            if (On && Mine(b)) Earn(b, VillagerConfig.RenownFeast.Value);
        }

        /// <summary>Raised to a new tier (on the stone's game, just after it was written): its renown stays what it was.</summary>
        internal static void Raised(SettlementBanner b, int to)
        {
            if (!On || !Mine(b)) return;
            ZDO z = b.NView.GetZDO();
            RenownRules.Kept k = RenownRules.Settle(Load(z), to - 1, Marks(), BossWorth());
            k.Tier = to;
            Save(z, k);
        }

        // ---------- watching ----------

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + Every;
            if (!On || EnvMan.instance == null || ZoneSystem.instance == null || ZNet.instance == null) { s_from = 0f; s_shown.Clear(); s_points.Clear(); s_watch.Clear(); return; }
            if (s_from <= 0f) s_from = Time.time + Wait;
            foreach (SettlementBanner gone in s_watch.Keys.Where(x => !x).ToList()) s_watch.Remove(gone);
            if (Time.time >= s_from)
                foreach (SettlementBanner b in SettlementBanner.All)
                {
                    if (!Mine(b)) { s_watch.Remove(b); continue; }
                    try { Look(b); Tree.Keep(b); }
                    catch (Exception e) { VLog.Once("renown", "Couldn't look after a settlement's renown: " + e.Message); }
                }
            Show();
        }

        /// <summary>Bosses, buildings, days and raids, on the stone's game.</summary>
        private static void Look(SettlementBanner b)
        {
            ZDO z = b.NView.GetZDO();
            int had = z.GetInt(K_Points, -1);
            if (had >= 0 && !s_shown.ContainsKey(b)) s_shown[b] = had; // so a boss beaten while you were away is told when you're home
            RenownRules.Kept k = Open(b, z);
            LookAtLife(b, z, ref k);
            long from = z.GetLong(K_RaidFrom, 0L), to = z.GetLong(K_RaidTo, 0L), wasFrom = from, wasTo = to;
            if (RenownRules.RaidLook(ref from, ref to, RaidOn(b), (long)ZNet.instance.GetTimeSeconds()))
                RenownRules.Earn(ref k, VillagerConfig.RenownRaid.Value, Today, Days, Max);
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

        /// <summary>On each player's game: a line when the renown of a settlement they're in changes, whoever's game changed it.</summary>
        private static void Show()
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            foreach (SettlementBanner gone in s_shown.Keys.Where(x => !x).ToList()) s_shown.Remove(gone);
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                if (!b || !Now(b, out RenownRules.Kept k)) continue;
                if (!s_shown.TryGetValue(b, out int was)) { s_shown[b] = was = k.Points; }
                int had = 0, points = Tree.On ? Tree.Had(b) : 0;
                if (Tree.On && !s_points.TryGetValue(b, out had)) s_points[b] = had = points;
                if ((was == k.Points && points <= had) || Vector3.Distance(p.transform.position, b.transform.position) > b.Range + 30f) continue; // told once you're there
                if (Tree.On) s_points[b] = points;
                string more = points > had ? $"{points - had} point{(points - had == 1 ? "" : "s")} for the Tree" : "";
                if (was == k.Points) { p.Message(MessageHud.MessageType.TopLeft, $"{b.NameOr("Settlement")}: {more}"); continue; }
                s_shown[b] = k.Points;
                int want = NewcomersWant(b);
                p.Message(MessageHud.MessageType.TopLeft, $"{b.NameOr("Settlement")}: renown {k.Points} ({(k.Points > was ? "+" : "")}{k.Points - was})"
                    + (k.Points < was && want > 0 ? $". No newcomers under {want}" : "") + (more.Length > 0 ? ". " + more : ""));
                if (k.Points > was) Hugin.Tip(Hugin.Renown);
            }
        }

        // ---------- vlg_renown, for testing ----------

        /// <summary>How it stands, for the console.</summary>
        internal static string Report(SettlementBanner b)
        {
            if (!On) return "Renown is off (SettlementRenown or SettlementTree, with SettlementTiers on).";
            if (!Now(b, out RenownRules.Kept k)) return "Not in a settlement.";
            int tier = Tiers.Stored(b), left = RenownRules.DaysLeft(Today, Days), want = NewcomersWant(b);
            return $"{b.NameOr("Settlement")}, {Tiers.Name(tier)}: renown {k.Points}, the most so far {k.Best}."
                + (tier < Tiers.Top ? $" {Tiers.Name(tier + 1)} at {NeedOf(tier + 1)}." : "")
                + $" A day like now gives {EachDay(b, out string life)} ({life.Replace("\n", "; ")})."
                + $" Bosses {BossesBeaten(out _)}, {k.Bossed} renown."
                + $" Buildings {Buildings(b, out string what)} ({what.Replace("\n", "; ")})."
                + $" Jobs {Jobs(b, out string who)} ({who.Replace("\n", "; ")})."
                + $" Deeds {Season(b)}, day {Today}, {left} days left."
                + (want > 0 ? $" No newcomers under {want}." : "")
                + (Tree.On ? $" {Tree.Left(b)} points for the Tree." : "");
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
                Plugin.Log.LogWarning($"Villagers: {Net.PeerName(sender)} asked to set a settlement's renown but isn't an admin");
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
            RenownRules.Kept k = Open(b, z);
            k.Points = Mathf.Clamp(points, 0, RenownRules.Most);
            k.Best = Mathf.Max(k.Best, k.Points);
            Save(z, k);
        }
    }

    /// <summary>Shows or sets (admin) the renown of the settlement you stand in.</summary>
    internal class RenownCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "vlg_renown";
        public override string Help => "Shows the renown of the settlement you stand in, or sets it (admin). Usage: vlg_renown [number]";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (args.Length == 0 || !Renown.On || b == null) { global::Console.instance.Print(Renown.Report(b)); return; }
            if (!(ZNet.instance.IsServer() || Jotunn.Managers.SynchronizationManager.Instance.PlayerIsAdmin))
            {
                global::Console.instance.Print("Only admins can set a settlement's renown.");
                return;
            }
            if (!int.TryParse(args[0], out int points)) { global::Console.instance.Print(Help); return; }
            points = Mathf.Clamp(points, 0, RenownRules.Most);
            Renown.AskSet(b, points);
            global::Console.instance.Print($"{b.NameOr("Settlement")}'s renown is set to {points}.");
        }
    }
}
