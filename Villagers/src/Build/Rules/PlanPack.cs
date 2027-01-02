using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Villagers
{
    /// <summary>
    /// A building as it's kept on its sign or board: small enough to be saved with the world and sent to the other players, so
    /// only the one who placed it needs the file. Places to 2 mm, turns to a few thousandths of a degree.
    /// The pieces stay in the order they're given: that order is the building order, and a piece's number in it.
    /// </summary>
    internal static class PlanPack
    {
        private const byte Version = 1;
        private const float Fine = 0.002f;

        public static byte[] Pack(IList<PlanPart> parts)
        {
            var names = new List<string>();
            var at = new Dictionary<string, int>();
            float far = 0f;
            foreach (PlanPart p in parts)
            {
                if (!at.ContainsKey(p.Prefab)) { at[p.Prefab] = names.Count; names.Add(p.Prefab); }
                far = Math.Max(far, Math.Max(Math.Abs(p.X), Math.Max(Math.Abs(p.Y), Math.Abs(p.Z))));
            }
            float unit = Math.Max(Fine, far / 32000f);
            using (var ms = new MemoryStream())
            {
                using (var z = new DeflateStream(ms, CompressionMode.Compress, true))
                using (var w = new BinaryWriter(z, Encoding.UTF8))
                {
                    w.Write(Version);
                    w.Write((ushort)names.Count);
                    foreach (string n in names) w.Write(n);
                    w.Write(parts.Count);
                    w.Write(unit);
                    // column by column, which packs far smaller than piece by piece
                    foreach (PlanPart p in parts) w.Write((ushort)at[p.Prefab]);
                    short S(float v) => (short)Math.Round(v / unit);
                    foreach (PlanPart p in parts) w.Write(S(p.X));
                    foreach (PlanPart p in parts) w.Write(S(p.Y));
                    foreach (PlanPart p in parts) w.Write(S(p.Z));
                    foreach (PlanPart p in parts) WriteTurn(w, p);
                    int scaled = 0;
                    foreach (PlanPart p in parts) if (p.Scaled) scaled++;
                    w.Write(scaled);
                    for (int i = 0; i < parts.Count; i++)
                        if (parts[i].Scaled) { w.Write(i); w.Write(parts[i].Sx); w.Write(parts[i].Sy); w.Write(parts[i].Sz); }
                }
                return ms.ToArray();
            }
        }

        /// <summary>Three of the turn's four numbers, and which one was left out (the largest: the others say what it is).</summary>
        private static void WriteTurn(BinaryWriter w, PlanPart p)
        {
            float[] q = { p.Qx, p.Qy, p.Qz, p.Qw };
            int big = 0;
            for (int i = 1; i < 4; i++) if (Math.Abs(q[i]) > Math.Abs(q[big])) big = i;
            float sign = q[big] < 0f ? -1f : 1f;
            w.Write((byte)big);
            for (int i = 0; i < 4; i++) if (i != big) w.Write((short)Math.Round(q[i] * sign * 32767f));
        }

        private static void ReadTurn(BinaryReader r, ref PlanPart p)
        {
            int big = r.ReadByte() & 3;
            var q = new float[4];
            float sum = 0f;
            for (int i = 0; i < 4; i++)
            {
                if (i == big) continue;
                q[i] = r.ReadInt16() / 32767f;
                sum += q[i] * q[i];
            }
            q[big] = (float)Math.Sqrt(Math.Max(0f, 1f - sum));
            p.Qx = q[0]; p.Qy = q[1]; p.Qz = q[2]; p.Qw = q[3];
        }

        /// <summary>The pieces again, and the names of the kinds of piece, or null when it can't be read.</summary>
        public static List<PlanPart> Unpack(byte[] data)
        {
            if (data == null || data.Length == 0) return null;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var z = new DeflateStream(ms, CompressionMode.Decompress))
                using (var r = new BinaryReader(z, Encoding.UTF8))
                {
                    if (r.ReadByte() != Version) return null;
                    var names = new string[r.ReadUInt16()];
                    for (int i = 0; i < names.Length; i++) names[i] = r.ReadString();
                    int n = r.ReadInt32();
                    if (n < 0 || n > PlanPart.Most) return null;
                    float unit = r.ReadSingle();
                    var a = new PlanPart[n];
                    for (int i = 0; i < n; i++) { a[i].Prefab = names[r.ReadUInt16()]; a[i].Sx = a[i].Sy = a[i].Sz = 1f; }
                    for (int i = 0; i < n; i++) a[i].X = r.ReadInt16() * unit;
                    for (int i = 0; i < n; i++) a[i].Y = r.ReadInt16() * unit;
                    for (int i = 0; i < n; i++) a[i].Z = r.ReadInt16() * unit;
                    for (int i = 0; i < n; i++) ReadTurn(r, ref a[i]);
                    int scaled = r.ReadInt32();
                    for (int k = 0; k < scaled; k++)
                    {
                        int i = r.ReadInt32();
                        float x = r.ReadSingle(), y = r.ReadSingle(), s = r.ReadSingle();
                        if (i < 0 || i >= n) return null;
                        a[i].Sx = x; a[i].Sy = y; a[i].Sz = s;
                    }
                    return new List<PlanPart>(a);
                }
            }
            catch (Exception) { return null; }
        }
    }
}
