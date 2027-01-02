using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages
{
    /// <summary>What changes when a house grows: which pieces go, which come, and how many aren't touched.</summary>
    public sealed class HouseChange
    {
        public readonly List<HousePart> Away = new List<HousePart>(), New = new List<HousePart>();
        public int Stay;
    }

    /// <summary>
    /// One house from the day it's built to what it becomes: a whole house for each level, each of which passes the checks by
    /// itself and adds something to the one before it.
    /// </summary>
    public sealed class HouseLine
    {
        public string Name = "";
        public HouseRecipe Goal;
        public readonly List<HouseRecipe> Steps = new List<HouseRecipe>(); // for level 1, 2, 3
        /// <summary>Where the design's zero point lies, seen from the middle of the plot. The same for every step: the last one is in the middle, and nothing ever moves.</summary>
        public P3 Offset;

        /// <summary>What the house is called at a level, where another building has the name of its file.</summary>
        public string File(int level) => Name + "-" + level;
        public IEnumerable<string> Files => Enumerable.Range(1, Steps.Count).Select(File);
    }

    /// <summary>
    /// The houses the mod draws itself, as the villages see them: each level of each line has a name that's used like the name of a
    /// building file, and is saved with the village like one. So "house1-8m-porch-right-2" is all it takes to draw it again.
    /// </summary>
    public static class HouseLines
    {
        public const string Design = "house1";

        private static readonly List<HouseLine> s_all = Make();
        public static IReadOnlyList<HouseLine> All => s_all;

        /// <summary>plains: with what the Plains give at the last level. Else nothing better than the Black Forest's.</summary>
        public static List<HouseLine> For(bool plains) => s_all.Where(l => l.Goal.Plains == plains).ToList();

        private static List<HouseLine> Make()
        {
            var all = new List<HouseLine>();
            foreach (HouseRecipe goal in HouseRecipe.All().Where(r => r.Porch || r.Wing != 0))
            {
                var l = new HouseLine { Goal = goal };
                l.Name = $"{Design}-{goal.Length}m{(goal.Porch ? "-porch" : "")}{(goal.Wing == 0 ? "" : goal.Wing > 0 ? "-right" : "-left")}{(!goal.Plains ? "" : goal.Shingles ? "-shingles" : "-plains")}";
                void Step(bool porch, int wing, bool plains)
                {
                    var r = new HouseRecipe { Length = goal.Length, Porch = porch, Wing = wing, Plains = plains, Shingles = plains && goal.Shingles };
                    if (l.Steps.Count == 0 || l.Steps[l.Steps.Count - 1].Name != r.Name) l.Steps.Add(r);
                }
                Step(false, 0, false);
                if (!goal.Plains) Step(goal.Porch, 0, false); // (three levels: with better materials at the end, the porch and the side room come together)
                Step(goal.Porch, goal.Wing, false);
                Step(goal.Porch, goal.Wing, goal.Plains);
                all.Add(l);
            }
            return all;
        }

        /// <summary>The line a file's name stands for, and the level. Null: it's an ordinary file.</summary>
        public static HouseLine Read(string file, out int level)
        {
            level = 0;
            int at = (file ?? "").LastIndexOf('-');
            if (at < 0 || !file.StartsWith(Design + "-", StringComparison.OrdinalIgnoreCase) || !int.TryParse(file.Substring(at + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out level)) return null;
            HouseLine l = s_all.Find(x => x.Name.Length == at && file.StartsWith(x.Name, StringComparison.OrdinalIgnoreCase));
            return l != null && level >= 1 && level <= l.Steps.Count ? l : null;
        }

        public static bool Is(string file) => Read(file, out _) != null;
        public static HouseRecipe Recipe(string file) => Read(file, out int level)?.Steps[level - 1];
        /// <summary>Two levels of one house: the one can be made into the other while it stands.</summary>
        public static bool Same(string a, string b) => Read(a, out _) is HouseLine l && Read(b, out _) == l;

        /// <summary>The building, as if it had been read from a file. Null when the name isn't one of these.</summary>
        public static Blueprint Draw(string file)
        {
            HouseLine l = Read(file, out int level);
            if (l == null) return null;
            P3 off; // (drawn for the first time: where its last step has its middle)
            lock (l)
            {
                if (l.Offset.Flat == 0f) { P3 foot = Blueprint.Foot(Places(l.Goal)); l.Offset = new P3(-foot.X, 0f, -foot.Z); }
                off = l.Offset;
            }
            return Blueprint.Made(file, HouseOne.Build(l.Steps[level - 1]).Select(p => new BlueprintPart { Prefab = p.Prefab, Pos = new P3((float)p.X, (float)p.Y, (float)p.Z) + off, Rot = Turn.Yaw((float)p.Yaw) }));
        }

        internal static List<P3> Places(HouseRecipe r) => HouseOne.Build(r).Select(p => new P3((float)p.X, (float)p.Y, (float)p.Z)).ToList();
    }

    /// <summary>How big the versions of a house are, and how they differ.</summary>
    public static class HouseRules
    {
        /// <summary>How big a plot it needs, measured the way the village files do it (Blueprint.Reach, both ways).</summary>
        public static float Across(HouseRecipe r)
        {
            lock (s_across) if (s_across.TryGetValue(r.Name, out float known)) return known;
            List<P3> at = HouseLines.Places(r);
            P3 foot = Blueprint.Foot(at);
            float across = at.Max(p => (p - foot).Flat) * 2f;
            lock (s_across) s_across[r.Name] = across;
            return across;
        }

        private static readonly Dictionary<string, float> s_across = new Dictionary<string, float>(); // (drawing all of them takes a moment)

        /// <summary>The pieces that differ between two versions. What's the same piece in the same place stays where it is.</summary>
        public static HouseChange Change(HouseRecipe from, HouseRecipe to)
        {
            var c = new HouseChange();
            var old = new Dictionary<string, List<HousePart>>();
            foreach (HousePart p in HouseOne.Build(from)) { if (!old.TryGetValue(p.Key, out List<HousePart> l)) old[p.Key] = l = new List<HousePart>(); l.Add(p); }
            foreach (HousePart p in HouseOne.Build(to))
                if (old.TryGetValue(p.Key, out List<HousePart> l) && l.Count > 0) { l.RemoveAt(l.Count - 1); c.Stay++; }
                else c.New.Add(p);
            foreach (List<HousePart> l in old.Values) c.Away.AddRange(l);
            return c;
        }
    }
}
