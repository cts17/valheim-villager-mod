using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>What a food is to a villager's mood.</summary>
    internal enum MealKind { Raw, Home, Proper }

    /// <summary>How workers eat and what they drink. No game is in here, so the tests can run it.</summary>
    internal static class EatRules
    {
        public const float DaySeconds = 1800f; // a game day
        public const int Slots = 3;
        public const string Tasty = "MeadTasty";

        /// <summary>How long a food lasts: a worker's ordinary food a whole day; home dishes, and everyone else's food, as long as it says.</summary>
        public static float Lasts(float own, bool worker, bool homeDish) => worker && !homeDish ? Math.Max(own, DaySeconds) : own;

        /// <summary>A worker never eats early. Others top up what's nearly gone, as a player can.</summary>
        public static bool TopUp(float left, float lasts, bool worker) => !worker && left <= lasts * 0.25f;

        /// <summary>Whether a food may go in a free slot when 'same' of the slots already hold it: a home dish may fill all of a worker's.</summary>
        public static bool FitsSlot(int same, bool worker, bool homeDish) => same <= 0 || (worker && homeDish && same < Slots);

        /// <summary>The mood three foods give, on top of the one for variety: up to 6 for proper cooked meals, 3 for home dishes, nothing for raw food.</summary>
        public static float MealMood(IEnumerable<MealKind> eaten)
        {
            float sum = 0f;
            foreach (MealKind k in eaten) sum += k == MealKind.Proper ? 2f : k == MealKind.Home ? 1f : 0f;
            return Math.Min(6f, sum);
        }

        /// <summary>Which drink to take, lowest first: another beer than the last one, the same beer, a Tasty mead. Below 0: not a drink for pleasure.</summary>
        public static int DrinkRank(string prefab, string lastBeer)
        {
            if (HomeMenu.IsBeer(prefab)) return prefab == lastBeer ? 1 : 0;
            return prefab == Tasty ? 2 : -1;
        }

        /// <summary>A beer after another beer cheers someone up; the first ever doesn't.</summary>
        public static bool Change(string prefab, string lastBeer) =>
            HomeMenu.IsBeer(prefab) && !string.IsNullOrEmpty(lastBeer) && lastBeer != prefab;

        // ---------- what the cook and the brewer make first ----------

        /// <summary>
        /// The brewer's order, lowest first: what someone asked for, then the daily drink while that's low, then the rest. With a
        /// list of drinks of a player's own, only what's asked for goes ahead.
        /// </summary>
        public static int BrewOrder(bool asked, bool list, bool lowDaily) => asked ? 0 : !list && lowDaily ? 1 : 2;

        private const int NewKind = 1000000;

        /// <summary>
        /// What the cook sets on a table next, highest first: a kind that isn't on it yet, home dishes and beers before others up
        /// to 'most' kinds of them, then whatever there's most of. With a plan of the player's own, all kinds are alike.
        /// </summary>
        public static int TableScore(bool plan, bool ours, bool onTable, int oursOnTable, int most, int amount) =>
            Math.Min(amount, NewKind - 1) + (onTable ? 0 : !plan && ours && oursOnTable < most ? 2 * NewKind : NewKind);

        // ---------- while nobody was there ----------

        /// <summary>
        /// What some workers ate over a time away: home dishes first, each worth a day and a half of one slot, then ordinary food for the rest.
        /// </summary>
        public static void AwayMeals(int workers, float days, float perDay, int dishesThere, out int dishes, out int ordinary)
        {
            float need = Math.Max(0, workers) * Math.Max(0f, days) * Math.Max(0f, perDay), worth = HomeMenu.DishSeconds / DaySeconds;
            dishes = Math.Max(0, Math.Min(dishesThere, (int)Math.Ceiling(need / worth - 0.001f)));
            ordinary = Math.Max(0, (int)Math.Round(need - dishes * worth, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Days' drinks among people who want 'each' a day: how many of them, first to last, had their fill on the last day.
        /// 'taken' is what the chests gave for all the days.
        /// </summary>
        public static int ServedLast(IList<int> each, int days, int taken)
        {
            int perDay = 0;
            foreach (int n in each) perDay += n;
            int left = taken - perDay * (days - 1), served = 0;
            foreach (int n in each)
            {
                left -= n;
                if (left < 0) break;
                served++;
            }
            return days <= 0 ? 0 : served;
        }

        /// <summary>The brewer sees to the daily drink before other meads while there's less of it than this.</summary>
        public static int DrinksWanted(int workers) => Math.Max(6, workers * 3);
    }
}
