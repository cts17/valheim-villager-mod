using UnityEngine;

namespace Villagers
{
    /// <summary>Distances on the ground, ignoring height.</summary>
    internal static class Geo
    {
        public static float FlatLen(Vector3 v) { v.y = 0f; return v.magnitude; }
        public static float FlatDist(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
    }
}
