using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Apothecary: tends the hurt (HealerJob), walks out once a day to see what grows, lies and lurks nearby (Scouting),
    /// brews meads in the Apothecary (BrewerJob.Help), then trains those who live off the land (Training). At dusk they warn of a
    /// raid where there's no Priest to do it (Omens). Somebody hurt comes before all the rest.
    /// </summary>
    internal class ApothecaryJob : VillagerJob
    {
        public ApothecaryJob(Villager v) : base(v)
        {
            m_care = new HealerJob(v);
            m_scout = new Scouting(v);
            m_brew = new BrewerJob(v, RoleSign.Role.Apothecary);
            m_teach = new Training(v, ShiftRules.ApothecaryTrains);
        }

        private readonly HealerJob m_care;
        private readonly Scouting m_scout;
        private readonly BrewerJob m_brew;
        private readonly Training m_teach;

        public override Villager.JobType Type => Villager.JobType.Apothecary;
        protected override bool ChecksSlowly => false; // someone knocked out can't wait a minute
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Apothecary, RoleSign.Role.Storehouse };

        public override void Tick(float dt)
        {
            if (V.Part == ShiftRules.Part.Evening && !PriestJob.Present(V.Center, V.Radius)) Omens.Evening(V);
            if (m_care.Tend(dt)) return;
            m_care.Mend();
            if (!m_brew.AtWork && m_scout.Scout(dt)) return;
            if (m_brew.Help(dt)) return;
            if (m_teach.Teach(dt)) return;
            Idle("nobody to tend: everyone's well", dt);
        }

        public override void Leave()
        {
            m_care.Leave();
            m_scout.Leave();
            m_brew.Leave();
            m_teach.Leave();
            base.Leave();
        }
    }
}
