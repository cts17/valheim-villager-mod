using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Crypts that run out, carts on the road, fishing boats and trade voyages.</summary>
    internal static class OutAndBackRulesTests
    {
        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>(name, a));
            void Near(float want, float got) => T.True(Math.Abs(want - got) < 0.02f, $"{want} expected, got {got}");

            Add("crypt: 300 in one, 200 a day: two loads, then nothing", () =>
            {
                float left = CryptRules.Left(300, 0f);
                int first = CryptRules.Load(200f, 1f, 1f, left, 1000);
                T.Eq(200, first, "first day");
                left = CryptRules.Left(300, first);
                T.False(CryptRules.Empty(left), "some left");
                T.Eq(100, CryptRules.Load(200f, 1f, 1f, left, 1000), "the rest");
                T.True(CryptRules.Empty(CryptRules.Left(300, 300f)), "empty");
                T.Eq(0f, CryptRules.Left(300, 900f), "never less than none");
            });
            Add("crypt: the hold sets the limit, but a day's load always fits", () =>
            {
                T.Eq(240, CryptRules.Load(200f, 5f, 1f, 5000f, 240), "a full hold");
                T.Eq(200, CryptRules.Load(200f, 5f, 1f, 5000f, 40), "one day");
            });

            Add("road: flat ground carries a cart, the sea or a cliff doesn't", () =>
            {
                // 5 by 5: a cliff between the second column and the third, water in the last row
                byte[] g = RoadRules.Ground(5, i => i / 5 == 4 ? 20f : i % 5 >= 2 ? 60f : 35f, 30f);
                T.Eq(255, (int)g[0], "flat");
                T.Eq(0, (int)g[1], "below the cliff");
                T.Eq(0, (int)g[2], "above it");
                T.Eq(255, (int)g[3], "flat on top");
                T.Eq(0, (int)g[20], "sea");
                T.Eq(255, (int)g[15], "a shore only 5 m up");
            });
            Add("road: the way ends a few steps before the fire", () =>
            {
                var way = new List<SeaPoint> { new SeaPoint(0f, 0f), new SeaPoint(100f, 0f) };
                RoadRules.Finish(way, new SeaPoint(150f, 0f), 8f);
                T.Eq(3, way.Count, "one more");
                Near(142f, way[2].X);
                RoadRules.Finish(way, new SeaPoint(150f, 0f), 8f);
                T.Eq(3, way.Count, "there already");
            });
            Add("road: they walk to one spot, then to the next", () =>
            {
                Near(25f, RoadRules.Next(0f, 0f, 200f));
                Near(25f, RoadRules.Next(10f, 25f, 200f));
                Near(45f, RoadRules.Next(20f, 25f, 200f));
                Near(200f, RoadRules.Next(190f, 195f, 200f));
            });

            Add("fishing: what a crew could catch", () =>
            {
                T.Eq(80, VoyageDealRules.Fish(20, 2, 2, 1f), "two fishers, two days");
                T.Eq(72, VoyageDealRules.Fish(20, 2, 2, 0.9f), "without mead");
                T.Eq(0, VoyageDealRules.Fish(20, 2, 0, 1f), "nobody");
            });

            Add("trade: a deal goes to text and back", () =>
            {
                var deal = new List<DealLine> { new DealLine { Item = "Amber", Units = 12, Coins = 60f }, new DealLine { Item = "Resin", Units = 10, Coins = 3.5f }, new DealLine { Item = "Ruby" } };
                T.Eq("Amber:12:60,Resin:10:3.5", VoyageDealRules.Pack(deal), "text");
                List<DealLine> back = VoyageDealRules.Parse(VoyageDealRules.Pack(deal));
                T.Eq(2, back.Count, "kinds");
                T.Eq(10, back[1].Units, "resin");
                Near(3.5f, back[1].Coins);
                T.Eq(0, VoyageDealRules.Parse(null).Count, "none");
                T.Eq(0, VoyageDealRules.Parse("Amber:0:5,Ruby:2,Coins:x:1,Wood:2:-1").Count, "nonsense left out");
            });
            Add("trade: paid for what's still aboard, never for more than agreed", () =>
            {
                List<DealLine> deal = VoyageDealRules.Parse("Amber:12:60,Resin:10:3.5");
                var sold = new Dictionary<string, int>();
                T.Eq(63, VoyageDealRules.Pay(deal, k => 100, sold), "all of it");
                T.Eq(12, sold["Amber"], "only what was agreed");
                sold.Clear();
                T.Eq(30, VoyageDealRules.Pay(deal, k => k == "Amber" ? 6 : 0, sold), "half the amber left");
                T.Eq(1, sold.Count, "nothing else");
                sold.Clear();
                T.Eq(0, VoyageDealRules.Pay(deal, k => 0, sold), "an empty hold");
            });
            Add("trade: a trader further from the shore takes longer", () =>
            {
                Near(CargoRules.LieSeconds, VoyageDealRules.Lie(0f));
                Near(CargoRules.LieSeconds + 200f, VoyageDealRules.Lie(300f));
            });
        }
    }
}
