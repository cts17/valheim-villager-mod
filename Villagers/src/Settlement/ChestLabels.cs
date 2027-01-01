using System.Collections.Generic;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// Chest labels. Use an item on a settlement chest to label it for that item (up to 4, the same gesture as a
    /// seed on the Field gate; the same item again takes the label off). Workers store labelled items there first and put
    /// nothing else in it. A chest with no label that holds one kind of thing only counts as that thing's chest: others go
    /// there last. Shift+E keeps a chest for you: workers neither take from it nor store in it. In a
    /// Tavern, Shift+E goes on to set it aside for guests: a chest for a villager who sleeps there (Houses.PairChest).
    /// Opening the chest shows all of it in a panel beside it (ChestPanel).
    ///
    /// In that panel it can also be made a drop-off chest, which workers empty into the others (DropOff).
    ///
    /// Kept on the chest (vlg_labels: prefab names, comma-separated; vlg_mine: the player's id; vlg_guests; vlg_dropoff).
    /// </summary>
    internal static class ChestLabels
    {
        internal static readonly int K_Labels = "vlg_labels".GetStableHashCode();
        internal static readonly int K_Mine = "vlg_mine".GetStableHashCode();
        internal static readonly int K_Guests = "vlg_guests".GetStableHashCode();
        internal static readonly int K_DropOff = "vlg_dropoff".GetStableHashCode();
        public const int Max = 4;

        public static bool On => VillagerConfig.ChestLabels == null || VillagerConfig.ChestLabels.Value;

        private static ZDO Zdo(Container c) => c != null && c.m_nview != null && c.m_nview.IsValid() ? c.m_nview.GetZDO() : null;

        // Labels read once per text change, not split on every ask.
        private static readonly Dictionary<string, List<string>> s_split = new Dictionary<string, List<string>>();
        private static readonly List<string> s_none = new List<string>();

        public static List<string> Labels(Container c)
        {
            if (IsDropOff(c)) return s_none; // anything goes in there
            ZDO z = Zdo(c);
            string t = z != null ? z.GetString(K_Labels, "") : "";
            if (t.Length == 0) return s_none;
            if (!s_split.TryGetValue(t, out List<string> l))
            {
                if (s_split.Count > 500) s_split.Clear();
                l = new List<string>();
                foreach (string x in t.Split(',')) if (x.Length > 0) l.Add(x);
                s_split[t] = l;
            }
            return l;
        }

        /// <summary>A player's own chest (Shift+E): workers leave it alone.</summary>
        public static bool IsKept(Container c)
        {
            ZDO z = Zdo(c);
            return z != null && z.GetLong(K_Mine, 0L) != 0L;
        }

        /// <summary>Set aside for the villagers who sleep in the Tavern. It only counts in one.</summary>
        public static bool IsGuest(Container c)
        {
            ZDO z = On ? Zdo(c) : null;
            return z != null && z.GetBool(K_Guests, false);
        }

        /// <summary>You leave things in it, and workers put them away in the other chests (DropOff).</summary>
        public static bool IsDropOff(Container c)
        {
            ZDO z = On ? Zdo(c) : null;
            return z != null && z.GetBool(K_DropOff, false);
        }

        private static bool InTavern(Container c)
        {
            RoleSign s = RoleSign.Owning(c.transform.position);
            return VillagerConfig.Houses.Value && s != null && s.CurrentRole == RoleSign.Role.Tavern;
        }

        /// <summary>The one kind of thing an unlabelled chest holds (its prefab name), or null when it holds none or several.</summary>
        public static string SoleKind(Container c)
        {
            Inventory inv = c != null ? c.GetInventory() : null;
            if (inv == null || inv.NrOfItems() == 0 || IsDropOff(c) || Labels(c).Count > 0) return null;
            string kind = null;
            foreach (ItemDrop.ItemData it in inv.GetAllItems())
            {
                string n = ItemUtil.PrefabName(it);
                if (kind == null) kind = n;
                else if (kind != n) return null;
            }
            return kind;
        }

        /// <summary>This chest is labelled for the item, or holds that item alone.</summary>
        public static bool IsFor(Container c, ItemDrop.ItemData it)
        {
            if (!On || it == null) return false;
            string n = ItemUtil.PrefabName(it);
            List<string> l = Labels(c);
            if (l.Count > 0) return l.Contains(n);
            return SoleKind(c) == n;
        }

        /// <summary>
        /// What a worker may put in this chest, from what they carry: a labelled chest takes only its items; a chest of one
        /// kind takes only that kind, unless none of what they carry is that kind (then it's the last place left).
        /// </summary>
        public static System.Func<ItemDrop.ItemData, bool> Allows(Container c, IEnumerable<ItemDrop.ItemData> carrying)
        {
            if (!On) return null;
            List<string> l = Labels(c);
            if (l.Count > 0) return it => l.Contains(ItemUtil.PrefabName(it));
            string sole = SoleKind(c);
            if (sole == null) return null;
            foreach (ItemDrop.ItemData it in carrying)
                if (ItemUtil.PrefabName(it) == sole) return x => ItemUtil.PrefabName(x) == sole;
            return null;
        }

        /// <summary>0: labelled or one-kind for something carried; 1: a plain chest; 2: one kind of something else (last); -1: labelled for other things.</summary>
        public static int Fit(Container c, List<ItemDrop.ItemData> carrying)
        {
            if (!On) return 1;
            List<string> l = Labels(c);
            if (l.Count > 0)
            {
                foreach (ItemDrop.ItemData it in carrying) if (l.Contains(ItemUtil.PrefabName(it))) return 0;
                return -1;
            }
            string sole = SoleKind(c);
            if (sole == null) return 1;
            foreach (ItemDrop.ItemData it in carrying) if (ItemUtil.PrefabName(it) == sole) return 0;
            return 2;
        }

        /// <summary>A chest in a settlement that a player built (not a dining table, a villager's pack, a ship's hold), open just now or not.</summary>
        internal static bool CanLabel(Container c) =>
            On && ChestUtil.IsChest(c) && !DiningTable.Is(c) && !MissingPieces.IsDrawer(c) && SettlementBanner.FindCovering(c.transform.position) != null;

        private static bool Labellable(Container c) =>
            On && ChestUtil.IsUsableChest(c) && !DiningTable.Is(c) && SettlementBanner.FindCovering(c.transform.position) != null;

        // ---------- from the panel beside the chest, while you have it open ----------

        internal enum Who { Everyone, Me, Guest, DropOff }

        internal static Who WhoFor(Container c) => IsKept(c) ? Who.Me : IsDropOff(c) ? Who.DropOff : InTavern(c) && IsGuest(c) ? Who.Guest : Who.Everyone;
        internal static bool MayHaveGuest(Container c) => InTavern(c);

        /// <summary>Not in a House, nor a villager's own: workers don't go in those.</summary>
        internal static bool MayDropOff(Container c)
        {
            RoleSign s = RoleSign.Owning(c.transform.position);
            if (s != null && s.CurrentRole == RoleSign.Role.House) return false;
            ZDOID id = Houses.IdOf(c);
            return Houses.OwnerOfChest(id) == null && Kept.ChestOf(id) == null;
        }

        /// <summary>Kept by another player, so only they can change it.</summary>
        internal static bool KeptByOther(Container c, Player p)
        {
            ZDO z = Zdo(c);
            long keeper = z != null ? z.GetLong(K_Mine, 0L) : 0L;
            return keeper != 0L && keeper != p.GetPlayerID();
        }

        private static bool MayChange(Container c, Player p)
        {
            if (!CanLabel(c) || KeptByOther(c, p) || !PrivateArea.CheckAccess(c.transform.position)) return false;
            if (!c.m_nview.IsOwner()) c.m_nview.ClaimOwnership();
            return true;
        }

        internal static void SetWho(Container c, Player p, Who who)
        {
            if (!MayChange(c, p) || (who == Who.Guest && !InTavern(c)) || (who == Who.DropOff && !MayDropOff(c))) return;
            Zdo(c).Set(K_Mine, who == Who.Me ? p.GetPlayerID() : 0L);
            Zdo(c).Set(K_Guests, who == Who.Guest);
            Zdo(c).Set(K_DropOff, who == Who.DropOff);
        }

        /// <summary>Puts a label on or takes it off. False when there's no room for another.</summary>
        internal static bool SetLabel(Container c, Player p, string prefab, bool on)
        {
            if (!MayChange(c, p)) return true;
            var l = new List<string>(Labels(c));
            if (!on) l.Remove(prefab);
            else if (l.Count >= Max) return false;
            else if (!l.Contains(prefab)) l.Add(prefab);
            Zdo(c).Set(K_Labels, string.Join(",", l));
            return true;
        }

        internal static void ClearLabels(Container c, Player p) { if (MayChange(c, p)) Zdo(c).Set(K_Labels, ""); }

        internal static bool Toggle(Container c, Player p, ItemDrop.ItemData it)
        {
            if (!Labellable(c) || it == null) return false;
            if (!PrivateArea.CheckAccess(c.transform.position)) return true; // behind a ward that doesn't let you: nothing happens
            if (IsDropOff(c)) { p.Message(MessageHud.MessageType.Center, "A drop-off chest takes anything"); return true; }
            if (!ChestUtil.Claim(c, wait: false)) return false; // your own click: at once
            string n = ItemUtil.PrefabName(it);
            var l = new List<string>(Labels(c));
            string name = Loc.Of(it.m_shared.m_name);
            if (l.Remove(n)) p.Message(MessageHud.MessageType.Center, $"{name}: label off");
            else
            {
                if (l.Count >= Max) { p.Message(MessageHud.MessageType.Center, $"{Max} labels at most"); return true; }
                l.Add(n);
                p.Message(MessageHud.MessageType.Center, $"Workers store {name} here");
                Hugin.Tip(Hugin.ChestLabel);
            }
            Zdo(c).Set(K_Labels, string.Join(",", l));
            return true;
        }

        internal static bool ToggleKept(Container c, Player p)
        {
            if (!Labellable(c)) return false;
            if (!PrivateArea.CheckAccess(c.transform.position)) return true; // as above
            long keeper = Zdo(c).GetLong(K_Mine, 0L);
            if (keeper != 0L && keeper != p.GetPlayerID())
            {
                p.Message(MessageHud.MessageType.Center, "Someone else's chest");
                return true;
            }
            if (!ChestUtil.Claim(c, wait: false)) return false; // your own click: at once
            ZDO z = Zdo(c);
            if (IsDropOff(c))
            {
                z.Set(K_DropOff, false);
                p.Message(MessageHud.MessageType.Center, "For everyone");
                return true;
            }
            bool kept = keeper != 0L;
            // shared, kept for you, and in a Tavern for guests, then shared again
            bool wasGuests = InTavern(c) && IsGuest(c), guests = kept && InTavern(c);
            z.Set(K_Mine, kept || wasGuests ? 0L : p.GetPlayerID());
            bool shared = kept ? !guests : wasGuests;
            z.Set(K_Guests, guests);
            p.Message(MessageHud.MessageType.Center, shared ? "For everyone"
                : guests ? "For a guest" : "Yours");
            return true;
        }

        internal static string Hover(Container c)
        {
            if (!Labellable(c)) return "";
            var sb = new System.Text.StringBuilder();
            bool tavern = InTavern(c), guest = tavern && IsGuest(c), drop = IsDropOff(c);
            bool kept = IsKept(c), yours = kept && Player.m_localPlayer != null && Zdo(c).GetLong(K_Mine, 0L) == Player.m_localPlayer.GetPlayerID();
            if (kept) sb.Append(yours ? "\n<color=#ffaa55>Yours</color>" : "\n<color=#ffaa55>Someone else's</color>");
            else if (drop)
            {
                sb.Append("\n<color=#ffaa55>Drop-off</color>");
                List<string> stuck = DropOff.Stuck(c);
                if (stuck.Count > 0) sb.Append("\nNo room for ").Append(stuck.Count > 3 ? stuck.Count + " items" : string.Join(", ", stuck.ConvertAll(UiKit.ItemName)));
            }
            else if (guest) sb.Append("\n<color=#ffaa55>For a guest</color>");
            else
            {
                List<string> l = Labels(c);
                if (l.Count > 0)
                {
                    var names = new List<string>();
                    foreach (string n in l) names.Add(UiKit.ItemName(n));
                    sb.Append("\n<color=#9fd4ff>").Append(string.Join(", ", names)).Append("</color>"); // the items alone, light blue
                }
                else
                {
                    string sole = SoleKind(c);
                    if (sole != null) sb.Append("\n<color=#89cff0>").Append(UiKit.ItemName(sole)).Append("</color>"); // the item alone, baby blue
                }
            }
            if (!MissingPieces.IsDrawer(c) && (yours || !kept)) // a drawer's Shift+E edits its sign
                sb.Append("\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] ").Append(kept ? (tavern ? "For a guest" : "For everyone") : guest || drop ? "For everyone" : "For me");
            return sb.ToString();
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.UseItem))]
    internal static class Container_UseItem_Labels
    {
        private static bool Prefix(Container __instance, Humanoid __0, ItemDrop.ItemData __1, ref bool __result)
        {
            if (!(__0 is Player p) || p != Player.m_localPlayer || __1 == null) return true;
            if (!ChestLabels.Toggle(__instance, p, __1)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
    internal static class Container_Interact_Keep
    {
        private static bool Prefix(Container __instance, Humanoid __0, bool __1, bool __2, ref bool __result)
        {
            if (!__2 || __1 || !(__0 is Player p) || p != Player.m_localPlayer) return true;
            if (!ChestLabels.ToggleKept(__instance, p)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
    internal static class Container_GetHoverText_Labels
    {
        private static void Postfix(Container __instance, ref string __result)
        {
            try
            {
                string extra = ChestLabels.Hover(__instance);
                if (extra.Length > 0) __result += Localization.instance.Localize(extra);
                if (extra.Length > 0) Hugin.Tip(Hugin.Chest);
            }
            catch (System.Exception e) { VLog.Once("chest-hover", "Villagers: a chest's label hover failed: " + e.Message); }
        }
    }
}
