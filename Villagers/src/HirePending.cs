using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Hires paid on your game, waiting for the game that runs the villager to take them on.
    ///
    /// Your game takes the coins or food when you hire, but the hire itself happens on the game that runs the villager
    /// (RPC_Hire), which says no when someone else hired them first or the villager changed hands on the way. Each hire
    /// is watched here: once the villager is yours, the price is noted on them (Wages.HiredRpc); if someone else got
    /// them, or nothing came of it within HireWait seconds, you get the payment back.
    /// </summary>
    internal static class HirePending
    {
        private const float HireWait = 10f;   // still a wanderer after this: the hire was lost on the way
        private const float GiveUpAfter = 60f; // not even loaded any more: stop watching (no refund, it may have worked)

        private sealed class Hire
        {
            public ZDOID Id;
            public long Player;
            public string Name;
            public int Price;
            public string What; // "coins", or the food's prefab
            public float At;
            public bool Joining; // a stranger's offer to join a settlement, whoever its owner is
        }

        private static readonly List<Hire> s_pending = new List<Hire>();

        /// <summary>Your game: the payment for hiring v was just taken.</summary>
        internal static void Add(Villager v, Player p, int price, string what, bool joining = false)
        {
            if (v == null || !v.IsValid || p == null) return;
            s_pending.Add(new Hire { Id = v.Zdo.m_uid, Player = p.GetPlayerID(), Name = v.VName, Price = price, What = what ?? "coins", At = Time.time, Joining = joining });
        }

        /// <summary>Already paid for, and not answered yet: a second press would take the payment twice.</summary>
        internal static bool Has(ZDOID id)
        {
            foreach (Hire h in s_pending) if (h.Id == id) return true;
            return false;
        }

        /// <summary>From Plugin.Update, with your player.</summary>
        internal static void Tick(Player p)
        {
            if (s_pending.Count == 0 || p == null || ZDOMan.instance == null) return;
            for (int i = s_pending.Count - 1; i >= 0; i--)
            {
                Hire h = s_pending[i];
                if (h.Player != p.GetPlayerID()) { s_pending.RemoveAt(i); continue; } // another character since
                float age = Time.time - h.At;
                ZDO z = ZDOMan.instance.GetZDO(h.Id);
                if (z == null)
                {
                    if (age > GiveUpAfter) s_pending.RemoveAt(i);
                    continue;
                }
                long owner = z.GetLong(Villager.K_Owner, 0L);
                bool wild = z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Wild;
                bool mine = h.Joining ? z.GetLong(Petition.K_PaidBy, 0L) == h.Player : owner == h.Player;
                if (mine && !wild)
                {
                    if (h.Joining) { s_pending.RemoveAt(i); continue; } // the price is noted already (JoinAsNewcomer)
                    Villager v = Net.Find<Villager>(h.Id);
                    if (v != null && v.IsValid) v.m_nview.InvokeRPC(Wages.HiredRpc, h.Price, h.What);
                    s_pending.RemoveAt(i);
                    continue;
                }
                bool someoneElse = owner != 0L && !mine && !wild;
                if (!someoneElse && age < HireWait) continue;
                s_pending.RemoveAt(i);
                Refund(p, h, someoneElse);
            }
        }

        private static void Refund(Player p, Hire h, bool someoneElse)
        {
            if (h.Price > 0)
            {
                if (h.What == "coins") TraderMarket.Give(p, "Coins", h.Price);
                else ItemUtil.AddOrDrop(p.GetInventory(), h.What, h.Price, p.transform.position + p.transform.forward);
            }
            string paid = h.What == "coins" ? "coins" : UiKit.ItemName(h.What);
            p.Message(MessageHud.MessageType.Center, someoneElse
                ? $"{h.Name} was hired by someone else just before you. Your {paid} are back"
                : $"{h.Name} didn't join you after all. Your {paid} are back");
        }

        /// <summary>Leaving a world.</summary>
        internal static void ResetWorld() => s_pending.Clear();
    }
}
