using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>What the parts of a settlement's year share: whose settlement it is, telling them, and the test command.</summary>
    internal static class Year
    {
        private const string AskRpc = "VLG_YearAsk";
        internal const string TestRpc = "VLG_YearTest";

        /// <summary>Anything of the year is on: the Year page shows.</summary>
        public static bool Shown => Winter.Wanted || Tax.Wanted;

        /// <summary>Its people: whoever built the stone, and whoever has a villager at work here.</summary>
        internal static HashSet<long> PlayersOf(SettlementBanner b)
        {
            var l = new HashSet<long>();
            Piece p = b != null ? b.GetComponent<Piece>() : null;
            if (p != null && p.GetCreator() != 0L) l.Add(p.GetCreator());
            foreach (Villager v in Tiers.Workers(b)) if (v.OwnerId != 0L) l.Add(v.OwnerId);
            return l;
        }

        /// <summary>
        /// One of its people is in the world, as far as this game can tell. Days on which none of them was are held against
        /// nobody.
        /// </summary>
        internal static bool SomebodyIn(SettlementBanner b)
        {
            foreach (long id in PlayersOf(b)) if (Players.ZdoOf(id) != null) return true;
            return false;
        }

        /// <summary>A line to each of its people, wherever they are.</summary>
        internal static void Tell(SettlementBanner b, string text, bool center)
        {
            foreach (long id in PlayersOf(b)) Net.Tell(id, text, center);
        }

        // ---------- vlg_year, for testing ----------

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<ZDOID, string, long, int>(AskRpc, RPC_Ask);
            Tax.Register(); // coins that come back
        }

        /// <summary>Through the server, which checks you're an admin, as vlg_reputation does.</summary>
        internal static void AskTest(SettlementBanner b, string what, long id, int number)
        {
            if (b != null && b.NView != null && b.NView.IsValid() && ZRoutedRpc.instance != null)
                ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, b.NView.GetZDO().m_uid, what, id, number);
        }

        private static void RPC_Ask(long sender, ZDOID stone, string what, long id, int number)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            if (!Net.SenderIsAdmin(sender))
            {
                Plugin.Log.LogWarning($"Villagers: {Net.PeerName(sender)} asked to change a settlement's year but isn't an admin");
                return;
            }
            ZDO z = ZDOMan.instance.GetZDO(stone);
            if (z == null) return;
            long holder = z.GetOwner();
            ZRoutedRpc.instance.InvokeRoutedRPC(holder != 0L ? holder : Net.MyUid, stone, TestRpc, what, id, number);
        }

        internal static void RPC_Test(SettlementBanner b, long sender, string what, long id, int number)
        {
            if (sender != Net.ServerUid && !(Net.IsServer && sender == Net.MyUid)) return;
            if (b == null || b.NView == null || !b.NView.IsValid() || !b.NView.IsOwner()) return;
            Winter.Test(b, what, id, number);
            Tax.Test(b, what);
        }
    }

    /// <summary>Shows the year of the settlement you stand in, or moves it along (admin).</summary>
    internal class YearCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "vlg_year";
        public override string Help => "Shows how the settlement you stand in gets through the year. As an admin: 'ready' has its next winter count in full, 'hardship Leif 3' sets a villager's hardship, 'tax' sends this spring's bill now. Usage: vlg_year [ready | hardship <name> <number> | tax]";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            void Print(string s) { foreach (string line in s.Split('\n')) global::Console.instance.Print(line); }
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (!Year.Shown) { Print("Nothing of the year is on (SettlementWinter, SpringTax)."); return; }
            if (!Seasons.Year(out YearRules.Now now, out string why)) { Print((why.Length > 0 ? why : "No season yet") + "."); return; }
            if (b == null) { Print("Not in a settlement."); return; }
            if (args.Length == 0)
            {
                Print($"{YearRules.Name(now.Season)}, day {now.Day} of {now.Length} (world day {now.World}).");
                if (Winter.Wanted) Print(Winter.Report(b, now));
                if (Tax.Wanted) Print(Tax.Report(b, now));
                return;
            }
            if (!(ZNet.instance.IsServer() || Jotunn.Managers.SynchronizationManager.Instance.PlayerIsAdmin)) { Print("Only admins can do that."); return; }
            string what = args[0].ToLowerInvariant();
            if (what == "tax") { if (Tax.Wanted && now.Season == YearRules.Spring) Year.AskTest(b, what, 0L, 0); else Print("Only in spring, with SpringTax on."); return; }
            if (what == "ready") { Year.AskTest(b, what, 0L, 0); Print("The settlement's next winter counts in full."); return; }
            if (what == "hardship" && args.Length >= 3 && int.TryParse(args[args.Length - 1], out int n))
            {
                string name = string.Join(" ", args.Skip(1).Take(args.Length - 2).ToArray());
                Villager v = Tiers.Workers(b).FirstOrDefault(x => string.Equals(x.VName, name, StringComparison.CurrentCultureIgnoreCase));
                if (v == null) { Print($"Nobody at work here is called {name}."); return; }
                Year.AskTest(b, what, Bonds.Id(v), n);
                Print($"{v.VName}'s hardship is set to {n}.");
                return;
            }
            Print(Help);
        }
    }
}
