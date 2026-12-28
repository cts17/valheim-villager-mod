using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Villagers;

namespace Villagers.Tests
{
    /// <summary>Hugin's tips: short enough for a raven, every word filled in, each topic once.</summary>
    internal static class HuginTextsTests
    {
        private static readonly string[] Known = { "use", "alt", "point", "party", "call", "down", "prestige", "raise", "tomb" };

        private static string Said(HuginTexts.Tip t) => HuginTexts.Say(t.Text, Known.ToDictionary(k => k, k => k == "tomb" ? ", or where they fell for 375" : "Shift+P"));

        private static void Length()
        {
            foreach (HuginTexts.Tip t in HuginTexts.All)
            {
                int n = Regex.Replace(Said(t), "<[^>]+>", "").Length;
                T.Eq(true, n <= HuginTexts.Longest, $"{t.Key} is {n} long");
            }
        }

        private static void Once()
        {
            T.Eq(HuginTexts.All.Length, HuginTexts.All.Select(t => t.Key).Distinct().Count(), "keys");
            T.Eq(HuginTexts.All.Length, HuginTexts.All.Select(t => t.Topic).Distinct().Count(), "topics");
        }

        private static void Filled()
        {
            foreach (HuginTexts.Tip t in HuginTexts.All)
            {
                T.Eq(0, t.Text.Count(c => c == '*') % 2, t.Key + ": every yellow part closed");
                T.Eq(false, Said(t).IndexOfAny(new[] { '{', '}', '*' }) >= 0, t.Key + ": nothing left to fill in");
            }
            T.Eq("Press <color=yellow>E</color>.", HuginTexts.Say("Press *{use}*.", new Dictionary<string, string> { { "use", "E" } }), "yellow");
        }

        /// <summary>"and" is for lists of three or more: a comma comes right before it.</summary>
        private static void And()
        {
            foreach (HuginTexts.Tip t in HuginTexts.All)
                foreach (Match m in Regex.Matches(t.Text, @"(.)\s+and\s"))
                    T.Eq(",", m.Groups[1].Value, t.Key + ": and");
        }

        public static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("hugin: short enough", Length));
            to.Add(new KeyValuePair<string, Action>("hugin: each tip once", Once));
            to.Add(new KeyValuePair<string, Action>("hugin: everything filled in", Filled));
            to.Add(new KeyValuePair<string, Action>("hugin: and only in lists", And));
        }
    }
}
