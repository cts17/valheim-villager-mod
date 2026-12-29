using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// How many of each animal kind a settlement keeps, set on its Farm's Animals tab. Kept on the settlement stone like the
    /// Stock tab's rules, changed by the game that owns the stone. Without a rule HerderMin and HerderMax count, and HerderMax
    /// is always the most (HerdRules).
    /// </summary>
    internal static class HerdLimits
    {
        private static readonly int K_Herd = "vlg_herd".GetStableHashCode();
        public const string Rpc = "VLG_HerdLimit";

        private static readonly Dictionary<ZDOID, KeyValuePair<string, Dictionary<string, HerdLimit>>> s_read = new Dictionary<ZDOID, KeyValuePair<string, Dictionary<string, HerdLimit>>>();
        private static readonly Dictionary<string, HerdLimit> s_none = new Dictionary<string, HerdLimit>();

        internal static void ResetWorld() => s_read.Clear();

        public static int ServerMin => Mathf.Max(0, VillagerConfig.HerderMin.Value);
        public static int ServerMax => Mathf.Max(ServerMin, VillagerConfig.HerderMax.Value);

        /// <summary>The settlement's own rules by kind (KeeperJob.KindOf). Shared: read it, never change it.</summary>
        public static Dictionary<string, HerdLimit> Own(SettlementBanner b)
        {
            ZNetView nv = b != null ? b.NView : null;
            if (nv == null || !nv.IsValid()) return s_none;
            ZDO z = nv.GetZDO();
            string text = z.GetString(K_Herd, "");
            if (text.Length == 0) return s_none;
            if (s_read.TryGetValue(z.m_uid, out var had) && had.Key == text) return had.Value;
            Dictionary<string, HerdLimit> d = HerdRules.Parse(text);
            s_read[z.m_uid] = new KeyValuePair<string, Dictionary<string, HerdLimit>>(text, d);
            return d;
        }

        /// <summary>What counts for this kind here: the settlement's own rule inside the server's.</summary>
        public static HerdLimit Of(SettlementBanner b, string kind) =>
            HerdRules.Use(kind != null && Own(b).TryGetValue(kind, out HerdLimit l) ? l : HerdLimit.None, ServerMin, ServerMax);

        // ---------- changing ----------

        public static void RequestSet(SettlementBanner b, string kind, bool max, int to) => Send(b, $"{kind}:{(max ? "max" : "min")}:{to}");

        /// <summary>Back to the server's own numbers.</summary>
        public static void RequestClear(SettlementBanner b, string kind) => Send(b, $"{kind}:clear:0");

        private static void Send(SettlementBanner b, string text)
        {
            if (b == null || b.NView == null || !b.NView.IsValid()) return;
            b.NView.InvokeRPC(ZNetView.Everybody, Rpc, text);
        }

        /// <summary>On the game that owns the stone.</summary>
        internal static void RPC_Set(SettlementBanner b, string text)
        {
            ZNetView nv = b != null ? b.NView : null;
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            string[] f = (text ?? "").Split(':');
            if (f.Length != 3 || f[0].Length == 0 || f[0].Contains(";") || !int.TryParse(f[2], out int to)) return;
            Dictionary<string, HerdLimit> d = HerdRules.Parse(nv.GetZDO().GetString(K_Herd, ""));
            if (!d.TryGetValue(f[0], out HerdLimit l)) l = HerdLimit.None;
            if (f[1] == "clear") d.Remove(f[0]);
            else if (f[1] == "min" || f[1] == "max") d[f[0]] = HerdRules.Set(l, f[1] == "max", to, ServerMin, ServerMax);
            else return;
            nv.GetZDO().Set(K_Herd, HerdRules.Text(d));
        }
    }
}
