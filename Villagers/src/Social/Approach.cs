using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Villagers stop for a player who comes up to them, so there's time to talk to them. On the game that runs them, four
    /// times a second:
    ///
    /// - one who isn't hired stops as a player comes within WandererStopRange, and once more as they walk up;
    /// - a hired one stops as a player walks up to within StopRange, whatever they were on their way to.
    ///
    /// While you look at them from close by, or have their shop or panel open, they stay: your game tells theirs (the
    /// "attend" message). A fight, danger, helping someone up, sleep, a rite and an order you just gave come first; the brain's
    /// layers see to most of that (Social.Pauses). Companions out with you have their own rule for it (FollowRules).
    ///
    /// Wanderers also stroll now. The game moves a creature at the pace a player jogs unless it's told otherwise, so
    /// one who happened to be going your way ahead of you couldn't be caught up with without running (GameRules, Strolls).
    /// </summary>
    internal static class Approach
    {
        internal const string AttendRpc = "VLG_Attend";
        private const float LookMost = 10f, WildLookMost = 60f; // the longest a look keeps them

        private class Walker { public Vector3 Pos, Vel; public float At; }
        private static readonly Dictionary<long, Vector3> s_where = new Dictionary<long, Vector3>();
        private static readonly Dictionary<long, Walker> s_players = new Dictionary<long, Walker>();
        private static readonly List<long> s_gone = new List<long>();
        private static float s_nextAt, s_attendAt;

        internal static void ResetWorld() { s_where.Clear(); s_players.Clear(); s_nextAt = s_attendAt = 0f; }

        /// <summary>Where this player is, as of a moment ago.</summary>
        internal static bool Where(long player, out Vector3 pos) => s_where.TryGetValue(player, out pos);

        internal static void Tick()
        {
            Attending();
            float now = Time.time;
            if (now < s_nextAt) return;
            s_nextAt = now + 0.25f;
            Follow(now);
            if (s_players.Count == 0) return;
            for (int i = 0; i < Villager.Instances.Count; i++)
            {
                Villager v = Villager.Instances[i];
                if (v == null || !v.IsValid || !v.IsRunHere || v.IsChild) continue;
                try { Look(v, now); }
                catch (System.Exception e) { VLog.Once("approach", "A villager couldn't stop for a player: " + e.Message); }
            }
        }

        /// <summary>Where every player is and which way they're going. By position, so it does for players this game has no body for.</summary>
        private static void Follow(float now)
        {
            Players.Where(s_where);
            foreach (Player p in Player.GetAllPlayers())
                if (p && (p.IsDead() || PlayerDown.IsDown(p))) s_where.Remove(p.GetPlayerID());
            s_gone.Clear();
            foreach (long id in s_players.Keys) if (!s_where.ContainsKey(id)) s_gone.Add(id);
            foreach (long id in s_gone) s_players.Remove(id);
            foreach (KeyValuePair<long, Vector3> w in s_where)
            {
                if (!s_players.TryGetValue(w.Key, out Walker p)) { s_players[w.Key] = new Walker { Pos = w.Value, At = now }; continue; }
                float dt = now - p.At;
                if (dt < 0.1f) continue;
                Vector3 vel = (w.Value - p.Pos) / dt;
                p.Vel = vel.sqrMagnitude > 400f ? Vector3.zero : vel; // through a portal
                p.Pos = w.Value;
                p.At = now;
            }
        }

        private static void Look(Villager v, float now)
        {
            bool wild = v.CurrentMode == Villager.Mode.Wild;
            float close = VillagerConfig.StopRange.Value, far = wild ? VillagerConfig.WandererStopRange.Value : 0f;
            float seconds = wild ? VillagerConfig.WandererStopSeconds.Value : VillagerConfig.StopSeconds.Value;
            if (seconds <= 0f) return; // switched off
            Vector3 at = v.transform.position;
            int can = -1; // not asked yet
            foreach (KeyValuePair<long, Walker> kv in s_players)
            {
                Vector3 to = at - kv.Value.Pos;
                float away = to.magnitude;
                Social me = v.m_social;
                if (away > Mathf.Max(close, far) + ApproachRules.FarSlack)
                {
                    me.Forget(kv.Key);
                    continue;
                }
                if (can < 0) can = MayStop(v) && (wild || now >= me.StoppedUntil + ApproachRules.Gap) ? 1 : 0;
                ApproachRules.Met met = me.MetWith(kv.Key);
                Vector3 vel = kv.Value.Vel;
                vel.y = 0f;
                to.y = 0f;
                bool comes = ApproachRules.Comes(vel.magnitude, Vector3.Dot(vel.normalized, to.normalized));
                bool stop = wild && ApproachRules.Arrives(met, away, far, can == 1);
                stop |= ApproachRules.WalksUp(met, away, close, comes, can == 1, now);
                if (!stop) continue;
                me.StopFor(seconds, kv.Key);
                if (!wild) can = 0; // one stop at a time
            }
        }

        /// <summary>Nothing that matters more is going on.</summary>
        private static bool MayStop(Villager v)
        {
            if (!Social.Usable(v) || v.InCombat || Social.Occupied(v) || v.IsLeaving || Expedition.IsAway(v)) return false;
            if (v.m_humanoid.IsSwimming()) return false;
            if (v.CurrentMode == Villager.Mode.Wild) return true;
            if (!OrderCanWait(v)) return false;
            if (Time.time < v.HurryUntil && !Social.Still(v)) return false; // after its prey
            return !(v.HasHome && v.CurrentMode == Villager.Mode.Work && RaidAlarm.On(v.Center, v.Radius));
        }

        /// <summary>What they were told to do can wait a moment: not when they've been called over or sent for a new role's gear.</summary>
        internal static bool OrderCanWait(Villager v)
        {
            switch (v.CurrentMode)
            {
                case Villager.Mode.Wild: return !v.IsLeaving;
                case Villager.Mode.Work: return !v.KitBusy && !Orders.GatherActive(v, out _);
                case Villager.Mode.Follow: return v.InTown && !v.KitBusy && !Orders.GatherActive(v, out _); // on its own round your settlement
                default: return false; // waiting where you put them: they stay there anyway
            }
        }

        /// <summary>Calm and not hired: at a walk, not a jog. Not one visiting a settlement (on the way to your stone) or told to leave.</summary>
        internal static bool Strolls(Villager v) =>
            v.IsValid && v.CurrentMode == Villager.Mode.Wild && !v.IsChild && !v.IsDown && !v.InCombat && !v.IsLeaving && !Petition.Visiting(v);

        // ---------- looking at them, or with their window open ----------

        /// <summary>Your game: the villager you're looking at from close by, told to theirs twice a second.</summary>
        private static void Attending()
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || Time.time < s_attendAt) return;
            s_attendAt = Time.time + 0.5f;
            Villager v = Villager.FromHover(p);
            if (v != null) Attend(v, p, false);
        }

        private static float s_windowAt;

        /// <summary>Your game, from their shop or panel while it's open: they stay for as long as it is, if you're beside them.</summary>
        internal static void WindowOpen(Villager v, Player p)
        {
            if (p == null || Time.time < s_windowAt) return;
            s_windowAt = Time.time + 0.5f;
            if (v != null && v.IsValid && Vector3.Distance(p.transform.position, v.transform.position) < 8f) Attend(v, p, true);
        }

        private static void Attend(Villager v, Player p, bool window)
        {
            if (!v.IsValid || v.IsDown) return;
            v.m_nview.InvokeRPC(AttendRpc, p.GetPlayerID(), window);
        }

        /// <summary>On the game that runs them. A look only keeps one who has stopped; an open window stops them too.</summary>
        internal static void RPC_Attend(Villager v, long player, bool window)
        {
            if (!v.m_nview.IsOwner() || v.IsChild || !MayStop(v)) return;
            bool wild = v.CurrentMode == Villager.Mode.Wild;
            if ((wild ? VillagerConfig.WandererStopSeconds.Value : VillagerConfig.StopSeconds.Value) <= 0f) return;
            if (window) v.m_social.StopFor(1.2f, player);
            else v.m_social.Watched(1.2f, wild ? WildLookMost : LookMost, player);
        }
    }
}
