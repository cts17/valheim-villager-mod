using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Strangers at a settlement stone: where they're from, their price, and when they offer to join.</summary>
    internal static class JoinRulesTests
    {
        private static void Price()
        {
            int[] hire = { 500, 1000, 1500, 2000, 2500, 3000, 3500, 4000 };
            int[] join = { 150, 350, 500, 650, 850, 1000, 1150, 1350 };
            for (int i = 0; i < hire.Length; i++) T.Eq(join[i], JoinRules.Cost(hire[i]), "a third of " + hire[i]);
            T.Eq(0, JoinRules.Cost(0), "free when hiring is");
            T.Eq(50, JoinRules.Cost(60), "never rounded down to nothing");
            T.Eq(20, JoinRules.Cost(20), "nor dearer than hiring");
        }

        private static void Biomes()
        {
            T.Eq("0", string.Join(",", JoinRules.Tiers(-1, 8)), "no boss yet: the Meadows");
            T.Eq("0,1", string.Join(",", JoinRules.Tiers(0, 8)), "Eikthyr: the Meadows, the Black Forest");
            T.Eq("3,4", string.Join(",", JoinRules.Tiers(3, 8)), "Moder: the Mountain, the Plains");
            T.Eq("6,7", string.Join(",", JoinRules.Tiers(6, 8)), "Fader: the last two");
            T.Eq("7", string.Join(",", JoinRules.Tiers(7, 8)), "nothing after the last");
        }

        private static void Offers()
        {
            T.Eq(JoinRules.Lacks.Nothing, JoinRules.Offer(true, true, true, true, 3, 3), "a bed, a cook, food");
            T.Eq(JoinRules.Lacks.Room, JoinRules.Offer(false, true, true, true, 9, 3), "no work for one more");
            T.Eq(JoinRules.Lacks.Inn, JoinRules.Offer(true, false, true, true, 9, 3), "no Tavern");
            T.Eq(JoinRules.Lacks.Bed, JoinRules.Offer(true, true, false, true, 9, 3), "no free bed");
            T.Eq(JoinRules.Lacks.Cook, JoinRules.Offer(true, true, true, false, 9, 3), "food, but no cook");
            T.Eq(JoinRules.Lacks.Food, JoinRules.Offer(true, true, true, true, 2, 3), "a cook without enough food");
            T.Eq(JoinRules.Lacks.Food, JoinRules.Offer(true, true, true, true, 0, 0), "always at least one meal");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("strangers: what they ask to join", Price));
            to.Add(new KeyValuePair<string, Action>("strangers: which biomes they're from", Biomes));
            to.Add(new KeyValuePair<string, Action>("strangers: when they offer to join", Offers));
        }
    }
}
