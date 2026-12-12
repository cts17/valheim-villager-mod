using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.31.0: Azumatt's Extended Player Inventory (AzuEPI), as a soft dependency. Nothing here is needed: without AzuEPI
    /// the villager gear view works on its own.
    ///
    /// AzuEPI states no license and its source isn't for copying, so this file only calls its public API by reflection
    /// (no reference to its DLL, nothing of its code). That API covers the player's own inventory only: it can't show
    /// another character's slots. So the villager gear view is our own, laid out the way AzuEPI lays out yours
    /// (Helmet, Chest, Legs, Back, Utility, then quick slots), and when AzuEPI is installed:
    ///  - villagers get as many quick slots as you have (its QuickSlot count), unless VillagerQuickSlots says otherwise;
    ///  - the gear view says it matches AzuEPI.
    /// Every call is wrapped: if AzuEPI changes its API, we fall back to our own defaults and log it once.
    /// </summary>
    internal static class AzuEpi
    {
        private static bool s_checked;
        private static Type s_api;

        /// <summary>True when AzuEPI is installed and says it's loaded.</summary>
        public static bool Loaded
        {
            get
            {
                Type api = Api;
                if (api == null) return false;
                try
                {
                    MethodInfo m = AccessTools.Method(api, "IsLoaded");
                    return m != null && m.Invoke(null, null) is bool b && b;
                }
                catch (Exception e) { VLog.Once("azuepi-loaded", "AzuEPI found, but IsLoaded failed: " + e.Message); return false; }
            }
        }

        private static Type Api
        {
            get
            {
                if (s_checked) return s_api;
                s_checked = true;
                try { s_api = AccessTools.TypeByName("AzuEPI.API"); }
                catch { s_api = null; }
                if (s_api != null) Plugin.Log.LogInfo("Azumatt's Extended Player Inventory found: the villager gear view follows its quick slot count");
                return s_api;
            }
        }

        /// <summary>How many quick slots AzuEPI gives you, or -1 if it isn't there or won't say.</summary>
        public static int QuickSlotCount()
        {
            if (!Loaded) return -1;
            try
            {
                MethodInfo m = AccessTools.Method(Api, "GetQuickSlots");
                object info = m?.Invoke(null, null);
                if (info == null) return -1;
                object names = AccessTools.Property(info.GetType(), "SlotNames")?.GetValue(info, null)
                               ?? AccessTools.Field(info.GetType(), "SlotNames")?.GetValue(info);
                return names is ICollection c ? c.Count : -1;
            }
            catch (Exception e)
            {
                VLog.Once("azuepi-quick", "Couldn't read AzuEPI's quick slot count, using our own: " + e.Message);
                return -1;
            }
        }
    }
}
