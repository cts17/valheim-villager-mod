using System;
using System.Collections.Generic;
using System.Linq;
using Fate = Villagers.PartyRules.Fate;
using One = Villagers.PartyRules.One;

namespace Villagers.Tests
{
    /// <summary>Marked companions forming your party: who comes, who can't, and what you're told.</summary>
    internal static class PartyRulesTests
    {
        private static One W(string name) => new One { Name = name };                                         // at work somewhere
        private static One F(string name, bool near = true) => new One { Name = name, Following = true, Near = near };

        private static string Plan(int max, int others, params One[] all) =>
            string.Join(" ", PartyRules.Plan(all, max, others).Select(f => f.ToString()));

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>("party: " + name, a));

            Add("everyone at work comes", () => T.Eq("Comes Comes Comes Comes", Plan(4, 0, W("a"), W("b"), W("c"), W("d")), "four at work"));
            Add("one beside you stays put, one left behind is fetched", () =>
                T.Eq("WithYou Comes Comes", Plan(4, 0, F("a"), F("b", false), W("c")), "mixed"));
            Add("a follower who isn't marked takes a place", () =>
                T.Eq("Comes Comes Comes Full", Plan(4, 1, W("a"), W("b"), W("c"), W("d")), "one other"));
            Add("one already following keeps their place over the rest", () =>
                T.Eq("Full Comes", Plan(1, 0, W("a"), F("b", false)), "the follower comes back, whatever the order"));
            Add("one who can't come leaves their place to the next", () =>
            {
                One down = W("a"); down.Down = true;
                T.Eq("Down Comes", Plan(1, 0, down, W("b")), "knocked out at home");
                One dead = W("a"); dead.Fallen = true;
                T.Eq("Fallen Comes", Plan(1, 0, dead, W("b")), "fallen");
            });
            Add("a follower who is knocked out still counts", () =>
            {
                One down = F("a", false); down.Down = true;
                T.Eq("Down Full", Plan(1, 0, down, W("b")), "you still lead them");
            });
            Add("what holds someone back", () =>
            {
                One away = W("a"); away.Away = true;
                One open = W("b"); open.PackOpen = true;
                One ore = W("c"); ore.Carrying = "Copper ore";
                T.Eq("Away PackOpen Carrying", Plan(4, 0, away, open, ore), "each reason");
                One near = F("d"); near.Carrying = "Iron"; near.PackOpen = true;
                T.Eq("WithYou", Plan(4, 0, near), "beside you, ore or an open pack is no matter");
            });
            Add("the limit turned down below the marks", () => T.Eq("Comes Comes Full", Plan(2, 0, W("a"), W("b"), W("c")), "two lead"));
            Add("more followers than the limit", () => T.Eq("WithYou WithYou Full", Plan(1, 0, F("a"), F("b"), W("c")), "no negative room"));

            Add("pressed again: only when nobody is left to bring", () =>
            {
                T.True(PartyRules.AllHere(new[] { Fate.WithYou, Fate.WithYou }), "all here");
                T.True(PartyRules.AllHere(new[] { Fate.WithYou, Fate.Fallen }), "the one who can come is here");
                T.False(PartyRules.AllHere(new[] { Fate.WithYou, Fate.Comes }), "one just came");
                T.False(PartyRules.AllHere(new[] { Fate.Fallen, Fate.Away }), "nobody is here");
                T.False(PartyRules.AllHere(new Fate[0]), "nobody marked");
            });
            Add("room to mark", () =>
            {
                T.True(PartyRules.RoomToMark(3, 4), "a fourth");
                T.False(PartyRules.RoomToMark(4, 4), "a fifth");
                T.False(PartyRules.RoomToMark(0, 0), "no followers allowed");
            });
            Add("words", () =>
            {
                T.Eq("", PartyRules.Names(new string[0]), "nobody");
                T.Eq("Brynja", PartyRules.Names(new[] { "Brynja" }), "one");
                T.Eq("Brynja, Leif and Sigrid", PartyRules.Names(new[] { "Brynja", "Leif", "Sigrid" }), "three");
                One[] all = { W("Brynja"), W("Leif"), F("Sigrid", false) };
                T.Eq("Brynja and Leif join your party, Sigrid comes to you", PartyRules.Came(all, PartyRules.Plan(all, 4, 0)), "joined and fetched");
                T.Eq("Leif joins your party", PartyRules.Came(new[] { W("Leif") }, new[] { Fate.Comes }), "one");
                T.Eq("", PartyRules.Came(new[] { F("Leif") }, new[] { Fate.WithYou }), "nobody came");
                One ore = W("Leif"); ore.Carrying = "Copper ore";
                T.Eq("Leif carries Copper ore, which can't go through a portal", PartyRules.Why(ore, Fate.Carrying, 4), "ore");
                T.Eq("", PartyRules.Why(ore, Fate.Comes, 4), "no reason for one who comes");
                foreach (Fate f in Enum.GetValues(typeof(Fate)))
                    T.Eq(f == Fate.Comes || f == Fate.WithYou, PartyRules.Why(ore, f, 4).Length == 0, "a reason for " + f);
            });
        }
    }
}
