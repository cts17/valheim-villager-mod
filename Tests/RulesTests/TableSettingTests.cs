using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>What's seen on the dining tables.</summary>
    internal static class TableSettingTests
    {
        private static List<TableStock> Held(params object[] x)
        {
            var l = new List<TableStock>();
            for (int i = 0; i < x.Length; i += 2) l.Add(new TableStock { Item = (string)x[i], Amount = (int)x[i + 1] });
            return l;
        }

        private static string Show(string[] places) => string.Join(" ", places.Select(p => p ?? "-"));

        private static void Fills()
        {
            T.Eq("a b a b", Show(TableSetting.Fill(null, Held("a", 5, "b", 5), 4)), "kinds take turns");
            T.Eq("a b a -", Show(TableSetting.Fill(null, Held("a", 2, "b", 1), 4)), "never more than there is");
            T.Eq("a b c d", Show(TableSetting.Fill(null, Held("a", 9, "b", 9, "c", 9, "d", 9, "e", 9), 4)), "more kinds than places");
            T.Eq("- - -", Show(TableSetting.Fill(null, Held(), 3)), "an empty table");
        }

        private static void Stays()
        {
            string[] was = { "a", "b", "a", "b" };
            T.Eq("a b a b", Show(TableSetting.Fill(was, Held("b", 3, "a", 4), 4)), "nothing moves while there's enough");
            T.Eq("- b - b", Show(TableSetting.Fill(was, Held("b", 2), 4)), "what's eaten goes, the rest stays put");
            T.Eq("a b a c", Show(TableSetting.Fill(was, Held("a", 4, "b", 4, "c", 1), 4)), "a new dish gets a place");
            T.Eq("a b", Show(TableSetting.Fill(new[] { "a", "b" }, Held("a", 1, "b", 1, "c", 1), 2)), "but not that of the only one of its kind");
        }

        private static void Layouts()
        {
            T.Eq("4/3 6/4 9/7 5/4 7/5", string.Join(" ", TableSetting.All.Select(s => s.Foods.Count + "/" + s.Drinks.Count)), "foods and drinks on each table");
            for (int k = 0; k < TableSetting.All.Length; k++)
            {
                TableSetting s = TableSetting.All[k];
                var x = new List<TablePlace>();
                var r = new List<float>();
                foreach (TablePlace p in s.Foods) { x.Add(p); r.Add(TableSetting.FoodWide / 2); }
                foreach (TablePlace p in s.Drinks) { x.Add(p); r.Add(0.13f); }
                foreach (TablePlace p in s.Rest)
                {
                    T.True(p.With >= 0 && p.With < s.Foods.Count, $"table {k}: a {p.Part} belongs to a food");
                    if (p.Part == TablePart.Plate && !s.Foods.Any(f => f.X == p.X && f.Z == p.Z)) { x.Add(p); r.Add(TableSetting.PlateWide / 2); }
                }
                for (int i = 0; i < x.Count; i++)
                {
                    bool on = s.Round ? Math.Sqrt(x[i].X * x[i].X + x[i].Z * x[i].Z) + r[i] <= s.HalfLength
                        : Math.Abs(x[i].X) + r[i] <= s.HalfLength + 0.001f && Math.Abs(x[i].Z) + r[i] <= s.HalfWidth + 0.001f;
                    T.True(on, $"table {k}: {x[i].Part} {i} is on the table");
                    for (int j = i + 1; j < x.Count; j++)
                        T.True(Math.Sqrt(Math.Pow(x[i].X - x[j].X, 2) + Math.Pow(x[i].Z - x[j].Z, 2)) >= r[i] + r[j] - 0.001, $"table {k}: {x[i].Part} {i} is clear of {x[j].Part} {j}");
                }
            }
        }

        private static void Slots()
        {
            T.Eq(2, TableSetting.DrinkSlots(8), "drinks on the plain table");
            T.Eq(4, TableSetting.DrinkSlots(16), "drinks on a long one");
            T.True(TableSetting.RoomFor(false, 8, 5, 0), "a sixth food");
            T.False(TableSetting.RoomFor(false, 8, 6, 0), "the rest is for drinks");
            T.True(TableSetting.RoomFor(true, 8, 6, 1), "a second drink");
            T.False(TableSetting.RoomFor(true, 8, 3, 2), "no third");
            T.False(TableSetting.RoomFor(true, 8, 8, 0), "a table full of food");
        }

        private static void Ware()
        {
            foreach (TableWare w in new[] { TableWare.Plate(), TableWare.Spoon() })
            {
                T.True(w.Points.Count > 0 && w.Points.Count % 9 == 0 && w.Points.Count == w.Normals.Count, "whole faces");
                T.True(w.Points.Where((_, i) => i % 3 == 1).Min() >= 0f, "nothing under the table top");
            }
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("dining table: what's on each place", Fills));
            to.Add(new KeyValuePair<string, Action>("dining table: things stay where they are", Stays));
            to.Add(new KeyValuePair<string, Action>("dining table: nothing overlaps or hangs over", Layouts));
            to.Add(new KeyValuePair<string, Action>("dining table: room for food and drink", Slots));
            to.Add(new KeyValuePair<string, Action>("dining table: plate and spoon", Ware));
        }
    }
}
