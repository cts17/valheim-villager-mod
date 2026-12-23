using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Formations for villagers following you. A column (single file) on a cleared path or under a roof, a
    /// wedge behind you in the open, and a ring around you once you stop (under a roof they stay in line). Each follower
    /// takes a slot by its place among your followers, FollowDistance or more from you. A column walks in your footsteps,
    /// so it goes round corners and through doors as you did; so does anyone whose slot is behind a wall, over a cliff or
    /// in the water. One that has stopped, or that you walk up to, stands until you've gone on (FollowRules).
    /// Far from you (over 30 m) or in a fight, the usual following and fighting take over.
    /// </summary>
    internal static class Formation
    {
        public enum Shape { Wedge, Column, Ring, Spread }

        private class OwnerState
        {
            public float MovedAt; public Vector3 Forward = Vector3.forward; public Shape Shape; public float ShapeAt;
            public readonly List<Villager> Group = new List<Villager>(); // this owner's followers, by id; made once a frame
            public int GroupFrame = -1;
            public readonly List<Vector3> Trail = new List<Vector3>(); // your footsteps, the newest last
        }

        /// <summary>One follower's standing still and its look at its slot, kept on the villager.</summary>
        internal sealed class Footing
        {
            public float Held = -1f;   // see FollowRules.Stands
            public float At = -100f;   // when it was last following or standing here
            public int Form;           // the shape picked on the wheel when it stopped
            public bool Open;          // its slot can be reached in the open
            public float LookAt;
        }

        private const float TrailStep = 0.5f, TrailBreak = 8f;
        private const int TrailMost = 100;

        /// <summary>How far off your companions keep (FollowDistance).</summary>
        internal static float Keep => Mathf.Clamp(VillagerConfig.FollowDistance.Value, FollowRules.Closest, 15f);

        /// <summary>How far apart two companions out with you can be and still talk: right across the ring.</summary>
        internal static float TalkReach => 2f * Keep + 2f;
        private static readonly Comparison<Villager> ById = (a, b) => a.Zdo.m_uid.ID.CompareTo(b.Zdo.m_uid.ID);
        private static readonly Dictionary<long, OwnerState> s_owners = new Dictionary<long, OwnerState>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_owners.Clear();
        }



        public static Shape Current(long ownerId) => s_owners.TryGetValue(ownerId, out OwnerState s) ? s.Shape : Shape.Wedge;

        /// <summary>Its pack is open or it was just called to you: it stays by you until you go on.</summary>
        internal static void Stay(Villager v)
        {
            Player owner = v.FindOwnerPlayer();
            if (owner == null) return;
            v.Footing.At = Time.time;
            v.Footing.Form = Orders.Form(v);
            if (v.Footing.Held < 0f) v.Footing.Held = Vector3.Distance(owner.transform.position, v.transform.position);
        }

        /// <summary>Walks the villager to its slot, or has it stand. False when the game's own following should bring it nearer.</summary>
        public static bool Tick(Villager v, float dt)
        {
            Player owner = v.FindOwnerPlayer();
            if (owner == null || owner.IsDead()) return false;
            Vector3 op = owner.transform.position;
            Vector3 me = v.transform.position;
            float toOwner = Vector3.Distance(op, me);
            if (toOwner > 30f) return false;
            float keep = Keep;
            if (!VillagerConfig.Formations.Value || owner.IsAttached() || owner.InWater())
            {
                // the game's own following comes within 3 m: stop it sooner
                if (toOwner > keep) return false;
                Stand(v, op);
                return true;
            }

            if (!s_owners.TryGetValue(v.OwnerId, out OwnerState st)) s_owners[v.OwnerId] = st = new OwnerState();
            List<Villager> group = st.Group;
            if (st.GroupFrame != Time.frameCount)
            {
                st.GroupFrame = Time.frameCount;
                group.Clear();
                foreach (Villager o in Villager.Instances)
                    if (o != null && o.IsValid && o.OwnerId == v.OwnerId && o.CurrentMode == Villager.Mode.Follow && !o.IsDown) group.Add(o);
                group.Sort(ById);
                Step(st.Trail, op);
            }
            int idx = group.IndexOf(v);
            int n = group.Count;
            if (idx < 0) return false;

            Vector3 vel = owner.GetVelocity();
            vel.y = 0f;
            bool moving = vel.magnitude > 1f;
            if (moving) { st.MovedAt = Time.time; st.Forward = vel.normalized; }
            bool stopped = Time.time - st.MovedAt > 1.5f;
            if (Time.time - st.ShapeAt > 1f)
            {
                st.ShapeAt = Time.time;
                if (stopped) st.Shape = Roofed(op) ? Shape.Column : Shape.Ring;
                else if (moving) st.Shape = OnPath(op) ? Shape.Column : Shape.Wedge;
            }

            // a shape picked on the wheel holds until you pick Auto again.
            int forced = Orders.Form(v);
            Shape shape = forced == 1 ? Shape.Wedge : forced == 2 ? Shape.Column : forced == 3 ? Shape.Ring : forced == 4 ? Shape.Spread : st.Shape;

            // standing where it stopped, or as you come up to it
            Footing f = v.Footing;
            if (Time.time - f.At > 2f || f.Form != forced) f.Held = -1f; // back from a fight or an errand, or another shape
            f.At = Time.time;
            f.Form = forced;
            Vector3 fromYou = me - op;
            fromYou.y = 0f;
            bool come = moving && Vector3.Dot(vel.normalized, fromYou.normalized) > 0.7f;
            bool found = Slot(st, f, op, me, shape, idx, n, keep, out Vector3 slot);
            Vector3 d = slot - me;
            d.y = 0f;
            float dist = d.magnitude;
            // in its place; or it has had time enough to get there and can't, but is near and not on top of you
            bool inPlace = found ? dist <= 0.9f || (Time.time - st.MovedAt > 10f && toOwner >= FollowRules.Closest && toOwner <= keep + 4f)
                : toOwner <= keep + FollowRules.Slack;
            if (Time.time - v.CalledAt < 20f && f.Held < 0f && toOwner <= keep) Stay(v); // called to your side: there it stays
            if (FollowRules.Stands(ref f.Held, toOwner, inPlace, stopped, come, keep) || (!found && inPlace))
            {
                Stand(v, op);
                return true;
            }
            if (!found) return false; // nowhere to go yet, and far off
            if (dist <= 0.9f)
            {
                v.StopMoving();
                v.m_ai.LookAt(me + st.Forward * 5f + Vector3.up * 1.5f);
                return true;
            }
            bool run = dist > 3f || vel.magnitude > 5f;
            if (dist < 6f && Mover.Clear(me + Vector3.up, slot + Vector3.up))
            {
                v.m_ai.MoveTowards(d.normalized, run && v.m_food.CanRun(dt));
                return true;
            }
            v.MoveTo(slot, 0.9f, dt);
            return true;
        }

        private static void Stand(Villager v, Vector3 lookAt)
        {
            v.StopMoving();
            v.m_ai.LookAt(lookAt + Vector3.up * 1.5f);
        }

        /// <summary>Where this follower belongs now. False when there's no such place yet (you've only just come in here).</summary>
        private static bool Slot(OwnerState st, Footing f, Vector3 op, Vector3 me, Shape shape, int idx, int n, float keep, out Vector3 slot)
        {
            if (shape != Shape.Column)
            {
                FollowRules.Place((int)shape + 1, idx, n, keep, out float back, out float side);
                slot = op - st.Forward * back + Vector3.Cross(Vector3.up, st.Forward) * side;
                bool ground = Ground(ref slot, op.y);
                if (Time.time >= f.LookAt)
                {
                    f.LookAt = Time.time + 0.7f; // not every step, or a tree in between would send it to and fro
                    f.Open = ground && !Physics.Linecast(op + Vector3.up * 1.5f, slot + Vector3.up * 1.5f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                }
                if (f.Open && ground) return true;
            }
            return Back(st.Trail, op, FollowRules.Along(idx, keep), out slot);
        }

        /// <summary>Puts a slot on the floor or ground about level with you. False over a drop, a rise too steep to see, or water.</summary>
        private static bool Ground(ref Vector3 slot, float y)
        {
            if (!Physics.Raycast(new Vector3(slot.x, y + 2.2f, slot.z), Vector3.down, out RaycastHit hit, 6.2f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            slot.y = hit.point.y;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            return slot.y > water - 0.3f;
        }

        /// <summary>Notes your footsteps. A jump in them (a portal, a dungeon door) starts them over.</summary>
        private static void Step(List<Vector3> trail, Vector3 at)
        {
            if (trail.Count > 0)
            {
                float d = Vector3.Distance(trail[trail.Count - 1], at);
                if (d < TrailStep) return;
                if (d > TrailBreak) trail.Clear();
                else if (trail.Count >= TrailMost) trail.RemoveAt(0);
            }
            trail.Add(at);
        }

        /// <summary>The spot this far back along your footsteps, and not close to where you are now (you may have turned back).</summary>
        private static bool Back(List<Vector3> trail, Vector3 op, float along, out Vector3 spot)
        {
            Vector3 last = op;
            float gone = 0f;
            for (int i = trail.Count - 1; i >= 0; i--)
            {
                gone += Vector3.Distance(last, trail[i]);
                last = trail[i];
                if (gone >= along && Vector3.Distance(last, op) >= FollowRules.Closest) { spot = last; return true; }
            }
            spot = op;
            return false;
        }

        private static bool Roofed(Vector3 pos) => Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.up, 8f, Mover.SolidMask);

        /// <summary>A cleared (path) patch of ground, or a roof overhead.</summary>
        private static bool OnPath(Vector3 pos)
        {
            if (Roofed(pos)) return true;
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
