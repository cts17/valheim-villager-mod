using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.125.0: moving on. A worker kept under 20 happiness for UnhappyLeaveDays days tells you they're thinking of
    /// leaving (only while you're in the game, so it's never a surprise), and why. If nothing is better a day later, they
    /// store everything they carry in the settlement's chests (what doesn't fit goes in a tombstone for you) and leave for
    /// good. Back over 30 happiness, it's forgotten. Off with UnhappyLeave.
    ///
    /// Kept on the villager: vlg_low_since (game seconds it first fell under 20), vlg_warned (when it warned you).
    /// </summary>
    internal static class Leaving
    {
        internal static readonly int K_LowSince = "vlg_low_since".GetStableHashCode();
        internal static readonly int K_Warned = "vlg_warned".GetStableHashCode();
        private const float Low = 20f, Recovered = 30f;

        private static bool On => VillagerConfig.UnhappyLeave == null || VillagerConfig.UnhappyLeave.Value;
        private static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;
        private static float Day => EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? (float)EnvMan.instance.m_dayLengthSec : 1200f;
        private static int Days => Mathf.Clamp(VillagerConfig.UnhappyLeaveDays.Value, 1, 10);

        /// <summary>The worker has warned you and may leave soon (for the panel and hover).</summary>
        public static bool Warned(Villager v) => v.IsValid && v.Zdo.GetFloat(K_Warned, 0f) > 0f;

        /// <summary>Every 10 s on the runner, from Needs.Tick.</summary>
        public static void Tick(Villager v, float happy)
        {
            ZDO z = v.Zdo;
            float since = z.GetFloat(K_LowSince, 0f), warned = z.GetFloat(K_Warned, 0f);
            if (!On || happy >= Recovered)
            {
                if (since > 0f) z.Set(K_LowSince, 0f);
                if (warned > 0f)
                {
                    z.Set(K_Warned, 0f);
                    if (On) Tell(v, $"{v.VName} is happier now and staying", false);
                }
                return;
            }
            if (happy >= Low) return; // between: neither closer to leaving nor over it
            double now = Now;
            if (since <= 0f) { z.Set(K_LowSince, (float)now); return; }
            if (warned <= 0f)
            {
                if (now - since < Days * Day || OwnerHere(v) == null) return;
                z.Set(K_Warned, (float)now);
                string why = Needs.Missing(v);
                Tell(v, $"{v.VName} is thinking of leaving{(why.Length > 0 ? ": no " + why : "")}", true);
                Speech.Say(v, why.Length > 0 ? $"I can't go on like this. No {why}..." : "I can't go on like this...");
                Saga.Note(v.HomePos, $"{v.FullName} spoke of leaving");
                return;
            }
            // 0.125.0: a friend in the settlement keeps them a day longer
            if (now - warned < Day * (Bonds.HasFriendHere(v) ? 2f : 1f) || !v.PackReady || v.InCombat || v.IsDown) return;
            v.LeaveSettlement(Needs.Missing(v));
        }

        private static Player OwnerHere(Villager v)
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == v.OwnerId) return p;
            return null;
        }

        /// <summary>To the owner, wherever they are (the message is sent to their game).</summary>
        internal static void Tell(Villager v, string text, bool tip)
        {
            Player p = Player.m_localPlayer;
            if (p != null && v.IsMine(p))
            {
                p.Message(MessageHud.MessageType.Center, text);
                if (tip) Hugin.Tip(Hugin.Leaving);
            }
            else if (v.m_nview != null) v.m_nview.InvokeRPC(ZNetView.Everybody, "VLG_TellOwner", text);
        }

        internal static void RPC_TellOwner(Villager v, string text)
        {
            Player p = Player.m_localPlayer;
            if (p != null && v.IsMine(p)) p.Message(MessageHud.MessageType.Center, text);
        }
    }

    public partial class Villager
    {
        /// <summary>0.125.0: stores what it carries in the settlement's chests and leaves for good.</summary>
        internal void LeaveSettlement(string why)
        {
            if (!IsRunHere || !PackReady) return;
            try
            {
                m_humanoid.UnequipAllItems();
                Inventory pack = Pack;
                foreach (ItemDrop.ItemData it in pack.GetAllItems()) it.m_equipped = false;
                int stored = 0;
                for (int i = 0; i < 12 && pack.NrOfItems() > 0; i++)
                {
                    Container c = ChestUtil.FindChestWithRoom(Center, Radius, pack, it => true, transform.position);
                    if (c == null) break;
                    int n = ChestUtil.Deposit(c, pack, it => true);
                    if (n <= 0) break;
                    stored += n;
                }
                bool left = pack.NrOfItems() > 0;
                if (left && m_packObj != null) m_packObj.TurnIntoTombstone();
                string line = $"{FullName} left the settlement, unhappy{(why.Length > 0 ? " (no " + why + ")" : "")}";
                Saga.Note(HomePos, line);
                Leaving.Tell(this, line + (left ? ". What didn't fit in the chests is in a tombstone" : ""), false);
                if (VLog.On) VLog.Job(this, "needs", $"left the settlement: stored {stored} items{(left ? ", the rest in a tombstone" : "")}");
                Mood.AddAll(HomePos, Mood.Leaving, $"{VName} left", -4f, 2f, this);
                Bonds.Left(this); // 0.125.0
                ZNetScene.instance.Destroy(gameObject);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: {VName} couldn't leave cleanly: {e}"); }
        }
    }
}
