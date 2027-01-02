using System;

namespace Villagers
{
    /// <summary>One piece of a building, in metres from the building's middle on the ground. Height 0 is the ground.</summary>
    internal struct PlanPart
    {
        /// <summary>The most pieces one building may have.</summary>
        public const int Most = 5000;

        public string Prefab;
        public float X, Y, Z;
        public float Qx, Qy, Qz, Qw;
        public float Sx, Sy, Sz;

        public bool Scaled => Math.Abs(Sx - 1f) + Math.Abs(Sy - 1f) + Math.Abs(Sz - 1f) > 0.01f;
    }
}
