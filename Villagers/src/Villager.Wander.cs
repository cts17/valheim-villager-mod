using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Telling a wanderer to leave, from the wheel (the wheel key while looking at them). They walk away from whoever is
    /// near and are gone once no player is within 40 m, the way the game's own creatures leave; one that can't get away
    /// (walled in, or followed) is gone after LeaveWithin seconds. Until then they can still be hired, which keeps them.
    /// It's saved on them, so another game that takes them over carries on.
    /// </summary>
    public partial class Villager
    {
        internal const string LeaveRpc = "VLG_WandererLeave";
        private static readonly int K_Leaving = "vlg_wild_leaving".GetStableHashCode();
        private const float LeaveWithin = 90f;
        private float m_leavingFor; // seconds walking off, on the game that runs them

        internal bool IsLeaving => IsValid && CurrentMode == Mode.Wild && Zdo.GetBool(K_Leaving, false);

        /// <summary>A wanderer the wheel has a page for (not one asking to join a settlement: E and Shift+E answer them).</summary>
        internal bool OnWandererPage => IsValid && CurrentMode == Mode.Wild && !Petition.Asking(this);

        /// <summary>From the wheel: hired as with E.</summary>
        internal void HireFromWheel(Player p)
        {
            if (p == null || !OnWandererPage || IsDown) return;
            TryHireWithCoins(p);
        }

        /// <summary>From the wheel, on your game. Anyone may send a wanderer away.</summary>
        internal void AskToLeave(Player p)
        {
            if (p == null || !OnWandererPage) return;
            if (IsDown) { p.Message(MessageHud.MessageType.Center, $"{VName} is knocked out. Help them up first"); return; }
            if (HirePending.Has(Zdo.m_uid)) { p.Message(MessageHud.MessageType.Center, $"{VName} is just joining you"); return; }
            if (IsLeaving) { p.Message(MessageHud.MessageType.Center, $"{VName} is already leaving"); return; }
            m_nview.InvokeRPC(LeaveRpc);
            p.Message(MessageHud.MessageType.Center, $"You send {VName} on their way");
        }

        private void RPC_WandererLeave(long sender)
        {
            if (!m_nview.IsOwner() || !OnWandererPage || IsDown || IsLeaving) return;
            Speech.Say(this, "As you wish. Safe travels.");
            StartLeaving();
        }

        /// <summary>On the game that runs them.</summary>
        internal void StartLeaving()
        {
            m_leavingFor = 0f;
            Zdo.Set(K_Leaving, true);
        }

        /// <summary>Hired after all (from RPC_Hire).</summary>
        private void StayAfterAll()
        {
            m_leavingFor = 0f;
            if (Zdo.GetBool(K_Leaving, false)) Zdo.Set(K_Leaving, false);
        }

        /// <summary>From the orders layer (fights and being knocked out come first). True while walking off.</summary>
        internal bool LeaveTick(float dt)
        {
            if (!IsLeaving) return false;
            m_leavingFor += dt;
            if (m_leavingFor >= LeaveWithin) { m_nview.Destroy(); return true; }
            m_ai.MoveAwayAndDespawn(dt, false);
            m_mover.VanillaDoors(dt); // the game's own walking: open doors on the way
            return true;
        }
    }
}
