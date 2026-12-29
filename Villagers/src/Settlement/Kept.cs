using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The beds and chests of villagers who aren't here: a companion away with their leader, a worker on a trip to a camp.
    ///
    /// A game knows only the villagers near it, so a bed whose sleeper was away looked free, and so did their chest. The
    /// server knows them all, and tells every game who has what. A game that hasn't heard yet gives out no beds or
    /// chests. For a villager who is loaded here, what they hold themselves counts, not this list.
    ///
    /// A companion you haven't marked gives up their bed while they follow you, as before, but not the chest with their things.
    /// </summary>
    internal static class Kept
    {
        private const string ListRpc = "VLG_Kept", AskRpc = "VLG_KeptAsk";
        private static float FromHome => SettlementBanner.MaxRange * 1.5f + 50f; // a bed further off than any settlement reaches isn't at this home any more

        private sealed class Place { public ZDOID Who, Bed, Chest; public string Name; public Vector3 Home; public bool Companion; }

        private static List<Place> s_list = new List<Place>();
        private static readonly HashSet<ZDOID> s_beds = new HashSet<ZDOID>(), s_chests = new HashSet<ZDOID>();
        private static ulong s_sent;
        private static float s_next;

        /// <summary>This game knows who has what. False for a moment after joining, or while the server first looks round.</summary>
        internal static bool Ready { get; private set; }

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<ZPackage>(ListRpc, RPC_List);
            ZRoutedRpc.instance.Register(AskRpc, RPC_Ask);
        }

        internal static void ResetWorld()
        {
            s_list = new List<Place>();
            s_beds.Clear();
            s_chests.Clear();
            s_sent = 0UL;
            s_next = 0f;
            Ready = false;
        }

        // ---------- the server's side ----------

        internal static void Tick()
        {
            if (ZRoutedRpc.instance == null || ZNet.instance == null || Time.time < s_next) return;
            s_next = Time.time + 2f;
            if (!Net.IsServer)
            {
                if (!Ready && Net.ServerUid != 0L) ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc);
                return;
            }
            List<ZDO> all = Ownership.AllVillagers;
            if (all == null) return;
            Take(Look(all));
            ulong now = Mark();
            if (now == s_sent) return;
            s_sent = now;
            if (ZNet.instance.GetPeers().Count > 0) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, ListRpc, Write());
        }

        private static List<Place> Look(List<ZDO> all)
        {
            int prefab = VillagerPrefab.PrefabName.GetStableHashCode();
            var list = new List<Place>();
            foreach (ZDO z in all)
            {
                if (z == null || !z.IsValid() || z.GetPrefab() != prefab) continue;
                int mode = z.GetInt(Villager.K_Mode, 0);
                bool following = mode == (int)Villager.Mode.Follow || mode == (int)Villager.Mode.Wait;
                bool lives = z.GetBool(Villager.K_HasHome, false), marked = z.GetInt(Party.K_Mark, 0) == 1;
                if (following && !lives) continue;
                Vector3 home = z.GetVec3(Villager.K_Home, Vector3.zero);
                var p = new Place { Who = z.m_uid, Home = home, Name = z.GetString(Villager.K_Name, ""), Companion = lives && marked && following,
                    Bed = following && !marked ? ZDOID.None : At(z, Houses.K_Bed, lives, home), Chest = At(z, Houses.K_Chest, lives, home) };
                if (p.Companion || !p.Bed.IsNone() || !p.Chest.IsNone()) list.Add(p);
            }
            return list;
        }

        private static ZDOID At(ZDO z, string key, bool lives, Vector3 home) =>
            lives && ZdoLinks.PlaceOf(z, key, out Vector3 at) && Vector3.Distance(at, home) > FromHome ? ZDOID.None : ZdoLinks.Get(z, key);

        /// <summary>A number that differs when anything in the list does, whatever its order.</summary>
        private static ulong Mark()
        {
            ulong sum = 1UL, h = 0UL;
            void Add(ulong x) { h = (h ^ x) * 1099511628211UL; h ^= h >> 32; }
            foreach (Place p in s_list)
            {
                h = 14695981039346656037UL;
                Add((ulong)p.Who.UserID); Add(p.Who.ID); Add((ulong)p.Bed.UserID); Add(p.Bed.ID); Add((ulong)p.Chest.UserID); Add(p.Chest.ID);
                Add((ulong)p.Name.GetStableHashCode()); Add((ulong)p.Home.GetHashCode()); Add(p.Companion ? 1UL : 2UL);
                sum += h;
            }
            return sum;
        }

        private static ZPackage Write()
        {
            var pkg = new ZPackage();
            pkg.Write(s_list.Count);
            foreach (Place p in s_list)
            {
                pkg.Write(p.Who); pkg.Write(p.Bed); pkg.Write(p.Chest); pkg.Write(p.Name); pkg.Write(p.Home); pkg.Write(p.Companion);
            }
            return pkg;
        }

        private static void RPC_Ask(long sender)
        {
            if (Net.IsServer && Ready) ZRoutedRpc.instance.InvokeRoutedRPC(sender, ListRpc, Write());
        }

        // ---------- every game ----------

        private static void RPC_List(long sender, ZPackage pkg)
        {
            if (Net.IsServer || pkg == null || sender != Net.ServerUid) return;
            var list = new List<Place>();
            try
            {
                int n = pkg.ReadInt();
                for (int i = 0; i < n; i++)
                    list.Add(new Place { Who = pkg.ReadZDOID(), Bed = pkg.ReadZDOID(), Chest = pkg.ReadZDOID(), Name = pkg.ReadString(), Home = pkg.ReadVector3(), Companion = pkg.ReadBool() });
            }
            catch { return; } // a malformed message
            Take(list);
        }

        private static void Take(List<Place> list)
        {
            s_list = list;
            s_beds.Clear();
            s_chests.Clear();
            foreach (Place p in list)
            {
                if (!p.Bed.IsNone()) s_beds.Add(p.Bed);
                if (!p.Chest.IsNone()) s_chests.Add(p.Chest);
            }
            Ready = true;
        }

        private static bool Here(Place p) => Net.Find<Villager>(p.Who) != null;

        /// <summary>Who has this bed and isn't loaded here. Null when nobody.</summary>
        internal static string BedOf(ZDOID bed)
        {
            if (bed.IsNone() || !s_beds.Contains(bed)) return null;
            foreach (Place p in s_list) if (p.Bed == bed && !Here(p)) return p.Name;
            return null;
        }

        /// <summary>Who has this chest and isn't loaded here. Null when nobody.</summary>
        internal static string ChestOf(ZDOID chest)
        {
            if (chest.IsNone() || !s_chests.Contains(chest)) return null;
            foreach (Place p in s_list) if (p.Chest == chest && !Here(p)) return p.Name;
            return null;
        }

        /// <summary>The chest of one who lives here and isn't loaded, like someone out on a trip. None when there's none, or two go by that name.</summary>
        internal static ZDOID ChestOfOne(string name, Vector3 home)
        {
            ZDOID found = ZDOID.None;
            foreach (Place p in s_list)
            {
                if (p.Chest.IsNone() || p.Name != name || Vector3.Distance(p.Home, home) >= 3f || Here(p)) continue;
                if (!found.IsNone()) return ZDOID.None;
                found = p.Chest;
            }
            return found;
        }

        /// <summary>Adds the chests of all who aren't loaded here.</summary>
        internal static void Chests(HashSet<ZDOID> to)
        {
            if (s_chests.Count == 0) return;
            foreach (Place p in s_list) if (!p.Chest.IsNone() && !Here(p)) to.Add(p.Chest);
        }

        /// <summary>How many marked companions of this settlement are off with their leader.</summary>
        internal static int Companions(Vector3 home)
        {
            int n = 0;
            foreach (Place p in s_list) if (p.Companion && Vector3.Distance(p.Home, home) < 3f) n++;
            return n;
        }
    }
}
