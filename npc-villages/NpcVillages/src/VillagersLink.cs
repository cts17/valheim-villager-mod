using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// The people of a village come from Villagers 1.7.0 (its class Residents). It's found by name, so this mod builds without
    /// Villagers.dll and still runs with an older one: then the village grows without anyone living there. Everything that
    /// touches Villagers is in this file.
    /// </summary>
    internal static class VillagersLink
    {
        public const string Guid = "villagers.valheim";
        private const int KnownApi = 1;

        private delegate bool IsCall(GameObject go, out string village, out string slot);

        private static Func<string, string, int, Vector3, float, int, string, GameObject> s_make;
        private static Func<string, string, Vector3, float, string, int, bool> s_keep;
        private static Func<string, Vector3, float, List<string>> s_slots;
        private static Func<string, string, bool> s_remove;
        private static IsCall s_is;
        // newer ones: a 1.7.0 built before them does without
        private static Func<string, string, long, bool> s_lead;
        private static Func<Vector3, float, List<string>> s_guests;
        private static Action<Vector3, float, string, string, float, float> s_cheer;

        private static Func<string, string, Vector3, Vector3, string, float, float, bool> s_work;
        private static Func<string, string, Vector3> s_where;
        // from Villagers 1.11.0
        private static Func<Vector3, string, long, int, bool> s_helped;
        private static Func<int> s_winter;

        /// <summary>There are residents to be had.</summary>
        public static bool Present { get; private set; }
        /// <summary>And they can walk with a player.</summary>
        public static bool CanLead => Present && s_lead != null;

        /// <summary>And they can be seen at work.</summary>
        public static bool CanWork => Present && s_work != null && s_where != null;

        public static void Bind()
        {
            if (!Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo info) || info.Instance == null) { Plugin.Log.LogWarning("Villagers isn't running: villages grow, but nobody lives in them"); return; }
            Type t = info.Instance.GetType().Assembly.GetType("Villagers.Residents");
            if (t == null) { Plugin.Log.LogWarning($"Villagers {info.Metadata.Version} has no residents yet (that takes 1.7.0): villages grow, but nobody lives in them"); return; }
            object api = t.GetField("Api", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue();
            if (!(api is int n) || n != KnownApi) { Plugin.Log.LogWarning($"Villagers {info.Metadata.Version} has another kind of residents ({api}) than this mod knows ({KnownApi}): nobody lives in the villages"); return; }
            s_make = Get<Func<string, string, int, Vector3, float, int, string, GameObject>>(t, "Make");
            s_keep = Get<Func<string, string, Vector3, float, string, int, bool>>(t, "Keep");
            s_slots = Get<Func<string, Vector3, float, List<string>>>(t, "Slots");
            s_remove = Get<Func<string, string, bool>>(t, "Remove");
            s_is = Get<IsCall>(t, "Is");
            s_lead = Get<Func<string, string, long, bool>>(t, "Lead", true);
            s_guests = Get<Func<Vector3, float, List<string>>>(t, "Guests", true);
            s_cheer = Get<Action<Vector3, float, string, string, float, float>>(t, "Cheer", true);
            s_work = Get<Func<string, string, Vector3, Vector3, string, float, float, bool>>(t, "Work", true);
            s_where = Get<Func<string, string, Vector3>>(t, "Where", true);
            s_helped = Get<Func<Vector3, string, long, int, bool>>(t, "Helped", true);
            s_winter = Get<Func<int>>(t, "WinterLeft", true);
            if (s_work == null || s_where == null || s_lead == null || s_guests == null || s_cheer == null) Plugin.Log.LogWarning("This Villagers 1.7.0 is an earlier build: nobody at work, and maybe no escorts, loans or cheered villagers, until it's built again from its branch");
            Hear(t, "Talk", new Func<string, string, int, Player, bool>(OnTalk));
            Hear(t, "Fell", new Action<string, string, Vector3>((village, slot, at) => Messages.Event(village, "fell", slot, 0, 0)));
            Hear(t, "Joined", new Action<string, string, long, string>((village, slot, player, name) => Messages.Event(village, "joined", slot, 0, 0)));
            Present = true;
            Plugin.Log.LogInfo($"People come from Villagers {info.Metadata.Version}");
        }

        private static T Get<T>(Type t, string name, bool optional = false) where T : Delegate
        {
            MethodInfo m = t.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
            if (m == null && optional) return null;
            if (m == null) throw new MissingMethodException("Villagers.Residents", name);
            return (T)Delegate.CreateDelegate(typeof(T), m);
        }

        private static void Hear(Type t, string name, Delegate d)
        {
            EventInfo e = t.GetEvent(name, BindingFlags.Public | BindingFlags.Static) ?? throw new MissingMemberException("Villagers.Residents", name);
            e.AddEventHandler(null, d);
        }

        /// <summary>E on the elder opens the village's window; on the one an errand is about, it goes on. Anyone else: Villagers deals with it.</summary>
        private static bool OnTalk(string village, string slot, int role, Player p)
        {
            VillageMarker m = VillageMarker.Find(village);
            if (m == null) return false;
            if (m.TalkOnErrand(slot, p)) return true;
            if (role != (int)PersonRole.Elder) return false;
            VillageWindow.Open(m);
            return true;
        }

        // Villagers failing in one of these must not stop a village from growing
        private static T Try<T>(string what, Func<T> f, T otherwise)
        {
            if (!Present) return otherwise;
            try { return f(); }
            catch (Exception e) { Plugin.WarnOnce($"Villagers failed at {what}: {e.Message}"); return otherwise; }
        }

        public static bool Make(string village, PersonDef p, Vector3 home, int tier) => Try("making someone", () => s_make(village, p.Slot, (int)p.Role, home, p.Range, tier, p.Name) != null, false);
        public static bool Keep(string village, string slot, Vector3 home, float range, string goods, int offer) => Try("keeping someone in their place", () => s_keep(village, slot, home, range, goods, offer), false);
        /// <summary>Null when it can't be told: then nobody may be made.</summary>
        public static List<string> Slots(string village, Vector3 centre, float radius) => Try("counting a village's people", () => s_slots(village, centre, radius), null);
        public static bool Lead(string village, string slot, long player) => s_lead != null && Try("walking with someone", () => s_lead(village, slot, player), false);
        /// <summary>Has someone be seen doing something somewhere, for so many seconds more; 0 seconds: no longer.</summary>
        public static bool Work(string village, string slot, Vector3 at, Vector3 look, string hold, float every, float seconds) => s_work != null && Try("having someone work", () => s_work(village, slot, at, look, hold, every, seconds), false);
        /// <summary>The zero vector when they aren't loaded here.</summary>
        public static Vector3 Where(string village, string slot) => s_where == null ? Vector3.zero : Try("looking where someone is", () => s_where(village, slot), Vector3.zero);
        public static List<string> Guests(Vector3 centre, float radius) => s_guests == null ? null : Try("counting your own villagers there", () => s_guests(centre, radius), null);
        public static void Cheer(Vector3 centre, float radius, string label, float value, float days) { if (s_cheer != null) Try("cheering villagers", () => { s_cheer(centre, radius, "npcvfeast", label, value, days); return true; }, false); }
        /// <summary>A player helped a village so many times: their settlement nearest it may be better known for it (Villagers 1.11.0).</summary>
        public static void Helped(Vector3 at, string name, long player, int times) { if (s_helped != null && player != 0L && times > 0) Try("telling who helped a village", () => s_helped(at, name, player, times), false); }
        /// <summary>Days left of a hard winter, 0 when there's none (or none that Villagers knows of).</summary>
        public static int WinterLeft() => s_winter == null ? 0 : Try("asking for the season", s_winter, 0);
        public static bool Remove(string village, string slot) => Try("taking someone away", () => s_remove(village, slot), false);
        public static bool IsResident(GameObject go, out string village)
        {
            string v = "";
            bool yes = Try("looking who someone is", () => s_is(go, out v, out string _), false);
            village = v;
            return yes;
        }
    }
}
