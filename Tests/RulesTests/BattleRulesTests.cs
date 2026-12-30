using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>The battle test: its command, who stands where with what, the armor between Vikings, and the figures it gives.</summary>
    internal static class BattleRulesTests
    {
        private static readonly string[] Biomes = { "meadows", "blackforest", "plains" };
        private static BattleOrder Ask(string s) => BattleRules.Parse(s.Split(' '), Biomes);
        private static void Near(double want, double got, string what) { if (Math.Abs(want - got) > 0.01) throw new Fail($"{what}: wanted {want}, got {got}"); }

        private static BattleKit Kit(int i, bool archer, string[] weapons, params string[] loadouts) =>
            BattleRules.Kit(i, archer, weapons, new[] { "HelmetPadded", "ArmorPaddedCuirass" }, new[] { new KeyValuePair<string, int>("ShieldBlackmetal", 1) },
                loadouts.Select(LoadoutRules.Parse).ToList());

        /// <summary>A frame of 'ms', of which 1 ms is each part named.</summary>
        private static double[] Parts(params BattlePart[] on)
        {
            var p = new double[FrameLog.Parts];
            foreach (BattlePart b in on) p[(int)b] = 1.0;
            return p;
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            void Add(string name, Action a) => to.Add(new KeyValuePair<string, Action>("battle test: " + name, a));

            Add("raiders alone", () =>
            {
                BattleOrder o = Ask("10");
                T.Eq(null, o.Error, "error");
                T.Eq(10, o.Raiders, "raiders");
                T.Eq(0, o.Yours, "yours");
                T.Eq(2, o.RaiderArchers, "archers, a fifth");
                T.False(o.OldArmor, "the new armor rule");
                T.Eq(30f, o.Distance, "distance");
            });

            Add("20 against 20 with each kind of brain", () =>
            {
                T.Eq(20, Ask("20 20 full").Full, "full");
                T.Eq(20, Ask("20 20").Full, "full when nothing is said");
                T.Eq(0, Ask("20 20 simple").Full, "simple");
                T.Eq(8, Ask("20 20 mix").Full, "mix");
                T.Eq(6, Ask("20 20 mix6").Full, "mix6");
                T.Eq(5, Ask("20 5 mix").Full, "no more than there are");
                T.Eq("6 full, 14 simple", Ask("20 20 mix6").Brains, "in words");
            });

            Add("the other words, in any order", () =>
            {
                BattleOrder o = Ask("armor=old 12 gear=plains 6 far=40 archers=3 companions simple");
                T.Eq(null, o.Error, "error");
                T.True(o.OldArmor && o.Companions, "old armor, companions");
                T.Eq("plains", o.Gear, "gear");
                T.Eq(40f, o.Distance, "far");
                T.Eq(3, o.RaiderArchers, "their archers");
                T.Eq(3, o.YourArchers, "your archers");
                T.Eq(2, Ask("20 2 archers=5").YourArchers, "never more archers than people");
                T.Eq(0, Ask("20 archers=0").RaiderArchers, "none at all");
            });

            Add("anything it doesn't understand is refused, not guessed", () =>
            {
                foreach (string s in new[] { "", "full", "0", "21", "-1", "20 21", "20 -1", "5 5 5", "10 brains", "10 10 mix0", "10 10 mix21", "10 10 mix-1", "10 10 mix6=2", "10 far=5", "10 far=100", "10 far=nan",
                                             "10 archers=x", "10 archers=-1", "10 gear=moon", "10 armor=no", "10 full", "10 mix", "10 companions=1", "10 10 full=8" })
                    T.True(Ask(s).Error != null, "refused: '" + s + "'");
            });

            Add("a mix is spread over the line, archers too", () =>
            {
                for (int full = 0; full <= 20; full++)
                    T.Eq(full, Enumerable.Range(0, 20).Count(i => BattleRules.IsFull(i, 20, full)), "how many of 20 at " + full);
                T.True(Enumerable.Range(16, 4).Any(i => BattleRules.IsFull(i, 20, 8)), "one of the four archers thinks for itself");
                T.True(Enumerable.Range(16, 4).Any(i => !BattleRules.IsFull(i, 20, 8)), "and one doesn't");
            });

            Add("nobody stands in somebody else, archers at the back", () =>
            {
                foreach (int side in new[] { 1, 5, 10, 13, 20 })
                {
                    var spots = new List<(float X, float Z)>();
                    for (int i = 0; i < side; i++) { BattleRules.Spot(i, side, out float x, out float z); spots.Add((x, z)); }
                    for (int i = 0; i < side; i++)
                        for (int j = i + 1; j < side; j++)
                            T.True(Math.Abs(spots[i].X - spots[j].X) + Math.Abs(spots[i].Z - spots[j].Z) >= 1.7f, $"{i} and {j} of {side} apart");
                    Near(0, spots.Where(s => s.Z == 0f).Average(s => s.X), "the front is centred");
                }
                T.False(BattleRules.IsArcher(15, 20, 4), "16th of 20 is melee");
                T.True(BattleRules.IsArcher(16, 20, 4), "17th is an archer");
            });

            Add("gear from the hiring file", () =>
            {
                var w = new[] { "SpearFlint", "SwordBlackmetal", "AxeBlackMetal" };
                T.Eq("SwordBlackmetal", Kit(0, false, w).Weapon, "first, no spears");
                T.Eq("AxeBlackMetal", Kit(1, false, w).Weapon, "second");
                T.Eq("SwordBlackmetal", Kit(2, false, w).Weapon, "round again");
                T.Eq("ShieldBlackmetal", Kit(0, false, w).Shield, "shield");
                T.Eq("SpearFlint", Kit(0, false, new[] { "SpearFlint" }).Weapon, "a file with spears alone still arms them");
                T.Eq("Club", Kit(0, false, new string[0]).Weapon, "a file with no weapons too");

                BattleKit a = Kit(3, true, w, "tank = MaceNeedle, ShieldBlackmetalTower", "archer = BowDraugrFang, ArrowNeedle:40, KnifeBlackMetal, HelmetLox, ArmorLoxChest, CapeLox, Bread:3");
                T.True(a.Archer, "an archer");
                T.Eq("BowDraugrFang", a.Weapon, "bow");
                T.Eq("ArrowNeedle", a.Arrow, "arrows");
                T.Eq(40, a.Arrows, "how many");
                T.Eq("KnifeBlackMetal", a.Side, "knife");
                T.Eq("HelmetLox,ArmorLoxChest,CapeLox", string.Join(",", a.Wear), "clothes, and nothing else");
                T.False(Kit(3, true, w, "tank = MaceNeedle").Archer, "no bow in the file: they fight hand to hand");
            });

            Add("at least a quarter of a hit between Vikings gets through", () =>
            {
                // full padded set, 79 armor; the war plan's table
                float Lands(float hit, float share) { float cut = RetreatRules.ArmorCut(hit, 79f); return cut * BattleRules.ShareFactor(hit, cut, share); }
                Near(95.0 * 95 / (79 * 4), Lands(95f, 0.25f), "black metal sword: armor lets more than that through already");
                Near(13.75, Lands(55f, 0.25f), "iron sword");
                Near(5, Lands(20f, 0.25f), "flint spear");
                Near(20.0 * 20 / (79 * 4), Lands(20f, 0f), "turned off: as before");
                Near(20, Lands(20f, 3f), "never more than the hit itself");
                T.Eq(1f, BattleRules.ShareFactor(0f, 0f, 0.25f), "a hit that does nothing");
                T.Eq(1f, BattleRules.ShareFactor(10f, 0f, 0.25f), "nothing left to raise");
                T.Eq(1f, BattleRules.ShareFactor(10f, 2f, float.NaN), "a broken setting");
            });

            Add("a raider hits as hard as a villager of that skill, never harder than the weapon", () =>
            {
                Near(0.4 / 0.875, BattleRules.RaiderHit(0f), "no skill");
                Near(0.8, BattleRules.RaiderHit(0.5f), "half");
                T.Eq(1f, BattleRules.RaiderHit(1f), "all of it");
            });

            Add("the full fight ends when a quarter of a side is down, or after 30 s", () =>
            {
                T.False(BattleRules.FullFight(20, 20, 20, 20, -1f), "nobody hit yet");
                T.True(BattleRules.FullFight(15, 20, 15, 20, 10f), "a quarter down on both sides, not more");
                T.False(BattleRules.FullFight(14, 20, 20, 20, 10f), "raiders under three quarters");
                T.False(BattleRules.FullFight(20, 20, 14, 20, 10f), "yours under three quarters");
                T.True(BattleRules.FullFight(10, 10, 0, 0, 10f), "you alone");
                T.False(BattleRules.FullFight(20, 20, 20, 20, 30f), "30 s");
            });

            Add("when it's over", () =>
            {
                T.Eq(null, BattleRules.Over(5, 5, 20, true, 60f, 50f), "goes on without you");
                T.Eq("your side won", BattleRules.Over(0, 5, 20, false, 60f, 50f), "won");
                T.Eq("the raiders won", BattleRules.Over(5, 0, 20, false, 60f, 50f), "lost");
                T.Eq("the raiders put you down", BattleRules.Over(5, 0, 0, true, 60f, 50f), "alone, down");
                T.Eq(null, BattleRules.Over(5, 0, 0, false, 60f, 50f), "alone, standing");
                T.Eq("they never got to each other", BattleRules.Over(20, 20, 20, false, 46f, -1f), "stuck");
                T.Eq("stopped after 5 minutes", BattleRules.Over(20, 20, 20, false, 301f, 200f), "too long");
            });

            Add("averages, the slowest frames, and what's left over", () =>
            {
                var f = new FrameLog();
                for (int i = 0; i < 198; i++) f.Add(10f, Parts(BattlePart.Choose, BattlePart.Paths, BattlePart.GameMind));
                f.Add(50f, Parts(BattlePart.Choose, BattlePart.Sight, BattlePart.Paths, BattlePart.Act));
                f.Add(90f, null);
                f.Add(0f, null);
                f.Add(float.NaN, null);
                T.Eq(200, f.Frames, "frames that took no time don't count");
                Near(2120.0 / 200, f.AverageMs, "average");
                Near(1000.0 / 10.6, f.Fps, "frames a second");
                Near(90, f.WorstMs, "worst");
                Near(70, f.SlowestHundredth, "the slowest 2 of 200");
                Near((198 * 2 + 4) / 200.0, f.Planning, "our planning");
                Near(4, f.WorstPlanMs, "the most planning in one frame");
                Near(10.6 - 2.0 - 198 / 200.0, f.Rest, "everything else");
                Near(0, new FrameLog().Fps, "no frames");
                Near(0, new FrameLog().SlowestHundredth, "no frames, no slowest");
            });

            Add("the result in words", () =>
            {
                var r = new BattleResult { No = 3, Order = Ask("20 20 mix"), Version = "1.6.4", Gear = "Plains", Mode = "High", End = "your side won", HitShare = 0.25f, Seconds = 61f, YoursUp = 7,
                    RaiderSwings = 200, RaiderHits = 90, RaiderShots = 10, ShotDistance = 180, RaiderShotHits = 4, IdleLooks = 100, IdleShare = 25, ArmorHits = 50, ArmorBefore = 1000, ArmorAfter = 400, ArmorHeld = 12 };
                for (int i = 0; i < 1000; i++) r.Calm.Add(5f, Parts());
                for (int i = 0; i < 1000; i++) r.Full.Add(20f, Parts(BattlePart.Choose, BattlePart.GameMind));
                for (int i = 0; i < 3000; i++) r.All.Add(16f, Parts(BattlePart.Choose));
                string all = string.Join("\n", BattleReport.Lines(r));
                foreach (string want in new[] { "20 raiders against 20 (8 full, 12 simple)", "Before the battle: 200 frames a second", "Full fight (20 s", "50 frames a second (20.0 ms a frame)", "Our planning: 1.00 ms (5%)",
                                                "Everything else: 18.00 ms (90%)", "waiting for the graphics card", "The battle added 15.0 ms", "7 of 20 of yours", "from 18 m on average", "25% hadn't swung", "40% of the damage got through, 12 raised" })
                    T.True(all.Contains(want), "says '" + want + "' in:\n" + all);
                T.True(BattleReport.Short(r).Contains("50 frames a second"), "short: " + BattleReport.Short(r));
                foreach (char c in all) T.True(c < 128, "plain letters only, for the console");

                var few = new BattleResult { No = 1, Order = Ask("5"), End = "stopped" };
                for (int i = 0; i < 100; i++) few.Full.Add(20f, null);
                for (int i = 0; i < 500; i++) few.All.Add(10f, null);
                T.True(string.Join("\n", BattleReport.Lines(few)).Contains("too short to measure"), "a short full fight isn't given as one");
                T.True(BattleReport.Lines(new BattleResult { Order = Ask("5") }).Last().Contains("No frames"), "nothing measured");
            });
        }
    }
}
