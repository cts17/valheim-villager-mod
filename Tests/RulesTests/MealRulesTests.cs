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

        private static void OnlyTheCook()
        {
            // (is there a dining table, are they the cook, have they nothing in them)
            T.True(MealRules.FromChests(false, false, false), "no dining table: everyone, as before");
            T.True(MealRules.FromChests(false, false, true), "no dining table, hungry");
            T.False(MealRules.FromChests(true, false, true), "a hungry farmer with bare tables stays hungry");
            T.False(MealRules.FromChests(true, false, false), "a farmer with bare tables");
            T.True(MealRules.FromChests(true, true, true), "the hungry cook");
            T.False(MealRules.FromChests(true, true, false), "the cook with something in them still");
        }

        private static void WhoStops()
        {
            T.True(MealRules.WorksHungry(true, true), "the cook cooks on, or nobody could fill the tables");
            T.False(MealRules.WorksHungry(true, false), "everyone else stops until the player sees to it");
            T.False(MealRules.WorksHungry(false, true), "without a table it's as it was: a hungry cook looks for food first");
            T.False(MealRules.WorksHungry(false, false), "nor anyone else");
        }

        private static void WhoIsTheCook()
        {
            // (their trade, on a cook's shift now, helping as one now, somebody else holds the job)
            T.True(MealRules.IsCook(true, false, false, false), "a cook by trade, on their evening off too");
            T.True(MealRules.IsCook(true, true, false, true), "one of two cooks");
            T.True(MealRules.IsCook(false, true, false, true), "a farmer who cooks in the evening, in the evening");
            T.False(MealRules.IsCook(false, false, false, false), "the same farmer by day");
            T.True(MealRules.IsCook(false, false, true, false), "a brewer who helps in the kitchen, where there's no cook");
            T.False(MealRules.IsCook(false, false, true, true), "a brewer who helps the cook");
        }

        private static void Why()
        {
            T.Eq("hungry, no food in the chests", MealRules.HungryWhy(false, false), "no table");
            T.Eq("hungry, nothing I may eat on the dining table", MealRules.HungryWhy(true, false), "a table");
            T.Eq("hungry, nothing from the menu on the dining table", MealRules.HungryWhy(true, true), "the menu only");
            foreach (string why in new[] { MealRules.HungryWhy(false, false), MealRules.HungryWhy(true, false), MealRules.HungryWhy(true, true) })
                T.Eq("Hungry", StatusWords.Short(why), "in the lists");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("meals: only the cook goes to the chests", OnlyTheCook));
            to.Add(new KeyValuePair<string, Action>("meals: only the cook works on hungry", WhoStops));
            to.Add(new KeyValuePair<string, Action>("meals: who counts as the cook", WhoIsTheCook));
            to.Add(new KeyValuePair<string, Action>("meals: why they've stopped", Why));
            to.Add(new KeyValuePair<string, Action>("meals: what's on the menu", Menu));
            to.Add(new KeyValuePair<string, Action>("meals: food in their own pack", Pack));
            to.Add(new KeyValuePair<string, Action>("meals: who eats only at the table", Who));
        }
    }
}
