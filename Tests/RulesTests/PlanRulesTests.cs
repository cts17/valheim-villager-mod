using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>The Zones map's drawing of pieces from above.</summary>
    internal static class PlanRulesTests
    {
        private static HashSet<int> Draw(float[] x, float[] y, float grow, out int corners)
        {
            float[] hx = new float[2 * x.Length + 2], hy = new float[2 * x.Length + 2];
            corners = PlanRules.Hull(x, y, x.Length, hx, hy);
            var got = new HashSet<int>();
            PlanRules.Fill(hx, hy, corners, 20, grow, 1f, (i, rim) => got.Add(i));
            return got;
        }

        private static void StraightBox()
        {
            // top and bottom of an upright box fall on the same four corners
            HashSet<int> got = Draw(new float[] { 2, 6, 2, 6, 2, 6, 2, 6 }, new float[] { 3, 3, 5, 5, 3, 3, 5, 5 }, 0f, out int n);
            T.Eq(4, n, "corners");
            T.Eq(8, got.Count, "4 x 2 pixels");
            T.True(got.Contains(3 * 20 + 2) && got.Contains(4 * 20 + 5), "in the right place");
        }

        private static void TurnedBox()
        {
            // a square on its corner covers half of the box round it
            HashSet<int> got = Draw(new float[] { 10, 18, 10, 2 }, new float[] { 2, 10, 18, 10 }, 0f, out int n);
            T.Eq(4, n, "corners");
            T.True(Math.Abs(got.Count - 128) <= 16, "about 128 pixels, got " + got.Count);
            T.False(got.Contains(3 * 20 + 3), "its corners stay clear");
        }

        private static void ThinWall()
        {
            HashSet<int> got = Draw(new float[] { 2f, 12f, 2f, 12f }, new float[] { 5.7f, 5.7f, 5.9f, 5.9f }, 0.5f, out _);
            for (int x = 2; x < 12; x++) T.True(got.Contains(5 * 20 + x) || got.Contains(6 * 20 + x), "no gap at " + x);
        }

        private static void OffThePicture()
        {
            T.Eq(400, Draw(new float[] { -50, 70, 70, -50 }, new float[] { -50, -50, 70, 70 }, 0.5f, out _).Count, "a huge one fills it");
            T.Eq(0, Draw(new float[] { 30, 40, 40, 30 }, new float[] { 5, 5, 9, 9 }, 0.5f, out _).Count, "one beside it draws nothing");
            T.Eq(0, Draw(new float[] { 5, 5, 5, 5 }, new float[] { 5, 5, 5, 5 }, 0.5f, out _).Count, "a point draws nothing");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("plan: a straight box", StraightBox));
            to.Add(new KeyValuePair<string, Action>("plan: a turned box keeps its angle", TurnedBox));
            to.Add(new KeyValuePair<string, Action>("plan: a thin wall has no gaps", ThinWall));
            to.Add(new KeyValuePair<string, Action>("plan: past the picture's edges", OffThePicture));
        }
    }
}
