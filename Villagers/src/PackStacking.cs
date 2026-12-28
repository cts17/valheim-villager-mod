using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Your things go on top of what a villager already carries: with the Stack button in their window, or for every
    /// companion near you with AzuAutoStore's store key (Compat/AutoStore).
    ///
    /// Another game may be running the villager. Its pack is then asked for the way the game itself asks for a chest to
    /// stack into, and nothing leaves your inventory until the pack is ours: what goes in before that isn't saved.
    /// </summary>
    internal static class PackStacking
    {
        private const float GiveUp = 3f;

        private sealed class Asked { public VillagerPack Pack; public string Name; public float Until; public bool Granted; }
        private static readonly List<Asked> s_asked = new List<Asked>();
        private static readonly List<ItemDrop.ItemData> s_mine = new List<ItemDrop.ItemData>();

        public static void ResetWorld() => s_asked.Clear();

        /// <summary>The Stack button: into the pack you have open.</summary>
        public static void IntoOpen(Villager v)
        {
            Player p = Player.m_localPlayer;
            VillagerPack pack = v != null ? v.PackObject : null;
            if (p == null || p.IsTeleporting() || pack == null || !pack.OwnedHere) return;
            InventoryGui.instance?.SetupDragItem(null, null, 1);
            int n = Stack(p, pack);
            p.Message(MessageHud.MessageType.Center, n > 0 ? $"{v.VName} takes {Things(n)}" : "Nothing to stack");
        }

        /// <summary>The store key: into the packs of your companions near you, the nearest first.</summary>
        public static void IntoCompanions(Player p, float range)
        {
            if (p == null || p.IsTeleporting()) return;
            Vector3 at = p.transform.position;
            var near = new List<Villager>();
            foreach (Villager v in Villager.Instances)
                if (v != null && v.IsMine(p) && v.CurrentMode == Villager.Mode.Follow && !v.IsDown && v.PackLoaded
                    && Vector3.Distance(at, v.transform.position) <= range) near.Add(v);
            near.Sort((a, b) => Vector3.Distance(at, a.transform.position).CompareTo(Vector3.Distance(at, b.transform.position)));
            foreach (Villager v in near)
            {
                VillagerPack pack = v.PackObject;
                if (pack.IsOpen) continue; // someone is looking in it
                if (pack.OwnedHere) { Tell(p, v.VName, Stack(p, pack)); continue; }
                if (!WantsAny(p, pack) || s_asked.Exists(a => a.Pack == pack)) continue;
                s_asked.Add(new Asked { Pack = pack, Name = v.VName, Until = Time.time + GiveUp });
                pack.Container.StackAll();
            }
        }

        /// <summary>From Plugin.Update: packs asked for that are ours now.</summary>
        public static void Tick(Player p)
        {
            for (int i = s_asked.Count - 1; i >= 0; i--)
            {
                Asked a = s_asked[i];
                bool gone = a.Pack == null || !a.Pack.IsValid || Time.time > a.Until;
                if (!gone && !(a.Granted && a.Pack.OwnedHere)) continue;
                s_asked.RemoveAt(i);
                if (gone || a.Pack.IsOpen || p.IsTeleporting() || p.IsDead()) continue;
                a.Pack.Container.Load(); // what they picked up or used a moment ago
                Tell(p, a.Name, Stack(p, a.Pack));
            }
        }

        private static string Things(int n) => n == 1 ? "1 item" : n + " items";

        private static void Tell(Player p, string name, int n)
        {
            if (n > 0) p.Message(MessageHud.MessageType.TopLeft, $"{name} takes {Things(n)}");
        }

        private static int Count(Inventory inv, string name)
        {
            int n = 0;
            foreach (ItemDrop.ItemData it in inv.GetAllItems()) if (it.m_shared.m_name == name) n += it.m_stack;
            return n;
        }

        private static bool Goes(Player p, ItemDrop.ItemData it, Inventory theirs) =>
            PackRules.Stacks(it.m_shared.m_maxStackSize, it.m_shared.m_questItem, it.m_equipped || p.IsItemEquiped(it), theirs.ContainsItemByName(it.m_shared.m_name))
            && !AutoStore.Keeps(it);

        private static bool WantsAny(Player p, VillagerPack pack)
        {
            foreach (ItemDrop.ItemData it in p.GetInventory().GetAllItems()) if (Goes(p, it, pack.Inventory)) return true;
            return false;
        }

        private static int Stack(Player p, VillagerPack pack)
        {
            Inventory mine = p.GetInventory(), theirs = pack.Inventory;
            float limit = GearSlots.CarryLimit(theirs);
            int all = 0;
            s_mine.Clear();
            s_mine.AddRange(mine.GetAllItems());
            foreach (ItemDrop.ItemData it in s_mine)
            {
                if (!Goes(p, it, theirs)) continue;
                int n = PackRules.Takes(it.m_stack, GearSlots.Room(theirs, it), limit - theirs.GetTotalWeight(), it.GetNonStackedWeight());
                if (n <= 0) continue;
                string name = it.m_shared.m_name;
                ItemDrop.ItemData part = it.Clone();
                part.m_stack = n;
                int before = Count(theirs, name);
                theirs.AddItem(part);
                int went = Mathf.Min(n, Count(theirs, name) - before); // counted, in case only some of it fitted
                if (went <= 0) continue;
                mine.RemoveItem(it, went);
                all += went;
            }
            s_mine.Clear();
            return all;
        }

        /// <summary>The answer to our request: the stacking itself waits until the pack is ours.</summary>
        [HarmonyPatch(typeof(Container), "RPC_StackResponse")]
        internal static class Response_Patch
        {
            private static bool Prefix(Container __instance, bool __1)
            {
                Asked a = s_asked.Count == 0 ? null : s_asked.Find(x => x.Pack != null && x.Pack.Container == __instance);
                if (a == null) return true;
                if (__1) a.Granted = true;
                else s_asked.Remove(a);
                return false;
            }
        }
    }
}
