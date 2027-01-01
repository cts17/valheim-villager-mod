using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NpcVillages
{
    public enum FieldPhase { Sow = 0, Grow = 1, Reap = 2 }

    /// <summary>One plant's place in a field, in the building's own measure, and what grows there ("": the worker's own crop).</summary>
    public struct FieldSpot { public P3 Pos; public string Crop; }

    /// <summary>
    /// How far a field is. It's only for the eye: what the farmer makes comes with the shares, by the clock. So it's saved apart
    /// from the village's state, and nothing's lost if it is.
    /// </summary>
    public sealed class FieldState
    {
        public FieldPhase Phase;
        public int Done; // how many are sown, or reaped
        public double At; // while they grow: when they're ripe

        public string Save() => string.Join(":", ((int)Phase).ToString(CultureInfo.InvariantCulture), Done.ToString(CultureInfo.InvariantCulture), At.ToString("0", CultureInfo.InvariantCulture));

        /// <summary>A bare field when there's nothing saved, or nothing that can be read.</summary>
        public static FieldState Read(string text)
        {
            var f = new FieldState();
            string[] p = (text ?? "").Split(':');
            if (p.Length != 3 || !int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int phase) || phase < 0 || phase > 2
                || !int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int done) || done < 0
                || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double at) || double.IsNaN(at) || double.IsInfinity(at)) return f;
            f.Phase = (FieldPhase)phase; f.Done = done; f.At = at;
            return f;
        }

        /// <summary>The farmer has done one more.</summary>
        public void One(int spots, double now, double grows)
        {
            if (Phase == FieldPhase.Grow) return;
            Done++;
            if (Done < spots) return;
            Done = 0;
            At = Phase == FieldPhase.Sow ? now + grows : 0;
            Phase = Phase == FieldPhase.Sow ? FieldPhase.Grow : FieldPhase.Sow;
        }

        /// <summary>Time passes, also while nobody's there. True when it's ripe just now.</summary>
        public bool Tick(double now, double grows)
        {
            if (Phase != FieldPhase.Grow) return false;
            if (At > now + grows) At = now + grows; // a clock that ran back
            if (now < At) return false;
            Phase = FieldPhase.Reap;
            Done = 0;
            At = 0;
            return true;
        }

        /// <summary>What's to be seen at a spot: 0 bare, 1 to 2 growing (how far), 3 ripe.</summary>
        public float Look(int spot, double now, double grows)
        {
            if (Phase == FieldPhase.Sow) return spot < Done ? 1f : 0f;
            if (Phase == FieldPhase.Reap) return spot < Done ? 0f : 3f;
            return grows <= 0 ? 2f : 2f - (float)Math.Max(0.0, Math.Min(1.0, (At - now) / grows));
        }
    }

    public static partial class VillageRules
    {
        // ---- Who works, and what comes of it ----

        /// <summary>There's nowhere for them to do it: a fisherman of a village without a shore (or before that's been looked for).</summary>
        private static bool NoPlace(VillageDef d, VillageState s, string slot) => s.Shore != 1 && d.Workers.Exists(w => w.Kind == WorkKind.Fish && w.Slot == slot);

        /// <summary>
        /// At work at that moment. Who died, joined a player or was sent off isn't, until someone's due back in their place. Nobody
        /// is who never came: a village without people makes nothing.
        /// </summary>
        public static bool Works(VillageDef d, VillageState s, WorkerDef w, double at)
        {
            if (NoPlace(d, s, w.Slot) || !Everyone(d, s).Exists(p => p.Slot == w.Slot)) return false;
            if (s.Away.TryGetValue(w.Slot, out double back)) return at >= back;
            if (s.Gone.TryGetValue(w.Slot, out double until)) return at >= until;
            return s.Made.Contains(w.Slot);
        }

        /// <summary>What those at work then add to one share.</summary>
        public static List<Goods> MakesOf(VillageDef d, VillageState s, double at)
        {
            var sum = new Dictionary<string, int>();
            foreach (Goods g in d.Workers.Where(w => Works(d, s, w, at)).SelectMany(w => w.Makes)) Put(sum, g.Prefab, g.Count);
            return sum.Select(g => new Goods(g.Key, g.Value)).ToList();
        }

        /// <summary>One more share waits. What the workers made for it is set aside there and then: it's theirs who made it, whoever's there later.</summary>
        public static void AddShare(VillageDef d, VillageState s, double at)
        {
            s.Shares++;
            foreach (Goods g in MakesOf(d, s, at)) Put(s.Aside, g.Prefab, g.Count);
        }

        private static IEnumerable<SaleDef> Caught(VillageDef d, VillageState s) =>
            d.Workers.Where(w => s.Made.Contains(w.Slot) && !s.Away.ContainsKey(w.Slot) && !NoPlace(d, s, w.Slot)).SelectMany(w => w.Sells);

        /// <summary>The building someone works in now: the last of theirs that stands. Null when none does.</summary>
        public static BuildDef WorkPlace(VillageDef d, VillageState s, WorkerDef w)
        {
            List<BuildDef> stand = Builds(d, s).Where(b => s.Built.Contains(b.Id)).ToList();
            return w.In.AsEnumerable().Reverse().Select(id => stand.Find(b => b.Id == id) ?? stand.FindLast(b => b.Of == id)).FirstOrDefault(b => b != null);
        }

        /// <summary>Where a farmer's plants are: the last of their fields that stands, and every farm with land of its own (for the crops in its file).</summary>
        public static List<BuildDef> FieldPlaces(VillageDef d, VillageState s, WorkerDef w)
        {
            List<BuildDef> stand = Builds(d, s).Where(b => s.Built.Contains(b.Id)).ToList(), list = LandRules.Farms(d, s).Where(f => stand.Exists(b => b.Id == f.Id)).ToList();
            bool Land(string id) => d.Building(stand.Find(b => b.Id == id)?.Of ?? id)?.HasLand == true;
            BuildDef field = w.In.AsEnumerable().Reverse().Where(id => !Land(id)).Select(id => stand.Find(b => b.Id == id) ?? stand.FindLast(b => b.Of == id)).FirstOrDefault(b => b != null);
            if (field != null) list.Insert(0, field);
            return list;
        }

        public const int MostPlants = 40;

        /// <summary>
        /// Where the plants of a field are. A building file with crops in it says so itself. Else rows inside its fence, clear of
        /// everything that stands there.
        /// </summary>
        public static List<FieldSpot> FieldSpots(Blueprint plan, Func<string, bool> crop)
        {
            List<FieldSpot> own = plan.Parts.Where(p => crop(p.Prefab)).Select(p => new FieldSpot { Pos = p.Pos, Crop = p.Prefab }).ToList();
            if (own.Count > MostPlants) own = own.Where((_, i) => i * (long)MostPlants / own.Count != (i - 1) * (long)MostPlants / own.Count || i == 0).Take(MostPlants).ToList();
            if (own.Count > 0) return Rows(own);
            var list = new List<FieldSpot>();
            if (plan.Parts.Count == 0) return list;
            float x0 = plan.Parts.Min(p => p.Pos.X) + 1.3f, x1 = plan.Parts.Max(p => p.Pos.X) - 1.3f, z0 = plan.Parts.Min(p => p.Pos.Z) + 1.3f, z1 = plan.Parts.Max(p => p.Pos.Z) - 1.3f;
            for (float apart = 1.2f; apart < 20f; apart *= 1.15f)
            {
                list.Clear();
                for (float z = z0; z <= z1 + 0.01f; z += apart * 1.15f)
                    for (float x = x0; x <= x1 + 0.01f; x += apart)
                    {
                        var at = new P3(x, 0f, z);
                        if (plan.Parts.All(p => (p.Pos - at).Flat > 0.9f)) list.Add(new FieldSpot { Pos = at, Crop = "" });
                    }
                if (list.Count <= 30) break;
            }
            return Rows(list);
        }

        /// <summary>Up one row and down the next, the way someone walks them.</summary>
        private static List<FieldSpot> Rows(List<FieldSpot> spots)
        {
            var rows = spots.GroupBy(p => (int)Math.Round(p.Pos.Z / 1.2)).OrderBy(r => r.Key).ToList();
            return rows.SelectMany((r, i) => i % 2 == 0 ? r.OrderBy(p => p.Pos.X) : r.OrderByDescending(p => p.Pos.X)).ToList();
        }

        /// <summary>
        /// One look for a shore, walking straight out: the last dry ground before water that's deep enough. ground: the height at so
        /// many metres out, null when that isn't loaded. Gives how far, and how far the water is; unknown says it couldn't be told.
        /// </summary>
        public static bool ShoreOut(float from, float far, float water, Func<float, float?> ground, out float stand, out float deep, out bool unknown)
        {
            stand = deep = 0f;
            unknown = false;
            bool land = false;
            for (float r = from; r <= far + 6f; r += 2f)
            {
                float? h = ground(r);
                if (h == null) { unknown = true; return false; }
                if (h.Value >= water + 0.3f)
                {
                    if (r > far) return false;
                    land = true;
                    stand = r;
                }
                else if (h.Value < water - 0.8f)
                {
                    deep = r;
                    return land && r - stand <= 9f; // a cast away; past a long marsh it isn't fishing
                }
            }
            return false;
        }
    }
}
