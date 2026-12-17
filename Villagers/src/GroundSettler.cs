using System.Collections;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.118.0: the work camp, the quest board and the settlement stone stand on the ground they're placed on, measured
    /// in the world once the piece is placed (or loaded), not worked out from the prefab.
    ///
    /// Three earlier fixes moved the parts so the lowest one met the piece's origin, and all three pieces still floated
    /// (by about 0.5, 1 and 3 m): the game doesn't put a placed piece's origin where its parts meet the ground, so any fix
    /// made in the prefab misses by however far that is. This looks straight down from the placed piece for the first
    /// thing under it that isn't itself (the ground, or the floor it was built on), finds the lowest part actually
    /// drawn, and moves the drawn parts so that part rests on what's under it. The camp's log and chopping block each
    /// rest on the ground under them, so they sit right on a slope too. The build preview isn't moved, only the piece.
    ///
    /// The log says, once per kind of piece, how far above the ground the game put the piece and how far it was moved,
    /// so a miss can be told apart from a mismeasure.
    /// </summary>
    internal class GroundSettler : MonoBehaviour
    {
        public string LogName = "piece";
        /// <summary>Each " (part)" also rests on the ground under it (the work camp).</summary>
        public bool EachPart;
        /// <summary>How far into the ground the lowest part goes, in metres.</summary>
        public float Sink = 0.05f;
        /// <summary>Read each time, for a piece whose depth is a setting (the settlement stone).</summary>
        public System.Func<float> ExtraSink;
        /// <summary>
        /// 0.124.4: which setting ExtraSink reads, by name. Unity doesn't copy a delegate when it makes a piece from its
        /// prefab, so ExtraSink was always empty on a placed stone and its depth setting never took effect.
        /// </summary>
        public string SinkKey = "";

        private float Extra()
        {
            if (ExtraSink != null) return ExtraSink();
            if (SinkKey == "SettlementStoneExtraDepth") return VillagerConfig.SettlementStoneLower.Value;
            return 0f;
        }
        /// <summary>
        /// 0.120.1: lowered this far from where it was placed, not stood on its lowest drawn part. The settlement stone's
        /// marble post reaches 1.6 m underground, so standing it on that raised the whole stone (0.119.0 moved it up 1.55 m).
        /// </summary>
        public bool FromPlaced;

        private const float MaxShift = 8f;
        private static readonly RaycastHit[] s_hits = new RaycastHit[24];

        internal static GroundSettler Add(GameObject prefab, string logName, bool eachPart = false, float sink = 0.05f, System.Func<float> extra = null)
        {
            if (prefab == null) return null;
            GroundSettler g = prefab.GetComponent<GroundSettler>() ?? prefab.AddComponent<GroundSettler>();
            g.LogName = logName;
            g.EachPart = eachPart;
            g.Sink = sink;
            g.ExtraSink = extra;
            g.FromPlaced = false;
            return g;
        }

        private IEnumerator Start()
        {
            ZNetView nv = GetComponent<ZNetView>();
            for (int i = 0; i < 10 && (nv == null || !nv.IsValid()); i++) yield return null;
            if (nv == null || !nv.IsValid()) yield break; // the build preview, or something not in the world
            // The ground can load a moment after the piece: look again a few times.
            for (int tries = 0; tries < 12; tries++)
            {
                bool done;
                try { done = Settle(); }
                catch (System.Exception e) { VLog.Once("settle-err-" + LogName, $"Villagers: couldn't stand the {LogName} on the ground: {e.Message}"); yield break; }
                if (done) yield break;
                yield return new WaitForSeconds(0.5f);
            }
        }

        private bool Settle()
        {
            Transform root = transform;
            if (!LowestDrawn(root, out float low, out _)) return true; // nothing drawn: nothing to do
            float from = Mathf.Max(root.position.y, low) + 2f;
            if (!GroundBelow(root.position, from, out float ground)) return false;
            float sink = Sink + Mathf.Clamp(Extra(), -2f, 5f);
            float shift = FromPlaced ? -Mathf.Clamp(Extra(), 0f, 5f) : ground - sink - low;
            float originAbove = root.position.y - ground, lowAbove = low - ground;
            bool moved = Mathf.Abs(shift) >= 0.03f && Mathf.Abs(shift) <= MaxShift;
            if (moved) Move(root, null, shift);

            string parts = "";
            if (EachPart)
                foreach (Transform t in root)
                {
                    if (!t.name.EndsWith(" (part)", System.StringComparison.Ordinal)) continue;
                    if (!LowestDrawn(t, out float pl, out Vector3 at)) continue;
                    if (!GroundBelow(at, pl + 2f, out float pg)) continue;
                    float d = Mathf.Clamp(pg - Sink - pl, -1.5f, 1.5f);
                    if (Mathf.Abs(d) < 0.03f) continue;
                    t.position += new Vector3(0f, d, 0f);
                    parts += $", {t.name.Substring(0, t.name.Length - 7)} {d:+0.00;-0.00} m";
                }
            VLog.Once("settle-" + LogName, $"Villagers: a {LogName} was placed with its origin {originAbove:0.00} m above the ground and its lowest part {lowAbove:0.00} m above it; " +
                (moved ? $"moved {shift:+0.00;-0.00} m" : Mathf.Abs(shift) > MaxShift ? $"left as it is (it would have moved {shift:0.00} m)" : "left as it is") + parts);
            return true;
        }

        /// <summary>Moves every drawn child of root (not the area ring) up or down by dy metres.</summary>
        private static void Move(Transform root, Transform only, float dy)
        {
            foreach (Transform t in root)
            {
                if (only != null && t != only) continue;
                if (t.GetComponentInChildren<CircleProjector>(true) != null) continue; // the settlement ring stays on the ground
                if (t.name.StartsWith("hitbox", System.StringComparison.Ordinal)) continue; // 0.124.4: hit boxes stay above ground (PieceKit.ClipBelowBase)
                t.position += new Vector3(0f, dy, 0f);
            }
        }

        /// <summary>The bottom of the lowest part drawn under t (shown, not shadow-only, not effects), and where it is.</summary>
        private static bool LowestDrawn(Transform t, out float low, out Vector3 at)
        {
            low = float.MaxValue;
            at = t.position;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                if (r.GetComponentInParent<CircleProjector>() != null) continue;
                Bounds b = r.bounds;
                if (b.min.y < low) { low = b.min.y; at = new Vector3(b.center.x, b.min.y, b.center.z); }
            }
            return low < float.MaxValue;
        }

        /// <summary>The first surface straight down from (x, fromY, z) that isn't part of this piece.</summary>
        private bool GroundBelow(Vector3 at, float fromY, out float y)
        {
            y = 0f;
            Vector3 start = new Vector3(at.x, fromY, at.z);
            int n = Physics.RaycastNonAlloc(start, Vector3.down, s_hits, 30f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Collider c = s_hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (s_hits[i].distance < best) { best = s_hits[i].distance; y = s_hits[i].point.y; }
            }
            return best < float.MaxValue;
        }
    }
}
