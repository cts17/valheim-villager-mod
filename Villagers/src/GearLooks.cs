using System;
using System.Reflection;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// Keeps what a villager wears and holds on their body in step with what they have equipped.
    ///
    /// The game draws worn gear from item names saved on the character (helmet, chest, legs, cape, hands, back, utility).
    /// The game only writes a name when it changes on the PC that runs the character, and it compares with what that PC
    /// wrote last. When a villager moves between PCs in multiplayer, a PC that ran them before can believe a name is
    /// already saved when another PC has since changed it, and the villager then shows old or missing gear to everyone.
    /// So whoever runs a villager compares the saved names with what it has equipped every few seconds, and when they
    /// differ (or it has just taken the villager over) it writes all of them again.
    /// Only while the villager's pack is ready: before that they have nothing equipped and would show bare.
    /// </summary>
    internal static class GearLooks
    {
        // The game's own fields on VisEquipment and the keys it saves them under. A field this game version lacks is skipped.
        // Depending on the game version they hold the item's name or that name's number (its hash, which is what's saved).
        private static readonly string[] Fields =
            { "m_leftItem", "m_rightItem", "m_chestItem", "m_legItem", "m_helmetItem", "m_shoulderItem", "m_utilityItem",
              "m_leftBackItem", "m_rightBackItem" };
        private static readonly string[] Keys =
            { "LeftItem", "RightItem", "ChestItem", "LegItem", "HelmetItem", "ShoulderItem", "UtilityItem",
              "LeftBackItem", "RightBackItem" };

        private static FieldInfo[] s_fields;
        private static int[] s_keys;
        private static MethodInfo s_setup;
        private static bool s_broken;

        private static bool Ready()
        {
            if (s_broken) return false;
            if (s_fields != null) return true;
            try
            {
                s_fields = new FieldInfo[Fields.Length];
                s_keys = new int[Keys.Length];
                int found = 0;
                for (int i = 0; i < Fields.Length; i++)
                {
                    FieldInfo f = AccessTools.Field(typeof(VisEquipment), Fields[i]);
                    s_fields[i] = f != null && (f.FieldType == typeof(string) || f.FieldType == typeof(int)) ? f : null;
                    s_keys[i] = Keys[i].GetStableHashCode();
                    if (s_fields[i] != null) found++;
                }
                if (found == 0) VLog.Once("gearlooks-fields", "Villagers' worn gear may show wrong after they change games: none of the game's worn item fields were found");
                s_setup = AccessTools.Method(typeof(Humanoid), "SetupVisEquipment", new[] { typeof(VisEquipment), typeof(bool) });
                if (s_setup == null) throw new Exception("Humanoid.SetupVisEquipment not found");
                return true;
            }
            catch (Exception e)
            {
                s_broken = true;
                VLog.Once("gearlooks", "Villagers' worn gear can't be re-synced on this game version: " + e.Message);
                return false;
            }
        }

        /// <summary>True when the saved names differ from what this PC last drew for the villager.</summary>
        public static bool OutOfStep(VisEquipment vis, ZDO z)
        {
            if (vis == null || z == null || !Ready()) return false;
            for (int i = 0; i < s_fields.Length; i++)
            {
                if (s_fields[i] == null) continue;
                object has = s_fields[i].GetValue(vis);
                int want = has is int hash ? hash : has is string name && name.Length > 0 ? name.GetStableHashCode() : 0;
                if (z.GetInt(s_keys[i], 0) != want) return true;
            }
            return false;
        }

        /// <summary>Writes every worn and held item again from what the villager has equipped.</summary>
        public static void Force(Humanoid h, VisEquipment vis)
        {
            if (h == null || vis == null || !Ready()) return;
            try
            {
                // A name (or its number) the game can't match makes it write each slot again, empty ones included.
                foreach (FieldInfo f in s_fields) if (f != null) f.SetValue(vis, f.FieldType == typeof(int) ? (object)-1 : "\u0001vlg");
                s_setup.Invoke(h, new object[] { vis, false });
            }
            catch (Exception e)
            {
                s_broken = true;
                VLog.Once("gearlooks-force", "Couldn't re-sync a villager's worn gear: " + e.Message);
            }
        }
    }
}
