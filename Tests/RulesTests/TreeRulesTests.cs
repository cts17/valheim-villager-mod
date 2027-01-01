using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>The settlement tech tree: its data, the points, unlocking and taking back, settlements from before, and saving.</summary>
    internal static class TreeRulesTests
    {
        private static readonly int[] M = RenownRules.Marks("");
        private const int Lots = 9999999;

        private static readonly string[][][] s_examples =
        {
            Ways("gatherer woodcutter cook|storehouse tavern apothecary newcomers|miner smithy farm brewer|hunter barracks bard market|camps site trader2 feasts mines fisher|dock hall armoury yard forestry trader3|voyages goods trader4 trader5 patrols"),
            Ways("gatherer|farm fisher dock cook woodcutter herder|tavern miner smithy compost boats|brewer bard site newcomers feasts|storehouse barracks market goods|hall camps mines armoury trader2 trader3 voyages|patrols lodges hallowed shafts trader4 trader5"),
            Ways("hunter woodcutter cook|tannery miner smithy quests|barracks patrols armoury storehouse camps|yard wilds mines lodges tavern trophies herder|shafts gatherer apothecary feasts farm|brewer bard hall bees|site hallowed"),
            Ways("gatherer woodcutter cook|fisher dock storehouse miner|market camps goods boats tavern|trader2 hall mines newcomers farm|trader3 voyages hunter tannery barracks|trader4 brewer bard feasts apothecary bees|trader5 compost patrols armoury lodges"),
        };

        private static string[][] Ways(string s) => s.Split('|').Select(t => t.Split(' ')).ToArray();

        private static void Data()
        {
            T.Eq(44, TreeChoices.All.Count, "choices");
            T.Eq(75, TreeChoices.All.Sum(c => c.Price), "the whole tree costs");
            foreach (TreeChoice c in TreeChoices.All)
            {
                foreach (string need in c.All.Concat(c.OneOf))
                {
                    TreeChoice n = TreeRules.Find(need);
                    T.True(n != null, $"{c} needs {need}, which is there");
                    T.True(n.Tier <= c.Tier, $"{c} needs {need}, of its own tier or earlier");
                    T.True(n.D < c.D || n.Tier == c.Tier, $"{need} stands before {c}");
                }
                T.True(c.LinkFrom.Length == 0 || c.All.Contains(c.LinkFrom) || c.OneOf.Contains(c.LinkFrom), $"{c}'s link runs from a need");
                T.True(!c.Small || c.LinkFrom.Length > 0, $"{c} has a link");
                T.True(c.Id == "house" || (c.D >= TreeRules.BandFrom(c.Tier) && c.D <= TreeRules.BandFrom(c.Tier + 1)), $"{c} stands in its tier's band");
                int price = c.Id == "house" ? 0 : c.Kind == TreeKind.Building ? 3 : c.Kind == TreeKind.Job || c.Id == TreeRules.Camps ? 2 : 1;
                T.Eq(price, c.Price, $"{c}'s price");
                T.True(c.Kind == TreeKind.Feature || c.Jobs.Length + c.Roles.Length > 0, $"{c} opens something");
            }
            var jobs = TreeChoices.All.SelectMany(c => c.Jobs).ToList();
            T.Eq(jobs.Count, jobs.Distinct().Count(), "no job twice");
            var roles = TreeChoices.All.SelectMany(c => c.Roles).ToList();
            T.Eq(roles.Count, roles.Distinct().Count(), "no building twice");
        }

        private static void CirclesApart()
        {
            for (int i = 0; i < TreeChoices.All.Count; i++)
                for (int j = i + 1; j < TreeChoices.All.Count; j++)
                {
                    TreeChoice a = TreeChoices.All[i], b = TreeChoices.All[j];
                    double d = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
                    T.True(d > a.R + b.R + 10, $"{a} and {b} stand clear of each other");
                }
        }

        private static void FirstChoices()
        {
            TreeRules.Kept k = TreeRules.New();
            T.Eq("gatherer hunter woodcutter", string.Join(" ", TreeChoices.All.Where(c => TreeRules.Open(c, k.Owned, 0)).Select(c => c.Id).OrderBy(x => x)), "open at the start");
            T.Eq(4, TreeRules.Left(k, 0, 0, M), "points at the start");
        }

        private static void Points()
        {
            void P(int tier, int best, int want) => T.Eq(want, TreeRules.Points(tier, best, M), $"tier {tier} at {best}");
            P(0, 0, 4); P(0, 49, 4); P(0, 50, 5); P(0, 100, 6); P(0, 360, 6);
            P(1, 100, 11); P(1, 119, 11); P(1, 120, 12); P(1, 200, 16); P(1, 900, 16);
            P(3, 380, 35); P(5, 600, 56); P(6, 600, 61); P(6, 604, 61); P(6, 605, 62); P(6, 670, 75);
            P(2, 150, 21); // lost none for having less than its tier asks
            for (int t = 0; t < 6; t++) T.Eq(6 + 10 * t, TreeRules.PointsAtEnd(t, 0, M), "the end of tier " + t);
            T.Eq(16, TreeRules.Points(1, 0, RenownRules.Marks("0,0,0,0,0,0")), "no way to go: all of them");
        }

        private static void NextPoint()
        {
            for (int t = 0; t <= 6; t++)
                for (int best = 0; best < 800; best++)
                {
                    int at = TreeRules.NextPointAt(t, best, M), now = TreeRules.Points(t, best, M);
                    if (at == 0) { T.Eq(now, TreeRules.Points(t, Lots, M), $"tier {t} at {best} has all"); continue; }
                    T.True(at > best, "still to come");
                    T.Eq(now, TreeRules.Points(t, at - 1, M), $"tier {t}, {best}: none before {at}");
                    T.Eq(now + 1, TreeRules.Points(t, at, M), $"tier {t}, {best}: one at {at}");
                }
        }

        private static void ExamplesCanBeBought()
        {
            foreach (string[][] way in s_examples)
            {
                TreeRules.Kept k = TreeRules.New();
                for (int t = 0; t < way.Length; t++)
                    foreach (string id in way[t])
                        T.Eq(TreeRules.No.Nothing, TreeRules.Unlock(k, id, t, t < 6 ? 100 * (t + 1) : 670, M, 1), $"{id} at tier {t}");
            }
        }

        /// <summary>The usual pace, a boss and 50 good days a tier and a House, still reaches every mark with what the tree has opened.</summary>
        private static void TreeKeepsPaceWithRenown()
        {
            foreach (string[][] way in s_examples)
            {
                var own = new List<string>();
                for (int t = 0; t < 6; t++)
                {
                    own.AddRange(way[t]);
                    int kinds = own.Sum(id => TreeRules.Find(id).Roles.Count(r => r != "Smelter"));
                    int jobs = own.Sum(id => TreeRules.Find(id).Jobs.Count(j => j != "Stoker" && j != "Spare"));
                    int worth = RenownRules.TownWorth(RenownRules.Counted(kinds, 99, t, 6), RenownRules.JobsCounted(jobs, new[] { 3, 6, 9, 12, 16, 20 }[t]), 10, 5);
                    int renown = 60 * (t + 1) + worth + (int)(50 * (t + 1) * 0.35);
                    T.True(renown >= M[t + 1] - 8, // one that saves up its first points takes some weeks more
                         $"{way[0][0]}, tier {t}: {renown} renown");
                }
            }
        }

        private static void NobodyGetsStuck()
        {
            var r = new Random(7);
            for (int run = 0; run < 2000; run++)
            {
                TreeRules.Kept k = TreeRules.New();
                for (int t = 0; t <= 6; t++)
                    while (true)
                    {
                        List<TreeChoice> can = TreeChoices.All.Where(c => TreeRules.WhyNot(k, c.Id, t, t < 6 ? 100 * t + 100 : Lots, M) == TreeRules.No.Nothing).ToList();
                        if (can.Count == 0 || (t < 6 && r.Next(6) == 0)) break;
                        TreeRules.Unlock(k, can[r.Next(can.Count)].Id, t, t < 6 ? 100 * t + 100 : Lots, M, 1);
                    }
                T.Eq(TreeChoices.All.Count, k.Owned.Count, "all of it in the end");
            }
        }

        private static void Refuses()
        {
            TreeRules.Kept k = TreeRules.New();
            TreeRules.No Try(string id, int tier = 0) => TreeRules.Unlock(k, id, tier, 0, M, 1);
            T.Eq(TreeRules.No.Unknown, Try("castle"), "not in the tree");
            T.Eq(TreeRules.No.Owned, Try("house"), "has it");
            T.Eq(TreeRules.No.Tier, Try("farm"), "an Outpost's");
            T.Eq(TreeRules.No.Needs, Try("cook"), "nobody gathers or hunts");
            T.Eq(TreeRules.No.Nothing, Try("hunter"), "first");
            T.Eq(TreeRules.No.Nothing, Try("cook"), "either of the two is enough");
            T.Eq(TreeRules.No.Points, Try("woodcutter"), "spent");
            T.Eq(3, k.Owned.Count, "a refusal changes nothing");
        }

        private static void TakesBack()
        {
            TreeRules.Kept k = TreeRules.New();
            TreeRules.Unlock(k, "hunter", 0, 100, M, 5);
            TreeRules.Unlock(k, "cook", 0, 100, M, 5);
            T.Eq(TreeRules.No.InUse, TreeRules.Undo(k, "hunter", 5), "the Cook needs it");
            TreeRules.Unlock(k, "gatherer", 0, 100, M, 5);
            T.Eq(TreeRules.No.Nothing, TreeRules.Undo(k, "hunter", 5), "the Gatherer will do for the Cook");
            T.Eq(2, TreeRules.Left(k, 0, 100, M), "its points are back");
            T.Eq(TreeRules.No.Later, TreeRules.Undo(k, "cook", 6), "not the next day");
            T.Eq(TreeRules.No.Later, TreeRules.Undo(k, "house", 5), "never the House");
            T.Eq(TreeRules.No.Unknown, TreeRules.Undo(k, "hunter", 5), "not twice");
            k = TreeRules.Settle(null, 0, 0, M);
            TreeRules.Unlock(k, "farm", 1, 200, M, 5);
            T.Eq(TreeRules.No.Nothing, TreeRules.Undo(k, "farm", 5), "what was missing a need anyway doesn't hold it");
        }

        private static void SettlementsFromBefore()
        {
            for (int t = 0; t <= 6; t++)
            {
                TreeRules.Kept k = TreeRules.Settle(null, t, 100 * t + 30, M);
                T.Eq(string.Join(" ", TreeChoices.All.Where(c => c.Before <= t).Select(c => c.Id).OrderBy(x => x)), string.Join(" ", k.Owned.OrderBy(x => x)), "all that tier " + t + " had");
                T.Eq(0, TreeRules.Left(k, t, 100 * t + 30, M), "nothing to spend");
                if (t < 6) T.Eq(0, TreeRules.Left(k, t, Lots, M), "nor later at that tier");
                if (t < 5) T.Eq(5, TreeRules.Left(k, t + 1, 100 * (t + 1), M), "its first points at the next");
                if (t == 6) T.Eq(1, TreeRules.Left(k, 6, 635, M), "a Town's with the next five renown");
                T.Eq(0, k.Fresh.Count, "nothing to take back");
            }
            T.Eq(5, TreeRules.Left(TreeRules.Settle(null, 5, 500, M), 6, 600, M), "a Village's in a Town");
            TreeRules.Kept town = TreeRules.Settle(null, 6, 600, M);
            T.Eq(TreeChoices.All.Count, town.Owned.Count, "a Town has all of it");
        }

        private static void RoseWhileOff()
        {
            TreeRules.Kept k = TreeRules.New();
            TreeRules.Unlock(k, "hunter", 0, 50, M, 1); // 5 points, 3 left
            TreeRules.Kept same = TreeRules.Settle(k, 0, 50, M);
            T.True(ReferenceEquals(k, same), "nothing changed");
            TreeRules.Kept after = TreeRules.Settle(k, 2, 200, M);
            T.Eq(1, k.Owned.Count - 1, "the old one is left alone");
            T.True(after.Has("barracks") && after.Has("dock") && !after.Has("bard"), "a Homestead's");
            T.Eq(4, TreeRules.Left(after, 2, 200, M), "what it had left, all of a Camp's by then");
            T.Eq(14, TreeRules.Left(after, 3, 300, M), "and what comes after");
            k = TreeRules.New();
            k.Tier = 1;
            T.Eq(1, TreeRules.Settle(k, 1, 100, M).Owned.Count, "raised with the tree on: nothing for free");
        }

        private static void SavedAndRead()
        {
            List<string> l = TreeRules.Read(" house,hunter,,runes , hunter");
            T.Eq("house,hunter,runes", TreeRules.Write(l), "unknown ids kept, none twice");
            T.Eq(2, TreeRules.Cost(l), "an unknown one costs nothing");
            T.Eq(0, TreeRules.Read(null).Count, "nothing");
            Dictionary<string, int> f = TreeRules.ReadFresh("farm:12,cook:3,x,:4,dock:y");
            T.Eq("cook:3,farm:12", TreeRules.WriteFresh(f), "what can be taken back");
        }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action run) => tests.Add(new KeyValuePair<string, Action>("tree: " + name, run));
            Add("the data holds together", Data);
            Add("circles stand clear of each other", CirclesApart);
            Add("three first choices", FirstChoices);
            Add("points", Points);
            Add("the next point", NextPoint);
            Add("the examples can be bought", ExamplesCanBeBought);
            Add("renown keeps coming", TreeKeepsPaceWithRenown);
            Add("nobody gets stuck", NobodyGetsStuck);
            Add("refusals", Refuses);
            Add("taking back", TakesBack);
            Add("settlements from before", SettlementsFromBefore);
            Add("raised while off", RoseWhileOff);
            Add("saved and read", SavedAndRead);
        }
    }
}
