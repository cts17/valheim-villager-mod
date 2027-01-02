using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace NpcVillages.Tests
{
    /// <summary>"RulesTests houses FOLDER": writes every version of House 1 out, for the picture sheets and the checks that live outside the mod.</summary>
    internal static class HouseLab
    {
        public static int Export(string folder)
        {
            Directory.CreateDirectory(folder);
            string N(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
            foreach (HouseRecipe r in HouseRecipe.All())
                File.WriteAllLines(Path.Combine(folder, r.Name + ".parts"), HouseOne.Build(r).Select(p => string.Join(";", p.Prefab, N(p.X), N(p.Y), N(p.Z), N(p.Yaw), p.Stage, p.Loose ? 1 : 0, p.Deco ? 1 : 0)));
            if (HouseTests.Shapes() != null)
            {
                // what the mod's own checks say, beside it, to hold against the other ones
                var lines = new string[HouseRecipe.All().Count];
                System.Threading.Tasks.Parallel.For(0, lines.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
                {
                    HouseRecipe r = HouseRecipe.All()[i];
                    List<HousePart> parts = HouseOne.Build(r);
                    var time = System.Diagnostics.Stopwatch.StartNew();
                    List<string> wrong = new HouseChecks(parts, HouseTests.Shape).Problems(r);
                    long ms = time.ElapsedMilliseconds;
                    var c = new HouseChecks(parts, HouseTests.Shape);
                    File.WriteAllLines(Path.Combine(folder, r.Name + ".support"), c.Support().Select(N));
                    lines[i] = string.Join("\t", r.Name, parts.Count, N(HouseRules.Across(r)), N(c.SmokeDrift(parts.FindIndex(p => p.Prefab == "fire_pit"))), N(c.FloorReached()), ms, string.Join(" | ", wrong));
                });
                File.WriteAllLines(Path.Combine(folder, "checks.tsv"), lines);
            }
            Console.WriteLine($"{HouseRecipe.All().Count} houses written to {folder}");
            return 0;
        }
    }
}
