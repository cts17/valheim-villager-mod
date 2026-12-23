using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The night watch: whether a settlement has one, and the shifts of villagers from before there were any.
    ///
    /// A settlement where the Guard's job is open and three or more work wants a guard on the night shift; without one,
    /// everybody there is unhappier (Needs.Parts). A Camp and an Outpost can't have guards yet, so they aren't asked for one.
    /// </summary>
    internal static class NightWatch
    {
        internal const int Enough = 3; // so few live there that nobody minds

        public static float Penalty => VillagerConfig.NoNightGuardPenalty.Value;

        /// <summary>The settlement should have a night guard and has none.</summary>
        public static bool Missing(Vector3 center, float radius)
        {
            if (!Routine.Enabled || Penalty <= 0f) return false;
            SettlementBanner b = SettlementBanner.FindAtHome(center);
            if (b == null || !Tiers.JobOpen(Villager.JobType.Guard, Tiers.Of(b))) return false;
            int people = 0;
            foreach (Villager v in Tiers.Workers(b))
            {
                if (v.Shifts.NightWatch) return false;
                people++;
            }
            return people >= Enough;
        }

        // ---------- villagers from before there were shifts ----------

        private static readonly Dictionary<int, float> s_next = new Dictionary<int, float>();
        private static readonly Dictionary<ZDOID, float> s_sent = new Dictionary<ZDOID, float>();

        internal static void ResetWorld() { s_next.Clear(); s_sent.Clear(); }

        /// <summary>Called every frame by each stone: on the game that holds it, from 10 s after it loads (the villagers load with it).</summary>
        public static void Tick(SettlementBanner b, ZNetView nv)
        {
            int key = b.GetInstanceID();
            if (!s_next.TryGetValue(key, out float at)) { s_next[key] = Time.time + 10f; return; }
            if (Time.time < at) return;
            s_next[key] = Time.time + 5f;
            if (nv != null && nv.IsValid() && nv.IsOwner()) Settle(b);
        }

        /// <summary>
        /// Writes down the shifts of everyone at work here who has none saved yet: their second job becomes whom they help,
        /// a third that suits the evening moves there, and the guards who were on duty all day share the nights out.
        /// </summary>
        private static void Settle(SettlementBanner b)
        {
            List<Villager> all = Tiers.Workers(b);
            List<Villager> old = all.Where(v => v.BeforeShifts && !(s_sent.TryGetValue(v.Zdo.m_uid, out float sent) && Time.time - sent < 60f))
                .OrderBy(v => v.Zdo.m_uid.UserID).ThenBy(v => v.Zdo.m_uid.ID).ToList();
            if (old.Count == 0) return;
            List<Villager> guards = old.Where(v => ShiftRules.OnAllDay((int)v.MainJob, ShiftRules.Unset, v.Zdo.GetInt(Patrol.K_Shift, -1))).ToList();
            bool[] nights = ShiftRules.ShareWatch(guards.Select(v => v.RefusesNight().Length > 0).ToArray(), all.Count(v => v.Shifts.NightWatch));
            var watch = new List<string>();
            var day = new List<string>();
            var evening = new List<string>();
            var dropped = new List<string>();
            foreach (Villager v in old)
            {
                ShiftRules.Slots s = v.Shifts;
                int g = guards.IndexOf(v);
                if (g >= 0 && nights[g]) s = ShiftRules.SetNight(s, true, ShiftRules.None);
                if (g >= 0) (nights[g] ? watch : day).Add(v.VName);
                int third = v.Zdo.GetInt(Villager.K_Job3, -1);
                if (third >= 0 && third < Villager.JobCount && (int)Villager.Choosable(third) != (int)v.MainJob)
                {
                    string job = Villager.JobName(Villager.Choosable(third));
                    if (s.Evening == (int)Villager.Choosable(third)) evening.Add($"{v.VName} ({job})");
                    else dropped.Add($"{v.VName} ({job})");
                }
                s_sent[v.Zdo.m_uid] = Time.time;
                v.SendShifts(s);
            }
            var lines = new List<string>();
            if (watch.Count > 0) lines.Add("On the night watch: " + string.Join(", ", watch) + ".");
            if (day.Count > 0) lines.Add("Guards by day and evening: " + string.Join(", ", day) + ".");
            if (evening.Count > 0) lines.Add("Third jobs now in the evening: " + string.Join(", ", evening) + ".");
            if (dropped.Count > 0) lines.Add("Third jobs dropped: " + string.Join(", ", dropped) + ".");
            if (lines.Count == 0) return;
            string text = "Your villagers work in shifts now. " + string.Join(" ", lines);
            Plugin.Log.LogInfo(text);
            foreach (long owner in old.Select(v => v.OwnerId).Distinct()) Net.Tell(owner, text);
            Saga.Note(b.transform.position, "The settlement took up day, evening and night shifts" + (watch.Count > 0 ? $", with {string.Join(" and ", watch)} on the night watch" : ""));
        }
    }
}
