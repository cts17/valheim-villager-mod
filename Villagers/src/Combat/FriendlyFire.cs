namespace Villagers
{
    /// <summary>
    /// No damage between friends: players, villagers and tamed animals don't hurt villagers, and villagers don't hurt
    /// players, tamed animals or each other. The game leaves this to each attack, and many (most of Epic Loot's, such as
    /// the fire behind a player with Trailblazer) spare only players and tamed animals, which villagers aren't.
    /// The whole hit is dropped, so nothing burns, poisons, staggers or pushes them either. Hits that do no damage pass
    /// (a shield from a staff comes as one), as do hits from nobody: falls, campfires, a herder's butchering.
    /// Between players it's still the game's own PvP switch, and players can still hit their tamed animals.
    /// </summary>
    internal static class FriendlyFire
    {
        /// <summary>From DamagePath and KnockOut: true = this hit is a friend's, drop it.</summary>
        internal static bool Stops(Character target, HitData hit)
        {
            if (target == null || hit == null) return false;
            Character by = hit.GetAttacker();
            if (by == null || by == target) return false;
            if (IsVillager(target)) { if (!(by is Player) && !by.IsTamed() && !IsVillager(by)) return false; }
            else if (!(target is Player) && !target.IsTamed() || !IsVillager(by)) return false;
            return hit.m_damage.GetTotalDamage() > 0f;
        }

        private static bool IsVillager(Character c) => !(c is Player) && c.GetComponent<Villager>() != null;
    }
}
