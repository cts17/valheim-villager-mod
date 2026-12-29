using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A crew's cart as it's pulled: held by this mod, not the physics, with the shafts in the puller's hands and the wheels on
    /// the ground, turning. The axle follows the shafts the way a real one does. Let go again it stands on its wheels, so the
    /// game's physics takes over without a jolt.
    /// </summary>
    internal static class CartHitch
    {
        /// <summary>How the cart is built, from its own prefab.</summary>
        private class Shape
        {
            public Vector3 Axle, Hitch;     // the middle of the axle and where the shafts are held, from the cart's origin
            public float Radius = 0.5f, Wide = 1.5f, Length = 2f;
            public Vector3[] At = new Vector3[0];
            public Quaternion[] Turn = new Quaternion[0];
            public float Side => Hitch.z >= Axle.z ? 1f : -1f; // which end the shafts are at
        }

        private static Shape s_shape;

        private class Look { public float Spin, Roll; public Rigidbody[] Bodies; public Villager Puller; }
        private static readonly Dictionary<int, Look> s_looks = new Dictionary<int, Look>();

        internal static void ResetWorld() { s_looks.Clear(); s_shape = null; }

        private static Look Of(Vagon cart)
        {
            int id = cart.GetInstanceID();
            if (s_looks.TryGetValue(id, out Look l)) return l;
            if (s_looks.Count > 50) s_looks.Clear();
            return s_looks[id] = new Look { Bodies = cart.GetComponentsInChildren<Rigidbody>(true) };
        }

        private static Shape Built()
        {
            if (s_shape != null) return s_shape;
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(Expedition.CartPrefab) : null;
            Vagon v = prefab != null ? prefab.GetComponent<Vagon>() : null;
            var s = new Shape { Hitch = new Vector3(0f, 0.8f, 2f) };
            if (v == null) return s;
            Transform root = v.transform;
            if (v.m_attachPoint != null) s.Hitch = root.InverseTransformPoint(v.m_attachPoint.position);
            Rigidbody[] b = v.GetComponentsInChildren<Rigidbody>(true);
            s.At = new Vector3[b.Length];
            s.Turn = new Quaternion[b.Length];
            int wheels = 0;
            float left = 0f, right = 0f, radius = 0f;
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < b.Length; i++)
            {
                s.At[i] = root.InverseTransformPoint(b[i].transform.position);
                s.Turn[i] = Quaternion.Inverse(root.rotation) * b[i].transform.rotation;
                if (b[i].transform == root) continue;
                wheels++;
                sum += s.At[i];
                left = Mathf.Min(left, s.At[i].x);
                right = Mathf.Max(right, s.At[i].x);
                foreach (Collider c in b[i].GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) radius = Mathf.Max(radius, RadiusOf(c));
            }
            if (wheels > 0) s.Axle = sum / wheels;
            if (radius > 0.15f && radius < 1.5f) s.Radius = radius;
            if (right - left > 0.5f) s.Wide = right - left;
            s.Length = Mathf.Max(0.5f, new Vector2(s.Hitch.y - s.Axle.y, s.Hitch.z - s.Axle.z).magnitude);
            return s_shape = s;
        }

        private static float RadiusOf(Collider c)
        {
            Vector3 scale = c.transform.lossyScale;
            float big = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            if (c is SphereCollider s) return s.radius * big;
            if (c is CapsuleCollider p) return p.radius * big;
            if (c is MeshCollider m && m.sharedMesh != null) { Vector3 e = m.sharedMesh.bounds.extents; return Mathf.Max(e.x, e.y, e.z) * big; }
            if (c is BoxCollider x) return Mathf.Max(x.size.x, x.size.y, x.size.z) * big / 2f;
            return 0f;
        }

        /// <summary>From the ground up to the cart's origin when it stands level.</summary>
        internal static float Lift { get { Shape s = Built(); return s.Radius - s.Axle.y; } }

        /// <summary>From the cart's origin to the shafts, along it.</summary>
        internal static float Front { get { Shape s = Built(); return Mathf.Abs(s.Hitch.z); } }

        /// <summary>Where the shafts are held now.</summary>
        internal static Vector3 Shafts(Vagon cart) => cart.transform.TransformPoint(Built().Hitch);

        /// <summary>Where to walk to take the shafts: round the side when the cart is in between.</summary>
        internal static Vector3 WayTo(Vagon cart, Vector3 me)
        {
            Shape s = Built();
            Vector3 at = cart.transform.InverseTransformPoint(me);
            if ((s.Hitch.z - at.z) * s.Side > 0.8f && Mathf.Abs(at.x) < 1.4f)
                return cart.transform.TransformPoint(new Vector3(at.x < 0f ? -1.9f : 1.9f, 0f, s.Hitch.z));
            return Shafts(cart);
        }

        private static readonly RaycastHit[] s_hits = new RaycastHit[24];

        /// <summary>What a foot or a wheel stands on here: a floor or a road as built, else the ground.</summary>
        internal static float Floor(float x, float z, float near)
        {
            float ground = CartRoad.Ground(x, z, near), best = float.MinValue;
            int n = Physics.RaycastNonAlloc(new Vector3(x, near + 0.7f, z), Vector3.down, s_hits, 3f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_hits[i].collider;
                if (c == null || s_hits[i].point.y <= best || s_hits[i].normal.y < 0.5f) continue;
                if (c.GetComponentInParent<Vagon>() != null || c.GetComponentInParent<Character>() != null || c.GetComponentInParent<ItemDrop>() != null) continue;
                best = s_hits[i].point.y;
            }
            return Mathf.Max(best, ground);
        }

        /// <summary>The cart after its shafts moved to 'hands'. at once: put there, not drawn there.</summary>
        internal static void Step(Vagon cart, Vector3 hands, float dt, bool atOnce = false)
        {
            Shape s = Built();
            Look l = Of(cart);
            Transform t = cart.transform;
            Vector3 was = t.TransformPoint(s.Axle), way = hands - was;
            way.y = 0f;
            Vector3 dir = way.sqrMagnitude > 0.0025f ? way.normalized : Flat(t.forward * s.Side);
            float drop = Mathf.Clamp(hands.y - was.y, -s.Length * 0.8f, s.Length * 0.8f);
            Vector3 axle = hands - dir * Mathf.Sqrt(s.Length * s.Length - drop * drop);
            if (!atOnce) { Vector3 from = new Vector3(was.x, axle.y, was.z); axle = Vector3.MoveTowards(from, axle, 9f * dt); }
            Vector3 aside = Vector3.Cross(Vector3.up, dir) * (s.Wide / 2f);
            float right = Floor(axle.x + aside.x, axle.z + aside.z, hands.y - 0.8f), left = Floor(axle.x - aside.x, axle.z - aside.z, hands.y - 0.8f);
            float y = (right + left) / 2f + s.Radius;
            axle.y = atOnce ? y : Mathf.MoveTowards(was.y, y, 5f * dt);
            float roll = Mathf.Clamp(Mathf.Atan2(right - left, s.Wide) * Mathf.Rad2Deg, -20f, 20f);
            l.Roll = atOnce ? roll : Mathf.MoveTowards(l.Roll, roll, 40f * dt);

            Vector3 to = hands - axle;
            float up = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude), own = Mathf.Atan2(s.Hitch.y - s.Axle.y, Mathf.Abs(s.Hitch.z - s.Axle.z));
            float pitch = Mathf.Clamp((up - own) * Mathf.Rad2Deg, -35f, 35f);
            Quaternion rot = Quaternion.LookRotation(dir * s.Side, Vector3.up) * Quaternion.Euler(-pitch * s.Side, 0f, l.Roll * s.Side);
            t.rotation = rot;
            t.position = axle - rot * s.Axle;
            Vector3 rolled = axle - was;
            rolled.y = 0f;
            l.Spin = Mathf.Repeat(l.Spin + Vector3.Dot(rolled, Flat(t.forward)) / s.Radius * Mathf.Rad2Deg, 360f);
            Wheels(cart, l);
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward; }

        private static void Wheels(Vagon cart, Look l)
        {
            Shape s = Built();
            Transform root = cart.transform;
            if (l.Bodies.Length != s.At.Length) return;
            for (int i = 0; i < l.Bodies.Length; i++)
            {
                Rigidbody b = l.Bodies[i];
                if (!b || b.transform == root) continue;
                b.transform.position = root.TransformPoint(s.At[i]);
                b.transform.rotation = root.rotation * Quaternion.AngleAxis(l.Spin, Vector3.right) * s.Turn[i];
            }
        }

        /// <summary>
        /// Taken from the game's physics, wheels too, or given back to it. The wheels hang on joints: held apart from the cart they
        /// flew off the moment it was let go, so they're back in place first.
        /// </summary>
        internal static void Hold(Vagon cart, bool hold)
        {
            if (cart.m_body == null || cart.m_body.isKinematic == hold) return;
            Look l = Of(cart);
            Wheels(cart, l);
            foreach (Rigidbody b in l.Bodies) if (b) ShipVoyage.Free(b, hold);
            if (!hold) Touch(cart, null);
        }

        /// <summary>Whoever pulls doesn't bump into the cart they pull.</summary>
        internal static void Touch(Vagon cart, Villager puller)
        {
            Look l = Of(cart);
            if (l.Puller == puller) return;
            if (l.Puller) Ignore(cart, l.Puller, false);
            l.Puller = puller;
            if (puller) Ignore(cart, puller, true);
        }

        private static void Ignore(Vagon cart, Villager v, bool ignore)
        {
            Collider[] theirs = v.GetComponentsInChildren<Collider>();
            foreach (Collider c in cart.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger)
                    foreach (Collider o in theirs)
                        if (o.enabled && !o.isTrigger) Physics.IgnoreCollision(c, o, ignore);
        }

        /// <summary>On a game that only sees it: the wheels turn with how it moves.</summary>
        internal static void Watch(Vagon cart, ref Vector3 last)
        {
            Shape s = Built();
            Vector3 at = cart.transform.position, d = at - last;
            d.y = 0f;
            last = at;
            Look l = Of(cart);
            if (d.sqrMagnitude < 4f) l.Spin = Mathf.Repeat(l.Spin + Vector3.Dot(d, Flat(cart.transform.forward)) / s.Radius * Mathf.Rad2Deg, 360f);
            Wheels(cart, l);
        }

        /// <summary>The straps from the cart to whoever pulls it, as the game draws them for you.</summary>
        internal static void Straps(Vagon cart, Villager puller)
        {
            if (cart.m_lineRenderer == null || cart.m_lineAttachPoints0 == null || cart.m_lineAttachPoints1 == null) return;
            cart.m_lineRenderer.enabled = true;
            cart.m_lineRenderer.SetPosition(0, cart.m_lineAttachPoints0.position);
            cart.m_lineRenderer.SetPosition(1, puller.transform.position + cart.m_lineAttachOffset);
            cart.m_lineRenderer.SetPosition(2, cart.m_lineAttachPoints1.position);
        }
    }
}
