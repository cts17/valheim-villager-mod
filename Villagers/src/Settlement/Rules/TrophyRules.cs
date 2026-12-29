using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// The Barracks' trophy wall: which trophies count, how they're saved on a guard, and how much harder the guard hits for
    /// them. A creature's own trophy counts against that creature, a boss's against everything. No game in here, so the
    /// tests can run it.
    /// </summary>
    internal static class TrophyRules
    {
        /// <summary>As saved: each kind once, always in the same order, so an unchanged wall is the same text.</summary>
        public static string Save(IEnumerable<string> trophies)
        {
            var kinds = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string t in trophies) if (!string.IsNullOrEmpty(t)) kinds.Add(t);
            return string.Join(",", kinds);
        }

        public static string[] Read(string saved) =>
            string.IsNullOrEmpty(saved) ? Array.Empty<string>() : saved.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

        public static bool IsBoss(string trophy, string[] bosses) => Array.IndexOf(bosses, trophy) >= 0;

        /// <summary>
        /// A guard's hit times this. The shares are added up, not multiplied: one creature's trophy and all seven bosses' at
        /// the usual 10 % and 2 % make 24 %.
        /// </summary>
        /// <param name="wall">What hangs there, each kind once.</param>
        /// <param name="drops">The trophies the creature that's hit can drop.</param>
        public static float Factor(string[] wall, ICollection<string> drops, string[] bosses, float perCreature, float perBoss)
        {
            float f = 1f;
            bool its = false;
            foreach (string t in wall)
            {
                if (IsBoss(t, bosses)) f += Math.Max(0f, perBoss);
                else if (!its && drops != null && drops.Contains(t)) its = true; // a creature with two trophies counts once
            }
            return its ? f + Math.Max(0f, perCreature) : f;
        }

        /// <summary>
        /// A sign's face as it should read now, or null when it's fine. The face is saved as text, so one hung when the
        /// Barracks were still called the Guardhouse goes on saying that.
        /// </summary>
        public static string NewFace(string face, string now)
        {
            const string old = "Guardhouse";
            if (string.IsNullOrEmpty(face) || face == now) return null;
            return face == old || face.StartsWith(old + "\n", StringComparison.Ordinal) ? now : null;
        }
    }
}
