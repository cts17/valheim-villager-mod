using System;

namespace Villagers
{
    /// <summary>
    /// Where a guard's round may go: dry ground, floors, stairs. Never through water, over a ledge, or up or down a slope as
    /// steep as a cliff's. A longer way round is always better.
    /// </summary>
    internal static class PatrolRules
    {
        /// <summary>Metres above the sea a spot must be to count as dry: waves wash over anything lower.</summary>
        public const float Dry = 0.2f;
        /// <summary>The steepest ground on a round, in metres up for each metre along (about 39 degrees).</summary>
        public const float Steepest = 0.8f;

        public static bool IsDry(float y, float sea) => y > sea + Dry;

        /// <summary>
        /// From one spot to its neighbour. flat: metres along; built: either is a floor or stairs, which are made to be walked.
        /// drop: a ledge, down only.
        /// </summary>
        public static bool Step(float fromY, float toY, float flat, bool built, bool drop, float sea) =>
            !drop && IsDry(fromY, sea) && IsDry(toY, sea) && (built || Math.Abs(toY - fromY) <= Math.Max(0.05f, flat) * Steepest);

        /// <summary>
        /// The part of a settlement its guards keep to, when water or cliffs split it: the one round its middle, unless that's
        /// only a scrap (a rock, an islet, a cellar). sizes: square metres.
        /// </summary>
        public static bool KeepsToMiddle(float middle, float largest) => middle >= 400f || middle >= largest * 0.25f;
    }
}
