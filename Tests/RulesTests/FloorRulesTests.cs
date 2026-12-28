using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Nobody is sent up on a roof.</summary>
    internal static class FloorRulesTests
    {
        private static void Roofs()
        {
            T.True(FloorRules.RoofName("wood_roof_45"), "thatch");
            T.True(FloorRules.RoofName("Piece_grausten_Roof_45"), "any case");
            T.False(FloorRules.RoofName("wood_floor"), "a floor");
            T.False(FloorRules.RoofName(null), "no name");
        }

        private static void Floor()
        {
            float[] h = { 8f, 4f, 0f };
            T.Eq(2, FloorRules.Nearest(h, new[] { true, true, true }, 3, 0.2f), "from the ground, the ground");
            T.Eq(1, FloorRules.Nearest(h, new[] { true, true, true }, 3, 4.1f), "from upstairs, upstairs");
            T.Eq(1, FloorRules.Nearest(h, new[] { true, true, false }, 3, 0f), "no room below");
            T.Eq(-1, FloorRules.Nearest(h, new[] { false, false, false }, 3, 0f), "nowhere");
            T.Eq(-1, FloorRules.Nearest(h, new[] { true, true, true }, 0, 0f), "nothing found");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("floors: roofs by name", Roofs));
            to.Add(new KeyValuePair<string, Action>("floors: the nearest one", Floor));
        }
    }
}
