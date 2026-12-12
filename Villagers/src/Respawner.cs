using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    internal class DeathRecord
    {
        public string Name, Hair, Beard, OwnerName;
        public int Model, Job;
        public Vector3 Skin, HairColor, Home;
        public bool HasHome;
        public long OwnerId;
        public double RespawnAt;
        public long Uid;          // 0.32.0: the villager's id, which their tombstone carries
        public bool HasTomb;      // 0.32.0: they left a tombstone with their things
        public Vector3 TombPos;
        public string Extra = ""; // 0.33.0: work log, pay, gear picks, quick slots, stance (see Carry)

        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public string Serialize()
        {
            return string.Join("|", Clean(Name), Model.ToString(CI), Clean(Hair), Clean(Beard), V(Skin), V(HairColor),
                Job.ToString(CI), HasHome ? "1" : "0", V(Home), OwnerId.ToString(CI), Clean(OwnerName), RespawnAt.ToString("R", CI),
                Uid.ToString(CI), HasTomb ? "1" : "0", V(TombPos), (Extra ?? "").Replace("|", ""));
        }

        public static DeathRecord Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] f = s.Split('|');
            if (f.Length < 12) return null;
            try
            {
                return new DeathRecord
                {
                    Name = f[0],
                    Model = int.Parse(f[1], CI),
                    Hair = f[2],
                    Beard = f[3],
                    Skin = PV(f[4]),
                    HairColor = PV(f[5]),
                    Job = int.Parse(f[6], CI),
                    HasHome = f[7] == "1",
                    Home = PV(f[8]),
                    OwnerId = long.Parse(f[9], CI),
                    OwnerName = f[10],
                    RespawnAt = double.Parse(f[11], CI),
                    // 0.32.0: older records end here
                    Uid = f.Length >= 15 ? long.Parse(f[12], CI) : 0L,
                    HasTomb = f.Length >= 15 && f[13] == "1",
                    TombPos = f.Length >= 15 ? PV(f[14]) : Vector3.zero,
                    Extra = f.Length >= 16 ? f[15] : ""
                };
            }
            catch { return null; }
        }

        private static string Clean(string s) => (s ?? "").Replace("|", "").Replace("\n", " ");
        private static string V(Vector3 v) => $"{v.x.ToString("R", CI)},{v.y.ToString("R", CI)},{v.z.ToString("R", CI)}";

        private static Vector3 PV(string s)
        {
            string[] p = s.Split(',');
            return p.Length < 3 ? Vector3.one : new Vector3(float.Parse(p[0], CI), float.Parse(p[1], CI), float.Parse(p[2], CI));
        }
    }

    /// <summary>
    /// Brings fallen villagers back, on the server.
    ///
    /// When a hired villager dies, whoever ran it tells the server. The server leaves a small invisible
    /// marker (a "spirit") holding the villager's record and the time it may come back. Every few seconds the
    /// server looks through the spirits, even in areas nobody has loaded. A villager with a settlement comes
    /// back at its banner once a player is within 80 m of it; one without comes back next to its owner,
    /// whenever the owner is in the game. Version 2 kept this list on your character and your PC did the respawn.
    /// </summary>
    internal static class Respawner
    {
        public const string FallenRpc = "VLG_Fallen";
        public const string SpiritPrefab = "VLG_VillagerSpirit";

        internal static readonly int K_Record = "vlg_rec".GetStableHashCode();
        internal static readonly int K_Due = "vlg_due".GetStableHashCode();
        private const string LegacyKey = "Villagers.Fallen";

        private static ZdoScan s_spirits;
        private static ZdoScan s_banners;
        private static readonly HashSet<ZDOID> s_done = new HashSet<ZDOID>();
        private static float s_timer;
        private static float s_legacyTimer;

        /// <summary>0.21.0: every fallen villager waiting to come back, for the villager list (server; null until the first pass).</summary>
        internal static List<ZDO> Spirits => s_spirits != null && s_spirits.Ready ? s_spirits.Last : null;

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_spirits = null;
            s_banners = null;
            s_done.Clear();
            s_timer = 0f;
            s_legacyTimer = 0f;
        }


        public static void RegisterSpiritPrefab()
        {
            GameObject go = PrefabManager.Instance.CreateEmptyPrefab(SpiritPrefab, true);
            VillagerPack.StripVisuals(go);
            ZNetView nview = go.GetComponent<ZNetView>();
            if (nview == null) nview = go.AddComponent<ZNetView>();
            nview.m_persistent = true;
            nview.m_distant = false;
            nview.m_type = ZDO.ObjectType.Default;
            PrefabManager.Instance.AddPrefab(new CustomPrefab(go, false));
        }

        public static void RegisterRpc()
        {
            ZRoutedRpc.instance.Register<string, Vector3>(FallenRpc, RPC_Fallen);
        }

        /// <summary>Called on whoever ran the villager when it dies.</summary>
        public static void ReportDeath(DeathRecord rec, Vector3 where)
        {
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), FallenRpc, rec.Serialize(), where);
        }

        private static void RPC_Fallen(long sender, string data, Vector3 where)
        {
            if (!Net.IsServer) return;
            DeathRecord rec = DeathRecord.Parse(data);
            if (rec == null) return;
            GameObject prefab = ZNetScene.instance.GetPrefab(SpiritPrefab);
            if (prefab == null) { Plugin.Log.LogError("The villager spirit prefab is missing; this villager won't come back."); return; }

            GameObject go = Object.Instantiate(prefab, where, Quaternion.identity);
            ZDO z = go.GetComponent<ZNetView>().GetZDO();
            double due = ZNet.instance.GetTimeSeconds() + VillagerConfig.RespawnMinutes.Value * 60.0;
            z.Set(K_Record, rec.Serialize());
            z.Set(K_Due, (long)due);
            Plugin.Log.LogInfo($"{rec.Name} fell; back in about {VillagerConfig.RespawnMinutes.Value:0} minutes");
            Net.Tell(rec.OwnerId,
                $"{rec.Name} has fallen. Their gear is in a tombstone where they fell. They'll be back in about {VillagerConfig.RespawnMinutes.Value:0} minutes"
                + (VillagerConfig.ReclaimTombstone.Value && rec.HasTomb ? " and will go and get it." : "."));
        }

        /// <summary>Runs every frame on the server.</summary>
        public static void ServerTick()
        {
            if (ZDOMan.instance == null || ZNetScene.instance == null) return;
            if (s_spirits == null) s_spirits = new ZdoScan(SpiritPrefab);
            if (s_banners == null) s_banners = new ZdoScan(SettlementBanner.PrefabName);
            s_spirits.Step();
            s_banners.Step();

            s_timer += Time.deltaTime;
            if (s_timer < 5f || !s_spirits.Ready || !s_banners.Ready) return;
            s_timer = 0f;

            double now = ZNet.instance.GetTimeSeconds();
            foreach (ZDO z in s_spirits.Last)
            {
                if (z == null || s_done.Contains(z.m_uid) || ZDOMan.instance.GetZDO(z.m_uid) == null) continue;
                if (now < z.GetLong(K_Due, 0L)) continue;
                DeathRecord rec = DeathRecord.Parse(z.GetString(K_Record, ""));
                if (rec == null) { Remove(z); continue; }
                if (TryBringBack(rec)) Remove(z);
            }
        }

        private static bool TryBringBack(DeathRecord rec)
        {
            Vector3 pos;
            if (rec.HasHome && BannerAt(rec.Home))
            {
                if (!Players.AnyWithin(rec.Home, 80f)) return false;
                pos = rec.Home + new Vector3(Random.Range(-2f, 2f), 0.5f, Random.Range(-2f, 2f));
            }
            else
            {
                if (!Players.TryFind(rec.OwnerId, out Vector3 ownerPos)) return false;
                rec.HasHome = false;
                pos = ownerPos + new Vector3(Random.Range(-2.5f, 2.5f), 0.5f, Random.Range(-2.5f, 2.5f));
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            if (prefab == null) return false;
            GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
            go.GetComponent<Villager>().ApplyRecord(rec);
            Plugin.Log.LogInfo($"{rec.Name} is back");
            Net.Tell(rec.OwnerId, $"{rec.Name} is back{(rec.HasHome ? " at the settlement" : "")}");
            return true;
        }

        private static bool BannerAt(Vector3 home)
        {
            foreach (ZDO b in s_banners.Last)
                if (b != null && (b.GetPosition() - home).sqrMagnitude < 4f && ZDOMan.instance.GetZDO(b.m_uid) != null)
                    return true;
            return false;
        }

        private static void Remove(ZDO z)
        {
            s_done.Add(z.m_uid);
            z.SetOwner(Net.MyUid);
            GameObject inst = ZNetScene.instance.FindInstance(z.m_uid);
            if (inst) ZNetScene.instance.Destroy(inst);
            else ZDOMan.instance.DestroyZDO(z);
        }

        /// <summary>
        /// Version 2 kept fallen villagers on your character. Hands any of those to the server once.
        /// Runs on your PC.
        /// </summary>
        public static void MigrateLegacy(Player p)
        {
            s_legacyTimer += Time.deltaTime;
            if (s_legacyTimer < 10f) return;
            s_legacyTimer = 0f;
            if (!p.m_customData.TryGetValue(LegacyKey, out string data) || string.IsNullOrEmpty(data)) return;
            if (ZRoutedRpc.instance == null) return;

            foreach (DeathRecord rec in data.Split('\n').Select(DeathRecord.Parse).Where(r => r != null))
                ReportDeath(rec, p.transform.position);
            p.m_customData.Remove(LegacyKey);
            Plugin.Log.LogInfo("Handed version 2's fallen villagers to the server");
        }
    }
}
