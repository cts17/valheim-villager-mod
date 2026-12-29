using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Villagers.Tests
{
    /// <summary>What villagers say and which gestures they make: the line book is sound, and the picking rules hold.</summary>
    internal static class SocialRulesTests
    {
        private static HashSet<string> F(params string[] f) => new HashSet<string>(f);
        private static LineBook Book => LineBook.Default;
        private static IEnumerable<Exchange> All => Book.Categories.SelectMany(c => Book.In(c));

        // ---------- what the game side can supply (Social.Facts, Reactions, Chatter) ----------

        private static string Source(string file, [CallerFilePath] string here = "") =>
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "../../Villagers/src", file));

        private static IEnumerable<string> EnumNames(string file, string name)
        {
            string body = Regex.Match(Source(file), @"public enum " + name + @"\s*\{([^}]*)\}").Groups[1].Value;
            T.True(body.Length > 0, "found the enum " + name);
            return Regex.Matches(Regex.Replace(body, @"//.*", ""), @"[A-Za-z]+").Select(m => m.Value.ToLowerInvariant());
        }

        private static HashSet<string> KnownFacts()
        {
            var known = F("night", "evening", "day", "morning", "rain", "storm", "snow", "clear", "bard", "road", "wild", "resident", "collector", "home", "camp", "town", "tavern",
                "samejob", "friend", "rival", "couple", "owner", "longaway", "p:hurt", "order:follow", "order:wait", "order:work",
                "shrine", "church", "visit:grief", "visit:rivals", "visit:low");
            foreach (string b in new[] { "meadows", "blackforest", "swamp", "mountain", "plains", "mistlands", "ashlands", "deepnorth", "ocean" }) known.Add("biome:" + b);
            foreach (string n in new[] { "boss", "raid", "quest", "friends", "rivals", "fell", "fellto", "fell:b", "newcomer", "newcomer:b", "byname", "byname:b", "level", "level:b", "courting", "married", "child" }) known.Add("news:" + n);
            foreach (string e in EmoteRules.Known) known.Add("did:" + e);
            foreach (string who in new[] { "a:", "b:" })
            {
                foreach (string s in new[] { "hungry", "hurt", "nobed", "happy", "unhappy", "grieving", "sweetheart", "married", "quarrel", "parent", "baby" }) known.Add(who + s);
                foreach (string t in EnumNames("Traits.cs", "T")) known.Add(who + t);
                foreach (string j in EnumNames("Villager.cs", "JobType")) known.Add(who + "job:" + j);
            }
            return known;
        }

        private static void FactsExist()
        {
            HashSet<string> known = KnownFacts();
            foreach (Exchange x in All)
                foreach (string f in x.Needs.Concat(x.Bars)) T.True(known.Contains(f), $"{x.Id} asks for \"{f}\", which nothing sets");
        }

        private static void GesturesExist()
        {
            foreach (Exchange x in All)
                foreach (SpokenLine l in x.Lines)
                    foreach (string e in (l.Emote + "|" + l.Listener).Split('|').Where(e => e.Length > 0))
                        T.True(EmoteRules.Known.Contains(e), $"{x.Id} makes the gesture \"{e}\"");
        }

        /// <summary>The names each category is given; a line asking for another would never be said.</summary>
        private static string[] NamesIn(Exchange x)
        {
            var n = new List<string> { "a" };
            if (x.People > 1) n.Add("b");
            if (x.People > 2) n.Add("c");
            switch (x.Category)
            {
                case "talk":
                    if (x.Asks("road")) n.Add("p");
                    if (x.Asks("news:boss")) n.Add("boss");
                    if (x.Needs.Any(f => f == "news:fell" || f == "news:fellto" || f == "news:newcomer" || f == "news:byname" || f == "news:level" || f == "news:friends" || f == "news:rivals" || f == "news:courting" || f == "news:married" || f == "news:child")) n.Add("who");
                    if (x.Asks("news:fellto") || x.Asks("news:child")) n.Add("what");
                    if (x.Needs.Any(f => f.StartsWith("news:byname"))) n.Add("full");
                    if (x.Needs.Any(f => f == "news:friends" || f == "news:rivals" || f == "news:courting" || f == "news:married" || f == "news:child")) n.Add("other");
                    break;
                case "visit": if (x.Asks("visit:rivals")) n.Add("other"); break;
                case "greet": if (!x.Asks("wild") && !x.Asks("resident") && !x.Asks("collector")) n.Add("p"); break;
                case "bye": case "order": case "hired": case "emote": case "road": case "ownerhurt": case "dusk": case "biome": case "boss": n.Add("p"); break;
                case "afterfight": if (x.Asks("road")) n.Add("p"); break;
                case "allydown": case "raised": case "grats": n.Add("who"); break;
                case "bigkill": case "bosskill": case "kill": n.Add("what"); break;
                case "made": case "ate": n.Add("item"); break;
            }
            return n.ToArray();
        }

        private static void NamesAreGiven()
        {
            foreach (Exchange x in All)
            {
                Dictionary<string, string> names = NamesIn(x).ToDictionary(n => n, n => "Name");
                foreach (SpokenLine l in x.Lines)
                {
                    string said = LineBook.Fill(l.Text, names);
                    T.True(!string.IsNullOrEmpty(said), $"{x.Id} \"{l.Text}\" has all its names");
                    T.True(said.Length <= 110, $"{x.Id} \"{said}\" is short enough to read");
                    T.False(said.IndexOfAny(new[] { '<', '>', '{', '}' }) >= 0, $"{x.Id} \"{said}\" has nothing left over");
                }
            }
        }

        private static void TalksGoBackAndForth()
        {
            foreach (Exchange x in Book.In("talk").Concat(Book.In("passing")).Concat(Book.In("visit")))
            {
                T.True(x.People >= 2, x.Id + " is between two or more");
                T.Eq(0, x.Lines[0].Who, x.Id + " begins with A");
            }
            foreach (Exchange x in All.Where(x => x.Category != "talk" && x.Category != "passing" && x.Category != "visit" && x.Category != "tale"))
                T.Eq(1, x.Lines.Length, x.Id + " is one remark");
        }

        /// <summary>Nobody calls themselves by name, but for asking what rhymes with it.</summary>
        private static void NobodyAddressesThemselves()
        {
            foreach (Exchange x in All)
                foreach (SpokenLine l in x.Lines)
                    T.False(l.Text.Contains("<" + "abc"[l.Who] + ">") && !l.Text.Contains("rhymes"), $"{x.Id} \"{l.Text}\" is said to themselves");
        }

        private static void TalksKnowTheirPlace()
        {
            foreach (Exchange x in Book.In("talk"))
                T.True(x.Asks("home") || x.Asks("road") || x.Asks("rival") || x.Needs.Any(f => f.StartsWith("news:")), x.Id + " says where it belongs");
        }

        private static void AlwaysSomethingToSay()
        {
            var rng = new Random(1);
            void Has(string category, HashSet<string> f, int people = 1, string must = null) =>
                T.True(Book.Pick(category, f, null, rng, people, must) != null, $"{category} with {string.Join(" ", f)} has something to say");
            Has("talk", F("home"), 2, "home");
            Has("talk", F("road"), 2, "road");
            Has("talk", F("home", "rival"), 2, "rival");
            Has("talk", F("road", "rival"), 2, "rival");
            Has("greet", F("wild"), 1, "wild");
            Has("greet", F("resident"), 1, "resident");
            Has("greet", F("collector"), 1, "collector");
            Has("passing", F(), 2);
            Has("passing", F("rival"), 2, "rival");
            Has("tale", F(), 1 + 1);
            foreach (string why in new[] { "visit:grief", "visit:rivals", "visit:low" })
                foreach (string style in new[] { "shrine", "church" }) Has("visit", F(why, style), 2, why);
            foreach (string sky in new[] { "rain", "storm", "snow", "clear" }) Has("weather", F(sky), 1, sky);
            foreach (string b in KnownFacts().Where(k => k.StartsWith("biome:"))) Has("biome", F(b), 1, b);
            foreach (string o in new[] { "order:follow", "order:wait", "order:work" }) Has("order", F(o), 1, o);
            foreach (string n in KnownFacts().Where(k => k.StartsWith("news:"))) Has("talk", F("home", n), 2, n);
            foreach (string c in new[] { "greet", "bye", "idle", "work", "road", "wake", "dayend", "dusk", "boss", "ownerhurt", "allydown", "raised", "kill", "bigkill", "bosskill",
                "afterfight", "levelup", "grats", "made", "ate", "fixed", "stored", "sold", "hired", "toast", "skal", "spar", "sparhit", "music" }) Has(c, F());
        }

        // ---------- picking ----------

        private static LineBook Small()
        {
            var b = new LineBook();
            b.Add("x", "", "plain");
            b.Add("x", "rain", "wet");
            b.Add("x", "!rain", "dry");
            b.Add("x", "", "A: one", "B: two");
            return b;
        }

        private static void PicksWhatFits()
        {
            LineBook b = Small();
            var rng = new Random(2);
            for (int i = 0; i < 200; i++)
            {
                string dry = b.Pick("x", F(), null, rng).Lines[0].Text;
                T.True(dry == "plain" || dry == "dry", "in the dry: " + dry);
                string wet = b.Pick("x", F("rain"), null, rng).Lines[0].Text;
                T.True(wet == "plain" || wet == "wet", "in the rain: " + wet);
                T.Eq("wet", b.Pick("x", F("rain"), null, rng, 2, "rain").Lines[0].Text, "asked to be about the rain");
            }
            T.True(b.Pick("x", F(), null, rng, 1, "rain") == null, "nothing about rain in the dry");
            T.True(b.Pick("nothing", F(), null, rng) == null, "an unknown category");
        }

        private static void DoesNotRepeat()
        {
            LineBook b = Small();
            var memory = new LineMemory(10);
            var rng = new Random(3);
            string first = b.Pick("x", F(), memory, rng).Id, second = b.Pick("x", F(), memory, rng).Id, third = b.Pick("x", F(), memory, rng).Id;
            T.True(first != second, "not the same twice while there is another");
            T.Eq(first, third, "then the one said longest ago");
        }

        private static void MemoryForgets()
        {
            var m = new LineMemory(2);
            m.Said("a"); m.Said("b"); m.Said("c");
            T.Eq(0, m.When("a"), "the oldest is forgotten");
            T.True(m.When("c") > m.When("b"), "the last said is the most recent");
        }

        private static void NamesAreFilled()
        {
            var n = new Dictionary<string, string> { ["b"] = "Sigrid" };
            T.Eq("Well, Sigrid. Sigrid!", LineBook.Fill("Well, <b>. <b>!", n), "filled");
            T.True(LineBook.Fill("Hail, <p>!", n) == null, "a missing name: not said at all");
            T.Eq("Hm.", LineBook.Fill("Hm.", null), "no names needed");
        }

        private static void LinesParse()
        {
            Exchange x = Exchange.Parse("t", 0, "home !rain", new[] { "A: Look. {point} {>laugh}", "C: Where?" });
            T.Eq(3, x.People, "people");
            T.Eq("Look.", x.Lines[0].Text, "words");
            T.Eq("point", x.Lines[0].Emote, "gesture");
            T.Eq("laugh", x.Lines[0].Listener, "listeners' gesture");
            T.Eq(2, x.Lines[1].Who, "C speaks");
            T.True(x.Fits(F("home")) && !x.Fits(F("home", "rain")) && !x.Fits(F()), "facts");
        }

        private static void ShownLongEnough()
        {
            T.Eq(3f, LineBook.Seconds("Hm."), "short");
            T.Eq(8f, LineBook.Seconds(new string('x', 200)), "long");
        }

        // ---------- the saga's news (the lines as Saga, Leveling, Bonds and Bynames write them) ----------

        private static void News(string entry, string want, params string[] names)
        {
            var got = new Dictionary<string, string>();
            string boss = entry.EndsWith(" has been slain") ? "Moder" : null;
            T.Eq(want, LineBook.News(entry, "Halvard the Woodsman", "Sigrid", got, boss), entry);
            for (int i = 0; i < names.Length; i += 2) T.Eq(names[i + 1], got[names[i]], entry + ": " + names[i]);
        }

        private static void NewsIsRead()
        {
            News("Word came that Moder has been slain", "news:boss", "boss", "Moder");
            News("A raid of 7 Greydwarfs was held off after 3 minutes", "news:raid");
            News("Bjorn fell", "news:fell", "who", "Bjorn");
            News("Leif and Liv are courting", "news:courting", "who", "Leif", "other", "Liv");
            News("Leif and Liv are married", "news:married", "who", "Leif", "other", "Liv");
            News("Leif and Liv married quietly", "news:married", "who", "Leif", "other", "Liv");
            News("Leif and Liv are blessed with a child, Orm", "news:child", "who", "Leif", "other", "Liv", "what", "Orm");
            News("Bjorn the Slayer fell to Troll", "news:fellto", "who", "Bjorn the Slayer", "what", "Troll");
            News("Sigrid fell to Troll", "news:fell:b");
            News("Halvard fell to Troll", null); // A doesn't gossip about themselves, byname or not
            News("Ulf moved in", "news:newcomer", "who", "Ulf");
            News("Ulf became known as Ulf the Delver, for long service as a miner", "news:byname", "full", "Ulf the Delver");
            News("Sigrid reached level 4", "news:level:b");
            News("Ulf and Bjorn became friends", "news:friends", "who", "Ulf", "other", "Bjorn");
            News("Ulf and Bjorn fell out", "news:rivals", "who", "Ulf");
            News("Ulf and Sigrid fell out", null);
            News("The settlement grew", null);
        }

        // ---------- gestures ----------

        private static void Gestures(string what, Func<HashSet<string>, Random, string> rule)
        {
            var rng = new Random(4);
            string[] facts = KnownFacts().Where(f => f.StartsWith("a:") || !f.Contains(":")).ToArray();
            for (int i = 0; i < 3000; i++)
            {
                var f = new HashSet<string>(facts.Where(_ => rng.Next(8) == 0));
                string e = rule(f, rng);
                T.True(e == "" || EmoteRules.Known.Contains(e), $"{what}: \"{e}\"");
            }
        }

        private static void GesturesAreKnown()
        {
            Gestures("greeting", EmoteRules.Greeting);
            Gestures("fidget", EmoteRules.Fidget);
            Gestures("after a fight", EmoteRules.AfterFight);
            Gestures("music", EmoteRules.Music);
            foreach (string did in EmoteRules.Known) Gestures("answer to " + did, (f, r) => EmoteRules.Answer(did, f, r));
        }

        private static void FidgetsAreNotAnswers()
        {
            Gestures("fidget", (f, r) =>
            {
                string e = EmoteRules.Fidget(f, r);
                T.False(e == "wave" || e == "bow" || e == "blowkiss" || e == "point" || e == "comehere", "a fidget looks meant for somebody: " + e);
                T.False(e == "relax" || e == "rest" || e == "sit", "a fidget on the ground: " + e);
                return e;
            });
        }

        private static void EachInTheirOwnWay()
        {
            var r = new Random(5);
            T.Eq("wave", EmoteRules.Answer("wave", F("a:grumpy"), r), "even the grumpy wave back");
            T.Eq("dance", EmoteRules.Answer("dance", F("a:cheerful"), r), "the cheerful dance along");
            T.Eq("nonono", EmoteRules.Answer("dance", F("a:grumpy"), r), "the grumpy don't");
            T.Eq("challenge", EmoteRules.Answer("challenge", F("a:strong"), r), "the strong take you up on it");
            T.Eq("cower", EmoteRules.Answer("challenge", F("a:nervous"), r), "the nervous don't");
            T.Eq("thumbsup", EmoteRules.Answer("toast", F("a:teetotal"), r), "no drink for a teetotaller");
        }

        private static void ChatterKeepsItsGap()
        {
            var c = new ChatterClock();
            T.True(c.May(1, 0f, 30f), "nothing heard yet");
            c.Hears(1, 20f);  // a talk held to its last word
            c.Hears(1, 5f);   // its first line doesn't shorten it
            T.True(!c.May(1, 49f, 30f), "still quiet 29 s after the last words");
            T.True(c.May(1, 50f, 30f), "30 s after them");
            T.True(!c.May(1, 29f, 10f), "9 s, in a settlement");
            T.True(c.May(1, 30f, 10f), "10 s, in a settlement");
            T.True(c.May(2, 21f, 30f), "another player heard nothing");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            void Test(string name, Action run) => to.Add(new KeyValuePair<string, Action>("social: " + name, run));
            Test("every fact a line asks for is one the game sets", FactsExist);
            Test("every gesture in the lines is one the body has", GesturesExist);
            Test("every line gets all its names, and is short", NamesAreGiven);
            Test("talks have two or more people, remarks one", TalksGoBackAndForth);
            Test("nobody calls themselves by name", NobodyAddressesThemselves);
            Test("every talk says where it belongs", TalksKnowTheirPlace);
            Test("there is always something to say", AlwaysSomethingToSay);
            Test("picks what fits the facts", PicksWhatFits);
            Test("does not repeat while there is something else", DoesNotRepeat);
            Test("memory forgets the oldest", MemoryForgets);
            Test("names are filled in, or the line is not said", NamesAreFilled);
            Test("lines are read", LinesParse);
            Test("lines show long enough to read", ShownLongEnough);
            Test("the saga's lines are read as news", NewsIsRead);
            Test("gestures picked are ones the body has", GesturesAreKnown);
            Test("fidgets never look like an answer, nor lie down", FidgetsAreNotAnswers);
            Test("answers fit who they are", EachInTheirOwnWay);
            Test("chatter keeps its gap for each player", ChatterKeepsItsGap);
        }
    }
}
