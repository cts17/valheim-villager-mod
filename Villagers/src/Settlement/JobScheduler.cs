using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Which job a villager does now: the one of their shift (Villager.Shifts), or, when that has had nothing to do for 10 s,
    /// the one they help with. They help for at least JobHoldSeconds and look in on their own work again after a minute, or
    /// sooner when there's nothing to help with. In Seasons' winter a farmer helps all day.
    /// Runs on the villager's runner; the job it picked is saved so every player's hover text shows it.
    /// </summary>
    internal class JobScheduler
    {
        internal static readonly int K_Active = "vlg_active".GetStableHashCode();

        private readonly Villager V;
        private Villager.JobType m_current;
        private bool m_started;
        private float m_since;
        private float m_nextPick;
        private readonly Dictionary<Villager.JobType, float> m_rest = new Dictionary<Villager.JobType, float>();
        private string m_why = "";
        public int Switches;

        public JobScheduler(Villager v) { V = v; }

        /// <summary>Jobs a villager can help with (ones that make things).</summary>
        public static readonly Villager.JobType[] Extras = System.Array.ConvertAll(ShiftRules.Makers, j => (Villager.JobType)j);

        public void Reset() { m_started = false; m_nextPick = 0f; m_rest.Clear(); }

        public Villager.JobType Choose()
        {
            Villager.JobType own = V.DutyJob;
            int helping = V.HelpNow;
            // a load from a work camp comes in first, and that's their own job's
            Villager.JobType? help = helping >= 0 && !Expedition.MidTrip(V) ? (Villager.JobType)helping : (Villager.JobType?)null;
            if (!m_started || (m_current != own && m_current != help))
            {
                m_started = true;
                return SwitchTo(own, "the job of this shift");
            }
            if (help == null || Time.time < m_nextPick) return m_current;
            m_nextPick = Time.time + Perf.Wait(5f);

            bool idle = V.IdleSince >= 0f && Time.time - V.IdleSince > 10f;
            if (idle) m_rest[m_current] = Time.time + 60f;
            bool winter = own == Villager.JobType.Farmer && Seasons.Winter;
            if (m_current == own)
                return (winter || idle) && !Resting(help.Value)
                    ? SwitchTo(help.Value, winter ? "winter: nothing to farm" : $"{Villager.JobName(own)} had nothing to do", !winter)
                    : own;
            if (idle) return SwitchTo(own, $"nothing to help the {Villager.JobName(help.Value)} with", true);
            if (winter || Resting(own) || Time.time - m_since < VillagerConfig.JobHoldSeconds.Value) return m_current;
            return SwitchTo(own, "back to their own work");
        }

        private bool Resting(Villager.JobType j) => m_rest.TryGetValue(j, out float until) && Time.time < until;

        private Villager.JobType SwitchTo(Villager.JobType j, string why, bool idle = false)
        {
            // a cook doesn't walk away from food on the fire. Waiting for it isn't having nothing to do; when it's time for
            // another job, nothing more goes on.
            if (m_current == Villager.JobType.Cook && j != m_current && CookJob.HasFoodOn(V))
            {
                if (!idle) V.AtTheFire.LastOnes();
                return m_current;
            }
            m_current = j;
            m_since = Time.time;
            m_why = why;
            V.IdleSince = -1f;
            Switches++;
            Save();
            return j;
        }

        private void Save()
        {
            if (V.IsRunHere && V.Zdo.GetInt(K_Active, -1) != (int)m_current) V.Zdo.Set(K_Active, (int)m_current);
        }

        public string Describe()
        {
            string own = $"{Villager.JobName(V.DutyJob)}{(m_current == V.DutyJob ? " <- now" : "")}{(Resting(V.DutyJob) ? " (nothing to do)" : "")}";
            int help = V.HelpNow;
            if (help < 0) return $"{own}; {V.ShiftText()}";
            var h = (Villager.JobType)help;
            return $"{own}, helps with {Villager.JobName(h)}{(m_current == h ? " <- now" : "")}{(Resting(h) ? " (nothing to do)" : "")}; last switch: {m_why}; switches {Switches}";
        }
    }
}
