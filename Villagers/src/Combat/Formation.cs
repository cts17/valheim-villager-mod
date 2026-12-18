using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Formations for villagers following you. A column (single file) on a cleared path or under a roof, a
    /// wedge behind you in the open, and a ring around you once you stop. Each follower takes a slot by its place among
    /// your followers. Far from you (over 30 m) or in a fight, the usual following and fighting take over.
    /// </summary>
    internal static class Formation
    {
        public enum Shape { Wedge, Column, Ring, Spread }

        private class OwnerState
        {
            public float MovedAt; public Vector3 Forward = Vector3.forward; public Shape Shape; public float ShapeAt;
            public readonly List<Villager> Group = new List<Villager>(); // this owner's followers, by id; made once a frame
            public int GroupFrame = -1;
        }
        private static readonly Comparison<Villager> ById = (a, b) => a.Zdo.m_uid.ID.CompareTo(b.Zdo.m_uid.ID);
        private static readonly Dictionary<long, OwnerState> s_owners = new Dictionary<long, OwnerState>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_owners.Clear();
        }



        public static Shape Current(long ownerId) => s_owners.TryGetValue(ownerId, out OwnerState s) ? s.Shape : Shape.Wedge;

        /// <summary>Walks the villager to its slot. False when formations don't apply right now.</summary>
        public static bool Tick(Villager v, float dt)
        {
            if (!VillagerConfig.Formations.Value) return false;
            Player owner = null;
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == v.OwnerId) { owner = p; break; }
            if (owner == null || owner.IsDead()) return false;
            Vector3 op = owner.transform.position;
            float toOwner = Vector3.Distance(op, v.transform.position);
            if (toOwner > 30f || owner.IsAttached() || owner.InWater()) return false;

            if (!s_owners.TryGetValue(v.OwnerId, out OwnerState st)) s_owners[v.OwnerId] = st = new OwnerState();
            List<Villager> group = st.Group;
            if (st.GroupFrame != Time.frameCount)
            {
                st.GroupFrame = Time.frameCount;
                group.Clear();
                foreach (Villager o in Villager.Instances)
                    if (o != null && o.IsValid && o.OwnerId == v.OwnerId && o.CurrentMode == Villager.Mode.Follow && !o.IsDown) group.Add(o);
                group.Sort(ById);
            }
            int idx = group.IndexOf(v);
            int n = group.Count;
            if (idx < 0) return false;

            Vector3 vel = owner.GetVelocity();
            vel.y = 0f;
            bool moving = vel.magnitude > 1f;
            if (moving) { st.MovedAt = Time.time; st.Forward = vel.normalized; }
            if (Time.time - st.ShapeAt > 1f)
            {
                st.ShapeAt = Time.time;
                if (!moving && Time.time - st.MovedAt > 1.5f) st.Shape = Shape.Ring;
                else if (moving) st.Shape = OnPath(op) ? Shape.Column : Shape.Wedge;
            }

            // a shape picked on the wheel holds until you pick Auto again.
            int forced = Orders.Form(v);
            Shape shape = forced == 1 ? Shape.Wedge : forced == 2 ? Shape.Column : forced == 3 ? Shape.Ring : forced == 4 ? Shape.Spread : st.Shape;

            Vector3 fwd = st.Forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 offset;
            switch (shape)
            {
                case Shape.Spread:
                    // A wide line abreast just behind you, 3.5 m apart: room to swing and to shoot past each other.
                    offset = -fwd * 2.5f + right * ((idx - (n - 1) / 2f) * 3.5f);
                    break;
                case Shape.Column:
                    offset = -fwd * (2.2f + 1.8f * idx);
                    break;
                case Shape.Ring:
                    float ang = (idx / (float)Mathf.Max(1, n)) * Mathf.PI * 2f + Mathf.PI; // start behind you
                    float r = n <= 2 ? 2.5f : 3f;
                    offset = (fwd * Mathf.Cos(ang) + right * Mathf.Sin(ang)) * r;
                    break;
                default:
                    int row = idx / 2 + 1;
                    float side = idx % 2 == 0 ? -1f : 1f;
                    offset = -fwd * (2f * row) + right * (side * 1.8f * row);
                    break;
            }
            Vector3 slot = op + offset;
            Vector3 me = v.transform.position;
            Vector3 d = slot - me;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist <= 0.9f)
            {
                v.StopMoving();
                v.m_ai.LookAt(me + (shape == Shape.Ring ? -offset : fwd) * 5f + Vector3.up * 1.5f);
                return true;
            }
            bool run = dist > 3f || vel.magnitude > 5f;
            if (dist < 15f && Mover.Clear(me + Vector3.up, slot + Vector3.up))
            {
                v.m_ai.MoveTowards(d.normalized, run && v.m_food.CanRun(dt));
                return true;
            }
            v.MoveTo(slot, 0.9f, dt);
            return true;
        }

        /// <summary>A cleared (path) patch of ground, or a roof overhead.</summary>
        private static bool OnPath(Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.up, 8f, Mover.SolidMask)) return true;
            try
            {
                Heightmap hm = Heightmap.FindHeightmap(pos);
                return hm != null && hm.IsCleared(pos); // a direct call (the game's code is opened up at build time)
            }
            catch { return false; }
        }

        public static string Name(Shape s) => s == Shape.Column ? "column" : s == Shape.Ring ? "ring" : s == Shape.Spread ? "spread out" : "wedge";

        /// <summary>The wheel's formation names, by the number kept on each follower (0 = auto).</summary>
        public static readonly string[] Choices = { "Auto", "Wedge", "Column", "Ring", "Spread out" };
    }
}
