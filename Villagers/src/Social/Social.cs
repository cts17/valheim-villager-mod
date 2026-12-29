using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager's attention, on the game that runs them: whom they have stopped for (a talk, a greeting, a look at
    /// you), and what the chatter remembers about them. While held, the brain leaves the everyday layers paused (Brain.Tick),
    /// so they stand and look at each other instead of talking over their shoulder; a fight, a danger, hunger or an order
    /// takes over at once as before.
    /// </summary>
    internal class Social
    {
        private readonly Villager V;
        public Social(Villager v)
        {
            V = v;
            NextLook = Time.time + Random.Range(0f, 2f);
            NextRemark = Time.time + Random.Range(20f, 90f);
            NextFidget = Time.time + Random.Range(5f, 30f);
        }

        // ---------- held ----------

        private float m_until, m_stopAt;
        private Transform m_at;

        public bool Held => Time.time < m_until || Stopped;

        /// <summary>Stop and look at someone for this long.</summary>
        public void Hold(float seconds, Transform at)
        {
            if (!VillagerConfig.SocialPause.Value) return;
            if (!Held) m_stopAt = 0f;
            m_until = Mathf.Max(m_until, Time.time + seconds);
            m_at = at;
        }

        public void Release() { m_until = 0f; m_at = null; m_stoppedUntil = Mathf.Min(m_stoppedUntil, Time.time); }

        // ---------- stopped for a player who comes up to them (Approach) ----------

        private float m_stoppedUntil = -1000f, m_stoppedAt = -1000f, m_enemyAt;
        private long m_stoppedFor;
        private readonly Dictionary<long, ApproachRules.Met> m_met = new Dictionary<long, ApproachRules.Met>();

        public bool Stopped => Time.time < m_stoppedUntil;
        public float StoppedUntil => m_stoppedUntil;

        internal ApproachRules.Met MetWith(long player)
        {
            if (!m_met.TryGetValue(player, out ApproachRules.Met m)) m_met[player] = m = new ApproachRules.Met();
            return m;
        }

        internal void Forget(long player) { if (m_met.Count > 0) m_met.Remove(player); }

        /// <summary>Stop where they are and look at this player.</summary>
        public void StopFor(float seconds, long player)
        {
            if (!Stopped) { m_stoppedAt = Time.time; m_stopAt = 0f; }
            m_stoppedUntil = Mathf.Max(m_stoppedUntil, Time.time + seconds);
            m_stoppedFor = player;
        }

        /// <summary>A player looks at them: one who has stopped stays a little longer, up to 'most' seconds in all.</summary>
        public void Watched(float seconds, float most, long player)
        {
            if (!Stopped) return;
            m_stoppedUntil = ApproachRules.Stay(m_stoppedUntil, m_stoppedAt, most, Time.time, seconds);
            m_stoppedFor = player;
        }

        /// <summary>
        /// From the brain: this layer stands still meanwhile. A talk or a greeting pauses the everyday ones and an order that
        /// can wait; a player coming up to them also pauses fetching food, a watch, and a wanderer's strolling.
        /// </summary>
        public bool Pauses(BrainLayer layer)
        {
            if (!Held) return false;
            if (layer is RoutineLayer || layer is WorkLayer || layer is IdleLayer) return true;
            if (layer is OrdersLayer) return (Stopped && V.PackReady && Approach.OrderCanWait(V)) || (Time.time < m_until && OrdersCanWait());
            return Stopped && layer is NeedsLayer;
        }

        /// <summary>
        /// The game's own AI is what looks out for enemies in a wanderer (and in everyone with SmartCombat off), and it doesn't
        /// run while they stand here: looked for twice a second instead. True when there is one, and they're after it.
        /// </summary>
        private bool Danger()
        {
            if (V.CurrentMode != Villager.Mode.Wild && VillagerConfig.SmartCombat.Value) return false;
            if (Time.time < m_enemyAt) return false;
            m_enemyAt = Time.time + 0.5f;
            Character enemy = V.m_ai.FindEnemy();
            if (enemy == null) return false;
            Release();
            V.m_ai.m_targetCreature = enemy;
            V.m_ai.SetAlerted(true);
            return true;
        }

        /// <summary>From the brain, in place of the everyday layer it pauses.</summary>
        public void Tick()
        {
            if (Stopped && Danger()) return;
            if (V.m_pose.Active) { V.m_pose.Keep(); return; } // seated: stays seated, facing the way the chair does
            if (Time.time >= m_stopAt) { m_stopAt = Time.time + 0.5f; V.StopMoving(); }
            if (Stopped && Approach.Where(m_stoppedFor, out Vector3 them)) V.TurnTo(them);
            else if (m_at != null) V.TurnTo(m_at.position);
        }

        /// <summary>An order that can wait a moment: standing guard, waiting, or with you while you stand still.</summary>
        public bool OrdersCanWait()
        {
            if (!VillagerConfig.SmartCombat.Value) return false; // the game's own AI looks out for enemies then, and it runs with the orders
            if (!V.PackReady || V.KitBusy || Orders.GatherActive(V, out _)) return false;
            if (V.CurrentMode != Villager.Mode.Follow) return true;
            Player p = V.FindOwnerPlayer();
            if (p == null || p.IsAttached()) return false;
            return Vector3.Distance(p.transform.position, V.transform.position) < Formation.Keep + 6f && Geo.FlatLen(p.GetVelocity()) < 0.5f;
        }

        // ---------- what the chatter remembers ----------

        internal float NextLook, NextRemark, NextFidget, NextTalk, NextPassing, NextGlance, NextWorked, GestureUntil;
        internal float StoodSince = -1f;
        internal float FightFrom = -1f, FoughtAt;
        internal int Phase = -1;      // Routine.Phase, -1 not known yet
        internal string Biome;        // null: not known yet
        internal bool Night, NightKnown;
        internal string LastTopic;    // the saga line they last talked about

        // ---------- how they are ----------

        public static bool Usable(Villager v) => v != null && v.IsValid && !v.IsChild && !v.IsDown && v.m_humanoid != null && !v.m_humanoid.IsDead();

        /// <summary>On their feet and still: a gesture won't look wrong.</summary>
        public static bool Standing(Villager v)
        {
            Humanoid h = v.m_humanoid;
            return !v.m_pose.Active && Still(v) && h.IsOnGround() && !h.InAttack() && !h.IsSwimming();
        }

        public static bool Still(Villager v) => Geo.FlatLen(v.m_humanoid.GetVelocity()) < 0.4f;

        private static readonly int K_Routine = "vlg_routine".GetStableHashCode();

        /// <summary>In bed, at a rite, playing for the Tavern, eating at the feast or at a gathering: not to be bothered.</summary>
        public static bool Occupied(Villager v)
        {
            if (v.m_pose.LyingDown) return true;
            if (v.CurrentMode != Villager.Mode.Work) return false;
            switch (v.Zdo.GetString(K_Routine, ""))
            {
                case "asleep": case "bed": case "rite": case "playing": case "feast": case "gathering": return true;
                default: return false;
            }
        }

        /// <summary>Has time to stop for someone: nothing to do, an evening, a break, on guard, waiting, or with you while you stand still.</summary>
        public static bool Free(Villager v)
        {
            if (v.InCombat || Occupied(v) || TripOrders.Leaving(v) || Time.time < v.HurryUntil || v.m_humanoid.InAttack()) return false;
            if (v.CurrentMode == Villager.Mode.Wait || v.CurrentMode == Villager.Mode.Follow) return v.m_social.OrdersCanWait();
            if (v.CurrentMode != Villager.Mode.Work) return false;
            if (v.OnDuty(Villager.JobType.Guard)) return v.m_social.OrdersCanWait();
            string status = v.Status ?? "";
            if (Routine.PhaseOf(v) == Routine.Phase.Evening) return !Sparring(status);
            return v.IdleSince >= 0f || status.StartsWith("taking ", System.StringComparison.Ordinal);
        }

        private static bool Sparring(string status) =>
            status.StartsWith("evening: sparring", System.StringComparison.Ordinal) || status.StartsWith("evening: practising", System.StringComparison.Ordinal);

        /// <summary>A player close enough to read what's said. Without one, nobody bothers with words and gestures.</summary>
        public static bool Heard(Vector3 at) => Players.AnyWithin(at, 25f);

        /// <summary>A gesture, if they are standing about and not in the middle of another.</summary>
        public static bool Gesture(Villager v, string emote, bool over = false)
        {
            if (string.IsNullOrEmpty(emote) || !Usable(v) || !Standing(v)) return false;
            if (!over && Time.time < v.m_social.GestureUntil) return false;
            v.m_social.GestureUntil = Time.time + 3f;
            Emotes.Play(v, emote);
            return true;
        }

        // ---------- facts, for picking what to say (see LineBook) ----------

        /// <summary>The weather, the hour and the place.</summary>
        public static HashSet<string> Facts(Villager v)
        {
            var f = new HashSet<string>();
            Vector3 at = v.transform.position;
            float day = Routine.DayFraction();
            if (day < 0.22f || day >= 0.8f) f.Add("night");
            else if (day >= 0.68f) f.Add("evening");
            else { f.Add("day"); if (day < 0.38f) f.Add("morning"); }
            string sky = Sky();
            if (sky.Length > 0) f.Add(sky);
            f.Add("biome:" + BiomeAt(at));
            if (BardMusic.PlayingNear(at, 20f) != null) f.Add("bard");
            if (v.CurrentMode == Villager.Mode.Follow) f.Add("road");
            else if (Collector.Is(v)) f.Add("collector");
            else if (v.IsResident) f.Add("resident");
            else if (v.CurrentMode == Villager.Mode.Wild) f.Add("wild");
            else if (v.CurrentMode == Villager.Mode.Work && v.HasHome)
            {
                f.Add("home");
                int tier = Tiers.Of(v);
                if (Tiers.On && tier == Tiers.Camp) f.Add("camp");
                if (Tiers.On && tier >= Tiers.Village) f.Add("town");
                RoleSign here = RoleSign.Owning(at);
                if (here != null && here.CurrentRole == RoleSign.Role.Tavern) f.Add("tavern");
            }
            About(v, "a:", f);
            return f;
        }

        /// <summary>One person: their traits, job and how they're doing, as "a:grumpy", "b:job:cook", "a:hungry".</summary>
        public static void About(Villager v, string who, HashSet<string> f)
        {
            foreach (Traits.T t in Traits.Of(v)) f.Add(who + t.ToString().ToLowerInvariant());
            if (v.m_humanoid.GetHealthPercentage() < 0.5f) f.Add(who + "hurt");
            if (v.CurrentMode == Villager.Mode.Wild) return;
            Families.Facts(v, who, f);
            if (v.IsRunHere && v.m_food.IsHungry) f.Add(who + "hungry");
            if (v.CurrentMode != Villager.Mode.Work) return;
            Villager.JobType j = v.DutyJob;
            f.Add(who + "job:" + j.ToString().ToLowerInvariant());
            if (!Needs.On) return;
            if (!Needs.HasBed(v)) f.Add(who + "nobed");
            float happy = Needs.Happiness(v);
            if (happy >= 75f) f.Add(who + "happy");
            else if (happy < 35f) f.Add(who + "unhappy");
            foreach (Mood.Entry e in Mood.Of(v)) if (e.Key == Mood.Grief || e.Key == Mood.Missed || Mood.IsKinGrief(e)) f.Add(who + "grieving");
        }

        /// <summary>"rain", "storm", "snow", "clear", or "" for anything else.</summary>
        public static string Sky()
        {
            try
            {
                EnvSetup env = EnvMan.instance != null ? EnvMan.instance.GetCurrentEnvironment() : null;
                if (env == null) return "";
                string n = (env.m_name ?? "").ToLowerInvariant();
                if (n.Contains("snow")) return "snow";
                if (n.Contains("thunder")) return "storm";
                if (env.m_isWet) return "rain";
                return n.Contains("clear") ? "clear" : "";
            }
            catch { return ""; }
        }

        public static string BiomeAt(Vector3 at) => Heightmap.FindBiome(at).ToString().ToLowerInvariant();
    }
}
