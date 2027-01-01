using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages
{
    /// <summary>
    /// What happens in a village besides growing: requests with a choice, errands, raids, feasts. The same rule holds for all of it:
    /// a village never falls back a stage and is never lost, nothing here runs out while nobody's there, and what came of it is
    /// saved in the same line of text as what caused it.
    /// </summary>
    public static partial class VillageRules
    {
        private static bool Reached(VillageDef d, VillageState s, string from) => s.Stage >= d.StageOf(from) && d.StageOf(from) >= 0;

        /// <summary>
        /// The next one to bring up. New ones and ones that were there before take turns, so a village doesn't use up everything it
        /// has in its first weeks. Of the new, the first in the file; of the old, the one longest ago. Never the same twice in a
        /// row, and not twice the same sort either, as long as there's another.
        /// </summary>
        private static string Turn(List<KeyValuePair<string, bool>> all, VillageState s, string last, bool lastNew, Func<string, string> sort)
        {
            string Best(IEnumerable<string> l) { List<string> x = l.ToList(); return x.Find(i => last.Length == 0 || sort(i) != sort(last)) ?? x.FirstOrDefault() ?? ""; }
            string fresh = Best(all.Where(x => !s.Did.ContainsKey(x.Key) && x.Key != last).Select(x => x.Key));
            string old = Best(all.Where(x => x.Value && s.Did.ContainsKey(x.Key) && x.Key != last).Select(x => x.Key).OrderBy(x => s.Seen.TryGetValue(x, out int n) ? n : 0));
            if (fresh.Length == 0 && old.Length == 0 && all.Exists(x => x.Value && x.Key == last)) return last; // there's no other
            return fresh.Length > 0 && (old.Length == 0 || !lastNew) ? fresh : old;
        }

        /// <summary>Written down once it's on the table.</summary>
        private static bool Brought(VillageState s, string id) { bool first = !s.Did.ContainsKey(id); s.Seen[id] = ++s.AskNo; return first; }

        // ---- Requests ----

        public static RequestDef Asked(VillageDef d, VillageState s) => s.Asks.Length > 0 ? d.Requests.Find(r => r.Id == s.Asks) : null;

        private static bool MayAsk(VillageDef d, VillageState s, RequestDef r, bool winter) => (winter || !r.Winter) && Reached(d, s, r.From) && !s.Later.ContainsKey(r.Id) && !(r.About.Length > 0 && s.Away.ContainsKey(r.About));

        /// <summary>
        /// Brings the next request up when it's time. It stays until someone answers. In a hard winter every other one is about
        /// that. True when something changed.
        /// </summary>
        public static bool AskTick(VillageDef d, VillageState s, double now, double day, double days, bool winter = false)
        {
            if (s.Asks.Length > 0)
            {
                if (Asked(d, s) != null) return false;
                s.Asks = ""; // not in the file any more
                return true;
            }
            if (!d.Requests.Any(r => MayAsk(d, s, r, winter) && (r.Again || !s.Did.ContainsKey(r.Id)))) return false;
            if (s.AskAt <= 0 || s.AskAt > now + days * day) { s.AskAt = Math.Max(1e-3, now + days * day); return true; }
            if (now < s.AskAt) return false;
            List<RequestDef> can = d.Requests.Where(r => MayAsk(d, s, r, winter) && (r.Again || !s.Did.ContainsKey(r.Id))).ToList();
            bool cold = d.Requests.Exists(r => r.Winter && r.Id == s.LastAsk); // the last one was about the winter
            if (can.Exists(r => r.Winter != cold)) can.RemoveAll(r => r.Winter == cold && (winter || r.Winter));
            string next = Turn(can.Select(r => new KeyValuePair<string, bool>(r.Id, r.Again)).ToList(), s, s.LastAsk, s.LastAskNew, id => id);
            return next.Length > 0 && Ask(d, s, next);
        }

        /// <summary>
        /// The winter is over: a request about it that's still open goes, and nobody minds. Not one that npcv_now brought up. True
        /// when something changed.
        /// </summary>
        public static bool WinterOver(VillageDef d, VillageState s, double now, double day, double days)
        {
            if (s.AskKept || Asked(d, s)?.Winter != true) return false;
            s.Asks = "";
            s.AskAt = Math.Max(1e-3, now + days * day);
            return true;
        }

        /// <summary>This one, now (npcv_now too: then it's kept, whatever the season). Not while its last answer still has to bring something.</summary>
        public static bool Ask(VillageDef d, VillageState s, string id, bool kept = false)
        {
            if (!d.Requests.Exists(r => r.Id == id) || s.Later.ContainsKey(id)) return false;
            s.Asks = id;
            s.AskKept = kept;
            s.LastAskNew = Brought(s, id);
            s.LastAsk = id;
            return true;
        }

        /// <summary>
        /// What answers set going: goods that come later, and people who come back. Gives the requests that brought something now.
        /// </summary>
        public static List<string> LaterTick(VillageDef d, VillageState s, double now, double day, out bool changed)
        {
            changed = false;
            var there = new List<string>();
            foreach (string id in s.Later.Keys.ToList())
            {
                RequestDef r = d.Requests.Find(x => x.Id == id);
                ChoiceDef c = r != null && s.Did.TryGetValue(id, out int i) && i >= 0 && i < r.Choices.Count ? r.Choices[i] : null;
                if (c != null && s.Later[id] > now + c.Takes * day) { s.Later[id] = now + c.Takes * day; changed = true; } // a clock that ran back
                if (c != null && now < s.Later[id]) continue;
                s.Later.Remove(id);
                changed = true;
                if (c == null) continue; // not in the file any more
                foreach (Goods g in c.Gains) Put(s.Aside, g.Prefab, g.Count);
                there.Add(id);
            }
            foreach (string slot in s.Away.Keys.ToList())
            {
                double until = s.Away[slot];
                if (until > now + 30.0 * day) { s.Away[slot] = now + 30.0 * day; changed = true; }
                else if (now >= until) { s.Away.Remove(slot); changed = true; }
            }
            return there;
        }

        /// <summary>One answer to the open request, paid for from a pack. What was taken; ok says whether the answer counts.</summary>
        public static List<Goods> Answer(VillageDef d, VillageState s, string id, string request, int choice, IEnumerable<Offered> items, double now, double day, double days, out bool ok)
        {
            bool did = false;
            RequestDef r = Asked(d, s);
            ChoiceDef c = r != null && r.Id == request && choice >= 0 && choice < r.Choices.Count ? r.Choices[choice] : null;
            // (a number that was heard before is answered from its receipt, also when the request is long gone)
            List<Goods> took = Pay(s, id, c?.Needs ?? new List<Goods>(), items, () =>
            {
                if (c == null || s.Shares < c.LoseShares) return false;
                did = true;
                s.Shares -= c.LoseShares;
                Think(s, c.Goodwill);
                if (c.Takes > 0f) s.Later[r.Id] = Math.Max(1e-3, now + c.Takes * day);
                else foreach (Goods g in c.Gains) Put(s.Aside, g.Prefab, g.Count);
                foreach (KeyValuePair<string, float> a in c.Away)
                {
                    s.Away[a.Key] = now + a.Value * day;
                    s.Made.Remove(a.Key); // not dead: nobody takes their place
                    s.Gone.Remove(a.Key);
                }
                if (c.Wait > 0f) Delay(s, now, c.Wait * day);
                if (c.Raid >= 0f && s.Raid == RaidState.None) s.RaidAt = Math.Max(1e-3, s.RaidAt > 0 ? Math.Min(s.RaidAt, now + c.Raid * day) : now + c.Raid * day);
                s.Did[r.Id] = choice;
                s.Asks = "";
                s.AskAt = Math.Max(1e-3, now + days * day);
                return true;
            });
            ok = did;
            return took;
        }

        /// <summary>What the village waits for takes that much longer: its next building, or else its next share.</summary>
        private static void Delay(VillageState s, double now, double by)
        {
            if (s.Building) s.SiteTo += by;
            else if (s.ReadyAt > 0) s.ReadyAt += by;
            else s.ShareAt = Math.Max(s.ShareAt, now) + by;
        }

        // ---- Raids ----

        /// <summary>Marks on creatures, so one of an errand is never counted for a raid.</summary>
        public const int RaidMark = 1000, ErrandMark = 100000;

        public static List<Goods> RaidersOf(VillageDef d, VillageState s) => Stood(d, s).LastOrDefault(x => x.Raid.Count > 0)?.Raid ?? new List<Goods>();

        /// <summary>Half as many again for each player there after the first, three times as many at most.</summary>
        public static List<string> RaiderList(VillageDef d, VillageState s, int players)
        {
            double f = Math.Min(3.0, 1.0 + 0.5 * (Math.Max(1, players) - 1));
            return RaidersOf(d, s).SelectMany(g => Enumerable.Repeat(g.Prefab, Math.Min(20, (int)Math.Round(g.Count * f)))).ToList();
        }

        /// <summary>
        /// When the next one comes. Time that passes while nobody's there counts, but the raid itself waits: calm says that players
        /// have been there for a while and nothing else is going on. Then it announces itself, and leaves time to get ready.
        /// </summary>
        public static bool RaidTick(VillageDef d, VillageState s, double now, double day, double days, bool calm)
        {
            if (s.Raid != RaidState.None || RaidersOf(d, s).Count == 0) return false;
            if (s.RaidAt <= 0 || s.RaidAt > now + Math.Max(days, 30.0) * day) { s.RaidAt = now + days * day; return true; }
            if (now < s.RaidAt || !calm) return false;
            s.Raid = RaidState.Coming;
            s.RaidNo++;
            s.RaidAt = now + 45.0;
            s.Looted = 0;
            s.Raiders.Clear();
            return true;
        }

        public static void RaidBegins(VillageDef d, VillageState s, int raiders, double now)
        {
            s.Raid = RaidState.On;
            s.RaidAt = now + d.RaidSeconds;
            s.Raiders.Clear();
            for (int i = 0; i < raiders; i++) s.Raiders.Add(i);
        }

        public enum RaidEnd { NotYet, Won, Lost, Over }

        public static bool RaiderFell(VillageState s, int raid, int number) => s.Raid == RaidState.On && raid == s.RaidNo && s.Raiders.Remove(number);

        /// <summary>
        /// Once a second while it's on. inside: how many of them are at the village's heart; each second one of them is there they
        /// have a little more. Over: time's up and they didn't get enough, or nobody was there to see it.
        /// </summary>
        public static RaidEnd RaidSecond(VillageDef d, VillageState s, int inside, double now, double day, double days, int mostShares)
        {
            if (s.Raid != RaidState.On) return RaidEnd.NotYet;
            RaidEnd end = s.Raiders.Count == 0 ? RaidEnd.Won : now >= s.RaidAt || s.RaidAt > now + d.RaidSeconds + 1 ? RaidEnd.Over : RaidEnd.NotYet;
            if (end == RaidEnd.NotYet)
            {
                s.Looted += Math.Max(0, inside);
                if (s.Looted < d.RaidLoot) return end;
                end = RaidEnd.Lost;
                // a share, else some time: never more than that, and never what players brought
                if (s.Shares > 0) s.Shares--;
                else Delay(s, now, 0.5 * day);
            }
            if (end == RaidEnd.Won)
            {
                Think(s, 1);
                if (ShareOf(d, s).Count > 0) s.Shares = Math.Min(Math.Max(s.Shares, mostShares), s.Shares + 1);
            }
            CallOff(s, now, day, days);
            return end;
        }

        /// <summary>It's over, whatever came of it; the next one is days away.</summary>
        public static void CallOff(VillageState s, double now, double day, double days)
        {
            s.Raid = RaidState.None;
            s.Raiders.Clear();
            s.Looted = 0;
            s.RaidAt = Math.Max(1e-3, now + days * day);
        }

        // ---- Errands ----

        public static ErrandDef ErrandOf(VillageDef d, VillageState s) => s.Errand.Length > 0 ? d.Errands.Find(e => e.Id == s.Errand) : null;

        /// <summary>Someone has taken it on and it isn't over: its creatures belong out there.</summary>
        public static bool ErrandUnderWay(VillageState s) => s.ErrandIs != ErrandState.None && s.ErrandIs != ErrandState.Offered;

        public static List<string> ErrandFoeList(ErrandDef e) => e.Foes.SelectMany(f => Enumerable.Repeat(f.Prefab, Math.Min(f.Count, 20))).ToList();

        /// <summary>Has the next errand on offer when it's time. people: there are any to be found and brought home.</summary>
        public static bool ErrandTick(VillageDef d, VillageState s, double now, double day, double days, bool people)
        {
            if (s.ErrandIs != ErrandState.None)
            {
                if (ErrandOf(d, s) != null) return false;
                EndErrand(s, now, day, days);
                return true;
            }
            List<ErrandDef> can = d.Errands.Where(e => Reached(d, s, e.From) && (people || e.Who == null) && (e.Again || !s.Did.ContainsKey(e.Id))).ToList();
            if (can.Count == 0) return false;
            if (s.ErrandAt <= 0 || s.ErrandAt > now + days * day) { s.ErrandAt = Math.Max(1e-3, now + days * day); return true; }
            if (now < s.ErrandAt) return false;
            string next = Turn(can.Select(e => new KeyValuePair<string, bool>(e.Id, e.Again)).ToList(), s, s.LastErrand, s.LastErrandNew, id => d.Errands.Find(e => e.Id == id)?.Kind.ToString() ?? "");
            return next.Length > 0 && OfferErrand(d, s, next);
        }

        /// <summary>This one, now (npcv_now too). Someone who lives here by now can't be looked for again.</summary>
        public static bool OfferErrand(VillageDef d, VillageState s, string id)
        {
            ErrandDef e = d.Errands.Find(x => x.Id == id);
            if (e == null || (s.ErrandIs != ErrandState.None && s.ErrandIs != ErrandState.Offered) || (e.Who != null && s.Did.ContainsKey(id))) return false;
            s.Errand = id;
            s.ErrandIs = ErrandState.Offered;
            s.LastErrandNew = Brought(s, id);
            s.LastErrand = id;
            return true;
        }

        public static bool TakeErrand(VillageDef d, VillageState s, string errand)
        {
            if (s.ErrandIs != ErrandState.Offered || s.Errand != errand || !(ErrandOf(d, s) is ErrandDef e)) return false;
            s.ErrandIs = ErrandState.Taken;
            s.ErrandNo++;
            s.ErrandSet = false;
            s.Carrier = 0;
            s.ErrandFoes.Clear();
            s.ErrandPoints.Clear();
            s.ErrandGot.Clear();
            s.ErrandEnds = 0;
            s.ErrandWave = 0;
            if (e.FoesFirst) for (int i = 0; i < ErrandFoeList(e).Count; i++) s.ErrandFoes.Add(i);
            return true;
        }

        public static bool ErrandFoeFell(VillageState s, int no, int number) => s.ErrandIs != ErrandState.None && no == s.ErrandNo && s.ErrandFoes.Remove(number);

        /// <summary>
        /// A player got to them, to the thing, or to one of the places (point). Someone to find goes home alone and that's that;
        /// someone to bring, or a thing, is on the way with that player from now on. What was found is found; a beacon burns for a
        /// while; whoever starts to stand guard has until ErrandEnds to go. Not while the creatures there from the start still stand.
        /// </summary>
        public static bool Reach(VillageDef d, VillageState s, int no, long player, double now, double day, double days, int point = 0, bool dark = true)
        {
            ErrandDef e = ErrandOf(d, s);
            if (e == null || no != s.ErrandNo || !s.ErrandSet || player == 0 || (e.Night && !dark)) return false;
            if (e.Kind == ErrandKind.Deliver)
            {
                if (s.ErrandIs != ErrandState.Back || s.Carrier != player || now > s.ErrandEnds) return false;
                return Finish(d, s, now, day, days);
            }
            if (s.ErrandIs != ErrandState.Taken || (e.FoesFirst && s.ErrandFoes.Count > 0)) return false;
            switch (e.Kind)
            {
                case ErrandKind.Find: return Finish(d, s, now, day, days);
                case ErrandKind.Search:
                    if (point < 0 || point >= s.ErrandPoints.Count || s.ErrandGot.ContainsKey(point)) return false;
                    s.ErrandGot[point] = 0;
                    if (s.ErrandGot.Count >= s.ErrandPoints.Count) Finish(d, s, now, day, days);
                    return true;
                case ErrandKind.Beacons:
                    if (point < 0 || point >= s.ErrandPoints.Count) return false;
                    s.ErrandGot[point] = now + e.Seconds;
                    if (Enumerable.Range(0, s.ErrandPoints.Count).All(i => Burns(s, i, now))) Finish(d, s, now, day, days);
                    return true;
            }
            s.ErrandIs = ErrandState.Back;
            s.Carrier = player;
            if (e.Kind == ErrandKind.Guard) { s.ErrandEnds = now + e.Seconds; s.ErrandWave = 0; s.ErrandFoes.Clear(); }
            return true;
        }

        public static bool Burns(VillageState s, int point, double now) => s.ErrandGot.TryGetValue(point, out double until) && until > now;

        /// <summary>Takes what's to be delivered out of the village; the clock runs from here.</summary>
        public static bool Carry(VillageDef d, VillageState s, int no, long player, double now)
        {
            if (ErrandOf(d, s)?.Kind != ErrandKind.Deliver || no != s.ErrandNo || s.ErrandIs != ErrandState.Taken || !s.ErrandSet || player == 0) return false;
            s.ErrandIs = ErrandState.Back;
            s.Carrier = player;
            s.ErrandEnds = now + ErrandOf(d, s).Seconds;
            return true;
        }

        public enum Clock { Nothing, TimeUp, Wave, Done }

        /// <summary>
        /// Once a second or so, for errands with a clock. A delivery that's late can be tried again. On guard: Wave says that the
        /// next lot comes now (its creatures have the numbers from ErrandWave * 100 on); it's done when the time is up and none of
        /// them is left.
        /// </summary>
        public static Clock ErrandClock(VillageDef d, VillageState s, double now, double day, double days)
        {
            ErrandDef e = ErrandOf(d, s);
            if (e == null || s.ErrandIs != ErrandState.Back || (e.Kind != ErrandKind.Deliver && e.Kind != ErrandKind.Guard)) return Clock.Nothing;
            if (s.ErrandEnds > now + e.Seconds + 1) { PutBack(s); return Clock.TimeUp; } // a clock that ran back
            if (e.Kind == ErrandKind.Deliver)
            {
                if (now <= s.ErrandEnds) return Clock.Nothing;
                PutBack(s);
                return Clock.TimeUp;
            }
            double start = s.ErrandEnds - e.Seconds;
            if (s.ErrandWave < e.Waves && now >= start + e.Seconds * (double)s.ErrandWave / e.Waves)
            {
                s.ErrandWave++;
                for (int i = 0; i < ErrandFoeList(e).Count; i++) s.ErrandFoes.Add(s.ErrandWave * 100 + i);
                return Clock.Wave;
            }
            if (now < s.ErrandEnds || s.ErrandFoes.Count > 0) return Clock.Nothing;
            Finish(d, s, now, day, days);
            return Clock.Done;
        }

        /// <summary>Whoever was bringing it can't any more (died, or left): it's back where it was, for anyone.</summary>
        public static bool PutBack(VillageState s)
        {
            if (s.ErrandIs != ErrandState.Back) return false;
            s.ErrandIs = ErrandState.Taken;
            s.Carrier = 0;
            if (s.ErrandEnds > 0) { s.ErrandEnds = 0; s.ErrandWave = 0; s.ErrandFoes.Clear(); }
            return true;
        }

        /// <summary>Done: what was promised is set aside, and whoever it was about lives here now.</summary>
        public static bool Finish(VillageDef d, VillageState s, double now, double day, double days)
        {
            ErrandDef e = ErrandOf(d, s);
            if (e == null || s.ErrandIs == ErrandState.None || s.ErrandIs == ErrandState.Offered) return false;
            Think(s, e.Goodwill);
            foreach (Goods g in e.Gains) Put(s.Aside, g.Prefab, g.Count);
            s.Did[e.Id] = 0;
            if (e.Who != null) { s.Made.Add(e.Who.Slot); s.Gone.Remove(e.Who.Slot); } // they're there already: not made a second time
            EndErrand(s, now, day, days);
            return true;
        }

        /// <summary>It came to nothing (the one it was about died): no harm done, and it may be asked again later.</summary>
        public static void EndErrand(VillageState s, double now, double day, double days)
        {
            s.Errand = "";
            s.ErrandIs = ErrandState.None;
            s.ErrandAt = Math.Max(1e-3, now + days * day);
            s.ErrandSet = false;
            s.ErrandFoes.Clear();
            s.ErrandPoints.Clear();
            s.ErrandGot.Clear();
            s.ErrandEnds = 0;
            s.ErrandWave = 0;
            s.Carrier = 0;
        }

        // ---- Feasts ----

        public static bool MayFeast(VillageDef d, VillageState s, double now) => d.Feast.Count > 0 && s.Stage >= d.FeastFrom && s.Raid == RaidState.None && now >= s.FeastUntil && now >= s.FeastAt;

        public static List<Goods> HoldFeast(VillageDef d, VillageState s, string id, IEnumerable<Offered> items, double now, double day, double days, double seconds, out bool ok)
        {
            bool did = false;
            List<Goods> took = Pay(s, id, d.Feast, items, () =>
            {
                if (!MayFeast(d, s, now)) return false;
                did = true;
                s.FeastUntil = now + seconds;
                s.FeastAt = now + days * day;
                Think(s, 1);
                return true;
            });
            ok = did;
            return took;
        }

        /// <summary>A clock that ran back mustn't leave a feast going, or away, for years.</summary>
        public static bool FeastClock(VillageState s, double now, double day, double days, double seconds)
        {
            bool changed = false;
            if (s.FeastUntil > now + seconds) { s.FeastUntil = 0; changed = true; }
            if (s.FeastAt > now + days * day) { s.FeastAt = now + days * day; changed = true; }
            return changed;
        }
    }
}
