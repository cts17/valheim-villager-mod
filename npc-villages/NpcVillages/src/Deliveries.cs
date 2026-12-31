using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages
{
    /// <summary>What this player is handing over or picking up. How it's kept safe is in Handover.</summary>
    internal static class Deliveries
    {
        private sealed class Open { public Handover H; public string Village; public bool Said; public double Next; }
        private static readonly List<Open> s_open = new List<Open>();

        private static double Clock => UnityEngine.Time.realtimeSinceStartup; // not the world's: a night slept through is no silence

        public static void Reset() => s_open.Clear();

        /// <summary>One at a time for each village, so nothing in the pack can be promised twice.</summary>
        public static bool Busy(string village) => s_open.Any(o => o.Village == village && !o.H.Answered && !o.H.Silent(Clock));

        public static void Bring(VillageMarker m, List<Offered> items)
        {
            if (items.Count > 0) Start(m, false, items);
        }

        /// <summary>Goods for one thing that's done there and then: an answer to a request, a feast. All of it or nothing.</summary>
        public static void Pay(VillageMarker m, string what, string which, int answer, List<Goods> needs) =>
            Start(m, false, needs.Select(g => new Offered(g.Prefab, g.Count, 0)).ToList(), what, which, answer);

        public static void PickUp(VillageMarker m) => Start(m, true, null);

        private static void Start(VillageMarker m, bool share, List<Offered> items, string what = "give", string which = "", int answer = 0)
        {
            if (m == null || Busy(m.Id)) return;
            s_open.Add(new Open { H = new Handover(Guid.NewGuid().ToString("N").Substring(0, 12), share, items, Clock) { For = what, What = which, Which = answer }, Village = m.Id });
            Tick();
        }

        public static void Tick()
        {
            if (s_open.Count == 0 || ZNet.instance == null) return;
            double now = Clock;
            foreach (Open o in s_open)
            {
                VillageMarker m = VillageMarker.Find(o.Village);
                VillageState s = m != null ? m.State : null;
                if (s == null) continue; // walked away: it goes on when the village is back
                Receipt shown = s.Receipts.Find(r => r.Id == o.H.Id);
                bool past = shown != null && VillageRules.Past(s, shown);
                if (now >= o.Next && !past) // the village counted more than was given, and hasn't heard yet
                    foreach (Goods g in o.H.TooMany(shown)) { m.Really(o.H.Id, g.Prefab, g.Count); o.Next = now + 3.0; }
                if (o.H.Send(now, shown, past)) m.Ask(o.H);
                if (o.H.Silent(now) && !o.Said) { o.Said = true; Say("The village isn't answering. Nothing was taken from you."); }
            }
            s_open.RemoveAll(o => o.H.Closed);
        }

        public static void Answered(string id, List<Goods> goods, string said)
        {
            Open o = s_open.Find(x => x.H.Id == id);
            Player p = Player.m_localPlayer;
            if (o == null || p == null) return; // no body to take from yet: asked again soon
            Dictionary<string, int> change = o.H.Answer(id, goods, Clock);
            if (change == null) return;
            if (said.Length > 0) p.Message(MessageHud.MessageType.Center, said);
            if (o.H.Share)
            {
                foreach (KeyValuePair<string, int> g in change) Pack.Give(p, g.Key, g.Value);
                Say(change.Count > 0 ? "They gave you " + List(change) : "Nothing's waiting for you right now");
                return;
            }
            VillageMarker m = VillageMarker.Find(o.Village);
            var took = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> g in change)
            {
                if (g.Value < 0) { Pack.Give(p, g.Key, -g.Value); continue; } // someone else had brought it after all
                int n = Pack.Take(p, g.Key, g.Value);
                if (n > 0) took[g.Key] = n;
                if (n == g.Value) continue;
                o.H.Really(g.Key, n);
                if (m != null) m.Really(id, g.Key, n);
            }
            if (took.Count > 0) Say("You gave them " + List(took));
            else if (change.Count == 0 && o.H.For == "give") Say("They don't need that any more");
        }

        private static string List(Dictionary<string, int> goods) => string.Join(", ", goods.Select(g => $"{g.Value} {Pack.Name(g.Key)}"));

        private static void Say(string text)
        {
            if (Player.m_localPlayer != null) Player.m_localPlayer.Message(MessageHud.MessageType.TopLeft, text);
        }
    }
}
