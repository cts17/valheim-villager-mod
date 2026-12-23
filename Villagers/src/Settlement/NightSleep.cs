using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The players sleep and the night flies by in seconds. Everyone who'd be in bed at night is put to bed as it begins,
    /// wherever they were, wakes rested when it's over, and starts the day: as far as you can tell, they turned in after you
    /// did. The night watch stays up, and has the day to sleep in. Each game does this for the villagers it runs.
    /// </summary>
    internal static class NightSleep
    {
        private static readonly SkipWatch s_watch = new SkipWatch();
        private static float s_next;

        /// <summary>The night is flying by now.</summary>
        public static bool On { get; private set; }

        internal static void ResetWorld() { s_watch.Reset(); On = false; s_next = 0f; }

        private static double DayLength => EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800.0;

        /// <summary>Every frame, from the village clock.</summary>
        public static void Tick()
        {
            if (Time.time < s_next && Time.time > s_next - 1f) return;
            s_next = Time.time + 0.25f;
            if (ZNet.instance == null || EnvMan.instance == null) return;
            SkipWatch.News news = s_watch.Look(ZNet.instance.GetTimeSeconds(), Time.realtimeSinceStartup);
            if (news == SkipWatch.News.None) return;
            On = false;
            if (!Routine.Enabled || !VillagerConfig.SleepWithYou.Value) return;
            if (news == SkipWatch.News.Started)
            {
                float from = DayRules.Clock((float)(s_watch.From / DayLength % 1.0));
                if (from >= 0.25f && from < 0.5f) return; // nobody goes to bed before noon: a jump of the clock, not a night's sleep
                On = true;
                foreach (Villager v in new List<Villager>(Villager.Instances)) Each(v, PutToBed);
            }
            else if (SkipWatch.SleptTillDawn(s_watch.From, s_watch.To, DayLength))
                foreach (Villager v in new List<Villager>(Villager.Instances)) Each(v, x => x.WakeRested());
        }

        private static void Each(Villager v, System.Action<Villager> what)
        {
            try { if (Sleeps(v)) what(v); }
            catch (System.Exception e) { VLog.Once("night-sleep", "Villagers: someone didn't sleep the night through: " + e.Message); }
        }

        /// <summary>At work in a settlement, run by this game, and in bed at night by their shifts.</summary>
        private static bool Sleeps(Villager v) =>
            v && v.IsValid && v.IsRunHere && v.CurrentMode == Villager.Mode.Work && v.HasHome && v.Shifts.Night == ShiftRules.None
            && !v.IsDown && !v.InCombat && !v.m_humanoid.IsDead() && !Expedition.IsAway(v) && !Expedition.RidingOut(v);

        private static void PutToBed(Villager v)
        {
            Bed bed = Houses.BedOf(v);
            if (bed != null && v.m_pose.On == bed) return; // turned in already
            v.m_brain.Reset(); // whatever they were at waits for the morning
            v.m_pose.Release(false);
            if (bed != null && !Pose.Taken(bed, v))
            {
                v.TeleportTo(Pose.PlaceIn(bed));
                if (v.m_pose.LieIn(bed)) return;
            }
            // no bed of their own: at home, by the stone, as on any night
            Vector3 home = v.HomePos;
            if (!Net.AreaLoaded(home, 4f) || Vector3.Distance(v.transform.position, home) <= 5.5f) return;
            Vector2 off = Random.insideUnitCircle.normalized * 3f;
            Vector3 to = home + new Vector3(off.x, 0f, off.y);
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(to, out float h)) to.y = h + 0.2f;
            v.TeleportTo(to);
        }
    }
}
