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
        // 0.115.0: the icons you picked (game prefab names checked against the game's item and piece lists). Each is a
        // Find spec, so where a name isn't found the next choice after '|' is used, and "name:" looks one up by the
        // name the game shows (for the barrel and the coin stack, whose prefab names couldn't be checked).
        private static readonly string[] JobItems =
        {
            "ShieldBanded|SpearBronze|ArmorWolfChest|SpearFlint", // Guard (0.121.0): banded shield
            "AxeIron|AxeStone",                                // Woodcutter: iron axe
            "PickaxeIron|PickaxeAntler",                       // Miner: iron pickaxe
            "Vineberry|Raspberry",                             // Gatherer: vineberry cluster
            "Coal",                                            // Stoker
            "name:Coin stack|piece:piece_coinpile|name:Coin pile|Coins", // Trader: coin stack
            "Cultivator",                                      // Farmer
            "CookedMeat",                                      // Cook
            "Hammer",                                          // Repairer
            "SledgeIron|Bronze",                               // Blacksmith: iron sledge
            "BowFineWood|Bow",                                 // Hunter: finewood bow
            "FishingRod",                                      // Fisher
            "HelmetBerserkerHood|TrophyBoar",                  // Herdsman: headdress of the bear
            "name:Barrel|piece:barrell|piece:piece_barrel|Honey", // Brewer: barrel
            "piece:piece_chest|piece:piece_chest_wood|Lantern", // Steward (0.121.0): the reinforced chest they keep
            "MeadHealthMinor",                                 // Healer (0.73.0)
            "ArmorLeatherChest|DeerHide|LeatherScraps",        // Tanner (0.118.0): leather tunic
            "piece:piece_brazierfloor01|piece:fire_pit|TrophyEikthyr", // Priest (0.121.0): the standing brazier, as their site
            "Feathers|Tankard",                                // Bard (0.119.0)
        };

        private static readonly string[] RoleItems =
        {
            "AxeBerzerkr|AxeBerzerkrBlood|SwordBronze",        // Melee: Berserkir axes
            "ShieldCarapace|ShieldWood",                       // Tank: carapace shield
            "BowFineWood|ArrowWood",                           // Archer: finewood bow
            "StaffIceShards|StaffFireball",                    // Mage: staff of frost
            "StaffFireball|MeadHealthMinor",                   // Healer: staff of embers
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
        public static Sprite For(int mode, int job, int role) => Find(ItemFor(mode, job, role));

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
        /// <summary>0.121.0: the raid alarm, a beacon fire; and Stop, a raised shield.</summary>
        internal const string Alarm = "piece:piece_bonfire|piece:bonfire|piece:fire_pit|Torch";
        internal const string Stop = "ShieldBanded|ShieldWood|Dandelion";

        /// <summary>0.109.0: a work area's picture on the zones map: the item of the job that works it, so a marker
        /// matches the icons of the villagers working there.</summary>
        internal static string AreaSpec(AreaMarker.Kind k)
        {
            switch (k)
            {
                case AreaMarker.Kind.Field: return "Cultivator";
                case AreaMarker.Kind.Forest: return JobItems[(int)Villager.JobType.Woodcutter];
                case AreaMarker.Kind.Fishing: return "FishingRod";
                case AreaMarker.Kind.Hunting: return JobItems[(int)Villager.JobType.Hunter];
                case AreaMarker.Kind.Mining: return JobItems[(int)Villager.JobType.Miner];
                default: return JobItems[(int)Villager.JobType.Keeper];   // Pen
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
            int used = -1;
            for (int i = 0; i < opts.Length && s == null; i++) { s = FindOne(opts[i].Trim()); if (s != null) used = i; }
            if (s != null) s_found[spec] = s;
            if (used > 0) VLog.Once("icon-fallback-" + spec, $"Icon \"{opts[0].Trim()}\" not found; using \"{opts[used].Trim()}\" instead");
            else if (used < 0) VLog.Once("icon-miss-" + spec, $"No game icon found for \"{spec}\"; its name shows instead");
            return s;
        }

        private static Sprite FindOne(string o)
        {
            if (o.Length == 0) return null;
            try
            {
                if (o.StartsWith("piece:", System.StringComparison.Ordinal)) return Piece(o.Substring(6));
                if (o.StartsWith("name:", System.StringComparison.Ordinal)) return ByName(o.Substring(5));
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

        // ---------- 0.115.0: the player's own health icon from the game's HUD ----------

        private static Sprite s_health;
        private static bool s_healthTried;

        /// <summary>
        /// The heart the player's health bar shows, found by its sprite's name among the HUD's pictures (the HUD has no
        /// field for it). Null when there's none; the caller then shows the word. The names seen are logged once.
        /// </summary>
        public static Sprite PlayerHealth()
        {
            if (s_health != null || s_healthTried) return s_health;
            if (Hud.instance == null) return null;
            s_healthTried = true;
            try
            {
                var seen = new List<string>();
                foreach (UnityEngine.UI.Image img in Hud.instance.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (img == null || img.sprite == null) continue;
                    string n = img.sprite.name.ToLowerInvariant();
                    string path = img.transform.parent != null ? img.transform.parent.name.ToLowerInvariant() : "";
                    if (n.Contains("health") || n.Contains("heart") || path.Contains("health")) seen.Add(img.name + "=" + img.sprite.name);
                    if ((n.Contains("heart") || n.Contains("health")) && !n.Contains("bar") && !n.Contains("fill")) { s_health = img.sprite; break; }
                }
                VLog.Once("hud-health-icon", s_health != null
                    ? $"Health icon from the player's HUD: {s_health.name}"
                    : "No health icon found on the player's HUD; the word shows. Seen: " + string.Join(", ", seen.ToArray()));
            }
            catch (System.Exception e) { VLog.Once("hud-health-icon-err", "Couldn't read the HUD's health icon: " + e.Message); }
            return s_health;
        }

        // ---------- 0.115.0: a game icon by the name the game shows ----------

        private static Dictionary<string, Sprite> s_byName;

        /// <summary>
        /// A piece's or item's icon by its shown name ("Barrel"), any case. The names are read once from the game's
        /// prefabs, in the language the game is in; null when nothing has that name (the next choice is then used).
        /// </summary>
        public static Sprite ByName(string name)
        {
            if (string.IsNullOrEmpty(name) || ZNetScene.instance == null || Localization.instance == null) return null;
            if (s_byName == null)
            {
                var d = new Dictionary<string, Sprite>(System.StringComparer.OrdinalIgnoreCase);
                foreach (GameObject go in ZNetScene.instance.m_prefabs)
                {
                    if (go == null) continue;
                    Piece p = go.GetComponent<Piece>();
                    if (p != null && p.m_icon != null && !string.IsNullOrEmpty(p.m_name))
                    {
                        string n = Localization.instance.Localize(p.m_name);
                        if (!d.ContainsKey(n)) d[n] = p.m_icon;
                    }
                    ItemDrop it = go.GetComponent<ItemDrop>();
                    if (it != null && it.m_itemData?.m_shared != null && it.m_itemData.m_shared.m_icons != null
                        && it.m_itemData.m_shared.m_icons.Length > 0 && !string.IsNullOrEmpty(it.m_itemData.m_shared.m_name))
                    {
                        string n = Localization.instance.Localize(it.m_itemData.m_shared.m_name);
                        if (!d.ContainsKey(n)) d[n] = it.m_itemData.m_shared.m_icons[0];
                    }
                }
                if (d.Count < 50) return null; // the scene isn't ready yet: try again later
                s_byName = d;
            }
            return s_byName.TryGetValue(name.Trim(), out Sprite s) ? s : null;
        }

        /// <summary>0.115.0: the Settlement window's own tabs.</summary>
        internal const string TabVillagers = "HelmetCelebration|ArmorRagsChest";
        internal const string TabBuildings = "piece:darkwood_gate|piece:wood_roof";
        internal const string TabRequests = "piece:sign|piece:piece_throne02|piece:piece_throne01"; // 0.121.0: a sign, as a notice

        /// <summary>A building sign's type (moved here from the settlement panel, for the zones map too). 0.115.0: your picks.</summary>
        public static Sprite Building(RoleSign.Role r)
        {
            switch (r)
            {
                case RoleSign.Role.House: return Find("piece:ashwood_door|piece:wood_door|piece:bed");
                case RoleSign.Role.Guardhouse: return Find("HelmetPadded|ShieldWood");
                case RoleSign.Role.Tavern: return Find("Tankard|CookedMeat");
                case RoleSign.Role.Blacksmith: return Find("piece:forge_ext4|name:Smith's anvil|Hammer");
                case RoleSign.Role.Market: return Find("piece:Cart|Coins");
                case RoleSign.Role.Farm: return Item("Cultivator");
                case RoleSign.Role.Storehouse: return Find("piece:piece_chest_warderobe|name:Wardrobe|piece:piece_chest_wood");
                case RoleSign.Role.Smelter: return Item("Coal");
                case RoleSign.Role.Brewery: return Find("piece:fermenter|MeadHealthMinor");
                case RoleSign.Role.Dock: return Find("piece:VikingShip|piece:Karve|FishingRod");
                case RoleSign.Role.ReligiousSite: return Find("piece:piece_brazierfloor01|piece:fire_pit|SurtlingCore"); // 0.119.0
                case RoleSign.Role.Tannery: return Find("piece:piece_workbench|LeatherScraps|ArmorLeatherChest"); // 0.120.0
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
