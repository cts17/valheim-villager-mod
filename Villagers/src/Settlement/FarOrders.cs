using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The shifts of a villager your game doesn't have loaded: in your party but left somewhere, or at a work camp. Picked on
    /// their settlement's list. Only the server knows where they are, so it passes the change on to the game that runs
    /// them, or writes it into the saved data when nobody does.
    /// </summary>
    internal static class FarOrders
    {
        private const string AskRpc = "VLG_FarSlot", SetRpc = "VLG_FarSlotSet";

        public static void Register()
        {
            ZRoutedRpc.instance.Register<long, long, long, int, int>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<long, long, int, int>(SetRpc, RPC_Set);
        }

        /// <summary>Why this can't be picked for them, or "". 'home' is their settlement's stone.</summary>
        public static string Why(Roster.Entry e, SettlementBanner home, Villager.Slot slot, int job)
        {
            if (job < 0) return "";
            string closed = Villager.JobClosed((Villager.JobType)job, e.Mode == (int)Villager.Mode.Work ? home : null);
            if (closed.Length > 0) return closed;
            if (slot == Villager.Slot.Evening) return Villager.RefusesEvening(job, e.Shifts.Day, Villager.Having(e.Traits));
            return slot == Villager.Slot.Night ? Villager.RefusesNight(Villager.Having(e.Traits)) : "";
        }

        /// <summary>Sets a shift (-1: the evening off, or in bed at night). Says why not.</summary>
        public static bool RequestSlot(Player p, Roster.Entry e, SettlementBanner home, Villager.Slot slot, int job)
        {
            if (p == null || e == null || ZRoutedRpc.instance == null || e.Id.IsNone()) return false;
            string why = Why(e, home, slot, job);
            if (why.Length > 0) { p.Message(MessageHud.MessageType.Center, $"{e.Name} can't take that\n{why}"); return false; }
            if (job == (int)Villager.JobType.Trader && !e.Shifts.Holds(job))
            {
                string full = Villager.NoTraderRoom(home, null);
                if (full.Length > 0) { p.Message(MessageHud.MessageType.Center, full); return false; }
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, p.GetPlayerID(), e.Id.UserID, (long)e.Id.ID, (int)slot, job);
            Roster.AskSoon(1.5f); // time for the change to come back from the game that runs them
            return true;
        }

        private static void RPC_Ask(long sender, long playerId, long user, long uid, int slot, int job)
        {
            if (!Net.IsServer || ZDOMan.instance == null || !Net.SentBy(sender, playerId)) return; // only you set your own
            ZDO z = ZDOMan.instance.GetZDO(new ZDOID(user, (uint)uid));
            if (z == null || !z.IsValid() || z.GetPrefab() != VillagerPrefab.PrefabName.GetStableHashCode()
                || z.GetLong(Villager.K_Owner, 0L) != playerId || z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Wild) return;
            if (Net.RunsThere(z)) ZRoutedRpc.instance.InvokeRoutedRPC(z.GetOwner(), SetRpc, user, uid, slot, job);
            else Set(z.m_uid, slot, job);
        }

        private static void RPC_Set(long sender, long user, long uid, int slot, int job)
        {
            if (sender == Net.ServerUid) Set(new ZDOID(user, (uint)uid), slot, job);
        }

        private static void Set(ZDOID id, int slot, int job)
        {
            Villager v = Net.Find<Villager>(id);
            if (v != null && v.IsValid)
            {
                if (!v.IsRunHere) v.m_nview.ClaimOwnership(); // loaded here, and nobody runs it
                v.SetSlotHere((Villager.Slot)slot, job);
            }
            else Villager.SetSlotUnloaded(ZDOMan.instance?.GetZDO(id), (Villager.Slot)slot, job);
        }
    }
}
