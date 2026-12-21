using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    internal class SpawnVillagerCommand : ConsoleCommand
    {
        public override string Name => "vlg_spawn";
        public override string Help => "Spawns wandering villagers in front of you (admin). Usage: vlg_spawn [count]";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (!(ZNet.instance.IsServer() || SynchronizationManager.Instance.PlayerIsAdmin))
            {
                global::Console.instance.Print("Only admins can spawn villagers.");
                return;
            }
            int count = 1;
            if (args.Length > 0) int.TryParse(args[0], out count);
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            for (int i = 0; i < Mathf.Clamp(count, 1, 10); i++)
            {
                Vector3 pos = p.transform.position + p.transform.forward * 3f + Random.insideUnitSphere * 1.5f;
                pos.y = p.transform.position.y + 0.5f;
                Object.Instantiate(prefab, pos, Quaternion.identity);
            }
        }
    }

    /// <summary>Sets the level of the nearest villager (admin).</summary>
    internal class LevelVillagerCommand : ConsoleCommand
    {
        public override string Name => "vlg_level";
        public override string Help => "Sets the level (1 to 20) of the villager you look at, else the nearest within 15 m (admin). Usage: vlg_level 13";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (!(ZNet.instance.IsServer() || SynchronizationManager.Instance.PlayerIsAdmin))
            {
                global::Console.instance.Print("Only admins can set villagers' levels.");
                return;
            }
            if (args.Length < 1 || !int.TryParse(args[0], out int level)) { global::Console.instance.Print(Help); return; }
            // the villager you look at, else the nearest within 15 m
            Villager v = Villager.FromHover(p) ?? Villager.Instances.Where(x => x && x.IsValid && Vector3.Distance(x.transform.position, p.transform.position) < 15f)
                .OrderBy(x => Vector3.Distance(x.transform.position, p.transform.position)).FirstOrDefault();
            if (v == null) { global::Console.instance.Print("No villager within 15 m."); return; }
            level = Mathf.Clamp(level, 1, Leveling.MaxLevel);
            LevelAsk.Send(v, level); // through the server, which checks you're an admin
            global::Console.instance.Print($"{v.VName} is now level {level} (skill {Mathf.Min(100f, level * VillagerConfig.SkillPerLevel.Value):0}).");
        }
    }

    /// <summary>
    /// Vlg_level goes through the server: it checks the asker is an admin (or the host) and passes the new level on to
    /// the game that runs the villager, which takes it only from the server. The admin check on the asker's own game
    /// alone could be skipped by a changed game.
    /// </summary>
    internal static class LevelAsk
    {
        private const string AskRpc = "VLG_LevelAsk";
        internal const string SetRpc = "VLG_SetLevel";

        public static void Register() => ZRoutedRpc.instance.Register<ZDOID, int>(AskRpc, RPC_Ask);

        public static void Send(Villager v, int level)
        {
            if (v != null && v.IsValid && ZRoutedRpc.instance != null)
                ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, v.Zdo.m_uid, level);
        }

        private static void RPC_Ask(long sender, ZDOID id, int level)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            if (!Net.SenderIsAdmin(sender))
            {
                Plugin.Log.LogWarning($"Villagers: {Net.PeerName(sender)} asked to set a villager's level but isn't an admin");
                return;
            }
            ZDO z = ZDOMan.instance.GetZDO(id);
            if (z == null) return;
            long runner = z.GetOwner();
            ZRoutedRpc.instance.InvokeRoutedRPC(runner != 0L ? runner : Net.MyUid, id, SetRpc, level);
        }

        /// <summary>On the game that runs the villager: only the server's word counts.</summary>
        public static void RPC_Set(Villager v, long sender, int level)
        {
            if (sender != Net.ServerUid && !(Net.IsServer && sender == Net.MyUid)) return;
            Leveling.Set(v, level);
        }
    }
}
