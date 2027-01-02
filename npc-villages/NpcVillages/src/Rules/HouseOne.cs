using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages
{
    /// <summary>The choices that make one house out of a design.</summary>
    public sealed class HouseRecipe
    {
        public const int ShortHouse = 6, MiddleHouse = 8, LongHouse = 10;

        public bool Plains;     // what the village can get: Plains resources, or only up to the Black Forest's
        public int Length = MiddleHouse;
        public bool Shingles;   // needs Plains (tar)
        public bool Porch;
        public int Wing;        // a side room: 0 none, 1 to the right when you leave by the door, -1 to the left

        public int Beds => Length == ShortHouse ? 2 : 4;
        public bool Valid => (Length == ShortHouse || Length == MiddleHouse || Length == LongHouse) && Wing >= -1 && Wing <= 1 && (Plains || !Shingles);

        /// <summary>How it's saved, and the name of its file when it's written out.</summary>
        public string Name => $"house1_{(Plains ? "plains" : "forest")}_{Length}m_{(Shingles ? "shingles" : "thatch")}{(Porch ? "_porch" : "")}{(Wing == 0 ? "" : Wing > 0 ? "_wingright" : "_wingleft")}";

        public static HouseRecipe Read(string name) => All().Find(r => r.Name == name);

        public static List<HouseRecipe> All()
        {
            var list = new List<HouseRecipe>();
            foreach (bool plains in new[] { false, true })
                foreach (int length in new[] { ShortHouse, MiddleHouse, LongHouse })
                    foreach (bool shingles in new[] { false, true })
                        foreach (bool porch in new[] { false, true })
                            foreach (int wing in new[] { 0, 1, -1 })
                            {
                                var r = new HouseRecipe { Plains = plains, Length = length, Shingles = shingles, Porch = porch, Wing = wing };
                                if (r.Valid) list.Add(r);
                            }
            return list;
        }

        /// <summary>It can be made into that one while it stands: nothing it has is taken away, and the chimney stays where it is.</summary>
        public bool GrowsInto(HouseRecipe to) =>
            to.Valid && to.Length == Length && to.Name != Name && (to.Plains || !Plains) && (to.Shingles || !Shingles) && (to.Porch || !Porch) && (Wing == 0 || to.Wing == Wing);
    }

    /// <summary>
    /// House 1, the log cottage: one room 6 m wide, the door in the front gable, a fire under a stone stack in the back one, beds
    /// along the sides. Drawn in the order it would be built in: floor, frame, roof, walls, windows, trim. Roof rows are
    /// counted from the back wall, so a porch or a side room can be added later without
    /// taking the rest down.
    /// </summary>
    public static class HouseOne
    {
        private const double F = .5, T = 3, WingWall = 7.35; // floor, top of the side walls, the side room's outer wall

        /// <summary>The middle of the side room, and of the window there is without one: the chests stand under it, a bed on either side. The long house has its 2 m more at the door, so the beds stay near the fire.</summary>
        private static double Middle(HouseRecipe r) => r.Length == HouseRecipe.LongHouse ? 6 : 4;

        public static List<HousePart> Build(HouseRecipe r)
        {
            if (!r.Valid) throw new ArgumentException("no such house: " + r.Name);
            var b = new HouseKit(r.Plains, r.Shingles ? "darkwood" : "wood");
            double l = r.Length, z0 = r.Porch ? -2 : -1, Mid = Middle(r);
            int[] S = HouseKit.Sides;
            bool WingAt(int s) => r.Wing == s;
            // what's drawn in here is drawn for a side room at the right, with its middle as the zero point
            void Wing(Action draw) { if (r.Wing != 0) b.Frame(0, Mid, r.Wing > 0 ? 0 : 180, draw); }

            b.Stage("floorplan");
            foreach (int x in new[] { -2, 0, 2 })
                for (int z = 1; z < l; z += 2) if (x != 0 || z != l - 1) b.Add("wood_floor", x, F - .05, z);
            b.Add("stone_floor_2x2", 0, 0, l - 1);
            int m = b.Mark;
            b.Add("stone_floor_2x2", 0, -.01, l);
            if (r.Porch) foreach (int x in new[] { -2, 0, 2 }) b.Add("stone_floor_2x2", x, 0, -1);
            Wing(() => { foreach (int x in new[] { 4, 6 }) foreach (int z in S) b.Add("stone_floor_2x2", x, 0, z); });
            b.Loose(m);

            b.Stage("frame"); // log walls, their courses interlock at the corners
            foreach (int s in S)
                for (int i = 0; i < 6; i++)
                {
                    double y = .25 + .5 * i;
                    bool window = 1.5 < y && y < 2.5;
                    var holes = new List<double>();
                    if (l == HouseRecipe.LongHouse && window) holes.Add(2);
                    if (WingAt(s) ? y > .5 : window) holes.Add(Mid);
                    if (holes.Count == 0) { b.Lay("wood_wall_log_4x0.5", 'z', 3 * s, -.4, l + .4, y, 4); continue; }
                    double from = -.4;
                    foreach (double hole in holes) { b.Lay("wood_wall_log", 'z', 3 * s, from, hole - 1, y); from = hole + 1; }
                    b.Lay("wood_wall_log", 'z', 3 * s, from, l + .4, y);
                }
            foreach (double z in new[] { 0, l })
            {
                m = b.Mark;
                for (int i = 0; i < 7; i++)
                    foreach (int s in S)
                        if (i < 5) b.Lay("wood_wall_log", 'x', z, s > 0 ? 1 : -3.4, s > 0 ? 3.4 : -1, .5 * i);
                        else if (i < 6) b.Add("wood_wall_log", 2.1 * s, 2.5, z);
                        else { b.Add("wood_beam_1", 1.5 * s, 3, z); b.Add("wood_beam_1", 2.3 * s, 2.99, z); }
                b.Loose(m);
            }
            foreach (double z in new[] { 0, l }) // both gables carry the ridge and the purlins
            {
                b.Lay("wood_wall_log", 'x', z, -1.6, 1.6, 3.75);
                m = b.Mark; b.Add("wood_pole_log", 0, 4.75, z); b.Loose(m);
            }
            b.Lay("wood_wall_log", 'z', 0, z0 + .1, l, 5.45);
            foreach (int s in S) b.Lay("wood_wall_log", 'z', 1.6 * s, z0 + .1, l, 3.62);
            if (r.Porch)
            {
                m = b.Mark;
                foreach (int s in S) { b.Add("stone_wall_1x1", 3 * s, .5, -1.5); b.Add("wood_pole2", 3 * s, 1.9, -1.6); b.Add("wood_beam", 3 * s, 2.72, -1, 90); }
                b.Loose(m);
            }
            Wing(() =>
            {
                m = b.Mark;
                b.Lay("wood_wall_log", 'z', 2.15, -2, 2, 3.72); // carries the edge of the old roof over the opening
                foreach (double z in new[] { -2.35, 2.35 }) b.Stone('x', z, 3.4, 7.85, .5, 1.5, 2.5);
                b.Stone('z', WingWall, -1.85, 1.85, .5);
                foreach (double y in new[] { 1.5, 2.5 }) foreach (int z in new[] { -2, 0, 2 }) b.Add("stone_wall_1x1", WingWall - (z != 0 ? .01 : 0), y, z); // leaves two holes 1 x 2 for the window
                foreach (int z in new[] { -2, 2 }) { b.Lay("wood_wall_log", 'x', z, 2.9, 7.9, 3.3); b.Lay("wood_wall_log", 'x', z, 2.9, 7.9, 3.75); }
                b.Add("wood_pole2", WingWall, 4.8, 0);
                foreach (int z in S) b.Add("wood_wall_log", WingWall, 3.25, z, 90);
                b.Lay("wood_beam", 'x', 0, 1, 8.2, 5.64);
                b.Loose(m);
            });

            b.Stage("roof");
            b.Roof45(4, 2, Rows(r), (x, z) => r.Wing != 0 && x * r.Wing > .5 && (Math.Abs(z - Mid) < 1.5 || r.Shingles && x * r.Wing > 2 && Math.Abs(Math.Abs(z - Mid) - 3) < .1));
            Wing(() =>
            {
                m = b.Mark;
                string k = b.Roofing;
                b.Frame(0, 0, 90, () =>
                {
                    foreach (int s in S) foreach (double x in new[] { 3.15, 5.1, 6.7, 7.3 }) b.Add(k + "_roof_45", 2 * s, 4, x, s > 0 ? HouseKit.Right : HouseKit.Left);
                    foreach (double x in new[] { 7.3, 6.7, 5, 3 }) b.Add(k + "_roof_top_45", 0, 5, x, 90);
                });
                b.Add(k + "_roof_icorner_45", 1, 4, 1); b.Add(k + "_roof_icorner_45", 1, 4, -1, 90); // the valleys where the two roofs meet
                // a shingled valley has a board in it: down to the eaves, or it ends halfway
                if (r.Shingles) { b.Add(k + "_roof_icorner_45", 3, 2, 3); b.Add(k + "_roof_icorner_45", 3, 2, -3, 90); }
                b.Loose(m);
            });

            b.Stage("walls");
            b.Gable(0, T, 1);
            b.Gable(l, T, -1);
            m = b.Mark; b.Add("wood_wall_half", 0, 4.1, 0); b.Add("woodwall", 0, 3.5, l); b.Loose(m);
            Wing(() =>
            {
                b.Frame(WingWall, 0, 90, () => { foreach (int s in S) { b.Add("wood_wall_half", s, 3.6, 0); b.Add("wood_wall_roof_45", s, 3.7, 0, s > 0 ? 180 : 0); } });
                foreach (int z in S) b.Add("wood_wall_quarter", 3, 3, 1.5 * z, 90);
            });
            b.Frame(0, l, 0, () => Chimney(b));
            b.Add("fire_pit", 0, F + .01, l);

            b.Stage("windows");
            foreach (int s in S)
            {
                double yaw = s > 0 ? HouseKit.Right : HouseKit.Left;
                if (!WingAt(s)) b.Wall(3 * s, Mid, yaw, 1.5).Window(.25);
                if (l == HouseRecipe.LongHouse) b.Wall(3 * s, 2, yaw, 1.5).Window(.25);
            }
            Wing(() => b.Wall(WingWall, 0, HouseKit.Right, 1).Arcade());
            Door(b);

            b.Stage("trim");
            b.Frame(0, l, 0, () => { Mantel(b); ChimneyTrim(b); });
            b.Edge(4, 2, z0 - .06);
            HouseWall t = b.Wall(0, 0, HouseKit.Front, 0);
            t.Across(-1.9, 1.9, 4, .24);
            t.Up(0, 4.1, 5.5, .2);
            if (!r.Porch) foreach (int s in S) t.At("stone_fence", 2.5 * s, -.5, .75);
            else
            {
                foreach (int s in S) { b.Add("wood_beam_45", 3 * s, 1.95, -.9, 90); b.Post(3.5 * s, -2, 0, 1); b.Post(2.5 * s, -2, 0, 1); }
                HouseWall p = b.Wall(0, -2, HouseKit.Front, 0);
                p.Across(-2.2, 2.2, 3.7, -.1);
                p.Slant(-.95, 4.6, 1, -.1); p.Slant(.95, 4.6, -1, -.12);
                p.Up(0, 3.8, 5, -.1);
            }
            Wing(() =>
            {
                const double z1 = 2.85, x1 = 7.85; // (the side rails a little lower than the wall's top: the roof comes down over them)
                foreach (int z in S) { b.Post(x1, z1 * z, 0, 3); b.Rail(3.5, z1 * z, x1, z1 * z, 2.9); b.Rail(3.5, z1 * z, x1, z1 * z, .1); }
                b.Rail(x1, -z1, x1, z1, 3); b.Rail(x1, -z1, x1, z1, .1);
                b.Frame(0, 0, 90, () => b.Edge(3, 3, 8.36));
                HouseWall g = b.Wall(WingWall, 0, HouseKit.Right, 0);
                g.Up(0, 3.1, 5.4, .2); g.Slant(.95, 4, -1, .2); g.Slant(-.95, 4, 1, .2);
                HouseWall o = b.Wall(3, 0, HouseKit.Right, 0);
                foreach (int s in S) { o.Up(1.1 * s, F, 3.5, .28); o.Up(1.1 * s, F, 3.5, -.28); }
            });
            // one row of steps, sunk until its top is level with the floor: nobody has to jump
            b.Add(r.Plains ? "stone_stair" : "wood_stair", 0, F - 1, r.Porch ? -3 : -1, HouseKit.Front);
            b.Add("piece_walltorch", 1.75, 2.5, -.28, HouseKit.Front - 90);
            Wing(() => b.Add("piece_walltorch", 5.5, 2.6, 1.8, HouseKit.Front - 90));

            b.Stage("inside");
            foreach (int s in S)
            {
                b.Add("bed", 2.13 * s, F + .02, Mid - 2.3);
                if (r.Beds == 4) b.Add("bed", 2.13 * s, F + .02, Mid + 2.3, 180);
                if (WingAt(s)) continue; // their chests stand in the side room
                b.Add("piece_chest_wood", 1.93 * s, F, Mid - .42, 180);
                if (r.Beds == 4) b.Add("piece_chest_wood", 1.93 * s, F, Mid + .42);
            }
            Wing(() => { b.Add("piece_chest_wood", 4.35, F, -1.4); if (r.Beds == 4) b.Add("piece_chest_wood", 4.35, F, 1.4, 180); });
            return b.Turned();
        }

        /// <summary>The roof's rows, counted from the back. Only the one at the front edge changes when a porch is added.</summary>
        public static List<double> Rows(HouseRecipe r)
        {
            var rows = new List<double>();
            for (double z = r.Length - 1; z > .5; z -= 2) rows.Add(z);
            rows.Add(r.Porch ? -1 : 0);
            return rows;
        }

        /// <summary>Somewhere on the floor of each room, for the checks.</summary>
        public static List<P3> Rooms(HouseRecipe r)
        {
            var rooms = new List<P3> { new P3(0f, .5f, -(float)(r.Length == HouseRecipe.ShortHouse ? 3 : Middle(r))) };
            if (r.Wing != 0) rooms.Add(new P3(-5.3f * r.Wing, .5f, -(float)Middle(r)));
            return rooms;
        }

        private static void Door(HouseKit b)
        {
            b.Add("wood_gate", 0, F + 1, 0, HouseKit.Front);
            HouseWall t = b.Wall(0, 0, HouseKit.Front, F);
            foreach (double d in new[] { .3, -.3 })
            {
                foreach (int s in HouseKit.Sides) t.Up(1.16 * s, 0, 3, d);
                t.Across(-1.5, 1.5, 3.16, d + .02, d > 0);
            }
        }

        // ---- the stone stack outside the back wall, in its own frame: the wall at z 0, outside to +z ----

        private const double Top = 7, Neck = 3, Closed = 5; // from Closed up it also shuts the side towards the house

        private static void Chimney(HouseKit b)
        {
            const string one = "stone_wall_1x1", two = "stone_wall_2x1";
            int k = 0, m = b.Mark;
            for (double y = .5; y < Top; y++, k++)
            {
                bool o = k % 2 == 1;
                if (y < Neck)
                {
                    if (o) { foreach (int s in HouseKit.Sides) { b.Add(one, 1.5 * s, y, .5); b.Add(two, s, y, 1.5); } }
                    else { foreach (int s in HouseKit.Sides) b.Add(two, 1.5 * s, y, 1, 90); b.Add(two, 0, y, 1.5); }
                    continue;
                }
                foreach (int s in HouseKit.Sides) { if (o) b.Add(one, .9 * s, y, .5); else b.Add(two, .9 * s, y, .9, 90); }
                if (o) { b.Add(two, -.4, y, 1.4); b.Add(one, .9, y, 1.41); } else b.Add(one, 0, y, 1.38);
                if (y > Closed) { b.Add(two, o ? .4 : -.4, y, -.5); b.Add(one, o ? -.9 : .9, y, -.49); }
            }
            b.Loose(m);
            m = b.Mark;
            const double z0 = -.5;
            foreach (int u in HouseKit.Sides)
            {
                foreach (double v in new[] { z0, 1.5 }) b.Add("wood_pole", u * .95, Top + .45, v);
                b.Lay("wood_beam", 'z', .95 * u, z0 - .6, 2.1, Top + .92);
            }
            b.Cap(Top + .55, 0, 1);
            b.Run("wood_beam", 'z', 0, -.5, 1.5, Top + 1.5);
            b.Loose(m);
            b.CapEdge(Top + .55, -1.06); b.CapEdge(Top + .55, 2.06);
        }

        private static void ChimneyTrim(HouseKit b)
        {
            foreach (int s in HouseKit.Sides) { b.Post(2 * s, 2, 0, Neck); b.Post(1.4 * s, 1.9, Neck, Top); b.Post(1.4 * s, -1, Closed, Top); }
            b.Rail(-2, 2, 2, 2, Neck - .02);
            foreach (int s in HouseKit.Sides) b.Rail(2 * s, 0, 2 * s, 2, Neck - .03);
        }

        /// <summary>The frame round the fire, on the room's side.</summary>
        private static void Mantel(HouseKit b)
        {
            HouseWall t = b.Wall(0, 0, HouseKit.Front, 0);
            foreach (int s in HouseKit.Sides) t.Up(1.1 * s, F, 2.5, .25);
            t.Across(-1.5, 1.5, 2.6, .29, true);
        }
    }
}
