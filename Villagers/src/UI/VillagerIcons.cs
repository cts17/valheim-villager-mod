using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.60.7: a picture for each villager on the maps, from the game's own item icons: a worker's job (an axe for a
    /// woodcutter, a pickaxe for a miner...), or a follower's combat role (a sword, a shield, arrows, a staff, a mead).
    /// </summary>
    internal static class VillagerIcons
    {
        private static readonly string[] JobItems =
        {
            "SpearFlint",      // Guard
            "AxeStone",        // Woodcutter
            "PickaxeAntler",   // Miner
            "Raspberry",       // Gatherer
            "Coal",            // Stoker
            "Coins",           // Trader
            "Cultivator",      // Farmer
            "CookedMeat",      // Cook
            "Hammer",          // Repairer
            "Bronze",          // Blacksmith
            "Bow",             // Hunter
            "FishingRod",      // Fisher
            "TrophyBoar",      // Herder
            "Honey",           // Brewer
            "Amber",           // Steward
            "MeadHealthMinor", // Healer (0.73.0)
        };

        private static readonly string[] RoleItems =
        {
            "SwordBronze",     // Melee
            "ShieldWood",      // Tank
            "ArrowWood",       // Archer
            "StaffFireball",   // Mage
            "MeadHealthMinor", // Healer
        };

        private static readonly Dictionary<string, Sprite> s_cache = new Dictionary<string, Sprite>();

        public static Sprite Item(string prefab)
        {
            if (string.IsNullOrEmpty(prefab)) return null;
            if (s_cache.TryGetValue(prefab, out Sprite s) && s != null) return s;
            s = UiKit.ItemIcon(prefab);
            if (s != null) s_cache[prefab] = s;
            return s;
        }

        public static string ItemFor(int mode, int job, int role) =>
            mode == (int)Villager.Mode.Work
                ? JobItems[Mathf.Clamp(job, 0, JobItems.Length - 1)]
                : RoleItems[Mathf.Clamp(role, 0, RoleItems.Length - 1)];

        /// <summary>The icon for a villager in this mode, job and combat role; null when the game has no such item.</summary>
        public static Sprite For(int mode, int job, int role) => Item(ItemFor(mode, job, role));

        public static Sprite For(Villager v) =>
            v == null ? null : For((int)v.CurrentMode, (int)v.Job, (int)CombatRole.Chosen(v));

        // ---------- 0.94.0: more icons for the panels ----------

        /// <summary>A job's icon (as on the map and in the job picker).</summary>
        public static Sprite Job(Villager.JobType j) => For((int)Villager.Mode.Work, (int)j, 0);

        /// <summary>A fighting role's icon.</summary>
        public static Sprite Role(CombatRole.Role r) => For((int)Villager.Mode.Follow, 0, (int)r);

        // 0.108.0 / 0.109.0: the pictures for orders, shared by the wheel and the panels (see Find for the format).
        internal const string Follow = "piece:piece_banner01|piece:piece_banner02|piece:piece_banner03";
        internal const string Wait = "piece:piece_chair|piece:piece_chair01|piece:bed";
        internal const string WorkHere = "Hammer";
        internal const string Bed = "piece:bed|piece:piece_bed02";

        /// <summary>0.109.0: a work area's picture on the zones map: the item of the job that works it, so a marker
        /// matches the icons of the villagers working there.</summary>
        internal static string AreaSpec(AreaMarker.Kind k)
        {
            switch (k)
            {
                case AreaMarker.Kind.Field: return "Cultivator";
                case AreaMarker.Kind.Forest: return "AxeStone";
                case AreaMarker.Kind.Fishing: return "FishingRod";
                case AreaMarker.Kind.Hunting: return "Bow";
                case AreaMarker.Kind.Mining: return "PickaxeAntler";
                default: return "TrophyBoar";   // Pen
            }
        }

        private static readonly Dictionary<string, Sprite> s_found = new Dictionary<string, Sprite>();
        private static readonly char[] s_bar = { '|' };

        /// <summary>
        /// 0.108.0: the first game icon found from a list of choices split by '|', so a missing one falls back to the
        /// next. "piece:fire_pit" is a building piece's icon, "ui:bed" one of the game's UI sprites, "se:Rested" a status
        /// effect's icon, and a bare name an item's (SwordIron). Null when none is found; the caller then shows text.
        /// Found icons are kept, so a page that opens again does no lookups.
        /// </summary>
        public static Sprite Find(string spec)
        {
            if (string.IsNullOrEmpty(spec)) return null;
            if (s_found.TryGetValue(spec, out Sprite s) && s != null) return s;
            s = null;
            string[] opts = spec.Split(s_bar);
            for (int i = 0; i < opts.Length && s == null; i++) s = FindOne(opts[i].Trim());
            if (s != null) s_found[spec] = s;
            else VLog.Once("icon-miss-" + spec, $"No game icon found for \"{spec}\"; its name shows instead");
            return s;
        }

        private static Sprite FindOne(string o)
        {
            if (o.Length == 0) return null;
            try
            {
                if (o.StartsWith("piece:", System.StringComparison.Ordinal)) return Piece(o.Substring(6));
                if (o.StartsWith("ui:", System.StringComparison.Ordinal)) return UiKit.GameSprite(o.Substring(3));
                if (o.StartsWith("se:", System.StringComparison.Ordinal))
                {
                    StatusEffect se = ObjectDB.instance != null ? ObjectDB.instance.GetStatusEffect(o.Substring(3).GetStableHashCode()) : null;
                    return se != null ? se.m_icon : null;
                }
                return UiKit.ItemIcon(o);
            }
            catch { return null; }
        }

        private static readonly Dictionary<string, Sprite> s_pieces = new Dictionary<string, Sprite>();

        /// <summary>A buildable piece's own hammer-menu icon; null when the game has no such piece.</summary>
        public static Sprite Piece(string prefab)
        {
            if (s_pieces.TryGetValue(prefab, out Sprite s) && s != null) return s;
            GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab) : null;
            if (go == null) go = Jotunn.Managers.PrefabManager.Cache.GetPrefab<GameObject>(prefab);
            Piece p = go != null ? go.GetComponent<Piece>() : null;
            s = p != null ? p.m_icon : null;
            if (s != null) s_pieces[prefab] = s;
            return s;
        }

        /// <summary>A building sign's type (moved here from the settlement panel, for the zones map too).</summary>
        public static Sprite Building(RoleSign.Role r)
        {
            switch (r)
            {
                case RoleSign.Role.House: return Piece("bed") ?? UiKit.GameSprite("bed") ?? Item("Wood");
                case RoleSign.Role.Guardhouse: return Item("ShieldWood");
                case RoleSign.Role.Tavern: return Item("CookedMeat");
                case RoleSign.Role.Blacksmith: return Item("Hammer");
                case RoleSign.Role.Market: return UiKit.GameSprite("coins") ?? Item("Coins");
                case RoleSign.Role.Farm: return Item("Cultivator");
                case RoleSign.Role.Storehouse: return Piece("piece_chest_wood") ?? Item("Wood");
                case RoleSign.Role.Smelter: return Item("Coal");
                case RoleSign.Role.Brewery: return Item("MeadHealthMinor");
                case RoleSign.Role.Dock: return Item("FishingRod");
                default: return null;
            }
        }

        /// <summary>What a villager asks for: the item itself where it's named, else a stand-in, else the asker's job.</summary>
        public static Sprite Request(VillagerRequest q)
        {
            if (q == null) return null;
            string w = q.What ?? "";
            Sprite s = null;
            if (w.StartsWith("upgrade:")) s = Item(w.Substring(8));
            else if (w == "tool:axe") s = Item("AxeStone");
            else if (w == "tool:pickaxe") s = Item("PickaxeAntler");
            else if (w == "armor:Helmet") s = Item("HelmetLeather");
            else if (w == "armor:Chest") s = Item("ArmorLeatherChest");
            else if (w == "armor:Legs") s = Item("ArmorLeatherLegs");
            else if (w.StartsWith("armor:")) s = Item("CapeDeerHide");
            else if (w == "food") s = Item("CookedMeat");
            else if (w.StartsWith("mead:"))
            {
                string kind = w.Substring(5);
                s = kind == "heal" ? Item("MeadHealthMinor") : Item("Mead" + kind + "Resist") ?? Item("MeadHealthMinor");
            }
            else if (w.Length > 0) s = Item(w);
            return s ?? (q.From != null ? Job(q.From.Job) : null);
        }
    }
}
