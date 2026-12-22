// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>Which gesture suits whom: greetings, fidgets, after a fight, answering a player's emote.</summary>
    internal static class EmoteRules
    {
        /// <summary>The emotes the game's body has (its Emotes list, lower case).</summary>
        public static readonly HashSet<string> Known = new HashSet<string>
        {
            "wave", "sit", "challenge", "cheer", "nonono", "thumbsup", "point", "blowkiss", "bow", "cower", "cry", "despair", "flex",
            "comehere", "headbang", "kneel", "laugh", "roar", "shrug", "dance", "relax", "toast", "rest", "vibe", "loveyou", "count",
        };

        /// <summary>
        /// The longest an emote is held. Some of the game's play once and end by themselves, some go on until stopped; an
        /// emote still going after this is let go.
        /// </summary>
        public static float HoldSeconds(string emote)
        {
            switch (emote)
            {
                case "kneel": return 90f; // tending the hurt, a gathering
                case "sit": case "rest": return 20f;
                case "relax": case "vibe": return 12f;
                case "dance": return 10f;
                case "headbang": return 8f;
                case "cower": case "cry": case "despair": return 4.5f;
                default: return 6f;
            }
        }

        private struct Choice { public string Emote; public int Weight; }

        private static string Roll(List<Choice> from, Random rng)
        {
            int total = 0;
            foreach (Choice c in from) total += c.Weight;
            if (total <= 0) return "";
            int roll = rng.Next(total);
            foreach (Choice c in from) if ((roll -= c.Weight) < 0) return c.Emote;
            return "";
        }

        private static void Add(List<Choice> l, bool when, string emote, int weight)
        {
            if (when) l.Add(new Choice { Emote = emote, Weight = weight });
        }

        /// <summary>Hello or goodbye to a player.</summary>
        public static string Greeting(HashSet<string> f, Random rng)
        {
            var l = new List<Choice>();
            Add(l, !f.Contains("a:grumpy"), "wave", 6);
            Add(l, true, "thumbsup", 1);
            Add(l, f.Contains("owner"), "bow", 2);
            Add(l, f.Contains("a:cheerful") || f.Contains("a:sociable"), "cheer", 3);
            Add(l, f.Contains("a:grumpy"), "shrug", 3);
            return Roll(l, rng);
        }

        /// <summary>
        /// Something small while standing about, or "" for just standing. Never one that looks like an answer to
        /// somebody (a wave, a bow, a kiss).
        /// </summary>
        public static string Fidget(HashSet<string> f, Random rng)
        {
            bool cold = f.Contains("snow") && !f.Contains("indoors");
            bool wet = (f.Contains("rain") || f.Contains("storm")) && !f.Contains("indoors");
            bool low = f.Contains("a:unhappy") || f.Contains("a:grieving");
            var l = new List<Choice>();
            Add(l, true, "", 6);
            Add(l, !low, "relax", 2);
            Add(l, f.Contains("a:lazy") || f.Contains("a:hurt"), "rest", 3);
            Add(l, f.Contains("a:strong") || f.Contains("a:confident"), "flex", 3);
            Add(l, f.Contains("a:thrifty") || f.Contains("a:greedy") || f.Contains("a:job:trader") || f.Contains("a:job:steward"), "count", 4);
            Add(l, f.Contains("a:impatient") || f.Contains("a:grumpy") || low, "shrug", 3);
            Add(l, f.Contains("a:happy") && !low, "vibe", 3);
            Add(l, f.Contains("bard") && !low, "vibe", 6);
            Add(l, cold || (wet && f.Contains("a:frail")), "cower", 3);
            Add(l, f.Contains("storm") && f.Contains("a:nervous"), "cower", 4);
            Add(l, f.Contains("a:grieving"), "cry", 2);
            Add(l, f.Contains("a:unhappy"), "despair", 2);
            return Roll(l, rng);
        }

        /// <summary>The fight is over.</summary>
        public static string AfterFight(HashSet<string> f, Random rng)
        {
            var l = new List<Choice>();
            bool hurt = f.Contains("a:hurt");
            Add(l, true, "", 2);
            Add(l, hurt, "rest", 4);
            Add(l, !hurt, "cheer", 3);
            Add(l, !hurt && !f.Contains("a:nervous"), "roar", 2);
            Add(l, f.Contains("a:strong") || f.Contains("a:confident"), "flex", 5);
            Add(l, f.Contains("a:nervous"), "cower", 4);
            Add(l, f.Contains("a:nervous") || f.Contains("a:lazy"), "relax", 2);
            return Roll(l, rng);
        }

        /// <summary>Hearing the Bard play.</summary>
        public static string Music(HashSet<string> f, Random rng)
        {
            var l = new List<Choice>();
            bool stiff = f.Contains("a:grumpy") || f.Contains("a:loner");
            Add(l, true, "", 2);
            Add(l, true, "vibe", 4);
            Add(l, !stiff, "dance", f.Contains("a:cheerful") || f.Contains("a:heavydrinker") || f.Contains("a:sociable") ? 8 : 3);
            Add(l, !stiff, "cheer", 2);
            Add(l, f.Contains("a:strong") || f.Contains("a:heavydrinker"), "headbang", 3);
            Add(l, !f.Contains("a:teetotal"), "toast", 2);
            return Roll(l, rng);
        }

        /// <summary>
        /// The answer to a player's emote made near them and toward them; "" for a look only. The words come from the
        /// line book, category "emote" with the fact "did:wave" and so on.
        /// </summary>
        public static string Answer(string did, HashSet<string> f, Random rng)
        {
            bool sour = f.Contains("a:grumpy"), shy = f.Contains("a:nervous") || f.Contains("a:loner");
            bool bold = f.Contains("a:strong") || f.Contains("a:confident");
            switch (did)
            {
                case "wave": return "wave";
                case "bow": return "bow";
                case "kneel": return shy ? "nonono" : "bow";
                case "thumbsup": return "thumbsup";
                case "cheer": return sour ? "shrug" : "cheer";
                case "toast": return f.Contains("a:teetotal") ? "thumbsup" : "toast";
                case "laugh": return sour ? "shrug" : "laugh";
                case "dance": return sour ? "nonono" : shy ? "laugh" : "dance";
                case "headbang": return sour ? "nonono" : shy ? "laugh" : "headbang";
                case "vibe": case "relax": case "rest": case "sit": return sour ? "shrug" : did == "sit" ? "relax" : did;
                case "flex": return bold ? "flex" : rng.Next(2) == 0 ? "laugh" : "thumbsup";
                case "challenge": return bold ? "challenge" : shy ? "cower" : "nonono";
                case "roar": return bold ? "roar" : shy ? "cower" : "cheer";
                case "blowkiss": case "loveyou": return sour || shy ? "nonono" : "laugh";
                case "cry": case "despair": case "cower": return sour ? "shrug" : "comehere";
                case "comehere": return "thumbsup";
                case "shrug": return "shrug";
                case "nonono": return "shrug";
                case "count": return "count";
                default: return ""; // point: they look where you point
            }
        }
    }
}
