using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Fighting beside other players.
    ///
    /// - Friends: besides you and your own villagers, other players (not at war with you in PvP) and the villagers they
    ///   hired count as friends. Your companions defend them (after you and your own), their healers pour meads into them,
    ///   their tanks pull enemies off them, and anything latched onto them is pulled off. You and yours always come first.
    /// - Shared targets: each companion or guard in a fight keeps whom it's fighting, and its role, in its saved data (only
    ///   when that changes, and cleared when the fight ends). The game already sends a moving villager's data to the other
    ///   players to show where it is, so this rides along. Then villagers run on different games (yours and a friend's) see
    ///   each other's picks: they spread round an enemy together and leave one that two others are already on.
    /// </summary>
    internal partial class CombatDriver
    {
        private static readonly int K_TgtUser = "vlg_ftgt_u".GetStableHashCode();
        private static readonly int K_TgtId = "vlg_ftgt_i".GetStableHashCode();
        private static readonly int K_TgtRole = "vlg_ftgt_r".GetStableHashCode();

        /// <summary>
        /// After each decision (and when the fight is forgotten), on the game that runs this villager: whom it fights now,
        /// for the other games. Written only when it differs from what the saved data already says.
        /// </summary>
        private void ShareTarget()
        {
            if (!V.IsValid || !V.IsRunHere) return;
            ZDOID id = Target != null ? IdOf(Target) : ZDOID.None;
            long user = id.IsNone() ? 0L : id.UserID;
            int num = id.IsNone() ? 0 : (int)id.ID;
            int role = Target != null ? (int)Role : -1;
            ZDO z = V.Zdo;
            if (z.GetLong(K_TgtUser, 0L) == user && z.GetInt(K_TgtId, 0) == num && z.GetInt(K_TgtRole, -1) == role) return; // nothing new: nothing sent
            z.Set(K_TgtUser, user);
            z.Set(K_TgtId, num);
            z.Set(K_TgtRole, role);
        }

        /// <summary>Another villager's fight, whichever game runs it: whom it's fighting (by id) and its role.</summary>
        private static bool FightOf(Villager o, out ZDOID target, out CombatRole.Role role)
        {
            target = ZDOID.None;
            role = CombatRole.Role.Melee;
            if (o == null || !o.IsValid) return false;
            if (o.IsRunHere)
            {
                if (o.m_combat == null || o.m_combat.Target == null) return false;
                target = IdOf(o.m_combat.Target);
                role = o.m_combat.Role;
                return !target.IsNone();
            }
            ZDO z = o.Zdo;
            long user = z.GetLong(K_TgtUser, 0L);
            int id = z.GetInt(K_TgtId, 0);
            if (user == 0L && id == 0) return false;
            target = new ZDOID(user, (uint)id);
            role = (CombatRole.Role)Mathf.Clamp(z.GetInt(K_TgtRole, 0), 0, CombatRole.Count - 1);
            return true;
        }

        /// <summary>Another villager (run here or on another game) is fighting this enemy; its role in the fight.</summary>
        private static bool FightingIt(Villager o, ZDOID enemy, out CombatRole.Role role)
        {
            role = CombatRole.Role.Melee;
            if (enemy.IsNone()) return false;
            return FightOf(o, out ZDOID t, out role) && t == enemy;
        }

        /// <summary>
        /// Whether o comes before this villager in the order every game agrees on (by saved-data id, not by this game's
        /// object numbers), so two villagers run on different games don't take the same slot round an enemy.
        /// </summary>
        private bool Before(Villager o)
        {
            ZDOID a = o.Zdo.m_uid, b = V.Zdo.m_uid;
            return a.UserID != b.UserID ? a.UserID < b.UserID : a.ID < b.ID;
        }

        // ---------- friends ----------

        /// <summary>
        /// Someone this villager stands up for, after you and your own villagers: another player who isn't at war with this
        /// villager (PvP), or a villager another player hired.
        /// </summary>
        private bool IsFriend(Character c)
        {
            if (c == null || c == V.m_humanoid || c.IsDead()) return false;
            if (c is Player p) return p.GetPlayerID() != V.OwnerId && !SafeEnemy(V.m_humanoid, p);
            Villager o = c.GetComponent<Villager>();
            return o != null && o != V && o.IsValid && o.OwnerId != V.OwnerId && o.OwnerId != 0L && o.CurrentMode != Villager.Mode.Wild;
        }

        private static bool SafeEnemy(Character a, Character b)
        {
            try { return BaseAI.IsEnemy(a, b); }
            catch { return false; }
        }
    }
}
