using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A settlement's tech tree (SettlementTree, off by default). Each settlement earns points, by its tier and the renown it
    /// gathers along the way, then spends them on buildings, jobs and features. While it's on, renown is on as well, and what a
    /// settlement can do goes by what it unlocked instead of by its tier. Worker limit, range and evenings still go by the tier.
    /// A settlement that was there before keeps all its tier had opened.
    ///
    /// Kept on the settlement stone (vlg_tree and the rest below) and written only by the game that holds the stone; others ask
    /// by RPC, and it checks everything again. With the setting off nothing here is read or written, and what a settlement
    /// chose is kept for when it's on again. The sums are in TreeRules, the choices in TreeChoices.
    /// </summary>
    internal static class Tree
    {
        internal const string Rpc = "VLG_Tree", OnTheTree = "On the Tree";

        private static readonly int K_Owned = "vlg_tree".GetStableHashCode(), K_Base = "vlg_tree_base".GetStableHashCode(),
            K_Fresh = "vlg_tree_new".GetStableHashCode(), K_Tier = "vlg_tree_tier".GetStableHashCode();

        public static bool On => VillagerConfig.SettlementTree != null && VillagerConfig.SettlementTree.Value && Tiers.On;

        // ---------- what each job and building needs ----------

        private static TreeChoice[] s_jobs, s_roles;

        private static void Map()
        {
            if (s_jobs != null) return;
            var jobs = new TreeChoice[Villager.JobCount];
            s_roles = new TreeChoice[RoleSign.RoleTotal];
            foreach (TreeChoice c in TreeChoices.All)
            {
                foreach (string j in c.Jobs) if (Enum.TryParse(j, out Villager.JobType job)) jobs[(int)job] = c;
                foreach (string r in c.Roles) if (Enum.TryParse(r, out RoleSign.Role role)) s_roles[(int)role] = c;
            }
            s_jobs = jobs;
        }

        /// <summary>The choice that opens it, or null for one the tree doesn't have.</summary>
        public static TreeChoice Of(Villager.JobType j) { Map(); return s_jobs[(int)j]; }
        public static TreeChoice Of(RoleSign.Role r) { Map(); return s_roles[(int)r]; }

        // ---------- reading ----------

        private class Seen { public string Text; public int Tier, Looked, Jobs; public HashSet<string> Owned; }
        private static readonly Dictionary<ZDOID, Seen> s_seen = new Dictionary<ZDOID, Seen>();

        internal static void ResetWorld() { s_seen.Clear(); s_stones.Clear(); }

        private static int TierOf(ZDO z) => Mathf.Clamp(z.GetInt(Tiers.K_Tier, Tiers.Camp), Tiers.Camp, Tiers.Top);

        private static TreeRules.Kept Load(ZDO z)
        {
            string text = z.GetString(K_Owned, "");
            return text.Length == 0 ? null : new TreeRules.Kept { Owned = TreeRules.Read(text), Base = z.GetInt(K_Base, 0), Fresh = TreeRules.ReadFresh(z.GetString(K_Fresh, "")), Tier = z.GetInt(K_Tier, 0) };
        }

        /// <summary>As it stands: also before the stone's game has looked at it for the first time.</summary>
        private static TreeRules.Kept Now(ZDO z) => TreeRules.Settle(Load(z), TierOf(z), Renown.BestOf(z), Renown.Marks());

        /// <summary>Asked for every villager, often: worked out again only once something changed.</summary>
        private static Seen Look(ZDO z)
        {
            string text = z.GetString(K_Owned, "");
            int tier = TierOf(z), looked = z.GetInt(K_Tier, 0);
            if (s_seen.TryGetValue(z.m_uid, out Seen s) && s.Tier == tier && s.Looked == looked && s.Text == text) return s;
            s = new Seen { Text = text, Tier = tier, Looked = looked, Owned = new HashSet<string>(Now(z).Owned) };
            for (int j = 0; j < Villager.JobCount; j++)
            {
                TreeChoice c = Of((Villager.JobType)j);
                if (c == null || s.Owned.Contains(c.Id)) s.Jobs |= 1 << j;
            }
            return s_seen[z.m_uid] = s;
        }

        private static ZDO Zdo(SettlementBanner b) => b != null && b.NView != null && b.NView.IsValid() ? b.NView.GetZDO() : null;

        /// <summary>Whether the settlement has unlocked this. True with the tree off, and outside a settlement.</summary>
        public static bool Has(SettlementBanner b, string id)
        {
            if (!On) return true;
            ZDO z = Zdo(b);
            return z == null || Look(z).Owned.Contains(id);
        }

        public static bool Has(Villager v, string id) => !On || Has(Tiers.HomeOf(v), id);

        private static readonly Dictionary<Vector3Int, ZDOID> s_stones = new Dictionary<Vector3Int, ZDOID>();

        /// <summary>The same by where the stone stands, for a settlement that may not be loaded (on the server).</summary>
        public static bool HasFar(Vector3 home, string id)
        {
            if (!On || ZDOMan.instance == null) return true;
            SettlementBanner b = SettlementBanner.FindAtHome(home);
            if (b != null) return Has(b, id);
            var key = new Vector3Int(Mathf.RoundToInt(home.x), Mathf.RoundToInt(home.y), Mathf.RoundToInt(home.z));
            ZDO z = s_stones.TryGetValue(key, out ZDOID at) ? ZDOMan.instance.GetZDO(at) : null;
            if (z == null || !z.IsValid())
            {
                z = ZdoScan.All(SettlementBanner.PrefabName).FirstOrDefault(s => s != null && s.IsValid() && Vector3.Distance(s.GetPosition(), home) < 3f);
                if (z == null) return true;
                s_stones[key] = z.m_uid;
            }
            return Look(z).Owned.Contains(id);
        }

        /// <summary>The jobs this stone has open, a bit for each.</summary>
        internal static int JobsOf(ZDO stone) => Look(stone).Jobs;
        internal static bool HasJob(ZDO stone, Villager.JobType j) => (Look(stone).Jobs & (1 << (int)j)) != 0;

        public static bool HasJob(SettlementBanner b, Villager.JobType j) { ZDO z = Zdo(b); return z == null || HasJob(z, j); }
        public static bool HasRole(SettlementBanner b, RoleSign.Role r) { TreeChoice c = Of(r); return c == null || Has(b, c.Id); }

        /// <summary>Traders who may work here: one with the Market, and one more for each choice after it.</summary>
        public static int Traders(SettlementBanner b)
        {
            if (Zdo(b) == null) return int.MaxValue;
            if (!Has(b, "market")) return 0;
            int n = 1;
            while (n < 5 && Has(b, "trader" + (n + 1))) n++;
            return n;
        }

        /// <summary>A kind of work camp trip the settlement may send.</summary>
        public static bool Lets(SettlementBanner b, int kind) =>
            !On || Has(b, TreeRules.Camps) && (kind != Expedition.KindOre || Has(b, "mines")) && (kind != Expedition.KindFish || Has(b, "boats"));

        /// <summary>"Patrol routes: unlock it on the Tree"</summary>
        public static string Says(string id) => $"{TreeRules.Find(id)?.Name ?? id}: unlock it on the Tree";

        // ---------- points ----------

        public static TreeRules.Kept Kept(SettlementBanner b) { ZDO z = Zdo(b); return z == null ? TreeRules.New() : Now(z); }

        public static int Left(SettlementBanner b)
        {
            ZDO z = Zdo(b);
            return z == null ? 0 : TreeRules.Left(Now(z), TierOf(z), Renown.BestOf(z), Renown.Marks());
        }

        /// <summary>What it may spend with what it spent: it only grows when a point comes in.</summary>
        internal static int Had(SettlementBanner b)
        {
            ZDO z = Zdo(b);
            if (z == null) return 0;
            TreeRules.Kept k = Now(z);
            return TreeRules.Left(k, TierOf(z), Renown.BestOf(z), Renown.Marks()) + TreeRules.Cost(k.Owned);
        }

        /// <summary>The renown that brings the next point, or 0 when only the next tier does.</summary>
        public static int NextPointAt(SettlementBanner b)
        {
            ZDO z = Zdo(b);
            if (z == null) return 0;
            TreeRules.Kept k = Now(z);
            int tier = TierOf(z), best = Renown.BestOf(z), at = TreeRules.NextPointAt(tier, best, Renown.Marks());
            // in the tier an older settlement started at, the points that come in aren't its own
            return at > 0 && TreeRules.Left(k, tier, at, Renown.Marks()) > TreeRules.Left(k, tier, best, Renown.Marks()) ? at : 0;
        }

        public static TreeRules.No WhyNot(SettlementBanner b, string id) { ZDO z = Zdo(b); return z == null ? TreeRules.No.Unknown : TreeRules.WhyNot(Now(z), id, TierOf(z), Renown.BestOf(z), Renown.Marks()); }

        /// <summary>The day a choice belongs to: it ends in the morning, not at midnight.</summary>
        private static int Day
        {
            get
            {
                if (EnvMan.instance == null || ZNet.instance == null) return 0;
                double len = Math.Max(60.0, EnvMan.instance.m_dayLengthSec);
                return (int)Math.Floor(ZNet.instance.GetTimeSeconds() / len - 0.15);
            }
        }

        /// <summary>Unlocked today, so it can still be taken back. why: what's in the way, or "".</summary>
        public static bool IsFresh(SettlementBanner b, string id, out string why)
        {
            why = "";
            TreeRules.Kept k = Kept(b);
            switch (TreeRules.WhyNotBack(k, id, Day))
            {
                case TreeRules.No.Nothing: why = InUse(b, TreeRules.Find(id)); return true;
                case TreeRules.No.InUse: why = $"{TreeRules.NeededBy(k, id).Name} needs it"; return true;
                default: return false;
            }
        }

        /// <summary>What in the settlement needs this choice, or "".</summary>
        private static string InUse(SettlementBanner b, TreeChoice c)
        {
            if (b == null || c == null) return "";
            foreach (string r in c.Roles)
                if (Settlement.For(b.transform.position, b.Range).Signs.Any(s => s && s.IsValid && s.CurrentRole.ToString() == r)) return "Its sign hangs";
            List<Villager> people = Tiers.Workers(b);
            people.AddRange(Party.Visiting(b));
            foreach (string j in c.Jobs)
                if (Enum.TryParse(j, out Villager.JobType job) && people.Find(v => v.Holds(job)) is Villager who) return $"{who.VName} has the job";
            if (c.Id == TreeRules.Camps || c.Id == "mines" || c.Id == "boats" || c.Id == "wilds")
                if (people.Any(v => TripOrders.Has(v) || Expedition.State(v) != Expedition.Home)) return "Someone is on a trip";
            return "";
        }

        // ---------- writing, on the stone's game ----------

        private static bool Mine(SettlementBanner b) => b != null && b.NView != null && b.NView.IsValid() && b.NView.IsOwner();

        private static void Save(ZDO z, TreeRules.Kept k)
        {
            string owned = TreeRules.Write(k.Owned), fresh = TreeRules.WriteFresh(k.Fresh);
            if (z.GetString(K_Owned, "") != owned) z.Set(K_Owned, owned);
            if (z.GetString(K_Fresh, "") != fresh) z.Set(K_Fresh, fresh);
            if (z.GetInt(K_Base, 0) != k.Base) z.Set(K_Base, k.Base);
            if (z.GetInt(K_Tier, 0) != k.Tier) z.Set(K_Tier, k.Tier);
        }

        /// <summary>Now and then, on the stone's game: writes down what a settlement from before starts with, and forgets yesterday's choices.</summary>
        internal static void Keep(SettlementBanner b)
        {
            if (!On || !Mine(b)) return;
            ZDO z = b.NView.GetZDO();
            TreeRules.Kept k = Now(z);
            int day = Day;
            foreach (string old in k.Fresh.Where(x => x.Value != day).Select(x => x.Key).ToList()) k.Fresh.Remove(old);
            Save(z, k);
        }

        /// <summary>Raised to a new tier (on the stone's game, just after it was written): its points come, and nothing opens by itself.</summary>
        internal static void Raised(SettlementBanner b, int to)
        {
            if (!On || !Mine(b)) return;
            ZDO z = b.NView.GetZDO();
            TreeRules.Kept k = TreeRules.Settle(Load(z), to - 1, Renown.BestOf(z), Renown.Marks());
            k.Tier = to;
            Save(z, k);
        }

        /// <summary>The game calls this only where the piece was built. A stone placed while the tree is on starts with the House.</summary>
        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.OnPlaced))]
        private static class Placed
        {
            private static void Postfix(WearNTear __instance)
            {
                SettlementBanner b = On ? __instance.GetComponent<SettlementBanner>() : null;
                if (Mine(b) && b.NView.GetZDO().GetString(K_Owned, "").Length == 0) Save(b.NView.GetZDO(), TreeRules.New());
            }
        }

        // ---------- choosing ----------

        /// <summary>The Unlock and Undo buttons.</summary>
        public static void Ask(Player p, SettlementBanner b, string id, bool back)
        {
            if (!On || p == null || Zdo(b) == null) return;
            if (!Tiers.CanRaise(p, b)) { p.Message(MessageHud.MessageType.Center, "Builder or employers only"); return; }
            if (!b.NView.HasOwner()) b.NView.ClaimOwnership();
            b.NView.InvokeRPC(Rpc, (back ? "-" : "+") + id);
        }

        /// <summary>On the stone's game: everything is checked again, so two who press at once can't spend the same point.</summary>
        internal static void RPC_Choose(SettlementBanner b, long sender, string what)
        {
            if (!On || !Mine(b) || string.IsNullOrEmpty(what) || what.Length < 2) return;
            Player p = Player.GetAllPlayers().Find(x => x && x.m_nview != null && x.m_nview.IsValid() && x.m_nview.GetZDO().GetOwner() == sender);
            if (p != null && !Tiers.CanRaise(p, b)) return; // one whose player isn't loaded here was asked on their own game
            ZDO z = b.NView.GetZDO();
            TreeRules.Kept k = Now(z);
            string id = what.Substring(1);
            if (what[0] == '-' ? InUse(b, TreeRules.Find(id)).Length == 0 && TreeRules.Undo(k, id, Day) == TreeRules.No.Nothing
                : TreeRules.Unlock(k, id, TierOf(z), Renown.BestOf(z), Renown.Marks(), Day) == TreeRules.No.Nothing) Save(z, k);
            KitWindows.Changed();
        }
    }
}
