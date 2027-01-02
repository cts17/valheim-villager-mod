using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>A failed check.</summary>
    internal sealed class Fail : Exception { public Fail(string m) : base(m) { } }

    /// <summary>The checks the tests use.</summary>
    internal static class T
    {
        public static void Eq<X>(X want, X got, string what)
        {
            if (!EqualityComparer<X>.Default.Equals(want, got)) throw new Fail($"{what}: wanted {want}, got {got}");
        }
        public static void True(bool b, string what) { if (!b) throw new Fail(what + ": wanted true"); }
        public static void False(bool b, string what) { if (b) throw new Fail(what + ": wanted false"); }
    }

    internal static class Program
    {
        private static int Main(string[] args)
        {
            var tests = new List<KeyValuePair<string, Action>>();
            TargetRulesTests.Register(tests);
            PatrolRulesTests.Register(tests);
            RetreatRulesTests.Register(tests);
            TripRulesTests.Register(tests);
            SocialRulesTests.Register(tests);
            DayRulesTests.Register(tests);
            FaithRulesTests.Register(tests);
            MusicRulesTests.Register(tests);
            PlanRulesTests.Register(tests);
            FollowRulesTests.Register(tests);
            PrestigeRulesTests.Register(tests);
            RenownRulesTests.Register(tests);
            TreeRulesTests.Register(tests);
            ScoutRulesTests.Register(tests);
            BedRulesTests.Register(tests);
            ShiftRulesTests.Register(tests);
            PartyRulesTests.Register(tests);
            DownRulesTests.Register(tests);
            RaiseRulesTests.Register(tests);
            LookRulesTests.Register(tests);
            ErrandRulesTests.Register(tests);
            JoinRulesTests.Register(tests);
            PayRulesTests.Register(tests);
            QuestRulesTests.Register(tests);
            MarketRulesTests.Register(tests);
            StockRulesTests.Register(tests);
            OrderRulesTests.Register(tests);
            ApproachRulesTests.Register(tests);
            CampRulesTests.Register(tests);
            SowRulesTests.Register(tests);
            FarmRulesTests.Register(tests);
            FloorRulesTests.Register(tests);
            PackRulesTests.Register(tests);
            OneOfRulesTests.Register(tests);
            ApprovalRulesTests.Register(tests);
            MealRulesTests.Register(tests);
            HomeFoodTests.Register(tests);
            TableSettingTests.Register(tests);
            GatherRulesTests.Register(tests);
            LoadoutRulesTests.Register(tests);
            NameRulesTests.Register(tests);
            StatusWordsTests.Register(tests);
            HuginTextsTests.Register(tests);
            HiveRulesTests.Register(tests);
            SummonRulesTests.Register(tests);
            TombRulesTests.Register(tests);
            SpotRulesTests.Register(tests);
            ShotRulesTests.Register(tests);
            HelmRulesTests.Register(tests);
            CourseRulesTests.Register(tests);
            SeaRouteRulesTests.Register(tests);
            TripPlanRulesTests.Register(tests);
            CargoRulesTests.Register(tests);
            OutAndBackRulesTests.Register(tests);
            BerthRulesTests.Register(tests);
            TrophyRulesTests.Register(tests);
            TrainingRulesTests.Register(tests);
            FireRulesTests.Register(tests);
            DropOffRulesTests.Register(tests);
            ShopRulesTests.Register(tests);
            BuildRulesTests.Register(tests);
            int failed = 0;
            foreach (KeyValuePair<string, Action> t in tests)
            {
                if (args.Length > 0 && t.Key.IndexOf(args[0], StringComparison.OrdinalIgnoreCase) < 0) continue;
                try { t.Value(); Console.WriteLine("  ok    " + t.Key); }
                catch (Exception e) { failed++; Console.WriteLine("  FAIL  " + t.Key + "\n        " + (e is Fail ? e.Message : e.ToString())); }
            }
            Console.WriteLine(failed == 0 ? $"{tests.Count} passed" : $"{failed} of {tests.Count} failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
