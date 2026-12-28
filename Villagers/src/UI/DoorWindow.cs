using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>A door's own window, with Shift+E on a door in a settlement: who may use it.</summary>
    internal class DoorWindow : KitWindow<DoorWindow>
    {
        internal const string OpenAbout = "",
            ShutAbout = "Companions still pass";
        private Door m_d;

        /// <summary>It has one: villagers can be kept out of it, and it isn't a gate with a field or pen behind it.</summary>
        internal static bool Has(Door d) =>
            d != null && VillagerConfig.DoorKeepOut.Value && d.m_nview != null && d.m_nview.IsValid() && d.GetComponent<Piece>() != null
            && d.GetComponent<AreaMarker>() == null && SettlementBanner.FindCovering(d.transform.position) != null;

        internal static bool Open(Door d) => Has(d) && Open("VLG_Door", "door's window", false, w => w.m_d = d, 0f, 430f) != null;

        protected override bool StillWanted(Player p) => Has(m_d) && Vector3.Distance(p.transform.position, m_d.transform.position) <= 6f;

        protected override void Describe(Page page)
        {
            Door d = m_d;
            Player p = Player.m_localPlayer;
            bool shut = KeepOut.Closed(d);
            RoleSign s = RoleSign.Owning(d.transform.position);
            page.Icon = SettlementPanel.DoorIcon(d);
            page.Title = SettlementPanel.DoorName(d);
            page.Sub = s != null ? s.BuildingName.Length > 0 ? s.BuildingName : RoleSign.RoleName(s.CurrentRole) : "";
            page.PickId = shut ? "shut" : "open";
            Sprite all = VillagerIcons.Find(VillagerIcons.TabVillagers), only = VillagerIcons.Find("ui:mapicon_player_32|piece:wood_door");
            page.Left.Cap("Access");
            page.Left.Row(all, "Everyone", "", "", !shut, () => { if (KeepOut.Closed(d)) KeepOut.Toggle(p, d); }).About = OpenAbout;
            page.Left.Row(only, "Players only", "", "", shut, () => { if (!KeepOut.Closed(d)) KeepOut.Toggle(p, d); }).About = ShutAbout;
            Parts b = page.Body;
            b.Head(shut ? only : all, shut ? "Players only" : "Everyone");
            page.Foot.Small("Use door", () => d.Interact(p, false, false));
        }
    }

    /// <summary>Shift+E on a door in a settlement opens its window. A field's or pen's gate has its own (FieldGate).</summary>
    [HarmonyPatch(typeof(Door), nameof(Door.Interact))]
    internal static class DoorWindow_Interact
    {
        // positional: user, hold, alt
        private static bool Prefix(Door __instance, Humanoid __0, bool __1, bool __2, ref bool __result)
        {
            if (!__2 || __1 || __0 != Player.m_localPlayer || !DoorWindow.Has(__instance)) return true;
            if (!PrivateArea.CheckAccess(__instance.transform.position)) { __result = true; return false; }
            __result = DoorWindow.Open(__instance);
            return !__result;
        }
    }
}
