using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Meals from the dining table and the Tavern menu only.</summary>
    internal static class MealRulesTests
    {
        private static void Menu()
        {
            var menu = new List<string> { "CarrotSoup", "CookedMeat" };
            T.True(MealRules.OnMenu(menu, "CarrotSoup"), "ticked");
            T.False(MealRules.OnMenu(menu, "Raspberry"), "not ticked");
            T.True(MealRules.OnMenu(new List<string>(), "Raspberry"), "nothing ticked: any food");
            T.True(MealRules.OnMenu(null, "Raspberry"), "no menu: any food");
        }

        private static void Pack()
        {
            T.False(MealRules.FromPack(true, false), "berries picked for the settlement");
            T.True(MealRules.FromPack(true, true), "what a player put in a quick slot");
            T.True(MealRules.FromPack(false, false), "anything while the rule doesn't count");
        }

        private static void Who()
        {
            T.True(MealRules.TableOnly(true, true, true, true), "a worker at home");
            T.False(MealRules.TableOnly(false, true, true, true), "switched off");
            T.False(MealRules.TableOnly(true, false, true, true), "no dining table");
            T.False(MealRules.TableOnly(true, true, false, true), "a companion");
            T.False(MealRules.TableOnly(true, true, true, false), "out at a camp");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("meals: what's on the menu", Menu));
            to.Add(new KeyValuePair<string, Action>("meals: food in their own pack", Pack));
            to.Add(new KeyValuePair<string, Action>("meals: who eats only at the table", Who));
        }
    }
}
