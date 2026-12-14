using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 10: route memory. Each settlement remembers the routes its villagers walked successfully (from one spot to
    /// another inside the settlement, at least 12 m, with at most one stuck moment), as a short list of corners. A later
    /// trip that starts on or near a remembered route and ends where it ends walks it straight away, with no path search
    /// and no new search every 2 s; it works backwards too. A remembered route is checked for a clear line between its
    /// corners before each use (doors don't count as blocking), and dropped when something now stands in the way or a
    /// villager gets stuck on it. Places where villagers get stuck again and again are counted as trouble spots, which
    /// the settlement panel and villager_debug list, so you can see where to clear a path.
    /// The routes are kept on the settlement banner (written by the game that runs the banner, every minute when changed),
    /// so they last between sessions.
    /// </summary>
    internal static class RouteMemory
    {
        internal class Route
        {
            public Vector3 From, To;
            public List<Vector3> Pts = new List<Vector3>();
            public int Uses;
            public float LastUsed;
            public bool Road;   // 0.16.0: from this settlement to another one
        }

        internal class Book
        {
            public readonly List<Route> Routes = new List<Route>();
            public readonly Dictionary<long, int> Trouble = new Dictionary<long, int>();
            public bool Dirty;
            public float SavedAt;
        }

        /// <summary>What a trip on a remembered route holds on to, so it can be dropped if it fails.</summary>
        internal class Handle
        {
            public Book Book;
            public Route Route;
            public bool Road;   // 0.16.0: the trip searches the last stretch itself
        }

        private static readonly int K_Routes = "vlg_routes".GetStableHashCode();
        private const float Cell = 4f;
        private const int MaxPoints = 32;
        private const int MaxRoadPoints = 64;   // 0.16.0
        private const float RoadJoin = 25f;     // 0.16.0: how far from a road's corner a villager may start and still use it

        private static readonly Dictionary<int, Book> s_books = new Dictionary<int, Book>();

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_books.Clear();
        }

        /// <summary>For villager_debug: trips that used a remembered route, routes saved, routes dropped.</summary>
        public static int Hits, Saved, Dropped;
        /// <summary>0.16.0: trips that used a road between settlements, detours round trouble spots.</summary>
        public static int RoadHits, Detours;

        private static bool On => VillagerConfig.RouteMemory.Value;

        // ---------- the book for a banner ----------

        private static Book BookOf(SettlementBanner b)
        {
            if (b == null) return null;
            int key = b.GetInstanceID();
            if (s_books.TryGetValue(key, out Book book)) return book;
            book = new Book { SavedAt = Time.time };
            try { Load(b, book); }
            catch (Exception e) { VLog.Once("routes-load", "Couldn't read the remembered routes on a banner: " + e.Message); }
            s_books[key] = book;
            return book;
        }

        public static void Forget(SettlementBanner b)
        {
            if (b == null) return;
            try { Save(b, force: false); } catch { }
            s_books.Remove(b.GetInstanceID());
        }

        private static long CellOf(Vector3 p) => ((long)Mathf.FloorToInt(p.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / Cell);

        private static Vector3 CellCenter(long c)
        {
            int x = (int)(c >> 32);
            int z = (int)(uint)(c & 0xffffffffL);
            return new Vector3((x + 0.5f) * Cell, 0f, (z + 0.5f) * Cell);
        }

        // ---------- using a route ----------

        /// <summary>
        /// A remembered route from here to the goal, or null. into gets the corners to walk, ending at the goal.
        /// </summary>
        public static Handle TryGet(Vector3 from, Vector3 goal, List<Vector3> into)
        {
            into.Clear();
            if (!On) return null;
            SettlementBanner b = SettlementBanner.FindCovering(from);
            if (b == null) return null;
            if (Geo.FlatLen(goal - b.transform.position) > SettlementBanner.Radius) return TryRoad(b, from, goal, into);
            Book book = BookOf(b);
            if (book == null || book.Routes.Count == 0) return null;

            Route best = null;
            List<Vector3> bestPts = null;
            float bestLen = float.MaxValue;
            foreach (Route r in book.Routes)
            {
                if (r.Road) continue;
                for (int dir = 0; dir < 2; dir++)
                {
                    Vector3 end = dir == 0 ? r.To : r.From;
                    if (Geo.FlatLen(end - goal) > 3f) continue;
                    List<Vector3> pts = dir == 0 ? r.Pts : Reversed(r.Pts);
                    // Join where we stand: the nearest corner within 4 m, in the first three quarters of the route.
                    int join = -1;
                    float jd = 4f;
                    int last = Mathf.Max(1, (pts.Count * 3) / 4);
                    for (int i = 0; i < last; i++)
                    {
                        float d = Geo.FlatLen(pts[i] - from);
                        if (d < jd) { jd = d; join = i; }
                    }
                    if (join < 0) continue;
                    float len = Length(pts, join);
                    if (len >= bestLen) continue;
                    best = r;
                    bestLen = len;
                    bestPts = pts.GetRange(join, pts.Count - join);
                }
            }
            if (best == null) return null;

            // Still clear? From here to the first corner and between every corner after it.
            if (!ClearPast(from, bestPts[0])) return null;
            for (int i = 0; i + 1 < bestPts.Count; i++)
            {
                if (ClearPast(bestPts[i], bestPts[i + 1])) continue;
                book.Routes.Remove(best);
                book.Dirty = true;
                Dropped++;
                VLog.Once("routes-blocked-" + Time.frameCount, "Villagers: a remembered route is blocked now; forgetting it");
                return null;
            }

            into.AddRange(bestPts);
            if (Geo.FlatLen(into[into.Count - 1] - goal) > 0.5f) into.Add(goal);
            best.Uses++;
            best.LastUsed = Time.time;
            Hits++;
            return new Handle { Book = book, Route = best };
        }

        /// <summary>
        /// 0.16.0: a road from this settlement to the goal's settlement (kept in either settlement's book, used either way
        /// round). The villager may join it up to 25 m from where they stand, with a clear line to the joining corner.
        /// The road ends somewhere in the goal's settlement; the mover searches the last stretch from there.
        /// </summary>
        private static Handle TryRoad(SettlementBanner b, Vector3 from, Vector3 goal, List<Vector3> into)
        {
            if (!VillagerConfig.Roads.Value) return null;
            SettlementBanner gb = SettlementBanner.FindCovering(goal);
            if (gb == null || gb == b) return null;
            Vector3 there = gb.transform.position;

            Route best = null;
            Book bestBook = null;
            List<Vector3> bestPts = null;
            float bestLen = float.MaxValue;
            foreach (Book book in new[] { BookOf(b), BookOf(gb) })
            {
                if (book == null) continue;
                foreach (Route r in book.Routes)
                {
                    if (!r.Road) continue;
                    for (int dir = 0; dir < 2; dir++)
                    {
                        List<Vector3> pts = dir == 0 ? r.Pts : Reversed(r.Pts);
                        Vector3 end = pts[pts.Count - 1];
                        if (Geo.FlatLen(end - there) > SettlementBanner.Radius) continue; // must end in the goal's settlement
                        int join = -1;
                        float jd = RoadJoin;
                        int last = Mathf.Max(1, (pts.Count * 3) / 4);
                        for (int i = 0; i < last; i++)
                        {
                            float d = Geo.FlatLen(pts[i] - from);
                            if (d < jd) { jd = d; join = i; }
                        }
                        if (join < 0) continue;
                        float len = jd + Length(pts, join) + Geo.FlatLen(end - goal);
                        if (len >= bestLen) continue;
                        if (!ClearPast(from, pts[join])) continue;
                        best = r;
                        bestBook = book;
                        bestLen = len;
                        bestPts = pts.GetRange(join, pts.Count - join);
                    }
                }
            }
            if (best == null) return null;

            for (int i = 0; i + 1 < bestPts.Count; i++)
            {
                if (ClearPast(bestPts[i], bestPts[i + 1])) continue;
                bestBook.Routes.Remove(best);
                bestBook.Dirty = true;
                Dropped++;
                VLog.Once("roads-blocked-" + Time.frameCount, "Villagers: a remembered road between settlements is blocked now; forgetting it");
                return null;
            }

            into.AddRange(bestPts);
            if (Geo.FlatLen(into[into.Count - 1] - goal) <= 3f) into.Add(goal);
            best.Uses++;
            best.LastUsed = Time.time;
            Hits++;
            RoadHits++;
            return new Handle { Book = bestBook, Route = best, Road = true };
        }

        /// <summary>A villager got stuck on a remembered route: drop it.</summary>
        public static void Failed(Handle h)
        {
            if (h == null || h.Book == null) return;
            if (h.Book.Routes.Remove(h.Route)) { h.Book.Dirty = true; Dropped++; }
        }

        // ---------- learning ----------

        /// <summary>A trip ended well: keep its trail (simplified to its corners) if it's long enough and new.</summary>
        public static void Remember(Vector3 from, Vector3 goal, List<Vector3> trail)
        {
            if (!On || trail == null || trail.Count < 2) return;
            if (Length(trail, 0) < VillagerConfig.MinRouteLength.Value) return;
            SettlementBanner b = SettlementBanner.FindCovering(from);
            if (b == null) return;
            // 0.16.0: a trip that ends in another settlement is kept as a road.
            bool road = Geo.FlatLen(goal - b.transform.position) > SettlementBanner.Radius;
            if (road)
            {
                if (!VillagerConfig.Roads.Value) return;
                SettlementBanner gb = SettlementBanner.FindCovering(goal);
                if (gb == null || gb == b) return;
            }
            Book book = BookOf(b);
            if (book == null) return;

            List<Vector3> pts = Simplify(trail);
            if (pts.Count > (road ? MaxRoadPoints : MaxPoints)) return;

            // Already known (either way round)? Keep the shorter.
            foreach (Route r in book.Routes)
            {
                if (r.Road != road) continue;
                bool same = (Geo.FlatLen(r.From - from) < 3f && Geo.FlatLen(r.To - goal) < 3f) || (Geo.FlatLen(r.From - goal) < 3f && Geo.FlatLen(r.To - from) < 3f);
                if (!same) continue;
                if (Length(pts, 0) < Length(r.Pts, 0) - 2f)
                {
                    r.From = from; r.To = goal;
                    r.Pts = pts;
                    book.Dirty = true;
                }
                return;
            }

            book.Routes.Add(new Route { From = from, To = goal, Pts = pts, LastUsed = Time.time, Road = road });
            int max = road ? Mathf.Max(1, VillagerConfig.MaxRoads.Value) : Mathf.Max(1, VillagerConfig.MaxRoutes.Value);
            while (book.Routes.Count(r => r.Road == road) > max)
            {
                // Make room: the least used, then the longest unused.
                Route worst = book.Routes.Where(r => r.Road == road).OrderBy(r => r.Uses).ThenBy(r => r.LastUsed).First();
                book.Routes.Remove(worst);
            }
            book.Dirty = true;
            Saved++;
        }

        /// <summary>The stuck check fired here.</summary>
        public static void Stuck(Vector3 pos)
        {
            if (!On) return;
            SettlementBanner b = SettlementBanner.FindCovering(pos);
            Book book = BookOf(b);
            if (book == null) return;
            long c = CellOf(pos);
            book.Trouble.TryGetValue(c, out int n);
            book.Trouble[c] = n + 1;
            if (n + 1 >= VillagerConfig.TroubleCount.Value) book.Dirty = true;
        }

        /// <summary>Clears what a settlement remembers (the panel's button and villager_routes clear).</summary>
        public static void Clear(SettlementBanner b)
        {
            Book book = BookOf(b);
            if (book == null) return;
            book.Routes.Clear();
            book.Trouble.Clear();
            book.Dirty = true;
            Save(b, force: true);
        }

        // ---------- reading it ----------

        public static string Describe(SettlementBanner b)
        {
            Book book = BookOf(b);
            if (book == null) return "none";
            int spots = book.Trouble.Count(kv => kv.Value >= VillagerConfig.TroubleCount.Value);
            int roads = book.Routes.Count(r => r.Road);
            return $"{book.Routes.Count - roads} routes and {roads} road{(roads == 1 ? "" : "s")} to other settlements remembered (used {book.Routes.Sum(r => r.Uses)} times), {spots} trouble spot{(spots == 1 ? "" : "s")}";
        }

        /// <summary>Where villagers keep getting stuck, worst first, as "12 m north-east of the banner (stuck 7 times)".</summary>
        public static List<string> TroubleLines(SettlementBanner b, int max)
        {
            var lines = new List<string>();
            Book book = BookOf(b);
            if (book == null) return lines;
            Vector3 c = b.transform.position;
            foreach (var kv in book.Trouble.Where(kv => kv.Value >= VillagerConfig.TroubleCount.Value).OrderByDescending(kv => kv.Value).Take(max))
            {
                Vector3 d = CellCenter(kv.Key) - c;
                d.y = 0f;
                lines.Add($"{d.magnitude:0} m {Compass(d)} of the stone (stuck {kv.Value} times)");
            }
            return lines;
        }

        private static string Compass(Vector3 d)
        {
            if (d.magnitude < 2f) return "from";
            float a = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            if (a < 0f) a += 360f;
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            return names[Mathf.RoundToInt(a / 45f) % 8];
        }

        // ---------- saving on the banner ----------

        /// <summary>From the banner's Update: write the book at most once a minute, when it changed, if this game runs the banner.</summary>
        public static void SaveTick(SettlementBanner b)
        {
            if (!s_books.TryGetValue(b.GetInstanceID(), out Book book) || !book.Dirty) return;
            if (Time.time - book.SavedAt < 60f) return;
            Save(b, force: false);
        }

        /// <summary>0.17.1: from ZNet.Shutdown, before the world is saved on the way out: write every changed book this game runs.</summary>
        public static void SaveAll()
        {
            foreach (SettlementBanner b in SettlementBanner.All.ToArray())
                if (b != null) Save(b, force: false);
        }

        private static void Save(SettlementBanner b, bool force)
        {
            if (b == null || !s_books.TryGetValue(b.GetInstanceID(), out Book book)) return;
            ZNetView nv = b.NView;
            if (nv == null || !nv.IsValid()) return;
            if (!nv.IsOwner() && !force) return;
            if (!book.Dirty) return;
            if (force) nv.ClaimOwnership();
            book.SavedAt = Time.time;
            book.Dirty = false;
            var sb = new StringBuilder("v1");
            foreach (Route r in book.Routes)
            {
                sb.Append('|').Append(r.Uses);
                foreach (Vector3 p in r.Pts) sb.Append(';').Append(F(p.x)).Append(',').Append(F(p.y)).Append(',').Append(F(p.z));
            }
            sb.Append("|T");
            foreach (var kv in book.Trouble.OrderByDescending(kv => kv.Value).Take(40))
                sb.Append(';').Append(kv.Key.ToString(CultureInfo.InvariantCulture)).Append(',').Append(kv.Value);
            nv.GetZDO().Set(K_Routes, sb.ToString());
        }

        private static void Load(SettlementBanner b, Book book)
        {
            ZNetView nv = b.NView;
            if (nv == null || !nv.IsValid()) return;
            string s = nv.GetZDO().GetString(K_Routes, "");
            if (!s.StartsWith("v1")) return;
            foreach (string part in s.Split('|').Skip(1))
            {
                string[] f = part.Split(';');
                if (f.Length == 0) continue;
                if (f[0] == "T")
                {
                    foreach (string t in f.Skip(1))
                    {
                        string[] kv = t.Split(',');
                        if (kv.Length == 2 && long.TryParse(kv[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long cell)
                            && int.TryParse(kv[1], out int n)) book.Trouble[cell] = n;
                    }
                    continue;
                }
                var r = new Route();
                int.TryParse(f[0], out r.Uses);
                foreach (string p in f.Skip(1))
                {
                    string[] xyz = p.Split(',');
                    if (xyz.Length != 3) continue;
                    r.Pts.Add(new Vector3(P(xyz[0]), P(xyz[1]), P(xyz[2])));
                }
                if (r.Pts.Count < 2) continue;
                r.From = r.Pts[0];
                r.To = r.Pts[r.Pts.Count - 1];
                Vector3 home = b.transform.position;
                r.Road = Geo.FlatLen(r.From - home) > SettlementBanner.Radius || Geo.FlatLen(r.To - home) > SettlementBanner.Radius;
                book.Routes.Add(r);
            }
        }

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        private static float P(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

        // ---------- 0.16.0: steering around trouble spots ----------

        /// <summary>
        /// A fresh path that runs through a trouble spot (a 4 m square where villagers got stuck TroubleCount times or more)
        /// gets a corner added beside it, 4 m (or 6 m) to one side, when there's ground there and a clear line both ways.
        /// Where there's no clear way round (a doorway, a narrow bridge), the path stays as it was. At most 3 detours a path.
        /// </summary>
        public static int SteerAround(List<Vector3> path, Vector3 me, Vector3 goal)
        {
            if (!On || !VillagerConfig.SteerAroundTrouble.Value || path == null || path.Count == 0) return 0;
            List<Vector3> spots = TroubleSpots(me, goal);
            if (spots.Count == 0) return 0;
            int added = 0;
            Vector3 prev = me;
            for (int i = 0; i < path.Count && added < 3; i++)
            {
                Vector3 next = path[i];
                foreach (Vector3 c in spots)
                {
                    if (Geo.FlatLen(c - me) < Cell || Geo.FlatLen(c - goal) < Cell) continue; // starting or ending in it: nothing to steer round
                    if (FlatDistToSegment(c, prev, next) > 2.5f) continue;
                    if (!Detour(prev, next, c, out Vector3 around)) continue;
                    path.Insert(i, around);
                    added++;
                    next = around;
                    break;
                }
                prev = next;
            }
            Detours += added;
            return added;
        }

        private static List<Vector3> TroubleSpots(Vector3 a, Vector3 b)
        {
            var list = new List<Vector3>();
            int min = VillagerConfig.TroubleCount.Value;
            SettlementBanner ba = SettlementBanner.FindCovering(a);
            SettlementBanner bb = SettlementBanner.FindCovering(b);
            foreach (SettlementBanner banner in new[] { ba, bb == ba ? null : bb })
            {
                if (banner == null) continue;
                Book book = BookOf(banner);
                if (book == null) continue;
                foreach (var kv in book.Trouble)
                    if (kv.Value >= min) list.Add(CellCenter(kv.Key));
            }
            return list;
        }

        private static bool Detour(Vector3 a, Vector3 b, Vector3 spot, out Vector3 around)
        {
            around = Vector3.zero;
            Vector3 d = b - a;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return false;
            Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
            Vector3 closest = ClosestOnSegment(spot, a, b);
            float sign = Vector3.Dot(closest - spot, side) >= 0f ? 1f : -1f; // the side the path already passes on, first
            foreach (float dist in new[] { 4f, 6f })
            {
                foreach (float s in new[] { sign, -sign })
                {
                    Vector3 cand = spot + side * (s * dist);
                    cand.y = Mathf.Lerp(a.y, b.y, 0.5f);
                    if (!GroundAt(ref cand)) continue;
                    if (FireZones.Inside(cand, out _)) continue;
                    if (FlatDistToSegment(spot, a, cand) < 2f || FlatDistToSegment(spot, cand, b) < 2f) continue;
                    if (!Mover.Clear(a, cand) || !Mover.Clear(cand, b)) continue;
                    around = cand;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Solid ground (a floor or the terrain) near this height, above the water.</summary>
        private static bool GroundAt(ref Vector3 p)
        {
            if (!Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 4f, Mover.SolidMask, QueryTriggerInteraction.Ignore))
                return false;
            if (Mathf.Abs(hit.point.y - p.y) > 1.5f || hit.point.y < 29.7f) return false; // a drop, a roof, or water (sea level is 30)
            p.y = hit.point.y;
            return true;
        }

        private static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            ab.y = 0f;
            Vector3 ap = p - a;
            ap.y = 0f;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 0.0001f ? 0f : Mathf.Clamp01(Vector3.Dot(ap, ab) / len2);
            Vector3 q = a + ab * t;
            q.y = p.y;
            return q;
        }

        private static float FlatDistToSegment(Vector3 p, Vector3 a, Vector3 b) => Geo.FlatLen(p - ClosestOnSegment(p, a, b));

        // ---------- geometry ----------

        /// <summary>Keeps only the corners: drops a point when the one after it can be seen from the one before.</summary>
        private static List<Vector3> Simplify(List<Vector3> trail)
        {
            var pts = new List<Vector3> { trail[0] };
            int i = 0;
            while (i < trail.Count - 1)
            {
                int j;
                // The furthest point in plain sight, looking at most 12 points ahead (cheap, and keeps corners on long open runs).
                int far = Mathf.Min(trail.Count - 1, i + 12);
                int pick = i + 1;
                for (j = far; j > i + 1; j--)
                    if (Geo.FlatLen(trail[j] - trail[i]) < 30f && ClearPast(trail[i], trail[j])) { pick = j; break; }
                pts.Add(trail[pick]);
                i = pick;
            }
            return pts;
        }

        /// <summary>Like Mover.Clear, but a door in the way doesn't count: villagers open doors as they go.</summary>
        internal static bool ClearPast(Vector3 a, Vector3 b)
        {
            for (int k = 0; k < 2; k++)
            {
                float h = k == 0 ? 0.5f : 1.4f;
                Vector3 from = a + Vector3.up * h;
                Vector3 d = b + Vector3.up * h - from;
                float len = d.magnitude;
                if (len < 0.01f) continue;
                int n = Physics.RaycastNonAlloc(from, d / len, s_rays, len, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (s_rays[i].collider != null && s_rays[i].collider.GetComponentInParent<Door>() == null) return false;
            }
            return true;
        }

        private static readonly RaycastHit[] s_rays = new RaycastHit[32]; // 0.27.0: reused

        private static List<Vector3> Reversed(List<Vector3> pts)
        {
            var r = new List<Vector3>(pts);
            r.Reverse();
            return r;
        }

        private static float Length(List<Vector3> pts, int start)
        {
            float len = 0f;
            for (int i = start; i + 1 < pts.Count; i++) len += Geo.FlatLen(pts[i + 1] - pts[i]);
            return len;
        }

    }
}
