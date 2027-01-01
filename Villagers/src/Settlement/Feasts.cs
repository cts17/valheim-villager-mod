using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Feasts. Once every FeastEveryDays days, or after a boss falls, the cook makes one of the game's Feasts (the
    /// best one the owner knows and the chests can pay for) and lays it on a dining table in the Tavern. That evening each
    /// worker eats a portion from it (a food slot, as a player's) and stays cheered for three days; the saga notes it.
    ///
    /// The stone keeps when the last one was (vlg_feast_day) and that a boss fell since (vlg_feast_boss), written by the
    /// stone's game (Rpc). Which items are feasts, and the piece each one places, is read from the game at first use.
    /// </summary>
    internal static class Feasts
    {
        internal static readonly int K_Day = "vlg_feast_day".GetStableHashCode();
        internal static readonly int K_Boss = "vlg_feast_boss".GetStableHashCode();
        internal const string Rpc = "VLG_FeastLaid";
        public const float Cheer = 15f, CheerDays = 3f;

        public static bool On => VillagerConfig.Feasts == null || VillagerConfig.Feasts.Value;
        private static int Today => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;
        private static int Every => Mathf.Clamp(VillagerConfig.FeastEveryDays.Value, 2, 30);

        // ---------- which items are feasts ----------
        private static Dictionary<string, GameObject> s_piece; // feast item prefab -> the piece it places

        private static Dictionary<string, GameObject> Book()
        {
            if (s_piece != null && s_piece.Count > 0) return s_piece;
            s_piece = new Dictionary<string, GameObject>();
            if (ObjectDB.instance == null) return s_piece;
            foreach (GameObject go in ObjectDB.instance.m_items)
            {
                ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
                if (d == null) continue;
                if (go.GetComponent<Feast>() != null) { s_piece[go.name] = go; continue; }
                PieceTable t = d.m_itemData.m_shared.m_buildPieces;
                if (t == null || t.m_pieces == null) continue;
                foreach (GameObject p in t.m_pieces)
                    if (p && p.GetComponent<Feast>() != null) { s_piece[go.name] = p; break; }
            }
            return s_piece;
        }

        public static bool IsFeast(ItemDrop.ItemData it) => it != null && Book().ContainsKey(ItemUtil.PrefabName(it));
        public static bool IsFeast(string prefab) => prefab != null && Book().ContainsKey(prefab);
        public static IEnumerable<string> Items => Book().Keys;

        // ---------- when ----------

        public static bool Due(SettlementBanner b)
        {
            if (!On || b == null || b.NView == null || !b.NView.IsValid() || !Tree.Has(b, "feasts")) return false;
            ZDO z = b.NView.GetZDO();
            if (z.GetBool(K_Boss, false)) return true;
            int last = z.GetInt(K_Day, -1000);
            if (last < 0) { if (b.NView.IsOwner()) z.Set(K_Day, Today - Every + 1); return false; } // a new stone: tomorrow's evening at the earliest
            return Today - last >= Every;
        }

        /// <summary>From the saga: a boss fell, so a feast is due (on the stone's game).</summary>
        internal static void BossFell(SettlementBanner b)
        {
            if (On && b != null && b.NView != null && b.NView.IsValid() && b.NView.IsOwner()) b.NView.GetZDO().Set(K_Boss, true);
        }

        internal static void RPC_Laid(SettlementBanner b, int day)
        {
            if (b == null || !b.NView.IsValid() || !b.NView.IsOwner()) return;
            ZDO z = b.NView.GetZDO();
            z.Set(K_Day, day);
            z.Set(K_Boss, false);
            Renown.FeastLaid(b);
        }

        // ---------- where ----------

        /// <summary>A dining table in a Tavern of this settlement with nothing laid on it yet, nearest first.</summary>
        public static Container TavernTable(Settlement s, Vector3 near)
        {
            Container best = null;
            float bestD = float.MaxValue;
            foreach (DiningTable t in DiningTable.All)
            {
                if (!t || t.Box == null || !s.Contains(t.transform.position)) continue;
                RoleSign b = s.BuildingAt(t.transform.position);
                if (b == null || b.CurrentRole != RoleSign.Role.Tavern || LaidOn(t) != null) continue;
                float d = (t.transform.position - near).sqrMagnitude;
                if (d < bestD) { bestD = d; best = t.Box; }
            }
            return best;
        }

        /// <summary>A feast the cook laid in this settlement, with portions left, or null. One a player set out is for show.</summary>
        public static Feast Laid(Settlement s)
        {
            foreach (DiningTable t in DiningTable.All)
            {
                if (!t || !s.Contains(t.transform.position)) continue;
                Feast f = LaidOn(t);
                if (f != null && !SetOutByPlayer(f)) return f;
            }
            return null;
        }

        /// <summary>A piece a player places carries their id; the cook's doesn't.</summary>
        private static bool SetOutByPlayer(Feast f) => f.m_nview.GetZDO().GetLong(ZDOVars.s_creator, 0L) != 0L;

        private static Collider[] s_hits = new Collider[64];

        /// <summary>A feast stands on it, whoever put it there.</summary>
        internal static bool IsLaidOn(DiningTable t) => LaidOn(t) != null;

        private static Feast LaidOn(DiningTable t)
        {
            int n;
            // in a crowded Tavern there's more round a table than it holds, and the feast may be what's left out: room for more
            while ((n = Physics.OverlapSphereNonAlloc(t.transform.position + Vector3.up, 1.6f, s_hits, ~0, QueryTriggerInteraction.Collide)) == s_hits.Length
                   && s_hits.Length < 4096) s_hits = new Collider[s_hits.Length * 2];
            for (int i = 0; i < n; i++)
            {
                Feast f = s_hits[i] ? s_hits[i].GetComponentInParent<Feast>() : null;
                if (f != null && f.m_nview != null && f.m_nview.IsValid() && f.GetStack() > 0) return f;
            }
            return null;
        }

        /// <summary>The top of the table, where a feast stands.</summary>
        private static Vector3 Top(Container table)
        {
            float top = table.transform.position.y + 0.8f;
            bool any = false;
            foreach (Collider c in table.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                top = any ? Mathf.Max(top, c.bounds.max.y) : c.bounds.max.y;
                any = true;
            }
            Vector3 p = table.transform.position;
            return new Vector3(p.x, top + 0.02f, p.z);
        }

        /// <summary>The cook lays the feast it carries on the table: the game's own feast piece, full.</summary>
        public static bool Lay(Villager cook, ItemDrop.ItemData item, Container table)
        {
            if (!Book().TryGetValue(ItemUtil.PrefabName(item), out GameObject prefab) || prefab == null) return false;
            GameObject net = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab.name) : null;
            if (net == null) net = prefab;
            GameObject go = Object.Instantiate(net, Top(table), table.transform.rotation);
            cook.Pack.RemoveOneItem(item);
            SettlementBanner b = SettlementBanner.FindCovering(table.transform.position);
            if (b != null && b.NView != null && b.NView.IsValid()) b.NView.InvokeRPC(Rpc, Today);
            string what = Loc.Of(item.m_shared.m_name);
            Saga.Note(table.transform.position, $"{cook.FullName} laid a feast in the Tavern: {what}");
            Player p = Player.m_localPlayer;
            if (p != null && cook.IsMine(p) && Vector3.Distance(p.transform.position, table.transform.position) < 60f)
            {
                p.Message(MessageHud.MessageType.Center, $"A feast in the Tavern tonight: {what}");
                Hugin.Tip(Hugin.Feast);
            }
            return true;
        }

        /// <summary>A worker eats a portion: one from the feast, its food in a slot, and three good days.</summary>
        public static bool Eat(Villager v, Feast f)
        {
            if (f == null || f.m_nview == null || !f.m_nview.IsValid()) return false;
            int stack = f.GetStack();
            if (stack <= 0) return false;
            if (!f.m_nview.IsOwner()) f.m_nview.ClaimOwnership();
            f.m_nview.GetZDO().Set(ZDOVars.s_value, stack <= 1 ? -1 : stack - 1);
            f.m_nview.InvokeRPC(ZNetView.Everybody, "RPC_OnEat");
            ItemDrop food = f.m_foodItem != null ? f.m_foodItem : f.GetComponent<ItemDrop>();
            if (food != null) v.m_food.EatNow(food.m_itemData);
            Mood.Add(v, Mood.Feast, "a feast in the Tavern", Cheer, CheerDays);
            foreach (Villager o in Villager.Instances) // eating together
                if (o != null && o != v && o.IsValid && Vector3.Distance(o.transform.position, f.transform.position) < 6f) Bonds.Shared(v, o, Bonds.Event.Feast);
            return true;
        }
    }
}
