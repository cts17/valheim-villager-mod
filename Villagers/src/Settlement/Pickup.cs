using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Blacksmith's pickup chest. Gear the Blacksmith makes for a villager goes into the pickup chest of its
    /// building, marked with that villager's name, and they come and collect it themselves. The chest is chosen on the
    /// Settlement panel's Buildings tab (then E on the chest); with none chosen it's the chest in the building nearest its sign.
    /// Marked items are left alone by everyone else.
    /// </summary>
    internal static class Pickup
    {
        internal const string K_Chest = "vlg_pickup";          // on the sign: the chosen chest (ZdoLinks)
        internal const string K_For = "vlg_for";              // on the item's custom data: the villager's lasting id
        internal const string K_ForName = "vlg_forname";      // and their name, for the chest's hover text

        // ---------- which chest ----------

        public static bool HasPickup(RoleSign sign) => sign != null && RoleSign.IsArmory(sign.CurrentRole); // and the Tannery

        /// <summary>The chest chosen on the sign, if it's still there, usable and in the building.</summary>
        private static Container Chosen(RoleSign sign)
        {
            if (!sign.IsValid || ZNetScene.instance == null) return null;
            ZDOID id = ZdoLinks.Get(sign.Zdo, K_Chest);
            Container c = Net.Find<Container>(id);
            return c != null && ChestUtil.IsUsableChest(c) && !ChestLabels.IsDropOff(c) && RoleSign.Owning(c.transform.position) == sign ? c : null;
        }

        public static bool IsChosen(RoleSign sign) => sign != null && Chosen(sign) != null;

        /// <summary>The chests in the building, nearest the sign first.</summary>
        public static List<Container> ChestsIn(RoleSign sign)
        {
            var list = new List<Container>();
            if (sign == null) return list;
            foreach (Piece p in sign.PiecesInside())
            {
                if (p == null) continue;
                Container c = p.GetComponent<Container>();
                if (c != null && ChestUtil.IsUsableChest(c) && !ChestLabels.IsDropOff(c) && !list.Contains(c)) list.Add(c);
            }
            return list.OrderBy(c => Vector3.Distance(c.transform.position, sign.transform.position)).ToList();
        }

        /// <summary>The building's pickup chest: the chosen one, else the chest nearest its sign. Null when it has none.</summary>
        public static Container ChestOf(RoleSign sign)
        {
            if (!HasPickup(sign)) return null;
            return Chosen(sign) ?? ChestsIn(sign).FirstOrDefault();
        }

        /// <summary>The pickup chest for gear made at this station: its building's, else any Blacksmith's in the settlement.</summary>
        public static Container ChestFor(Settlement s, Vector3 station)
        {
            RoleSign own = RoleSign.Owning(station);
            Container c = ChestOf(own);
            if (c != null) return c;
            foreach (RoleSign sign in s.Signs)
            {
                c = ChestOf(sign);
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>
        /// Where a villager looks for what was set aside for them: every pickup chest of the settlement, then every other chest
        /// in the armory buildings. The smith uses another chest while the pickup chest is open, and you may choose a new one.
        /// </summary>
        public static IEnumerable<Container> AllIn(Settlement s)
        {
            var seen = new HashSet<Container>();
            foreach (RoleSign sign in s.Signs)
            {
                Container c = ChestOf(sign);
                if (c != null && seen.Add(c)) yield return c;
            }
            foreach (Container c in KeepLists.ArmoryChests(s))
                if (c && seen.Add(c)) yield return c;
        }

        // ---------- set aside for someone who's gone ----------
        // Only the server knows every villager (one may be away with its player, at a camp, or fallen and coming back), so the
        // smith's game asks it now and then about marks for villagers it doesn't see. Twice "nobody" and the mark comes off:
        // the gear is the settlement's again.

        private const string AskRpc = "VLG_MarkedAsk", GoneRpc = "VLG_MarkedGone";
        private static readonly Dictionary<string, int> s_gone = new Dictionary<string, int>();
        private static float s_goneAt;

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<string>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<string, string>(GoneRpc, RPC_Gone);
        }

        /// <summary>From a smith with nothing else to do.</summary>
        internal static void FreeMarks(Settlement s)
        {
            if (Time.time < s_goneAt || ZRoutedRpc.instance == null) return;
            s_goneAt = Time.time + 60f;
            HashSet<string> ask = null, here = null;
            foreach (Container c in AllIn(s))
            {
                bool free = false;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                {
                    string id = ForOf(it);
                    if (id == null) continue;
                    if (here == null)
                    {
                        here = new HashSet<string>();
                        foreach (Villager v in Villager.Instances) if (v && v.IsValid) here.Add(v.Zdo.GetLong(TombReclaim.K_Uid, 0L).ToString());
                    }
                    if (here.Contains(id)) { s_gone.Remove(id); continue; }
                    if (s_gone.TryGetValue(id, out int n) && n >= 2) free = true;
                    else (ask ?? (ask = new HashSet<string>())).Add(id);
                }
                if (!free) continue;
                if (!ChestUtil.Claim(c)) { s_goneAt = Time.time + 3f; continue; } // another game had it: a moment
                bool changed = false;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    if (ForOf(it) is string id && s_gone.TryGetValue(id, out int n) && n >= 2) { Unmark(it); changed = true; }
                if (changed) c.GetInventory().Changed();
            }
            if (ask != null) ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, string.Join(";", ask));
        }

        private static void RPC_Ask(long sender, string ids)
        {
            if (!Net.IsServer) return;
            List<ZDO> villagers = Ownership.AllVillagers, spirits = Respawner.Spirits;
            if (villagers == null || spirits == null) return; // still reading the world
            var living = new HashSet<string>();
            foreach (ZDO z in villagers) if (z != null) living.Add(z.GetLong(TombReclaim.K_Uid, 0L).ToString());
            foreach (ZDO z in spirits)
            {
                DeathRecord rec = z != null ? DeathRecord.Parse(z.GetString(Respawner.K_Record, "")) : null;
                if (rec != null) living.Add(rec.Uid.ToString());
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, GoneRpc, ids ?? "", string.Join(";", (ids ?? "").Split(';').Where(id => id.Length > 0 && !living.Contains(id))));
        }

        private static void RPC_Gone(long sender, string asked, string gone)
        {
            if (sender != Net.ServerUid && !Net.IsServer) return;
            var none = new HashSet<string>((gone ?? "").Split(';'));
            foreach (string id in (asked ?? "").Split(';'))
            {
                if (id.Length == 0) continue;
                if (none.Contains(id)) { s_gone.TryGetValue(id, out int n); s_gone[id] = n + 1; }
                else s_gone.Remove(id);
            }
        }

        // ---------- choosing it ----------

        private static RoleSign s_choosing;
        private static float s_choosingUntil;

        public static RoleSign Choosing => s_choosing != null && Time.time < s_choosingUntil ? s_choosing : null;

        internal static void ResetWorld() { s_choosing = null; s_gone.Clear(); s_goneAt = 0f; }

        /// <summary>From the Buildings tab: the next chest the player presses E on becomes this building's pickup chest.</summary>
        public static void StartChoosing(RoleSign sign, Player p)
        {
            if (sign == null || p == null || !PrivateArea.CheckAccess(sign.transform.position)) return;
            s_choosing = sign;
            s_choosingUntil = Time.time + 60f;
            p.Message(MessageHud.MessageType.Center, "Press E on a chest");
        }

        /// <summary>From the Buildings tab: back to the chest nearest the sign.</summary>
        public static void Reset(RoleSign sign, Player p)
        {
            if (sign == null || !sign.IsValid || !PrivateArea.CheckAccess(sign.transform.position)) return;
            sign.SetLink(K_Chest, ZDOID.None);
            p?.Message(MessageHud.MessageType.Center, "Pickup chest: nearest the sign");
        }

        internal static bool TryChoose(Container c, Humanoid user)
        {
            RoleSign sign = Choosing;
            if (sign == null || c == null) return false;
            s_choosing = null;
            if (RoleSign.Owning(c.transform.position) != sign)
            {
                user?.Message(MessageHud.MessageType.Center, "Not in this building");
                return true;
            }
            if (!ChestUtil.IsUsableChest(c))
            {
                user?.Message(MessageHud.MessageType.Center, "Private or in use");
                return true;
            }
            if (ChestLabels.IsDropOff(c))
            {
                user?.Message(MessageHud.MessageType.Center, "That's a drop-off chest");
                return true;
            }
            sign.SetLink(K_Chest, Houses.IdOf(c));
            user?.Message(MessageHud.MessageType.Center, "Pickup chest set");
            return true;
        }

        // ---------- marked items ----------

        public static string ForOf(ItemDrop.ItemData it)
        {
            if (it?.m_customData == null) return null;
            return it.m_customData.TryGetValue(K_For, out string v) && !string.IsNullOrEmpty(v) ? v : null;
        }

        /// <summary>Set aside for a villager: nobody else takes it.</summary>
        public static bool Reserved(ItemDrop.ItemData it) => ForOf(it) != null;

        public static string IdText(Villager v) => TombReclaim.EnsureUid(v.Zdo).ToString();

        public static void Mark(ItemDrop.ItemData it, Villager v)
        {
            if (it == null || v == null || !v.IsValid) return;
            if (it.m_customData == null) it.m_customData = new Dictionary<string, string>();
            it.m_customData[K_For] = IdText(v);
            CraftUtil.MarksVersion++;
            it.m_customData[K_ForName] = v.VName;
        }

        public static void Unmark(ItemDrop.ItemData it)
        {
            if (it?.m_customData == null) return;
            if (it.m_customData.Remove(K_For)) CraftUtil.MarksVersion++;
            it.m_customData.Remove(K_ForName);
        }

        public static bool IsFor(ItemDrop.ItemData it, string id) => id != null && ForOf(it) == id;

        /// <summary>Whether something is waiting for this villager in one of the settlement's pickup chests.</summary>
        public static bool Waiting(Villager v)
        {
            if (v == null || !v.IsValid) return false;
            string id = IdText(v);
            Settlement s = Settlement.For(v.Center, v.Radius);
            foreach (Container c in AllIn(s))
                if (c.GetInventory().GetAllItems().Any(it => IsFor(it, id))) return true;
            return false;
        }
    }

    /// <summary>A villager goes to collect what the Blacksmith left for them in the pickup chest.</summary>
    internal class PickupErrand
    {
        private readonly Villager m_v;
        private Container m_chest;
        private float m_next;
        private float m_since;
        private Vector3? m_spot;
        private bool m_looked;

        public PickupErrand(Villager v) { m_v = v; }

        /// <summary>True while busy with it.</summary>
        public bool Tick(float dt)
        {
            if (m_chest == null && Time.time < m_next) return false; // first: a guard on duty asks every frame
            if (!m_v.PackReady || !m_v.IsRunHere) return false;
            string id = Pickup.IdText(m_v);
            if (m_chest == null)
            {
                m_next = Time.time + 10f;
                Settlement s = Settlement.For(m_v.Center, m_v.Radius);
                m_chest = Pickup.AllIn(s).FirstOrDefault(c => c.GetInventory().GetAllItems().Any(it => Pickup.IsFor(it, id)));
                if (m_chest == null) return false;
                m_since = Time.time;
                m_spot = null;
                m_looked = false;
            }
            if (!ChestUtil.IsUsableChest(m_chest) || Time.time - m_since > 60f)
            {
                m_chest = null;
                m_next = Time.time + 15f;
                return false;
            }
            ItemDrop.ItemData first = m_chest.GetInventory().GetAllItems().FirstOrDefault(it => Pickup.IsFor(it, id));
            if (first == null) { m_chest = null; return false; }

            m_v.SetStatus($"collecting {Loc.Of(first.m_shared.m_name)} from the Blacksmith");
            if (!ChestWalk.Reach(m_v, m_chest, ref m_spot, ref m_looked, dt)) return true;
            m_v.StopMoving();
            var got = new List<string>();
            int n = ChestUtil.TakeReserved(m_chest, m_v.Pack, id, got);
            if (n > 0)
            {
                m_v.SetStatus("got " + string.Join(", ", got) + " from the Blacksmith");
                m_v.EquipBest();
            }
            m_chest = null;
            m_next = Time.time + (n > 0 ? 2f : 20f); // no room in the pack: try again later
            return n > 0;
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
    internal static class Container_Interact_Pickup_Patch
    {
        // Arguments by position, so a renamed parameter in a game update can't break the patch.
        private static bool Prefix(Container __instance, Humanoid __0, bool __1, ref bool __result)
        {
            if (__1 || Pickup.Choosing == null) return true;
            if (!Pickup.TryChoose(__instance, __0)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
    internal static class Container_GetHoverText_Pickup_Patch
    {
        private static void Postfix(Container __instance, ref string __result)
        {
            RoleSign choosing = Pickup.Choosing;
            if (choosing != null)
            {
                __result += $"\n[<color=yellow><b>{Loc.Of("$KEY_Use")}</b></color>] Set as pickup chest";
                return;
            }
            RoleSign sign = RoleSign.Owning(__instance.transform.position);
            if (!Pickup.HasPickup(sign) || Pickup.ChestOf(sign) != __instance) return;
            var waiting = new List<string>();
            if (__instance.GetInventory() != null)
                foreach (ItemDrop.ItemData it in __instance.GetInventory().GetAllItems())
                    if (Pickup.Reserved(it) && waiting.Count < 4)
                    {
                        it.m_customData.TryGetValue(Pickup.K_ForName, out string who);
                        waiting.Add($"{Loc.Of(it.m_shared.m_name)} for {who ?? "a villager"}");
                    }
            __result += $"\n<color=#bbbbbb>{RoleSign.RoleName(sign.CurrentRole)}'s pickup chest" +
                        (waiting.Count > 0 ? ": " + string.Join(", ", waiting) : "") + "</color>";
        }
    }
}
