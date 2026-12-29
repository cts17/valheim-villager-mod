using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>People of another mod's village: what their trader sells and when, and who may take one on.</summary>
    internal static class ResidentRulesTests
    {
        private static string Read(string goods) =>
            string.Join(" ", ResidentRules.Goods(goods).Select(g => $"{g.Prefab}/{g.Stack}/{g.Price}/{g.Daily}"));

        private static void Goods()
        {
            T.Eq("CookedMeat/1/8/10 Honey/2/12/0", Read("CookedMeat:1:8:10;Honey:2:12"), "a list");
            T.Eq("", Read(""), "nothing");
            T.Eq("", Read(null), "never set");
            T.Eq("Honey/1/12/0", Read(" Honey : 1 : 12 ;"), "spaces and a last semicolon");
            T.Eq("Honey/1/12/0", Read("Wood;Wood:1;Wood:x:3;Wood:0:3;Wood:1:0;Wood:1:-5;Wood:1:5:-1;:1:5;Honey:1:12"), "what can't be read is left out");
            T.Eq("Wood/1/2/0", Read("Wood:1:2;wood:5:1"), "the first line for an item counts");
        }

        private static void Hours()
        {
            T.False(ResidentRules.Open(0.1f, 0.25f, 0.8f), "before waking up");
            T.True(ResidentRules.Open(0.25f, 0.25f, 0.8f), "from waking up");
            T.True(ResidentRules.Open(0.5f, 0.25f, 0.8f), "at noon");
            T.False(ResidentRules.Open(0.8f, 0.25f, 0.8f), "from the night on");
        }

        private static void Offers()
        {
            foreach (int cost in new[] { 0, 1, 500 }) T.Eq(cost, ResidentRules.Cost(ResidentRules.SaveOffer(cost)), "saved and read again: " + cost);
            T.Eq(0, ResidentRules.SaveOffer(-1), "no offer");
            T.True(ResidentRules.MayHire(false, 0), "a wanderer, as always");
            T.False(ResidentRules.MayHire(true, 0), "a resident isn't for hire");
            T.True(ResidentRules.MayHire(true, ResidentRules.SaveOffer(0)), "until their village offers them, for free too");
        }

        private static void Range()
        {
            T.True(ResidentRules.FightRange(6f, true) > ResidentRules.FightRange(6f, false), "a guard goes further");
            T.True(ResidentRules.FightRange(0f, false) > 10f, "nobody lets themselves be hit at home");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("residents: what their trader sells", Goods));
            to.Add(new KeyValuePair<string, Action>("residents: when the stall is open", Hours));
            to.Add(new KeyValuePair<string, Action>("residents: who may take one on", Offers));
            to.Add(new KeyValuePair<string, Action>("residents: how far they go for a fight", Range));
        }
    }
}
