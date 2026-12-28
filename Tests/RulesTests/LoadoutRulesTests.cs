using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>The loadouts wanderers carry.</summary>
    internal static class LoadoutRulesTests
    {
        private static void Line()
        {
            Loadout l = LoadoutRules.Parse(" archer = Bow, ArrowFlint:30 , HelmetLeather:x,, ");
            T.True(l.Name == "archer", "the name");
            T.Eq(3, l.Items.Count, "three items, the empty ones left out");
            T.True(l.Items[1].Key == "ArrowFlint" && l.Items[1].Value == 30, "30 arrows");
            T.Eq(1, l.Items[2].Value, "an amount that can't be read is one");
            T.Eq(1, LoadoutRules.Parse("Bow").Items.Count, "a name isn't needed");
            T.True(LoadoutRules.Parse("mage =") == null, "no items: no loadout");
            T.True(LoadoutRules.Parse(null) == null, "nothing at all");
        }

        private static void Picks()
        {
            T.Eq(-1, LoadoutRules.Pick(0, 60, 5f), "none to give");
            T.Eq(-1, LoadoutRules.Pick(2, 0, 0f), "chance 0: never");
            T.Eq(0, LoadoutRules.Pick(2, 60, 0f), "the first half of the chance");
            T.Eq(1, LoadoutRules.Pick(2, 60, 30f), "the second half");
            T.Eq(1, LoadoutRules.Pick(2, 60, 59.9f), "up to its end");
            T.Eq(-1, LoadoutRules.Pick(2, 60, 60f), "past it: the biome's own weapons");
            T.Eq(2, LoadoutRules.Pick(3, 100, 100f - 0.01f), "chance 100: always one");
        }

        private static void WholeSets()
        {
            T.Eq(35, LoadoutRules.ArmorChance(0, 35), "the Meadows keep their chance");
            for (int t = 1; t <= 7; t++) T.Eq(100, LoadoutRules.ArmorChance(t, 60), "a whole set, tier " + t);
        }

        private static void Shields()
        {
            T.True(LoadoutRules.TakesShield(true, false), "a sword");
            T.False(LoadoutRules.TakesShield(false, true), "an atgeir");
            T.True(LoadoutRules.TakesShield(true, true), "a bow, with a knife for up close");
            T.True(LoadoutRules.TakesShield(false, false), "no weapon we know");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("loadouts: reading a line", Line));
            to.Add(new KeyValuePair<string, Action>("loadouts: who gets which", Picks));
            to.Add(new KeyValuePair<string, Action>("loadouts: whole sets past the Meadows", WholeSets));
            to.Add(new KeyValuePair<string, Action>("loadouts: no shield with a two-hander", Shields));
        }
    }
}
