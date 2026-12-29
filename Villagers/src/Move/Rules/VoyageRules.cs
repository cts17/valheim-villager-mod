using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>A ship under way by the clock: where along her route she is. No game code here.</summary>
    internal sealed class SeaLine
    {
        private readonly List<SeaPoint> m_p;
        private readonly float[] m_at; // metres to each point
        public float Length => m_at[m_at.Length - 1];
        public List<SeaPoint> Points => m_p;

        public SeaLine(List<SeaPoint> points)
        {
            m_p = points;
            m_at = new float[Math.Max(1, points.Count)];
            for (int i = 1; i < points.Count; i++) m_at[i] = m_at[i - 1] + points[i - 1].To(points[i]);
        }

        /// <summary>The spot this many metres along, and the way her bow points there.</summary>
        public void Spot(float along, out float x, out float z, out float heading)
        {
            along = Math.Max(0f, Math.Min(Length, along));
            int i = 1;
            while (i < m_p.Count - 1 && m_at[i] < along) i++;
            if (m_p.Count < 2) { x = m_p[0].X; z = m_p[0].Z; heading = 0f; return; }
            SeaPoint a = m_p[i - 1], b = m_p[i];
            float leg = m_at[i] - m_at[i - 1], t = leg <= 0f ? 1f : (along - m_at[i - 1]) / leg;
            x = a.X + (b.X - a.X) * t;
            z = a.Z + (b.Z - a.Z) * t;
            heading = RouteFollower.Bearing(a, b);
            // round the bends, not on the spot: blended over the last 20 m before one
            float left = m_at[i] - along;
            if (i < m_p.Count - 1 && left < 20f)
                heading = HelmRules.Wrap(heading + HelmRules.Off(heading, RouteFollower.Bearing(b, m_p[i + 1])) * 0.5f * (1f - left / 20f));
            float gone = along - m_at[i - 1];
            if (i > 1 && gone < 20f)
                heading = HelmRules.Wrap(heading + HelmRules.Off(heading, RouteFollower.Bearing(m_p[i - 2], a)) * 0.5f * (1f - gone / 20f));
        }

        /// <summary>How far along the nearest part of the route is, no more than 'back' behind and 'ahead' before where she was.</summary>
        public float Along(float x, float z, float was, float back = 60f, float ahead = 400f)
        {
            float best = float.MaxValue, at = was;
            for (int i = 1; i < m_p.Count; i++)
            {
                if (m_at[i] < was - back || m_at[i - 1] > was + ahead) continue;
                SeaPoint a = m_p[i - 1], b = m_p[i];
                float dx = b.X - a.X, dz = b.Z - a.Z, len = dx * dx + dz * dz;
                float t = len <= 0f ? 0f : Math.Max(0f, Math.Min(1f, ((x - a.X) * dx + (z - a.Z) * dz) / len));
                float ex = a.X + dx * t - x, ez = a.Z + dz * t - z, d = ex * ex + ez * ez;
                if (d >= best) continue;
                best = d;
                at = m_at[i - 1] + (m_at[i] - m_at[i - 1]) * t;
            }
            return at;
        }

        public static List<SeaPoint> Reversed(List<SeaPoint> way)
        {
            var back = new List<SeaPoint>(way.Count);
            // a point's Room is that of the leg from it: on the way back the leg starts at its other end
            for (int i = way.Count - 1; i >= 0; i--) back.Add(new SeaPoint(way[i].X, way[i].Z, i > 0 ? way[i - 1].Room : way[0].Room));
            return back;
        }
    }
}
