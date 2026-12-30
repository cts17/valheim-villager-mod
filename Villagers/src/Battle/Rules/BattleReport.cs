// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Villagers
{
    /// <summary>What a frame's time is split into. Each part leaves out the parts that run inside it.</summary>
    internal enum BattlePart
    {
        Choose,   // whom to fight, where to stand, whether to back off
        Sight,    // who can be seen, a clear line for a shot
        Paths,    // path searches of ours
        Act,      // the rest of the villagers' brain: walking there, blocking, swinging
        Upkeep,   // food, gear and the like, on each villager
        Village,  // the mod's work that isn't any one villager's
        GameMind, // the game's own creature AI: raiders, simple fighters, any creature about
        GameBody, // the game moving the bodies of everyone about, you too
    }

    /// <summary>The frames of one stretch of time.</summary>
    internal class FrameLog
    {
        public const int Parts = 8;
        private readonly List<float> m_ms = new List<float>(8192);
        public readonly double[] PartMs = new double[Parts];
        public double TotalMs { get; private set; }
        public float WorstMs { get; private set; }
        public double WorstPlanMs { get; private set; } // the most our planning took in one frame
        public double GpuMs; public int GpuFrames;      // the graphics card's own time, when the game tells it
        public int Collections;                         // memory clean-ups

        public int Frames => m_ms.Count;
        public double Seconds => TotalMs / 1000.0;
        public double AverageMs => Frames > 0 ? TotalMs / Frames : 0.0;
        public double Fps => AverageMs > 0.0 ? 1000.0 / AverageMs : 0.0;

        public void Add(float ms, double[] parts)
        {
            if (!(ms > 0f)) return;
            m_ms.Add(ms);
            TotalMs += ms;
            if (ms > WorstMs) WorstMs = ms;
            if (parts == null) return;
            for (int i = 0; i < Parts && i < parts.Length; i++) PartMs[i] += parts[i];
            double plan = 0.0;
            for (int i = 0; i <= (int)BattlePart.Act && i < parts.Length; i++) plan += parts[i];
            if (plan > WorstPlanMs) WorstPlanMs = plan;
        }

        /// <summary>What this part took of a frame, on average.</summary>
        public double Part(BattlePart p) => Frames > 0 ? PartMs[(int)p] / Frames : 0.0;

        /// <summary>Our planning: the villagers' brain, all of it.</summary>
        public double Planning => Part(BattlePart.Choose) + Part(BattlePart.Sight) + Part(BattlePart.Paths) + Part(BattlePart.Act);

        /// <summary>What none of the parts account for.</summary>
        public double Rest
        {
            get
            {
                double r = AverageMs;
                for (int i = 0; i < Parts; i++) r -= Part((BattlePart)i);
                return Math.Max(0.0, r);
            }
        }

        /// <summary>The average of the slowest frame in every hundred (at least one frame).</summary>
        public double SlowestHundredth
        {
            get
            {
                if (Frames == 0) return 0.0;
                var s = new List<float>(m_ms);
                s.Sort();
                int n = Math.Max(1, (s.Count + 99) / 100);
                double sum = 0.0;
                for (int i = s.Count - n; i < s.Count; i++) sum += s[i];
                return sum / n;
            }
        }
    }

    /// <summary>One battle, as measured.</summary>
    internal class BattleResult
    {
        public int No;
        public BattleOrder Order;
        public string Version = "", Gear = "", Mode = "", End = "";
        public float HitShare;                 // the least share between Vikings in this battle
        public readonly FrameLog Calm = new FrameLog(), Full = new FrameLog(), All = new FrameLog();
        public float Seconds;
        public int RaidersUp, YoursUp;
        // how the raiders fought
        public int RaiderSwings, RaiderHits, RaiderShots, RaiderShotHits;
        public double ShotDistance;            // summed over their shots
        public double IdleShare; public int IdleLooks; // of the raiders beside someone, those who hadn't swung for 4 s
        public int YourHits;
        // armor between Vikings
        public int ArmorHits, ArmorHeld;       // Held: hits the least share made bigger
        public double ArmorBefore, ArmorAfter;
        public double ProbeMs;                 // what measuring itself took of a frame
        public readonly List<string> NotMeasured = new List<string>();
        public string Cap = "";                // a frame cap that couldn't be lifted
    }

    /// <summary>The result in words, for the console, the log and the screen.</summary>
    internal static class BattleReport
    {
        private static string N(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);
        private static string Percent(double part, double of) => of > 0.0 ? N(100.0 * part / of, "0") + "%" : "0%";

        /// <summary>One line, to compare battles by.</summary>
        public static string Short(BattleResult r)
        {
            FrameLog f = Measured(r);
            return $"{r.No}. {Sides(r)}: {N(f.Fps, "0")} frames a second (calm {N(r.Calm.Fps, "0")}), worst frame {N(f.WorstMs, "0")} ms, our planning {N(f.Planning)} ms a frame, {r.End}";
        }

        private static string Sides(BattleResult r) =>
            $"{r.Order.Raiders} raiders against {(r.Order.Yours > 0 ? $"{r.Order.Yours} ({r.Order.Brains})" : "you alone")}{(r.Order.OldArmor ? ", old armor" : "")}";

        /// <summary>The full fight, or the whole battle when there was hardly any full fight to measure.</summary>
        public static FrameLog Measured(BattleResult r) => Enough(r) ? r.Full : r.All;
        private static bool Enough(BattleResult r) => r.Full.Seconds >= 5.0;

        public static List<string> Lines(BattleResult r)
        {
            var l = new List<string>();
            FrameLog f = Measured(r);
            BattleOrder o = r.Order;
            l.Add($"Battle test {r.No}: {Sides(r)}");
            l.Add($"Villagers {r.Version}, {r.Gear} gear, archers {o.RaiderArchers} and {o.YourArchers}, PerformanceMode {r.Mode}, at least {N(r.HitShare * 100.0, "0")}% of a hit gets through{(o.Companions ? ", your companions could join in" : "")}");
            l.Add($"How it ended: {r.End}, after {N(r.Seconds, "0")} s. Standing: {r.RaidersUp} of {o.Raiders} raiders" + (o.Yours > 0 ? $", {r.YoursUp} of {o.Yours} of yours" : ""));
            if (f.Frames == 0) { l.Add("No frames were measured."); return l; }

            if (r.Calm.Frames > 0) l.Add($"Before the battle: {N(r.Calm.Fps, "0")} frames a second ({N(r.Calm.AverageMs)} ms a frame)");
            l.Add((Enough(r) ? $"Full fight ({N(f.Seconds, "0")} s, both sides at least three quarters standing): " : "Whole battle (the full fight was too short to measure by itself): ") + Speed(f));
            if (Enough(r)) l.Add("Whole battle: " + Speed(r.All));
            double ms = f.AverageMs;
            l.Add($"Where a frame of {N(ms)} ms went:");
            l.Add($"  Our planning: {N(f.Planning, "0.00")} ms ({Percent(f.Planning, ms)}), {N(f.WorstPlanMs)} ms at the most");
            l.Add($"    whom to fight and where to stand {N(f.Part(BattlePart.Choose), "0.00")}, sight checks {N(f.Part(BattlePart.Sight), "0.00")}, path searches {N(f.Part(BattlePart.Paths), "0.00")}, walking, blocking and swinging {N(f.Part(BattlePart.Act), "0.00")}");
            double other = f.Part(BattlePart.Upkeep) + f.Part(BattlePart.Village);
            l.Add($"  The mod's other work: {N(other, "0.00")} ms ({Percent(other, ms)})");
            l.Add($"  The game's simple AI: {N(f.Part(BattlePart.GameMind), "0.00")} ms ({Percent(f.Part(BattlePart.GameMind), ms)})");
            l.Add($"  The game moving bodies: {N(f.Part(BattlePart.GameBody), "0.00")} ms ({Percent(f.Part(BattlePart.GameBody), ms)})");
            l.Add($"  Everything else: {N(f.Rest, "0.00")} ms ({Percent(f.Rest, ms)}). This can't be split from here: drawing, animation, physics, sound, effects of hits, other mods, and waiting for the graphics card");
            if (f.GpuFrames > 0) l.Add($"  Graphics card: {N(f.GpuMs / f.GpuFrames)} ms a frame, at the same time as the rest");
            else l.Add("  Graphics card: the game doesn't tell its time");
            if (r.Calm.Frames > 0) l.Add($"The battle added {N(ms - r.Calm.AverageMs)} ms a frame, of which {N(f.Planning - r.Calm.Planning)} ms our planning and {N(f.Rest - r.Calm.Rest)} ms everything else");
            l.Add($"Memory clean-ups: {f.Collections}. Measuring itself: about {N(r.ProbeMs, "0.00")} ms a frame, counted in the parts above");

            string idle = r.IdleLooks > 0 ? $"; of those beside someone, {N(100.0 * r.IdleShare / r.IdleLooks, "0")}% hadn't swung for 4 s" : "";
            l.Add($"Raiders: {r.RaiderSwings} swings, {r.RaiderHits} hits on someone, blocked ones too{idle}");
            if (o.RaiderArchers > 0)
                l.Add(r.RaiderShots > 0 ? $"Raider archers: {r.RaiderShots} shots, from {N(r.ShotDistance / r.RaiderShots, "0")} m on average, {r.RaiderShotHits} hits on someone" : "Raider archers: no shots seen");
            l.Add($"Your side: {r.YourHits} hits on raiders");
            if (r.ArmorHits > 0)
                l.Add($"Armor between Vikings: {r.ArmorHits} hits, {Percent(r.ArmorAfter, r.ArmorBefore)} of the damage got through, {r.ArmorHeld} raised to the least share");
            if (r.Cap.Length > 0) l.Add("Careful: " + r.Cap);
            if (r.NotMeasured.Count > 0) l.Add("Not measured, so counted under something else: " + string.Join(", ", r.NotMeasured));
            return l;
        }

        private static string Speed(FrameLog f) =>
            $"{N(f.Fps, "0")} frames a second ({N(f.AverageMs)} ms a frame), the slowest 1 in 100 took {N(f.SlowestHundredth, "0")} ms, the worst {N(f.WorstMs, "0")} ms";
    }
}
