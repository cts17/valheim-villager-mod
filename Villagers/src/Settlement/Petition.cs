using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A stranger visiting a settlement. They wait by its stone for up to two days, a wanderer like any other: hired at the
    /// full price, with an errand to lower it. While the inn (the Tavern) has a free bed for them, and a cook with food to
    /// serve, they offer to join instead, for a third of the hiring price (JoinRules.Cost). The bed is kept for them
    /// meanwhile. The settlement's owner, or anyone the ward there lets in, answers in their panel (WandererWindow).
    /// </summary>
    internal static class Petition
    {
        private static readonly int K_Home = "vlg_pet_home".GetStableHashCode();
        private static readonly int K_Owner = "vlg_pet_owner".GetStableHashCode();
        private static readonly int K_OwnerName = "vlg_pet_ownername".GetStableHashCode();
        private static readonly int K_Job = "vlg_pet_job".GetStableHashCode();
        private static readonly int K_Day = "vlg_pet_day".GetStableHashCode();
        private static readonly int K_Offer = "vlg_pet_offer".GetStableHashCode();  // they offer to join
        private static readonly int K_Lacks = "vlg_pet_lacks".GetStableHashCode();  // else what's missing (JoinRules.Lacks)
        private static readonly int K_Told = "vlg_pet_told".GetStableHashCode();    // the owner has heard of the offer
        internal static readonly int K_PaidBy = "vlg_pet_paidby".GetStableHashCode(); // the player whose coins they joined for
        public const string Rpc = "VLG_PetitionPaid";
        public const int WaitDays = 2;

        /// <summary>At a settlement's stone, not hired and not joined yet.</summary>
        public static bool Visiting(Villager v) => v != null && v.IsValid && v.CurrentMode == Villager.Mode.Wild && v.Zdo.GetLong(K_Owner, 0L) != 0L;
        /// <summary>Visiting, and offering to join.</summary>
        public static bool Offers(Villager v) => Visiting(v) && v.Zdo.GetBool(K_Offer, false);
        public static Vector3 Home(Villager v) => v.Zdo.GetVec3(K_Home, Vector3.zero);
        public static string OwnerName(Villager v) => v.Zdo.GetString(K_OwnerName, "someone");
        public static Villager.JobType Job(Villager v) => (Villager.JobType)v.Zdo.GetInt(K_Job, 0);
        public static int Cost(Villager v) => JoinRules.Cost(HiringConfig.Current.Tier(v.BiomeTier).Cost);

        /// <summary>Where they wait: a few metres from the stone.</summary>
        public static Vector3 WaitSpot(Villager v)
        {
            Vector3 h = Home(v);
            Vector3 d = v.transform.position - h; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
            return h + d.normalized * 4f;
        }

        /// <summary>On the stranger's own game, once they're set up.</summary>
        public static void Start(Villager v, long owner, string ownerName, Vector3 home, Villager.JobType job)
        {
            ZDO z = v.Zdo;
            z.Set(K_Home, home);
            z.Set(K_Owner, owner);
            z.Set(K_OwnerName, ownerName ?? "");
            z.Set(K_Job, (int)job);
            z.Set(K_Day, EnvMan.instance != null ? EnvMan.instance.GetDay() : 0);
            v.ApplyModeToAI();
            Look(v);
            if (Offers(v)) return; // Look has told the owner
            Speech.Say(v, "Quite a place you have here. I'll rest my feet a while.");
            Net.Tell(owner, $"Wanderer at your stone: {v.VName}");
        }

        /// <summary>No longer a visitor, on the game that runs them: hired, sent off, moved on, or joined (who keeps the bed).</summary>
        internal static void Forget(Villager v, bool keepBed = false)
        {
            if (!Visiting(v)) return;
            ZDO z = v.Zdo;
            z.Set(K_Owner, 0L);
            z.Set(K_Home, Vector3.zero);
            z.Set(K_Offer, false);
            if (!keepBed) Houses.ClearHome(v);
            v.ApplyModeToAI();
        }

        public static bool MayAnswer(Villager v, Player p) =>
            p != null && (p.GetPlayerID() == v.Zdo.GetLong(K_Owner, 0L) || PrivateArea.CheckAccess(Home(v), 0f, false, false));

        // ---------- the offer ----------

        /// <summary>From their panel, on your game: pays, and they move in (or the coins come back, see HirePending).</summary>
        public static void Accept(Villager v, Player p)
        {
            if (p == null || !Offers(v) || v.IsDown || HirePending.Has(v.Zdo.m_uid)) return;
            if (!MayAnswer(v, p))
            {
                p.Message(MessageHud.MessageType.Center, $"{v.VName} asks {OwnerName(v)} to join");
                return;
            }
            int cost = Cost(v);
            Inventory inv = p.GetInventory();
            if (inv.CountItems("$item_coins") < cost)
            {
                p.Message(MessageHud.MessageType.Center, $"{v.VName} asks {cost} coins to join");
                return;
            }
            inv.RemoveItem("$item_coins", cost);
            HirePending.Add(v, p, cost, "coins", true); // before the call: it's answered at once when they run here
            v.m_nview.InvokeRPC(Rpc, p.GetPlayerID(), cost);
            p.Message(MessageHud.MessageType.Center, $"{v.VName} moves into {(SettlementBanner.FindCovering(v.transform.position)?.NameOr("the settlement") ?? "the settlement")}");
        }

        public static void RPC_Accept(Villager v, long payer, int paid)
        {
            if (!v.m_nview.IsOwner() || !Offers(v) || v.IsDown) return;
            Vector3 home = Home(v);
            long owner = v.Zdo.GetLong(K_Owner, 0L);
            string ownerName = OwnerName(v);
            Villager.JobType job = Job(v);
            Forget(v, true);
            v.Zdo.Set(K_PaidBy, payer);
            v.JoinAsNewcomer(owner, ownerName, home, job, paid);
            Newcomers.Arrived++;
            Speech.Say(v, "Thank you. I won't let you down.");
            Saga.Note(home, $"{v.VName} moved in, a stranger looking for a home");
        }

        /// <summary>Every 10 s on each game, for the visitors it runs: the inn looked at again, and two days are long enough.</summary>
        public static void Tick()
        {
            if (EnvMan.instance == null) return;
            int day = EnvMan.instance.GetDay();
            foreach (Villager v in Villager.Instances.ToArray())
            {
                if (!v || !v.IsRunHere || !Visiting(v) || v.IsDown) continue;
                if (day - v.Zdo.GetInt(K_Day, day) < WaitDays) { Look(v); continue; }
                Speech.Say(v, Offers(v) ? "No answer, then. I'll move on." : "Time I was on my way.");
                v.StartLeaving();
            }
        }

        /// <summary>Whether the inn would have them now. An offer is only taken back after two looks in a row say no.</summary>
        private static void Look(Villager v)
        {
            if (!Kept.Ready) return; // who has which bed isn't known yet
            Vector3 home = Home(v);
            JoinRules.Lacks lacks = Newcomers.InnLacks(v, home, out Bed bed);
            ZDO z = v.Zdo;
            if (lacks == JoinRules.Lacks.Nothing)
            {
                v.m_innMisses = 0;
                if (Houses.BedId(v) != Houses.IdOf(bed)) Houses.Keep(v, bed);
                if (z.GetBool(K_Offer, false)) return;
                z.Set(K_Offer, true);
                Speech.Say(v, "A bed at the inn, a cook who knows their trade... Mind if I stay?");
                if (z.GetBool(K_Told, false)) return;
                z.Set(K_Told, true);
                Net.Tell(z.GetLong(K_Owner, 0L), $"{v.VName} offers to join ({Cost(v)} coins)");
                return;
            }
            if (z.GetBool(K_Offer, false))
            {
                if (!Net.AreaLoaded(home, SettlementBanner.RangeAt(home)) || ++v.m_innMisses < 2) return;
                z.Set(K_Offer, false);
            }
            v.m_innMisses = 0;
            z.Set(K_Lacks, (int)lacks);
            if (!Houses.BedId(v).IsNone()) Houses.ClearHome(v);
        }

        /// <summary>"They'd join for 150 coins if the inn had a free bed", for their panel. Empty when they aren't visiting.</summary>
        public static string WouldJoinIf(Villager v)
        {
            if (!Visiting(v) || Offers(v)) return "";
            string s;
            switch ((JoinRules.Lacks)v.Zdo.GetInt(K_Lacks, 0))
            {
                case JoinRules.Lacks.Room: s = "the settlement had room for one more"; break;
                case JoinRules.Lacks.Inn: s = "there were a Tavern here to stay at"; break;
                case JoinRules.Lacks.Bed: s = "the inn had a free bed"; break;
                case JoinRules.Lacks.Cook: s = "a cook worked here"; break;
                case JoinRules.Lacks.Food: s = $"the cook had {VillagerConfig.NewcomerMeals.Value} meals ready at the inn"; break;
                default: return "";
            }
            return $"They'd join the settlement for {Cost(v)} coins if {s}.";
        }

        /// <summary>Someone is already visiting this settlement.</summary>
        public static bool Pending(Vector3 home)
        {
            foreach (Villager v in Villager.Instances)
                if (v && Visiting(v) && (Home(v) - home).sqrMagnitude < 1f) return true;
            return false;
        }
    }
}
