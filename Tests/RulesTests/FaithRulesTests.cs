using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Whom a Priest visits, and what makes a Religious site Kept or Hallowed.</summary>
    internal static class FaithRulesTests
    {
        private static FaithRules.Soul Soul(float happy = 90f, float grief = 0f, bool rival = false, float far = 10f, int last = -100) =>
            new FaithRules.Soul { Happy = happy, Grief = grief, Rival = rival, Far = far, LastVisit = last };

        private static void Is(int who, FaithRules.Visit why, string what, params FaithRules.Soul[] all)
        {
            T.Eq(who, FaithRules.Next(all, 10, out FaithRules.Visit got), what);
            T.Eq(why, got, what + ": why");
        }

        private static void MostPressingFirst()
        {
            Is(-1, FaithRules.Visit.None, "nobody there");
            Is(-1, FaithRules.Visit.None, "everyone's fine", Soul(), Soul(75f));
            Is(2, FaithRules.Visit.Grief, "grief before a feud or low spirits", Soul(10f), Soul(rival: true), Soul(80f, -12f));
            Is(1, FaithRules.Visit.Rivals, "a feud before low spirits", Soul(10f), Soul(rival: true));
            Is(1, FaithRules.Visit.Low, "the unhappiest", Soul(60f), Soul(40f), Soul(50f));
            Is(1, FaithRules.Visit.Grief, "the deepest grief", Soul(grief: -6f), Soul(grief: -22f), Soul(grief: -10f));
            Is(1, FaithRules.Visit.Rivals, "the nearest feud", Soul(rival: true, far: 30f), Soul(rival: true, far: 5f));
            Is(0, FaithRules.Visit.Low, "a little grief passes by itself", Soul(70f, -3f));
        }

        private static void NotTooOften()
        {
            Is(-1, FaithRules.Visit.None, "seen today", Soul(20f, last: 10));
            Is(-1, FaithRules.Visit.None, "seen yesterday", Soul(20f, last: 9));
            Is(0, FaithRules.Visit.Low, "two days ago", Soul(20f, last: 8));
            Is(1, FaithRules.Visit.Low, "someone else meanwhile", Soul(grief: -12f, last: 9), Soul(50f));
        }

        private static FaithRules.Site Site(int lights, int seats, int kinds, bool centre = true, bool fine = false) =>
            new FaithRules.Site { Lights = lights, Seats = seats, Kinds = kinds, Centre = centre, Fine = fine };

        private static void Grades()
        {
            T.Eq(FaithRules.Grade.Plain, FaithRules.Of(Site(0, 0, 0, false)), "a bare sign");
            T.Eq(FaithRules.Grade.Kept, FaithRules.Of(Site(3, 4, 3)), "just Kept");
            T.Eq(FaithRules.Grade.Plain, FaithRules.Of(Site(2, 4, 3)), "a light short");
            T.Eq(FaithRules.Grade.Plain, FaithRules.Of(Site(3, 3, 3)), "a seat short");
            T.Eq(FaithRules.Grade.Plain, FaithRules.Of(Site(3, 4, 2)), "a decoration short");
            T.Eq(FaithRules.Grade.Plain, FaithRules.Of(Site(9, 9, 9, false)), "nothing to gather round");
            T.Eq(FaithRules.Grade.Hallowed, FaithRules.Of(Site(6, 8, 5, true, true)), "just Hallowed");
            T.Eq(FaithRules.Grade.Kept, FaithRules.Of(Site(6, 8, 5)), "all but the centerpiece");
            T.Eq(FaithRules.Grade.Kept, FaithRules.Of(Site(5, 8, 5, true, true)), "a light short of Hallowed");
        }

        private static void GradesHoldForTheDay()
        {
            T.Eq(FaithRules.Grade.Kept, FaithRules.Keep(FaithRules.Grade.Plain, FaithRules.Grade.Kept, false), "better counts at once");
            T.Eq(FaithRules.Grade.Hallowed, FaithRules.Keep(FaithRules.Grade.Hallowed, FaithRules.Grade.Plain, false), "a torch out at noon takes nothing");
            T.Eq(FaithRules.Grade.Kept, FaithRules.Keep(FaithRules.Grade.Hallowed, FaithRules.Grade.Kept, true), "worse counts the next morning");
        }

        private static void WhatAGradeGives()
        {
            T.Eq(10f, FaithRules.With(10f, 3f, FaithRules.Grade.Plain), "a Plain site gives what's set");
            T.Eq(13f, FaithRules.With(10f, 3f, FaithRules.Grade.Kept), "Kept");
            T.Eq(16f, FaithRules.With(10f, 3f, FaithRules.Grade.Hallowed), "Hallowed");
            T.Eq(0f, FaithRules.With(0f, 3f, FaithRules.Grade.Hallowed), "off stays off");
            T.Eq(10f, FaithRules.With(10f, -5f, FaithRules.Grade.Hallowed), "a better site never gives less");
        }

        private static void CreaturesHaveTheirBiome()
        {
            string[] bosses = { "Eikthyr", "gd_king", "Bonemass", "Dragon", "GoblinKing", "SeekerQueen", "Fader" };
            for (int i = 0; i < bosses.Length; i++) T.Eq(i, FaithRules.BiomeOf(bosses[i]), bosses[i]);
            for (int i = 0; i < bosses.Length; i++) // the quest board's creatures, each biome with a boss
                foreach (string line in QuestRules.Hunts[i].Split(','))
                {
                    string name = QuestRules.Bare(line.Trim().Split(':')[0]);
                    T.Eq(i, FaithRules.BiomeOf(name), name);
                }
            foreach (string line in QuestRules.Hunts[7].Split(','))
            {
                string name = line.Trim().Split(':')[0];
                if (name == "TrollFrost" || name.EndsWith("*")) continue;
                int b = FaithRules.BiomeOf(name);
                T.True(b == -1 || b == 7, name + " has no boss yet");
            }
            T.Eq(4, FaithRules.BiomeOf("GoblinArcher"), "one with a name of its own");
            T.Eq(6, FaithRules.BiomeOf("Charred_Twitcher_Summoned"), "a kind of a listed one");
            T.Eq(6, FaithRules.BiomeOf("BlobLava"), "not the Swamp's blob");
            T.Eq(2, FaithRules.BiomeOf("Bat_Swamp"), "not the Mountain's bat");
            T.Eq(-1, FaithRules.BiomeOf("TrollFrost"), "nor the Black Forest's troll");
            T.Eq(-1, FaithRules.BiomeOf("Serpent"), "the sea has no boss");
            T.Eq(-1, FaithRules.BiomeOf(""), "nothing");
        }

        private static void OneBiomeAtATime()
        {
            bool Near(float a, float b) => Math.Abs(a - b) < 0.0001f;
            T.True(Near(0.9f, FaithRules.Shield(2, "Draugr_Elite", 0.1f)), "Bonemass's trophy, a draugr");
            T.True(Near(0.9f, FaithRules.Shield(2, "Bonemass", 0.1f)), "and Bonemass himself");
            T.Eq(1f, FaithRules.Shield(2, "Wolf", 0.1f), "a wolf hits as hard as ever");
            T.Eq(1f, FaithRules.Shield(-1, "Draugr", 0.1f), "no trophy");
            T.Eq(1f, FaithRules.Shield(-1, "Serpent", 0.1f), "no trophy, and a creature of no biome");
            T.Eq(1f, FaithRules.Shield(2, "Draugr", 0f), "switched off");
            T.Eq(1f, FaithRules.Shield(2, "Draugr", -1f), "never more damage");
            T.True(FaithRules.Shield(2, "Draugr", 5f) > 0f, "never none at all");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("faith: a Priest sees the grieving first, then rivals, then the unhappy", MostPressingFirst));
            to.Add(new KeyValuePair<string, Action>("faith: nobody is visited two days running", NotTooOften));
            to.Add(new KeyValuePair<string, Action>("faith: what makes a site Kept or Hallowed", Grades));
            to.Add(new KeyValuePair<string, Action>("faith: a site keeps its grade for the day", GradesHoldForTheDay));
            to.Add(new KeyValuePair<string, Action>("faith: what each grade gives", WhatAGradeGives));
            to.Add(new KeyValuePair<string, Action>("faith: every creature belongs to its boss's biome", CreaturesHaveTheirBiome));
            to.Add(new KeyValuePair<string, Action>("faith: a trophy protects from its own biome alone", OneBiomeAtATime));
        }
    }
}
