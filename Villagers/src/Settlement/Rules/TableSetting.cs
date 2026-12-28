using System;
using System.Collections.Generic;

namespace Villagers
{
    internal enum TablePart { Food, Drink, Plate, Spoon, Knife, Bones }

    /// <summary>One thing on a table: where, in metres from the middle of its top, and how it's turned (degrees).</summary>
    internal class TablePlace
    {
        public TablePart Part;
        public float X, Z, Turn;
        public bool OnPlate;     // stands on someone's plate
        public int With = -1;    // only there while this food place (by its number among the foods) has something on it
    }

    /// <summary>What a table holds of one thing.</summary>
    internal class TableStock { public string Item; public int Amount; }

    /// <summary>
    /// How each dining table is laid, as if a few people were in the middle of a meal: plates with a knife and spoon in front of
    /// the benches, a drink by the right hand, dishes to share between them, and a plate somebody has finished. No game is in here.
    /// </summary>
    internal class TableSetting
    {
        public const float FoodWide = 0.58f, FoodHigh = 0.5f, DrinkWide = 0.36f, DrinkHigh = 0.36f, PlateWide = 0.5f;

        public readonly float HalfLength, HalfWidth;
        public readonly bool Round;
        public readonly List<TablePlace> Foods = new List<TablePlace>(), Drinks = new List<TablePlace>(), Rest = new List<TablePlace>();

        private TableSetting(float halfLength, float halfWidth, bool round = false) { HalfLength = halfLength; HalfWidth = halfWidth; Round = round; }

        /// <summary>Someone sitting at x, z, looking the way 'turn' says (0 = along z), and what's in front of them.</summary>
        private TableSetting Diner(float x, float z, float turn, float foodTurn = 0f)
        {
            int n = Foods.Count;
            Foods.Add(new TablePlace { Part = TablePart.Food, X = x, Z = z, Turn = turn + foodTurn, OnPlate = true });
            Put(TablePart.Plate, x, z, turn, 0f, 0f, 0f, n);
            Drinks.Add(At(TablePart.Drink, x, z, turn, 0.43f, 0.12f, 70f + 23f * n));
            Put(TablePart.Spoon, x, z, turn, 0.33f, -0.06f, 8f, n);
            Put(TablePart.Knife, x, z, turn, -0.33f, -0.05f, -7f, n);
            return this;
        }

        /// <summary>Someone who has eaten: a plate with the bones on it, the spoon left across.</summary>
        private TableSetting Finished(float x, float z, float turn, bool drink)
        {
            Put(TablePart.Plate, x, z, turn, 0f, 0f, 0f, 0);
            Put(TablePart.Bones, x, z, turn, -0.03f, 0.02f, 40f, 0);
            Put(TablePart.Knife, x, z, turn, 0.31f, -0.02f, 35f, 0);
            if (drink) Drinks.Add(At(TablePart.Drink, x, z, turn, 0.40f, 0.20f, 200f));
            return this;
        }

        private TableSetting Share(float x, float z, float turn)
        {
            Foods.Add(new TablePlace { Part = TablePart.Food, X = x, Z = z, Turn = turn });
            return this;
        }

        private TableSetting Drink(float x, float z, float turn)
        {
            Drinks.Add(new TablePlace { Part = TablePart.Drink, X = x, Z = z, Turn = turn });
            return this;
        }

        private void Put(TablePart p, float x, float z, float turn, float right, float ahead, float extra, int with)
        {
            TablePlace t = At(p, x, z, turn, right, ahead, extra);
            t.With = with;
            Rest.Add(t);
        }

        private static TablePlace At(TablePart p, float x, float z, float turn, float right, float ahead, float extra)
        {
            double a = turn * Math.PI / 180;
            float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
            return new TablePlace { Part = p, X = x + right * c + ahead * s, Z = z - right * s + ahead * c, Turn = turn + extra };
        }

        // Diners come first: they're served before the dishes in the middle are filled.
        public static readonly TableSetting[] All =
        {
            // the plain table: two people across from each other, a dish beside each
            new TableSetting(1.25f, 0.62f).Diner(-0.62f, -0.33f, 0f, 75f).Diner(0.62f, 0.33f, 180f, 15f)
                .Share(0.52f, -0.29f, 60f).Share(-0.50f, 0.30f, 200f).Drink(1.03f, -0.22f, 140f),
            // round: three people and a plate that's finished, dishes in the middle
            new TableSetting(1.25f, 1.25f, true).Diner(-0.10f, -0.90f, 0f, 20f).Diner(-0.72f, 0.52f, 125f, 75f).Diner(0.88f, 0.18f, 258f, 10f)
                .Share(0.04f, -0.22f, 40f).Share(0.26f, 0.36f, 160f).Share(-0.58f, -0.32f, 100f).Finished(0.12f, 0.95f, 180f, true),
            // the long heavy one: four people, one gone, dishes down the middle
            new TableSetting(3.25f, 0.95f).Diner(-1.75f, -0.62f, 0f, 75f).Diner(-0.95f, 0.62f, 180f, 10f).Diner(0.55f, -0.62f, 0f, 30f).Diner(1.55f, 0.62f, 180f, 70f)
                .Share(-0.20f, 0.02f, 60f).Share(-1.95f, 0.22f, 200f).Share(1.15f, 0.00f, 20f).Share(2.35f, 0.10f, 120f).Share(-0.90f, -0.28f, 330f)
                .Finished(1.85f, -0.62f, 0f, true).Drink(0.15f, 0.40f, 20f).Drink(-2.75f, -0.15f, 100f),
            // black marble: two people, one gone
            new TableSetting(1.27f, 0.74f).Diner(-0.72f, -0.42f, 0f, 20f).Diner(0.30f, 0.42f, 180f, 75f)
                .Share(0.16f, -0.20f, 60f).Share(-0.66f, 0.38f, 200f).Share(0.93f, 0.30f, 20f).Finished(0.72f, -0.45f, 0f, false).Drink(0.58f, 0.00f, 100f).Drink(-0.24f, 0.60f, 30f),
            // the long runed one, narrow: three people and one gone, sitting apart
            new TableSetting(2.0f, 0.60f).Diner(-1.30f, -0.31f, 0f, 75f).Diner(-0.35f, 0.31f, 180f, 10f).Diner(0.85f, -0.31f, 0f, 30f)
                .Share(-0.25f, -0.28f, 60f).Share(-1.35f, 0.28f, 200f).Share(0.42f, 0.28f, 20f).Share(1.68f, 0.00f, 120f)
                .Finished(1.05f, 0.35f, 180f, false).Drink(0.07f, 0.00f, 80f).Drink(-1.78f, 0.05f, 10f)
        };

        /// <summary>
        /// What stands on each place, by item: what stood there stays while the table still holds enough of it, every kind the
        /// table holds is shown if there's room, and the rest of the places go round the kinds, never more of one than there is.
        /// </summary>
        public static string[] Fill(string[] before, IList<TableStock> held, int places)
        {
            var now = new string[places];
            var shown = new Dictionary<string, int>();
            int Shown(string item) => shown.TryGetValue(item, out int n) ? n : 0;
            int Held(string item)
            {
                foreach (TableStock h in held) if (h.Item == item) return h.Amount;
                return 0;
            }
            for (int i = 0; i < places; i++)
            {
                string was = before != null && i < before.Length ? before[i] : null;
                if (was == null || Shown(was) >= Held(was)) continue;
                now[i] = was;
                shown[was] = Shown(was) + 1;
            }
            for (int i = 0; i < places; i++)
            {
                if (now[i] != null) continue;
                TableStock best = null;
                foreach (TableStock h in held)
                    if (h.Amount > Shown(h.Item) && (best == null || Shown(h.Item) < Shown(best.Item))) best = h;
                if (best == null) break;
                now[i] = best.Item;
                shown[best.Item] = Shown(best.Item) + 1;
            }
            foreach (TableStock h in held) // a new kind takes the place of one that's there more than once
            {
                if (h.Amount <= 0 || Shown(h.Item) > 0) continue;
                for (int i = places - 1; i >= 0; i--)
                {
                    if (now[i] == null || Shown(now[i]) < 2) continue;
                    shown[now[i]]--;
                    now[i] = h.Item;
                    shown[h.Item] = 1;
                    break;
                }
            }
            return now;
        }

        /// <summary>How many of a table's slots are for drinks; the others are for food.</summary>
        public static int DrinkSlots(int slots) => slots / 4;

        /// <summary>Whether the cook may put another stack on the table.</summary>
        public static bool RoomFor(bool drink, int slots, int foods, int drinks) =>
            foods + drinks < slots && (drink ? drinks < DrinkSlots(slots) : foods < slots - DrinkSlots(slots));
    }
}
