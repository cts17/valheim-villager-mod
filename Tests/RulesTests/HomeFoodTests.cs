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
            T.Eq(16, HomeMenu.Dishes.Length, "dishes");
            T.Eq(8, HomeMenu.Beers.Length, "beers");
            var names = new HashSet<string>();
            foreach (HomeDish d in HomeMenu.Dishes)
            {
                T.True(names.Add(d.Prefab), d.Prefab + " only once");
                T.True(HomeMenu.IsDish(d.Prefab) && HomeMenu.IsOurs(d.Prefab) && !HomeMenu.IsBeer(d.Prefab), d.Prefab + " is a dish");
                T.True(d.Needs.Length > 0 && d.Needs.All(n => n.Amount > 0), d.Prefab + " has ingredients");
                T.True(d.Makes > d.Needs.Sum(n => n.Amount), d.Prefab + " makes more than it takes");
                T.Eq(d.RawLook != null, d.RawPrefab.Length > 0, d.Prefab + " raw");
                if (d.RawLook != null) T.True(names.Add(d.RawPrefab) && HomeMenu.IsOurs(d.RawPrefab) && !HomeMenu.IsDish(d.RawPrefab), d.RawPrefab + " isn't a dish");
            }
            foreach (HomeBeer b in HomeMenu.Beers)
            {
                T.True(names.Add(b.Prefab), b.Prefab + " only once");
                T.True(HomeMenu.IsBeer(b.Prefab) && HomeMenu.IsOurs(b.Prefab) && !HomeMenu.IsDish(b.Prefab), b.Prefab + " is a beer");
                T.True(b.Needs.Any(n => n.Item == "Honey"), b.Prefab + " takes honey");
                T.Eq(b.BaseLook != null, b.BasePrefab.Length > 0, b.Prefab + " base");
                T.Eq(b.BaseLook != null ? HomeMenu.Fermented : 6, b.Makes, b.Prefab + " makes");
            }
            T.False(HomeMenu.IsDish(null) || HomeMenu.IsBeer(null) || HomeMenu.IsOurs(null) || HomeMenu.IsOurs("CookedMeat"), "others aren't");
            T.Eq("14 14 18 18 26 26 27 27 32 32 34 34 39 39 44 44", string.Join(" ", HomeMenu.Dishes.Select(d => (int)d.Good)), "health and stamina by biome");
            T.Eq("1 1 2 2 3 3 4 4 5 5 6 6 7 7", string.Join(" ", HomeMenu.Dishes.Where(d => d.RawLook == null).Select(d => d.CauldronLevel)), "cauldron level by biome");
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
            const string a = "vlg_beer_bog", b = "vlg_beer_frost";
            string first = new[] { EatRules.Tasty, a, b }.OrderBy(x => EatRules.DrinkRank(x, a)).First();
            T.Eq(b, first, "another beer than last time");
            T.True(EatRules.DrinkRank(a, a) < EatRules.DrinkRank(EatRules.Tasty, a), "the same beer before a mead");
            foreach (string m in new[] { "MeadHealthMinor", "MeadStaminaMinor", "MeadPoisonResist", "vlg_beerbase_bog", null })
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
            to.Add(new KeyValuePair<string, Action>("home food: how long a meal lasts", Day));
            to.Add(new KeyValuePair<string, Action>("home food: the same dish in several slots", Same));
            to.Add(new KeyValuePair<string, Action>("home food: what meals do for the mood", Cheer));
            to.Add(new KeyValuePair<string, Action>("home food: the daily drink", Drinks));
            to.Add(new KeyValuePair<string, Action>("home food: what's made first", First));
            to.Add(new KeyValuePair<string, Action>("home food: eaten and drunk while away", Away));
        }
    }
}
