using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The way in for other mods: people who live somewhere without a settlement stone, in a village another mod looks after.
    /// Villagers only knows a resident's village and place in it as two words that the other mod picks; what a village is,
    /// how it grows and who's missing is that mod's business.
    ///
    /// A resident is an unhired villager with a saved mark. They stay round a home spot, nobody can hire or send them away until
    /// their village offers them, E goes to the other mod first, a trader sells by day from the list their village sets, a guard
    /// fights as a hired one does, and the other mod hears of it when one dies or joins a player.
    ///
    /// Everything takes and gives plain values, so a mod can bind to it by name and do without it when it isn't there. Call Make
    /// on one game only: the one that runs the village. Keep can be called again and again; it does nothing when nothing changed.
    /// The events are raised on one game each: Talk on the game of whoever pressed E, Fell and Joined on the game that ran them.
    /// </summary>
    public static class Residents
    {
        /// <summary>Goes up when something here changes in a way a caller has to know of.</summary>
        public const int Api = 1;

        // roles, as plain numbers for callers that bind by name
        public const int Plain = 0, Elder = 1, Guard = 2, Trader = 3;

        internal static readonly int K_Village = "vlg_res_village".GetStableHashCode();
        internal static readonly int K_Slot = "vlg_res_slot".GetStableHashCode();
        internal static readonly int K_Role = "vlg_res_role".GetStableHashCode();
        internal static readonly int K_Home = "vlg_res_home".GetStableHashCode();
        internal static readonly int K_Range = "vlg_res_range".GetStableHashCode();
        internal static readonly int K_Goods = "vlg_res_goods".GetStableHashCode();
        internal static readonly int K_Offer = "vlg_res_offer".GetStableHashCode(); // ResidentRules.SaveOffer
        internal static readonly int K_Lead = "vlg_res_lead".GetStableHashCode(); // the player they walk with; 0 for nobody
        internal static readonly int K_WorkUntil = "vlg_res_workuntil".GetStableHashCode(); // world time in seconds; past it, no work
        internal static readonly int K_WorkAt = "vlg_res_workat".GetStableHashCode();
        internal static readonly int K_WorkLook = "vlg_res_worklook".GetStableHashCode();
        internal static readonly int K_WorkHold = "vlg_res_workhold".GetStableHashCode();
        internal static readonly int K_WorkEvery = "vlg_res_workevery".GetStableHashCode();
        internal const string WorkRpc = "VLG_ResidentWork";
        internal const string KeepRpc = "VLG_ResidentKeep", LeadRpc = "VLG_ResidentLead";

        /// <summary>World time in whole seconds.</summary>
        internal static long Now => ZNet.instance != null ? (long)ZNet.instance.GetTimeSeconds() : 0L;

        /// <summary>E on a resident: village, slot, role, who pressed. True when the other mod has dealt with it.</summary>
        public static event Func<string, string, int, Player, bool> Talk;

        /// <summary>A resident died: village, slot, where.</summary>
        public static event Action<string, string, Vector3> Fell;

        /// <summary>A resident their village had offered joined a player: village, slot, the player's id and name.</summary>
        public static event Action<string, string, long, string> Joined;

        /// <summary>
        /// Makes a resident at home, on the game that calls. village and slot are the caller's own words for where they belong
        /// (not empty; kept on them). range: how far they stroll from home, in metres. biome: whose levels and gear they have
        /// (0 Meadows to 7 Deep North). name: empty for one of ours. Null when the game isn't ready for it.
        /// </summary>
        public static GameObject Make(string village, string slot, int role, Vector3 home, float range, int biome, string name)
        {
            if (string.IsNullOrEmpty(village) || string.IsNullOrEmpty(slot) || ZNetScene.instance == null) return null;
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            if (prefab == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(prefab, home + Vector3.up * 0.3f, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            Villager v = go.GetComponent<Villager>();
            if (v == null || !v.IsValid) { ZNetScene.instance.Destroy(go); return null; }
            // before their first-time setup, which runs in their Start and goes by these
            v.ComesFrom(Mathf.Clamp(biome, 0, HiringConfig.Ids.Length - 1));
            ZDO z = v.Zdo;
            z.Set(K_Village, village);
            z.Set(K_Slot, slot);
            z.Set(K_Role, Mathf.Clamp(role, Plain, Trader));
            z.Set(K_Home, home);
            z.Set(K_Range, Mathf.Clamp(range, 1f, 30f));
            if (!string.IsNullOrEmpty(name)) z.Set(Villager.K_ResidentName, NameRules.Clean(name));
            return go;
        }

        /// <summary>
        /// Has a resident who's loaded here keep to this from now on: their home spot and range, what they sell
        /// (ResidentRules.Goods; empty for nothing) and what they join a player for (coins, 0 for free, -1 for not at all).
        /// False when no such resident is loaded in this game.
        /// </summary>
        public static bool Keep(string village, string slot, Vector3 home, float range, string goods, int offer)
        {
            Villager v = Find(village, slot);
            if (v == null) return false;
            goods = goods ?? "";
            range = Mathf.Clamp(range, 1f, 30f);
            int saved = ResidentRules.SaveOffer(offer);
            ZDO z = v.Zdo;
            if ((z.GetVec3(K_Home, home) - home).sqrMagnitude < 0.01f && Mathf.Abs(z.GetFloat(K_Range, 0f) - range) < 0.01f
                && z.GetString(K_Goods, "") == goods && z.GetInt(K_Offer, 0) == saved) return true;
            var pkg = new ZPackage();
            pkg.Write(village);
            pkg.Write(home);
            pkg.Write(range);
            pkg.Write(goods);
            pkg.Write(saved);
            v.m_nview.InvokeRPC(KeepRpc, pkg);
            return true;
        }

        /// <summary>
        /// A resident who's loaded here walks with this player from now on (0: with nobody, and back to their home spot). While
        /// the player isn't near they wait where they are. They stay their village's. False when no such resident is loaded here.
        /// </summary>
        public static bool Lead(string village, string slot, long player)
        {
            Villager v = Find(village, slot);
            if (v == null) return false;
            if (v.Zdo.GetLong(K_Lead, 0L) != player) v.m_nview.InvokeRPC(LeadRpc, player);
            return true;
        }

        /// <summary>
        /// Something to be seen doing, for a resident who's loaded here: they walk to a spot, turn to look, hold an item's looks in
        /// their hand (a prefab's name, or empty; it isn't in their pack) and move their hands every so many seconds: the item's own
        /// swing, or a reach when they hold none (0: just stand there). It's for show: what comes of it is the caller's business.
        /// They see to enemies first. It ends by itself after so many seconds (at most ten minutes), so say it again while it goes on;
        /// 0 ends it now. Said again with nothing new, it only lasts longer. A guard or someone who walks with a player does no work.
        /// False when no such resident is loaded here.
        /// </summary>
        public static bool Work(string village, string slot, Vector3 at, Vector3 look, string hold, float every, float seconds)
        {
            Villager v = Find(village, slot);
            if (v == null) return false;
            ZDO z = v.Zdo;
            hold = hold ?? "";
            seconds = Mathf.Clamp(seconds, 0f, 600f);
            long now = Now, until = z.GetLong(K_WorkUntil, 0L);
            if (seconds <= 0f) { if (until <= now) return true; }
            else if (ResidentRules.StillGood(until, now, seconds) && (z.GetVec3(K_WorkAt, Vector3.zero) - at).sqrMagnitude < 0.01f
                && (z.GetVec3(K_WorkLook, Vector3.zero) - look).sqrMagnitude < 0.01f && z.GetString(K_WorkHold, "") == hold && Mathf.Abs(z.GetFloat(K_WorkEvery, 0f) - every) < 0.01f) return true;
            var pkg = new ZPackage();
            pkg.Write(seconds > 0f ? now + (long)Mathf.Ceil(seconds) : 0L);
            pkg.Write(at);
            pkg.Write(look);
            pkg.Write(hold);
            pkg.Write(Mathf.Max(0f, every));
            v.m_nview.InvokeRPC(WorkRpc, pkg);
            return true;
        }

        /// <summary>Where a resident who's loaded here is now; the zero vector when there's no such resident here.</summary>
        public static Vector3 Where(string village, string slot)
        {
            Villager v = Find(village, slot);
            return v != null ? v.transform.position : Vector3.zero;
        }

        /// <summary>
        /// The names of players' own hired villagers who were told to wait within radius of a place, whether their player is here
        /// or not. Nothing about them changes: they stay whose they are, with all they carry.
        /// </summary>
        public static List<string> Guests(Vector3 centre, float radius)
        {
            var list = new List<string>();
            foreach (ZDO z in ZdoLinks.Around(VillagerPrefab.PrefabName.GetStableHashCode(), centre, radius))
                if (z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Wait && z.GetLong(Villager.K_Owner, 0L) != 0L && z.GetLong(KnockOut.K_DownAt, 0L) == 0L)
                    list.Add(z.GetString(Villager.K_Name, "a villager"));
            return list;
        }

        /// <summary>
        /// Something every hired villager within radius of a place remembers for so many days, as part of how happy they are (a feast).
        /// key: one word of the caller's own, so the same thing again takes the place of the last. Call it on one game.
        /// </summary>
        public static void Cheer(Vector3 centre, float radius, string key, string label, float value, float days)
        {
            foreach (Villager v in Villager.Instances)
                if (v && v.IsValid && Utils.DistanceXZ(v.transform.position, centre) <= radius) Mood.Add(v, key, label, value, days);
        }

        /// <summary>
        /// A player did something for a village at this place: a delivery that's complete, an errand that's done. With
        /// SettlementReputation on, their settlement nearest the village gets ReputationNeighbour for each of them, within the
        /// season's limit, and they hear of it. Call it once, on one game. False when nothing comes of it here.
        /// </summary>
        public static bool Helped(Vector3 village, string name, long player, int times) => Reputation.Help(village, name, player, times);

        /// <summary>
        /// Days left of a winter that's hard on settlements (SettlementWinter, with the Seasons mod), today included; 0 at any other
        /// time. For a village that wants to ask for firewood then.
        /// </summary>
        public static int WinterLeft() => Winter.On(out YearRules.Now now) && now.Season == YearRules.Winter ? Math.Max(1, now.Left) : 0;

        /// <summary>The slots of a village that have someone in them within radius of a place, loaded here or only known to this game.</summary>
        public static List<string> Slots(string village, Vector3 centre, float radius)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(village)) return list;
            foreach (ZDO z in ZdoLinks.Around(VillagerPrefab.PrefabName.GetStableHashCode(), centre, radius))
            {
                if (z.GetString(K_Village, "") != village || z.GetInt(Villager.K_Mode, 0) != (int)Villager.Mode.Wild) continue;
                string slot = z.GetString(K_Slot, "");
                if (slot.Length > 0) list.Add(slot); // twice when there are two of them: the caller may want to know
            }
            return list;
        }

        /// <summary>Takes one resident out of the world, without a death (the last of them made, when there are two in a slot).</summary>
        public static bool Remove(string village, string slot)
        {
            Villager v = Find(village, slot);
            if (v == null) return false;
            v.m_nview.ClaimOwnership();
            v.m_nview.Destroy();
            return true;
        }

        /// <summary>True for a resident of any village; says which, and in which slot.</summary>
        public static bool Is(GameObject go, out string village, out string slot)
        {
            Villager v = go != null ? go.GetComponentInParent<Villager>() : null;
            bool yes = v != null && v.IsResident;
            village = yes ? v.Zdo.GetString(K_Village, "") : "";
            slot = yes ? v.Zdo.GetString(K_Slot, "") : "";
            return yes;
        }

        private static Villager Find(string village, string slot)
        {
            Villager found = null;
            foreach (Villager v in Villager.Instances)
                if (v && v.IsResident && v.Zdo.GetString(K_Slot, "") == slot && v.Zdo.GetString(K_Village, "") == village) found = v;
            return found;
        }

        // ---------- the events ----------

        /// <summary>One listener that throws doesn't stop the others, or the game.</summary>
        private static void Failed(string what, Exception e) =>
            VLog.Once("resident-" + what, $"Villagers: another mod failed when a resident {what}: {e}");

        /// <summary>Another mod looks after villages in this game.</summary>
        internal static bool Heard => Talk != null;

        internal static bool RaiseTalk(Villager v, Player p)
        {
            if (Talk == null) return false;
            foreach (Func<string, string, int, Player, bool> f in Talk.GetInvocationList())
            {
                try { if (f(v.Zdo.GetString(K_Village, ""), v.Zdo.GetString(K_Slot, ""), v.ResidentRole, p)) return true; }
                catch (Exception e) { Failed("was spoken to", e); }
            }
            return false;
        }

        internal static void RaiseFell(string village, string slot, Vector3 at)
        {
            if (Fell == null) return;
            foreach (Action<string, string, Vector3> f in Fell.GetInvocationList())
            {
                try { f(village, slot, at); }
                catch (Exception e) { Failed("died", e); }
            }
        }

        internal static void RaiseJoined(string village, string slot, long player, string name)
        {
            if (Joined == null) return;
            foreach (Action<string, string, long, string> f in Joined.GetInvocationList())
            {
                try { f(village, slot, player, name); }
                catch (Exception e) { Failed("joined a player", e); }
            }
        }
    }
}
