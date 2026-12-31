using System;

namespace NpcVillages
{
    /// <summary>A point or a size, in metres. Our own, so the rules and their tests need no game.</summary>
    public struct P3
    {
        public float X, Y, Z;
        public P3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static P3 operator +(P3 a, P3 b) => new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P3 operator -(P3 a, P3 b) => new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public float Flat => (float)Math.Sqrt(X * X + Z * Z);
        public override string ToString() => $"({X:0.##}, {Y:0.##}, {Z:0.##})";
    }

    /// <summary>A turn (a quaternion), with the game's own conventions: Y is up, a positive yaw turns Z towards X.</summary>
    public struct Turn
    {
        public float X, Y, Z, W;
        public Turn(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public static Turn None => new Turn(0f, 0f, 0f, 1f);

        public static Turn Yaw(float degrees)
        {
            double h = degrees * Math.PI / 360.0;
            return new Turn(0f, (float)Math.Sin(h), 0f, (float)Math.Cos(h));
        }

        public Turn Normal()
        {
            double n = Math.Sqrt((double)X * X + (double)Y * Y + (double)Z * Z + (double)W * W);
            return n < 1e-6 || double.IsNaN(n) || double.IsInfinity(n) ? None : new Turn((float)(X / n), (float)(Y / n), (float)(Z / n), (float)(W / n));
        }

        public Turn Back => new Turn(-X, -Y, -Z, W);

        /// <summary>First b, then a.</summary>
        public static Turn operator *(Turn a, Turn b) => new Turn(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y + a.Y * b.W + a.Z * b.X - a.X * b.Z,
            a.W * b.Z + a.Z * b.W + a.X * b.Y - a.Y * b.X,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        public static P3 operator *(Turn q, P3 v)
        {
            float tx = 2f * (q.Y * v.Z - q.Z * v.Y), ty = 2f * (q.Z * v.X - q.X * v.Z), tz = 2f * (q.X * v.Y - q.Y * v.X);
            return new P3(
                v.X + q.W * tx + q.Y * tz - q.Z * ty,
                v.Y + q.W * ty + q.Z * tx - q.X * tz,
                v.Z + q.W * tz + q.X * ty - q.Y * tx);
        }

        /// <summary>The turn about the upright axis, 0 to 360.</summary>
        public float YawDegrees
        {
            get
            {
                P3 f = this * new P3(0f, 0f, 1f);
                double d = Math.Atan2(f.X, f.Z) * 180.0 / Math.PI;
                return (float)(d < 0 ? d + 360.0 : d);
            }
        }
    }

    /// <summary>Ways to say where something is.</summary>
    public static class Ways
    {
        private static readonly string[] Names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        /// <summary>"80 m NW", from here to there. Z is north.</summary>
        public static string Say(P3 to)
        {
            double d = Math.Atan2(to.X, to.Z) * 180.0 / Math.PI;
            if (d < 0) d += 360.0;
            return $"{Math.Round(to.Flat):0} m {Names[(int)Math.Round(d / 45.0) % 8]}";
        }
    }
}
