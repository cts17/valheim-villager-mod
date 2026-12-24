using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager says a line: the game's own floating NPC text over their head, shown on every game whose player
    /// is within IdleSpeechRange. Sent from the game that runs the villager to every game.
    /// </summary>
    internal static class Speech
    {
        internal const string SayRpc = "VLG_Say";

        private static MethodInfo s_npcText;
        private static bool s_looked;

        /// <summary>From the game that runs the villager: everyone near enough sees the line.</summary>
        internal static void Say(Villager v, string text)
        {
            if (v == null || !v.IsValid || string.IsNullOrEmpty(text)) return;
            Reserve(v.transform.position, LineBook.Seconds(text));
            v.m_nview.InvokeRPC(ZNetView.Everybody, SayRpc, text);
        }

        // ---------- one voice at a time ----------

        private struct Voice { public Vector3 At; public float Until; }
        private static readonly System.Collections.Generic.List<Voice> s_voices = new System.Collections.Generic.List<Voice>();

        /// <summary>Someone will be talking here for this long (a talk of several lines keeps its place).</summary>
        internal static void Reserve(Vector3 at, float seconds)
        {
            s_voices.RemoveAll(x => Time.time >= x.Until);
            s_voices.Add(new Voice { At = at, Until = Time.time + seconds });
            Hearing(at, seconds);
        }

        // ---------- how often each player hears chatter ----------

        private static readonly ChatterClock s_clock = new ChatterClock();
        private static readonly System.Collections.Generic.Dictionary<long, Vector3> s_players = new System.Collections.Generic.Dictionary<long, Vector3>();

        private static void Hearing(Vector3 at, float seconds)
        {
            float range = VillagerConfig.IdleSpeechRange.Value;
            Players.Where(s_players);
            foreach (System.Collections.Generic.KeyValuePair<long, Vector3> p in s_players)
                if ((p.Value - at).sqrMagnitude <= range * range) s_clock.Hears(p.Key, Time.time + seconds);
        }

        /// <summary>
        /// Chatter may start here: nobody is talking within earshot, and every player who would hear it has had their
        /// quiet since the last words (ChatterGapSettlement in a settlement, ChatterGapAway elsewhere). Answers to a
        /// player, replies within a talk, calls for help and news that needs you don't ask.
        /// </summary>
        internal static bool MayChat(Vector3 at, float range = 10f)
        {
            if (!Quiet(at, range)) return false;
            float hear = VillagerConfig.IdleSpeechRange.Value;
            Players.Where(s_players);
            foreach (System.Collections.Generic.KeyValuePair<long, Vector3> p in s_players)
            {
                if ((p.Value - at).sqrMagnitude > hear * hear) continue;
                float gap = SettlementBanner.FindCovering(p.Value) != null ? VillagerConfig.ChatterGapSettlement.Value : VillagerConfig.ChatterGapAway.Value;
                if (!s_clock.May(p.Key, Time.time, gap)) return false;
            }
            return true;
        }

        /// <summary>Says it if chatter may start here, else lets it go.</summary>
        internal static void Chat(Villager v, string text)
        {
            if (v != null && v.IsValid && MayChat(v.transform.position)) Say(v, text);
        }

        /// <summary>
        /// Nobody run on this game is talking within earshot, so a remark that can wait may be made now. Things that
        /// matter (a call for the guards, an answer) are said without asking.
        /// </summary>
        internal static bool Quiet(Vector3 at, float range = 10f)
        {
            foreach (Voice x in s_voices)
                if (Time.time < x.Until && (x.At - at).sqrMagnitude < range * range) return false;
            return true;
        }

        internal static void ResetWorld() { s_voices.Clear(); s_clock.Clear(); SaidUntil.Clear(); }

        /// <summary>Until when each villager's last line shows on this game (so the needs tag waits its turn).</summary>
        internal static readonly System.Collections.Generic.Dictionary<int, float> SaidUntil = new System.Collections.Generic.Dictionary<int, float>();

        /// <summary>The RPC: shows the line here if this game's player is near.</summary>
        internal static void RPC_Say(Villager v, string text)
        {
            if (v == null) return;
            Hearing(v.transform.position, LineBook.Seconds(text)); // said by a villager another game runs: it counts here too
            Player p = Player.m_localPlayer;
            if (p == null || global::Chat.instance == null) return;
            float range = VillagerConfig.IdleSpeechRange.Value;
            if (Vector3.Distance(p.transform.position, v.transform.position) > range) return;
            float seconds = LineBook.Seconds(text); // long enough to read it
            SaidUntil[v.GetInstanceID()] = Time.time + seconds;
            Show(v, text, seconds, range);
        }

        /// <summary>Shows text over a villager on this game only (the game's floating NPC text: one at a time each).</summary>
        internal static void Show(Villager v, string text, float seconds, float range) => Show(v.gameObject, text, seconds, range);

        internal static void Show(GameObject over, string text, float seconds, float range)
        {
            try
            {
                if (!s_looked)
                {
                    s_looked = true;
                    s_npcText = AccessTools.Method(typeof(global::Chat), "SetNpcText");
                    if (s_npcText == null) Plugin.Log.LogWarning("Chat.SetNpcText not found; villagers can't say why they're idle");
                }
                if (s_npcText == null || s_npcText.GetParameters().Length != 7) return;
                s_npcText.Invoke(global::Chat.instance, new object[] { over, Vector3.up * 2.1f, range, seconds, "", text, false });
            }
            catch (Exception e) { Plugin.Log.LogWarning($"A villager couldn't speak: {e.Message}"); }
        }
    }
}
