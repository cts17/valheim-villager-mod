using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.71.0: a villager plays one of the player body's emotes (toast, cheer, laugh, flex, challenge, thumbs up), seen on
    /// every game near enough. The game plays a player's emote on each game from the player's saved data; villagers
    /// aren't players, so the game that runs them sends it to everyone and each plays it on its own copy. An emote the
    /// body doesn't know is skipped; one that holds (rather than plays once) is let go after a few seconds.
    /// </summary>
    internal static class Emotes
    {
        internal const string Rpc = "VLG_Emote";
        private static Dictionary<string, AnimatorControllerParameterType> s_params;
        private struct Hold { public Animator A; public string Name; public float Until; }
        private static readonly List<Hold> s_holds = new List<Hold>();

        internal static void ResetWorld() => s_holds.Clear();

        /// <summary>On the game that runs the villager.</summary>
        internal static void Play(Villager v, string emote)
        {
            if (v == null || !v.IsValid || string.IsNullOrEmpty(emote)) return;
            v.m_nview.InvokeRPC(ZNetView.Everybody, Rpc, emote);
        }

        internal static void RPC_Play(Villager v, string emote)
        {
            try
            {
                Player p = Player.m_localPlayer;
                if (v == null || p == null || Vector3.Distance(p.transform.position, v.transform.position) > 60f) return;
                Animator a = v.m_humanoid.m_animator;
                if (a == null || a.runtimeAnimatorController == null) return;
                if (s_params == null)
                {
                    s_params = new Dictionary<string, AnimatorControllerParameterType>();
                    foreach (AnimatorControllerParameter par in a.parameters) s_params[par.name] = par.type;
                }
                // 0.72.0: "wave|thumbsup": the first one the body knows.
                string name = null;
                AnimatorControllerParameterType type = AnimatorControllerParameterType.Trigger;
                foreach (string e in emote.Split('|'))
                    if (s_params.TryGetValue("emote_" + e, out type)) { name = "emote_" + e; break; }
                if (name == null) return;
                if (type == AnimatorControllerParameterType.Trigger) a.SetTrigger(name);
                else if (type == AnimatorControllerParameterType.Bool)
                {
                    a.SetBool(name, true);
                    s_holds.Add(new Hold { A = a, Name = name, Until = Time.time + 3.5f });
                }
            }
            catch (System.Exception e) { VLog.Once("emote", "A villager's emote failed: " + e.Message); }
        }

        /// <summary>0.126.0: ends a looping emote (kneeling) on every game.</summary>
        internal static void Stop(Villager v) => Play(v, "stop");

        /// <summary>Every frame: lets go of held emotes whose time is up.</summary>
        internal static void Tick()
        {
            for (int i = s_holds.Count - 1; i >= 0; i--)
            {
                Hold h = s_holds[i];
                if (h.A != null && Time.time < h.Until) continue;
                s_holds.RemoveAt(i);
                if (h.A == null) continue;
                h.A.SetBool(h.Name, false);
                if (s_params != null && s_params.ContainsKey("emote_stop")) h.A.SetTrigger("emote_stop");
            }
        }
    }
}
