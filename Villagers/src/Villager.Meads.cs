using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A healer (the combat role) out of healing meads tells you, once per run out: the moment the last one is poured or
    /// drunk, or when a fight starts and it has none. On Auto only the first of these: a support staff makes a healer
    /// there, and it may never have been given a mead.
    /// </summary>
    public partial class Villager
    {
        private bool m_toldNoMeads;

        private bool HasHealingMead => CombatRole.HealingMeads(Pack.GetAllItems()).Any();

        /// <summary>A healing mead just left the pack, poured or drunk. Without one a healer plays Melee, so this goes by the role you chose.</summary>
        internal void NoteMeadUsed()
        {
            if (CombatRole.Chosen(this) != CombatRole.Role.Healer) return;
            m_toldNoMeads = false; // it had one until now
            if (PackReady && !HasHealingMead) TellNoMeads();
        }

        /// <summary>From the combat code, with an enemy: a healer that came without any.</summary>
        internal void NoteMeadsInFight()
        {
            if (!PackReady || CombatRole.Chosen(this) != CombatRole.Role.Healer) return;
            if (HasHealingMead) { m_toldNoMeads = false; return; }
            if (!m_toldNoMeads && !CombatRole.IsAuto(this)) TellNoMeads();
        }

        private void TellNoMeads()
        {
            m_toldNoMeads = true;
            string text = $"{VName} is out of healing meads!";
            // with a support staff it goes on as a healer; otherwise it's a melee fighter till it gets more
            if (m_combat != null && m_combat.Target != null && CombatRole.Effective(this) != CombatRole.Role.Healer)
                text += $" Fighting with {MeleeInPack()}";
            TellOwnerNear(text);
        }

        /// <summary>The melee weapon it would fight with, for a message.</summary>
        private string MeleeInPack()
        {
            ItemDrop.ItemData melee = PackReady ? CombatRole.BestMelee(Pack.GetAllItems()) : null;
            return melee != null ? Loc.Of(melee.m_shared.m_name) : "their fists";
        }

        /// <summary>In the middle of your screen when you're within 80 m, also when another game runs the villager.</summary>
        private void TellOwnerNear(string text)
        {
            if (Players.TryFind(OwnerId, out Vector3 at) && Vector3.Distance(at, transform.position) < 80f) Net.Tell(OwnerId, text, true);
        }
    }
}
