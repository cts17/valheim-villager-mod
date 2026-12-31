using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages.Tests
{
    internal static class VillageRulesTests
    {
        private const double Day = 1800;
        private static List<Offered> Pack(params object[] p)
        {
            var l = new List<Offered>();
            for (int i = 0; i < p.Length; i += 3) l.Add(new Offered((string)p[i], (int)p[i + 1], (int)p[i + 2]));
            return l;
        }
        private static VillageState Again(VillageState s) => VillageState.Read(s.Save()) ?? throw new Fail("can't be read: " + s.Save());

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Village: " + n, a));

            Add("the whole state comes back as it was saved", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("abc");
                s.Ground = true; s.GroundY = -0.125f; s.Begun["hut1"] = -77; s.Built.Add("fire"); s.Mended.Add("hut1"); s.Made.Add("elder"); s.Gone["anna"] = 12345.5; s.OfferTaken = true; s.ShareAt = 99.25; s.Shares = 2;
                VillageRules.Give(d, s, "d1", Pack("Wood", 4, 0, "Bread", 2, 13), 10, Day);
                s.Stage = 1; s.Got.Clear(); VillageRules.TakeJob(d, s); s.FoesOut = true; s.FoesX = 1.5f; s.FoesZ = -60f;
                VillageState r = Again(s);
                T.Eq(s.Save(), r.Save(), "same text");
                T.Eq(26, r.Food, "food"); T.Eq(-77, r.Begun["hut1"], "begun"); T.Near(-0.125f, r.GroundY, "ground"); T.Eq(3, r.Foes.Count, "foes"); T.Near(-60f, r.FoesZ, "spot");
                T.Eq(4, r.Receipts[0].Of("Wood"), "receipt"); T.Eq(12345.5, r.Gone["anna"], "gone"); T.True(r.OfferTaken, "offer");
                T.Eq(new VillageState { Id = "x" }.Save(), Again(new VillageState { Id = "x" }).Save(), "nearly empty");
            });
            Add("a state from a later version, or a damaged one, isn't read", () =>
            {
                T.True(VillageState.Read("v=2;id=a;stage=1") == null, "later");
                T.True(VillageState.Read("v=1;stage=1") == null, "no id");
                T.True(VillageState.Read("v=1;id=a;stage=one") == null, "damaged");
                T.True(VillageState.Read("") == null, "empty");
                T.True(VillageState.Read("v=1;id=a;got=Wood") == null, "cut off");
            });
            Add("a delivery takes what's needed and no more", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                Receipt r = VillageRules.Give(d, s, "1", Pack("Wood", 50, 0, "Resin", 9, 0, "Stone", 1, 0), 0, Day);
                T.Eq(10, r.Of("Wood"), "wood"); T.Eq(0, r.Of("Resin"), "resin"); T.Eq(1, r.Of("Stone"), "stone");
                T.Eq(0, VillageRules.Give(d, s, "2", Pack("Wood", 5, 0), 0, Day).Lines.Count, "enough wood");
            });
            Add("what's all there now counts as a delivery, once", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a"); int done;
                VillageRules.Give(d, s, "1", Pack("Wood", 9, 0), 0, Day, out done); T.Eq(0, done, "one short");
                VillageRules.Give(d, s, "2", Pack("Wood", 5, 0), 0, Day, out done); T.Eq(1, done, "all the wood");
                VillageRules.Give(d, s, "2", Pack("Wood", 5, 0), 0, Day, out done); T.Eq(0, done, "heard twice");
                VillageRules.Give(d, s, "3", Pack("Wood", 5, 0), 0, Day, out done); T.Eq(0, done, "nothing needed");
                VillageRules.Give(d, s, "4", Pack("Stone", 1, 0, "Bread", 99, 13), 0, Day, out done); T.True(done >= 1, "the last of it, also when that begins the next stage");
            });
            Add("the same delivery twice counts once", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                VillageRules.Give(d, s, "1", Pack("Wood", 4, 0), 0, Day);
                Receipt r = VillageRules.Give(d, Again(s), "1", Pack("Wood", 4, 0), 0, Day);
                T.Eq(4, r.Of("Wood"), "same answer");
                VillageRules.Give(d, s, "1", Pack("Wood", 4, 0), 0, Day);
                T.Eq(4, s.Got["Wood"], "counted once");
            });
            Add("two at once: together never more than it needs", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                T.Eq(7, VillageRules.Give(d, s, "1", Pack("Wood", 7, 0), 0, Day).Of("Wood"), "first");
                T.Eq(3, VillageRules.Give(d, s, "2", Pack("Wood", 7, 0), 0, Day).Of("Wood"), "second");
            });
            Add("better food counts for more, plain food goes first", () =>
            {
                T.Eq(10, VillageRules.FoodWorth(35, 12, 0), "steak"); T.Eq(0, VillageRules.FoodWorth(0, 0, 0), "no food");
                T.True(VillageRules.FoodWorth(80, 27, 0) > 25, "stew"); T.True(VillageRules.FoodWorth(7, 20, 0) < 5, "berries"); T.Eq(40, VillageRules.FoodWorth(200, 200, 200), "most");
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                Receipt r = VillageRules.Give(d, s, "1", Pack("Feast", 3, 40, "Steak", 2, 10), 0, Day); // needs 30 tenths
                T.Eq(2, r.Of("Steak"), "steaks"); T.Eq(1, r.Of("Feast"), "one feast"); T.True(VillageRules.FoodMet(d, s), "fed");
            });
            Add("fewer in the pack than was counted: put right once", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                VillageRules.Give(d, s, "1", Pack("Wood", 10, 0, "Stone", 4, 0, "Steak", 3, 10), 0, Day);
                T.True(s.ReadyAt > 0, "met");
                T.True(VillageRules.Really(d, s, "1", "Wood", 6), "changed"); T.Eq(6, s.Got["Wood"], "wood"); T.True(s.ReadyAt == 0, "not met any more");
                T.False(VillageRules.Really(d, s, "1", "Wood", 6), "once"); T.Eq(6, s.Got["Wood"], "wood still");
                VillageRules.Really(d, s, "1", "Steak", 1); T.Eq(10, s.Food, "food");
                T.False(VillageRules.Really(d, s, "9", "Wood", 0), "unknown delivery");
                VillageRules.Skip(d, s); VillageRules.Give(d, s, "2", Pack("DeerHide", 1, 0), 0, Day);
                T.False(VillageRules.Really(d, s, "1", "Stone", 0), "an earlier stage's delivery stays");
            });
            Add("the next stage stands a day after everything is there", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                T.False(VillageRules.Tick(d, s, 100, Day, 0, 0), "nothing to do");
                VillageRules.Give(d, s, "1", Pack("Wood", 10, 0, "Stone", 4, 0, "Steak", 3, 10), 100, Day);
                T.Eq(1900.0, s.ReadyAt, "ready"); T.Eq(0, VillageRules.Would(d, s, Pack("Wood", 5, 0)).Count, "takes nothing now");
                T.False(VillageRules.Tick(d, s, 1899, Day, 0, 0), "not yet"); T.Eq(0, s.Stage, "stage");
                T.True(VillageRules.Tick(d, s, 1900, Day, 0, 0), "now"); T.Eq(1, s.Stage, "stage"); T.Eq(0, s.Got.Count + s.Food, "counts from nothing");
                T.False(VillageRules.Tick(d, s, 5000, Day, 0, 0), "and waits");
            });
            Add("a clock that ran back doesn't leave it waiting for years", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                VillageRules.Give(d, s, "1", Pack("Wood", 10, 0, "Stone", 4, 0, "Steak", 3, 10), 1000000, Day);
                T.True(VillageRules.Tick(d, s, 50, Day, 0, 0), "put right"); T.Eq(1850.0, s.ReadyAt, "a fresh day");
            });
            Add("a stage without a wait, at the very start of a world", () =>
            {
                VillageDef d = VillageDef.Read("x", "days 0\nstage A\nstage B\nbring Wood 1");
                VillageState s = VillageRules.Found("a");
                VillageRules.Give(d, s, "1", Pack("Wood", 1, 0), 0, Day);
                VillageRules.Tick(d, s, 1, Day, 0, 0); T.Eq(1, s.Stage, "stage");
                VillageRules.Tick(d, s, 2, Day, 0, 0); T.Eq(1, s.Stage, "the last");
                T.Eq(0, VillageRules.Give(d, s, "2", Pack("Wood", 1, 0), 2, Day).Lines.Count, "needs nothing");
            });
            Add("shares: one every two days, three at most, no burst after a pick-up", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                VillageRules.Tick(d, s, 0, Day, 2, 3); T.Eq(0.0, s.ShareAt, "none in the first stage");
                s.Stage = 1;
                VillageRules.Tick(d, s, 100, Day, 2, 3); T.Eq(0, s.Shares, "not yet");
                VillageRules.Tick(d, s, 3700, Day, 2, 3); T.Eq(1, s.Shares, "one");
                VillageRules.Tick(d, s, 500000, Day, 2, 3); T.Eq(3, s.Shares, "three at most");
                List<Goods> got = VillageRules.Collect(d, s, "c1", 500000, Day, 2);
                T.Eq("Wood 15,Honey 3", string.Join(",", got), "all three"); T.Eq(0, s.Shares, "none left");
                T.Eq("Wood 15,Honey 3", string.Join(",", VillageRules.Collect(d, Again(s), "c1", 500000, Day, 2)), "same answer to the same question");
                T.Eq(0, VillageRules.Collect(d, s, "c2", 500000, Day, 2).Count, "nothing for another");
                VillageRules.Tick(d, s, 500001, Day, 2, 3); T.Eq(0, s.Shares, "no burst");
                VillageRules.Tick(d, s, 503601, Day, 2, 3); T.Eq(1, s.Shares, "two days later");
                s.Stage = 2; T.Eq("Wood 9", string.Join(",", VillageRules.ShareOf(d, s)), "bigger later");
            });
            Add("the job: each creature counts once", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                T.False(VillageRules.TakeJob(d, s), "none for the first");
                s.Stage = 1;
                T.True(VillageRules.TakeJob(d, s), "taken"); T.False(VillageRules.TakeJob(d, s), "once");
                T.Eq("Greyling,Greyling,Boar", string.Join(",", VillageRules.FoeList(VillageRules.Next(d, s))), "who");
                T.True(VillageRules.FoeFell(d, s, 1, 0, 0, Day), "first"); T.False(VillageRules.FoeFell(d, s, 1, 0, 0, Day), "heard twice"); T.False(VillageRules.FoeFell(d, s, 0, 1, 0, Day), "from another stage");
                T.False(VillageRules.FoesAreGone(d, s, 0, Day), "not set down yet");
                VillageRules.FoeFell(d, s, 1, 1, 0, Day); VillageRules.FoeFell(d, s, 1, 2, 0, Day);
                T.Eq(JobState.Done, s.Job, "done"); T.False(VillageRules.TakeJob(d, s), "not again");
                VillageRules.Give(d, s, "h", Pack("DeerHide", 2, 0), 0, Day); T.True(s.ReadyAt > 0, "that was all");
                VillageRules.Tick(d, s, Day, Day, 0, 0); T.Eq(2, s.Stage, "stage"); T.Eq(JobState.None, s.Job, "job cleared");
            });
            Add("buildings and people so far", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                T.Eq("hut1,hut2,fire", string.Join(",", VillageRules.Builds(d, s).Select(b => b.Id)), "found");
                s.Stage = 2;
                T.Eq("hut1,hut2,fire,longhouse", string.Join(",", VillageRules.Builds(d, s).Select(b => b.Id)), "all");
                T.Eq("hut1", string.Join(",", VillageRules.Mends(d, s)), "mended");
                PersonDef e = VillageRules.People(d, s).First(p => p.Slot == "elder");
                T.Near(1f, e.Z, "moved"); T.Eq(PersonRole.Elder, e.Role, "still the elder"); T.Near(3f, e.Range, "range kept");
                s.Stage = 9; T.Eq(4, VillageRules.Builds(d, s).Count, "a stage the file doesn't have any more");
            });
            Add("people: made once, replaced after a while, never doubled", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                string Who(double now, params string[] here) => string.Join(",", VillageRules.ToMake(d, s, here, now, Day, 3, out bool _).Select(p => p.Slot));
                T.Eq("elder,anna", Who(0), "both");
                T.Eq("", Who(10, "elder", "anna"), "there");
                T.Eq("", Who(20, "elder"), "gone without a word: not made at once");
                T.Eq("", Who(20 + 3 * Day - 1, "elder"), "not yet");
                T.Eq("anna", Who(20 + 3 * Day, "elder"), "three days later");
                T.Eq("", Who(30 + 3 * Day, "elder", "anna"), "back");
                T.True(VillageRules.Left(s, "elder", 0, Day, 3), "died"); T.False(VillageRules.Left(s, "elder", 500, Day, 3), "heard twice");
                T.Eq(3 * Day, s.Gone["elder"], "the first time counts");
                s.Gone["elder"] = 1e9; Who(100, "anna"); T.Eq(100 + 3 * Day, s.Gone["elder"], "clock ran back");
            });
            Add("the offer stands until someone takes it", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                T.Eq("", VillageRules.OfferSlot(d, s), "not yet"); s.Stage = 2; T.Eq("anna", VillageRules.OfferSlot(d, s), "now"); s.OfferTaken = true; T.Eq("", VillageRules.OfferSlot(d, s), "once");
            });
            Add("the shop grows; the latest price counts", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                T.Eq("", VillageRules.ShopList(d, s, _ => true), "none"); s.Stage = 1; T.Eq("Bread:1:20:5;Honey:1:12", VillageRules.ShopList(d, s, _ => true), "fed");
                s.Stage = 2; T.Eq("Honey:2:20", VillageRules.ShopList(d, s, p => p != "Bread"), "safe, without what the game doesn't know");
            });
            Add("fill and skip", () =>
            {
                VillageDef d = VillageDefTests.Def();
                VillageState s = VillageRules.Found("a");
                T.True(VillageRules.Fill(d, s, 5, Day), "fill"); T.True(s.ReadyAt > 0, "met"); T.True(VillageRules.Skip(d, s), "skip"); T.Eq(1, s.Stage, "stage");
                T.True(VillageRules.Fill(d, s, 5, Day), "fill the job too"); T.True(VillageRules.Met(d, s), "met"); VillageRules.Skip(d, s); T.False(VillageRules.Skip(d, s), "no more"); T.False(VillageRules.Fill(d, s, 5, Day), "nothing asked");
            });
            Add("only the last receipts are kept", () =>
            {
                VillageDef d = VillageDef.Read("x", "stage A\nstage B\nbring Wood 1000");
                VillageState s = VillageRules.Found("a");
                for (int i = 0; i < 100; i++) VillageRules.Give(d, s, "n" + i, Pack("Wood", 1, 0), 0, Day);
                T.Eq(VillageState.MostReceipts, s.Receipts.Count, "receipts"); T.Eq(100, s.Got["Wood"], "wood"); T.True(s.Save().Length < 1000, "short");
            });
        }
    }

    internal static class HandoverTests
    {
        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Handing over: " + n, a));
            Handover New() => new Handover("d", false, new List<Offered> { new Offered("Wood", 10, 0), new Offered("Stone", 5, 0) }, 100);
            Receipt Has(int wood, int stone) { var r = new Receipt { Id = "d" }; foreach (Goods g in G(wood, stone)) r.Lines.Add(new Counted { Prefab = g.Prefab, Count = g.Count }); return r; }
            Goods[] G(int wood, int stone) => new[] { new Goods("Wood", wood), new Goods("Stone", stone) }.Where(g => g.Count > 0).ToArray();

            Add("asked, answered, seen in the state, done", () =>
            {
                Handover h = New();
                T.True(h.Send(100, null), "asks"); T.False(h.Send(101, null), "waits"); T.True(h.Send(102, null), "asks again");
                Dictionary<string, int> take = h.Answer("d", G(8, 0), 103);
                T.Eq(8, take["Wood"], "wood"); T.Eq(1, take.Count, "nothing else");
                T.True(h.Answer("d", G(8, 0), 103.1) == null, "the second answer takes nothing");
                T.False(h.Send(104, Has(8, 0)), "seen"); T.True(h.Closed, "closed"); T.True(h.Answer("d", G(8, 0), 105) == null, "late answer");
            });
            Add("counted too much for a stage that stands by now: left at that", () =>
            {
                Handover h = New(); h.Send(100, null); h.Answer("d", G(10, 5), 101); h.Really("Wood", 3);
                T.True(h.Send(110, Has(10, 5)), "still asking"); T.False(h.Send(120, Has(10, 5), true), "past"); T.True(h.Closed, "closed");
            });
            Add("refused: nothing leaves the pack", () => { Handover h = New(); h.Send(100, null); T.Eq(0, h.Answer("d", G(0, 0), 101).Count, "nothing"); T.True(h.Closed, "closed"); });
            Add("an answer to another question", () => { Handover h = New(); T.True(h.Answer("x", G(8, 0), 101) == null, "not ours"); T.False(h.Answered, "still open"); });
            Add("counted, but lost with the game that counted it: asked again for the same goods, the rest given back", () =>
            {
                Handover h = New();
                h.Send(100, null); h.Answer("d", G(10, 5), 101);
                T.False(h.Send(103, null), "gives it time"); T.True(h.Send(106, null), "asks again");
                T.Eq(10, h.Items.First(i => i.Prefab == "Wood").Count, "the same");
                Dictionary<string, int> back = h.Answer("d", G(4, 5), 107); // someone else brought 6 in the meantime
                T.Eq(-6, back["Wood"], "six back"); T.Eq(1, back.Count, "stone counted");
                T.False(h.Send(111, Has(4, 5)), "seen"); T.True(h.Closed, "closed");
            });
            Add("less in the pack: that's what it asks for from then on", () => { Handover h = New(); h.Send(100, null); h.Answer("d", G(10, 5), 101); h.Really("Wood", 3); h.Really("Stone", 0); T.Eq(1, h.Items.Count, "wood only"); T.Eq(3, h.Items[0].Count, "three");
                T.Eq("Wood 3,Stone 0", string.Join(",", h.TooMany(Has(10, 5))), "and the village has to hear it"); T.False(h.Send(103, Has(10, 5)), "too soon"); T.False(h.Closed, "still in question");
                T.Eq(0, h.TooMany(Has(3, 0)).Count, "it heard"); T.False(h.Send(104, Has(3, 0)), "seen"); T.True(h.Closed, "closed"); });
            Add("no answer: gives up without taking anything, but a late yes still counts", () =>
            {
                Handover h = New();
                for (double t = 100; t < 120; t += 2) T.True(h.Send(t, null), "asks at " + t);
                T.False(h.Send(121, null), "stops"); T.True(h.Silent(121), "silent"); T.False(h.Closed, "but listening");
                T.True(h.Send(125, Has(10, 5)), "the state shows it was counted: asks what to take");
                T.Eq(10, h.Answer("d", G(10, 5), 126)["Wood"], "takes it now");
            });
            Add("no answer at all: closed in the end", () => { Handover h = New(); T.False(h.Send(221, null), "too late"); T.True(h.Closed, "closed"); });
            Add("three players, a bad connection and a village that changes hands: nothing lost, nothing doubled (2000 rounds)", () =>
            {
                for (int seed = 1; seed <= 2000; seed++) Rough(seed, false);
            });
            Add("the same for a village that asks for a building's goods (2000 rounds)", () => { for (int seed = 1; seed <= 2000; seed++) Rough(seed, true); });
            Add("a share is put in the pack once", () =>
            {
                var h = new Handover("c", true, null, 0); T.True(h.Send(0, null), "asks");
                T.Eq(3, h.Answer("c", new[] { new Goods("Honey", 3) }, 1)["Honey"], "honey"); T.True(h.Answer("c", new[] { new Goods("Honey", 3) }, 1) == null, "once"); T.True(h.Closed, "closed");
            });
        }

        /// <summary>
        /// Players bring wood at the same time. Questions and answers get lost, come late or come twice, and now and then the game
        /// that runs the village is gone before its last change was heard: the next one goes on from an older state. In the end
        /// the village must have counted exactly what left the packs.
        /// </summary>
        private static void Rough(int seed, bool building)
        {
            var rnd = new Random(seed);
            VillageDef d = VillageDef.Read("x", building ? "need x\nplot p at 0 0\nstage A\nstage B\nwant x 1\nbuilding b\ngives x 1\nbring Wood 60\nbring Stone 1000" : "stage A\nstage B\nbring Wood 60\nbring Stone 1000");
            VillageState s = VillageRules.Found("a");
            if (building) { VillageRules.Grow(d, s, 0, 1800, _ => null, out string picked, out _); T.Eq("picked", picked, "a building"); }
            // the first is what everyone has heard of; the later ones only the game that runs the village knows yet
            var past = new List<string> { s.Save() };
            var mail = new List<KeyValuePair<double, Action>>();
            var packs = new[] { 40, 40, 40 };
            var hands = new List<KeyValuePair<int, Handover>>();
            void Send(double now, Action a)
            {
                for (int i = rnd.Next(10) == 0 ? 2 : 1; i > 0; i--)
                    if (rnd.Next(5) > 0) mail.Add(new KeyValuePair<double, Action>(now + rnd.NextDouble() * 3, a));
            }
            for (double now = 0; now < 220; now += 0.25)
            {
                double t = now;
                if (now < 30 && rnd.Next(12) == 0)
                {
                    int who = rnd.Next(3);
                    if (packs[who] > 0 && !hands.Any(h => h.Key == who && !h.Value.Closed))
                        hands.Add(new KeyValuePair<int, Handover>(who, new Handover($"h{seed}n{hands.Count}", false, new List<Offered> { new Offered("Wood", rnd.Next(1, packs[who] + 1), 0) }, now)));
                }
                if (now < 40 && rnd.Next(60) == 0) { s = VillageState.Read(past[rnd.Next(past.Count)]); past.Clear(); past.Add(s.Save()); mail.Clear(); }
                if (rnd.Next(6) == 0) past.RemoveRange(0, past.Count - 1);
                VillageState heard = VillageState.Read(past[0]);
                foreach (KeyValuePair<int, Handover> h in hands)
                {
                    int who = h.Key;
                    Handover o = h.Value;
                    if (!o.Send(now, heard.Receipts.Find(r => r.Id == o.Id))) continue;
                    List<Offered> items = o.Items.ToList();
                    Send(now, () =>
                    {
                        Receipt r = VillageRules.Give(d, s, o.Id, items, 0, 1800);
                        past.Add(s.Save());
                        List<Goods> said = r.Lines.Select(l => new Goods(l.Prefab, l.Count)).ToList();
                        Send(t, () =>
                        {
                            Dictionary<string, int> change = o.Answer(o.Id, said, t);
                            if (change != null && change.TryGetValue("Wood", out int n)) packs[who] -= n;
                        });
                    });
                }
                foreach (KeyValuePair<double, Action> m in mail.Where(m => m.Key <= now).ToList()) { mail.Remove(m); m.Value(); }
                T.True(packs.All(p => p >= 0), $"round {seed}: nobody gave what they didn't have");
            }
            int counted = (building ? s.Stock : s.Got).TryGetValue("Wood", out int w) ? w : 0;
            T.Eq(120 - packs.Sum(), counted, $"round {seed}: what left the packs");
            T.True(counted <= 60, "no more than it needs");
        }
    }
}
