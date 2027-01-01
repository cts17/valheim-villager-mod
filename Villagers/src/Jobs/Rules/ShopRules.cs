// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>What a trader does between customers.</summary>
    internal static class ShopRules
    {
        public enum Doing { Wait, Tidy, Stock, Accounts }

        /// <summary>
        /// The next thing, by chance: never the same twice in a row, and only what the shop has the things for (goods or
        /// furniture to tidy, chests to go through, a chair for the accounts). With none of those: waiting.
        /// </summary>
        public static Doing Next(Doing last, bool goods, bool chests, bool chair, Random rng)
        {
            int wait = last == Doing.Wait ? 0 : 4, tidy = goods && last != Doing.Tidy ? 3 : 0,
                stock = chests && last != Doing.Stock ? 3 : 0, accounts = chair && last != Doing.Accounts ? 2 : 0;
            int total = wait + tidy + stock + accounts;
            if (total == 0) return Doing.Wait;
            int roll = rng.Next(total);
            if ((roll -= wait) < 0) return Doing.Wait;
            if ((roll -= tidy) < 0) return Doing.Tidy;
            return roll - stock < 0 ? Doing.Stock : Doing.Accounts;
        }
    }
}
