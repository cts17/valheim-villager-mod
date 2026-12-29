using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    internal static class CargoRulesTests
    {
        private static int Stack(string item) => item == "CopperOre" ? 30 : item == "Sword" ? 1 : 50;

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>(name, a));

            Add("cargo: slots a load fills, a part stack counts whole", () =>
            {
                T.Eq(0, CargoRules.Used(new Dictionary<string, int>(), Stack), "empty");
                T.Eq(5, CargoRules.Used(new Dictionary<string, int> { { "CopperOre", 31 }, { "Wood", 50 }, { "Sword", 2 }, { "Stone", 0 } }, Stack), "slots");
            });
            Add("cargo: the most of a thing is what's there, or what still fits", () =>
            {
                var load = new Dictionary<string, int> { { "CopperOre", 40 } }; // 2 of a karve's 4 slots
                T.Eq(100, CargoRules.Most(load, Stack, "Wood", 4, 500), "two slots of wood");
                T.Eq(70, CargoRules.Most(load, Stack, "Wood", 4, 70), "all there is");
                T.Eq(120, CargoRules.Most(load, Stack, "CopperOre", 4, 500), "all four of ore");
                load["Wood"] = 100;
                T.Eq(60, CargoRules.Most(load, Stack, "CopperOre", 4, 500), "fills up its own slots");
                T.Eq(0, CargoRules.Most(load, Stack, "Stone", 4, 500), "full");
            });
            Add("cargo: whatever the slider allows always fits the hold", () =>
            {
                var r = new Random(3);
                string[] items = { "CopperOre", "Wood", "Sword", "Stone" };
                for (int n = 0; n < 2000; n++)
                {
                    int slots = r.Next(0, 19);
                    var load = new Dictionary<string, int>();
                    for (int i = 0; i < 8; i++)
                    {
                        string item = items[r.Next(items.Length)];
                        load[item] = r.Next(0, CargoRules.Most(load, Stack, item, slots, 400) + 1);
                        T.True(CargoRules.Used(load, Stack) <= slots, $"{CargoRules.Used(load, Stack)} in {slots}");
                    }
                }
            });
            Add("cargo: the same again takes what's there and fits", () =>
            {
                var before = new Dictionary<string, int> { { "CopperOre", 60 }, { "Wood", 100 }, { "Stone", 50 } };
                Dictionary<string, int> now = CargoRules.Again(before, k => k == "CopperOre" ? 20 : 500, Stack, 3);
                T.Eq(20, now["CopperOre"], "ore");
                T.Eq(100, now["Wood"], "wood");
                T.Eq(false, now.ContainsKey("Stone"), "no slot left");
            });
            Add("cargo: a load told of twice is taken once", () =>
            {
                string ids = "";
                for (long id = 1; id <= 40; id++)
                {
                    T.Eq(false, CargoRules.Took(ids, id), "new");
                    ids = CargoRules.Take(ids, id);
                    T.Eq(true, CargoRules.Took(ids, id), "taken");
                }
                T.Eq(12, ids.Split(',').Length, "kept short");
                T.Eq(false, CargoRules.Took("123,45", 12), "no part of a number");
                T.Eq(false, CargoRules.Took(null, 12), "none");
            });
            Add("cargo: a list goes to text and back", () =>
            {
                var load = new Dictionary<string, int> { { "Wood", 50 }, { "vlg_Rye", 3 }, { "Stone", 0 } };
                T.Eq("Wood:50,vlg_Rye:3", CargoRules.Pack(load), "text");
                Dictionary<string, int> back = CargoRules.Parse(CargoRules.Pack(load));
                T.Eq(2, back.Count, "kinds");
                T.Eq(3, back["vlg_Rye"], "rye");
                T.Eq(0, CargoRules.Parse(null).Count, "none");
                T.Eq(1, CargoRules.Parse("x,Wood:-4,:5,Stone:abc,Iron:2").Count, "nonsense left out");
            });
            Add("cargo: the time a player's game gives is kept near the real one", () =>
            {
                float t = TripPlanRules.Travel(1200f, true);
                T.Eq(t, CargoRules.Travel(1200f, t), "as said");
                T.Eq(t * 0.8f, CargoRules.Travel(1200f, 0f), "not at once");
                T.Eq(t * 1.2f, CargoRules.Travel(1200f, 99999f), "not for ever");
                T.Eq(t, CargoRules.Travel(1200f, float.NaN), "nonsense");
            });
        }
    }
}
