// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>One walk of a job to one place: where to, since when, and how close it has come.</summary>
    internal struct TripClock
    {
        public bool On;       // false before the first walk and once one was given up: the next is a new trip
        public int Key;       // what it walks to (an object's id; 0: only a place)
        public float X, Y, Z; // the place, as last asked for
        public float Since;
        public float Best;    // the nearest it has come (flat metres), and when that last got better
        public float BestAt;
        public float SeenAt;  // when the job last asked for this walk
        public float Limit;   // seconds the whole trip may take
    }

    /// <summary>When a job's walk is a new trip, and when it's given up.</summary>
    internal static class TripRules
    {
        /// <summary>Given up after this long without coming any closer.</summary>
        public const float NoCloserFor = 25f;
        /// <summary>Closer counts from this many metres.</summary>
        public const float CloserBy = 0.5f;
        /// <summary>The whole trip, however well it goes: this long, or longer for a long way (at a slow walk).</summary>
        public const float Whole = 120f, WholePerMetre = 1.2f;
        /// <summary>Not asked for in this long (a fight, a meal, the night): it starts over.</summary>
        public const float Forgotten = 30f;

        /// <summary>
        /// Goes on with the trip, or starts a new one: for another thing, after giving up, or after a long break. byPlace: the
        /// place counts as well as the thing (a spot in a field), so the next spot is a trip of its own. True when new.
        /// </summary>
        public static bool Begin(ref TripClock t, int key, bool byPlace, float x, float y, float z, float dist, float now)
        {
            float dx = x - t.X, dy = y - t.Y, dz = z - t.Z;
            bool fresh = !t.On || key != t.Key || now - t.SeenAt > Forgotten || (byPlace && dx * dx + dy * dy + dz * dz > 0.09f);
            if (fresh)
            {
                t.On = true;
                t.Key = key;
                t.Since = t.BestAt = now;
                t.Best = dist;
                t.Limit = Math.Max(Whole, dist * WholePerMetre);
            }
            t.X = x; t.Y = y; t.Z = z;
            t.SeenAt = now;
            return fresh;
        }

        /// <summary>Notes how far there is still to go. True when that's closer than ever on this trip.</summary>
        public static bool Closer(ref TripClock t, float dist, float now)
        {
            if (dist >= t.Best - CloserBy) return false;
            t.Best = dist;
            t.BestAt = now;
            return true;
        }

        /// <summary>There (for as long as it stands there), so the time starts again if it's moved off.</summary>
        public static void Arrived(ref TripClock t, float now) => t.Since = t.BestAt = now;

        public static bool Overdue(in TripClock t, float now) =>
            now - Math.Max(t.Since, t.BestAt) > NoCloserFor || now - t.Since > t.Limit;
    }
}
