using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    // part of Villager: the day, evening and night shifts, and the job done now.
    public partial class Villager
    {
        // The main job is saved where it always was (vlg_job): the day job, or Guard for one on the night watch. The rest
        // have their own keys; a villager without them is from before there were shifts, and reads as ShiftRules.Read says.
        internal const string K_EveningName = "vlg_eve", K_NightName = "vlg_night", K_HelpName = "vlg_help", K_DayJobName = "vlg_dayjob"; // by name, for Carry
        internal static readonly int K_Evening = K_EveningName.GetStableHashCode();   // a job, or -1: the evening off
        internal static readonly int K_Night = K_NightName.GetStableHashCode();       // Guard, or -1: in bed
        internal static readonly int K_Help = K_HelpName.GetStableHashCode();         // whom they help when idle, or -1
        private static readonly int K_DayJob = K_DayJobName.GetStableHashCode();      // a night guard's job from before the watch
        private static readonly int K_EveningsOff = "vlg_eveoff".GetStableHashCode(); // too unhappy to work evenings

        private const string SlotRpc = "VLG_SetSlot", ShiftsRpc = "VLG_SetShifts";

        internal enum Slot { Day = 1, Evening = 2, Night = 3, Help = 4 }

        private ShiftRules.Slots m_shiftsC;
        private bool m_beforeShifts, m_eveningsOff;

        // what the clock says of them, looked at twice a second
        private float m_clockAt;
        private bool m_clockSkip;
        private ShiftRules.Part m_part;
        private int m_duty = ShiftRules.None, m_helpC = ShiftRules.None;
        private Routine.Phase m_phase;

        /// <summary>From Fresh, when the saved data has changed.</summary>
        private void ReadShifts(ZDO z)
        {
            int main = (int)m_jobC;
            ShiftRules.Slots s = ShiftsOf(z);
            bool off = z.GetInt(K_EveningsOff, 0) == 1 && Needs.On;
            if (!s.Equals(m_shiftsC) || off != m_eveningsOff || m_jobsC.Count == 0) m_clockAt = 0f;
            m_beforeShifts = z.GetInt(K_Evening, ShiftRules.Unset) == ShiftRules.Unset;
            m_eveningsOff = off;
            m_shiftsC = s;
            // the jobs they hold, into one list kept for this villager, so asking for it makes nothing new
            m_jobsC.Clear();
            m_jobsC.Add(m_jobC);
            if (s.Evening >= 0 && s.Evening != main) m_jobsC.Add((JobType)s.Evening);
        }

        /// <summary>A villager's shifts from the saved data alone, loaded or not.</summary>
        internal static ShiftRules.Slots ShiftsOf(ZDO z)
        {
            int Job(int j) => j >= 0 && j < JobCount ? (int)Choosable(j) : j; // folded jobs
            int main = (int)Choosable(z.GetInt(K_Job, 0));
            int evening = Job(z.GetInt(K_Evening, ShiftRules.Unset));
            int third = Job(z.GetInt(K_Job3, -1));
            bool willing = evening == ShiftRules.Unset && ShiftRules.InEvening(third)
                && WillEvening(third, main, Having(Traits.Of(z)), out _) != ShiftRules.Will.Refuses;
            return ShiftRules.Read(main, evening, z.GetInt(K_Night, ShiftRules.Unset), Job(z.GetInt(K_Help, ShiftRules.Unset)),
                Job(z.GetInt(K_Job2, -1)), third, z.GetInt(Patrol.K_Shift, -1), willing);
        }

        /// <summary>Their day, evening and night, and whom they help.</summary>
        internal ShiftRules.Slots Shifts { get { Fresh(); return m_shiftsC; } }

        /// <summary>Nothing saved yet about shifts: hired before there were any (see NightWatch.Settle).</summary>
        internal bool BeforeShifts { get { Fresh(); return m_beforeShifts; } }

        /// <summary>Too unhappy to work evenings (Needs sets it).</summary>
        internal bool EveningsOff { get { Fresh(); return m_eveningsOff; } }

        internal void SetEveningsOff(bool off)
        {
            if (IsRunHere && EveningsOff != off) Zdo.Set(K_EveningsOff, off ? 1 : 0);
        }

        /// <summary>The Bard's own evenings: their trade, not a second job.</summary>
        internal bool EveningIsTheirTrade { get { ShiftRules.Slots s = Shifts; return s.Evening == ShiftRules.Bard && s.Day == ShiftRules.Bard; } }

        /// <summary>Their trade: the day job, or Guard for one on the night watch. It decides where they live and what they're counted as.</summary>
        public JobType MainJob { get { Fresh(); return m_jobC; } }

        /// <summary>Has this job on any shift, on duty now or not. One too unhappy for evenings doesn't have an evening job.</summary>
        internal bool Holds(JobType j)
        {
            ShiftRules.Slots s = Shifts;
            return s.Day == (int)j || s.Night == (int)j || (s.Evening == (int)j && !m_eveningsOff);
        }

        /// <summary>The jobs they hold, the main one first.
        /// The same list each time, read again only when the saved data changes; read it, never change it.</summary>
        public List<JobType> JobList
        {
            get
            {
                if (!IsValid) return new List<JobType> { JobType.Guard };
                Fresh();
                return m_jobsC;
            }
        }

        /// <summary>The clock, by their own hours: which shift it is, the job they have in it, and what they're up to.</summary>
        private void Clock()
        {
            Fresh();
            if (Time.time < m_clockAt && m_clockSkip == NightSleep.On) return;
            m_clockAt = Time.time + 0.5f;
            m_clockSkip = NightSleep.On;
            ShiftRules.Slots s = m_shiftsC;
            m_part = Routine.PartOf(this, s);
            m_helpC = ShiftRules.None;
            int job = s.At(m_part);
            if (m_part == ShiftRules.Part.Evening)
            {
                SettlementBanner home = Tiers.HomeOf(this);
                int tier = Tiers.Of(home);
                if (job >= 0 && (m_eveningsOff || !Tiers.JobOpen((JobType)job, home))) job = ShiftRules.None;
                if (job < 0 && tier < Tiers.Outpost) job = s.Day; // a Camp has no evenings; they work on until bed
            }
            if (!Routine.Enabled)
            {
                m_duty = job >= 0 ? job : (int)m_jobC; // no bed and no evenings off
                m_phase = Routine.Phase.Work;
                if (s.Help >= 0 && m_duty == s.Day && Tiers.JobOpen((JobType)s.Help, Tiers.HomeOf(this))) m_helpC = s.Help;
                return;
            }
            if (NightSleep.On && s.Night == ShiftRules.None) { m_duty = ShiftRules.None; m_phase = Routine.Phase.Sleep; return; } // the night is flying by
            m_duty = job;
            if (ShiftRules.InBed(s, m_part)) m_phase = Routine.Phase.Sleep;
            else if (m_part == ShiftRules.Part.Evening && (job < 0 || job == ShiftRules.Bard)) m_phase = Routine.Phase.Evening; // a Bard's work is at the Tavern
            else m_phase = Routine.Phase.Work;
            // in the evening they only help with what can be done then
            bool late = m_part == ShiftRules.Part.Evening && s.Evening >= 0;
            if (m_phase == Routine.Phase.Work && s.Help >= 0 && m_duty == s.Day && (!late || ShiftRules.InEvening(s.Help))
                && Tiers.JobOpen((JobType)s.Help, Tiers.HomeOf(this))) m_helpC = s.Help;
        }

        /// <summary>At work, having their evening, or in bed.</summary>
        internal Routine.Phase Phase { get { Clock(); return m_phase; } }

        /// <summary>Which shift it is, by their own hours.</summary>
        internal ShiftRules.Part Part { get { Clock(); return m_part; } }

        /// <summary>This is the job of their shift now (settled or not; asleep and evenings off are no job).</summary>
        internal bool OnDuty(JobType j) { Clock(); return m_duty == (int)j; }

        /// <summary>The job of their shift now, or their trade when they're off.</summary>
        public JobType DutyJob { get { Clock(); return m_duty >= 0 ? (JobType)m_duty : m_jobC; } }

        /// <summary>On watch, or a guard off duty while the raid alarm sounds or who has just been hit: they fight as a guard.</summary>
        internal bool Guarding
        {
            get
            {
                if (CurrentMode != Mode.Work) return false;
                if (Expedition.IsAway(this)) return Zdo.GetBool(Expedition.K_Escort, false); // out at a camp: day and night, and nobody else
                if (TripOrders.Leaving(this)) return false; // an evening guard who's off to a camp as a miner
                if (OnDuty(JobType.Guard)) return true;
                if (!Holds(JobType.Guard)) return false;
                if (m_combat != null && m_combat.HitLately) return true;
                return RaidAlarm.On(Center, Radius) && !(m_phase == Routine.Phase.Sleep && Traits.Has(this, Traits.T.HeavySleeper));
            }
        }

        /// <summary>The job they may help with now, while their own work runs dry, or -1.</summary>
        internal int HelpNow { get { Clock(); return m_helpC; } }

        /// <summary>The job being done right now: that of their shift, or the one they're helping with.</summary>
        public JobType ActiveJob
        {
            get
            {
                JobType duty = DutyJob;
                int a = IsValid ? Zdo.GetInt(JobScheduler.K_Active, -1) : -1;
                return a >= 0 && a == m_helpC ? (JobType)a : duty;
            }
        }

        // ---------- who's willing ----------

        /// <summary>Whether these traits hold one, by its name, as ShiftRules asks for it.</summary>
        internal static System.Func<string, bool> Having(Traits.T[] traits) =>
            name => System.Enum.TryParse(name, out Traits.T t) && System.Array.IndexOf(traits, t) >= 0;

        /// <summary>What they think of an evening job, and the trait that decides it.</summary>
        internal ShiftRules.Will WillEvening(int job, out Traits.T? because) => WillEvening(job, Shifts.Day, Having(Traits.Of(this)), out because);

        private static ShiftRules.Will WillEvening(int job, int day, System.Func<string, bool> has, out Traits.T? because)
        {
            ShiftRules.Will w = VillagerConfig.ShiftRefusals.Value ? ShiftRules.Evening(job, day, has, out string trait) : Fine(out trait);
            because = System.Enum.TryParse(trait, out Traits.T t) ? t : (Traits.T?)null;
            return w;
        }

        private static ShiftRules.Will WillNight(System.Func<string, bool> has, out Traits.T? because)
        {
            ShiftRules.Will w = VillagerConfig.ShiftRefusals.Value ? ShiftRules.Night(has, out string trait) : Fine(out trait);
            because = System.Enum.TryParse(trait, out Traits.T t) ? t : (Traits.T?)null;
            return w;
        }

        private static ShiftRules.Will Fine(out string trait) { trait = ""; return ShiftRules.Will.Fine; }

        /// <summary>"Nervous: won't stand guard", or "" when they would.</summary>
        internal string RefusesEvening(int job) => RefusesEvening(job, Shifts.Day, Having(Traits.Of(this)));

        internal static string RefusesEvening(int job, int day, System.Func<string, bool> has) =>
            WillEvening(job, day, has, out Traits.T? t) == ShiftRules.Will.Refuses && t.HasValue ? $"{Traits.Name(t.Value)}: {Refusal(t.Value, job)}" : "";

        internal string RefusesNight() => RefusesNight(Having(Traits.Of(this)));

        internal static string RefusesNight(System.Func<string, bool> has) =>
            WillNight(has, out Traits.T? t) == ShiftRules.Will.Refuses && t.HasValue ? $"{Traits.Name(t.Value)}: {(t.Value == Traits.T.LightSleeper ? "can't sleep by day" : t.Value == Traits.T.EarlyRiser ? "won't stay up all night" : "won't stand watch at night")}" : "";

        private static string Refusal(Traits.T t, int job)
        {
            if (t == Traits.T.Lazy) return "keeps evenings free";
            if (t == Traits.T.EarlyRiser) return "goes to bed too early";
            switch (job)
            {
                case ShiftRules.Bard: return "won't play for a crowd";
                case ShiftRules.Bailiff: return "no head for books";
                case ShiftRules.Apothecary: return "no patience with the sick";
                case ShiftRules.Guard: return "won't stand guard";
                case ShiftRules.Trader: return "won't deal with strangers";
                case ShiftRules.Brewer: return "dislikes mead";
                default: return "won't do it";
            }
        }

        // ---------- changing them ----------

        /// <summary>Sets a shift, or whom they help (-1: the evening off, in bed at night, nobody). Says why not.</summary>
        internal bool RequestSlot(Player p, Slot slot, int job)
        {
            if (slot == Slot.Day) return job >= 0 && RequestJob(p, (JobType)job);
            if (!IsMine(p) || CurrentMode == Mode.Wild) return false;
            if (job >= 0)
            {
                if (job >= JobCount || !TierAllows(p, (JobType)job)) return false;
                string no = slot == Slot.Evening ? RefusesEvening(job) : slot == Slot.Night ? RefusesNight() : "";
                if (no.Length > 0) { p?.Message(MessageHud.MessageType.Center, $"{VName} is {Lower(no)}"); return false; }
            }
            m_nview.InvokeRPC(SlotRpc, (int)slot, job);
            return true;
        }

        private static string Lower(string s) => s.Length > 0 ? char.ToLowerInvariant(s[0]) + s.Substring(1) : s;

        /// <summary>The moon: onto the night watch, or back to bed at night.</summary>
        internal bool RequestNightToggle(Player p)
        {
            bool on = !Shifts.NightWatch;
            if (!RequestSlot(p, Slot.Night, on ? ShiftRules.Guard : ShiftRules.None)) return false;
            p?.Message(MessageHud.MessageType.Center, on ? $"{VName}: night watch" : $"{VName}: off the night watch");
            return true;
        }

        /// <summary>From the settlement's stone, once: the shifts of someone hired before there were any (NightWatch.Settle).</summary>
        internal void SendShifts(ShiftRules.Slots s) => m_nview.InvokeRPC(ShiftsRpc, s.Day, s.Evening, s.Night, s.Help);

        private void RegisterShifts()
        {
            m_nview.Register<int, int>(SlotRpc, RPC_SetSlot);
            m_nview.Register<int, int, int, int>(ShiftsRpc, RPC_SetShifts);
        }

        private void RPC_SetSlot(long sender, int slot, int job)
        {
            if (m_nview.IsOwner() && (Slot)slot != Slot.Day) SetSlotHere((Slot)slot, job);
        }

        /// <summary>Sets one slot, on the game that runs them.</summary>
        internal void SetSlotHere(Slot slot, int job)
        {
            if (IsRunHere) ApplyShifts(With(Shifts, slot, job, Zdo));
        }

        /// <summary>The same for one nobody has loaded, in the saved data (FarOrders).</summary>
        internal static void SetSlotUnloaded(ZDO z, Slot slot, int job)
        {
            if (z == null || !z.IsValid()) return;
            ShiftRules.Slots was = ShiftsOf(z), s = With(was, slot, job, z);
            if (!z.IsOwner()) z.SetOwner(Net.MyUid); // nobody runs it
            WriteShifts(z, was, s);
        }

        private static ShiftRules.Slots With(ShiftRules.Slots s, Slot slot, int job, ZDO z)
        {
            job = job >= 0 && job < JobCount ? (int)Choosable(job) : ShiftRules.None;
            switch (slot)
            {
                case Slot.Day: return job >= 0 ? ShiftRules.SetDay(s, job) : s;
                case Slot.Evening: return ShiftRules.SetEvening(s, job);
                case Slot.Night: return ShiftRules.SetNight(s, job == ShiftRules.Guard, z.GetInt(K_DayJob, ShiftRules.None));
                case Slot.Help: return ShiftRules.SetHelp(s, job);
                default: return s;
            }
        }

        private void RPC_SetShifts(long sender, int day, int evening, int night, int help)
        {
            if (!m_nview.IsOwner() || !BeforeShifts) return; // set by hand meanwhile: that counts
            var s = new ShiftRules.Slots { Day = day, Evening = evening, Night = night, Help = help };
            if (ShiftRules.Legal(s)) ApplyShifts(s);
        }

        /// <summary>On the game that runs them: a new day job (a player's pick, or a newcomer's trade).</summary>
        private void SetDayJob(int job)
        {
            if (job < 0 || job >= JobCount) return;
            ApplyShifts(ShiftRules.SetDay(Shifts, (int)Choosable(job)));
        }

        private void ApplyShifts(ShiftRules.Slots s)
        {
            ShiftRules.Slots was = Shifts;
            WriteShifts(Zdo, was, s);
            if (was.Equals(s)) return;
            LeaveJob();
            m_scheduler.Reset();
            SetStatus("");
            ApplyModeToAI();
        }

        private static void WriteShifts(ZDO z, ShiftRules.Slots was, ShiftRules.Slots s)
        {
            if (s.Holds(ShiftRules.Priest) && !was.Holds(ShiftRules.Priest)) Faith.JobSet(z, ShiftRules.Priest);
            if (s.NightWatch && was.Day >= 0) z.Set(K_DayJob, was.Day);
            z.Set(K_Job, s.NightWatch ? ShiftRules.Guard : s.Day);
            z.Set(K_Evening, s.Evening);
            z.Set(K_Night, s.Night);
            z.Set(K_Help, s.Help);
            if (s.Evening != was.Evening) z.Set(K_EveningsOff, 0); // a new start; Needs looks again soon
        }

        /// <summary>The day job of a new hire until you give them another: open in any settlement, a Camp too.</summary>
        private const JobType FirstJob = JobType.Gatherer;

        /// <summary>From the hire: shifts of their own from the first day, so nobody takes them for one from before.</summary>
        private void StartShifts()
        {
            if (Zdo.GetInt(K_Evening, ShiftRules.Unset) != ShiftRules.Unset) return;
            ApplyShifts(ShiftRules.SetNight(ShiftRules.SetEvening(ShiftRules.SetDay(Shifts, (int)FirstJob), ShiftRules.None), false, ShiftRules.None));
        }

        /// <summary>After a night in bed: rested, and a heavy sleeper wakes happy. On the game that runs them.</summary>
        internal void WakeRested()
        {
            m_food.MakeRested();
            if (IsRunHere && Traits.Has(this, Traits.T.HeavySleeper)) Mood.Add(this, Mood.Slept, "slept well", 10f, 2f);
        }

        // ---------- in words ----------

        /// <summary>"Farmer, Bailiff in the evening", for a panel.</summary>
        internal string ShiftText(bool help = true) => ShiftText(Shifts, help);

        internal static string ShiftText(ShiftRules.Slots s, bool help)
        {
            var parts = new List<string>();
            if (s.Day >= 0) parts.Add(JobName((JobType)s.Day));
            else parts.Add("Night guard");
            if (s.Evening >= 0 && s.Evening != (s.Day >= 0 ? s.Day : ShiftRules.Guard)) parts.Add(JobName((JobType)s.Evening) + " in the evening");
            else if (s.Evening >= 0) parts[0] += ", evenings too";
            if (help && s.Help >= 0) parts.Add("helps the " + JobName((JobType)s.Help).ToLowerInvariant());
            return string.Join(", ", parts);
        }

        /// <summary>What a slot shows: a job's name, "Free" or "Bed".</summary>
        internal string SlotText(Slot slot) => SlotText(Shifts, slot);

        internal static string SlotText(ShiftRules.Slots s, Slot slot)
        {
            int j = slot == Slot.Day ? s.Day : slot == Slot.Evening ? s.Evening : slot == Slot.Night ? s.Night : s.Help;
            return j >= 0 ? JobName((JobType)j) : slot == Slot.Evening ? "Free" : slot == Slot.Help ? "Nobody" : "Bed";
        }
    }
}
