using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Villagers
{
    /// <summary>
    /// Talks as they happen: two or three villagers taking turns, each line shown for as long as it takes to read. If they
    /// have the time they stop and face each other, make a gesture with some lines, and the ones listening react. It breaks off when one of
    /// them is attacked, falls, or gets too far away. Run on the game that started it; lines and gestures reach every game.
    /// </summary>
    internal static class Talks
    {
        private class Talk
        {
            public List<Villager> Cast;
            public List<Villager> Listeners;
            public Exchange X;
            public string[] Said;
            public int Next;
            public float At;
            public bool Stop;   // they stand still for it
        }

        private struct Due { public float At; public Action Do; }

        private static readonly List<Talk> s_live = new List<Talk>();
        private static readonly List<Due> s_due = new List<Due>();
        private static readonly LineMemory s_memory = new LineMemory(120);
        internal static readonly System.Random Rng = new System.Random();

        internal static void ResetWorld() { s_live.Clear(); s_due.Clear(); s_memory.Clear(); }

        /// <summary>Something to say from the line book, not said lately.</summary>
        public static Exchange Pick(string category, HashSet<string> facts, int people = 1, string must = null) =>
            LineBook.Default.Pick(category, facts, s_memory, Rng, people, must);

        /// <summary>Does this in a moment.</summary>
        public static void Later(float seconds, Action what) => s_due.Add(new Due { At = Time.time + seconds, Do = what });

        public static bool Talking(Villager v)
        {
            foreach (Talk t in s_live) if (t.Cast.Contains(v)) return true;
            return false;
        }

        /// <summary>The words with the names in, starting with a capital; null when a name is missing.</summary>
        public static string Words(string text, IDictionary<string, string> names)
        {
            string s = LineBook.Fill(text, names);
            return string.IsNullOrEmpty(s) ? null : char.ToUpper(s[0]) + s.Substring(1);
        }

        /// <summary>
        /// Starts a talk; cast[0] is A. Returns how long it takes, 0 when it can't be said (a name is missing).
        /// </summary>
        public static float Start(Exchange x, List<Villager> cast, IDictionary<string, string> names, bool stop, List<Villager> listeners = null)
        {
            if (x == null || cast.Count < x.People) return 0f;
            var said = new string[x.Lines.Length];
            float total = 0f;
            for (int i = 0; i < said.Length; i++)
            {
                said[i] = Words(x.Lines[i].Text, names);
                if (said[i] == null) return 0f;
                total += Turn(said[i]);
            }
            Speech.Reserve(cast[0].transform.position, total + 1f);
            if (cast.Count > x.People) cast = cast.GetRange(0, x.People);
            s_live.Add(new Talk { Cast = cast, Listeners = listeners, X = x, Said = said, At = Time.time + (stop ? 0.6f : 0f), Stop = stop });
            if (stop && cast.Count > 1) // turn to each other first, then speak
                for (int i = 0; i < cast.Count; i++) Face(cast[i], cast[i == 0 ? 1 : 0], 3f);
            return total;
        }

        // the next one speaks a little before the line is gone, as people do
        private static float Turn(string text) => LineBook.Seconds(text) * 0.8f + 0.3f;

        private static void Face(Villager who, Villager at, float seconds)
        {
            if (who.IsRunHere && Social.Free(who)) who.m_social.Hold(seconds, at.transform);
        }

        internal static void Tick()
        {
            for (int i = s_due.Count - 1; i >= 0; i--)
            {
                if (Time.time < s_due[i].At) continue;
                Action what = s_due[i].Do;
                s_due.RemoveAt(i);
                try { what(); }
                catch (Exception e) { VLog.Once("social-later", "A villager couldn't react: " + e.Message); }
            }
            for (int i = s_live.Count - 1; i >= 0; i--)
            {
                Talk t = s_live[i];
                bool on;
                try { on = Step(t); }
                catch (Exception e) { on = false; VLog.Once("social-talk", "A talk between villagers broke off: " + e.Message); }
                if (on) continue;
                s_live.RemoveAt(i);
                if (t.Stop) foreach (Villager v in t.Cast) if (v != null) v.m_social.Release();
            }
        }

        private static bool Step(Talk t)
        {
            foreach (Villager v in t.Cast)
                if (!Social.Usable(v) || v.InCombat || Vector3.Distance(v.transform.position, t.Cast[0].transform.position)
                    > (v.CurrentMode == Villager.Mode.Follow ? Formation.TalkReach + 1f : 9f)) return false;
            if (Time.time < t.At) return true;
            if (t.Next >= t.Said.Length) return false;
            SpokenLine line = t.X.Lines[t.Next];
            string text = t.Said[t.Next];
            Villager speaker = t.Cast[line.Who];
            Villager to = null;
            if (t.Cast.Count > 1) // to whoever spoke last, else whoever speaks next
            {
                int other = t.Next > 0 && t.X.Lines[t.Next - 1].Who != line.Who ? t.X.Lines[t.Next - 1].Who
                    : t.Next + 1 < t.Said.Length && t.X.Lines[t.Next + 1].Who != line.Who ? t.X.Lines[t.Next + 1].Who
                    : line.Who == 0 ? 1 : 0;
                to = t.Cast[other];
            }
            t.At = Time.time + Turn(text);
            t.Next++;
            if (t.Stop)
            {
                float hold = Turn(text) + 1f;
                foreach (Villager v in t.Cast)
                {
                    if (v != speaker) Face(v, speaker, hold);
                    else if (to != null) Face(v, to, hold);
                }
            }
            Speech.Say(speaker, text);
            if (line.Emote.Length > 0) Social.Gesture(speaker, line.Emote, true);
            if (line.Listener.Length > 0)
            {
                React(t.Cast, speaker, line.Listener, text);
                if (t.Listeners != null) React(t.Listeners, speaker, line.Listener, text);
            }
            return true;
        }

        /// <summary>The ones listening laugh, nod or raise a cup once they've heard it, not all at the same moment.</summary>
        private static void React(List<Villager> who, Villager speaker, string emote, string text)
        {
            float heard = LineBook.Seconds(text) * 0.5f;
            foreach (Villager v in who)
            {
                if (v == speaker || Random.value > 0.8f) continue;
                Villager one = v;
                Later(heard + Random.Range(0f, 0.8f), () => Social.Gesture(one, emote));
            }
        }
    }
}
