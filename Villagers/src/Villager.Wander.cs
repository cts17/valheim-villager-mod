using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Telling a wanderer to leave, from their panel (E on them). They walk away from whoever is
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

        /// <summary>Not hired: E opens their panel (WandererWindow).</summary>
        internal bool IsWanderer => IsValid && CurrentMode == Mode.Wild;

        private float m_shooterAt = -1f;
        private bool m_shooter;

        /// <summary>Not hired, and carries a bow with arrows or a staff (looked at every 3 s).</summary>
        internal bool WildShooter
        {
            get
            {
                if (CurrentMode != Mode.Wild) return false;
                if (Time.time < m_shooterAt) return m_shooter;
                m_shooterAt = Time.time + 3f;
                CombatRole.Role r = CombatRole.Effective(this);
                m_shooter = r == CombatRole.Role.Archer || r == CombatRole.Role.Mage || r == CombatRole.Role.Healer;
                return m_shooter;
            }
        }

        /// <summary>From their panel, for coins.</summary>
        internal void HireFromPanel(Player p)
        {
            if (p == null || !IsWanderer || IsDown || Petition.Offers(this)) return;
            TryHireWithCoins(p);
        }

        /// <summary>From their panel, for food (hire_with_food).</summary>
        internal void HireWithFoodFromPanel(Player p)
        {
            if (p == null || !IsWanderer || IsDown || Petition.Offers(this) || !HiringConfig.Current.HireWithFood) return;
            ItemDrop.ItemData food = FoodToHire(p);
            if (food != null) TryHireWithFood(p, food);
        }

        /// <summary>The plainest food this player carries enough of to hire them with, or null.</summary>
        internal ItemDrop.ItemData FoodToHire(Player p)
        {
            Inventory inv = p.GetInventory();
            ItemDrop.ItemData best = null;
            foreach (ItemDrop.ItemData it in inv.GetAllItems())
            {
                if (!ItemUtil.IsFood(it) || (best != null && it.m_shared.m_food >= best.m_shared.m_food)) continue;
                int n = 0;
                foreach (ItemDrop.ItemData same in ItemUtil.SameLoose(inv, it)) n += same.m_stack;
                if (n >= VillagerConfig.HireFoodAmount.Value) best = it;
            }
            return best;
        }

        /// <summary>From their panel, on your game. Anyone may send a wanderer away; a settlement's visitor is up to its people.</summary>
        internal void AskToLeave(Player p)
        {
            if (p == null || !IsWanderer) return;
            if (IsDown) { p.Message(MessageHud.MessageType.Center, $"{VName} is knocked out. Help them up first"); return; }
            if (HirePending.Has(Zdo.m_uid)) { p.Message(MessageHud.MessageType.Center, $"{VName} is just joining you"); return; }
            if (IsLeaving) { p.Message(MessageHud.MessageType.Center, $"{VName} is already leaving"); return; }
            if (Petition.Visiting(this) && !Petition.MayAnswer(this, p)) { p.Message(MessageHud.MessageType.Center, $"{VName} is visiting {Petition.OwnerName(this)}'s settlement"); return; }
            m_nview.InvokeRPC(LeaveRpc);
            p.Message(MessageHud.MessageType.Center, $"You send {VName} on their way");
        }

        private void RPC_WandererLeave(long sender)
        {
            if (!m_nview.IsOwner() || !IsWanderer || IsDown || IsLeaving) return;
            Speech.Say(this, Petition.Offers(this) ? "Fair enough. I'll try my luck elsewhere." : "As you wish. Safe travels.");
            StartLeaving();
        }

        /// <summary>On the game that runs them.</summary>
        internal void StartLeaving()
        {
            Petition.Forget(this); // no longer a settlement's visitor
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
