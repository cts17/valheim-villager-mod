using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a camp's finds come to. A camp lists them as the world has them at the normal resource setting; what crews bring home
    /// follows the world's own setting, as it does for a player. And the sunken crypts by a camp: what's been taken is kept with
    /// the crypt itself, so a new camp by it doesn't fill it again and two camps share it.
    /// </summary>
    internal static partial class Expedition
    {
        private static readonly Dictionary<string, bool> s_scales = new Dictionary<string, bool>();

        /// <summary>The world's resource setting for work of this kind (1: normal).</summary>
        internal static float KindRate(int kind) => kind == KindFish || !VillagerConfig.CampWorldRate.Value || Game.m_resourceRate <= 0f ? 1f : Game.m_resourceRate;

        /// <summary>The same for one item: trophies and the like come one by one in any world.</summary>
        internal static float RateOf(string item, int kind)
        {
            float rate = KindRate(kind);
            if (rate == 1f) return 1f;
            if (!s_scales.TryGetValue(item, out bool scales))
            {
                ItemDrop.ItemData it = UiKit.ItemData(item);
                if (it == null || Game.instance == null) return rate;
                s_scales[item] = scales = !Game.instance.m_nonScaledDropTypes.Contains(it.m_shared.m_itemType);
            }
            return scales ? rate : 1f;
        }

        // ---------- the crypts ----------

        private static readonly int s_proxy = "LocationProxy".GetStableHashCode();
        private static readonly int K_Dug = "vlg_crypt_dug".GetStableHashCode(); // on a crypt: the scrap iron camps took from it, at the normal setting

        private class CryptsBy { public List<ZDO> At; public float Time; }
        private static readonly Dictionary<Vector3, CryptsBy> s_crypts = new Dictionary<Vector3, CryptsBy>();

        /// <summary>How far from a camp a crypt still counts as being by it.</summary>
        internal static float CryptReach(float radius) => Mathf.Max(60f, radius + 10f); // the server looks one zone out, 64 m at least

        /// <summary>The sunken crypts by a camp here.</summary>
        private static List<ZDO> Crypts(Vector3 camp)
        {
            if (s_crypts.TryGetValue(camp, out CryptsBy had) && Time.time - had.Time < 60f && had.At.All(z => z.IsValid() && z.GetPrefab() == s_proxy)) return had.At;
            var at = new List<ZDO>();
            if (ZoneSystem.instance != null && ZDOMan.instance != null)
                foreach (ZDO z in AllNear(ZoneSystem.GetZone(camp)))
                {
                    if (z == null || !z.IsValid() || z.GetPrefab() != s_proxy || at.Contains(z)) continue;
                    ZoneSystem.ZoneLocation l = ZoneSystem.instance.GetLocation(z.GetInt(ZDOVars.s_location, 0));
                    if (l == null || l.m_prefab.name == null || !l.m_prefab.name.StartsWith("SunkenCrypt", StringComparison.OrdinalIgnoreCase)) continue;
                    if (Geo.FlatDist(z.GetPosition(), camp) <= CryptReach(l.m_exteriorRadius)) at.Add(z);
                }
            s_crypts[camp] = new CryptsBy { At = at, Time = Time.time };
            return at;
        }

        /// <summary>The scrap iron left in the crypts by a camp, at the normal setting. Below 0: there's no crypt here.</summary>
        internal static float CryptLeft(Vector3 camp)
        {
            List<ZDO> all = Crypts(camp);
            return all.Count == 0 ? -1f : all.Sum(z => CryptRules.Left(VillagerConfig.CryptHolds.Value, z.GetFloat(K_Dug, 0f)));
        }

        /// <summary>There were crypts by this camp, and they're empty.</summary>
        internal static bool CryptsEmpty(Vector3 camp) => CryptLeft(camp) is float left && left >= 0f && CryptRules.Empty(left);

        /// <summary>On the server: a crew took this much from the crypts here.</summary>
        private static void TookFromCrypts(Vector3 camp, float iron)
        {
            foreach (ZDO z in Crypts(camp))
            {
                float dug = z.GetFloat(K_Dug, 0f), take = Mathf.Min(iron, CryptRules.Left(VillagerConfig.CryptHolds.Value, dug));
                if (take <= 0f) continue;
                long owner = z.GetOwner();
                z.SetOwner(Net.MyUid);
                z.Set(K_Dug, dug + take);
                z.SetOwner(owner); // back to the game that has it loaded, if one does
                iron -= take;
            }
        }

        /// <summary>What a miner brings up from a crypt in a day at this camp.</summary>
        internal static float CryptADay(CampGrowth grown) =>
            Mathf.Max(1f, VillagerConfig.ExpeditionCryptIron.Value) * RateOf("IronScrap", KindOre) * (VillagerConfig.CampGrowth.Value ? grown.LoadFactor(KindOre) : 1f);
    }
}
