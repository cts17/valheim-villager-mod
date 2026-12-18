using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.72.0: villagers talk.
    ///
    /// - In pairs: two residents of a settlement within 4 m of each other, neither fighting, down or asleep, now and then
    ///   (each at most every ChatterSeconds) talk about something from the last two days of the settlement's saga: a
    ///   death, a raid, a slain boss, a newcomer, a byname or a level. One says a line, the other answers. Decided on the
    ///   game that runs the first of them.
    /// - Greetings: a working or waiting villager greets a player who comes within 6 m by name, with a wave, at most every
    ///   GreetMinutes for each player ("Welcome home" for their own villagers at home).
    /// - Needs over their heads: "Hungry" and "No bed" float over a resident who lacks them, on each game near enough,
    ///   taking turns with whatever they're saying.
    /// Our own code; the idea of villagers who gossip about what happened is common to colony games.
    /// </summary>
    internal static class Chatter
    {
        private static readonly Dictionary<ZDOID, float> s_nextTalk = new Dictionary<ZDOID, float>();
        private static readonly Dictionary<long, float> s_greeted = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> s_playerGreetedAt = new Dictionary<long, float>(); // one greeting at a time
        private static readonly Dictionary<ZDOID, string> s_lastTopic = new Dictionary<ZDOID, string>();
        private struct Reply { public Villager V; public string Text; public float At; }
        private static readonly List<Reply> s_replies = new List<Reply>();
        private static float s_talkAt, s_tagAt;
        public static int Talks, Greetings;

        internal static void ResetWorld() { s_nextTalk.Clear(); s_greeted.Clear(); s_playerGreetedAt.Clear(); s_lastTopic.Clear(); s_replies.Clear(); Speech.LastSaid.Clear(); }

        internal static void Tick()
        {
            for (int i = s_replies.Count - 1; i >= 0; i--)
            {
                if (Time.time < s_replies[i].At) continue;
                Reply r = s_replies[i];
                s_replies.RemoveAt(i);
                if (r.V != null && r.V.IsValid && !r.V.IsDown) Speech.Say(r.V, r.Text);
            }
            if (Time.time >= s_tagAt) { s_tagAt = Time.time + 3f; NeedTags(); }
            if (Time.time < s_talkAt) return;
            s_talkAt = Time.time + 2f;
            if (!VillagerConfig.Chatter.Value && !VillagerConfig.Greetings.Value) return;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid || !v.IsRunHere || v.CurrentMode == Villager.Mode.Wild || v.IsDown || v.InCombat) continue;
                if (Routine.PhaseOf(v) == Routine.Phase.Sleep && v.CurrentMode == Villager.Mode.Work) continue;
                try
                {
                    if (VillagerConfig.Greetings.Value) Greet(v);
                    if (VillagerConfig.Chatter.Value) Talk(v);
                }
                catch (System.Exception e) { VLog.Once("chatter", "A villager couldn't chat: " + e.Message); }
            }
        }

        // ---------- greetings ----------

        private static readonly string[] Hails = { "Hail, {0}!", "Good to see you, {0}.", "{0}! Well met.", "Ah, {0}. Fair winds?", "Look who it is: {0}!" };
        private static readonly string[] Homes = { "Welcome home, {0}!", "Back safe, {0}? Good.", "{0}! The fire's warm, if you want it." };

        private static void Greet(Villager v)
        {
            if (v.CurrentMode != Villager.Mode.Work && v.CurrentMode != Villager.Mode.Wait) return;
            foreach (Player p in Player.GetAllPlayers())
            {
                if (p == null || p.IsDead() || Vector3.Distance(p.transform.position, v.transform.position) > 6f) continue;
                long key = ((long)v.Zdo.m_uid.ID << 32) ^ p.GetPlayerID();
                if (s_greeted.TryGetValue(key, out float next) && Time.time < next) continue;
                if (s_playerGreetedAt.TryGetValue(p.GetPlayerID(), out float lastHi) && Time.time - lastHi < 20f) continue; // a crowd doesn't all speak at once
                s_playerGreetedAt[p.GetPlayerID()] = Time.time;
                s_greeted[key] = Time.time + Mathf.Max(1f, VillagerConfig.GreetMinutes.Value) * 60f;
                if (s_greeted.Count > 5000) s_greeted.Clear();
                bool home = v.IsMine(p) && v.HasHome && Vector3.Distance(p.transform.position, v.HomePos) < v.Radius;
                string[] lines = home ? Homes : Hails;
                Speech.Say(v, string.Format(lines[Random.Range(0, lines.Length)], p.GetPlayerName()));
                Emotes.Play(v, "wave|thumbsup");
                Greetings++;
                return;
            }
        }

        // ---------- talk in pairs ----------

        private static void Talk(Villager v)
        {
            if (v.CurrentMode != Villager.Mode.Work || !v.HasHome) return;
            ZDOID me = v.Zdo.m_uid;
            if (s_nextTalk.TryGetValue(me, out float next) && Time.time < next) return;
            Villager other = Villager.Instances.Where(o => o && o != v && o.IsValid && o.CurrentMode == Villager.Mode.Work && o.HasHome
                    && Vector3.Distance(o.HomePos, v.HomePos) < 1f && !o.IsDown && !o.InCombat
                    && Vector3.Distance(o.transform.position, v.transform.position) < 4f
                    && !(Routine.PhaseOf(o) == Routine.Phase.Sleep)
                    && !(s_nextTalk.TryGetValue(o.Zdo.m_uid, out float on) && Time.time < on))
                .OrderBy(o => Vector3.Distance(o.transform.position, v.transform.position)).FirstOrDefault();
            if (other == null) return;
            float gap = Mathf.Max(30f, VillagerConfig.ChatterSeconds.Value);
            s_nextTalk[me] = Time.time + gap * Random.Range(0.8f, 1.3f);
            s_nextTalk[other.Zdo.m_uid] = Time.time + gap * Random.Range(0.8f, 1.3f);
            if (RaidAlarm.On(v.Center, v.Radius)) return;

            SettlementBanner b = SettlementBanner.FindAtHome(v.HomePos);
            if (b == null) return;
            List<Saga.Entry> news = Saga.Recent(b, 2);
            s_lastTopic.TryGetValue(me, out string last);
            List<Saga.Entry> fresh = news.Where(e => e.Text != last).ToList();
            if (fresh.Count == 0) return; // nothing new to talk about
            Saga.Entry topic = fresh[Mathf.Min(fresh.Count - 1, Random.Range(Mathf.Max(0, fresh.Count - 3), fresh.Count))];
            if (!Lines(topic.Text, v, other, out string say, out string answer)) return;
            s_lastTopic[me] = topic.Text;
            s_lastTopic[other.Zdo.m_uid] = topic.Text;
            Speech.Say(v, say);
            Bonds.Shared(v, other, Bonds.Event.Talk); // 0.125.0
            s_replies.Add(new Reply { V = other, Text = answer, At = Time.time + 3.5f });
            Talks++;
        }

        /// <summary>A line about a saga entry and an answer to it.</summary>
        private static bool Lines(string e, Villager a, Villager b, out string say, out string answer)
        {
            say = answer = null;
            int i;
            string boss = Saga.BossOf(e);
            if (boss != null)
            {
                say = Pick($"They say {boss} is dead!", $"Did you hear? {boss} has fallen!", $"{boss}, slain. I'll believe it when I see the trophy.");
                answer = Pick("Then the world's a little safer. Skål to that.", "About time, too.", "Whoever did it, I owe them a drink.");
            }
            else if ((i = e.IndexOf(" fell", System.StringComparison.Ordinal)) > 0)
            {
                string who = e.Substring(0, i);
                if (who == a.FullName || who == a.VName) return false;
                if (who == b.FullName || who == b.VName)
                {
                    say = Pick($"Glad to see you on your feet again, {b.VName}.", $"You gave us a fright back there, {b.VName}.");
                    answer = Pick("Takes more than that to keep me down.", "Don't remind me. Everything still aches.");
                }
                else
                {
                    string to = e.Length > i + 9 && e.Substring(i).StartsWith(" fell to ") ? e.Substring(i + 9) : null;
                    say = to != null ? Pick($"Did you see {who} go down? {to}, of all things.", $"I keep thinking about {who} and that {to}.")
                                     : Pick($"I still can't believe what happened to {who}.", $"Poor {who}.");
                    answer = Pick("They'll be back. They always come back. Still hurts, though.", "We'll raise a cup for them tonight.", "Odin keep them.");
                }
            }
            else if (e.StartsWith("A raid"))
            {
                say = Pick("That raid... I didn't sleep a wink after.", "I can still hear them at the walls.", "Did you see how many there were?");
                answer = Pick("We held. That's what matters.", "Next time we'll be readier.", "I counted. Then I stopped counting.");
            }
            else if ((i = e.IndexOf(" moved in", System.StringComparison.Ordinal)) > 0)
            {
                string who = e.Substring(0, i);
                if (who == a.VName || who == b.VName) return false;
                say = Pick($"Have you met {who}? Just moved in.", $"What do you make of {who}, the new one?");
                answer = Pick("Seems decent. Pulls their weight, I hope.", "Quiet sort. We'll see.", "Shared a meal with them. Good appetite.");
            }
            else if ((i = e.IndexOf(" became known as ", System.StringComparison.Ordinal)) > 0)
            {
                string who = e.Substring(0, i);
                int comma = e.IndexOf(',', i);
                string full = comma > 0 ? e.Substring(i + 17, comma - i - 17) : e.Substring(i + 17);
                if (who == a.VName) return false;
                say = who == b.VName ? Pick($"Should I call you {full} now?", $"Well, {full}! Fancy.") : Pick($"Folk are calling {who} \"{full}\" now.", $"Heard what they call {who} these days? {full}.");
                answer = who == b.VName ? Pick("Only if you buy the mead.", "I didn't ask for it. I don't mind it either.") : Pick("Earned it, too.", "Hah! It suits them.");
            }
            else if ((i = e.IndexOf(" reached level ", System.StringComparison.Ordinal)) > 0)
            {
                string who = e.Substring(0, i);
                if (who == a.FullName) return false;
                say = who == b.FullName ? Pick("You've come along, you know.", "I've seen you working. You're getting good.") : Pick($"{who} has really come along lately.", $"Seen {who} at work lately? Quick as anything.");
                answer = who == b.FullName ? Pick("Practice makes a Viking.", "Long days do that.") : Pick("Practice makes a Viking.", "Long days do that.");
            }
            else if (e.Contains("finished a quest"))
            {
                say = Pick("Someone finished one of the board's jobs.", "The quest board's a bit lighter today.");
                answer = Pick("Good. Maybe they'll put up something for us next.", "Coins in the chest, cheer in the hall.");
            }
            return say != null;
        }

        private static string Pick(params string[] s) => s[Random.Range(0, s.Length)];

        // ---------- needs over their heads (this game only) ----------

        private static void NeedTags()
        {
            if (!VillagerConfig.NeedTags.Value) return;
            Player p = Player.m_localPlayer;
            if (p == null) return;
            const float range = 12f;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid || v.CurrentMode != Villager.Mode.Work || v.IsDown) continue;
                if (Vector3.Distance(p.transform.position, v.transform.position) > range) continue;
                if (Speech.LastSaid.TryGetValue(v.GetInstanceID(), out float said) && Time.time - said < 6.5f) continue;
                bool hungry = v.m_food.IsHungry, bed = Needs.HasBed(v);
                if (!hungry && bed) continue;
                string tag = hungry && !bed ? "Hungry · No bed" : hungry ? "Hungry" : "No bed";
                Speech.Show(v, $"<color=#ffb75c><size=14>{tag}</size></color>", 3.6f, range);
            }
        }
    }
}
