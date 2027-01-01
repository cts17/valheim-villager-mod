using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The field a field gate opens onto: the ground fenced in behind the gate. Its sign (GateSign) hangs on the outside, so
    /// a gate between two fields belongs to the one behind its sign.
    ///
    /// The ground is checked in half-metre squares, spreading out from just behind the gate, until it
    /// meets a building piece (fence, stakes, wall... anything you built, except crops). When it runs out past
    /// FieldGateMaxSize from the gate, it isn't closed. The doorway of a field or pen gate, this one or another, always
    /// counts as fence, open or shut. Worked out a little each frame when the gate loads, and again
    /// when the pieces around it change; every game works it out for itself, from what it has loaded.
    /// </summary>
    internal class FenceField
    {
        public const float Cell = 0.5f;
        private const int PerFrame = 500;

        private readonly AreaMarker m_gate;
        private HashSet<long> m_cells = new HashSet<long>();
        public bool Closed { get; private set; }
        public bool Working { get; private set; }
        public string Why { get; private set; } = "checking the fence";
        public float Reach { get; private set; } = 2f;
        public int MinX, MaxX, MinZ, MaxZ;
        public int Version { get; private set; }
        private float m_next;
        private int m_sig = int.MinValue;
        private int m_buildSeen = -1; // BuildWatch.Version at the last look
        private static readonly Collider[] s_hits = new Collider[32];
        private static int s_mask = -1;

        public FenceField(AreaMarker gate) { m_gate = gate; }

        public int Count => m_cells.Count;
        public float Area => m_cells.Count * Cell * Cell;

        private static float MaxSize => Mathf.Clamp(VillagerConfig.FieldGateMaxSize.Value, 6f, 100f);
        private static int Grid(float v) => Mathf.FloorToInt(v / Cell);
        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        public static Vector3 CellCentre(int x, int z) => new Vector3((x + 0.5f) * Cell, 0f, (z + 0.5f) * Cell);

        public bool Contains(Vector3 p) => Closed && m_cells.Contains(Key(Grid(p.x), Grid(p.z)));
        public bool Has(int x, int z) => m_cells.Contains(Key(x, z));

        private Vector3 m_middle;
        private int m_middleOf = -1;

        /// <summary>The square of the field nearest its middle (the middle itself may lie outside, in a bent field), on the ground.</summary>
        public Vector3 Middle()
        {
            if (m_middleOf != Version)
            {
                m_middleOf = Version;
                Vector3 mid = Vector3.zero;
                foreach (long k in m_cells) mid += CellCentre((int)(k >> 32), (int)(uint)(k & 0xffffffffL));
                mid /= Mathf.Max(1, m_cells.Count);
                float best = float.MaxValue;
                m_middle = m_gate.transform.position;
                foreach (long k in m_cells)
                {
                    Vector3 c = CellCentre((int)(k >> 32), (int)(uint)(k & 0xffffffffL));
                    float d = (c - mid).sqrMagnitude;
                    if (d < best) { best = d; m_middle = c; }
                }
                m_middle.y = ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(m_middle, out float h) ? h : m_gate.transform.position.y;
            }
            return m_middle;
        }

        /// <summary>Every frame from the gate: checks again only once something was built or removed (at most every 5 s).</summary>
        public void Tick()
        {
            if (Working || Time.time < m_next || BuildWatch.Version == m_buildSeen) return;
            m_next = Time.time + 5f;
            m_buildSeen = BuildWatch.Version;
            int sig = Signature();
            if (sig == m_sig) return;
            m_sig = sig;
            m_gate.StartCoroutine(Compute());
        }

        /// <summary>The building pieces near the gate (not crops), and where they stand, rolled into one number.</summary>
        private int Signature()
        {
            var pieces = new List<Piece>();
            Piece.GetAllPiecesInRadius(m_gate.transform.position, MaxSize + 2f, pieces);
            unchecked
            {
                int h = 17;
                foreach (Piece p in pieces)
                {
                    if (!p || Ignored(p)) continue;
                    Vector3 v = p.transform.position;
                    h += (Mathf.RoundToInt(v.x * 4f) * 73856093) ^ (Mathf.RoundToInt(v.z * 4f) * 19349663) ^ Mathf.RoundToInt(v.y * 4f);
                }
                return h;
            }
        }

        private static bool Ignored(Piece p) => p.GetComponent<Plant>() != null || p.GetComponent<Pickable>() != null;

        private IEnumerator Compute()
        {
            Working = true;
            Transform g = m_gate.transform;
            Vector3 at = g.position;
            Vector3 f = g.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
            f.Normalize();

            // the sign is on the gate's forward side: the field is behind it
            m_gates = AreaMarker.All.FindAll(m => m && m != m_gate && m.m_fenced && Vector3.Distance(m.transform.position, at) < MaxSize * 1.5f + 3f);
            var behind = new Box<HashSet<long>>();
            IEnumerator fill = Fill(at - f, behind);
            while (fill.MoveNext()) yield return null;
            if (m_gate == null) yield break;
            HashSet<long> pick = behind.Value;
            bool turned = false;
            if (pick == null) // only to say what's wrong: is it fenced in on the sign's side?
            {
                var front = new Box<HashSet<long>>();
                fill = Fill(at + f, front);
                while (fill.MoveNext()) yield return null;
                if (m_gate == null) yield break;
                turned = front.Value != null;
            }
            m_cells = pick ?? new HashSet<long>();
            Closed = pick != null && pick.Count >= 4;
            Why = Closed ? "" : turned ? "the gate is the wrong way round, its sign goes on the outside"
                : pick == null ? $"the fence isn't closed behind the gate, on the side without the sign (or the field is over {MaxSize:0} m across)"
                : "the fenced-in ground is too small to plant";
            Reach = 2f;
            MinX = MinZ = int.MaxValue; MaxX = MaxZ = int.MinValue;
            foreach (long k in m_cells)
            {
                int x = (int)(k >> 32), z = (int)(uint)(k & 0xffffffffL);
                MinX = Mathf.Min(MinX, x); MaxX = Mathf.Max(MaxX, x);
                MinZ = Mathf.Min(MinZ, z); MaxZ = Mathf.Max(MaxZ, z);
                Vector3 c = CellCentre(x, z);
                Reach = Mathf.Max(Reach, new Vector2(c.x - at.x, c.z - at.z).magnitude + Cell);
            }
            Version++;
            Working = false;
        }

        private class Box<T> { public T Value; public bool TooBig; }

        /// <summary>Spreads out from start until fenced in (Value is the ground) or past the size limit (TooBig).</summary>
        private IEnumerator Fill(Vector3 start, Box<HashSet<long>> result)
        {
            float max = MaxSize;
            int limit = Mathf.CeilToInt(max / Cell);
            int gx = Grid(m_gate.transform.position.x), gz = Grid(m_gate.transform.position.z);
            int maxCells = limit * limit;
            var seen = new HashSet<long>();
            var open = new Queue<long>();
            int sx = Grid(start.x), sz = Grid(start.z);
            if (Blocked(sx, sz)) yield break;
            seen.Add(Key(sx, sz));
            open.Enqueue(Key(sx, sz));
            int done = 0;
            while (open.Count > 0)
            {
                long k = open.Dequeue();
                int x = (int)(k >> 32), z = (int)(uint)(k & 0xffffffffL);
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), nz = z + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    long nk = Key(nx, nz);
                    if (seen.Contains(nk)) continue;
                    if (Mathf.Abs(nx - gx) > limit || Mathf.Abs(nz - gz) > limit || seen.Count > maxCells) { result.TooBig = true; yield break; }
                    if (Blocked(nx, nz)) continue;
                    seen.Add(nk);
                    open.Enqueue(nk);
                }
                if (++done % PerFrame == 0) yield return null;
            }
            result.Value = seen;
        }

        /// <summary>A building piece stands on this square (or it's the gate's own doorway).</summary>
        private bool Blocked(int x, int z)
        {
            Vector3 c = CellCentre(x, z);
            Transform g = m_gate.transform;
            if (InDoorway(m_gate, c)) return true;
            foreach (AreaMarker m in m_gates) if (m && InDoorway(m, c)) return true;

            float y = g.position.y;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(c, out float h)) y = h;
            if (s_mask == -1) s_mask = LayerMask.GetMask("piece", "piece_nonsolid", "static_solid", "Default_small");
            int n = Physics.OverlapBoxNonAlloc(new Vector3(c.x, y + 0.75f, c.z), new Vector3(Cell * 0.6f, 0.55f, Cell * 0.6f), s_hits,
                Quaternion.identity, s_mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = s_hits[i];
                if (col == null || col.transform.IsChildOf(g)) continue;
                Piece p = col.GetComponentInParent<Piece>();
                if (p == null || Ignored(p) || IsGate(p)) continue; // an open one swings out over the field
                return true;
            }
            return false;
        }

        private List<AreaMarker> m_gates = new List<AreaMarker>(); // the other gates near, while checking

        private static bool IsGate(Piece p) => p.TryGetComponent(out AreaMarker m) && m.m_fenced;

        private static bool InDoorway(AreaMarker gate, Vector3 c)
        {
            Transform t = gate.transform;
            Vector3 local = t.InverseTransformPoint(new Vector3(c.x, t.position.y, c.z));
            return Mathf.Abs(local.x) <= gate.m_gateHalf + 0.1f && Mathf.Abs(local.z) <= 0.4f;
        }

        // ---------- the Zones map ----------

        private Texture2D m_tex;
        private int m_texVersion = -1;

        /// <summary>The field as a picture, one pixel a square (white, to tint), and the world rectangle it covers.</summary>
        public Texture2D Picture(out Rect world)
        {
            world = new Rect(MinX * Cell, MinZ * Cell, (MaxX - MinX + 1) * Cell, (MaxZ - MinZ + 1) * Cell);
            if (!Closed) return null;
            if (m_tex != null && m_texVersion == Version) return m_tex;
            int w = MaxX - MinX + 1, h = MaxZ - MinZ + 1;
            if (m_tex != null) Object.Destroy(m_tex);
            m_tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                    px[z * w + x] = Has(MinX + x, MinZ + z) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            m_tex.SetPixels32(px);
            m_tex.Apply();
            m_texVersion = Version;
            return m_tex;
        }
    }

    // ---------- the gate is the game's gate: its hover, Shift+E and using a seed on it go to the field ----------

    [HarmonyPatch(typeof(Door), nameof(Door.GetHoverText))]
    internal static class FieldGateHoverPatch
    {
        private static void Postfix(Door __instance, ref string __result)
        {
            AreaMarker m = __instance.GetComponent<AreaMarker>();
            if (m != null && m.m_fenced) __result = m.GetHoverText() + "\n" + __result;
        }
    }

    [HarmonyPatch(typeof(Door), nameof(Door.Interact))]
    internal static class FieldGateInteractPatch
    {
        // Arguments by position, so a renamed parameter can't break the patch: user, hold, alt.
        private static bool Prefix(Door __instance, Humanoid __0, bool __1, bool __2, ref bool __result)
        {
            if (!__2) return true;
            AreaMarker m = __instance.GetComponent<AreaMarker>();
            if (m == null || !m.m_fenced) return true;
            __result = __1 || m.Interact(__0, false, true);
            return false;
        }
    }

    [HarmonyPatch(typeof(Door), nameof(Door.UseItem))]
    internal static class FieldGateUseItemPatch
    {
        private static bool Prefix(Door __instance, Humanoid __0, ItemDrop.ItemData __1, ref bool __result)
        {
            AreaMarker m = __instance.GetComponent<AreaMarker>();
            if (m == null || !m.m_fenced) return true;
            __result = m.UseItem(__0, __1);
            return false;
        }
    }
}
