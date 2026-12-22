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

        internal static void ResetWorld() { s_voices.Clear(); SaidUntil.Clear(); }

        /// <summary>Until when each villager's last line shows on this game (so the needs tag waits its turn).</summary>
        internal static readonly System.Collections.Generic.Dictionary<int, float> SaidUntil = new System.Collections.Generic.Dictionary<int, float>();

        /// <summary>The RPC: shows the line here if this game's player is near.</summary>
        internal static void RPC_Say(Villager v, string text)
        {
            Player p = Player.m_localPlayer;
            if (v == null || p == null || Chat.instance == null) return;
            float range = VillagerConfig.IdleSpeechRange.Value;
            if (Vector3.Distance(p.transform.position, v.transform.position) > range) return;
            float seconds = LineBook.Seconds(text); // long enough to read it
            SaidUntil[v.GetInstanceID()] = Time.time + seconds;
            Show(v, text, seconds, range);
        }

        /// <summary>Shows text over a villager on this game only (the game's floating NPC text: one at a time each).</summary>
        internal static void Show(Villager v, string text, float seconds, float range)
        {
            try
            {
                if (!s_looked)
                {
                    s_looked = true;
                    s_npcText = AccessTools.Method(typeof(Chat), "SetNpcText");
                    if (s_npcText == null) Plugin.Log.LogWarning("Chat.SetNpcText not found; villagers can't say why they're idle");
                }
                if (s_npcText == null || s_npcText.GetParameters().Length != 7) return;
                s_npcText.Invoke(Chat.instance, new object[] { v.gameObject, Vector3.up * 2.1f, range, seconds, "", text, false });
            }
            catch (Exception e) { Plugin.Log.LogWarning($"A villager couldn't speak: {e.Message}"); }
        }
    }
}
