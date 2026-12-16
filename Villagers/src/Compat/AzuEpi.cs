using System;
using System.Collections;
using System.Collections.Generic;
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

        // ---------- 0.113.0: its slot categories, for villagers' trinket, ring, belt and utility slots ----------

        private static bool s_slotsRead;
        private static readonly List<GearSlots.Kind> s_slotKinds = new List<GearSlots.Kind>();
        private static readonly List<Func<ItemDrop.ItemData, bool>> s_slotTests = new List<Func<ItemDrop.ItemData, bool>>();

        /// <summary>
        /// Which of our own slots AzuEPI would put an item in: the first of its equipment slots named for rings (or
        /// fingers), belts (or waist) or trinkets that says the item fits. None when AzuEPI isn't there, has no such slot,
        /// or won't say; then the item's own data decides (see GearSlots.KindOf).
        /// </summary>
        public static GearSlots.Kind Category(ItemDrop.ItemData it)
        {
            if (it == null || Api == null) return GearSlots.Kind.None;
            ReadSlots();
            for (int i = 0; i < s_slotTests.Count; i++)
            {
                try { if (s_slotTests[i](it)) return s_slotKinds[i]; }
                catch (Exception e) { VLog.Once("azuepi-slot-test", "An AzuEPI slot check failed, using our own categories: " + e.Message); }
            }
            return GearSlots.Kind.None;
        }

        private static void ReadSlots()
        {
            if (s_slotsRead) return;
            s_slotsRead = true;
            if (!Loaded) return;
            try
            {
                object info = AccessTools.Method(Api, "GetSlots")?.Invoke(null, null);
                if (info == null) return;
                Type t = info.GetType();
                IList names = (AccessTools.Property(t, "SlotNames")?.GetValue(info, null) ?? AccessTools.Field(t, "SlotNames")?.GetValue(info)) as IList;
                IList tests = (AccessTools.Property(t, "IsValidFuncs")?.GetValue(info, null) ?? AccessTools.Field(t, "IsValidFuncs")?.GetValue(info)) as IList;
                if (names == null || tests == null) return;
                for (int i = 0; i < names.Count && i < tests.Count; i++)
                {
                    GearSlots.Kind k = KindForSlot(names[i] as string);
                    if (k == GearSlots.Kind.None || !(tests[i] is Func<ItemDrop.ItemData, bool> f)) continue;
                    s_slotKinds.Add(k);
                    s_slotTests.Add(f);
                }
                if (s_slotKinds.Count > 0) Plugin.Log.LogInfo($"AzuEPI: villagers sort trinkets, rings and belts by {s_slotKinds.Count} of its slots");
            }
            catch (Exception e) { VLog.Once("azuepi-slots", "Couldn't read AzuEPI's equipment slots, using our own categories: " + e.Message); }
        }

        private static GearSlots.Kind KindForSlot(string name)
        {
            if (string.IsNullOrEmpty(name)) return GearSlots.Kind.None;
            if (GearSlots.HasWord(name, "Ring") || GearSlots.HasWord(name, "Finger")) return GearSlots.Kind.Ring;
            if (GearSlots.HasWord(name, "Belt") || GearSlots.HasWord(name, "Waist")) return GearSlots.Kind.Belt;
            if (GearSlots.HasWord(name, "Trinket")) return GearSlots.Kind.Trinket;
            return GearSlots.Kind.None; // its utility, neck or other slots: the item's own data decides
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
