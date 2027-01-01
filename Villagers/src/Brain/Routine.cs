using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The daily routine: a day at work, an evening off or at a second job, and a night in bed. A guard on the night watch
    /// has the day for bed instead. Outdoor workers shelter indoors in heavy rain.
    /// Guards on duty are run by the orders layer. Meals themselves come from the needs layer: a villager with
    /// an empty food slot and nothing to eat goes to its own chest, then the Tavern, then any settlement chest.
    /// </summary>
    internal static class Routine
    {
        public enum Phase { Work, Evening, Sleep }

        public static bool Enabled => VillagerConfig.DailyRoutine.Value;

        public static float DayFraction()
        {
            try { return EnvMan.instance != null ? EnvMan.instance.GetDayFraction() : 0.5f; }
            catch { return 0.5f; }
        }

        /// <summary>When the evening shift begins, and the night shift, on the game's clock.</summary>
        public static float EveningAt => DayRules.EveningAt(VillagerConfig.DayShiftMinutes.Value);
        public static float NightAt => DayRules.NightAt(VillagerConfig.DayShiftMinutes.Value, VillagerConfig.EveningShiftMinutes.Value);

        /// <summary>At work (on any shift), having the evening off or playing music, or in bed.</summary>
        public static Phase PhaseOf(Villager v) => v.Phase;

        /// <summary>
        /// Which shift it is for this villager. Early risers and night owls have hours of their own, and each goes to bed at
        /// a slightly different time.
        /// </summary>
        public static ShiftRules.Part PartOf(Villager v, ShiftRules.Slots s)
        {
            float shift = Traits.DayShift(v);
            bool plays = s.Evening == ShiftRules.Bard;
            return ShiftRules.PartAt(DayFraction(), VillagerConfig.WakeAt.Value + shift,
                DayRules.StopWork(EveningAt, shift, plays && s.Day == ShiftRules.Bard),
                Mathf.Min(0.99f, DayRules.Bed(NightAt, shift, plays) + Spread(v)));
        }

        // 0 to 0.02 of a day (about 0 to 36 s of a default 30-minute day), from the villager's id.
        private static float Spread(Villager v)
        {
            if (!v.IsValid) return 0f;
            uint id = v.Zdo.m_uid.ID;
            return (id % 100) / 100f * 0.02f;
        }

        /// <summary>The hour a Bard has the Tavern to themselves, before the others stop work.</summary>
        public static bool BeforeTheOthers(Villager bard) => Enabled && DayFraction() < EveningAt;

        public static bool IsSleepTime(Villager v) => PhaseOf(v) == Phase.Sleep;

        /// <summary>Rain or a thunderstorm, not light rain or mist.</summary>
        public static bool HeavyRain()
        {
            if (!VillagerConfig.ShelterFromRain.Value) return false;
            try
            {
                EnvSetup env = EnvMan.instance != null ? EnvMan.instance.GetCurrentEnvironment() : null;
                if (env == null || !env.m_isWet) return false;
                string n = env.m_name ?? "";
                return n.IndexOf("Light", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Mist", StringComparison.OrdinalIgnoreCase) < 0;
            }
            catch { return false; }
        }

        public static bool WorksOutdoors(Villager.JobType j) =>
            j == Villager.JobType.Woodcutter || j == Villager.JobType.Miner || j == Villager.JobType.Gatherer || j == Villager.JobType.Farmer
            || j == Villager.JobType.Hunter || j == Villager.JobType.Fisher || j == Villager.JobType.Keeper;

        /// <summary>Somewhere with a roof: the villager's own house, else the Tavern, else any roofed building.</summary>
        public static Vector3? Shelter(Villager v)
        {
            Bed bed = Houses.BedOf(v);
            if (bed != null) return bed.transform.position;
            Settlement s = Settlement.For(v.Center, v.Radius);
            // one pass instead of LINQ: a Tavern first, then the nearest (first of equals kept, as before).
            RoleSign best = null;
            int bestRank = int.MaxValue;
            float bestD = float.MaxValue;
            for (int i = 0; i < s.Signs.Count; i++)
            {
                RoleSign x = s.Signs[i];
                if (!x || !x.IsValid || !x.NeedsRoof) continue;
                int rank = x.CurrentRole == RoleSign.Role.Tavern ? 0 : 1;
                float d = Vector3.Distance(x.transform.position, v.transform.position);
                if (rank < bestRank || (rank == bestRank && d < bestD)) { best = x; bestRank = rank; bestD = d; }
            }
            return best != null ? best.transform.position : (Vector3?)null;
        }

        /// <summary>A free chair in the Tavern, else the Tavern sign.</summary>
        public static Vector3? TavernSpot(Villager v, out string what) => TavernSpot(v, out what, out _);

        public static Vector3? TavernSpot(Villager v, out string what, out Chair seat) =>
            TavernSpot(v, Settlement.For(v.Center, v.Radius), out what, out seat);

        /// <summary>The same in a given settlement (a companion in town with you, whose home may be elsewhere).</summary>
        public static Vector3? TavernSpot(Villager v, Settlement s, out string what, out Chair seat)
        {
            what = "";
            seat = null;
            RoleSign tavern = null; // the nearest Tavern sign, in one pass
            float tavernD = float.MaxValue;
            for (int i = 0; i < s.Signs.Count; i++)
            {
                RoleSign x = s.Signs[i];
                if (!x || !x.IsValid || x.CurrentRole != RoleSign.Role.Tavern) continue;
                float d = Vector3.Distance(x.transform.position, v.transform.position);
                if (d < tavernD) { tavern = x; tavernD = d; }
            }
            if (tavern == null) return null;

            List<Chair> chairs = s.PiecesWith<Chair>().Where(c => c && RoleSign.Owning(c.transform.position) == tavern).ToList();
            if (chairs.Count > 0)
            {
                // Spread villagers over the chairs, each starting from the same one; a chair someone already sits on
                // (another villager, or a trader's own seat) is skipped.
                int start = (int)(v.Zdo.m_uid.ID % (uint)chairs.Count);
                Chair pick = null;
                float pickScore = float.MaxValue;
                for (int i = 0; i < chairs.Count; i++)
                {
                    Chair chair = chairs[(start + i) % chairs.Count];
                    if (Pose.Taken(chair, v) || Seats.OwnerOf(chair) != null || Furniture.Skipped(v, chair)) continue;
                    float sc = Bonds.SeatScore(v, chair.transform.position); // beside a friend, away from a rival
                    if (sc < pickScore) { pick = chair; pickScore = sc; }
                    if (sc == 0f && pickScore == 0f && pick == chair && !Bonds.On) break;
                }
                if (pick != null)
                {
                    what = "chair";
                    seat = pick;
                    return pick.transform.position;
                }
            }
            what = "sign";
            return tavern.transform.position;
        }
    }

    /// <summary>The routine's brain layer, between needs and work.</summary>
    internal class RoutineLayer : BrainLayer
    {
        public RoutineLayer(Villager v) : base(v) { }
        public override string Name => "routine";
        public override bool Throttled => true;

        private static readonly int K_Routine = "vlg_routine".GetStableHashCode();
        private enum Doing { None, Evening, Sleep, Shelter, Gathering, Prayers, Feast }
        private Doing m_doing;
        private Pastimes m_pastime;
        private float m_asleepFor;
        private bool m_tidied;
        private string m_said = "";

        public override bool Wants()
        {
            m_doing = Doing.None;
            if (V.CurrentMode != Villager.Mode.Work) return false;
            bool trip = TripOrders.Leaving(V); // no evening off, no sheltering, no gathering: only their sleep
            switch (Routine.PhaseOf(V))
            {
                case Routine.Phase.Sleep: m_doing = Doing.Sleep; return true;
                case Routine.Phase.Evening:
                    if (trip) break;
                    if (V.EveningIsTheirTrade && V.OnDuty(Villager.JobType.Bard) && Routine.BeforeTheOthers(V) && Routine.TavernSpot(V, out _) == null) break; // nowhere to play: works on till dusk
                    if (!V.m_pose.Active && BardJob.OnStage(V)) V.m_social.Release(); // no stopping to talk on the way to play
                    m_doing = Doing.Evening; return true;
            }
            if (trip) return false;
            if (Faith.GatheringNow(V)) { m_doing = Doing.Gathering; return true; } // the first hour of every third day
            if (V.Part == ShiftRules.Part.Day && V.Holds(Villager.JobType.Priest) && Faith.PrayersDue(V)) { m_doing = Doing.Prayers; return true; }
            if (V.Part == ShiftRules.Part.Evening && FeastWaits()) { m_doing = Doing.Feast; return true; } // their portion, then back to the evening's job
            if (Routine.WorksOutdoors(V.ActiveJob) && Routine.HeavyRain() && Routine.Shelter(V) != null)
            {
                m_doing = Doing.Shelter;
                return true;
            }
            return false;
        }

        public override bool Tick(float dt)
        {
            switch (m_doing)
            {
                case Doing.Sleep: Sleep(dt); break;
                case Doing.Evening: Evening(dt); break;
                case Doing.Shelter: Shelter(dt); break;
                case Doing.Feast: if (!FeastTick(dt)) m_doing = Doing.None; break;
                case Doing.Gathering: Say(Faith.Gather(V, dt), "gathering"); break;
                case Doing.Prayers: Say(Faith.Pray(V, dt), "prayers"); break;
            }
            return false;
        }

        private void Say(string status, string routine)
        {
            V.SetStatus(status);
            if (m_said == routine) return;
            m_said = routine;
            if (V.IsRunHere) V.Zdo.Set(K_Routine, routine);
        }

        private void Sleep(float dt)
        {
            BardJob.StopPlaying(V); // the music stops at bedtime
            Bed bed = Houses.BedOf(V);
            // a bed they can't get into from its own side (walled in, or only reachable from another floor): rested by
            bool blocked = bed != null && V.m_pose.On != bed && Furniture.Skipped(V, bed);
            if (bed != null && !blocked && V.m_pose.On != bed)
            {
                FurnitureWalk.Step step = V.m_furnWalk.Reach(V, bed, 1.6f, dt);
                if (step == FurnitureWalk.Step.Walking)
                {
                    if (V.m_pose.Active) V.m_pose.Release(true);
                    Say("going to bed", "bed");
                    return;
                }
                if (step == FurnitureWalk.Step.Blocked)
                {
                    Furniture.Skip(V, bed);
                    JobReport.Problem(V, "couldn't get into bed: a wall or another piece is in the way from every side they can reach (resting nearby for 2 minutes)");
                    blocked = true;
                }
            }
            if (bed == null && Vector3.Distance(V.transform.position, V.Center) > 5.5f)
            {
                if (V.m_pose.Active) V.m_pose.Release(true);
                Say("no bed, going home to rest", "bed");
                V.MoveTo(V.Center, 5f, dt);
                return;
            }
            V.StopMoving();
            if (!m_tidied) { m_tidied = true; Houses.TidyAtHome(V); }
            // lie down in the bed (they used to stand beside it).
            bool lying = bed != null && !blocked && V.m_pose.HoldBed(bed);
            if (bed != null && !lying) V.m_ai.LookAt(bed.transform.position);
            m_asleepFor += dt;
            Say(lying ? "asleep in bed" : blocked ? "resting near the bed (can't get into it)" : bed != null ? "resting by the bed" : "resting (no bed of their own)", "asleep");
        }

        // the evening's feast, a portion each
        private int m_feastDay = -1;
        private float m_feastLook;
        private Feast m_feast;

        /// <summary>A feast is laid in the Tavern and they haven't had their portion (for those who work this evening).</summary>
        private bool FeastWaits()
        {
            if (!Feasts.On || !V.HasHome || !V.IsRunHere || V.InCombat) return false;
            if (m_feastDay == (EnvMan.instance != null ? EnvMan.instance.GetDay() : 0)) return false;
            if (m_feast != null && m_feast.m_nview != null && m_feast.m_nview.IsValid() && m_feast.GetStack() > 0) return true;
            m_feast = null;
            if (Time.time < m_feastLook) return false;
            m_feastLook = Time.time + 10f;
            m_feast = Feasts.Laid(Settlement.For(V.Center, V.Radius));
            return m_feast != null;
        }

        private bool FeastTick(float dt)
        {
            if (!Feasts.On || !V.HasHome || !V.IsRunHere) return false;
            int day = EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;
            if (m_feastDay == day) return false;
            if (m_feast == null || !m_feast.m_nview || !m_feast.m_nview.IsValid() || m_feast.GetStack() <= 0)
            {
                m_feast = null;
                if (Time.time < m_feastLook) return false;
                m_feastLook = Time.time + 10f;
                m_feast = Feasts.Laid(Settlement.For(V.Center, V.Radius));
                if (m_feast == null) return false;
            }
            Vector3 at = m_feast.transform.position;
            if (Vector3.Distance(V.transform.position, at) > 2.2f)
            {
                if (V.m_pose.Active) V.m_pose.Release(true);
                Say("evening: going to the feast", "feast");
                V.MoveTo(at, 1.8f, dt);
                return true;
            }
            V.StopMoving();
            V.m_ai.LookAt(at);
            if (Feasts.Eat(V, m_feast)) Emotes.Play(V, "cheer|thumbsup");
            m_feastDay = day;
            m_feast = null;
            Say("evening: ate at the feast", "feast");
            return true;
        }

        private void Evening(float dt)
        {
            // a pastime for the evening (toasts, sparring, stories); a quiet evening at the Tavern otherwise.
            // a warning of tomorrow's raid (the Apothecary's, or the Priest's where there is one at work).
            if (V.Holds(Villager.JobType.Priest) || (V.Holds(Villager.JobType.Apothecary) && !PriestJob.Present(V.Center, V.Radius))) Omens.Evening(V);
            // the Priest's dusk rite at the Religious site, and the Bard's evening at the Tavern.
            if (V.Holds(Villager.JobType.Priest) && PriestJob.Rite(V, dt, out string rite)) { Say(rite, "rite"); return; }
            if (V.OnDuty(Villager.JobType.Bard) && BardJob.Perform(V, dt, out string playing)) { Say(playing, "playing"); return; }
            if (FeastTick(dt)) return; // a feast in the Tavern comes first
            if (m_pastime == null) m_pastime = new Pastimes(V);
            if (m_pastime.Tick(dt)) { Say(m_pastime.Status, "pastime"); return; }
            Vector3? spot = Routine.TavernSpot(V, out string what, out Chair seat);
            if (spot == null)
            {
                Say("evening: done for the day", "evening");
                V.IdleNearHome(dt);
                return;
            }
            if (seat != null && V.m_pose.On != seat)
            {
                FurnitureWalk.Step step = V.m_furnWalk.Reach(V, seat, 1.8f, dt);
                if (step == FurnitureWalk.Step.Blocked) { Furniture.Skip(V, seat); return; } // another chair next time
                if (step == FurnitureWalk.Step.Walking)
                {
                    if (V.m_pose.Active) V.m_pose.Release(true);
                    Say("evening: going to the tavern", "evening");
                    return;
                }
            }
            else if (seat == null && Vector3.Distance(V.transform.position, spot.Value) > 2.5f)
            {
                if (V.m_pose.Active) V.m_pose.Release(true);
                Say("evening: going to the tavern", "evening");
                V.MoveTo(spot.Value, 1.8f, dt);
                return;
            }
            V.StopMoving();
            // sit on the chair instead of standing next to it.
            bool sitting = seat != null && V.m_pose.HoldChair(seat);
            if (!sitting) V.m_ai.LookAt(spot.Value);
            Say(sitting ? "evening: sitting at the tavern" : "evening: at the tavern", "tavern");
        }

        private void Shelter(float dt)
        {
            Vector3? s = Routine.Shelter(V);
            if (s == null) return;
            if (Vector3.Distance(V.transform.position, s.Value) > 2.5f)
            {
                Say("going indoors out of the rain", "shelter");
                V.MoveTo(s.Value, 2f, dt);
                return;
            }
            V.StopMoving();
            Say("sheltering from the rain", "shelter");
        }

        public override void Leave()
        {
            V.m_pose.Release(true);
            V.StopMoving();
            if (m_asleepFor >= VillagerConfig.RestedAfterSleep.Value)
                V.WakeRested();
            m_asleepFor = 0f;
            m_tidied = false;
            m_pastime?.Reset();
            BardJob.StopPlaying(V);
            m_said = "";
            if (V.IsRunHere) V.Zdo.Set(K_Routine, "");
        }
    }

    /// <summary>Remembers the last element (fire, frost, poison, lightning, spirit) a villager was hurt by, for meads.</summary>
    internal static class DamageWatch
    {
        /// <summary>From DamagePath, for a hit on a villager.</summary>
        internal static void OnDamage(Villager v, HitData __1)
        {
            try
            {
                if (__1 == null || v == null) return;
                HitData.DamageTypes d = __1.m_damage;
                HitData.DamageType best = HitData.DamageType.Fire;
                float most = 0f;
                void Check(HitData.DamageType t, float x) { if (x > most) { most = x; best = t; } }
                Check(HitData.DamageType.Fire, d.m_fire);
                Check(HitData.DamageType.Frost, d.m_frost);
                Check(HitData.DamageType.Poison, d.m_poison);
                Check(HitData.DamageType.Lightning, d.m_lightning);
                Check(HitData.DamageType.Spirit, d.m_spirit);
                if (most <= 0f) return;
                v.LastElement = best;
                v.LastElementAt = Time.time;
                // what this kind of creature hurts with, so the next one can be met with the right mead
                Character by = __1.GetAttacker();
                if (by != null && !(by is Player) && by.GetComponent<Villager>() == null && most >= 0.3f * Mathf.Max(1f, d.GetTotalDamage()))
                {
                    if (s_elementOf.Count > 200) s_elementOf.Clear();
                    s_elementOf[Utils.GetPrefabName(by.gameObject)] = best;
                }
            }
            catch { }
        }

        private static readonly System.Collections.Generic.Dictionary<string, HitData.DamageType> s_elementOf =
            new System.Collections.Generic.Dictionary<string, HitData.DamageType>();

        /// <summary>The element this kind of creature has hurt a villager with this game (fire, frost, poison...), if any.</summary>
        internal static bool ElementOf(Character c, out HitData.DamageType type)
        {
            type = HitData.DamageType.Fire;
            if (c == null || s_elementOf.Count == 0) return false;
            try { return s_elementOf.TryGetValue(Utils.GetPrefabName(c.gameObject), out type); }
            catch { return false; }
        }

        internal static void ResetWorld() => s_elementOf.Clear();
    }
}
