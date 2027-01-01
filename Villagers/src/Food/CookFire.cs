using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The cook at the fire, before food, talk, storing, crafting, rest or the evening: done food comes off before it burns
    /// (the game burns it once it has cooked twice as long as it needs), and a cook whose shift is over waits for what they
    /// put on. See CookJob.FireWants.
    /// </summary>
    internal class CookFireLayer : BrainLayer
    {
        public CookFireLayer(Villager v) : base(v) { }
        public override string Name => "work";
        public override bool Throttled => true;

        public override bool Wants() => V.CurrentMode == Villager.Mode.Work && V.AtTheFire != null && V.AtTheFire.FireWants();

        public override bool Tick(float dt)
        {
            V.AtTheFire?.FireTick(dt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>
    /// The game cooks for all the time that went by since it last looked, so whatever a cook had on when you left, or when
    /// the night flew by, was coal a second later. The station remembers when a cook last put something on, and such a gap
    /// hardly counts for that. A player's own food burns as ever.
    /// </summary>
    internal static class CookPut
    {
        public const string Rpc = "VLG_CookPut";
        private static readonly int K_At = "vlg_cookput".GetStableHashCode();

        /// <summary>On whoever runs the station.</summary>
        internal static void RPC_Put(CookingStation st)
        {
            if (st && st.m_nview.IsValid() && st.m_nview.IsOwner()) Mark(st);
        }

        private static void Mark(CookingStation st) => st.m_nview.GetZDO().Set(K_At, (long)ZNet.instance.GetTimeSeconds());

        internal static float Cooks(CookingStation st, float seconds)
        {
            if (seconds <= FireRules.GapFrom || ZNet.instance == null || !st.m_nview.IsOwner()) return seconds;
            long at = st.m_nview.GetZDO().GetLong(K_At, 0L);
            if (at == 0L) return seconds;
            float now = FireRules.Cooks(seconds, System.Math.Max(0.0, ZNet.instance.GetTimeSeconds() - seconds - at));
            if (now < seconds) Mark(st); // the clock may jump again
            return now;
        }
    }

    [HarmonyPatch(typeof(CookingStation), "Awake")]
    internal static class CookingStation_Awake_Patch
    {
        private static void Postfix(CookingStation __instance)
        {
            if (__instance.m_nview == null || __instance.m_nview.GetZDO() == null) return; // one being placed
            __instance.m_nview.Register(CookPut.Rpc, s => CookPut.RPC_Put(__instance));
        }
    }

    [HarmonyPatch(typeof(CookingStation), "GetDeltaTime")]
    internal static class CookingStation_GetDeltaTime_Patch
    {
        private static void Postfix(CookingStation __instance, ref float __result) => __result = CookPut.Cooks(__instance, __result);
    }
}
