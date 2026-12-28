using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Sending companions home from anywhere: they go straight to their settlement and take up their work there.
    ///
    /// Your game asks the server, which knows every settlement stone, loaded or not. A companion goes to the settlement it
    /// worked at last; one that never had a home, or whose stone is gone, goes to your nearest. Whoever runs the companion
    /// then moves it, pack and all. The portal rule holds here too: one carrying something a portal won't take stays with
    /// you (FollowersObeyPortalRules).
    /// </summary>
    internal static class SendHome
    {
        private const string AskRpc = "VLG_HomeAsk", GoRpc = "VLG_HomeGo", FarRpc = "VLG_HomeFar";

        public static void Register()
        {
            ZRoutedRpc.instance.Register<long, string, Vector3>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<long, long, Vector3>(GoRpc, RPC_Go);
            ZRoutedRpc.instance.Register<long, long, long, Vector3>(FarRpc, RPC_Far);
        }

        /// <summary>The wheel's "Send home".</summary>
        public static void Ask(Player p, IEnumerable<Villager> who)
        {
            if (p == null || ZRoutedRpc.instance == null) return;
            bool rules = VillagerConfig.FollowersObeyPortalRules.Value && !Travel.PortalsTakeEverything();
            var ids = new StringBuilder();
            var stay = new List<string>();
            int n = 0;
            foreach (Villager v in new List<Villager>(who))
            {
                if (v == null || !v.IsValid || !v.IsMine(p) || v.CurrentMode == Villager.Mode.Wild || v.CurrentMode == Villager.Mode.Work) continue;
                if (Expedition.IsAway(v)) { stay.Add($"{v.VName} is at a camp"); continue; }
                if (v.IsDown) { stay.Add($"{v.VName} is down"); continue; }
                if (v.PackOpen) { stay.Add($"{v.VName}'s pack is open"); continue; }
                string blocked = rules ? Travel.BlockedItem(v) : null;
                if (blocked != null) { stay.Add($"{v.VName} carries {blocked} (no portal)"); continue; }
                ZDOID id = v.Zdo.m_uid;
                if (ids.Length > 0) ids.Append(';');
                ids.Append(id.UserID).Append(',').Append(id.ID);
                n++;
            }
            if (stay.Count > 0) p.Message(MessageHud.MessageType.TopLeft, "Staying with you: " + string.Join("; ", stay));
            if (n == 0)
            {
                if (stay.Count == 0) p.Message(MessageHud.MessageType.Center, "Nobody with you");
                return;
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, p.GetPlayerID(), ids.ToString(), p.transform.position);
        }

        /// <summary>One your game doesn't have loaded, from the settlement's list: the server looks at what could hold them up.</summary>
        public static void AskFar(Player p, ZDOID id)
        {
            if (p == null || ZRoutedRpc.instance == null || id.IsNone()) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, FarRpc, p.GetPlayerID(), id.UserID, (long)id.ID, p.transform.position);
        }

        private static void RPC_Far(long sender, long playerId, long user, long uid, Vector3 from)
        {
            if (!Net.IsServer || ZDOMan.instance == null || !Net.SentBy(sender, playerId)) return;
            var id = new ZDOID(user, (uint)uid);
            ZDO z = ZDOMan.instance.GetZDO(id);
            if (z == null || !z.IsValid() || z.GetPrefab() != VillagerPrefab.PrefabName.GetStableHashCode() || z.GetLong(Villager.K_Owner, 0L) != playerId) return;
            string name = z.GetString(Villager.K_Name, "Villager"), why = null;
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, Villager.K_Pack));
            if (z.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Away) why = $"{name} is at a camp";
            else if (z.GetLong(KnockOut.K_DownAt, 0L) != 0L) why = $"{name} is down";
            else if (pack != null && VillagerPack.HeldOpen(pack)) why = $"{name}'s pack is open";
            else if (VillagerConfig.FollowersObeyPortalRules.Value && !Travel.PortalsTakeEverything())
            {
                string blocked = Party.Blocked(z, pack);
                if (blocked != null) why = $"{name} carries {blocked} (no portal)";
            }
            if (why != null) { Net.Tell(playerId, why, true); return; }
            RPC_Ask(sender, playerId, $"{id.UserID},{id.ID}", from);
        }

        private static void RPC_Ask(long sender, long playerId, string ids, Vector3 from)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            if (!Net.SentBy(sender, playerId)) return; // only you send your own companions home
            List<ZDO> stones = ZdoScan.All(SettlementBanner.PrefabName);
            var gone = new List<string>();
            var homes = new HashSet<string>();
            int lost = 0;
            foreach (ZDOID id in Travel.Parse(ids))
            {
                ZDO z = ZDOMan.instance.GetZDO(id);
                if (z == null || z.GetLong(Villager.K_Owner, 0L) != playerId) continue;
                int mode = z.GetInt(Villager.K_Mode, 0);
                if (mode != (int)Villager.Mode.Follow && mode != (int)Villager.Mode.Wait) continue;
                if (!HomeFor(z, playerId, from, stones, out Vector3 home)) { lost++; continue; }
                long runner = z.GetOwner();
                if (Net.RunsThere(z))
                    ZRoutedRpc.instance.InvokeRoutedRPC(runner, GoRpc, id.UserID, (long)id.ID, home);
                else Go(id, home);
                gone.Add(z.GetString(Villager.K_Name, "Villager"));
                homes.Add(NameAt(home, stones));
            }
            if (gone.Count > 0) Net.Tell(playerId, string.Join(", ", gone) + (gone.Count == 1 ? " goes home" : " go home") + (homes.Count == 1 && homes.First().Length > 0 ? " to " + homes.First() : ""), true);
            if (lost > 0) Net.Tell(playerId, "No settlement yet", true);
        }

        /// <summary>The name of the settlement whose stone stands here, or "".</summary>
        internal static string NameAt(Vector3 home, List<ZDO> stones)
        {
            foreach (ZDO s in stones)
                if (s != null && s.IsValid() && Vector3.Distance(s.GetPosition(), home) < 3f) return s.GetString(SettlementBanner.K_Name, "");
            return "";
        }

        /// <summary>The settlement it worked at last while its stone stands, else your nearest (you placed it, or yours work there).</summary>
        private static bool HomeFor(ZDO z, long playerId, Vector3 from, List<ZDO> stones, out Vector3 home)
        {
            home = Vector3.zero;
            if (z.GetBool(Villager.K_HasHome, false))
            {
                Vector3 was = z.GetVec3(Villager.K_Home, Vector3.zero);
                foreach (ZDO s in stones)
                    if (s != null && s.IsValid() && Vector3.Distance(s.GetPosition(), was) < 3f) { home = s.GetPosition(); return true; }
            }
            float best = float.MaxValue;
            foreach (ZDO s in stones)
            {
                if (s == null || !s.IsValid()) continue;
                Vector3 at = s.GetPosition();
                float d = Geo.FlatDist(at, from);
                if (d >= best || !IsYours(s, playerId)) continue;
                best = d;
                home = at;
            }
            return best < float.MaxValue;
        }

        /// <summary>A settlement stone that's yours: you placed it, or yours work there (server).</summary>
        internal static bool IsYours(ZDO stone, long playerId) =>
            stone.GetLong(ZDOVars.s_creator, 0L) == playerId || YoursWorkAt(stone.GetPosition(), playerId);

        private static bool YoursWorkAt(Vector3 stone, long playerId)
        {
            List<ZDO> all = Ownership.AllVillagers;
            if (all == null) return false;
            foreach (ZDO v in all)
                if (v != null && v.IsValid() && v.GetLong(Villager.K_Owner, 0L) == playerId && v.GetBool(Villager.K_HasHome, false)
                    && Vector3.Distance(v.GetVec3(Villager.K_Home, Vector3.zero), stone) < 3f) return true;
            return false;
        }

        private static void RPC_Go(long sender, long user, long id, Vector3 home) => Go(new ZDOID(user, (uint)id), home);

        private static void Go(ZDOID id, Vector3 home)
        {
            Villager v = Net.Find<Villager>(id);
            if (v != null && v.IsValid)
            {
                if (!v.IsRunHere) v.m_nview.ClaimOwnership(); // loaded here, and nobody runs it
                v.GoHomeHere(home);
            }
            else Villager.GoHomeUnloaded(ZDOMan.instance?.GetZDO(id), home);
        }
    }
}
