using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>The home dishes and beers, and how workers eat and drink.</summary>
    internal static class HomeFoodTests
    {
        private static void Menu()
        {
            T.Eq(20, HomeMenu.Dishes.Length, "dishes");
            T.Eq(7, HomeMenu.Beers.Length, "beers");
            var names = new HashSet<string> { HomeMenu.Rye, HomeMenu.Flour, HomeMenu.Plant, HomeMenu.Sapling };
            foreach (HomeDish d in HomeMenu.Dishes)
            {
                T.True(names.Add(d.Prefab), d.Prefab + " only once");
                T.True(HomeMenu.IsDish(d.Prefab) && HomeMenu.IsOurs(d.Prefab) && !HomeMenu.IsBeer(d.Prefab), d.Prefab + " is a dish");
                T.True(d.Needs.Length > 0 && d.Needs.All(n => n.Amount > 0), d.Prefab + " has ingredients");
                T.Eq(d.ByHand ? 3 : 10, d.Makes, d.Prefab + " at a time");
                T.True(d.Makes > d.Needs.Sum(n => n.Amount), d.Prefab + " makes more than it takes");
                T.Eq(d.ByHand ? "" : d.RawLook != null ? HomeMenu.Flour + " 5" : HomeMenu.Rye + " 4", d.ByHand ? "" : d.Needs[0].Item + " " + d.Needs[0].Amount, d.Prefab + " takes rye");
                T.True(d.Needs.Skip(1).All(n => n.Amount == 2), d.Prefab + " takes two of the rest");
                T.Eq(d.RawLook != null, d.RawPrefab.Length > 0, d.Prefab + " made in two steps");
                if (d.RawLook != null) T.True(names.Add(d.RawPrefab) && HomeMenu.IsOurs(d.RawPrefab) && !HomeMenu.IsDish(d.RawPrefab), d.RawPrefab + " isn't a dish");
            }
            foreach (HomeBeer b in HomeMenu.Beers)
            {
                T.True(names.Add(b.Prefab) && names.Add(b.BasePrefab), b.Prefab + " only once");
                T.True(HomeMenu.IsBeer(b.Prefab) && HomeMenu.IsOurs(b.Prefab) && !HomeMenu.IsDish(b.Prefab), b.Prefab + " is a beer");
                T.True(HomeMenu.IsOurs(b.BasePrefab) && !HomeMenu.IsBeer(b.BasePrefab), b.BasePrefab + " isn't one yet");
                T.True(b.Needs.Any(n => n.Item == "Honey") && b.Needs.Any(n => n.Item == HomeMenu.Rye), b.Prefab + " takes honey with rye");
            }
            for (int biome = 0; biome <= 7; biome++) T.Eq(biome == 0 ? 0 : 1, HomeMenu.Beers.Count(b => b.Biome == biome), "beers in biome " + biome);
            T.Eq("Mushroom | NeckTail", Kind(" skewers"), "skewers");
            T.Eq("Blueberries | Honey Thistle | Onion Honey | Cloudberry | MushroomMagecap | Fiddleheadfern Honey | Lingonberry", Kind(" porridge"), "porridge from the Black Forest on");
            T.Eq("Mushroom Carrot | Mushroom Turnip | Onion Turnip | Cloudberry Carrot | MushroomJotunPuffs | MushroomSmokePuff Onion | Kale", Kind(" pottage"), "pottage from the Black Forest on");
            T.Eq(" | MushroomMagecap | Fiddleheadfern | Oat", Kind(" bread"), "bread from the Plains on");
            T.Eq("1 2 3 4 5 6 7", Biomes(" porridge"), "a porridge each");
            T.Eq("1 2 3 4 5 6 7", Biomes(" pottage"), "a pottage each");
            T.Eq("4 5 6 7", Biomes(" bread"), "a bread each");
            T.True(HomeMenu.Batch == 10 && HomeMenu.BeerBatch == 20, "dishes in tens, beer in twenties");
            T.True(HomeMenu.CarriedLeast == 1 && HomeMenu.CarriedMost == 2, "a wanderer carries one or two rye");
            T.False(HomeMenu.IsDish(null) || HomeMenu.IsBeer(null) || HomeMenu.IsOurs(null) || HomeMenu.IsOurs("CookedMeat"), "others aren't");
            T.Eq("14 14 18 18 26 26 27 27 32 32 32 34 34 34 39 39 39 44 44 44", string.Join(" ", HomeMenu.Dishes.Select(d => (int)d.Good)), "health and stamina by biome");
            T.Eq("1 1 1 1 2 2 3 3 4 4 4 5 5 5 6 6 6 7 7 7", string.Join(" ", HomeMenu.Dishes.Select(d => d.CauldronLevel)), "cauldron level by biome");
        }

        /// <summary>What goes into each dish of a kind besides the grain, biome by biome.</summary>
        private static string Kind(string kind) => string.Join(" | ", HomeMenu.Dishes.Where(d => d.Name.EndsWith(kind))
            .Select(d => string.Join(" ", d.Needs.Where(n => n.Item != HomeMenu.Rye && n.Item != HomeMenu.Flour).Select(n => n.Item))));

        private static string Biomes(string kind) => string.Join(" ", HomeMenu.Dishes.Where(d => d.Name.EndsWith(kind)).Select(d => d.Biome));

        private static void Rye()
        {
            T.Eq(0, HomeMenu.ToMill(0, 0), "no rye");
            T.Eq(0, HomeMenu.ToMill(20, 0), "the last of it isn't milled");
            T.Eq(5, HomeMenu.ToMill(25, 0), "what's over is");
            T.Eq(10, HomeMenu.ToMill(500, 0), "enough for bread");
            T.Eq(3, HomeMenu.ToMill(500, 7), "topped up");
            T.Eq(0, HomeMenu.ToMill(500, 60), "plenty of flour");
            T.Eq(43, HomeMenu.ToMill(500, 7, 50), "more for ordered bread");
            T.Eq(5, HomeMenu.ToMill(25, 0, 50), "still not the last of the rye");
            T.Eq(StockKind.Crop, StockRules.KindOf(HomeMenu.Rye, StockTrait.None), "a crop");
            T.Eq(StockKind.Crop, StockRules.KindOf(HomeMenu.Flour, StockTrait.None), "its flour too");
        }

        private static void Day()
        {
            T.Eq(1800f, EatRules.Lasts(1200f, true, false), "a worker's meal lasts the day");
            T.Eq(2400f, EatRules.Lasts(2400f, true, false), "never shorter");
            T.Eq(1200f, EatRules.Lasts(1200f, false, false), "a companion's as long as it says");
            T.Eq(2700f, EatRules.Lasts(2700f, true, true), "a home dish: 45 minutes");
            T.False(EatRules.TopUp(10f, 1800f, true), "no worker eats early");
            T.True(EatRules.TopUp(300f, 1200f, false), "a companion does");
            T.False(EatRules.TopUp(301f, 1200f, false), "but not that early");
        }

        private static void Same()
        {
            T.True(EatRules.FitsSlot(0, false, false), "a new food");
            T.False(EatRules.FitsSlot(1, true, false), "the same food twice");
            T.True(EatRules.FitsSlot(2, true, true), "a third of one home dish");
            T.False(EatRules.FitsSlot(3, true, true), "not a fourth");
            T.False(EatRules.FitsSlot(1, false, true), "a companion eats as players do");
        }

        private static void Cheer()
        {
            T.Eq(6f, EatRules.MealMood(new[] { MealKind.Proper, MealKind.Proper, MealKind.Proper }), "three proper meals");
            T.Eq(3f, EatRules.MealMood(new[] { MealKind.Home, MealKind.Home, MealKind.Home }), "three home dishes");
            T.Eq(0f, EatRules.MealMood(new[] { MealKind.Raw, MealKind.Raw, MealKind.Raw }), "berries");
            T.Eq(3f, EatRules.MealMood(new[] { MealKind.Proper, MealKind.Home, MealKind.Raw }), "one of each");
            T.Eq(0f, EatRules.MealMood(new MealKind[0]), "nothing");
        }

        private static void Drinks()
        {
            const string a = "vlg_beer_thistle", b = "vlg_beer_frost";
            string first = new[] { EatRules.Tasty, a, b }.OrderBy(x => EatRules.DrinkRank(x, a)).First();
            T.Eq(b, first, "another beer than last time");
            T.True(EatRules.DrinkRank(a, a) < EatRules.DrinkRank(EatRules.Tasty, a), "the same beer before a mead");
            foreach (string m in new[] { "MeadHealthMinor", "MeadStaminaMinor", "MeadPoisonResist", "vlg_beerbase_thistle", null })
                T.True(EatRules.DrinkRank(m, "") < 0, (m ?? "nothing") + " isn't for every day");
            T.True(EatRules.Change(b, a), "a change");
            T.False(EatRules.Change(a, a), "the same again");
            T.False(EatRules.Change(a, ""), "their first");
            T.False(EatRules.Change(EatRules.Tasty, a), "a mead");
        }

        private static void Away()
        {
            EatRules.AwayMeals(4, 2f, 3f, 0, out int dishes, out int rest);
            T.Eq(0, dishes, "no dishes there"); T.Eq(24, rest, "three a day each");
            EatRules.AwayMeals(4, 2f, 3f, 100, out dishes, out rest);
            T.Eq(16, dishes, "two dishes a day each"); T.Eq(0, rest, "nothing else");
            EatRules.AwayMeals(4, 2f, 3f, 6, out dishes, out rest);
            T.Eq(6, dishes, "what there was"); T.Eq(15, rest, "the rest ordinary");
            EatRules.AwayMeals(1, 1f, 1f, 5, out dishes, out rest);
            T.Eq(1, dishes, "a part counts as one"); T.Eq(0, rest, "never less than nothing");
            EatRules.AwayMeals(0, 3f, 3f, 5, out dishes, out rest);
            T.Eq(0, dishes + rest, "nobody home");

            var each = new[] { 1, 2, 1 };
            T.Eq(3, EatRules.ServedLast(each, 2, 8), "enough for all");
            T.Eq(1, EatRules.ServedLast(each, 2, 6), "the last day ran short");
            T.Eq(0, EatRules.ServedLast(each, 2, 4), "none on the last day");
            T.Eq(0, EatRules.ServedLast(each, 0, 9), "no whole day");
        }

        private static void First()
        {
            int asked = EatRules.BrewOrder(true, false, false), daily = EatRules.BrewOrder(false, false, true), rest = EatRules.BrewOrder(false, false, false);
            T.True(asked < daily && daily < rest, "asked for, the daily drink, the rest");
            T.Eq(EatRules.BrewOrder(false, true, true), EatRules.BrewOrder(false, true, false), "a list: no favourites");

            T.False(StockRules.Usual(true, StockKind.Food, false), "the default crafts leave the game's own meals alone");
            T.False(StockRules.Usual(true, StockKind.Mead, false), "and its meads");
            T.True(StockRules.Usual(true, StockKind.Food, true), "a home dish is what they're for");
            T.True(StockRules.Usual(true, StockKind.Metal, false), "bars are smelted as ever");
            T.False(StockRules.Usual(false, StockKind.Food, true), "off: not even home dishes");

            T.True(EatRules.TableScore(false, true, false, 0, 4, 1) > EatRules.TableScore(false, false, false, 0, 4, 500), "a home dish on the table first");
            T.True(EatRules.TableScore(false, true, false, 4, 4, 1) < EatRules.TableScore(false, false, false, 4, 4, 500), "but not on every place");
            T.True(EatRules.TableScore(false, true, false, 4, 4, 1) > EatRules.TableScore(false, false, true, 4, 4, 5000000), "a new kind before more of the same");
            T.True(EatRules.TableScore(true, true, false, 0, 4, 1) < EatRules.TableScore(true, false, false, 0, 4, 500), "a menu: what there's most of");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("home food: the dishes and beers", Menu));
            to.Add(new KeyValuePair<string, Action>("home food: rye for the mill", Rye));
            to.Add(new KeyValuePair<string, Action>("home food: how long a meal lasts", Day));
            to.Add(new KeyValuePair<string, Action>("home food: the same dish in several slots", Same));
            to.Add(new KeyValuePair<string, Action>("home food: what meals do for the mood", Cheer));
            to.Add(new KeyValuePair<string, Action>("home food: the daily drink", Drinks));
            to.Add(new KeyValuePair<string, Action>("home food: what's made first", First));
            to.Add(new KeyValuePair<string, Action>("home food: eaten and drunk while away", Away));
        }
    }
}
