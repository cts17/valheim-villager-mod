// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Villagers
{
    internal enum Trouble { None, Late, Lost, Wounded }

    /// <summary>
    /// A trip to a work camp, in sums: how long the way is, what a crew eats, how much they bring, what can go wrong. A player
    /// picks 1 to 5 days of work; the way there and back comes on top.
    /// </summary>
    internal static class TripPlanRules
    {
        public const int MostDays = 5;
        public const float SeaSpeed = 6f;     // metres a second, by the clock
        public const float CartSpeed = 3f;
        public const float CartDetour = 1.3f; // a cart goes round things: this much longer than the straight line
        public const int FoodsADay = 3;
        public const float NoMead = 0.9f;     // the load without a single mead along
        public const float LateDays = 0.5f;   // trouble that costs time
        public const float LostShare = 0.25f; // trouble that costs load

        public static int Days(int days) => days < 1 ? 1 : days > MostDays ? MostDays : days;

        /// <summary>Seconds one way. metres: along the route by sea, or straight to the camp for a cart.</summary>
        public static float Travel(float metres, bool sea) => metres <= 0f ? 0f : sea ? metres / SeaSpeed : metres * CartDetour / CartSpeed;

        /// <summary>Days from setting off to being back.</summary>
        public static float Total(int days, float oneWay, float daySeconds) => Days(days) + 2f * Math.Max(0f, oneWay) / Math.Max(1f, daySeconds);

        private static int Up(double x) => (int)Math.Ceiling(x - 0.001);

        /// <summary>Foods for everyone, guards and travel included.</summary>
        public static int Foods(int people, float total) => Math.Max(0, people) * Up(FoodsADay * (double)total);

        /// <summary>Meads for everyone; they go without if there are none.</summary>
        public static int Meads(int people, float total) => Math.Max(0, people) * Up(total);

        /// <summary>What the load is worth with this many of the meads along: 0.9 with none, 1 with all.</summary>
        public static float MeadFactor(int took, int need) => need <= 0 ? 1f : NoMead + (1f - NoMead) * Math.Min(1f, Math.Max(0, took) / (float)need);

        /// <summary>The chance of trouble on the whole trip. harsh: the Swamp or a later biome. calm: the camp's own share (CampGrowth).</summary>
        public static float Chance(float total, bool harsh, int guards, float calm)
        {
            double day = (harsh ? 0.12 : 0.04) * Math.Pow(2.0 / 3.0, Math.Max(0, guards)) * calm;
            return (float)(1.0 - Math.Pow(1.0 - Math.Min(1.0, Math.Max(0.0, day)), Math.Max(0f, total)));
        }

        /// <summary>What goes wrong. roll and which: two throws from 0 to 1.</summary>
        public static Trouble Roll(float chance, float roll, float which) =>
            roll >= chance ? Trouble.None : which < 1f / 3f ? Trouble.Late : which < 2f / 3f ? Trouble.Lost : Trouble.Wounded;

        /// <summary>How many more of an item go in, with this many slots for the load and what's in them already.</summary>
        public static int Room(IDictionary<string, int> load, Func<string, int> stack, string item, int slots)
        {
            int used = 0;
            foreach (KeyValuePair<string, int> kv in load)
                if (kv.Key != item && kv.Value > 0) used += Slots(kv.Value, stack(kv.Key));
            load.TryGetValue(item, out int had);
            return Math.Max(0, (slots - used) * Math.Max(1, stack(item)) - had);
        }

        private static int Slots(int n, int stack) => (n + Math.Max(1, stack) - 1) / Math.Max(1, stack);

        /// <summary>A worker's share of the vehicle's slots, one at least.</summary>
        public static int Share(int slots, int workers) => Math.Max(1, slots / Math.Max(1, workers));

        /// <summary>"1 h 5 min", "40 min".</summary>
        public static string Time(float seconds)
        {
            int m = Math.Max(1, (int)Math.Ceiling(seconds / 60f - 0.01f));
            return m < 60 ? $"{m} min" : m % 60 == 0 ? $"{m / 60} h" : $"{m / 60} h {m % 60} min";
        }

        public static string DaysText(int days) => days == 1 ? "1 day" : $"{days} days";
    }

    /// <summary>
    /// A camp grows by the days its crews work there: from a campsite to a work camp to a lodge. It also gets to be good at the
    /// kind of work done there most.
    /// </summary>
    internal sealed class CampGrowth
    {
        public const int Kinds = 5;
        public const float CampAt = 8f, LodgeAt = 25f; // worker-days: 4 miners for 2 days are 8
        public const float KnownAt = 10f;                // of one kind, to be known for it
        public const float KnownFor = 0.1f;

        public readonly float[] Days = new float[Kinds]; // by kind: ore, wood, gathering, game, fish

        public float Total => Days.Sum();
        public int Stage => Total >= LodgeAt - 0.01f ? 2 : Total >= CampAt - 0.01f ? 1 : 0;
        public static string StageAt(int stage) => stage >= 2 ? "Lodge" : stage == 1 ? "Work camp" : "Campsite";
        public string StageName => StageAt(Stage);
        /// <summary>Worker-days to the next stage; 0 at the last.</summary>
        public float ToNext => Stage == 2 ? 0f : (Stage == 1 ? LodgeAt : CampAt) - Total;

        /// <summary>The kind it's known for, or -1.</summary>
        public int Known
        {
            get
            {
                int best = 0;
                for (int k = 1; k < Kinds; k++) if (Days[k] > Days[best]) best = k;
                return Days[best] >= KnownAt - 0.01f ? best : -1;
            }
        }

        private static readonly string[] s_names = { "Mining", "Lumber", "Foraging", "Hunting", "Fishing" };

        /// <summary>"Campsite", "Lumber camp", "Mining lodge".</summary>
        public string Name => Known < 0 ? StageName : $"{s_names[Known]} {(Stage == 2 ? "lodge" : "camp")}";

        public float LoadFactor(int kind) => 1f + 0.1f * Stage + (kind >= 0 && kind == Known ? KnownFor : 0f);
        /// <summary>What's left of the chance of trouble.</summary>
        public float Calm => Stage == 2 ? 0.5f : Stage == 1 ? 0.75f : 1f;

        public void Add(int kind, float days) { if (kind >= 0 && kind < Kinds && days > 0f) Days[kind] += days; }

        public static CampGrowth Parse(string s)
        {
            var g = new CampGrowth();
            string[] f = (s ?? "").Split('_');
            for (int i = 0; i < f.Length && i < Kinds; i++)
                if (float.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float d) && d > 0f && d < 1e6f) g.Days[i] = d;
            return g;
        }

        public override string ToString() => string.Join("_", Days.Select(d => d.ToString("0.##", CultureInfo.InvariantCulture)));
    }
}
