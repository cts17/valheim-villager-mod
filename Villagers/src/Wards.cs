using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.42.0: other players' wards. A player can't open a chest, use a station or open a door inside someone else's
    /// active ward unless that ward lists them, and villagers now follow the same rule: they leave those chests, stations
    /// and doors alone. Whose permission counts is the villager's owner (for settlement lists, the banner's builder).
    /// Trees, rocks and drops inside a ward are not touched by this, as for a player.
    /// Unchecked without the game: PrivateArea.m_allAreas, IsEnabled, IsInside(point, radius), m_piece and the private
    /// IsPermitted(playerID), all read through the publicized assembly.
    /// </summary>
    internal static class Wards
    {
        /// <summary>True when an active ward that isn't this player's, and doesn't list them, covers the point.</summary>
        internal static bool Blocks(Vector3 pos, long playerId)
        {
            if (!VillagerConfig.RespectWards.Value || playerId == 0L) return false;
            List<PrivateArea> all = PrivateArea.m_allAreas;
            if (all == null) return false;
            foreach (PrivateArea a in all)
            {
                if (a == null || !a.IsEnabled() || !a.IsInside(pos, 0f)) continue;
                long creator = a.m_piece != null ? a.m_piece.GetCreator() : 0L;
                if (creator == playerId) continue;
                bool permitted;
                try { permitted = a.IsPermitted(playerId); }
                catch { permitted = false; }
                if (!permitted) return true;
            }
            return false;
        }

        /// <summary>Whose ward permission a settlement goes by: the builder of the banner at its center, or 0 (no check).</summary>
        internal static long SettlementOwner(List<Piece> pieces, Vector3 center)
        {
            foreach (Piece p in pieces)
            {
                if (p == null || (p.transform.position - center).sqrMagnitude > 2.25f) continue; // 0.109.2: distance first, it's cheap
                if (p.GetComponent<SettlementBanner>() == null) continue;
                return p.GetCreator();
            }
            return 0L;
        }
    }
}
