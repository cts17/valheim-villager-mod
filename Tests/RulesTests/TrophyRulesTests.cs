using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>The Barracks' trophy wall: what counts, and how much harder guards hit for it.</summary>
    internal static class TrophyRulesTests
    {
        private static readonly string[] Bosses = { "TrophyEikthyr", "TrophyTheElder", "TrophyBonemass", "TrophyDragonQueen", "TrophyGoblinKing", "TrophySeekerQueen", "TrophyFader" };
        private static readonly HashSet<string> Greydwarf = new HashSet<string> { "TrophyGreydwarf" };

        private static void Near(float want, float got, string what) => T.True(Math.Abs(want - got) < 0.0001f, $"{what} ({want}, got {got})");
        private static float Hit(ICollection<string> drops, params string[] wall) =>
            TrophyRules.Factor(TrophyRules.Read(TrophyRules.Save(wall)), drops, Bosses, 0.10f, 0.02f);

        private static void Creatures()
        {
            Near(1f, Hit(Greydwarf), "an empty wall");
            Near(1.1f, Hit(Greydwarf, "TrophyGreydwarf"), "its own trophy");
            Near(1f, Hit(Greydwarf, "TrophyTroll"), "another creature's");
            Near(1.1f, Hit(Greydwarf, "TrophyGreydwarf", "TrophyGreydwarf"), "two of a kind count once");
            Near(1.1f, Hit(new HashSet<string> { "TrophyA", "TrophyB" }, "TrophyA", "TrophyB"), "a creature with two trophies counts once");
            Near(1f, Hit(null, "TrophyGreydwarf"), "a creature that drops none");
        }

        private static void BossesToo()
        {
            Near(1.02f, Hit(Greydwarf, "TrophyEikthyr"), "a boss's trophy, against anything");
            Near(1.02f, Hit(new HashSet<string> { "TrophyEikthyr" }, "TrophyEikthyr"), "against that boss: no more than that");
            Near(1.14f, Hit(Greydwarf, Bosses), "all seven");
            var all = new List<string>(Bosses) { "TrophyGreydwarf" };
            Near(1.24f, Hit(Greydwarf, all.ToArray()), "added up, not multiplied");
            Near(1f, TrophyRules.Factor(new[] { "TrophyGreydwarf", "TrophyEikthyr" }, Greydwarf, Bosses, -1f, -1f), "never weaker");
        }

        private static void Saved()
        {
            T.Eq("A,B", TrophyRules.Save(new[] { "B", "A", "", null, "B" }), "each once, always in the same order");
            T.Eq("", TrophyRules.Save(new string[0]), "an empty wall");
            T.Eq(0, TrophyRules.Read("").Length, "and read back");
            T.Eq(2, TrophyRules.Read("A,B").Length, "two");
        }

        private static void Faces()
        {
            T.Eq("Barracks", TrophyRules.NewFace("Guardhouse", "Barracks"), "an old sign");
            T.Eq("Barracks\nNorth gate", TrophyRules.NewFace("Guardhouse\nNorth gate", "Barracks\nNorth gate"), "one with a name");
            T.Eq(null, TrophyRules.NewFace("Barracks", "Barracks"), "already new");
            T.Eq(null, TrophyRules.NewFace("", "Barracks"), "no text yet: written as before");
            T.Eq(null, TrophyRules.NewFace("Guardhouses", "Barracks"), "something else");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("trophies: a creature's own", Creatures));
            to.Add(new KeyValuePair<string, Action>("trophies: bosses' add up", BossesToo));
            to.Add(new KeyValuePair<string, Action>("trophies: saved and read", Saved));
            to.Add(new KeyValuePair<string, Action>("trophies: an old Guardhouse sign reads Barracks", Faces));
        }
    }
}
