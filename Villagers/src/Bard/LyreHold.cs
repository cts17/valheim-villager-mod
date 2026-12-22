using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Where the lyre and both hands go while a Bard plays. Worked out from where the shoulders are and which way the
    /// body faces, and sized by the length of the arm, so it's the same sitting or standing and for any build. Only
    /// plain vector sums here, like LyreShape.
    /// </summary>
    internal static class LyreHold
    {
        private const float UsualArm = 0.55f; // shoulder to wrist, what the numbers below are measured for

        public struct Frame
        {
            public Vector3 Foot, Right, Up, Front;        // the lyre: the middle of its foot, and its own directions
            public float Size;
            public Vector3 LeftWrist, RightWrist;
            public Vector3 LeftFingers, RightFingers;     // the way the fingers point
            public Vector3 LeftKnuckles, RightKnuckles;   // from the little finger's side to the first finger's
            public Vector3 LeftElbow, RightElbow;         // the way each elbow bends

            public Vector3 At(Vector3 p) => Foot + (Right * p.x + Up * p.y + Front * p.z) * Size;
        }

        /// <summary>The hold at this moment; right, up and fwd are the body's own directions.</summary>
        public static Frame At(Vector3 leftShoulder, Vector3 rightShoulder, Vector3 right, Vector3 up, Vector3 fwd, float arm, float time)
        {
            Frame f = default;
            float k = arm / UsualArm;
            Vector3 mid = (leftShoulder + rightShoulder) * 0.5f;
            f.Size = k;

            // Upright on the left thigh, its head leaning out past the left shoulder so the face stays clear, and
            // the strings turned a little to the right hand. It sways gently with the music.
            float lean = 0.30f + 0.025f * Mathf.Sin(time * 0.9f);
            float turn = 0.22f;
            f.Front = fwd * Mathf.Cos(turn) + right * Mathf.Sin(turn);
            Vector3 side = right * Mathf.Cos(turn) - fwd * Mathf.Sin(turn);
            f.Up = up * Mathf.Cos(lean) - side * Mathf.Sin(lean);
            f.Right = side * Mathf.Cos(lean) + up * Mathf.Sin(lean);
            f.Foot = mid + (right * -0.050f + up * -0.440f + fwd * 0.225f) * k;

            // The left hand comes round behind and holds the lyre's arm on that side.
            Vector3 grip = f.At(new Vector3(-0.117f, LyreShape.GripY, -0.020f));
            f.LeftFingers = Unit(f.Right * 0.45f + f.Front * 0.75f + f.Up * 0.45f);
            f.LeftKnuckles = Unit(f.Up - f.Right * 0.4f);
            f.LeftWrist = grip - f.LeftFingers * (0.075f * k);

            // The right hand crosses the strings.
            Strum(time, out float across, out float lift);
            Vector3 touch = f.At(new Vector3(across * 0.050f, LyreShape.StrumY - 0.018f * across, LyreShape.StringZ + 0.006f + lift));
            f.RightFingers = Unit(f.Right * -0.80f + f.Front * -0.50f + f.Up * (0.12f + 0.10f * across));
            f.RightKnuckles = Unit(f.Up + f.Right * 0.1f);
            f.RightWrist = touch - f.RightFingers * (0.150f * k);

            f.LeftElbow = Unit(-up - right * 0.55f - fwd * 0.15f);
            f.RightElbow = Unit(-up + right * 0.75f - fwd * 0.10f);
            return f;
        }

        /// <summary>
        /// The right hand's place in its strum: across the strings from 1 (its own side) to -1, and how far it is lifted
        /// off them. Eight beats that come round again: long strokes, a quick there-and-back, and a rest.
        /// </summary>
        public static void Strum(float time, out float across, out float lift)
        {
            const float beat = 0.55f;
            float at = Mathf.Repeat(time / beat, 8f);
            int n = Mathf.Min(7, (int)at);
            float t = at - n;
            switch (n)
            {
                case 2: case 6: // there and back, both on the strings
                    across = Mathf.Cos(t * Mathf.PI * 2f);
                    lift = 0f;
                    break;
                case 7: // a rest, the hand hanging off the strings while they ring
                    across = 1f;
                    lift = 0.035f * Mathf.Sin(t * Mathf.PI);
                    break;
                default: // a stroke across, then back through the air
                    if (t < 0.40f) { across = Mathf.Cos(t / 0.40f * Mathf.PI); lift = 0f; }
                    else
                    {
                        float b = (t - 0.40f) / 0.60f;
                        across = -Mathf.Cos(b * Mathf.PI);
                        lift = 0.030f * Mathf.Sin(b * Mathf.PI);
                    }
                    break;
            }
        }

        /// <summary>Where the elbow goes for a hand to reach a spot; the spot is drawn in when it's out of reach.</summary>
        public static Vector3 Elbow(Vector3 shoulder, ref Vector3 wrist, float upper, float fore, Vector3 bend)
        {
            Vector3 to = wrist - shoulder;
            float d = Mathf.Sqrt(to.sqrMagnitude);
            Vector3 dir = d > 1e-4f ? to / d : bend;
            d = Mathf.Clamp(d, Mathf.Abs(upper - fore) + 0.01f, (upper + fore) * 0.995f);
            wrist = shoulder + dir * d;
            float along = (upper * upper - fore * fore + d * d) / (2f * d);
            float out2 = Mathf.Max(0f, upper * upper - along * along);
            Vector3 side = Unit(bend - dir * Vector3.Dot(bend, dir));
            return shoulder + dir * along + side * Mathf.Sqrt(out2);
        }

        private static Vector3 Unit(Vector3 v)
        {
            float m = Mathf.Sqrt(v.sqrMagnitude);
            return m > 1e-6f ? v / m : v;
        }
    }
}
