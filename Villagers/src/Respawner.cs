using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public string Serialize()
        {
            return string.Join("|", Clean(Name), Model.ToString(CI), Clean(Hair), Clean(Beard), V(Skin), V(HairColor),
                Job.ToString(CI), HasHome ? "1" : "0", V(Home), OwnerId.ToString(CI), Clean(OwnerName), RespawnAt.ToString("R", CI));
        }

        public static DeathRecord Parse(string s)
        {
            string[] f = s.Split('|');
            if (f.Length < 12) return null;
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
                RespawnAt = double.Parse(f[11], CI)
            };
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
    /// Keeps a list of fallen villagers on the owning player's character and brings them back
    /// after a delay, at their settlement banner if they had one, otherwise next to the owner.
    /// </summary>
    internal static class Respawner
    {
        public const string RpcName = "VLG_VillagerDied";
        private const string DataKey = "Villagers.Fallen";
        private static float s_timer;

        public static void RegisterRpc()
        {
            ZRoutedRpc.instance.Register<long, string>(RpcName, RPC_Died);
        }

        private static void RPC_Died(long sender, long ownerId, string data)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.GetPlayerID() != ownerId) return;
            DeathRecord rec = DeathRecord.Parse(data);
            if (rec == null) return;
            rec.RespawnAt = ZNet.instance.GetTimeSeconds() + VillagerConfig.RespawnMinutes.Value * 60.0;
            List<DeathRecord> list = Load(p);
            list.Add(rec);
            Save(p, list);
            p.Message(MessageHud.MessageType.TopLeft,
                $"{rec.Name} has fallen. Their gear is in a tombstone. They'll be back in about {VillagerConfig.RespawnMinutes.Value:0} minutes.");
        }

        public static void Tick(Player p)
        {
            s_timer += Time.deltaTime;
            if (s_timer < 5f) return;
            s_timer = 0f;
            if (ZNet.instance == null || ZNetScene.instance == null) return;

            List<DeathRecord> list = Load(p);
            if (list.Count == 0) return;
            double now = ZNet.instance.GetTimeSeconds();
            bool changed = false;

            for (int i = list.Count - 1; i >= 0; i--)
            {
                DeathRecord r = list[i];
                if (now < r.RespawnAt) continue;

                Vector3 pos;
                if (r.HasHome && SettlementBanner.FindAtHome(r.Home) != null)
                {
                    // Only come back home while the owner is close enough for the area to be loaded.
                    if (Vector3.Distance(p.transform.position, r.Home) > 60f) continue;
                    pos = r.Home + new Vector3(Random.Range(-2f, 2f), 0.5f, Random.Range(-2f, 2f));
                }
                else
                {
                    r.HasHome = false;
                    pos = p.transform.position - p.transform.forward * 2f + Vector3.up * 0.5f;
                }

                GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
                if (prefab == null) continue;
                GameObject go = Object.Instantiate(prefab, pos, Quaternion.identity);
                go.GetComponent<Villager>().ApplyRecord(r);
                p.Message(MessageHud.MessageType.TopLeft, $"{r.Name} is back");
                list.RemoveAt(i);
                changed = true;
            }
            if (changed) Save(p, list);
        }

        private static List<DeathRecord> Load(Player p)
        {
            if (!p.m_customData.TryGetValue(DataKey, out string data) || string.IsNullOrEmpty(data))
                return new List<DeathRecord>();
            return data.Split('\n').Select(DeathRecord.Parse).Where(r => r != null).ToList();
        }

        private static void Save(Player p, List<DeathRecord> list)
        {
            if (list.Count == 0) p.m_customData.Remove(DataKey);
            else p.m_customData[DataKey] = string.Join("\n", list.Select(r => r.Serialize()));
        }
    }
}
