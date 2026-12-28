using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Doors closed to villagers. Point at a door (V) to close it to villagers, and again to open it to them, or set it in
    /// the door's own window (DoorWindow).
    /// Working villagers and villagers you sent somewhere by pointing don't open it or walk through it, open or shut;
    /// a trip that needs it is given up with a note in the job report. Followers with you still come through,
    /// since you're letting them in. The mark is kept on the door itself, so everyone on a server sees and keeps it.
    /// Idea from Vikings for Hire; our own code.
    /// </summary>
    internal static class KeepOut
    {
        internal static readonly int K_KeepOut = "vlg_keepout".GetStableHashCode();

        public static bool Closed(Door door)
        {
            if (!VillagerConfig.DoorKeepOut.Value || door == null || door.m_nview == null || !door.m_nview.IsValid()) return false;
            return door.m_nview.GetZDO().GetBool(K_KeepOut, false);
        }

        /// <summary>From pointing: flips the mark on a door you may use.</summary>
        public static void Toggle(Player p, Door door)
        {
            if (door.m_nview == null || !door.m_nview.IsValid()) return;
            if (!PrivateArea.CheckAccess(door.transform.position, 0f, true, false))
            {
                p.Message(MessageHud.MessageType.Center, "That door is inside a ward you can't use");
                return;
            }
            bool now = !Closed(door);
            door.m_nview.ClaimOwnership();
            door.m_nview.GetZDO().Set(K_KeepOut, now);
            p.Message(MessageHud.MessageType.Center, now
                ? "Players only"
                : "Open to all");
        }

        /// <summary>True when going from me toward goal crosses the doorway (the two sides of the door's face differ).</summary>
        public static bool Crosses(Door door, Vector3 me, Vector3 goal)
        {
            Vector3 dp = door.transform.position;
            Vector3 f = door.transform.forward;
            float a = Vector3.Dot(f, me - dp), b = Vector3.Dot(f, goal - dp);
            return a * b < 0f || Mathf.Abs(b) < 0.5f;
        }
    }

    /// <summary>The door's hover text says when it is closed to villagers.</summary>
    [HarmonyPatch(typeof(Door), nameof(Door.GetHoverText))]
    internal static class KeepOutHoverPatch
    {
        private static void Postfix(Door __instance, ref string __result)
        {
            if (KeepOut.Closed(__instance)) __result += "\n<color=orange>Players only</color>";
            if (!string.IsNullOrEmpty(__result) && DoorWindow.Has(__instance)) __result += Localization.instance.Localize("\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Access");
        }
    }
}
