using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Which bed a villager takes, the Tavern as an inn.</summary>
    internal static class BedRulesTests
    {
        private static void Order()
        {
            int work = BedRules.Rank(true, false, false, false, true), house = BedRules.Rank(false, true, false, false, false),
                guardhouse = BedRules.Rank(false, true, true, false, false), inn = BedRules.Rank(false, false, false, false, true);
            T.True(work < house && house < guardhouse && guardhouse < inn, "work, House, Guardhouse, Tavern");
            T.True(BedRules.Rank(false, true, true, true, false) < BedRules.Rank(false, true, false, true, false), "a guard prefers the Guardhouse");
            T.Eq(BedRules.None, BedRules.Rank(false, false, false, false, false), "another trade's building: never");
        }

        private static void GuestsGiveWay()
        {
            T.Eq(BedRules.FromGuest, BedRules.RankTaken(true, false, false, true), "a Bard takes a guest's bed");
            T.True(BedRules.FromGuest > BedRules.Inn, "only when nothing is free");
            T.Eq(BedRules.None, BedRules.RankTaken(false, false, false, true), "a guest never takes another guest's");
            T.Eq(BedRules.None, BedRules.RankTaken(true, true, false, true), "nor the Bard the Cook's");
            T.Eq(BedRules.None, BedRules.RankTaken(true, false, true, true), "nor a bed you gave someone");
            T.Eq(BedRules.None, BedRules.RankTaken(true, false, false, false), "nor one in a House");
        }

        private static void MovingOut()
        {
            T.True(BedRules.MovesOut(BedRules.Home) && BedRules.MovesOut(BedRules.Work), "a House or their own workplace");
            T.True(!BedRules.MovesOut(BedRules.Inn) && !BedRules.MovesOut(BedRules.None), "never to another Tavern bed");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("beds: the Tavern comes after a House", Order));
            to.Add(new KeyValuePair<string, Action>("beds: guests give way to the Tavern's own", GuestsGiveWay));
            to.Add(new KeyValuePair<string, Action>("beds: guests move out once a House has room", MovingOut));
        }
    }
}
