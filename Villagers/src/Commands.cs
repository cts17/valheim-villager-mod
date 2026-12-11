using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    internal class SpawnVillagerCommand : ConsoleCommand
    {
        public override string Name => "villager_spawn";
        public override string Help => "Spawns wandering villagers in front of you (admin). Usage: villager_spawn [count]";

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

    internal class DebugVillagersCommand : ConsoleCommand
    {
        public override string Name => "villager_debug";
        public override string Help => "Prints what the villagers within 15 m are doing and why, to the console and the log.";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            var near = Villager.Instances.Where(v => v && v.IsValid && Vector3.Distance(v.transform.position, p.transform.position) < 15f).ToList();
            if (near.Count == 0) { global::Console.instance.Print("No villagers within 15 m."); return; }
            foreach (Villager v in near)
            {
                Character target = v.m_ai.GetTargetCreature();
                SettlementBanner banner = v.HasHome ? SettlementBanner.FindAtHome(v.HomePos) : null;
                string line =
                    $"{v.VName}: {v.CurrentMode}, {Villager.JobName(v.Job)}, status '{v.Status}'. " +
                    $"Run by this game: {v.m_nview.IsOwner()}. Home: {(v.HasHome ? v.HomePos.ToString() : "none")}, banner there: {banner != null}. " +
                    $"Fighting: {(target ? target.m_name : "no")}, alerted: {v.m_ai.IsAlerted()}. " +
                    $"Food: {v.m_food.Describe()}, hungry: {v.m_food.IsHungry}. " +
                    $"Pack: {v.Pack.NrOfItems()} stacks, {v.Pack.GetEmptySlots()} free slots, {v.Pack.GetTotalWeight():0} weight.";
                global::Console.instance.Print(line);
                Plugin.Log.LogInfo("[villager_debug] " + line);
            }
        }
    }

    internal class ListVillagersCommand : ConsoleCommand
    {
        public override string Name => "villager_list";
        public override string Help => "Lists the villagers loaded near you.";

        public override void Run(string[] args)
        {
            var list = Villager.Instances.Where(v => v && v.IsValid).ToList();
            if (list.Count == 0) { global::Console.instance.Print("No villagers loaded nearby."); return; }
            foreach (Villager v in list)
            {
                string owner = v.CurrentMode == Villager.Mode.Wild ? "wild" : v.OwnerName;
                global::Console.instance.Print(
                    $"{v.VName}: {v.CurrentMode}, {Villager.JobName(v.Job)}, {owner}, " +
                    $"{v.m_humanoid.GetHealth():0}/{v.m_humanoid.GetMaxHealth():0} hp, food {v.m_food.Describe()}, {v.Status}");
            }
        }
    }
}
