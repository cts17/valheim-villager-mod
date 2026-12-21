using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Whom a monster is after, on every game, and taunts that hold.
    ///
    /// - The game runs a monster's mind only on the game that owns it, and tells the other games no more than "it has a
    ///   target". So a villager on your game couldn't tell "the troll is after me" from "after you" when a friend's game or
    ///   the server ran the troll. Now the owning game writes the monster's target into its saved data whenever it changes,
    ///   and TargetOf reads it from there on the other games.
    /// - Every 2 s (6 s with no player near) a monster picks its nearest enemy again, which undid a tank's taunt almost at
    ///   once. A taunt now holds for a few seconds (Hold), as long as the tank is alive and close by.
    /// One patch on MonsterAI.UpdateTarget does both, on the game that runs the monster.
    /// </summary>
    internal static class EnemyTargets
    {
        private static readonly int K_User = "vlg_mt_u".GetStableHashCode();
        private static readonly int K_Id = "vlg_mt_i".GetStableHashCode();

        private class Taunt { public Character Tank; public float Until; }
        private static readonly Dictionary<MonsterAI, Taunt> s_taunts = new Dictionary<MonsterAI, Taunt>();
        private static readonly Dictionary<MonsterAI, Character> s_published = new Dictionary<MonsterAI, Character>();

        public static void Patch(Harmony h)
        {
            MethodInfo m = AccessTools.Method(typeof(MonsterAI), "UpdateTarget");
            if (m == null) { Plugin.Log.LogWarning("MonsterAI.UpdateTarget not found; taunts won't hold and other games' monsters' targets aren't shared"); return; }
            h.Patch(m, postfix: new HarmonyMethod(typeof(EnemyTargets), nameof(Postfix)));
        }

        internal static void ResetWorld()
        {
            s_taunts.Clear();
            s_published.Clear();
        }

        /// <summary>On the game that runs the monster: it stays on this tank for this long (unless the tank falls or leaves).</summary>
        internal static void Hold(MonsterAI ai, Character tank, float seconds)
        {
            if (ai == null || tank == null) return;
            if (s_taunts.Count > 200) Prune();
            s_taunts[ai] = new Taunt { Tank = tank, Until = Time.time + seconds };
            ai.m_targetCreature = tank;
            ai.m_targetStatic = null;
        }

        private static void Postfix(MonsterAI __instance)
        {
            try
            {
                if (__instance == null) return;
                if (s_taunts.Count > 0 && s_taunts.TryGetValue(__instance, out Taunt t))
                {
                    Character me = __instance.m_character;
                    bool over = Time.time > t.Until || t.Tank == null || t.Tank.IsDead() || me == null || me.IsTamed()
                                || Vector3.Distance(me.transform.position, t.Tank.transform.position) > 15f
                                || (t.Tank.GetComponent<Villager>() is Villager v && v.IsDown);
                    if (over) s_taunts.Remove(__instance);
                    else if (__instance.m_targetCreature != t.Tank) { __instance.m_targetCreature = t.Tank; __instance.m_targetStatic = null; }
                }
                Publish(__instance);
            }
            catch { }
        }

        /// <summary>Writes the monster's target into its saved data when it changes (only the owning game gets here).</summary>
        private static void Publish(MonsterAI ai)
        {
            Character tgt = ai.m_targetCreature;
            if (tgt != null && !tgt) tgt = null;
            if (s_published.TryGetValue(ai, out Character was) && was == tgt) return;
            ZNetView nv = ai.m_nview;
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            if (s_published.Count > 500) Prune();
            s_published[ai] = tgt;
            ZNetView tv = tgt != null ? tgt.GetComponent<ZNetView>() : null;
            ZDOID id = tv != null && tv.IsValid() ? tv.GetZDO().m_uid : ZDOID.None;
            ZDO z = nv.GetZDO();
            if (z.GetLong(K_User, 0L) == id.UserID && z.GetInt(K_Id, 0) == (int)id.ID) return;
            z.Set(K_User, id.UserID);
            z.Set(K_Id, (int)id.ID);
        }

        private static void Prune()
        {
            var dead = new List<MonsterAI>();
            foreach (MonsterAI k in s_published.Keys) if (k == null) dead.Add(k);
            foreach (MonsterAI k in dead) s_published.Remove(k);
            dead.Clear();
            foreach (KeyValuePair<MonsterAI, Taunt> kv in s_taunts) if (kv.Key == null || Time.time > kv.Value.Until) dead.Add(kv.Key);
            foreach (MonsterAI k in dead) s_taunts.Remove(k);
        }

        /// <summary>
        /// Whom this creature is after: from its mind on the game that runs it, otherwise from what that game wrote down.
        /// Null when it's after nobody, or it isn't loaded here.
        /// </summary>
        internal static Character TargetOf(Character c)
        {
            if (c == null) return null;
            BaseAI ai = c.GetBaseAI();
            if (ai == null) return null;
            ZNetView nv = c.m_nview;
            if (nv == null || !nv.IsValid() || nv.IsOwner()) return ai.GetTargetCreature();
            if (!(ai is MonsterAI)) return null;
            ZDO z = nv.GetZDO();
            long user = z.GetLong(K_User, 0L);
            int num = z.GetInt(K_Id, 0);
            if (user == 0L && num == 0) return null;
            if (ZNetScene.instance == null) return null;
            GameObject go = ZNetScene.instance.FindInstance(new ZDOID(user, (uint)num));
            Character t = go != null ? go.GetComponent<Character>() : null;
            return t != null && !t.IsDead() ? t : null;
        }
    }
}
