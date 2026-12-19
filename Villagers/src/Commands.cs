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
            v.m_nview.InvokeRPC("VLG_SetLevel", level);
            global::Console.instance.Print($"{v.VName} is now level {level} (skill {Mathf.Min(100f, level * VillagerConfig.SkillPerLevel.Value):0}).");
        }
    }
}

namespace Villagers
{
    /// <summary>What the way graph knows around you, and how the nearest villager is walking (for testing 1.0.2).</summary>
    internal class WaysCommand : ConsoleCommand
    {
        public override string Name => "vlg_ways";
        public override string Help => "Shows the way graph around you (doors, stairs, ladders, stones, signs and the ways between them). Usage: vlg_ways [metres, default 20]";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            float r = 20f;
            if (args.Length > 0 && float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float a)) r = Mathf.Clamp(a, 2f, 100f);
            var sb = new System.Text.StringBuilder();
            sb.Append(WayGraph.On ? "Way graph on" : "Way graph off (WayGraph setting)");
            sb.Append($": {WayGraph.NodeCount} points, {WayGraph.EdgeCount} ways, {WayGraph.DoorCount} doors listed, {WayGraph.QueueCount} points waiting to look for ways.\n");
            sb.Append($"Since loading: {WayGraph.Planned} trips asked, {WayGraph.Used} planned on it, {WayGraph.NoWay} with no way, {WayGraph.Failed} times stuck on a way; " +
                      $"{WayGraph.Linked} ways found in {WayGraph.LinkTries} tries.\n");
            sb.Append($"Within {r:0} m of you:\n");
            WayGraph.Describe(p.transform.position, r, sb, 15);
            Villager v = Villager.FromHover(p) ?? Villager.Instances.Where(x => x && x.IsValid && Vector3.Distance(x.transform.position, p.transform.position) < 30f)
                .OrderBy(x => Vector3.Distance(x.transform.position, p.transform.position)).FirstOrDefault();
            if (v != null && v.m_mover != null)
                sb.Append($"{v.VName} is {(v.m_mover.OnGraph ? "walking a way from the graph" : "not on a graph way")} (run by {(v.IsRunHere ? "this game" : "another game")}).\n");
            global::Console.instance.Print(sb.ToString());
        }
    }
}
