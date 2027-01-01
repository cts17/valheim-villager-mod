using System;
using System.Collections.Generic;
using System.Linq;
using S = Villagers.ShiftRules;

namespace Villagers.Tests
{
    /// <summary>Day, evening and night: the hours, the slots, old saves, who's willing, and a night slept through.</summary>
    internal static class ShiftRulesTests
    {
        private static bool Near(double a, double b, double by = 0.001) => Math.Abs(a - b) < by;
        private static Func<string, bool> With(params string[] traits) => t => Array.IndexOf(traits, t) >= 0;

        private static S.Slots Old(int job, int second = -1, int third = -1, int shift = -1, bool willing = true) =>
            S.Read(job, S.Unset, S.Unset, S.Unset, second, third, shift, willing);

        private static void Is(S.Slots s, int day, int evening, int night, int help, string what)
        {
            T.Eq(day, s.Day, what + ", day");
            T.Eq(evening, s.Evening, what + ", evening");
            T.Eq(night, s.Night, what + ", night");
            T.Eq(help, s.Help, what + ", helps");
            T.True(S.Legal(s), what + " is allowed");
        }

        // ---------- hours ----------

        /// <summary>Real minutes from one time on the game's clock to another, by walking through the day.</summary>
        private static double MinutesBetween(float from, float to)
        {
            const int steps = 300000;
            int n = 0;
            for (int i = 0; i < steps; i++)
            {
                float f = DayRules.Clock(i / (float)steps);
                if (from < to ? f >= from && f < to : f >= from || f < to) n++;
            }
            return 30.0 * n / steps;
        }

        private static void SixteenSevenSeven()
        {
            float wake = 0.25f, evening = DayRules.EveningAt(16f), night = DayRules.NightAt(16f, 7f);
            T.True(Near(MinutesBetween(wake, evening), 16.0, 0.01), "a day of 16 minutes");
            T.True(Near(MinutesBetween(evening, night), 7.0, 0.01), "an evening of 7");
            T.True(Near(MinutesBetween(night, wake), 7.0, 0.01), "a night of 7");
            T.True(evening < 0.75f && night > 0.75f, "the sun sets during the evening");
        }

        private static void ClockIsTheGames()
        {
            T.True(Near(DayRules.Clock(0f), 0.0), "midnight");
            T.True(Near(DayRules.Clock(0.15f), 0.25), "dawn");
            T.True(Near(DayRules.Clock(0.5f), 0.5), "noon");
            T.True(Near(DayRules.Clock(0.85f), 0.75), "sunset");
            T.True(Near(DayRules.Clock(1.15f), 0.25), "the next dawn");
            float last = -1f;
            for (int i = 0; i < 1000; i++) { float f = DayRules.Clock(i / 1000f); T.True(f > last, "never goes back"); last = f; }
        }

        private static void OddHoursStayInTheDay()
        {
            foreach (float day in new[] { -5f, 0f, 5f, 16f, 24f, 90f })
                foreach (float evening in new[] { -5f, 0f, 7f, 90f })
                {
                    float e = DayRules.EveningAt(day), n = DayRules.NightAt(day, evening);
                    T.True(e > 0.25f && n >= e && n < 1f, $"day {day}, evening {evening}: {e} to {n}");
                }
        }

        private static void PartsOfTheDay()
        {
            float e = DayRules.EveningAt(16f), n = DayRules.NightAt(16f, 7f);
            T.Eq(S.Part.Night, S.PartAt(0.1f, 0.25f, e, n), "before dawn");
            T.Eq(S.Part.Day, S.PartAt(0.25f, 0.25f, e, n), "dawn");
            T.Eq(S.Part.Day, S.PartAt(0.6f, 0.25f, e, n), "afternoon");
            T.Eq(S.Part.Evening, S.PartAt(0.7f, 0.25f, e, n), "evening");
            T.Eq(S.Part.Night, S.PartAt(0.9f, 0.25f, e, n), "late");
        }

        private static void NightOwlBardIsBackBeforeMidnight()
        {
            float bed = DayRules.Bed(DayRules.NightAt(16f, 7f), 0.04f, true);
            T.True(bed < 0.99f, "to bed before the day turns");
        }

        // ---------- old saves ----------

        private static void OldJobsAsShifts()
        {
            Is(Old(S.Woodcutter), S.Woodcutter, S.None, S.None, S.Gatherer, "one job");
            Is(Old(S.Farmer, S.Hunter), S.Farmer, S.None, S.None, S.Hunter, "a second job is whom they help");
            Is(Old(S.Farmer, S.Hunter, S.Cook), S.Farmer, S.Cook, S.None, S.Hunter, "a third that suits the evening moves there");
            Is(Old(S.Farmer, S.Hunter, S.Cook, -1, false), S.Farmer, S.None, S.None, S.Hunter, "unless they refuse it");
            Is(Old(S.Farmer, S.Hunter, S.Miner), S.Farmer, S.None, S.None, S.Hunter, "a third that doesn't is dropped");
            Is(Old(S.Bard), S.Bard, S.Bard, S.None, S.None, "a Bard plays on in the evening");
            Is(Old(S.Bailiff), S.Bailiff, S.None, S.None, S.None, "a Bailiff");
            Is(Old(S.Bailiff, S.Miner), S.Bailiff, S.None, S.None, S.None, "a Bailiff's second job never did anything");
        }

        private static void OldGuardShifts()
        {
            Is(Old(S.Guard, shift: S.OldDay), S.Guard, S.None, S.None, S.None, "day");
            Is(Old(S.Guard, shift: S.OldNight), S.None, S.Guard, S.Guard, S.None, "night");
            Is(Old(S.Guard, shift: S.OldAllDay), S.Guard, S.Guard, S.None, S.None, "all day, until shared out");
            Is(Old(S.Guard), S.Guard, S.Guard, S.None, S.None, "never set");
            T.True(S.OnAllDay(S.Guard, S.Unset, S.OldNever), "never set was all day");
            T.False(S.OnAllDay(S.Guard, S.None, S.OldNever), "one with shifts isn't an old one");
            T.False(S.OnAllDay(S.Guard, S.Unset, S.OldNight), "nor one on nights");
            T.False(S.OnAllDay(S.Farmer, S.Unset, S.OldNever), "nor a farmer");
        }

        private static void SharingTheWatch()
        {
            string Share(string refuses, int on)
            {
                var r = new bool[refuses.Length];
                for (int i = 0; i < r.Length; i++) r[i] = refuses[i] == 'x';
                string s = "";
                foreach (bool b in S.ShareWatch(r, on)) s += b ? "N" : "d";
                return s;
            }
            T.Eq("", Share("", 0), "no guards");
            T.Eq("N", Share(".", 0), "one guard takes the night");
            T.Eq("Nd", Share("..", 0), "one of two");
            T.Eq("NNd", Share("...", 0), "two of three");
            T.Eq("NNddd", Share(".....", 0), "never more than two");
            T.Eq("dN", Share("x.", 0), "the one who's willing");
            T.Eq("d", Share("x", 0), "nobody is made to");
            T.Eq("d", Share(".", 1), "somebody has it already");
            T.Eq("Nd", Share("..", 1), "a second for three guards");
            T.Eq("dd", Share("..", 2), "enough");
        }

        private static void SavedShiftsAreKept()
        {
            Is(S.Read(S.Farmer, S.Bailiff, S.None, S.None, S.Hunter, S.Cook, -1, true), S.Farmer, S.Bailiff, S.None, S.None, "saved slots win over old jobs");
            Is(S.Read(S.Guard, S.None, S.Guard, S.Unset, -1, -1, -1, true), S.None, S.None, S.Guard, S.None, "on the night watch");
            Is(S.Read(S.Farmer, S.Miner, S.None, S.Farmer, -1, -1, -1, true), S.Farmer, S.None, S.None, S.None, "nonsense is left out");
        }

        // ---------- changing slots ----------

        private static void EverySettingIsLegal()
        {
            var all = new List<int> { S.None, 99 };
            for (int j = 0; j < 19; j++) all.Add(j);
            var seen = new HashSet<S.Slots>();
            var next = new Queue<S.Slots>();
            next.Enqueue(Old(S.Farmer));
            while (next.Count > 0)
            {
                S.Slots s = next.Dequeue();
                if (!seen.Add(s)) continue;
                T.True(S.Legal(s), "after any clicks: " + s);
                if (seen.Count > 4000) break;
                foreach (int j in all)
                {
                    if (j >= 0 && j < 19) next.Enqueue(S.SetDay(s, j));
                    next.Enqueue(S.SetEvening(s, j));
                    next.Enqueue(S.SetHelp(s, j));
                }
                next.Enqueue(S.SetNight(s, true, S.None));
                next.Enqueue(S.SetNight(s, false, S.Cook));
            }
        }

        private static void ChangingJobs()
        {
            S.Slots s = Old(S.Farmer);
            s = S.SetDay(s, S.Bard);
            Is(s, S.Bard, S.Bard, S.None, S.None, "a new Bard plays in the evening too");
            s = S.SetDay(s, S.Cook);
            Is(s, S.Cook, S.None, S.None, S.Brewer, "no longer a Bard: the evening is free again");
            s = S.SetEvening(s, S.Bailiff);
            Is(S.SetDay(s, S.Miner), S.Miner, S.Bailiff, S.None, S.Gatherer, "another evening job stays");
            Is(S.SetEvening(s, S.Miner), S.Cook, S.Bailiff, S.None, S.Brewer, "nobody mines in the evening");
        }

        private static void NightWatchAndBack()
        {
            S.Slots s = S.SetNight(Old(S.Farmer), true, S.None);
            Is(s, S.None, S.None, S.Guard, S.None, "on the watch, in bed by day");
            Is(S.SetNight(s, false, S.Farmer), S.Farmer, S.None, S.None, S.Keeper, "off it, back to farming");
            Is(S.SetDay(s, S.Miner), S.Miner, S.None, S.None, S.Gatherer, "a day job ends the watch");
            T.True(S.InBed(s, S.Part.Day) && !S.InBed(s, S.Part.Night) && !S.InBed(s, S.Part.Evening), "asleep by day only");
        }

        // ---------- willing ----------

        private static void WhoIsWilling()
        {
            S.Will Ask(int job, int day, params string[] traits) => S.Evening(job, day, With(traits), out _);
            T.Eq(S.Will.Fine, Ask(S.Bard, S.Farmer, "Strong"), "nothing either way");
            T.Eq(S.Will.Keen, Ask(S.Bard, S.Farmer, "Sociable"), "sociable: keen to play");
            T.Eq(S.Will.Refuses, Ask(S.Bard, S.Farmer, "Loner"), "a loner won't");
            T.Eq(S.Will.Refuses, Ask(S.Bard, S.Farmer, "Cheerful", "Lazy"), "a refusal comes first");
            T.Eq(S.Will.Refuses, Ask(S.Cook, S.Farmer, "EarlyRiser"), "early risers keep their evenings");
            T.Eq(S.Will.Keen, Ask(S.Cook, S.Farmer, "NightOwl"), "night owls don't mind which");
            T.Eq(S.Will.Fine, Ask(S.Cook, S.Cook, "Lazy"), "nobody refuses their own trade");
            T.Eq(S.Will.Fine, Ask(S.Bard, S.Bard, "Grumpy"), "nor a grumpy Bard");
            T.Eq(S.Will.Refuses, S.Night(With("LightSleeper"), out string why), "too light a sleeper for the day");
            T.Eq("LightSleeper", why, "and says why");
            T.Eq(S.Will.Keen, S.Night(With("Protective"), out _), "protective: keen to watch");
            T.Eq(S.Will.Refuses, S.Night(With("NightOwl", "Nervous"), out _), "nervous: not at night");
        }

        private static void EveningsOffWhenUnhappy()
        {
            T.False(S.TakesEveningsOff(false, 55f), "55 and working them: carries on");
            T.True(S.TakesEveningsOff(false, 49f), "below 50: stops");
            T.True(S.TakesEveningsOff(true, 55f), "55 and off: not yet");
            T.False(S.TakesEveningsOff(true, 60f), "60: back to it");
        }

        // ---------- sleeping through ----------

        private const double Day = 1800;

        /// <summary>Runs both clocks for a while, looking 4 times a second; the world's clock may be heard in jumps.</summary>
        private static List<SkipWatch.News> Run(SkipWatch w, ref double net, ref float real, float seconds, double speed, float jumps = 0f)
        {
            var news = new List<SkipWatch.News>();
            double heard = net;
            float next = real;
            for (float t = 0; t < seconds; t += 0.25f)
            {
                real += 0.25f;
                net += 0.25 * speed;
                heard += 0.25;
                if (jumps <= 0f || real >= next) { heard = net; next = real + jumps; }
                SkipWatch.News n = w.Look(heard, real);
                if (n != SkipWatch.News.None) news.Add(n);
            }
            return news;
        }

        private static void NightSleptThrough(float jumps, string who)
        {
            var w = new SkipWatch();
            double net = 5 * Day + 0.9 * Day; // evening
            float real = 100f;
            T.Eq(0, Run(w, ref net, ref real, 20f, 1, jumps).Count, who + ": nothing in an ordinary evening");
            double dawn = SkipWatch.DawnAfter(net, Day);
            List<SkipWatch.News> n = Run(w, ref net, ref real, 12f, (dawn - net) / 12, jumps);
            T.True(n.Count == 1 && n[0] == SkipWatch.News.Started, who + ": hears it begin");
            n = Run(w, ref net, ref real, 10f, 1, jumps);
            T.True(n.Count == 1 && n[0] == SkipWatch.News.Ended, who + ": and end");
            T.True(SkipWatch.SleptTillDawn(w.From, w.To, Day), who + ": slept till dawn");
        }

        private static void SleepingIsNoticed()
        {
            NightSleptThrough(0f, "the host");
            NightSleptThrough(2f, "a guest");
        }

        private static void OtherJumpsAreNot()
        {
            var w = new SkipWatch();
            double net = 0;
            float real = 10f;
            Run(w, ref net, ref real, 1f, 1);
            net = 9000; // the world's time arrives after joining
            T.Eq(0, Run(w, ref net, ref real, 30f, 1).Count, "joining a world isn't a night's sleep");
            T.Eq(0, Run(w, ref net, ref real, 60f, 1, 2f).Count, "nor is hearing the time every 2 seconds");
            T.Eq(0, Run(w, ref net, ref real, 60f, 1.05).Count, "nor a clock that runs a little fast");
            net = 9 * Day + 0.4 * Day;
            w.Reset();
            Run(w, ref net, ref real, 10f, 1);
            net += 200; // an admin's skiptime at midday
            List<SkipWatch.News> n = Run(w, ref net, ref real, 10f, 1);
            T.Eq(2, n.Count, "a jump by day is seen");
            T.False(SkipWatch.SleptTillDawn(w.From, w.To, Day), "but nobody slept");
        }

        private static void HangsAndPausesAreNot()
        {
            var w = new SkipWatch();
            double net = 5.8 * Day;
            float real = 10f;
            Run(w, ref net, ref real, 20f, 1);
            foreach (float hang in new[] { 3f, 10f, 25f })
            {
                real += hang; // this game stood still, and only its own clock went on
                T.Eq(SkipWatch.News.None, w.Look(net + 0.3, real), "after a hang");
                net += hang;  // then it hears the time
                T.Eq(0, Run(w, ref net, ref real, 20f, 1).Count, $"a {hang} s hang isn't a night's sleep");
            }
            Run(w, ref net, ref real, 600f, 0); // paused
            T.Eq(0, Run(w, ref net, ref real, 5f, 1).Count, "nor is a pause");
            double dawn = SkipWatch.DawnAfter(net, Day);
            T.Eq(1, Run(w, ref net, ref real, 12f, (dawn - net) / 12).Count, "and sleep right after one still counts");
        }

        private static void Dawns()
        {
            T.True(Near(SkipWatch.DawnAfter(5.9 * Day, Day), 6.15 * Day), "after an evening");
            T.True(Near(SkipWatch.DawnAfter(6.1 * Day, Day), 6.15 * Day), "after midnight");
            T.True(Near(SkipWatch.DawnAfter(6.2 * Day, Day), 7.15 * Day), "after dawn: the next one");
        }

        private static void Trainers()
        {
            for (int job = 0; job <= S.Bard; job++)
            {
                int n = S.BailiffTrains.Count(x => x == job) + S.ApothecaryTrains.Count(x => x == job);
                T.Eq(job == S.Bailiff || job == S.Apothecary || job == 4 || job == 8 ? 0 : 1, n, "trainers for job " + job);
            }
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("training: each job has one trainer", Trainers));
            void Add(string name, Action a) => to.Add(new KeyValuePair<string, Action>("shifts: " + name, a));
            Add("16 minutes of day, 7 of evening, 7 of night", SixteenSevenSeven);
            Add("the game's uneven clock", ClockIsTheGames);
            Add("odd lengths still give a day, an evening and a night", OddHoursStayInTheDay);
            Add("the part of the day by their own hours", PartsOfTheDay);
            Add("a night owl Bard is in bed before midnight", NightOwlBardIsBackBeforeMidnight);
            Add("up to three jobs from an old save", OldJobsAsShifts);
            Add("guard shifts from an old save", OldGuardShifts);
            Add("the night watch is shared out", SharingTheWatch);
            Add("saved shifts are kept", SavedShiftsAreKept);
            Add("no run of clicks gives an impossible day", EverySettingIsLegal);
            Add("changing jobs", ChangingJobs);
            Add("onto the night watch and back", NightWatchAndBack);
            Add("who's willing", WhoIsWilling);
            Add("evenings off when unhappy", EveningsOffWhenUnhappy);
            Add("a night slept through is noticed", SleepingIsNoticed);
            Add("other jumps of the clock aren't", OtherJumpsAreNot);
            Add("a hang or a pause isn't sleep", HangsAndPausesAreNot);
            Add("the next dawn", Dawns);
        }
    }
}
