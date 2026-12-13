using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.44.0: a villager says a line: the game's own floating NPC text over their head, shown on every game whose player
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
            v.m_nview.InvokeRPC(ZNetView.Everybody, SayRpc, text);
        }

        /// <summary>0.72.0: when each villager last said something on this game (so the needs tag waits its turn).</summary>
        internal static readonly System.Collections.Generic.Dictionary<int, float> LastSaid = new System.Collections.Generic.Dictionary<int, float>();

        /// <summary>The RPC: shows the line here if this game's player is near.</summary>
        internal static void RPC_Say(Villager v, string text)
        {
            Player p = Player.m_localPlayer;
            if (v == null || p == null || Chat.instance == null) return;
            float range = VillagerConfig.IdleSpeechRange.Value;
            if (Vector3.Distance(p.transform.position, v.transform.position) > range) return;
            LastSaid[v.GetInstanceID()] = Time.time;
            Show(v, text, 6f, range);
        }

        /// <summary>0.72.0: shows text over a villager on this game only (the game's floating NPC text: one at a time each).</summary>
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
