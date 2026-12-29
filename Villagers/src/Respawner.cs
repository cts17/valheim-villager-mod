using System.Collections.Generic;
using System.Globalization;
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
        public long Uid;          // the villager's id, which their tombstone carries
        public bool HasTomb;      // they left a tombstone with their things
        public Vector3 TombPos;
        public string Extra = ""; // work log, pay, gear picks, quick slots, stance (see Carry)
        public int Tier = -1;     // the biome tier they were hired from
        public string Jobs = "";  // "main,second,third"
        public string OlderTombs = ""; // the tombstones they hadn't got back yet when they fell (TombRules), from 1.6.0

        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public string Serialize()
        {
            return string.Join("|", Clean(Name), Model.ToString(CI), Clean(Hair), Clean(Beard), V(Skin), V(HairColor),
                Job.ToString(CI), HasHome ? "1" : "0", V(Home), OwnerId.ToString(CI), Clean(OwnerName), RespawnAt.ToString("R", CI),
                Uid.ToString(CI), HasTomb ? "1" : "0", V(TombPos), (Extra ?? "").Replace("|", ""),
                Tier.ToString(CI), Clean(Jobs), Clean(OlderTombs));
        }

        public static DeathRecord Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] f = s.Split('|');
            if (f.Length < 18) return null;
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
                    Uid = long.Parse(f[12], CI),
                    HasTomb = f[13] == "1",
                    TombPos = PV(f[14]),
                    Extra = f[15],
                    Tier = int.TryParse(f[16], NumberStyles.Integer, CI, out int t) ? t : -1,
                    Jobs = f[17],
                    OlderTombs = f.Length > 18 ? f[18] : ""
                };
            }
            catch { return null; }
        }

        /// <summary>The main job, for lists.</summary>
        public int MainJob
        {
            get
            {
                int[] j = ParseJobs(Jobs);
                return j != null ? j[0] : 0;
            }
        }

        /// <summary>The three jobs from "main,second,third" (-1 for none), or null when the record has none.</summary>
        public static int[] ParseJobs(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] p = s.Split(',');
            if (p.Length < 3) return null;
            var r = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (!int.TryParse(p[i], NumberStyles.Integer, CI, out r[i])) return null;
                if (r[i] >= Villager.JobCount) r[i] = i == 0 ? 0 : -1; // a job from a newer version
            }
            if (r[0] < 0) return null;
            return r;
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
    /// whenever the owner is in the game. One raised at their own grave (GraveMark) stands up there.
    /// </summary>
    internal static class Respawner
    {
        public const string FallenRpc = "VLG_Fallen";
        public const string RaiseRpc = "VLG_Raise";          // a player pays to raise one of the fallen
        public const string RaiseHereRpc = "VLG_RaiseHere";  // the same at their tombstone, for more
        public const string RefundRpc = "VLG_RaiseRefund";   // coins back when it couldn't be done
        public const string RiteRpc = "VLG_Rite";            // the Priest's dusk rite raises the settlement's fallen
        public const string SpiritPrefab = "VLG_VillagerSpirit";

        internal static readonly int K_Record = "vlg_rec".GetStableHashCode();
        internal static readonly int K_Due = "vlg_due".GetStableHashCode();
        internal static readonly int K_Wait = "vlg_wait".GetStableHashCode();     // waits to be raised (no timer)
        internal static readonly int K_Raised = "vlg_raised".GetStableHashCode(); // raised, back when someone is near

        private static ZdoScan s_spirits;
        private static ZdoScan s_banners;
        /// <summary>Every settlement stone in the world (server; empty until the first pass).</summary>
        internal static List<ZDO> Stones => s_banners != null ? s_banners.Last : new List<ZDO>();
        /// <summary>The server has seen every stone and spirit in the world at least once.</summary>
        internal static bool Looked => s_spirits != null && s_spirits.Ready && s_banners != null && s_banners.Ready;
        private static readonly HashSet<ZDOID> s_done = new HashSet<ZDOID>();
        private static float s_timer;

        /// <summary>Every fallen villager waiting to come back, for the villager list (server; null until the first pass).</summary>
        internal static List<ZDO> Spirits => s_spirits != null && s_spirits.Ready ? s_spirits.Last : null;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_spirits = null;
            s_banners = null;
            s_done.Clear();
            s_timer = 0f;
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
            go.AddComponent<GraveMark>(); // where they can be raised on the spot
            PrefabManager.Instance.AddPrefab(new CustomPrefab(go, false));
        }

        public static void RegisterRpc()
        {
            ZRoutedRpc.instance.Register<string, Vector3>(FallenRpc, RPC_Fallen);
            ZRoutedRpc.instance.Register<long, long, int>(RaiseRpc, RPC_Raise);
            ZRoutedRpc.instance.Register<ZPackage>(RaiseHereRpc, RPC_RaiseHere);
            ZRoutedRpc.instance.Register<int, string>(RefundRpc, RPC_Refund);
            ZRoutedRpc.instance.Register<Vector3, float>(RiteRpc, RPC_Rite);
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
            if (VillagerConfig.PaidRaising.Value)
            {
                // no timer. They wait at the settlement stone to be raised, for coins or at the Priest's dusk rite.
                z.Set(K_Wait, true);
                Net.Tell(rec.OwnerId, Fallen(rec, where) + $" {Cost} coins to raise at a stone.");
                return;
            }
            Net.Tell(rec.OwnerId, Fallen(rec, where) + $" Back in {VillagerConfig.RespawnMinutes.Value:0} min.");
        }

        /// <summary>"Torvald has fallen. Tombstone 389 m NW." The way is from where their owner stands now.</summary>
        private static string Fallen(DeathRecord rec, Vector3 where)
        {
            string s = $"{rec.Name} has fallen.";
            if (!rec.HasTomb || !Players.TryFind(rec.OwnerId, out Vector3 from)) return s;
            return $"{s} Tombstone {CompassWords.Way(rec.TombPos.x - from.x, rec.TombPos.z - from.z)}."; // an earlier one, when they had nothing on them
        }

        /// <summary>Runs every frame on the server.</summary>
        public static void ServerTick()
        {
            if (ZDOMan.instance == null || ZNetScene.instance == null) return;
            if (s_spirits == null) s_spirits = new ZdoScan(SpiritPrefab, 5f);
            if (s_banners == null) s_banners = new ZdoScan(SettlementBanner.PrefabName, 5f);
            s_spirits.Step();
            s_banners.Step();

            s_timer += Time.deltaTime;
            if (s_timer < 5f || !s_spirits.Ready || !s_banners.Ready) return;
            s_timer = 0f;

            double now = ZNet.instance.GetTimeSeconds();
            foreach (ZDO z in s_spirits.Last)
            {
                if (!IsSpirit(z) || s_done.Contains(z.m_uid) || ZDOMan.instance.GetZDO(z.m_uid) == null) continue;
                if (z.GetBool(K_Wait, false) ? !z.GetBool(K_Raised, false) : now < z.GetLong(K_Due, 0L)) continue;
                DeathRecord rec = DeathRecord.Parse(z.GetString(K_Record, ""));
                if (rec == null) { Remove(z); continue; }
                if (TryBringBack(rec)) Remove(z);
            }
        }

        private static bool TryBringBack(DeathRecord rec)
        {
            Vector3 pos;
            if (HomeStands(rec))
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

            if (!Stand(rec, pos, null)) return false;
            Net.Tell(rec.OwnerId, $"{rec.Name} is back{(rec.HasHome ? " at the settlement" : "")}");
            return true;
        }

        /// <summary>The villager, alive again at this spot. mode: something else than work for one with a settlement, or following for one without.</summary>
        private static bool Stand(DeathRecord rec, Vector3 pos, Villager.Mode? mode)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            if (prefab == null) return false;
            Villager v = Object.Instantiate(prefab, pos, Quaternion.identity).GetComponent<Villager>();
            v.ApplyRecord(rec);
            KnockOut.MakeSafe(v);
            if (mode.HasValue) // at their grave
            {
                v.Zdo.Set(Villager.K_Mode, (int)mode.Value);
                if (rec.HasTomb) v.Zdo.Set(TombReclaim.K_AtOnce, 1); // with their things
            }
            return true;
        }

        /// <summary>A child who has grown up stands at their settlement as a worker (Families).</summary>
        internal static bool StandNew(DeathRecord rec, Vector3 pos, out ZDO made)
        {
            made = null;
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            if (prefab == null) return false;
            Villager v = Object.Instantiate(prefab, pos, Quaternion.identity).GetComponent<Villager>();
            v.ApplyRecord(rec);
            KnockOut.MakeSafe(v);
            made = v.Zdo;
            return made != null;
        }

        /// <summary>They have a settlement, and its stone still stands. With it gone any stone will do, as for one who never had a settlement.</summary>
        internal static bool HomeStands(DeathRecord rec) => rec.HasHome && (s_banners == null || !s_banners.Ready || BannerAt(rec.Home));

        // ---------- raising the fallen ----------

        /// <summary>Coins to raise one of the fallen at a settlement stone: the same for everyone, whatever biome they came from.</summary>
        internal static int Cost => Mathf.Max(0, VillagerConfig.RaiseCost.Value);

        /// <summary>The same where they fell.</summary>
        internal static int TombCost => Mathf.Max(0, VillagerConfig.TombRaiseCost.Value);

        /// <summary>Your game: pays and asks the server to raise one of the fallen (the settlement panel's Raise button).</summary>
        internal static void AskRaise(Player p, long spiritUser, long spiritId, int cost, string name)
        {
            if (Paid(p, cost, name)) ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, RaiseRpc, spiritUser, spiritId, cost);
        }

        /// <summary>Your game: pays at one of the fallen's own grave (GraveMark). True when the coins are on their way.</summary>
        internal static bool AskRaiseHere(Player p, ZDOID spirit, DeathRecord rec)
        {
            int cost = TombCost;
            if (!Paid(p, cost, rec.Name)) return false;
            var pkg = new ZPackage();
            pkg.Write(spirit.UserID);
            pkg.Write((long)spirit.ID);
            pkg.Write(cost);
            pkg.Write(p.GetPlayerID());
            pkg.Write(Villager.SpotInFront(p.transform.position, p.transform.forward, 0)); // your game has the ground there
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, RaiseHereRpc, pkg);
            Roster.AskSoon();
            return true;
        }

        private static bool Paid(Player p, int cost, string name)
        {
            if (p == null || ZRoutedRpc.instance == null) return false;
            Inventory inv = p.GetInventory();
            if (inv.CountItems("$item_coins") < cost)
            {
                p.Message(MessageHud.MessageType.Center, $"Costs {cost} carried coins");
                return false;
            }
            if (cost > 0) inv.RemoveItem("$item_coins", cost);
            p.Message(MessageHud.MessageType.Center, $"Paid {cost} coins");
            return true;
        }

        private static void RPC_Raise(long sender, long spiritUser, long spiritId, int paid)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            if (!Settled(sender, new ZDOID(spiritUser, (uint)spiritId), paid, false, out ZDO z, out DeathRecord rec)) return;
            Raise(z, rec, "raised by coin");
        }

        private static void RPC_RaiseHere(long sender, ZPackage pkg)
        {
            if (!Net.IsServer || ZDOMan.instance == null || pkg == null) return;
            ZDOID id;
            int paid;
            long playerId;
            Vector3 spot;
            try
            {
                id = new ZDOID(pkg.ReadLong(), (uint)pkg.ReadLong());
                paid = pkg.ReadInt();
                playerId = pkg.ReadLong();
                spot = pkg.ReadVector3();
            }
            catch { return; } // a malformed message
            if (!Net.SentBy(sender, playerId) || !Settled(sender, id, paid, true, out ZDO z, out DeathRecord rec)) return;

            bool home = HomeStands(rec);
            bool owner = playerId == rec.OwnerId || (Players.TryFind(rec.OwnerId, out Vector3 at) && Vector3.Distance(at, spot) <= RaiseRules.OwnerNear);
            RaiseRules.Stand where = RaiseRules.Where(home && Vector3.Distance(rec.Home, spot) <= RaiseRules.HomeNear, owner,
                Party.Following(rec.OwnerId) < VillagerConfig.MaxFollowers.Value);
            if (where == RaiseRules.Stand.AsUsual)
            {
                Raise(z, rec, "raised by coin");
                Net.Tell(playerId, home ? $"{rec.Name} rises at home" : $"{rec.Name} rises beside {rec.OwnerName}");
                return;
            }
            if (!home) rec.HasHome = false;
            if (!Stand(rec, spot, where == RaiseRules.Stand.Work ? Villager.Mode.Work : where == RaiseRules.Stand.Follow ? Villager.Mode.Follow : Villager.Mode.Wait))
            {
                Refund(sender, paid, "Can't be raised here. Coins back");
                return;
            }
            Remove(z);
            string then = where == RaiseRules.Stand.Work ? " and goes back to work" : where == RaiseRules.Stand.Wait ? " and waits there: your party is full" : "";
            Net.Tell(rec.OwnerId, $"{rec.Name} stands up again{then}");
        }

        /// <summary>
        /// Whether what was paid raises this one. When it doesn't (someone else was first, or the price has changed), the
        /// coins go back; so does anything over the price.
        /// </summary>
        private static bool Settled(long sender, ZDOID id, int paid, bool atTomb, out ZDO z, out DeathRecord rec)
        {
            z = ZDOMan.instance.GetZDO(id);
            rec = RecordOf(z);
            if (rec == null || !z.GetBool(K_Wait, false) || z.GetBool(K_Raised, false))
            {
                Refund(sender, paid, "Already raised. Coins back");
                return false;
            }
            if (atTomb && !VillagerConfig.RaiseAtTombstone.Value) { Refund(sender, paid, "Only at a stone. Coins back"); return false; }
            int cost = atTomb ? TombCost : Cost;
            if (paid < cost) { Refund(sender, paid, $"Raising {rec.Name} costs {cost} coins, so your coins are back"); return false; }
            if (paid > cost) Refund(sender, paid - cost, $"{paid - cost} coins back");
            return true;
        }

        private static void Refund(long to, int amount, string msg)
        {
            if (amount <= 0 && string.IsNullOrEmpty(msg)) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(to, RefundRpc, amount, msg ?? "");
        }

        private static void RPC_Refund(long sender, int amount, string msg)
        {
            if (sender != Net.ServerUid && !Net.IsServer) return;
            Player p = Player.m_localPlayer;
            if (p == null) return;
            TraderMarket.Give(p, "Coins", amount); // what doesn't fit goes on the ground at your feet
            if (!string.IsNullOrEmpty(msg)) p.Message(MessageHud.MessageType.Center, msg);
        }

        /// <summary>From the Priest's game at the dusk rite: raises this settlement's fallen, free.</summary>
        internal static void AskRite(Vector3 center, float radius)
        {
            if (ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, RiteRpc, center, radius);
        }

        private static void RPC_Rite(long sender, Vector3 center, float radius)
        {
            if (!Net.IsServer || s_spirits == null || !s_spirits.Ready) return;
            float r2 = (radius + 3f) * (radius + 3f);
            foreach (ZDO z in s_spirits.Last)
            {
                if (!IsSpirit(z) || s_done.Contains(z.m_uid) || ZDOMan.instance.GetZDO(z.m_uid) == null) continue;
                if (!z.GetBool(K_Wait, false) || z.GetBool(K_Raised, false)) continue;
                DeathRecord rec = DeathRecord.Parse(z.GetString(K_Record, ""));
                if (rec == null || !rec.HasHome || (rec.Home - center).sqrMagnitude > r2) continue;
                Raise(z, rec, "raised at the dusk rite");
            }
        }

        private static void Raise(ZDO z, DeathRecord rec, string how)
        {
            z.SetOwner(Net.MyUid);
            z.Set(K_Raised, true);
            Net.Tell(rec.OwnerId, $"{rec.Name}, {how}, rises " + (HomeStands(rec) ? "at home" : "beside you"));
            if (TryBringBack(rec)) Remove(z);
        }

        private static bool BannerAt(Vector3 home)
        {
            foreach (ZDO b in s_banners.Last)
                if (b != null && (b.GetPosition() - home).sqrMagnitude < 4f && ZDOMan.instance.GetZDO(b.m_uid) != null)
                    return true;
            return false;
        }

        /// <summary>
        /// Still a villager's spirit. The list is from the last pass over the world, and the game uses a destroyed object's
        /// record again for the next new one, so an entry can have become an item, a tombstone or a chest since.
        /// </summary>
        private static bool IsSpirit(ZDO z) => z != null && z.IsValid() && z.GetPrefab() == SpiritPrefab.GetStableHashCode();

        /// <summary>Server: the fallen still waiting, with their records.</summary>
        internal static IEnumerable<KeyValuePair<ZDO, DeathRecord>> Waiting()
        {
            List<ZDO> all = Spirits;
            if (all == null) yield break;
            foreach (ZDO z in all)
            {
                DeathRecord rec = RecordOf(z);
                if (rec != null) yield return new KeyValuePair<ZDO, DeathRecord>(z, rec);
            }
        }

        /// <summary>The record of one of the fallen, or null when this isn't one (any more).</summary>
        internal static DeathRecord RecordOf(ZDO z) =>
            IsSpirit(z) && !s_done.Contains(z.m_uid) ? DeathRecord.Parse(z.GetString(K_Record, "")) : null;

        /// <summary>Server: changes what one of the fallen will come back with.</summary>
        internal static void SetExtra(ZDO z, DeathRecord rec, string extra)
        {
            if (!IsSpirit(z)) return;
            rec.Extra = extra;
            z.SetOwner(Net.MyUid);
            z.Set(K_Record, rec.Serialize());
        }

        private static void Remove(ZDO z)
        {
            if (!IsSpirit(z)) return;
            s_done.Add(z.m_uid);
            z.SetOwner(Net.MyUid);
            GameObject inst = ZNetScene.instance.FindInstance(z.m_uid);
            if (inst) ZNetScene.instance.Destroy(inst);
            else ZDOMan.instance.DestroyZDO(z);
        }
    }
}
