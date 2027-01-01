using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages
{
    /// <summary>One kind of thing in a delivery. Food: what one is worth as food, in tenths of a meal (0: it isn't food).</summary>
    public struct Offered
    {
        public string Prefab;
        public int Count, Food;
        public Offered(string prefab, int count, int food) { Prefab = prefab; Count = count; Food = food; }
    }

    /// <summary>One line of what a village still needs.</summary>
    public struct Need { public string Prefab; public int Have, Of; public bool Met => Have >= Of; }

    /// <summary>
    /// What a village does with its state: takes deliveries, gets ready for its next stage, sets shares aside, knows who should be
    /// there. Only the game that runs the village (its marker's owner) calls what changes something.
    /// </summary>
    public static partial class VillageRules
    {
        public static VillageState Found(string id) => new VillageState { Id = id };

        /// <summary>The path a player picked; null before that, and when the file doesn't have it any more.</summary>
        public static StageDef PathOf(VillageDef d, VillageState s) => s.Path.Length > 0 ? d.Paths.Find(p => p.Key == s.Path) : null;

        /// <summary>Everything that stands by now, first to last.</summary>
        public static IEnumerable<StageDef> Stood(VillageDef d, VillageState s)
        {
            IEnumerable<StageDef> all = d.Stages.Take(Clamp(s.Stage, d) + 1);
            return s.PathStands && PathOf(d, s) is StageDef p ? all.Concat(new[] { p }) : all;
        }

        public static StageDef Now(VillageDef d, VillageState s) => Stood(d, s).Last();

        /// <summary>What it grows into next: a stage, or at the last one the path that was picked. Null when there's nothing (yet).</summary>
        public static StageDef Next(VillageDef d, VillageState s) =>
            s.Stage < 0 ? null : s.Stage + 1 < d.Stages.Count ? d.Stages[s.Stage + 1] : s.PathStands ? null : PathOf(d, s);

        /// <summary>It has come to where a player says what it should become.</summary>
        public static bool MayPick(VillageDef d, VillageState s) => d.Paths.Count > 0 && !s.PathStands && s.Stage + 1 >= d.Stages.Count && PathOf(d, s) == null;

        public static bool Pick(VillageDef d, VillageState s, string path, double now, double day)
        {
            if (!MayPick(d, s) || !d.Paths.Exists(p => p.Key == path)) return false;
            s.Path = path;
            Tick(d, s, now, day, 0, 0);
            return true;
        }
        private static int Clamp(int stage, VillageDef d) => Math.Max(0, Math.Min(stage, d.Stages.Count - 1));

        // ---- What it needs ----

        /// <summary>What one of something is worth as food, in tenths of a cooked boar steak (47 points of health and stamina).</summary>
        public static int FoodWorth(float health, float stamina, float eitr)
        {
            if (health <= 0f) return 0;
            double v = (Math.Max(0f, health) + Math.Max(0f, stamina) + Math.Max(0f, eitr) - 20.0) / 27.0 * 10.0;
            return (int)Math.Round(Math.Max(2.0, Math.Min(40.0, v)));
        }

        public static List<Need> Needs(VillageDef d, VillageState s)
        {
            StageDef next = Next(d, s);
            return next == null ? new List<Need>() : next.Asks.Select(a => new Need { Prefab = a.Prefab, Of = a.Count, Have = s.Got.TryGetValue(a.Prefab, out int n) ? Math.Min(n, a.Count) : 0 }).ToList();
        }

        public static bool FoodMet(VillageDef d, VillageState s) => Next(d, s) is StageDef n && s.Food >= n.Food * 10;
        public static bool JobMet(VillageDef d, VillageState s) => Next(d, s) is StageDef n && (n.Foes.Count == 0 || s.Job == JobState.Done);
        public static bool Met(VillageDef d, VillageState s) => Next(d, s) != null && FoodMet(d, s) && JobMet(d, s) && Needs(d, s).All(n => n.Met) && Grown(d, s);
        /// <summary>Days between the last of what a stage takes and the stage. Where the village builds one by one, each building has taken its own time.</summary>
        private static double WaitOf(VillageDef d, VillageState s) => d.Grows && Next(d, s) is StageDef n && n.Wants.Count > 0 ? 0.0 : d.Days;

        // ---- Deliveries ----

        /// <summary>How much of a pack the village would count now: what a window can show before anything is handed over.</summary>
        public static List<Counted> Would(VillageDef d, VillageState s, IEnumerable<Offered> items)
        {
            var list = new List<Counted>();
            StageDef next = s.ReadyAt > 0 ? null : Next(d, s);
            var site = SiteNeeds(d, s).ToDictionary(n => n.Prefab, n => n.Of - n.Have);
            if (next == null && site.Count == 0) return list;
            var need = next == null ? new Dictionary<string, int>() : Needs(d, s).ToDictionary(n => n.Prefab, n => n.Of - n.Have);
            int food = next == null ? 0 : next.Food * 10 - s.Food;
            // plainest food first, so a feast isn't spent where a steak does
            foreach (Offered o in items.OrderBy(i => i.Food).ThenBy(i => i.Prefab, StringComparer.Ordinal))
            {
                int left = o.Count;
                if (left > 0 && site.TryGetValue(o.Prefab, out int b) && b > 0) // the building first: it's what they see
                {
                    int take = Math.Min(left, b);
                    site[o.Prefab] = b - take;
                    left -= take;
                    list.Add(new Counted { Prefab = o.Prefab, Count = take, Each = ForSite });
                }
                if (left > 0 && need.TryGetValue(o.Prefab, out int n) && n > 0)
                {
                    int take = Math.Min(left, n);
                    need[o.Prefab] = n - take;
                    left -= take;
                    list.Add(new Counted { Prefab = o.Prefab, Count = take, Each = 0 });
                }
                if (left > 0 && o.Food > 0 && food > 0)
                {
                    int take = Math.Min(left, (food + o.Food - 1) / o.Food);
                    food -= take * o.Food;
                    list.Add(new Counted { Prefab = o.Prefab, Count = take, Each = o.Food });
                }
            }
            return list;
        }

        /// <summary>
        /// Counts a delivery and says how much of it was taken. The same number again gives the same answer and counts nothing,
        /// so a message that arrives twice, or is sent again because the answer got lost, does no harm.
        /// </summary>
        public static Receipt Give(VillageDef d, VillageState s, string id, IEnumerable<Offered> items, double now, double day) => Give(d, s, id, items, now, day, out _);

        /// <summary>done: how many of the things the village asks for are all there now and weren't before. (A building's goods count as one.)</summary>
        public static Receipt Give(VillageDef d, VillageState s, string id, IEnumerable<Offered> items, double now, double day, out int done)
        {
            done = 0;
            Receipt had = s.Receipts.Find(r => r.Id == id);
            if (had != null) return had;
            var got = new Receipt { Id = id, Stage = s.Mark, Site = s.SiteNo };
            got.Lines.AddRange(Would(d, s, items));
            if (got.Lines.Count == 0) return got; // nothing to remember
            int before = AllThere(d, s);
            foreach (Counted c in got.Lines) Count(s, c, c.Count);
            done = Math.Max(0, AllThere(d, s) - before);
            s.Receipts.Add(got);
            while (s.Receipts.Count > VillageState.MostReceipts) s.Receipts.RemoveAt(0);
            Tick(d, s, now, day, 0, 0);
            return got;
        }

        /// <summary>How many of the things asked for are all there: the food as one, and each of the goods.</summary>
        private static int AllThere(VillageDef d, VillageState s) => (SiteMet(d, s) ? 1 : 0) + (Next(d, s) is StageDef n ? Needs(d, s).Count(x => x.Met) + (n.Food > 0 && FoodMet(d, s) ? 1 : 0) : 0);

        private static void Count(VillageState s, Counted c, int n)
        {
            if (c.Each == ForSite) { s.Stock[c.Prefab] = Math.Max(0, (s.Stock.TryGetValue(c.Prefab, out int st) ? st : 0) + n); return; }
            if (c.Each < 0) return; // it only passed from hand to hand
            if (c.Each > 0) s.Food = Math.Max(0, s.Food + n * c.Each);
            else s.Got[c.Prefab] = Math.Max(0, (s.Got.TryGetValue(c.Prefab, out int had) ? had : 0) + n);
        }

        /// <summary>
        /// The player had fewer left than was counted (dropped some in the meantime): the receipt is put right to what they really
        /// gave. Saying it twice changes nothing more. Nothing is taken back once the next stage stands, or work on the building it was
        /// for has begun.
        /// </summary>
        public static bool Really(VillageDef d, VillageState s, string id, string prefab, int gave)
        {
            Receipt r = s.Receipts.Find(x => x.Id == id);
            if (r == null) return false;
            int over = r.Of(prefab) - Math.Max(0, gave);
            bool any = false;
            for (int i = r.Lines.Count - 1; i >= 0 && over > 0; i--)
            {
                Counted c = r.Lines[i];
                if (c.Prefab != prefab || (c.Each == ForSite ? r.Site != s.SiteNo || s.Building : r.Stage != s.Mark)) continue;
                int off = Math.Min(over, c.Count);
                if (off <= 0) continue;
                any = true;
                over -= off;
                c.Count -= off;
                r.Lines[i] = c;
                Count(s, c, -off);
            }
            if (any && s.ReadyAt > 0 && !Met(d, s)) s.ReadyAt = 0;
            return any;
        }

        /// <summary>What a receipt was for is over and done, at least in part: what was counted too much can't be put right any more.</summary>
        public static bool Past(VillageState s, Receipt r) =>
            (r.Stage != s.Mark && r.Lines.Exists(l => l.Each != ForSite)) || (r.Lines.Exists(l => l.Each == ForSite) && (r.Site != s.SiteNo || s.Building));

        // ---- Time ----

        /// <summary>
        /// Moves the village on to this moment. True when something changed that has to be saved. A clock that runs backwards (an
        /// older copy of the world) never leaves it waiting longer than a fresh wait would be. shareDays 0: leave the shares alone.
        /// </summary>
        public static bool Tick(VillageDef d, VillageState s, double now, double day, double shareDays, int mostShares)
        {
            bool changed = TakeOver(d, s);
            double days = WaitOf(d, s), wait = days * day * Quicker(s);
            // (a raid or an answer can add to it: that's why it may be a little more)
            if (s.ReadyAt > now + days * day + MostDelay * day) { s.ReadyAt = Math.Max(now + wait, 1e-3); changed = true; }
            if (s.ReadyAt <= 0 && Met(d, s)) { s.ReadyAt = Math.Max(now + wait, 1e-3); changed = true; }
            if (s.ReadyAt > 0 && Next(d, s) == null) { s.ReadyAt = 0; changed = true; }
            else if (s.ReadyAt > 0 && now >= s.ReadyAt)
            {
                Step(d, s);
                changed = true;
            }
            if (shareDays > 0 && ShareOf(d, s).Count > 0)
            {
                double every = shareDays * day * Quicker(s);
                if (s.ShareAt <= 0 || s.ShareAt > now + shareDays * day + MostDelay * day) { s.ShareAt = now + every; changed = true; }
                while (now >= s.ShareAt)
                {
                    changed = true;
                    if (s.Shares >= mostShares) { s.ShareAt = now + every; break; } // full: it starts over when one is picked up
                    AddShare(d, s, s.ShareAt);
                    s.ShareAt += every;
                }
            }
            return changed;
        }

        private const double MostDelay = 5.0;

        /// <summary>Each of a player's villagers who waits here makes everything take a tenth less, three of them at most.</summary>
        public static double Quicker(VillageState s) => 1.0 - 0.1 * Math.Max(0, Math.Min(3, s.Helpers));

        private static void Step(VillageDef d, VillageState s)
        {
            if (s.Stage + 1 < d.Stages.Count) s.Stage++;
            else s.PathStands = true;
            s.ReadyAt = 0;
            s.Food = 0;
            s.Got.Clear();
            s.Job = JobState.None;
            s.FoesOut = false;
            s.Foes.Clear();
        }

        // ---- Shares ----

        /// <summary>What one share holds: that of the last stage that names one.</summary>
        public static List<Goods> ShareOf(VillageDef d, VillageState s)
        {
            List<Goods> stage = Stood(d, s).LastOrDefault(x => x.Share.Count > 0)?.Share;
            if (stage == null) return new List<Goods>(); // no shares yet: what an answer adds comes with the first
            var sum = new Dictionary<string, int>();
            foreach (Goods g in stage.Concat(Settled(d, s).SelectMany(c => c.Share))) Put(sum, g.Prefab, g.Count);
            return sum.Select(g => new Goods(g.Key, g.Value)).ToList();
        }

        /// <summary>What's there to pick up now: the shares that wait, and what was set aside for errands and answers.</summary>
        public static List<Goods> Waiting(VillageDef d, VillageState s)
        {
            var sum = new Dictionary<string, int>(s.Aside);
            foreach (Goods g in ShareOf(d, s)) Put(sum, g.Prefab, g.Count * s.Shares);
            return sum.Where(g => g.Value > 0).Select(g => new Goods(g.Key, g.Value)).ToList();
        }

        private static void Put(Dictionary<string, int> sum, string prefab, int n) => sum[prefab] = (sum.TryGetValue(prefab, out int had) ? had : 0) + n;

        private static void Remember(VillageState s, string id, IEnumerable<Goods> goods)
        {
            var r = new Receipt { Id = id, Stage = s.Mark };
            r.Lines.AddRange(goods.Select(g => new Counted { Prefab = g.Prefab, Count = g.Count, Each = -1 }));
            s.Receipts.Add(r);
            while (s.Receipts.Count > VillageState.MostReceipts) s.Receipts.RemoveAt(0);
        }

        /// <summary>Hands out everything that waits, once per number: asked again, the answer is the same.</summary>
        public static List<Goods> Collect(VillageDef d, VillageState s, string id, double now, double day, double shareDays)
        {
            Receipt had = s.Receipts.Find(r => r.Id == id);
            if (had != null) return had.Lines.Select(l => new Goods(l.Prefab, l.Count)).ToList();
            List<Goods> goods = Waiting(d, s);
            if (goods.Count == 0) return goods;
            if (s.Shares > 0 && shareDays > 0) s.ShareAt = Math.Min(Math.Max(s.ShareAt, now), now + shareDays * day);
            s.Shares = 0;
            s.Aside.Clear();
            Remember(s, id, goods);
            return goods;
        }

        // ---- Paying for something at once ----

        /// <summary>
        /// Takes goods for one thing that's done there and then: all of it or nothing. The answer is what was taken; empty when it
        /// can't be done any more, or too little was offered. The same number again gives the same answer and does nothing.
        /// </summary>
        private static List<Goods> Pay(VillageState s, string id, List<Goods> needs, IEnumerable<Offered> items, Func<bool> act)
        {
            Receipt had = s.Receipts.Find(r => r.Id == id);
            if (had != null) return had.Lines.Select(l => new Goods(l.Prefab, l.Count)).ToList();
            List<Offered> pack = items.ToList();
            if (needs.Any(n => pack.Where(o => o.Prefab == n.Prefab).Sum(o => o.Count) < n.Count) || !act()) return new List<Goods>();
            if (needs.Count > 0) Remember(s, id, needs);
            return needs.ToList();
        }

        // ---- The job ----

        /// <summary>One name for each creature, in the order of their numbers.</summary>
        public static List<string> FoeList(StageDef next) => next == null ? new List<string>() : next.Foes.SelectMany(f => Enumerable.Repeat(f.Prefab, Math.Min(f.Count, 20))).ToList();

        public static bool TakeJob(VillageDef d, VillageState s)
        {
            StageDef next = Next(d, s);
            if (next == null || next.Foes.Count == 0 || s.Job != JobState.None) return false;
            s.Job = JobState.Taken;
            s.FoesOut = false;
            s.Foes.Clear();
            for (int i = 0; i < FoeList(next).Count; i++) s.Foes.Add(i);
            return true;
        }

        /// <summary>One of them died. Its number counts once, whoever says so and however often.</summary>
        public static bool FoeFell(VillageDef d, VillageState s, int stage, int number, double now, double day)
        {
            if (s.Job != JobState.Taken || stage != s.Mark || !s.Foes.Remove(number)) return false;
            if (s.Foes.Count == 0) { s.Job = JobState.Done; Tick(d, s, now, day, 0, 0); }
            return true;
        }

        /// <summary>None of them is left where they were set down (fallen far away, or gone some other way): the job is done.</summary>
        public static bool FoesAreGone(VillageDef d, VillageState s, double now, double day)
        {
            if (s.Job != JobState.Taken || !s.FoesOut) return false;
            s.Foes.Clear();
            s.Job = JobState.Done;
            Tick(d, s, now, day, 0, 0);
            return true;
        }

        // ---- Its buildings ----

        /// <summary>The buildings that should stand by now, in the order they go up. Not the one that's being made better: that's a building site.</summary>
        public static List<BuildDef> Builds(VillageDef d, VillageState s) => AllBuilds(d, s).Where(b => !(s.Raising && s.Building && b.Id == s.Site.Id)).ToList();

        /// <summary>That one too, as it was; each as good as it's been made.</summary>
        public static List<BuildDef> AllBuilds(VillageDef d, VillageState s) => Stood(d, s).SelectMany(x => x.Builds)
            .Concat(Answers(d, s).SelectMany(c => c.Builds)).Concat(DoneErrands(d, s).SelectMany(e => e.Builds)).Concat(AddedBuilds(d, s)).Select(b => AsRaised(d, s, b)).ToList();

        private static IEnumerable<ChoiceDef> Answers(VillageDef d, VillageState s) =>
            d.Requests.Where(r => s.Did.TryGetValue(r.Id, out int c) && c >= 0 && c < r.Choices.Count).Select(r => r.Choices[s.Did[r.Id]]);
        /// <summary>The answers whose doings are there by now.</summary>
        private static IEnumerable<ChoiceDef> Settled(VillageDef d, VillageState s) =>
            d.Requests.Where(r => !s.Later.ContainsKey(r.Id) && s.Did.TryGetValue(r.Id, out int c) && c >= 0 && c < r.Choices.Count).Select(r => r.Choices[s.Did[r.Id]]);
        private static IEnumerable<ErrandDef> DoneErrands(VillageDef d, VillageState s) => d.Errands.Where(e => s.Did.ContainsKey(e.Id));

        /// <summary>The supply route it has to offer now: that of the last stage (or path) with one. Null when there's none.</summary>
        public static StageDef RouteOf(VillageDef d, VillageState s) => Stood(d, s).LastOrDefault(x => x.RouteGet.Count > 0);

        /// <summary>Those that are to look mended by now.</summary>
        public static List<string> Mends(VillageDef d, VillageState s) => Stood(d, s).SelectMany(x => x.Mends).Distinct().ToList();

        // ---- Its people ----

        /// <summary>Everyone who's to be in the village now, at the place they have now: not who was sent off for a while, nor a fisherman without water.</summary>
        public static List<PersonDef> People(VillageDef d, VillageState s) => Everyone(d, s).Where(p => !s.Away.ContainsKey(p.Slot) && !NoPlace(d, s, p.Slot)).ToList();

        /// <summary>Everyone who belongs in the village by now, also those.</summary>
        private static List<PersonDef> Everyone(VillageDef d, VillageState s)
        {
            var list = new List<PersonDef>();
            // who came with an answer or an errand first, so a stage can still move them
            list.AddRange(Answers(d, s).SelectMany(c => c.People));
            list.AddRange(DoneErrands(d, s).Where(e => e.Who != null).Select(e => e.Who));
            foreach (StageDef st in Stood(d, s))
            {
                list.AddRange(st.People);
                foreach (PersonDef m in st.Moves)
                {
                    int i = list.FindIndex(p => p.Slot == m.Slot);
                    if (i < 0) continue;
                    PersonDef p0 = list[i];
                    list[i] = new PersonDef { Slot = p0.Slot, Name = p0.Name, Role = p0.Role, X = m.X, Z = m.Z, Range = m.Range > 0f ? m.Range : p0.Range };
                }
            }
            return list;
        }

        /// <summary>Someone died or left: their place stays empty for a while. Heard twice, the first time counts.</summary>
        public static bool Left(VillageState s, string slot, double now, double day, double days)
        {
            if (!s.Made.Remove(slot)) return false;
            s.Gone[slot] = now + Math.Max(0.0, days) * day;
            return true;
        }

        /// <summary>
        /// Who has to be made now. Someone who had their place and isn't there any more counts as gone, not as never made: so
        /// whatever happened to them, the village never fills up with the same person twice.
        /// </summary>
        public static List<PersonDef> ToMake(VillageDef d, VillageState s, ICollection<string> here, double now, double day, double days, out bool changed)
        {
            changed = false;
            var make = new List<PersonDef>();
            foreach (PersonDef p in People(d, s))
            {
                if (here.Contains(p.Slot))
                {
                    if (s.Made.Add(p.Slot)) changed = true;
                    if (s.Gone.Remove(p.Slot)) changed = true;
                    continue;
                }
                if (s.Made.Contains(p.Slot)) { Left(s, p.Slot, now, day, days); changed = true; continue; }
                if (s.Gone.TryGetValue(p.Slot, out double until))
                {
                    if (until > now + days * day) { s.Gone[p.Slot] = until = now + days * day; changed = true; }
                    if (now < until) continue;
                }
                make.Add(p);
            }
            return make;
        }

        /// <summary>
        /// Who may be asked to come along now, or "". Where a village has paths to pick from, that's for the path to say, not for the
        /// stages before it.
        /// </summary>
        public static string OfferSlot(VillageDef d, VillageState s, bool paths = true)
        {
            if (s.OfferTaken) return "";
            string who = paths && d.Paths.Count > 0 ? s.PathStands ? PathOf(d, s)?.Offer ?? "" : "" : Stood(d, s).Select(x => x.Offer).LastOrDefault(o => o.Length > 0) ?? "";
            return s.Away.ContainsKey(who) ? "" : who;
        }

        /// <summary>The shop's list as Villagers reads it: "Prefab:stack:price[:a day];...". All stages so far together.</summary>
        public static string ShopList(VillageDef d, VillageState s, Func<string, bool> known)
        {
            var by = new Dictionary<string, SaleDef>();
            var order = new List<string>();
            foreach (SaleDef x in Stood(d, s).SelectMany(x => x.Sells).Concat(Settled(d, s).SelectMany(c => c.Sells)).Concat(Caught(d, s)).Where(x => known(x.Prefab)))
            {
                if (!by.ContainsKey(x.Prefab)) order.Add(x.Prefab);
                by[x.Prefab] = x;
            }
            return string.Join(";", order.Select(p => by[p]).Select(x => $"{x.Prefab}:{x.Stack}:{Price(x.Price, s)}" + (x.Daily > 0 ? ":" + x.Daily : "")));
        }

        /// <summary>Goodwill makes a village's prices 3% lower for each point, or higher.</summary>
        public static int Price(int price, VillageState s) => Math.Max(1, (int)Math.Round(price * (1.0 - 0.03 * s.Goodwill)));

        public const int MostGoodwill = 10;
        public static void Think(VillageState s, int more) => s.Goodwill = Math.Max(-MostGoodwill, Math.Min(MostGoodwill, s.Goodwill + more));

        // ---- For the commands ----

        /// <summary>Everything the next stage asks for counts as delivered.</summary>
        public static bool Fill(VillageDef d, VillageState s, double now, double day)
        {
            StageDef next = Next(d, s);
            bool site = s.HasSite && !s.Building;
            if (site) foreach (Need n in SiteNeeds(d, s)) s.Stock[n.Prefab] = Math.Max(n.Of, n.Have);
            if (next == null) return site;
            s.Food = Math.Max(s.Food, next.Food * 10);
            foreach (Goods g in next.Asks) s.Got[g.Prefab] = g.Count;
            if (next.Foes.Count > 0) { s.Job = JobState.Done; s.Foes.Clear(); }
            Tick(d, s, now, day, 0, 0);
            return true;
        }

        /// <summary>One step on now, whatever it takes: the next building stands, or when it lacks none, the next stage.</summary>
        public static bool Skip(VillageDef d, VillageState s)
        {
            if (SkipSite(d, s)) return true;
            if (Next(d, s) == null) return false;
            Step(d, s);
            return true;
        }

        // ---- Places ----

        /// <summary>Points round a circle, for looking for a spot; the start differs for each village.</summary>
        public static List<P3> Ring(float radius, int points, int seed)
        {
            var list = new List<P3>();
            double start = ((uint)seed % 360) * Math.PI / 180.0;
            for (int i = 0; i < points; i++)
            {
                double a = start + i * 2.0 * Math.PI / points;
                list.Add(new P3((float)Math.Sin(a) * radius, 0f, (float)Math.Cos(a) * radius));
            }
            return list;
        }
    }

    /// <summary>
    /// A player's side of handing something over. They ask with a number; asked again every few seconds until there's an answer.
    /// Goods leave the pack only on a yes, and once. Then it watches that the village's saved state really shows the delivery (the
    /// game that counted it may have been gone before anyone else heard) and otherwise asks again under the same number.
    /// </summary>
    public sealed class Handover
    {
        public const double Again = 2.0, GiveUp = 20.0, Listen = 100.0;

        public readonly string Id;
        public readonly bool Share; // picking up shares instead of bringing something
        public List<Offered> Items;
        /// <summary>What the goods are for: "give" (what it needs), "answer", "feast". What and Which: which request, and which answer.</summary>
        public string For = "give", What = "";
        public int Which;
        private readonly double m_start;
        private double m_next;
        private double m_took = -1;

        public Handover(string id, bool share, List<Offered> items, double now)
        {
            Id = id; Share = share; Items = items ?? new List<Offered>();
            m_start = m_next = now;
        }

        public bool Answered => m_took >= 0;
        /// <summary>Nothing more to do for it.</summary>
        public bool Closed { get; private set; }
        /// <summary>No answer in all that time. It may still come; then it still counts.</summary>
        public bool Silent(double now) => !Answered && now - m_start > GiveUp;

        /// <summary>The village has counted exactly what was given. The number alone isn't enough: a second count may have taken less.</summary>
        private bool Agrees(Receipt r, bool past) => past ? Items.All(i => r.Of(i.Prefab) >= i.Count) : // that stage stands: too much can't be put right any more
            Items.All(i => r.Of(i.Prefab) == i.Count) && r.Lines.All(l => l.Count == 0 || Items.Exists(i => i.Prefab == l.Prefab));

        /// <summary>What the village counted that was never given: it has to hear the real number. (Of what was asked for only.)</summary>
        public List<Goods> TooMany(Receipt r) => !Answered || Share || r == null ? new List<Goods>()
            : r.Lines.Select(l => l.Prefab).Distinct().Select(p => new Goods(p, Items.Where(i => i.Prefab == p).Sum(i => i.Count))).Where(g => r.Of(g.Prefab) > g.Count).ToList();

        /// <summary>True when the question has to go out now. shown: what the village's saved state has under this number, or null. past: that was for a stage that stands by now.</summary>
        public bool Send(double now, Receipt shown, bool past = false)
        {
            bool receipt = shown != null;
            if (Closed) return false;
            if (!Answered)
            {
                if (now - m_start > GiveUp + Listen && !receipt) { Closed = true; return false; }
                // the answer got lost, but the state shows it was counted: ask on until told what to take
                if (now < m_next || (now - m_start > GiveUp && !receipt)) return false;
                m_next = now + Again;
                return true;
            }
            // goods that left the pack stay in question until the village is seen to have them: no giving up here
            if (Share || (receipt && Agrees(shown, past))) { Closed = true; return false; }
            if (now < m_next) return false;
            m_next = now + Again * 2;
            return true;
        }

        /// <summary>
        /// An answer: how many of each to take from the pack (or, for a share, to put in it). Less than nothing: give that many back,
        /// when a second count took fewer than the first. Null: not for this one, or nothing left to do.
        /// </summary>
        public Dictionary<string, int> Answer(string id, IEnumerable<Goods> counted, double now)
        {
            if (id != Id || Closed) return null;
            var sum = new Dictionary<string, int>();
            foreach (Goods g in counted) sum[g.Prefab] = (sum.TryGetValue(g.Prefab, out int n) ? n : 0) + g.Count;
            if (!Answered)
            {
                m_took = now;
                m_next = now + Again * 2;
                Remember(sum);
                if (sum.Count == 0 || Share) Closed = true;
                return sum;
            }
            var change = new Dictionary<string, int>();
            foreach (Offered had in Items)
            {
                int n = sum.TryGetValue(had.Prefab, out int x) ? x : 0;
                if (n < had.Count) change[had.Prefab] = n - had.Count;
            }
            Remember(sum);
            if (Items.Count == 0) Closed = true;
            return change.Count == 0 ? null : change;
        }

        /// <summary>From here on it stands for what was really taken: that's what a second question may ask for.</summary>
        private void Remember(Dictionary<string, int> sum)
        {
            Items = Items.Where(i => sum.TryGetValue(i.Prefab, out int n) && n > 0)
                .Select(i => new Offered(i.Prefab, Math.Min(i.Count, sum[i.Prefab]), i.Food)).ToList();
        }

        /// <summary>The pack held fewer than was asked for.</summary>
        public void Really(string prefab, int gave)
        {
            Items = Items.Select(i => i.Prefab == prefab ? new Offered(prefab, gave, i.Food) : i).Where(i => i.Count > 0).ToList();
        }
    }
}
