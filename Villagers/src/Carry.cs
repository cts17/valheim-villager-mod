using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;

namespace Villagers
{
    /// <summary>
    /// 0.33.0: what a villager keeps when they die and come back: their work log, hire price and wages, the gear you
    /// picked, their quick slots and stance, and (0.60.1) their traits. Packed into one field of the death record ("type~key~value", joined by ^).
    /// </summary>
    internal static class Carry
    {
        private static IEnumerable<string> StringKeys()
        {
            yield return WorkLog.K;
            yield return QuickSlots.K_QuickName;
            yield return Wages.K_HireWhat;
            for (int i = 0; i < GearLocks.Count; i++) yield return GearLocks.Key((GearLocks.Slot)i);
            for (int i = 0; i < CombatRole.Count; i++) yield return Villager.KitKey(i); // 0.126.0: gear kits
            yield return Traits.K_Swaps; // 0.126.0: traits swapped by a prestige
        }

        private static string[] IntKeys =
            { Wages.K_HirePrice, Wages.K_HireDay, Wages.K_Paid, Wages.K_Owed, Stances.K_Stance, Traits.K_Seed }; // 0.60.1: traits
        // 0.126.0: the looks you picked (the Looks window) are added to IntKeys below

        // 0.126.0: also paths (they were lost on death before), prestiges and boss kills
        static Carry()
        {
            IntKeys = IntKeys.Concat(Looks.CarriedKeys).Concat(Specialisations.KeyNames).Concat(BossXp.CountKeys)
                .Concat(new[] { Prestige.K_Count }).ToArray();
        }

        private static string Clean(string s) => (s ?? "").Replace("^", "").Replace("~", "").Replace("|", "").Replace("\n", " ");

        public static string Pack(ZDO z)
        {
            var sb = new StringBuilder();
            foreach (string k in StringKeys())
            {
                string v = z.GetString(k, "");
                if (v.Length == 0) continue;
                if (sb.Length > 0) sb.Append('^');
                sb.Append("s~").Append(k).Append('~').Append(Clean(v));
            }
            foreach (string k in IntKeys)
            {
                const int none = int.MinValue;
                int v = z.GetInt(k, none);
                if (v == none) continue;
                if (sb.Length > 0) sb.Append('^');
                sb.Append("i~").Append(k).Append('~').Append(v.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static void Unpack(ZDO z, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            var allowed = new HashSet<string>(StringKeys());
            var ints = new HashSet<string>(IntKeys);
            foreach (string part in s.Split('^'))
            {
                string[] f = part.Split('~');
                if (f.Length != 3) continue;
                if (f[0] == "s" && allowed.Contains(f[1])) z.Set(f[1], f[2]);
                else if (f[0] == "i" && ints.Contains(f[1]) && int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                    z.Set(f[1], n);
            }
        }
    }
}
