using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Part of the Bailiff's and the Apothecary's work: with nothing else to do, they train a resident of a lower level in one
    /// of the jobs they know (ShiftRules.BailiffTrains, ApothecaryTrains). They walk over and coach them for
    /// StewardTrainSeconds, and each second the pupil gains StewardTrainXp for each of the trainer's levels. Each resident at
    /// most once in StewardTrainMinutes.
    /// </summary>
    internal class Training : VillagerJob
    {
        internal Training(Villager v, int[] jobs) : base(v) { m_jobs = jobs; }
        public override Villager.JobType Type => V.DutyJob;
        public override void Tick(float dt) => Teach(dt);

        private readonly int[] m_jobs;
        private Villager m_pupil;
        private float m_left, m_tickAt, m_planAt;
        private bool m_said;
        private static readonly Dictionary<ZDOID, float> s_trainedAt = new Dictionary<ZDOID, float>();

        internal Villager Pupil => m_pupil ? m_pupil : null;

        /// <summary>One step of training. False with nobody to train.</summary>
        internal bool Teach(float dt)
        {
            if (!Leveling.On || VillagerConfig.StewardTrainXp.Value <= 0f) return false;
            if (m_pupil != null && (!m_pupil || !m_pupil.IsValid || m_pupil.InCombat || m_pupil.IsDown)) m_pupil = null;
            if (m_pupil == null)
            {
                if (Time.time < m_planAt) return false;
                m_planAt = Time.time + 20f;
                int mine = Leveling.Level(V);
                float gap = Mathf.Max(0.5f, VillagerConfig.StewardTrainMinutes.Value) * 60f;
                m_pupil = Requests.Around(V.Center, V.Radius)
                    .Where(v => v != V && v.IsValid && v.CurrentMode == Villager.Mode.Work && !v.InCombat && !v.IsDown
                                && Array.IndexOf(m_jobs, (int)v.MainJob) >= 0
                                && Leveling.Level(v) < mine && Leveling.Level(v) < Leveling.MaxLevel
                                && Vector3.Distance(v.transform.position, V.Center) < V.Radius
                                && (!s_trainedAt.TryGetValue(v.Zdo.m_uid, out float at) || Time.time - at > gap))
                    .OrderBy(Leveling.Level).ThenBy(v => Vector3.Distance(v.transform.position, V.transform.position))
                    .FirstOrDefault();
                if (m_pupil == null) return false;
                m_left = Mathf.Max(2f, VillagerConfig.StewardTrainSeconds.Value);
                m_said = false;
            }
            V.SetStatus($"going to train {m_pupil.VName}");
            Go g = GoTo(m_pupil, m_pupil.transform.position, 2f, dt, false);
            if (g == Go.GaveUp) { s_trainedAt[m_pupil.Zdo.m_uid] = Time.time; m_pupil = null; return true; }
            if (g != Go.Arrived) return true;
            V.Face(m_pupil.transform.position - V.transform.position);
            if (!m_said)
            {
                m_said = true;
                Emotes.Play(V, "point|comehere");
                Speech.Chat(V, Pick($"Watch your footing, {m_pupil.VName}.", "Like this. Again.", "Slower. Now faster.", "Keep your guard up while you work."));
            }
            V.SetStatus($"training {m_pupil.VName} ({Mathf.CeilToInt(m_left)} s)");
            if (Time.time >= m_tickAt)
            {
                m_tickAt = Time.time + 1f;
                m_left -= 1f;
                Leveling.Give(m_pupil, TrainXp(V), Leveling.Source.Other);
                WorkLog.Add(V, "#trained", 1);
                Leveling.Work(V, 0.2f);
            }
            if (m_left <= 0f)
            {
                s_trainedAt[m_pupil.Zdo.m_uid] = Time.time;
                Saga.Note(V.HomePos, $"{V.FullName} trained {m_pupil.VName}");
                m_pupil = null;
            }
            return true;
        }

        /// <summary>Experience a second this trainer's lessons give.</summary>
        internal static float TrainXp(Villager trainer) =>
            Mathf.Clamp(Mathf.Max(0f, VillagerConfig.StewardTrainXp.Value) * Leveling.Level(trainer), 0f, 200f);

        private static string Pick(params string[] s) => s[UnityEngine.Random.Range(0, s.Length)];

        public override void Leave()
        {
            m_pupil = null;
            base.Leave();
        }

        internal static void ResetWorld() => s_trainedAt.Clear();
    }
}
