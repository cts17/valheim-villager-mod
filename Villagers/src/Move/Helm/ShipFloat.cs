using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// How high a ship lies when the game's own physics doesn't carry her: on the water as it is at that moment, waves too, as
    /// deep as she'd float by herself. So nothing jumps when she's handed over to the physics, or taken back.
    /// </summary>
    internal static class ShipFloat
    {
        private const float Unseen = -0.4f; // for a ship nobody has loaded, or whose own numbers make no sense
        private const float Lean = 0.6f;    // of the slope of the waves

        private static readonly Dictionary<int, WaterVolume[]> s_water = new Dictionary<int, WaterVolume[]>();
        internal static void ResetWorld() => s_water.Clear();

        private static float Level => ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;

        /// <summary>For a ship that isn't loaded.</summary>
        public static float Calm => Level + Unseen;

        /// <summary>From the water up to the ship's origin, once her lift and her weight balance (Ship.CustomFixedUpdate).</summary>
        private static float Rest(Ship ship)
        {
            if (ship.m_body == null || ship.m_force <= 0f) return Unseen;
            float sunk = Mathf.Clamp01(-Physics.gravity.y / (50f * ship.m_force)) * ship.m_forceDistance;
            float rest = ship.m_waterLevelOffset - sunk - ship.m_body.centerOfMass.y;
            return rest > -3f && rest < 1f ? rest : Unseen;
        }

        private static float Water(float x, float z, ref WaterVolume volume)
        {
            float y = Floating.GetWaterLevel(new Vector3(x, Level - 1f, z), ref volume);
            return y > -1000f ? y : Level;
        }

        /// <summary>Where she lies, and how the waves tilt her, at this spot with her bow this way.</summary>
        public static void Lie(Ship ship, float x, float z, float heading, out Vector3 at, out Quaternion rot)
        {
            int id = ship.GetInstanceID();
            if (!s_water.TryGetValue(id, out WaterVolume[] w))
            {
                if (s_water.Count > 50) s_water.Clear();
                s_water[id] = w = new WaterVolume[5];
            }
            Vector3 size = ship.m_floatCollider != null ? ship.m_floatCollider.size : new Vector3(3f, 1f, 8f);
            float along = Mathf.Max(1f, size.z / 2f), side = Mathf.Max(0.5f, size.x / 2f);
            Quaternion yaw = Quaternion.Euler(0f, heading, 0f);
            Vector3 f = yaw * Vector3.forward * along, r = yaw * Vector3.right * side;
            float mid = Water(x, z, ref w[0]), bow = Water(x + f.x, z + f.z, ref w[1]), stern = Water(x - f.x, z - f.z, ref w[2]);
            float right = Water(x + r.x, z + r.z, ref w[3]), left = Water(x - r.x, z - r.z, ref w[4]);
            at = new Vector3(x, (mid + bow + stern + right + left) / 5f + Rest(ship), z);
            rot = yaw * Quaternion.Euler(-Mathf.Atan2(bow - stern, along * 2f) * Mathf.Rad2Deg * Lean, 0f, Mathf.Atan2(right - left, side * 2f) * Mathf.Rad2Deg * Lean);
        }

        /// <summary>Moves a ship held by this game to a spot; up or down she's eased, so a small difference isn't seen.</summary>
        public static void Move(Ship ship, float x, float z, float heading, float dt)
        {
            Lie(ship, x, z, heading, out Vector3 at, out Quaternion rot);
            Transform t = ship.transform;
            float off = at.y - t.position.y;
            at.y = t.position.y + off * (1f - Mathf.Exp(-5f * dt));
            t.position = at;
            t.rotation = Quaternion.Slerp(t.rotation, rot, 1f - Mathf.Exp(-5f * dt));
        }
    }
}
