using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Someone who lives in another mod's village (see Residents): an unhired villager with a saved mark. Taken on by a player,
    /// the mark goes and they're like any other hired villager.
    /// </summary>
    public partial class Villager
    {
        internal static readonly int K_ResidentName = "vlg_res_name".GetStableHashCode(); // for the first-time setup

        private string m_villageC = ""; // read with owner and mode (Fresh)

        /// <summary>Lives in another mod's village: not to be hired or sent away.</summary>
        internal bool IsResident { get { if (!IsValid) return false; Fresh(); return m_modeC == Mode.Wild && m_villageC.Length > 0; } }

        internal int ResidentRole => IsResident ? Zdo.GetInt(Residents.K_Role, 0) : 0;
        internal Vector3 ResidentHome => Zdo.GetVec3(Residents.K_Home, transform.position);
        internal float ResidentRange => Mathf.Clamp(Zdo.GetFloat(Residents.K_Range, 6f), 1f, 30f);

        /// <summary>A village's guard fights as a hired villager does, not with the game's simple AI.</summary>
        internal bool ResidentGuard => IsResident && ResidentRole == Residents.Guard;

        /// <summary>Unhired, but fights with our own combat: a wanderer with a bow or staff, a village's guard.</summary>
        internal bool FightsFully => WildShooter || ResidentGuard;

        /// <summary>Their village offers them to whoever comes for them.</summary>
        internal bool ResidentOffered => IsResident && Zdo.GetInt(Residents.K_Offer, 0) > 0;
        internal int ResidentCost => ResidentRules.Cost(Zdo.GetInt(Residents.K_Offer, 0));

        /// <summary>From the first-time setup: their own name, and something to guard with.</summary>
        private void SettleResident(BiomeHire b)
        {
            string name = Zdo.GetString(K_ResidentName, "");
            if (name.Length > 0) Zdo.Set(K_Name, name);
            if (Zdo.GetInt(Residents.K_Role, 0) != Residents.Guard || Pack.GetAllItems().Any(it => it.IsWeapon())) return;
            ItemUtil.Add(Pack, b.Weapons.Count > 0 ? b.Weapons[Random.Range(0, b.Weapons.Count)] : "Club", 1);
        }

        /// <summary>E on a resident. The mod whose village it is comes first.</summary>
        private bool TalkToResident(Player p)
        {
            if (HirePending.Has(Zdo.m_uid)) { p.Message(MessageHud.MessageType.Center, $"{VName} is just joining you"); return true; }
            if (ResidentOffered) return ResidentWindow.Open(this, p);
            if (Residents.RaiseTalk(this, p)) return true;
            if (ResidentRole == Residents.Trader) { TraderShop.Open(this, p); return true; }
            p.Message(MessageHud.MessageType.Center, $"{VName} lives here");
            return true;
        }

        /// <summary>From their window: the coins, then the hire, as with a wanderer.</summary>
        internal void TakeOnResident(Player p)
        {
            if (p == null || !ResidentOffered || IsDown || HirePending.Has(Zdo.m_uid)) return;
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"Party full ({VillagerConfig.MaxFollowers.Value})");
                return;
            }
            int cost = ResidentCost;
            Inventory inv = p.GetInventory();
            if (cost > 0)
            {
                if (inv.CountItems("$item_coins") < cost) { p.Message(MessageHud.MessageType.Center, $"Costs {cost}"); return; }
                inv.RemoveItem("$item_coins", cost);
            }
            HirePending.Add(this, p, cost, "coins"); // before the call: it's answered at once when they run here
            Hire(p);
        }

        /// <summary>Hired: no resident any more, and their village hears of it. On the game that runs them.</summary>
        private void LeaveVillage(long playerId, string playerName)
        {
            string village = Zdo.GetString(Residents.K_Village, ""), slot = Zdo.GetString(Residents.K_Slot, "");
            if (village.Length == 0) return;
            Zdo.Set(Residents.K_Village, "");
            Zdo.Set(Residents.K_Slot, "");
            Zdo.Set(Residents.K_Role, 0);
            Zdo.Set(Residents.K_Goods, "");
            Zdo.Set(Residents.K_Offer, 0);
            Zdo.Set(Residents.K_Lead, 0L);
            Residents.RaiseJoined(village, slot, playerId, playerName);
        }

        private void RPC_ResidentKeep(long sender, ZPackage pkg)
        {
            if (!m_nview.IsOwner() || !IsResident) return;
            if (pkg.ReadString() != Zdo.GetString(Residents.K_Village, "")) return;
            Vector3 home = pkg.ReadVector3();
            Zdo.Set(Residents.K_Home, home);
            Zdo.Set(Residents.K_Range, pkg.ReadSingle());
            Zdo.Set(Residents.K_Goods, pkg.ReadString());
            Zdo.Set(Residents.K_Offer, pkg.ReadInt());
            ApplyModeToAI();
        }

        private void RPC_ResidentLead(long sender, long player)
        {
            if (!m_nview.IsOwner() || !IsResident) return;
            Zdo.Set(Residents.K_Lead, player);
            ApplyModeToAI();
        }

        /// <summary>Whom a resident walks with, when that player is near enough to be loaded here.</summary>
        private Player ResidentLeader()
        {
            long id = Zdo.GetLong(Residents.K_Lead, 0L);
            if (id == 0L) return null;
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == id) return p.IsDead() ? null : p;
            return null;
        }

        /// <summary>Where the game's AI takes a resident: after whoever leads them, else to wait there, else round their home.</summary>
        private void ApplyResidentToAI()
        {
            Player leader = ResidentLeader();
            m_ai.SetFollowTarget(leader ? leader.gameObject : null);
            if (leader) { m_ai.ResetPatrolPoint(); return; }
            bool waits = Zdo.GetLong(Residents.K_Lead, 0L) != 0L;
            m_ai.SetPatrolPoint(waits ? transform.position : ResidentHome);
            m_ai.m_randomMoveRange = waits ? 2f : ResidentRange;
        }

        private float m_residentAt;

        /// <summary>
        /// Once a minute, from the slow tick: their village sees to their gear and food, which nobody else would. Not in a
        /// fight.
        /// </summary>
        private void ResidentTick()
        {
            if (IsResident && Zdo.GetLong(Residents.K_Lead, 0L) != 0L)
            {
                Player leader = ResidentLeader(); // came back, went off, or a new body after a death
                if (m_ai.GetFollowTarget() != (leader ? leader.gameObject : null)) ApplyModeToAI();
            }
            if (Time.time < m_residentAt || !IsResident || InCombat || IsDown) return;
            m_residentAt = Time.time + 60f;
            bool food = false;
            foreach (ItemDrop.ItemData it in Pack.GetAllItems())
            {
                if (it.m_shared.m_useDurability) it.m_durability = it.GetMaxDurability();
                food |= ItemUtil.IsFood(it);
            }
            if (!food)
                foreach (KeyValuePair<string, int> kv in HiringConfig.Current.Tier(BiomeTier).Food) ItemUtil.Add(Pack, kv.Key, kv.Value);
        }

        /// <summary>Too far from their village to go after (the guards' own combat; the game's AI has its own chase limit).</summary>
        internal bool PastVillage(Vector3 at) =>
            IsResident && (at - ResidentHome).sqrMagnitude > Mathf.Pow(ResidentRules.FightRange(ResidentRange, ResidentGuard), 2f);
    }
}
