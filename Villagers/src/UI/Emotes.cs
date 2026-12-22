using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager plays one of the player body's emotes (toast, cheer, laugh, flex, challenge, thumbs up), seen on
    /// every game near enough. The game plays a player's emote on each game from the player's saved data; villagers
    /// aren't players, so the game that runs them sends it to everyone and each plays it on its own copy. An emote the
    /// body doesn't know is skipped.
    ///
    /// As with a player's, an emote ends when they walk off (they slid about still waving before), and none starts while
    /// they sit, lie, swim or swing. One that goes on by itself (dancing, kneeling) is let go after EmoteRules.HoldSeconds,
    /// or after the time sent with it ("dance|@15").
    /// </summary>
    internal static class Emotes
    {
        internal const string Rpc = "VLG_Emote";
        private static Dictionary<string, AnimatorControllerParameterType> s_params;
        private static readonly int s_tag = Animator.StringToHash("emote"); // the game's tag on every emote state

        private class Playing { public Villager V; public Animator A; public string Name; public bool Holds; public Vector3 From; public float Started, Until; }
        private static readonly List<Playing> s_playing = new List<Playing>();

        internal static void ResetWorld() => s_playing.Clear();

        /// <summary>On the game that runs the villager. "wave|thumbsup": the first one the body knows.</summary>
        internal static void Play(Villager v, string emote)
        {
            if (v == null || !v.IsValid || string.IsNullOrEmpty(emote)) return;
            v.m_nview.InvokeRPC(ZNetView.Everybody, Rpc, emote);
        }

        /// <summary>The same, held for this long if it is one that goes on by itself.</summary>
        internal static void Play(Villager v, string emote, float seconds)
        {
            if (!string.IsNullOrEmpty(emote)) Play(v, emote + "|@" + Mathf.RoundToInt(seconds));
        }

        internal static void RPC_Play(Villager v, string emote)
        {
            try
            {
                if (v == null || v.m_humanoid == null) return;
                if (emote == "stop") { End(v); return; }
                Player p = Player.m_localPlayer;
                if (p == null || Vector3.Distance(p.transform.position, v.transform.position) > 60f) return;
                Animator a = v.m_humanoid.m_animator;
                if (a == null || a.runtimeAnimatorController == null) return;
                if (s_params == null)
                {
                    s_params = new Dictionary<string, AnimatorControllerParameterType>();
                    foreach (AnimatorControllerParameter par in a.parameters) s_params[par.name] = par.type;
                }
                if (On(a, "attach_chair") || On(a, "attach_bed") || v.m_humanoid.InAttack() || v.m_humanoid.IsSwimming()) return;
                string name = null;
                float hold = 0f;
                AnimatorControllerParameterType type = AnimatorControllerParameterType.Trigger;
                foreach (string e in emote.Split('|'))
                {
                    if (e.StartsWith("@")) { float.TryParse(e.Substring(1), out hold); continue; }
                    if (name != null || !s_params.TryGetValue("emote_" + e, out AnimatorControllerParameterType t)) continue;
                    name = e;
                    type = t;
                }
                if (name == null) return;
                bool holds = type == AnimatorControllerParameterType.Bool;
                if (!holds && type != AnimatorControllerParameterType.Trigger) return;
                End(v);
                // a stop nobody was there to take would end the new one the moment it starts (the game does this too)
                if (s_params.ContainsKey("emote_stop")) a.ResetTrigger("emote_stop");
                if (holds) a.SetBool("emote_" + name, true); else a.SetTrigger("emote_" + name);
                s_playing.Add(new Playing
                {
                    V = v, A = a, Name = "emote_" + name, Holds = holds, From = v.transform.position, Started = Time.time,
                    Until = Time.time + (hold > 0f ? hold : EmoteRules.HoldSeconds(name)),
                });
            }
            catch (System.Exception e) { VLog.Once("emote", "A villager's emote failed: " + e.Message); }
        }

        private static bool On(Animator a, string flag) =>
            s_params.TryGetValue(flag, out AnimatorControllerParameterType t) && t == AnimatorControllerParameterType.Bool && a.GetBool(flag);

        /// <summary>Ends whatever emote is going on (kneeling), on every game.</summary>
        internal static void Stop(Villager v) => Play(v, "stop");

        /// <summary>True while an emote goes on, on this game's copy.</summary>
        internal static bool Busy(Villager v)
        {
            for (int i = 0; i < s_playing.Count; i++) if (s_playing[i].V == v) return true;
            return false;
        }

        private static bool InEmote(Animator a) =>
            a.GetCurrentAnimatorStateInfo(0).tagHash == s_tag || (a.IsInTransition(0) && a.GetNextAnimatorStateInfo(0).tagHash == s_tag);

        private static void End(Villager v)
        {
            for (int i = s_playing.Count - 1; i >= 0; i--)
                if (s_playing[i].V == v) { End(s_playing[i]); s_playing.RemoveAt(i); }
        }

        private static void End(Playing x)
        {
            if (x.A == null) return;
            if (x.Holds) x.A.SetBool(x.Name, false);
            else x.A.ResetTrigger(x.Name); // not started yet: it won't now
            if (InEmote(x.A) && s_params != null && s_params.ContainsKey("emote_stop")) x.A.SetTrigger("emote_stop");
        }

        /// <summary>Every frame: lets go of emotes whose time is up or whose villager walked off, and forgets those that ended.</summary>
        internal static void Tick()
        {
            for (int i = s_playing.Count - 1; i >= 0; i--)
            {
                Playing x = s_playing[i];
                if (x.A == null || x.V == null) { s_playing.RemoveAt(i); continue; }
                if (Time.time >= x.Until || Geo.FlatLen(x.V.transform.position - x.From) > 0.5f)
                {
                    s_playing.RemoveAt(i);
                    End(x);
                }
                else if (!x.Holds && Time.time - x.Started > 1f && !InEmote(x.A)) s_playing.RemoveAt(i); // played through
            }
        }
    }
}
