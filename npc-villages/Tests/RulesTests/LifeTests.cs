using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages.Tests
{
    /// <summary>Paths, requests, errands, raids, feasts and supply routes.</summary>
    internal static class LifeTests
    {
        private const double Day = 1800;
        private const string More = @"
feast Bread 2
feastfrom 2
raidminutes 2
raidloot 20
text raid_coming ""Smoke!""
stage Found
person elder elder at 0 2
stage Fed
bring Wood 1
share Honey 2
raid Greyling 3
sell Bread 1 100
offer elder
stage Big
bring Wood 2
raid Greydwarf 4
raid Boar 1
routepay CookedMeat 5
routeget Wood 20
path farming
title ""A farming village""
say ""Fields all round""
bring CarrotSeeds 3
build barn at 9 9
person ann villager at 1 9
sell Carrot 5 10
offer ann
path fighting
title ""A fort""
bring Bronze 2
offer elder
request refugees
from Fed
say ""Six people at the gate""
choice ""Take them in""
needs CookedMeat 10
goodwill 2
person ref villager at 4 4
build tent at -9 9
after ""They stay.""
choice ""Send them on""
goodwill -2
choice ""Give them a share""
loseshares 1
wait 0.5
request boar_trouble
from 2
again yes
say ""Boars""
choice ""Hunt""
raid 1
gain Coins 5
choice ""Fence""
needs Wood 5
errand lost
kind find
from Fed
say ""He's late""
person hunter villager at 5 9
foe Greyling 2
gain Coins 30
errand settler
kind escort
from Big
say ""Bring her""
person settler villager at 6 9
errand seeds
kind stolen
again yes
say ""Thieves""
thing ""the seed corn""
foe Greydwarf 2
goodwill 2
gain Honey 1
";
        /// <summary>The kinds from 0.3.0.</summary>
        private const string Wide = More + @"
request old_field
from Fed
say ""Bones or rest?""
choice ""Rest""
loseshares 1
takes 3
share Carrot 6
later ""Green again""
choice ""Bones""
needs Wood 5
share Carrot 3
request ann_goes
from Fed
again yes
about ref
say ""Can they go?""
choice ""Go""
away ref 2
takes 2
gain Coins 9
later ""They're back""
choice ""Stay""
loseshares 1
request shelf
from Fed
say ""One more thing""
choice ""Amber""
needs Wood 5
sell Amber 1 20 daily 5
choice ""Fish""
wait 1
sell FishCooked 1 9
errand herbs
kind search
from Fed
again yes
say ""They're all over""
count 3
foe Greyling 2
gain Honey 2
errand stew
kind deliver
from Fed
again yes
say ""No running""
seconds 60
errand graves
kind guard
from Fed
say ""Hold it""
seconds 90
waves 3
foe Greydwarf 2
errand fires
kind beacons
from Fed
again yes
night yes
say ""Light them""
count 3
seconds 100
";
        private static VillageDef WideDef() { VillageDef d = VillageDef.Read("w", Wide); T.Eq("", string.Join("|", d.Problems), "problems"); return d; }
        private static VillageState Out(VillageDef d, string errand)
        {
            VillageState s = At(1);
            T.True(VillageRules.OfferErrand(d, s, errand), "offered"); T.True(VillageRules.TakeErrand(d, s, errand), "taken");
            ErrandDef e = d.Errands.Find(x => x.Id == errand);
            if (e.HasPoints) for (int i = 0; i < e.Count; i++) s.ErrandPoints.Add(new P3(50 + i * 7, 0, -20.5f));
            s.ErrandSet = true;
            return Again(s);
        }
        private static VillageDef Def() { VillageDef d = VillageDef.Read("m", More); T.Eq("", string.Join("|", d.Problems), "problems"); return d; }
        private static List<Offered> Pack(params object[] p) { var l = new List<Offered>(); for (int i = 0; i < p.Length; i += 2) l.Add(new Offered((string)p[i], (int)p[i + 1], 0)); return l; }
        private static VillageState At(int stage) => new VillageState { Id = "v", Stage = stage };
        private static VillageState Again(VillageState s) { VillageState r = VillageState.Read(s.Save()) ?? throw new Fail("can't be read: " + s.Save()); T.Eq(s.Save(), r.Save(), "saved and read"); return r; }
        private static string Say(IEnumerable<Goods> g) => string.Join(",", g);

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Life: " + n, a));

            Add("the new lines of a village file", () =>
            {
                VillageDef d = Def();
                T.Eq(2, d.Paths.Count, "paths"); T.Eq("A farming village", d.Paths[0].Name, "title"); T.Eq("farming", d.Paths[0].Key, "key");
                T.Eq(3, d.Requests[0].Choices.Count, "choices"); T.Eq("They stay.", d.Requests[0].Choices[0].After, "after"); T.True(d.Requests[1].Again, "again");
                T.Eq(ErrandKind.Stolen, d.Errands[2].Kind, "kind"); T.Eq("the seed corn", d.Errands[2].Thing, "thing"); T.Eq("hunter", d.Errands[0].Who.Slot, "who");
                T.Eq(1, d.FeastFrom, "feasts from the second stage"); T.Eq(120, d.RaidSeconds, "raid"); T.Eq("Smoke!", d.Texts["raid_coming"], "text"); T.Eq("Wood 20", Say(d.Stages[2].RouteGet), "route");
            });
            Add("what's wrong with them is named and left out", () =>
            {
                VillageDef d = VillageDef.Read("x", "stage A\nrequest one\nsay \"x\"\nchoice \"a\"\ngoodwill -1\nrequest two\nfrom Nowhere\nsay \"y\"\nchoice \"a\"\ngoodwill -1\nchoice \"b\"\ngoodwill -1\nerrand e\nkind dance\nsay \"z\"\nerrand f\nkind stolen\nsay \"z\"\nerrand one\nsay \"lost with its heading\"\nperson p villager at 0 0\nstage B\nroutepay Wood 1\n");
                T.Eq(0, d.Requests.Count, "requests"); T.Eq(0, d.Errands.Count, "errands"); T.Eq(2, d.Stages.Count, "stages"); T.Eq(0, d.Stages[1].RoutePay.Count, "half a route"); T.Eq(0, d.AllPeople.Count(), "nobody");
                T.Eq(7, d.Problems.Count, string.Join(" | ", d.Problems));
            });
            Add("an answer that costs nothing is pointed out", () => { VillageDef d = VillageDef.Read("x", "stage A\nrequest one\nsay \"x\"\nchoice \"a\"\ngoodwill -1\nchoice \"b\"\ngoodwill 1"); T.Eq(1, d.Problems.Count, "says so"); T.Eq(1, d.Requests.Count, "still there"); });
            Add("everything new comes back as it was saved", () =>
            {
                var s = new VillageState { Id = "v", Stage = 2, Path = "farming", PathStands = true, Goodwill = -3, Helpers = 2, Asks = "refugees", AskAt = 5.5, Raid = RaidState.On, RaidAt = 7.25, RaidNo = 4, Looted = 9, Errand = "seeds", ErrandIs = ErrandState.Back, ErrandAt = 3, ErrandNo = 8, ErrandSet = true, ErrandX = -4.5f, ErrandZ = 80f, Carrier = -987654321012, FeastAt = 11, FeastUntil = 12 };
                s.Aside["Coins"] = 4; s.Did["lost"] = 0; s.Did["refugees"] = 2; s.Raiders.Add(3); s.ErrandFoes.Add(1);
                VillageState r = Again(s);
                T.Eq(-987654321012, r.Carrier, "carrier"); T.Eq(ErrandState.Back, r.ErrandIs, "errand"); T.Eq(2, r.Did["refugees"], "did"); T.Near(80f, r.ErrandZ, "spot"); T.Eq(3, r.Mark, "mark");
            });
            Add("a village saved by 0.1.0 is read as it was", () =>
            {
                VillageState s = VillageState.Read("v=1;id=ab12;stage=1;ground=31.5;food=20;got=Wood:4;built=fire,hut1;shareat=5000;shares=1;made=elder;receipts=d1*1:Wood*4*0");
                T.True(s != null, "read"); T.Eq(1, s.Stage, "stage"); T.Eq(4, s.Got["Wood"], "wood"); T.Eq(1, s.Shares, "share"); T.Eq(RaidState.None, s.Raid, "no raid"); T.Eq("", s.Path, "no path"); T.Eq(4, s.Receipts[0].Of("Wood"), "receipt");
                VillageDef d = Def();
                T.True(VillageRules.RaidTick(d, s, 9e6, Day, 4, true), "the first look only sets a date"); T.Eq(RaidState.None, s.Raid, "nobody raids at once");
            });
            Add("a path is picked at the last stage, asks its price, and stands like a stage", () =>
            {
                VillageDef d = Def();
                VillageState s = At(1);
                T.False(VillageRules.Pick(d, s, "farming", 0, Day), "too soon"); s.Stage = 2;
                T.True(VillageRules.MayPick(d, s), "now"); T.True(VillageRules.Next(d, s) == null, "nothing asked yet"); T.False(VillageRules.Pick(d, s, "sailing", 0, Day), "no such path");
                T.True(VillageRules.Pick(d, s, "farming", 0, Day), "picked"); T.False(VillageRules.Pick(d, s, "fighting", 0, Day), "once");
                T.Eq("", VillageRules.OfferSlot(d, s), "nobody joins before it stands");
                VillageRules.Give(d, s, "1", new List<Offered> { new Offered("CarrotSeeds", 5, 0) }, 0, Day); s = Again(s);
                VillageRules.Tick(d, s, Day, Day, 0, 0);
                T.True(s.PathStands, "stands"); T.Eq(2, s.Stage, "same stage"); T.Eq("A farming village", VillageRules.Now(d, s).Name, "name"); T.True(VillageRules.Next(d, s) == null, "done"); T.False(VillageRules.MayPick(d, s), "no more picking");
                T.Eq("barn", string.Join(",", VillageRules.Builds(d, s).Select(b => b.Id)), "its building"); T.Eq("elder,ann", string.Join(",", VillageRules.People(d, s).Select(p => p.Slot)), "its people"); T.Eq("ann", VillageRules.OfferSlot(d, s), "who joins");
                T.Eq("elder", VillageRules.OfferSlot(d, At(2), false), "without paths, the stage says"); T.True(VillageRules.ShopList(d, s, _ => true).Contains("Carrot:5:10"), "its shop"); T.Eq("Honey 2", Say(VillageRules.ShareOf(d, s)), "the share stays");
            });
            Add("a path that's no longer in the file can be picked again", () => { VillageDef d = Def(); VillageState s = At(2); s.Path = "gone"; T.True(VillageRules.MayPick(d, s), "pick"); });
            Add("requests come one at a time, wait for an answer, and only some come back", () =>
            {
                VillageDef d = Def();
                VillageState s = At(0);
                T.False(VillageRules.AskTick(d, s, 0, Day, 3), "none for this stage"); s.Stage = 1;
                VillageRules.AskTick(d, s, 100, Day, 3); T.Eq("", s.Asks, "in three days"); VillageRules.AskTick(d, s, 100 + 3 * Day, Day, 3); T.Eq("refugees", s.Asks, "the first");
                T.False(VillageRules.AskTick(d, s, 1e7, Day, 3), "it waits, however long");
                T.Eq("", Say(VillageRules.Answer(d, s, "a1", "refugees", 0, Pack("CookedMeat", 9), 1e7, Day, 3, out bool ok)), "too little"); T.False(ok, "not done"); T.Eq("refugees", s.Asks, "still open");
                T.Eq("CookedMeat 10", Say(VillageRules.Answer(d, s, "a2", "refugees", 0, Pack("CookedMeat", 12), 1e7, Day, 3, out ok)), "paid"); T.True(ok, "done"); T.Eq(2, s.Goodwill, "thanks"); T.Eq("", s.Asks, "closed");
                T.Eq("CookedMeat 10", Say(VillageRules.Answer(d, Again(s), "a2", "refugees", 0, Pack("CookedMeat", 12), 1e7, Day, 3, out ok)), "the same question, the same answer"); T.False(ok, "but nothing happens twice"); T.Eq(2, s.Goodwill, "once");
                T.Eq("", Say(VillageRules.Answer(d, s, "a3", "refugees", 1, Pack(), 1e7, Day, 3, out ok)), "someone else is too late"); T.False(ok, "late"); T.Eq(2, s.Goodwill, "still");
                T.Eq("tent", string.Join(",", VillageRules.Builds(d, s).Select(b => b.Id)), "their tent"); T.True(VillageRules.People(d, s).Any(p => p.Slot == "ref"), "they live here");
                double t = 1e7;
                for (int i = 0; i < 3; i++) { t += 4 * Day; VillageRules.AskTick(d, s, t, Day, 3); T.Eq("boar_trouble", s.Asks, "comes again"); VillageRules.Answer(d, s, "b" + i, "boar_trouble", 0, Pack(), t, Day, 3, out ok); T.True(ok, "free of goods"); }
                T.Eq(15, s.Aside["Coins"], "gains are set aside"); T.True(s.RaidAt > 0 && s.RaidAt <= t + Day, "and a raid within a day, never later than it would have come");
            });
            Add("an answer that costs a share needs one, and time is added to what they wait for", () =>
            {
                VillageDef d = Def();
                VillageState s = At(1);
                s.Asks = "refugees"; VillageRules.Answer(d, s, "a", "refugees", 2, Pack(), 0, Day, 3, out bool ok); T.False(ok, "no share to give");
                s.Shares = 2; s.ReadyAt = 500; VillageRules.Answer(d, s, "b", "refugees", 2, Pack(), 0, Day, 3, out ok); T.True(ok, "given"); T.Eq(1, s.Shares, "one less"); T.Eq(1400.0, s.ReadyAt, "half a day more");
                VillageRules.Tick(d, s, 1, Day, 0, 0); T.Eq(1400.0, s.ReadyAt, "and that stands");
            });
            Add("goodwill moves the prices, not below one coin", () =>
            {
                VillageState s = At(1); T.Eq(100, VillageRules.Price(100, s), "plain"); VillageRules.Think(s, 99); T.Eq(10, s.Goodwill, "most"); T.Eq(70, VillageRules.Price(100, s), "friends"); T.Eq(1, VillageRules.Price(1, s), "one coin");
                VillageRules.Think(s, -99); T.Eq(130, VillageRules.Price(100, s), "not friends"); T.True(VillageRules.ShopList(Def(), s, _ => true).Contains("Bread:1:130"), "in the shop");
            });
            Add("a raid waits for players, gives a warning, and is won when they're all dead", () =>
            {
                VillageDef d = Def();
                VillageState s = At(0); T.False(VillageRules.RaidTick(d, s, 0, Day, 4, true), "nothing worth robbing");
                s.Stage = 1; VillageRules.RaidTick(d, s, 10, Day, 4, true); T.Eq(10 + 4 * Day, s.RaidAt, "in four days");
                T.False(VillageRules.RaidTick(d, s, 1e6, Day, 4, false), "nobody there: it waits"); T.True(VillageRules.RaidTick(d, s, 1e6, Day, 4, true), "players there"); T.Eq(RaidState.Coming, s.Raid, "warning"); T.Eq(1e6 + 45, s.RaidAt, "time to get ready");
                T.Eq(3, VillageRules.RaiderList(d, s, 1).Count, "alone"); T.Eq(6, VillageRules.RaiderList(d, s, 3).Count, "three players"); T.Eq(9, VillageRules.RaiderList(d, s, 50).Count, "never more than three times as many");
                VillageRules.RaidBegins(d, s, 3, 1e6 + 45); T.False(VillageRules.RaiderFell(s, s.RaidNo - 1, 0), "from another raid");
                for (int i = 0; i < 3; i++) { T.Eq(VillageRules.RaidEnd.NotYet, VillageRules.RaidSecond(d, s, 1, 1e6 + 50 + i, Day, 4, 3), "on"); s = Again(s); T.True(VillageRules.RaiderFell(s, s.RaidNo, i), "fell"); T.False(VillageRules.RaiderFell(s, s.RaidNo, i), "once"); }
                T.Eq(VillageRules.RaidEnd.Won, VillageRules.RaidSecond(d, s, 0, 1e6 + 60, Day, 4, 3), "won"); T.Eq(1, s.Shares, "a share more"); T.Eq(1, s.Goodwill, "thanks"); T.Eq(RaidState.None, s.Raid, "over"); T.Eq(1e6 + 60 + 4 * Day, s.RaidAt, "four days of rest");
            });
            Add("a lost raid takes one share, or half a day, and nothing else", () =>
            {
                VillageDef d = Def();
                VillageState s = At(2); s.Shares = 2; s.Got["Wood"] = 1; s.Path = "farming"; s.Aside["Coins"] = 9;
                void Raid() { s.Raid = RaidState.Coming; s.RaidNo++; VillageRules.RaidBegins(d, s, 5, 1000); }
                Raid(); VillageRules.RaidEnd e; int n = 0; do { e = VillageRules.RaidSecond(d, s, 5, 1001 + n, Day, 4, 3); n++; } while (e == VillageRules.RaidEnd.NotYet);
                T.Eq(VillageRules.RaidEnd.Lost, e, "lost"); T.Eq(4, n, "five of them, twenty to take"); T.Eq(1, s.Shares, "a share"); T.Eq(2, s.Stage, "stage"); T.Eq(1, s.Got["Wood"], "what was brought stays"); T.Eq(9, s.Aside["Coins"], "what was set aside stays"); T.Eq(0, s.Goodwill, "no hard feelings");
                s.Shares = 0; s.ReadyAt = 2000; Raid(); while (VillageRules.RaidSecond(d, s, 9, 1001, Day, 4, 3) == VillageRules.RaidEnd.NotYet) { } T.Eq(2900.0, s.ReadyAt, "half a day later");
                Raid(); T.Eq(VillageRules.RaidEnd.Over, VillageRules.RaidSecond(d, s, 9, 1121, Day, 4, 3), "time's up"); T.Eq(2900.0, s.ReadyAt, "nothing lost");
            });
            Add("an errand: taken once, creatures first, then home", () =>
            {
                VillageDef d = Def();
                VillageState s = At(1);
                VillageRules.ErrandTick(d, s, 0, Day, 2, true); T.Eq(ErrandState.None, s.ErrandIs, "later"); VillageRules.ErrandTick(d, s, 2 * Day, Day, 2, true); T.Eq("lost", s.Errand, "offered");
                T.False(VillageRules.TakeErrand(d, s, "seeds"), "another one"); T.True(VillageRules.TakeErrand(d, s, "lost"), "taken"); T.False(VillageRules.TakeErrand(d, s, "lost"), "once");
                T.False(VillageRules.Reach(d, s, s.ErrandNo, 7, 0, Day, 2), "not set up yet"); s.ErrandSet = true; T.False(VillageRules.Reach(d, s, s.ErrandNo, 7, 0, Day, 2), "creatures first");
                VillageRules.ErrandFoeFell(s, s.ErrandNo, 0); T.False(VillageRules.ErrandFoeFell(s, s.ErrandNo, 0), "once"); T.False(VillageRules.ErrandFoeFell(s, s.ErrandNo - 1, 1), "an older one's"); VillageRules.ErrandFoeFell(s, s.ErrandNo, 1);
                T.True(VillageRules.Reach(d, s, s.ErrandNo, 7, 100, Day, 2), "found"); T.Eq(ErrandState.None, s.ErrandIs, "done"); T.Eq(30, s.Aside["Coins"], "reward"); T.Eq(1, s.Goodwill, "thanks");
                T.True(VillageRules.People(d, s).Any(p => p.Slot == "hunter"), "lives here"); T.Eq("", string.Join(",", VillageRules.ToMake(d, s, new[] { "elder", "hunter" }, 100, Day, 3, out bool _).Select(p => p.Slot)), "not made twice");
                T.Eq("Coins 30", Say(VillageRules.Collect(d, s, "c", 100, Day, 2)), "picked up"); T.Eq("Coins 30", Say(VillageRules.Collect(d, Again(s), "c", 100, Day, 2)), "same answer"); T.Eq("", Say(VillageRules.Collect(d, s, "c2", 100, Day, 2)), "once");
            });
            Add("something stolen, or someone on the way, goes back where it was when its bearer is gone", () =>
            {
                VillageDef d = Def();
                VillageState s = At(1); s.Did["lost"] = 0; s.Errand = "seeds"; s.ErrandIs = ErrandState.Offered; VillageRules.TakeErrand(d, s, "seeds"); s.ErrandSet = true; s.ErrandFoes.Clear();
                T.True(VillageRules.Reach(d, s, s.ErrandNo, 7, 0, Day, 2), "picked up"); T.Eq(ErrandState.Back, s.ErrandIs, "on the way"); T.False(VillageRules.Reach(d, s, s.ErrandNo, 8, 0, Day, 2), "nobody else"); T.Eq(7L, s.Carrier, "whose");
                T.True(VillageRules.PutBack(s), "dropped"); T.True(VillageRules.Reach(d, s, s.ErrandNo, 8, 0, Day, 2), "someone else"); T.True(VillageRules.Finish(d, s, 0, Day, 2), "home"); T.False(VillageRules.Finish(d, s, 0, Day, 2), "once"); T.Eq(1, s.Aside["Honey"], "reward");
                VillageRules.ErrandTick(d, s, 1, Day, 2, true); T.Eq(ErrandState.None, s.ErrandIs, "a rest first"); VillageRules.ErrandTick(d, s, 2 * Day, Day, 2, true); T.Eq("seeds", s.Errand, "may come again");
            });
            Add("who died on the way home may be looked for another time; without people only things are stolen", () =>
            {
                VillageDef d = Def();
                VillageState s = At(2); s.Did["lost"] = 0; s.ErrandAt = 1; VillageRules.ErrandTick(d, s, 2, Day, 2, true); T.Eq("settler", s.Errand, "settler"); VillageRules.TakeErrand(d, s, "settler"); VillageRules.EndErrand(s, 5, Day, 2); T.False(s.Did.ContainsKey("settler"), "not done"); T.Eq(0, s.Goodwill, "no harm");
                s.ErrandAt = 1; VillageRules.ErrandTick(d, s, 2, Day, 2, false); T.Eq("seeds", s.Errand, "no people");
            });
            Add("a feast: paid for whole, then not again for a while", () =>
            {
                VillageDef d = Def();
                VillageState s = At(0); T.False(VillageRules.MayFeast(d, s, 0), "too early"); s.Stage = 1;
                VillageRules.HoldFeast(d, s, "f", Pack("Bread", 1), 100, Day, 6, 180, out bool ok); T.False(ok, "too little");
                T.Eq("Bread 2", Say(VillageRules.HoldFeast(d, s, "g", Pack("Bread", 4), 100, Day, 6, 180, out ok)), "paid"); T.True(ok, "held"); T.Eq(280.0, s.FeastUntil, "until"); T.False(VillageRules.MayFeast(d, s, 300), "not again yet"); T.True(VillageRules.MayFeast(d, s, 100 + 6 * Day), "six days later");
                T.True(VillageRules.FeastClock(s, 0, Day, 1, 60), "clock ran back"); T.Eq(Day, s.FeastAt, "a day at most");
            });
            Add("villagers on loan make things go quicker, three of them at most", () => { VillageDef d = Def(); VillageState s = At(0); s.Helpers = 9; VillageRules.Give(d, s, "1", Pack("Wood", 1), 0, Day); T.Near(1260f, (float)s.ReadyAt, "three tenths less"); });
            Add("supply route: trips by the clock, pay first, no more than a few at once", () =>
            {
                int meat = 23, wood = 0, room = 1000;
                bool Leave() { if (meat < 5) return false; meat -= 5; return true; }
                bool Unload() { if (wood + 20 > room) return false; wood += 20; return true; }
                double b = RouteRules.Run(0, 100, 1000, Leave, Unload); T.Eq(1100.0, b, "off"); T.Eq(18, meat, "paid"); T.Eq(0, wood, "nothing yet");
                b = RouteRules.Run(b, 1099, 1000, Leave, Unload); T.Eq(18, meat, "still away"); b = RouteRules.Run(b, 1100, 1000, Leave, Unload); T.Eq(20, wood, "back"); T.Eq(2100.0, b, "and off again");
                b = RouteRules.Run(b, 4200, 1000, Leave, Unload); T.Eq(80, wood, "three trips in the meantime"); T.Eq(0.0, b, "no pay left: it waits"); T.Eq(3, meat, "what's too little stays");
                meat = 500; b = RouteRules.Run(0, 5000, 1000, Leave, Unload); b = RouteRules.Run(b, 9e9, 1000, Leave, Unload); T.Eq(180, wood, "a year away: five trips"); T.Eq(9e9 + 1000, b, "and on from now"); T.Eq(470, meat, "each one paid for");
                room = wood; double full = RouteRules.Run(b, b + 5, 1000, Leave, Unload); T.Eq(b, full, "full: the cart waits"); T.Eq(470, meat, "and takes nothing"); room = 9999; RouteRules.Run(full, b + 6, 1000, Leave, Unload); T.Eq(200, wood, "unloaded once there's room");
                T.Eq(1003.0, RouteRules.Run(9e9, 3, 1000, Leave, Unload), "clock ran back");
            });
            Add("what's agreed on is written on the crate and read again", () =>
            {
                var t = new RouteTerms { Village = "ab12", Name = "Old | Camp", Seconds = RouteTerms.TripSeconds(2000, 2, Day), Pay = { new Goods("CookedMeat", 5) }, Get = { new Goods("Wood", 20), new Goods("Honey", 2) } };
                RouteTerms r = RouteTerms.Read(t.Save()); T.Eq("Old   Camp", r.Name, "name"); T.Eq(3 * Day, r.Seconds, "two days and one for the road"); T.Eq("Wood 20,Honey 2", Say(r.Get), "get"); T.Eq("CookedMeat 5", Say(r.Pay), "pay");
                var crates = new[] { new KeyValuePair<long, string>(7, t.Save()), new KeyValuePair<long, string>(8, ""), new KeyValuePair<long, string>(9, "nonsense") };
                T.True(RouteRules.HasOne(crates, 7, "ab12"), "one already"); T.False(RouteRules.HasOne(crates, 7, "cd34"), "another village"); T.False(RouteRules.HasOne(crates, 8, "ab12"), "a crate without a route"); T.False(RouteRules.HasOne(crates, 9, "ab12"), "someone else");
                foreach (string bad in new[] { "", null, "1|a|b|x|Wood:1|Wood:1", "1|a|b|5|Wood|Wood:1", "2|a|b|5|Wood:1|Wood:1", "1|a|b|5||Wood:1" }) T.True(RouteTerms.Read(bad) == null, "not readable: " + bad);
            });
            Add("the small test village has none of it", () =>
            {
                VillageDef d = VillageDef.Read("t", "stage A\nstage B\nbring Wood 1"); VillageState s = At(1); string was = s.Save();
                T.False(VillageRules.AskTick(d, s, 1e6, Day, 1) || VillageRules.ErrandTick(d, s, 1e6, Day, 1, true) || VillageRules.RaidTick(d, s, 1e6, Day, 1, true) || VillageRules.MayFeast(d, s, 1e6) || VillageRules.MayPick(d, s), "nothing happens"); T.Eq(was, s.Save(), "nothing changed");
            });
            Add("an answer that takes time: what it brings comes later, once, with its words", () =>
            {
                VillageDef d = WideDef(); VillageState s = At(1); s.Shares = 1;
                T.True(VillageRules.Ask(d, s, "old_field"), "asked"); VillageRules.Answer(d, s, "a", "old_field", 0, Pack(), 100, Day, 3, out bool ok); T.True(ok, "rest"); T.Eq(0, s.Shares, "a share less"); s = Again(s);
                T.Eq("Honey 2", Say(VillageRules.ShareOf(d, s)), "not yet"); T.False(VillageRules.Ask(d, s, "old_field"), "not asked again meanwhile");
                T.Eq(0, VillageRules.LaterTick(d, s, 100 + 2.9 * Day, Day, out bool changed).Count, "nothing yet"); T.False(changed, "nothing to save");
                T.Eq("old_field", string.Join(",", VillageRules.LaterTick(d, s, 100 + 3 * Day, Day, out changed)), "now"); T.True(changed, "saved");
                T.Eq("Honey 2,Carrot 6", Say(VillageRules.ShareOf(d, Again(s))), "in every share"); T.Eq(0, VillageRules.LaterTick(d, s, 1e7, Day, out _).Count, "once");
                s.Stage = 0; T.Eq(0, VillageRules.ShareOf(d, s).Count, "but no shares before their time");
            });
            Add("someone sent away is gone for as long, isn't replaced, and comes back", () =>
            {
                VillageDef d = WideDef(); VillageState s = At(1); s.Did["refugees"] = 0;
                string People() => string.Join(",", VillageRules.People(d, s).Select(p => p.Slot).OrderBy(x => x, StringComparer.Ordinal));
                VillageRules.ToMake(d, s, new[] { "elder", "ref" }, 100, Day, 3, out _); T.Eq("elder,ref", People(), "there");
                VillageRules.Ask(d, s, "ann_goes"); VillageRules.Answer(d, s, "a", "ann_goes", 0, Pack(), 100, Day, 3, out bool ok); T.True(ok, "goes"); s = Again(s);
                T.Eq("elder", People(), "gone"); T.Eq(0, VillageRules.ToMake(d, s, new[] { "elder" }, 200, Day, 3, out _).Count, "nobody in their place"); T.Eq(0, s.Gone.Count, "nobody died"); T.Eq(0, s.Aside.Count, "nothing yet");
                d.Requests.RemoveAll(r => r.Id != "ann_goes" && r.Id != "refugees"); s.AskAt = 1;
                VillageRules.AskTick(d, s, 300, Day, 3); T.Eq("", s.Asks, "not asked while they're away");
                VillageRules.LaterTick(d, s, 100 + 2 * Day, Day, out _); T.Eq("elder,ref", People(), "back"); T.Eq(9, s.Aside["Coins"], "with something"); T.Eq("ref", VillageRules.ToMake(d, s, new[] { "elder" }, 2e4, Day, 3, out _).Single().Slot, "made again at once");
            });
            Add("a clock that ran back keeps nobody away for longer", () =>
            {
                VillageDef d = WideDef(); VillageState s = At(1);
                VillageRules.Ask(d, s, "ann_goes"); VillageRules.Answer(d, s, "a", "ann_goes", 0, Pack(), 1e8, Day, 3, out _);
                VillageRules.LaterTick(d, s, 100, Day, out bool changed); T.True(changed, "put right"); T.Eq(1, VillageRules.LaterTick(d, s, 100 + 2.1 * Day, Day, out _).Count, "two days from then");
                VillageRules.LaterTick(d, s, 100 + 31 * Day, Day, out _); T.Eq(0, s.Away.Count, "back at last");
            });
            Add("what the shop gets for good depends on the answer", () =>
            {
                VillageDef d = WideDef();
                foreach (int i in new[] { 0, 1 })
                {
                    VillageState s = At(1); VillageRules.Ask(d, s, "shelf"); VillageRules.Answer(d, s, "a", "shelf", i, Pack("Wood", 5), 100, Day, 3, out bool ok); T.True(ok, "answered");
                    string shop = VillageRules.ShopList(d, Again(s), _ => true); T.Eq(i == 0, shop.Contains("Amber"), "amber"); T.Eq(i == 1, shop.Contains("FishCooked"), "fish");
                }
            });
            Add("lines that make no sense in the new kinds are named", () =>
            {
                VillageDef d = VillageDef.Read("x", "stage A\nperson e elder at 0 0\nrequest one\nagain yes\nsay \"x\"\nchoice \"a\"\naway e 2\nwait 1\nchoice \"b\"\naway nobody 2\nwait 1\nshare Wood 1\nerrand g\nkind guard\nsay \"x\"\nerrand s\nkind stolen\nnight yes\nfoe Boar 1\nsay \"x\"");
                T.Eq(5, d.Problems.Count, string.Join(" | ", d.Problems)); T.False(d.Requests[0].Again, "asked once"); T.False(d.Errands.Single().Night, "by day too");
            });
            Add("a search: each thing counts once, whoever finds it, and the creatures needn't die", () =>
            {
                VillageDef d = WideDef(); VillageState s = Out(d, "herbs"); T.Eq(0, s.ErrandFoes.Count, "nobody to kill"); T.Eq(3, s.ErrandPoints.Count, "places");
                T.True(VillageRules.Reach(d, s, 1, 5, 10, Day, 2, 1), "one"); T.False(VillageRules.Reach(d, s, 1, 6, 10, Day, 2, 1), "that one again"); T.False(VillageRules.Reach(d, s, 1, 6, 10, Day, 2, 3), "no such place"); s = Again(s);
                T.True(VillageRules.Reach(d, s, 1, 6, 10, Day, 2, 0), "two"); T.Eq(ErrandState.Taken, s.ErrandIs, "one left"); T.True(VillageRules.Reach(d, s, 1, 5, 10, Day, 2, 2), "three");
                T.Eq(ErrandState.None, s.ErrandIs, "done"); T.Eq(2, s.Aside["Honey"], "thanks"); T.Eq(0, s.ErrandPoints.Count, "cleaned up");
            });
            Add("a delivery: in time by who carries it, or again from the start", () =>
            {
                VillageDef d = WideDef(); VillageState s = Out(d, "stew");
                T.False(VillageRules.Reach(d, s, 1, 5, 10, Day, 2), "nobody has it"); T.True(VillageRules.Carry(d, s, 1, 5, 100), "taken along"); T.False(VillageRules.Carry(d, s, 1, 6, 100), "by one"); s = Again(s);
                T.False(VillageRules.Reach(d, s, 1, 6, 110, Day, 2), "not by another"); T.Eq(VillageRules.Clock.Nothing, VillageRules.ErrandClock(d, s, 160, Day, 2), "in time"); T.Eq(VillageRules.Clock.TimeUp, VillageRules.ErrandClock(d, s, 161, Day, 2), "too late");
                T.Eq(ErrandState.Taken, s.ErrandIs, "again"); T.True(VillageRules.Carry(d, s, 1, 6, 200), "someone else"); T.True(VillageRules.Reach(d, s, 1, 6, 255, Day, 2), "there"); T.True(s.Did.ContainsKey("stew"), "done");
            });
            Add("standing guard: three times they come; done when time's up and all are gone", () =>
            {
                VillageDef d = WideDef(); VillageState s = Out(d, "graves"); T.True(VillageRules.Reach(d, s, 1, 5, 1000, Day, 2), "begun"); T.False(VillageRules.Reach(d, s, 1, 6, 1000, Day, 2), "once");
                VillageRules.Clock At2(double t) { VillageRules.Clock c = VillageRules.ErrandClock(d, s, t, Day, 2); s = Again(s); return c; }
                T.Eq(VillageRules.Clock.Wave, At2(1001), "first"); T.Eq(VillageRules.Clock.Nothing, At2(1029), "a while"); T.Eq(VillageRules.Clock.Wave, At2(1031), "second"); T.Eq(4, s.ErrandFoes.Count, "all counted");
                VillageRules.ErrandFoeFell(s, 1, 100); VillageRules.ErrandFoeFell(s, 1, 101); T.False(VillageRules.ErrandFoeFell(s, 1, 100), "one dies once"); T.Eq(VillageRules.Clock.Wave, At2(1061), "third"); T.Eq(VillageRules.Clock.Nothing, At2(1200), "not while they stand");
                foreach (int i in s.ErrandFoes.ToList()) VillageRules.ErrandFoeFell(s, 1, i); T.Eq(VillageRules.Clock.Done, At2(1201), "held"); T.True(s.Did.ContainsKey("graves"), "done");
                s = Out(d, "graves"); VillageRules.Reach(d, s, 1, 5, 1000, Day, 2); At2(1001); VillageRules.PutBack(s); T.Eq(0, s.ErrandFoes.Count + s.ErrandWave, "left: from the start"); T.True(VillageRules.Reach(d, s, 1, 5, 2000, Day, 2), "begun again");
                T.Eq(VillageRules.Clock.TimeUp, At2(50), "a clock that ran back starts it over"); T.Eq(ErrandState.Taken, s.ErrandIs, "to do again");
            });
            Add("signal fires: only at night, and all at the same time", () =>
            {
                VillageDef d = WideDef(); VillageState s = Out(d, "fires"); bool Light(int i, double t, bool dark = true) { bool did = VillageRules.Reach(d, s, 1, 5, t, Day, 2, i, dark); s = Again(s); return did; }
                T.False(Light(0, 10, false), "by day"); T.True(Light(0, 10), "one"); T.True(Light(1, 60), "two"); T.True(Light(2, 111), "three, too late for the first"); T.Eq(ErrandState.Taken, s.ErrandIs, "not all of them"); T.False(VillageRules.Burns(s, 0, 111), "out");
                T.True(Light(0, 150), "again"); T.Eq(ErrandState.None, s.ErrandIs, "all of them burn");
            });
            Add("the village's own list: eight requests and seven errands (and creatures to clear), spread and never the same twice in a row", () =>
            {
                VillageDef d = VillageDef.Read("meadows", System.IO.File.ReadAllText(System.IO.Path.Combine(T.Folder("NpcVillages/starters"), "meadows.village")));
                T.Eq(8, d.Requests.Count(r => !r.Winter), "requests"); T.Eq(2, d.Requests.Count(r => r.Winter), "for the winter"); T.Eq(7, d.Errands.Count, "errands"); T.Eq(1, d.Stages.Count(x => x.Foes.Count > 0), "and one to clear"); T.Eq(7, d.Errands.Select(e => e.Kind).Distinct().Count(), "each its own kind");
                foreach (int stage in new[] { 1, 2, 3 }) for (int pick = 0; pick < 3; pick++)
                {
                    VillageState s = At(stage); s.Shares = 9; double now = 100; var asked = new List<string>(); var sent = new List<string>(); var rich = Pack("CookedMeat", 99, "Coins", 999, "BoneFragments", 99, "Honey", 99, "MeadHealthMinor", 9);
                    for (int i = 0; i < 40; i++)
                    {
                        now += 5 * Day; s.Shares = 9; VillageRules.LaterTick(d, s, now, Day, out _); s.AskAt = s.ErrandAt = 1;
                        VillageRules.AskTick(d, s, now, Day, 3); VillageRules.ErrandTick(d, s, now, Day, 3, true);
                        T.True(s.Asks.Length > 0 && s.Errand.Length > 0, "there's always one"); asked.Add(s.Asks); sent.Add(s.Errand);
                        VillageRules.Answer(d, s, "k" + i, s.Asks, pick % VillageRules.Asked(d, s).Choices.Count, rich, now, Day, 3, out bool ok); T.True(ok, asked.Last()); VillageRules.TakeErrand(d, s, s.Errand); T.True(VillageRules.Finish(d, s, now, Day, 3), "errand");
                        s = Again(s);
                    }
                    foreach (List<string> l in new[] { asked, sent })
                    {
                        for (int i = 1; i < l.Count; i++) T.True(l[i] != l[i - 1], $"stage {stage}: {l[i]} twice in a row");
                        T.Eq((l == asked ? d.Requests.Where(r => !r.Winter && d.StageOf(r.From) <= stage).Select(r => r.Id) : d.Errands.Where(r => d.StageOf(r.From) <= stage).Select(r => r.Id)).Count(), l.Distinct().Count(), "all of them come up");
                    }
                    if (stage == 3) T.True(asked.Take(8).Distinct().Count() < 8 && sent.Take(7).Distinct().Count() < 7, "not all used up at first");
                }
            });
            Add("in a hard winter every other request is about that, and never at another time", () =>
            {
                VillageDef d = VillageDef.Read("meadows", System.IO.File.ReadAllText(System.IO.Path.Combine(T.Folder("NpcVillages/starters"), "meadows.village"))); T.Eq("", string.Join("|", d.Problems), "problems");
                VillageState s = At(1); double now = 100; var asked = new List<string>(); var rich = Pack("CookedMeat", 99, "Coins", 999, "BoneFragments", 99, "Honey", 99, "MeadHealthMinor", 9, "Wood", 99);
                for (int i = 0; i < 30; i++)
                {
                    bool winter = i >= 10 && i < 20; now += 5 * Day; s.Shares = 9; VillageRules.LaterTick(d, s, now, Day, out _); s.AskAt = 1;
                    VillageRules.AskTick(d, s, now, Day, 3, winter); T.True(s.Asks.Length > 0, "there's one"); asked.Add(s.Asks);
                    if (!winter) T.False(VillageRules.Asked(d, s).Winter, s.Asks + " outside the winter");
                    VillageRules.Answer(d, s, "k" + i, s.Asks, 0, rich, now, Day, 3, out bool ok); T.True(ok, s.Asks); s = Again(s);
                }
                T.Eq(5, asked.Skip(10).Take(10).Count(x => x == "cold_hearth" || x == "thin_soup"), "half of them"); T.True(asked.Contains("cold_hearth") && asked.Contains("thin_soup"), "both");
                for (int i = 1; i < asked.Count; i++) T.True(asked[i] != asked[i - 1], asked[i] + " twice in a row");
            });
            Add("a request about the winter goes when the winter does, one brought up by hand stays", () =>
            {
                VillageDef d = VillageDef.Read("w", "stage A\nrequest cold\nwinter yes\nagain yes\nsay \"x\"\nchoice \"a\"\nneeds Wood 5\nchoice \"b\"\ngoodwill -1\n"); T.Eq("", string.Join("|", d.Problems), "problems");
                VillageState s = At(0); s.AskAt = 1; T.False(VillageRules.AskTick(d, s, 100, Day, 3), "nothing to ask in summer");
                T.True(VillageRules.AskTick(d, s, 100, Day, 3, true), "in winter"); T.Eq("cold", s.Asks, "asked");
                T.True(VillageRules.WinterOver(d, s, 200, Day, 3), "gone"); T.Eq("", s.Asks, "closed"); T.Eq(0, s.Goodwill, "nobody minds"); T.False(VillageRules.WinterOver(d, s, 200, Day, 3), "once");
                T.True(VillageRules.Ask(d, s, "cold", true), "by hand"); s = Again(s); T.False(VillageRules.WinterOver(d, s, 200, Day, 3), "stays"); T.Eq("cold", s.Asks, "still there");
                VillageRules.Answer(d, s, "a", "cold", 1, Pack(), 200, Day, 3, out _); s.AskAt = 1; VillageRules.AskTick(d, s, 300, Day, 3, true); T.True(VillageRules.WinterOver(d, s, 400, Day, 3), "the next one goes again");
            });
            Add("years of anything at all: never back a stage, never lost, always readable (300 villages)", () => { for (int i = 0; i < 300; i++) Years(i); });
        }

        private static void Years(int seed)
        {
            var rnd = new Random(seed);
            VillageDef d = seed % 3 == 0 ? Def() : seed % 3 == 1 ? WideDef() : VillageDef.Read("w", Wide + "worker ref\nkind cook\nin tent\nmakes Bread 1\nworker ann\nkind fish\nmakes FishRaw 2\nsell FishRaw 1 5\n");
            VillageState s = VillageRules.Found("v" + seed);
            double now = rnd.Next(3) * 1e5;
            int mark = 0, id = 0;
            string[] things = { "Wood", "CookedMeat", "Bread", "CarrotSeeds", "Bronze" };
            for (int i = 0; i < 400; i++)
            {
                now += rnd.Next(8) == 0 ? -rnd.Next(5000) : rnd.NextDouble() * Day;
                if (now < 0) now = 0;
                List<Offered> pack = Pack(things[rnd.Next(5)], rnd.Next(1, 20), things[rnd.Next(5)], rnd.Next(1, 20));
                string key = "k" + (rnd.Next(4) == 0 ? id : ++id);
                VillageRules.Tick(d, s, now, Day, 2, 3);
                if (rnd.Next(2) == 0) VillageRules.LaterTick(d, s, now, Day, out _);
                if (rnd.Next(2) == 0) VillageRules.ErrandClock(d, s, now, Day, 1);
                switch (rnd.Next(14))
                {
                    case 0: case 1: VillageRules.Give(d, s, key, pack, now, Day); break;
                    case 2: VillageRules.Collect(d, s, key, now, Day, 2); break;
                    case 3: VillageRules.AskTick(d, s, now, Day, 1); if (s.Asks.Length > 0) VillageRules.Answer(d, s, key, s.Asks, rnd.Next(4), pack, now, Day, 1, out bool _); break;
                    case 4: VillageRules.ErrandTick(d, s, now, Day, 1, rnd.Next(2) == 0); VillageRules.TakeErrand(d, s, s.Errand); if (s.ErrandIs == ErrandState.Taken && !s.ErrandSet) { s.ErrandSet = true; if (VillageRules.ErrandOf(d, s).HasPoints) for (int p = 0; p < 3; p++) s.ErrandPoints.Add(new P3(p * 30, 0, 60)); } break;
                    case 5: VillageRules.ErrandFoeFell(s, s.ErrandNo, rnd.Next(3)); VillageRules.Reach(d, s, s.ErrandNo, 5, now, Day, 1, rnd.Next(4), rnd.Next(4) > 0); VillageRules.Carry(d, s, s.ErrandNo, 5, now); break;
                    case 6: if (rnd.Next(2) == 0) VillageRules.PutBack(s); else VillageRules.Finish(d, s, now, Day, 1); break;
                    case 7: VillageRules.RaidTick(d, s, now, Day, 1, true); if (s.Raid == RaidState.Coming) VillageRules.RaidBegins(d, s, 3, now); break;
                    case 8: case 9: VillageRules.RaiderFell(s, s.RaidNo, rnd.Next(3)); VillageRules.RaidSecond(d, s, rnd.Next(4), now, Day, 1, 3); break;
                    case 10: VillageRules.HoldFeast(d, s, key, pack, now, Day, 2, 180, out bool _); break;
                    case 11: VillageRules.Pick(d, s, rnd.Next(2) == 0 ? "farming" : "fighting", now, Day); break;
                    case 12: VillageRules.ToMake(d, s, VillageRules.People(d, s).Select(p => p.Slot).Where(_ => rnd.Next(5) > 0).ToList(), now, Day, 3, out bool _); break;
                    case 13: s.Shore = rnd.Next(3) - 1; if (rnd.Next(3) == 0 && s.Shares < 3) VillageRules.AddShare(d, s, now); s.Helpers = rnd.Next(5); VillageRules.Really(d, s, key, "Wood", rnd.Next(3)); break;
                }
                s = Again(s);
                T.True(s.Mark >= mark, "never back"); mark = s.Mark;
                T.True(s.Shares >= 0 && s.Shares <= 3 && s.Food >= 0 && s.Got.Values.All(v => v >= 0) && s.Aside.Values.All(v => v >= 0), "nothing below zero");
                T.True(s.ReadyAt <= now + 8 * Day + 5000 && Math.Abs(s.Goodwill) <= 10, "no endless wait");
                T.Eq(VillageRules.People(d, s).Count, VillageRules.People(d, s).Select(p => p.Slot).Distinct().Count(), "nobody twice");
                T.True(s.Away.Values.Concat(s.Later.Values).All(t => t <= now + 30 * Day + 5000), "nobody away for good");
                T.True(s.ErrandIs != ErrandState.None || s.ErrandPoints.Count + s.ErrandGot.Count + s.ErrandFoes.Count + s.ErrandWave == 0, "nothing left of an errand that's over");
                T.True(s.Save().Length < 4000, "short enough");
            }
        }
    }
}
