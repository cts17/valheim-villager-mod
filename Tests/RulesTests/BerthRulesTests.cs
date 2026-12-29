using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    internal static class BerthRulesTests
    {
        private static Berth Karve(float x, float z, float heading = 0f) => new Berth(x, z, heading, 4f, 11f);

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>(name, a));

            Add("berth: two ships on one spot are in each other's way, side by side they aren't", () =>
            {
                T.Eq(true, BerthRules.Overlap(Karve(71.64f, -65.21f), Karve(69.63f, -64.34f)), "2 m apart");
                T.Eq(true, BerthRules.Overlap(Karve(0f, 0f), Karve(4.5f, 0f)), "no water between them");
                T.Eq(false, BerthRules.Overlap(Karve(0f, 0f), Karve(5f, 0f)), "side by side");
                T.Eq(false, BerthRules.Overlap(Karve(0f, 0f), Karve(0f, 12f)), "one before the other");
            });
            Add("berth: a ship lying across needs more room", () =>
            {
                T.Eq(true, BerthRules.Overlap(Karve(0f, 0f), Karve(8f, 0f, 90f)), "across, 8 m off");
                T.Eq(false, BerthRules.Overlap(Karve(0f, 0f), Karve(8.5f, 0f, 90f)), "across, 8.5 m off");
                T.Eq(false, BerthRules.Overlap(Karve(0f, 0f), Karve(9f, 9f, 45f)), "aslant");
                T.Eq(BerthRules.Overlap(Karve(1f, 2f, 30f), Karve(6f, 5f, 75f)), BerthRules.Overlap(Karve(6f, 5f, 75f), Karve(1f, 2f, 30f)), "either way round");
            });
            Add("berth: her own place when it's free", () =>
            {
                Berth own = Karve(10f, 10f, 40f);
                T.Eq(true, BerthRules.Pick(own, new List<Berth> { Karve(40f, 10f) }, BerthRules.Around(own), b => true, out Berth at), "found");
                T.Eq(10f, at.X, "x");
                T.Eq(10f, at.Z, "z");
            });
            Add("berth: taken, she lies right beside, where there's water", () =>
            {
                Berth own = Karve(0f, 0f);
                var taken = new List<Berth> { Karve(0f, 0f) };
                T.Eq(true, BerthRules.Pick(own, taken, BerthRules.Around(own), b => b.X > 0f, out Berth at), "found");
                T.Eq(true, at.X > 4.8f && at.X < 6f && at.Z == 0f, "the next place on the open side");
                T.Eq(false, BerthRules.Overlap(at, taken[0]), "clear of the other");
            });
            Add("berth: three home at once all lie apart", () =>
            {
                Berth own = Karve(5f, -3f, 25f);
                var taken = new List<Berth>();
                for (int i = 0; i < 3; i++)
                {
                    T.Eq(true, BerthRules.Pick(own, taken, BerthRules.Around(own), b => true, out Berth at), "found " + i);
                    foreach (Berth t in taken) T.Eq(false, BerthRules.Overlap(at, t), "apart " + i);
                    taken.Add(at);
                }
            });
            Add("berth: no water anywhere, no place", () =>
            {
                Berth own = Karve(0f, 0f);
                T.Eq(false, BerthRules.Pick(own, new List<Berth> { own }, BerthRules.Around(own), b => false, out Berth at), "none");
                T.Eq(0f, at.X, "her own then");
            });
        }
    }
}
