using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// WardIsLove (Azumatt) as a soft dependency. No reference to its DLL.
    ///
    /// Inside its wards it asks whether the player at this PC may pick a plant, break something or dig. A villager isn't that
    /// player, and a dedicated server has none, so there the question itself fails with an error. For a villager it's asked
    /// about their owner instead. Players and creatures go through WardIsLove's own checks.
    /// </summary>
    internal static class WardIsLove
    {
        private const string Assembly = "WardIsLove";

        private static Func<long, Vector3, float, bool, bool> s_access;
        private static MethodInfo s_wardAt, s_anyonePicks;

        private static Villager s_picker; // who is picking, during Pick
        private static bool s_refused;

        public static void Patch(Harmony h)
        {
            Assembly a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == Assembly);
            if (a == null) return;
            Type[] types = AccessTools.GetTypesFromAssembly(a);
            MethodInfo access = Find(types, "CustomCheck", "CheckAccess", typeof(bool), typeof(long), typeof(Vector3), typeof(float), typeof(bool));
            if (access == null)
            {
                Plugin.Log.LogWarning("Villagers: WardIsLove found, but not the permission check it's known to have; villagers may not gather inside its wards");
                return;
            }
            s_access = (Func<long, Vector3, float, bool, bool>)Delegate.CreateDelegate(typeof(Func<long, Vector3, float, bool, bool>), access);
            s_wardAt = Find(types, "WardMonoscriptExt", "GetWardMonoscript", null, typeof(Vector3));
            if (s_wardAt != null) s_anyonePicks = Find(types, "WardMonoscriptExt", "GetPickableInteractOn", typeof(bool), s_wardAt.ReturnType);

            int n = Take(h, types, "BlockUnpermittedHarvesting", nameof(PickPrefix), typeof(bool), typeof(Pickable), typeof(bool).MakeByRefType())
                  + Take(h, types, "BlockUnpermittedDestructibleDamage", nameof(BreakPrefix), typeof(void), typeof(Destructible), typeof(HitData))
                  + Take(h, types, "BlockUnpermittedTerrainEdit", nameof(DigPrefix), typeof(bool), typeof(Attack), typeof(Vector3), typeof(GameObject));
            if (n == 3) Plugin.Log.LogInfo("Villagers: WardIsLove's wards go by a villager's owner");
            else Plugin.Log.LogWarning($"Villagers: only {n} of WardIsLove's 3 checks were found; villagers may not gather everything inside its wards");
        }

        private static MethodInfo Find(Type[] types, string type, string method, Type returns, params Type[] args) =>
            types.Where(t => t.Name == type).SelectMany(t => t.GetMethods(AccessTools.allDeclared)).FirstOrDefault(m =>
                m.IsStatic && m.Name == method && (returns == null || m.ReturnType == returns)
                && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(args));

        private static int Take(Harmony h, Type[] types, string type, string prefix, Type returns, params Type[] args)
        {
            MethodInfo m = Find(types, type, "Prefix", returns, args);
            if (m == null) return 0;
            h.Patch(m, prefix: new HarmonyMethod(typeof(WardIsLove), prefix));
            return 1;
        }

        /// <summary>
        /// A villager picks a plant, by their owner's permission. Stopped when a ward doesn't let them or the picking failed:
        /// the caller leaves that plant for a while and goes on to another.
        /// </summary>
        public static bool Pick(Villager v, Pickable p, out bool stopped)
        {
            stopped = false;
            s_picker = v;
            s_refused = false;
            try
            {
                bool picked = p.Interact(v.m_humanoid, false, false);
                stopped = s_refused;
                return picked;
            }
            catch (Exception e)
            {
                stopped = true;
                VLog.Once("pick-failed", "Villagers: picking a plant failed, so it's left for now: " + e);
                return false;
            }
            finally { s_picker = null; }
        }

        /// <summary>Whether a villager may take from a beehive or nest here.</summary>
        public static bool MayTake(Villager v, Vector3 pos) => s_access == null || Allowed(v, pos, false);

        /// <summary>Whether a villager's owner may do this here. Plants may also be open to everyone in a ward's own settings.</summary>
        private static bool Allowed(Villager v, Vector3 pos, bool plant)
        {
            long owner = v.OwnerId;
            if (!VillagerConfig.RespectWards.Value || owner == 0L) return true;
            try
            {
                if (s_access(owner, pos, 0f, false)) return true;
                if (!plant) return false;
                object ward = s_wardAt?.Invoke(null, new object[] { pos });
                return ward != null && s_anyonePicks != null && (bool)s_anyonePicks.Invoke(null, new[] { ward }); // open to everyone
            }
            catch (Exception e)
            {
                VLog.Once("wil-access", "Villagers: asking WardIsLove for a villager's permission failed, so they leave it alone: " + (e.InnerException ?? e).Message);
                return false;
            }
        }

        // Prefixes on WardIsLove's own prefixes: false skips its question, and __result is what it would have answered.

        private static bool PickPrefix(Pickable __0, ref bool __result)
        {
            if (s_picker == null) return true;
            __result = Allowed(s_picker, __0.transform.position, true);
            s_refused = !__result;
            return false;
        }

        private static bool BreakPrefix(Destructible __0, HitData __1)
        {
            Character by = __1?.GetAttacker();
            Villager v = by != null ? by.GetComponent<Villager>() : null;
            if (v == null) return true;
            // like WardIsLove, only plants are kept from harm
            if (__0.GetComponent<Pickable>() != null && !Allowed(v, __0.transform.position, true)) __1.ApplyModifier(0f);
            return false;
        }

        private static bool DigPrefix(Attack __0, Vector3 __1, ref bool __result)
        {
            Humanoid by = __0?.m_character;
            Villager v = by != null ? by.GetComponent<Villager>() : null;
            if (v == null) return true;
            __result = VillagerConfig.NoDigging.Value || Allowed(v, __1, false); // without digging, a swing does the ground no harm (see Safety)
            return false;
        }
    }
}
