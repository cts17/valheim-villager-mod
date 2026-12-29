using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A ship coming home to a place another ship has taken lies beside it instead. Of two that both left from there, the one
    /// with the lower id keeps it.
    /// </summary>
    internal static class ShipBerth
    {
        private static readonly Dictionary<int, Vector3> s_sizes = new Dictionary<int, Vector3>();
        private static int s_solid;

        private static Vector3 SizeOf(int prefab)
        {
            if (s_sizes.TryGetValue(prefab, out Vector3 size)) return size;
            Ship s = ZNetScene.instance != null && ZNetScene.instance.GetPrefab(prefab) is GameObject go && go != null ? go.GetComponent<Ship>() : null;
            if (s == null) return new Vector3(4f, 1f, 10f);
            return s_sizes[prefab] = s.m_floatCollider != null ? s.m_floatCollider.size : new Vector3(4f, 1f, 10f);
        }

        private static Berth Of(ZDO z, Vector3 at, float heading)
        {
            Vector3 size = SizeOf(z.GetPrefab());
            return new Berth(at.x, at.z, heading, size.x, size.z);
        }

        /// <summary>Every place taken near here: ships lying there, and those that come back there and keep it.</summary>
        private static List<Berth> Taken(ZDO mine, Vector3 near)
        {
            var seen = new HashSet<ZDOID> { mine.m_uid };
            var l = new List<Berth>();
            IEnumerable<ZDO> all = Ship.Instances.OfType<Ship>().Where(s => s).Select(ShipCourse.ZdoOf);
            if (Net.IsServer) all = all.Concat(Expedition.EveryShip());
            foreach (ZDO z in all)
            {
                if (z == null || !z.IsValid() || !seen.Add(z.m_uid)) continue;
                int what = ShipVoyage.Purpose(z);
                bool out1 = what == ShipVoyage.Out || what == ShipVoyage.Home || what == ShipVoyage.Back || (z.GetBool(Expedition.K_VehAway, false) && !CargoRun.AtHome(z));
                if (what == ShipVoyage.Fetch) continue;
                Vector3 at = out1 ? z.GetVec3(Expedition.K_VehHome, z.GetPosition()) : z.GetPosition();
                if (Geo.FlatDist(at, near) > 120f || (out1 && z.m_uid.CompareTo(mine.m_uid) > 0)) continue;
                l.Add(Of(z, at, out1 ? z.GetVec3(Expedition.K_VehRot, Vector3.zero).y : z.GetRotation().eulerAngles.y));
            }
            return l;
        }

        private static bool Deep(Berth b)
        {
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            Quaternion rot = Quaternion.Euler(0f, b.Heading, 0f);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 p = new Vector3(b.X, water, b.Z) + rot * Vector3.forward * (b.Long / 2f * i);
                float y;
                if (!ZoneSystem.instance.IsZoneLoaded(p) || !ZoneSystem.instance.GetGroundHeight(p, out y)) y = WorldGenerator.instance != null ? WorldGenerator.instance.GetHeight(p.x, p.z) : water;
                if (y > water - 1.5f) return false;
            }
            if (s_solid == 0) s_solid = LayerMask.GetMask("piece", "static_solid", "Default");
            return !Physics.CheckBox(new Vector3(b.X, water, b.Z), new Vector3(b.Wide / 2f, 0.8f, b.Long / 2f), rot, s_solid, QueryTriggerInteraction.Ignore);
        }

        /// <summary>As she comes in: the place she goes to is written on her, another one when hers is taken.</summary>
        public static void Settle(ZDO z, SeaLine line)
        {
            if (z == null || CartRoad.IsCart(z) || ZoneSystem.instance == null) return;
            Vector3 home = z.GetVec3(Expedition.K_VehHome, z.GetPosition()), rot = z.GetVec3(Expedition.K_VehRot, Vector3.zero);
            Berth own = Of(z, home, rot.y);
            List<Berth> taken = Taken(z, home);
            // round her own place where the dock is loaded to look at, else back along the way she came, which is open water
            var others = new List<Berth>();
            if (ZoneSystem.instance.IsZoneLoaded(home)) others.AddRange(BerthRules.Around(own));
            if (line != null)
                for (float back = 10f; back < Mathf.Min(150f, line.Length); back += 5f)
                {
                    line.Spot(line.Length - back, out float x, out float zz, out _);
                    others.Add(own.At(x, zz));
                }
            if (!BerthRules.Pick(own, taken, others, Deep, out Berth at) || (at.X == own.X && at.Z == own.Z)) return;
            z.Set(Expedition.K_VehHome, new Vector3(at.X, home.y, at.Z));
        }
    }
}
