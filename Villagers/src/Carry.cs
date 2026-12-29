using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;

namespace Villagers
{
    /// <summary>
    /// What a villager keeps when they die and come back: their work log, hire price and wages, the gear you
    /// picked, their quick slots and stance, their traits, and (from 1.1.0) their XP, byname, fighting role, patrol and
    /// order switches. Packed into one field of the death record ("type~key~value", joined by ^).
    /// </summary>
    internal static class Carry
    {
        private static IEnumerable<string> StringKeys()
        {
            yield return WorkLog.K;
            yield return QuickSlots.K_QuickName;
            yield return Wages.K_HireWhat;
            for (int i = 0; i < GearLocks.Count; i++) yield return GearLocks.Key((GearLocks.Slot)i);
            for (int i = 0; i < CombatRole.Count; i++) yield return Villager.KitKey(i); // gear kits
            yield return Traits.K_Swaps; // traits swapped by a prestige
            yield return Traits.K_Given; // traits from their parents
            yield return Patrol.K_RouteName;
            yield return Bynames.K_BynameName;
        }

        private static string[] IntKeys =
            { Wages.K_HirePrice, Wages.K_HireDay, Wages.K_Paid, Wages.K_Owed, Stances.K_Stance, Traits.K_Seed }; // traits
        // the looks you picked (the Looks window) are added to IntKeys below

        // also paths (they were lost on death before), prestiges and boss kills
        static Carry()
        {
            IntKeys = IntKeys.Concat(Looks.CarriedKeys).Concat(Specialisations.KeyNames).Concat(BossXp.CountKeys)
                .Concat(new[] { Prestige.K_Count })
                // what you set for them: their fighting role, a guard's shift, the order switches, a trader's biome
                .Concat(new[] { CombatRole.K_RoleName, Patrol.K_ShiftName, Villager.K_EveningName, Villager.K_NightName, Villager.K_HelpName, Villager.K_DayJobName,
                    Orders.K_Form, Orders.K_NoMeads, Orders.K_NoThrow,
                    Orders.K_NoCatchUp, Orders.K_WaitForYou, TraderBiomes.K_Biome, Party.K_MarkName }).ToArray();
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
            int xp = (int)System.Math.Round(z.GetFloat(Leveling.K_Xp, 0f)); // toward their next level
            if (xp > 0)
            {
                if (sb.Length > 0) sb.Append('^');
                sb.Append("x~xp~").Append(xp.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>One number out of a packed record, or the default when it isn't in it.</summary>
        public static int IntIn(string packed, string key, int none)
        {
            string head = "i~" + key + "~";
            foreach (string part in (packed ?? "").Split('^'))
                if (part.StartsWith(head, System.StringComparison.Ordinal)
                    && int.TryParse(part.Substring(head.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) return n;
            return none;
        }

        /// <summary>The packed record with one text set.</summary>
        public static string WithString(string packed, string key, string value)
        {
            string head = "s~" + key + "~";
            var parts = (packed ?? "").Split('^').Where(p => p.Length > 0 && !p.StartsWith(head, System.StringComparison.Ordinal)).ToList();
            if (!string.IsNullOrEmpty(value)) parts.Add(head + Clean(value));
            return string.Join("^", parts);
        }

        /// <summary>The packed record with one number set.</summary>
        public static string WithInt(string packed, string key, int value)
        {
            string head = "i~" + key + "~";
            var parts = (packed ?? "").Split('^').Where(p => p.Length > 0 && !p.StartsWith(head, System.StringComparison.Ordinal)).ToList();
            parts.Add(head + value.ToString(CultureInfo.InvariantCulture));
            return string.Join("^", parts);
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
                else if (f[0] == "x" && int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int xp) && xp > 0)
                    z.Set(Leveling.K_Xp, (float)xp);
            }
        }
    }
}
