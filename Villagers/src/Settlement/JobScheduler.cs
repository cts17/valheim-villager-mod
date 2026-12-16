using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 3: a villager can have up to three jobs (main job with J, second with H, third with Shift+H).
    /// Every 5 s the scheduler picks which one to do now: the job whose products are furthest below the
    /// settlement's stock targets (from the Storehouse sign, else the config). Earlier jobs on the list win
    /// unless a later one is short by ShortageMargin more. A job is kept at least JobHoldSeconds, unless it has
    /// had nothing to do for 10 s, and then it's skipped for a minute.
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

        /// <summary>Jobs a villager can take as a second or third job (ones that make things).</summary>
        public static readonly Villager.JobType[] Extras =
        {
            Villager.JobType.Woodcutter, Villager.JobType.Miner, Villager.JobType.Gatherer,
            Villager.JobType.Blacksmith, Villager.JobType.Farmer, Villager.JobType.Cook, // 0.83.0: the blacksmith (who stokes) for the stoker
            Villager.JobType.Hunter, Villager.JobType.Fisher, // 0.19.0
            Villager.JobType.Keeper, // 0.22.0
            Villager.JobType.Brewer, // 0.25.0
            Villager.JobType.Tanner  // 0.118.0
        };

        public void Reset() { m_started = false; m_nextPick = 0f; m_rest.Clear(); }

        public Villager.JobType Choose()
        {
            List<Villager.JobType> jobs = V.JobList;
            if (!m_started || !jobs.Contains(m_current))
            {
                m_started = true;
                m_current = jobs[0];
                m_since = Time.time;
                m_why = "first job on the list";
                Save();
            }
            // Guards, traders and repairers stay put: a list only applies to jobs that make things.
            if (jobs.Count <= 1 || !Extras.Contains(jobs[0])) return jobs[0] == m_current ? m_current : SwitchTo(jobs[0], "only job");
            if (Time.time < m_nextPick) return m_current;
            m_nextPick = Time.time + Perf.Wait(5f); // 0.63.0

            bool idle = V.IdleSince >= 0f && Time.time - V.IdleSince > 10f;
            if (idle) m_rest[m_current] = Time.time + 60f;
            // 0.99.1: in Seasons' winter a farmer with another job does that one, at once.
            bool winter = jobs.Contains(Villager.JobType.Farmer) && Seasons.Winter;
            bool leaveFarm = winter && m_current == Villager.JobType.Farmer;
            if (!idle && !leaveFarm && Time.time - m_since < VillagerConfig.JobHoldSeconds.Value) return m_current;

            Settlement s = Settlement.For(V.Center, V.Radius);
            Dictionary<string, int> stock = s.Stock();
            Dictionary<string, int> targets = s.Targets(out string from);

            Villager.JobType best = m_current;
            float bestScore = -1f;
            bool any = false;
            foreach (Villager.JobType j in jobs)
            {
                if (winter && j == Villager.JobType.Farmer) continue;
                if (Resting(j) && !(leaveFarm && j == FirstNotFarm(jobs))) continue;
                float score = j == Villager.JobType.Keeper ? KeeperJob.HungryShare(V.Center, V.Radius) : Shortage(j, stock, targets); // 0.22.0
                if (!any || score > bestScore + VillagerConfig.ShortageMargin.Value) { best = j; bestScore = score; any = true; }
            }
            if (!any) return m_current; // every job is resting: stay with this one (it shows why it's idle)
            if (best == m_current) return m_current;
            if (leaveFarm) return SwitchTo(best, "winter: nothing to farm");
            return SwitchTo(best, bestScore > 0f
                ? $"{Villager.JobName(best)} things are shortest against {from} ({bestScore:P0} short)"
                : $"{Villager.JobName(m_current)} had nothing to do");
        }

        private static Villager.JobType FirstNotFarm(List<Villager.JobType> jobs)
        {
            foreach (Villager.JobType j in jobs) if (j != Villager.JobType.Farmer) return j;
            return Villager.JobType.Farmer;
        }

        private bool Resting(Villager.JobType j) => m_rest.TryGetValue(j, out float until) && Time.time < until;

        private Villager.JobType SwitchTo(Villager.JobType j, string why)
        {
            if (VLog.On) VLog.Job(V, "schedule", $"switching from {Villager.JobName(m_current)} to {Villager.JobName(j)}: {why}");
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

        /// <summary>0 when nothing the job makes is below target, up to 1 when there's none of it at all.</summary>
        public static float Shortage(Villager.JobType job, Dictionary<string, int> stock, Dictionary<string, int> targets)
        {
            if (!VillagerConfig.Products.TryGetValue(job, out List<string> products)) return 0f;
            float worst = 0f;
            foreach (string item in products)
            {
                if (!targets.TryGetValue(item, out int want) || want <= 0) continue;
                stock.TryGetValue(item, out int have);
                worst = Mathf.Max(worst, Mathf.Clamp01((want - have) / (float)want));
            }
            // 0.19.0: AnyMeat / AnyFish count everything a hunter or fisher brings in together.
            string any = job == Villager.JobType.Hunter ? "AnyMeat" : job == Villager.JobType.Fisher ? "AnyFish" : null;
            if (any != null && targets.TryGetValue(any, out int wantAny) && wantAny > 0)
            {
                int haveAny = 0;
                foreach (string item in products) { stock.TryGetValue(item, out int n); haveAny += n; }
                worst = Mathf.Max(worst, Mathf.Clamp01((wantAny - haveAny) / (float)wantAny));
            }
            return worst;
        }

        public string Describe()
        {
            List<Villager.JobType> jobs = V.JobList;
            if (jobs.Count <= 1) return $"one job ({Villager.JobName(jobs[0])})";
            Settlement s = Settlement.For(V.Center, V.Radius);
            Dictionary<string, int> stock = s.Stock();
            Dictionary<string, int> targets = s.Targets(out string from);
            string list = string.Join(", ", jobs.Select(j =>
                $"{Villager.JobName(j)} {(j == Villager.JobType.Keeper ? KeeperJob.HungryShare(V.Center, V.Radius) : Shortage(j, stock, targets)):P0} short{(Resting(j) ? " (resting)" : "")}{(j == m_current ? " <- now" : "")}"));
            return $"{list}; targets from {from}; last switch: {m_why}; switches {Switches}";
        }
    }
}
