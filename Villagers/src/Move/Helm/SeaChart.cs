using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The sea read from the game's own map, for planning a way (SeaRouteRules). The heights cover the whole world, 12 m to a
    /// square; what's explored is this player's map, with what a cartography table shared. The planning runs on a thread
    /// of its own, so the game never waits for it. Only on a player's game: a dedicated server has no map.
    /// </summary>
    internal static class SeaChart
    {
        private static byte[] s_depth;     // of this world, made on the first plan
        private static byte[] s_ground;    // the same for carts (RoadRules)
        private static int s_world;        // counts worlds, so an answer about the last one is dropped
        private static volatile Job s_job;

        private class Job { public int World; public SeaPlan Plan; public byte[] Depth; public bool Land; public string Error; public bool Done; public Action<SeaPlan> Then; }

        internal static void ResetWorld() { s_depth = s_ground = null; s_job = null; s_world++; }

        public static bool Busy => s_job != null;

        /// <summary>
        /// Plans a way; 'then' is called from Tick with the answer, null if it couldn't be planned. False: no map to read. land: for
        /// a cart, over ground explored or not.
        /// </summary>
        public static bool Plan(Vector3 from, Vector3 to, List<float[]> blocks, bool ashlandsReady, Action<SeaPlan> then, bool land = false)
        {
            Minimap mm = Minimap.instance;
            if (mm == null || ZoneSystem.instance == null || mm.m_explored == null || mm.m_exploredOthers == null) return false;
            int n = mm.m_textureSize;
            float cell = mm.m_pixelSize, water = ZoneSystem.instance.m_waterLevel;
            byte[] depth = land ? s_ground : s_depth;
            ushort[] halves = null;
            float[] floats = null;
            if (depth == null)
            {
                Texture2D tex = mm.m_heightTexture;
                if (tex == null || !tex.isReadable || tex.width != n || tex.height != n) return false;
                if (tex.format == TextureFormat.RHalf) halves = tex.GetRawTextureData<ushort>().ToArray();
                else if (tex.format == TextureFormat.RFloat) floats = tex.GetRawTextureData<float>().ToArray();
                else
                {
                    Color[] px = tex.GetPixels();
                    floats = new float[px.Length];
                    for (int i = 0; i < px.Length; i++) floats[i] = px[i].r;
                }
            }
            BitArray mine = new BitArray(mm.m_explored), shared = new BitArray(mm.m_exploredOthers);
            List<float[]> around = blocks != null ? new List<float[]>(blocks) : null;
            var job = new Job { World = s_world, Then = then, Land = land };
            s_job = job; // the latest order counts; an earlier one's answer is dropped
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    if (depth == null)
                    {
                        if (land) depth = RoadRules.Ground(n, i => halves != null ? Mathf.HalfToFloat(halves[i]) : floats[i], water);
                        else depth = new byte[n * n];
                        for (int i = 0; i < depth.Length && !land; i++)
                        {
                            float h = halves != null ? Mathf.HalfToFloat(halves[i]) : floats[i];
                            depth[i] = h >= water ? (byte)0 : (byte)Math.Min(255f, (water - h) * 4f);
                        }
                        job.Depth = depth;
                    }
                    // the explored squares lie half a square off the heights': all four a square of water touches must be known
                    var seen = new bool[n * n];
                    for (int i = 0; land && i < seen.Length; i++) seen[i] = true;
                    for (int z = 0; z < n - 1 && !land; z++)
                        for (int x = 0; x < n - 1; x++)
                        {
                            int i = z * n + x;
                            seen[i] = (mine[i] || shared[i]) && (mine[i + 1] || shared[i + 1]) && (mine[i + n] || shared[i + n]) && (mine[i + n + 1] || shared[i + n + 1]);
                        }
                    var map = new SeaMap { Size = n, Cell = cell, Depth = depth, Seen = seen };
                    if (!ashlandsReady && !land) map.Hot = (x, z) => WorldGenerator.GetAshlandsOceanGradient(x, z) >= 0f; // where the game starts to burn her
                    job.Plan = SeaRouteRules.Plan(map, new SeaPoint(from.x, from.z), new SeaPoint(to.x, to.z), around);
                }
                catch (Exception e) { job.Error = e.ToString(); }
                Thread.MemoryBarrier();
                job.Done = true;
            });
            return true;
        }

        /// <summary>Every frame: hands over an answer that's ready.</summary>
        public static void Tick()
        {
            Job job = s_job;
            if (job == null || !Volatile.Read(ref job.Done)) return;
            s_job = null;
            if (job.World != s_world) return;
            if (job.Depth != null) { if (job.Land) s_ground = job.Depth; else s_depth = job.Depth; }
            if (job.Error != null) VLog.Once("sea-plan", "Villagers: planning a way by sea failed: " + job.Error);
            job.Then(job.Plan);
        }
    }
}
