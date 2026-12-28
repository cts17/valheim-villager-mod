using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>One line of the Tavern menu or the Blacksmith's armory: something the settlement can keep made.</summary>
    internal class KeepEntry
    {
        public string Prefab = "";
        public string Name = "";
        public string Group = "";
        public string Detail = "";
        public float Sort;          // weakest first, within its group
        public float GroupSort;     // groups in this order
        public Recipe Recipe;       // made at a crafting station (null: cooked on a cooking station or baked in an oven)
        public string RawPrefab;    // cooked: what goes on the station
        public string RawName;
        public string StationName;  // cooked: the station it's cooked on
    }

    /// <summary>
    /// What the Tavern menu and the Blacksmith's armory windows list, and what each line's status is. Both lists are
    /// kept on their building's sign (the same Item:amount list the sign has always held), so the cook and the smith read
    /// them as before.
    /// </summary>
    internal static class KeepLists
    {
        public const int FoodDefault = 20, SmithDefault = 3, MeadDefault = 10, MarketDefault = 0;

        public static int DefaultAmount(RoleSign.Role r) =>
            r == RoleSign.Role.Tavern ? FoodDefault : r == RoleSign.Role.Brewery ? MeadDefault : r == RoleSign.Role.Market ? MarketDefault : SmithDefault;

        /// <summary>How much one press of + or - changes an amount.</summary>
        public static int Step(RoleSign.Role r) => RoleSign.IsArmory(r) ? 1 : 5;

        /// <summary>The smallest amount (the market's "keep back" may be none).</summary>
        public static int MinAmount(RoleSign.Role r) => r == RoleSign.Role.Market ? 0 : 1;

        /// <summary>
        /// Every list on the settlement's signs of this role, merged (the larger amount wins). Empty when no such
        /// sign has a list. Built new on each call. The meads are on the Tavern's sign while there's no Brewery.
        /// </summary>
        public static Dictionary<string, int> SignList(Settlement s, RoleSign.Role role)
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (s == null) return d;
            RoleSign.Role on = role == RoleSign.Role.Brewery && !s.HasRole(role) ? RoleSign.Role.Tavern : role;
            foreach (RoleSign sign in s.Signs)
            {
                if (!sign || sign.CurrentRole != on) continue;
                string text = sign.ListText(role);
                if (text.Length == 0) continue;
                foreach (var kv in on == role ? sign.ListOrDefault() : VillagerConfig.ParseTargets(text))
                    if (!d.TryGetValue(kv.Key, out int n) || kv.Value > n) d[kv.Key] = kv.Value;
            }
            return d;
        }

        /// <summary>The Tavern sign a player has set a menu on, or null.</summary>
        public static RoleSign TavernMenu(Settlement s)
        {
            if (s == null) return null;
            for (int i = 0; i < s.Signs.Count; i++) // a loop, not LINQ
                if (s.Signs[i] && s.Signs[i].CurrentRole == RoleSign.Role.Tavern && s.Signs[i].TargetsText.Length > 0) return s.Signs[i];
            return null;
        }

        // ---------- the Brewery's meads ----------

        private static readonly List<Fermenter> s_fermenters = new List<Fermenter>();
        private static ZNetScene s_fermentersOf;

        private static List<Fermenter> Fermenters()
        {
            ZNetScene zs = ZNetScene.instance;
            if (zs == null || ReferenceEquals(zs, s_fermentersOf)) return s_fermenters;
            s_fermentersOf = zs;
            s_fermenters.Clear();
            foreach (GameObject go in zs.m_prefabs)
            {
                if (go == null) continue;
                Fermenter f = go.GetComponent<Fermenter>();
                if (f != null && f.m_conversion != null && f.m_conversion.Count > 0) s_fermenters.Add(f);
            }
            return s_fermenters;
        }

        private const string Beers = "Beers";

        /// <summary>Every mead a fermenter makes whose base or mead this player has discovered.</summary>
        public static List<KeepEntry> Meads(Player p)
        {
            var list = new List<KeepEntry>();
            if (p == null || ObjectDB.instance == null) return list;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Fermenter f in Fermenters())
                foreach (Fermenter.ItemConversion c in f.m_conversion)
                {
                    if (!c.m_from || !c.m_to) continue;
                    string prefab = c.m_to.gameObject.name;
                    ItemDrop.ItemData.SharedData sh = c.m_to.m_itemData.m_shared, bsh = c.m_from.m_itemData.m_shared;
                    if (seen.Contains(prefab)) continue;
                    if (!p.IsMaterialKnown(sh.m_name) && !p.IsMaterialKnown(bsh.m_name) && !p.IsRecipeKnown(bsh.m_name)) continue;
                    seen.Add(prefab);
                    bool food = IsFood(sh), beer = HomeMenu.IsBeer(prefab);
                    list.Add(new KeepEntry
                    {
                        Prefab = prefab, Name = Loc.Of(sh.m_name), Group = beer ? Beers : food ? "Meads to eat" : "Other meads",
                        GroupSort = beer ? -1f : food ? 1f : 0f, Detail = $"{c.m_producedItems} from a fermenter",
                        Sort = sh.m_value, RawPrefab = c.m_from.gameObject.name, RawName = Loc.Of(bsh.m_name), StationName = Loc.Of(f.m_name)
                    });
                }
            foreach (HomeBeer b in HomeMenu.Beers) // and the one that needs no fermenter
            {
                Recipe r = b.BasePrefab.Length > 0 ? null : CraftUtil.RecipeFor(b.Prefab);
                if (r == null || !seen.Add(b.Prefab)) continue;
                string name = r.m_item.m_itemData.m_shared.m_name;
                if (p.IsRecipeKnown(name) || p.IsMaterialKnown(name))
                    list.Add(new KeepEntry { Prefab = b.Prefab, Name = Loc.Of(name), Recipe = r, Group = Beers, GroupSort = -1f, Detail = $"{r.m_amount} at a time, {Loc.Of(r.m_craftingStation.m_name)}" });
            }
            list.Sort((a, b) => a.GroupSort != b.GroupSort ? a.GroupSort.CompareTo(b.GroupSort) : string.CompareOrdinal(a.Name, b.Name));
            return list;
        }

        // ---------- the Market's goods ----------

        /// <summary>What the market can sell: everything in the settlement's chests with a price, and anything already listed.</summary>
        public static List<KeepEntry> MarketGoods(Settlement s, ICollection<string> listed)
        {
            var list = new List<KeepEntry>();
            if (s == null || ObjectDB.instance == null) return list;
            var keys = new HashSet<string>(s.Stock().Keys, StringComparer.OrdinalIgnoreCase);
            if (listed != null) foreach (string k in listed) keys.Add(k);
            foreach (string key in keys)
            {
                GameObject go = ObjectDB.instance.GetItemPrefab(key);
                ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
                if (d == null) continue;
                float price = TraderShop.SellPrice(key);
                bool on = listed != null && listed.Contains(key);
                if (price <= 0f && !on) continue;
                ItemDrop.ItemData.SharedData sh = d.m_itemData.m_shared;
                ItemDrop.ItemData.ItemType t = sh.m_itemType;
                string group; float gs;
                if (IsArmor(t) || IsWeapon(t) || t == ItemDrop.ItemData.ItemType.Shield || t == ItemDrop.ItemData.ItemType.Tool) { group = "Gear"; gs = 2f; }
                else if (t == ItemDrop.ItemData.ItemType.Consumable) { group = "Food, meads"; gs = 1f; }
                else if (t == ItemDrop.ItemData.ItemType.Material) { group = "Materials"; gs = 0f; }
                else { group = "Other"; gs = 3f; }
                list.Add(new KeepEntry
                {
                    Prefab = key, Name = Loc.Of(sh.m_name), Group = group, GroupSort = gs, Sort = price,
                    Detail = price > 0f ? $"sells for {price:0} each" : "no price"
                });
            }
            list.Sort((a, b) => a.GroupSort != b.GroupSort ? a.GroupSort.CompareTo(b.GroupSort) : string.CompareOrdinal(a.Name, b.Name));
            return list;
        }

        // ---------- the Tavern menu ----------

        private static readonly List<CookingStation> s_cookers = new List<CookingStation>();
        private static ZNetScene s_cookersOf;

        /// <summary>Every kind of cooking station and oven in the game (their prefabs), looked up once per world.</summary>
        private static List<CookingStation> Cookers()
        {
            ZNetScene zs = ZNetScene.instance;
            if (zs == null) return s_cookers;
            if (ReferenceEquals(zs, s_cookersOf)) return s_cookers;
            s_cookersOf = zs;
            s_cookers.Clear();
            foreach (GameObject go in zs.m_prefabs)
            {
                if (go == null) continue;
                CookingStation cs = go.GetComponent<CookingStation>();
                if (cs != null && cs.m_conversion != null && cs.m_conversion.Count > 0) s_cookers.Add(cs);
            }
            return s_cookers;
        }

        private static bool IsFood(ItemDrop.ItemData.SharedData sh) =>
            sh != null && sh.m_itemType == ItemDrop.ItemData.ItemType.Consumable && (sh.m_food > 0f || sh.m_foodStamina > 0f || sh.m_foodEitr > 0f);

        private static string FoodDetail(ItemDrop.ItemData.SharedData sh)
        {
            string s = $"Health {sh.m_food:0}, stamina {sh.m_foodStamina:0}";
            if (sh.m_foodEitr > 0f) s += $", eitr {sh.m_foodEitr:0}";
            if (sh.m_foodBurnTime > 0f) s += $", lasts {sh.m_foodBurnTime / 60f:0} min";
            return s;
        }

        /// <summary>Every food this player has discovered that a cook can make: meals from known recipes at the cook's stations, and what cooking stations and ovens turn into food.</summary>
        public static List<KeepEntry> Menu(Player p)
        {
            var list = new List<KeepEntry>();
            if (p == null || ObjectDB.instance == null) return list;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Recipe r in CraftUtil.Makeable)
            {
                if (!VillagerConfig.CookStationSet.Contains(r.m_craftingStation.m_name)) continue;
                ItemDrop.ItemData.SharedData sh = r.m_item.m_itemData.m_shared;
                string prefab = CraftUtil.Prefab(r.m_item);
                if (!IsFood(sh) || prefab.StartsWith("Feast") || !p.IsRecipeKnown(sh.m_name) || !seen.Add(prefab)) continue;
                list.Add(new KeepEntry
                {
                    Prefab = prefab, Name = Loc.Of(sh.m_name), Recipe = r,
                    Group = Loc.Of(r.m_craftingStation.m_name), Detail = FoodDetail(sh),
                    Sort = sh.m_food + sh.m_foodStamina + sh.m_foodEitr
                });
            }
            foreach (CookingStation cs in Cookers())
            {
                foreach (CookingStation.ItemConversion conv in cs.m_conversion)
                {
                    if (!conv.m_from || !conv.m_to) continue;
                    ItemDrop.ItemData.SharedData sh = conv.m_to.m_itemData.m_shared;
                    string prefab = conv.m_to.gameObject.name;
                    if (!IsFood(sh) || seen.Contains(prefab)) continue;
                    string rawName = conv.m_from.m_itemData.m_shared.m_name;
                    if (!p.IsMaterialKnown(sh.m_name) && !p.IsMaterialKnown(rawName) && !(HomeMenu.IsDish(prefab) && p.IsRecipeKnown(rawName))) continue;
                    seen.Add(prefab);
                    list.Add(new KeepEntry
                    {
                        Prefab = prefab, Name = Loc.Of(sh.m_name), Group = Loc.Of(cs.m_name), Detail = FoodDetail(sh),
                        Sort = sh.m_food + sh.m_foodStamina + sh.m_foodEitr,
                        RawPrefab = conv.m_from.gameObject.name, RawName = Loc.Of(conv.m_from.m_itemData.m_shared.m_name),
                        StationName = Loc.Of(cs.m_name)
                    });
                }
            }
            Finish(list);
            return list;
        }

        // ---------- the Blacksmith's armory ----------

        private static readonly ItemDrop.ItemData.ItemType[] s_armorOrder =
        {
            ItemDrop.ItemData.ItemType.Helmet, ItemDrop.ItemData.ItemType.Chest, ItemDrop.ItemData.ItemType.Legs, ItemDrop.ItemData.ItemType.Shoulder
        };

        private static bool IsArmor(ItemDrop.ItemData.ItemType t) => Array.IndexOf(s_armorOrder, t) >= 0;

        private static bool IsWeapon(ItemDrop.ItemData.ItemType t) =>
            t == ItemDrop.ItemData.ItemType.OneHandedWeapon || t == ItemDrop.ItemData.ItemType.TwoHandedWeapon
            || t == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft || t == ItemDrop.ItemData.ItemType.Bow;

        private static string Title(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>Gear this player knows how to make at the Blacksmith's stations: armor by set, then capes, shields, weapons and tools.</summary>
        public static List<KeepEntry> Armory(Player p, bool benchOnly = false)
        {
            var list = new List<KeepEntry>();
            if (p == null || ObjectDB.instance == null) return list;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var setArmor = new Dictionary<string, float>();
            foreach (Recipe r in CraftUtil.Makeable)
            {
                if (VillagerConfig.CookStationSet.Contains(r.m_craftingStation.m_name)) continue;
                if (benchOnly && !BlacksmithJob.AtBench(r)) continue; // the Tannery lists workbench gear only
                ItemDrop.ItemData item = r.m_item.m_itemData;
                ItemDrop.ItemData.SharedData sh = item.m_shared;
                ItemDrop.ItemData.ItemType t = sh.m_itemType;
                bool armor = IsArmor(t), weapon = IsWeapon(t), shield = t == ItemDrop.ItemData.ItemType.Shield, tool = t == ItemDrop.ItemData.ItemType.Tool;
                if (!armor && !weapon && !shield && !tool) continue;
                string prefab = CraftUtil.Prefab(r.m_item);
                if (!p.IsRecipeKnown(sh.m_name) || !seen.Add(prefab)) continue;
                var e = new KeepEntry { Prefab = prefab, Name = Loc.Of(sh.m_name), Recipe = r };
                if (armor)
                {
                    e.Detail = $"Armor {sh.m_armor:0}";
                    e.Sort = Array.IndexOf(s_armorOrder, t) * 1000f + sh.m_armor;
                    if (!string.IsNullOrEmpty(sh.m_setName))
                    {
                        e.Group = Title(sh.m_setName) + " set";
                        setArmor.TryGetValue(e.Group, out float a);
                        setArmor[e.Group] = a + sh.m_armor;
                    }
                    else if (t == ItemDrop.ItemData.ItemType.Shoulder) { e.Group = "Capes"; e.GroupSort = 10000f; }
                    else { e.Group = "Other armor"; e.GroupSort = 10001f; }
                }
                else if (shield) { e.Group = "Shields"; e.GroupSort = 10002f; e.Detail = $"Block {sh.m_blockPower:0}"; e.Sort = sh.m_blockPower; }
                else if (weapon)
                {
                    float dmg = item.GetDamage().GetTotalDamage();
                    e.Group = "Weapons"; e.GroupSort = 10003f; e.Detail = $"Damage {dmg:0}"; e.Sort = dmg;
                }
                else { e.Group = "Tools"; e.GroupSort = 10004f; e.Detail = sh.m_toolTier > 0 ? $"Tier {sh.m_toolTier}" : ""; e.Sort = sh.m_toolTier; }
                list.Add(e);
            }
            // Sets in the order they come in the game: weakest first.
            foreach (KeepEntry e in list) if (setArmor.TryGetValue(e.Group, out float a)) e.GroupSort = a;
            list.Sort((a, b) => a.GroupSort != b.GroupSort ? a.GroupSort.CompareTo(b.GroupSort)
                : a.Group != b.Group ? string.CompareOrdinal(a.Group, b.Group) : a.Sort.CompareTo(b.Sort));
            return list;
        }

        /// <summary>Groups ordered by their weakest member, then each group weakest first.</summary>
        private static void Finish(List<KeepEntry> list)
        {
            var groupMin = new Dictionary<string, float>();
            foreach (KeepEntry e in list)
                if (!groupMin.TryGetValue(e.Group, out float m) || e.Sort < m) groupMin[e.Group] = e.Sort;
            foreach (KeepEntry e in list) e.GroupSort = groupMin[e.Group];
            list.Sort((a, b) => a.GroupSort != b.GroupSort ? a.GroupSort.CompareTo(b.GroupSort)
                : a.Group != b.Group ? string.CompareOrdinal(a.Group, b.Group) : a.Sort.CompareTo(b.Sort));
        }

        // ---------- stock and status ----------

        /// <summary>The chests inside Blacksmith and Tannery buildings.</summary>
        public static List<Container> ArmoryChests(Settlement s)
        {
            List<Container> chests = s.ChestsIn(RoleSign.Role.Blacksmith);
            foreach (Container c in s.ChestsIn(RoleSign.Role.Tannery)) if (!chests.Contains(c)) chests.Add(c);
            return chests;
        }

        /// <summary>What the armory holds: the chests inside Blacksmith buildings (every chest when there are none), by prefab.</summary>
        public static Dictionary<string, int> ArmoryStock(Settlement s)
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<Container> chests = ArmoryChests(s);
            // the ones someone is looking through count too: what's in them isn't gone
            foreach (Container c in s.OpenChests())
                if (c && s.BuildingOfChest(c) is RoleSign b && RoleSign.IsArmory(b.CurrentRole)) chests.Add(c);
            if (chests.Count == 0) chests = s.Chests().Concat(s.OpenChests()).ToList();
            foreach (Container c in chests)
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                {
                    string n = ItemUtil.PrefabName(it);
                    d.TryGetValue(n, out int x);
                    d[n] = x + it.m_stack;
                }
            return d;
        }

        /// <summary>One line on what stands in the way, with its colour: can make, short of what, or a missing station.</summary>
        public static string Status(KeepEntry e, Settlement s, RoleSign.Role role, Vector3 near, Dictionary<string, int> have,
                                    Dictionary<string, int> stock, out Color colour)
        {
            if (role == RoleSign.Role.Market)
            {
                stock.TryGetValue(e.Prefab, out int n);
                colour = n > 0 ? UiKit.Green : UiKit.Yellow;
                return n > 0 ? $"{n} in stock" : "none in stock";
            }
            if (role == RoleSign.Role.Brewery && e.Recipe == null)
            {
                bool any = false;
                foreach (Fermenter f in s.PiecesWith<Fermenter>()) if (f) { any = true; break; }
                if (!any) { colour = UiKit.Red; return $"needs a {e.StationName}"; }
                stock.TryGetValue(e.RawPrefab ?? "", out int bases);
                if (bases > 0) { colour = UiKit.Green; return $"can brew ({bases} {e.RawName} in stock)"; }
                Recipe r = CraftUtil.RecipeFor(e.RawPrefab ?? "");
                if (r == null) { colour = UiKit.Yellow; return $"no {e.RawName} in stock"; }
                if (!CraftUtil.Affordable(r, have)) { colour = UiKit.Yellow; return $"{e.RawName} is short of " + CraftUtil.ShortText(r, have, s: s); }
                colour = UiKit.Green;
                return $"needs {e.RawName}";
            }
            if (e.Recipe != null)
            {
                if (CraftUtil.StationFor(s, e.Recipe, near, role) == null && (role != RoleSign.Role.Brewery || CraftUtil.StationFor(s, e.Recipe, near) == null))
                {
                    colour = UiKit.Red;
                    return $"needs {CraftUtil.StationText(e.Recipe)} in the {RoleSign.RoleName(role)}";
                }
                if (!CraftUtil.Affordable(e.Recipe, have))
                {
                    colour = UiKit.Yellow;
                    return "short of " + CraftUtil.ShortText(e.Recipe, have, s: s);
                }
                colour = UiKit.Green;
                return "can make";
            }
            bool station = false;
            foreach (CookingStation cs in s.PiecesWith<CookingStation>())
            {
                if (!cs) continue;
                if (s.HasRole(RoleSign.Role.Tavern))
                {
                    RoleSign b = s.BuildingAt(cs.transform.position);
                    if (b == null || b.CurrentRole != RoleSign.Role.Tavern) continue;
                }
                foreach (CookingStation.ItemConversion conv in cs.m_conversion)
                    if (conv.m_to && conv.m_to.gameObject.name == e.Prefab) { station = true; break; }
                if (station) break;
            }
            if (!station)
            {
                colour = UiKit.Red;
                return $"needs a {e.StationName} in the Tavern";
            }
            stock.TryGetValue(e.RawPrefab ?? "", out int raw);
            if (raw > 0) { colour = UiKit.Green; return $"can cook ({raw} {e.RawName} in stock)"; }
            if (CraftUtil.RecipeFor(e.RawPrefab ?? "") != null || HomeFoods.HandRecipe(e.RawPrefab) != null) { colour = UiKit.Green; return $"needs {e.RawName}"; }
            colour = UiKit.Yellow;
            return $"no {e.RawName} in stock";
        }
    }
}
