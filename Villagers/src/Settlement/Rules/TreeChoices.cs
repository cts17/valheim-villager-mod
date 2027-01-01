using System.Collections.Generic;

namespace Villagers
{
    /// <summary>What a settlement's tech tree is made of: the same list as docs/tech-tree/tree.json.</summary>
    internal enum TreeKind { Building, Job, Feature }

    /// <summary>One circle of the tree.</summary>
    internal sealed class TreeChoice
    {
        public string Id, Name, Text, Icon, LinkFrom, Side;
        public TreeKind Kind;
        /// <summary>The tier it opens at, 0 (Camp) to 6 (Town), and the one it opened at before there was a tree.</summary>
        public int Tier, Before, Price;
        /// <summary>All of these, and one of those, have to be unlocked first.</summary>
        public string[] All, OneOf;
        /// <summary>What it opens, by the names of JobType and RoleSign.Role.</summary>
        public string[] Jobs, Roles;
        /// <summary>Its place in the web: V from the top edge (-1) to the bottom (1), D from the House to the right.</summary>
        public float V, D;

        public float X => TreeRules.X(V, D);
        public float Y => TreeRules.Y(V, D);
        /// <summary>The circle's size, in the web's own units.</summary>
        public float R => Kind == TreeKind.Building ? 56f : Kind == TreeKind.Job || Id == TreeRules.Camps ? 41f : 15f;
        public bool Small => R < 20f;
        public override string ToString() => Id;
    }

    internal static class TreeChoices
    {
        private static readonly char[] s_space = { ' ' };
        private static string[] Words(string s) => s.Split(s_space, System.StringSplitOptions.RemoveEmptyEntries);

        private static TreeChoice Make(TreeKind kind, string id, string name, int tier, int price, string all, string oneOf, int before, string jobs, string roles, string icon, string link, float v, float d, string side, string text) =>
            new TreeChoice { Kind = kind, Id = id, Name = name, Tier = tier, Price = price, All = Words(all), OneOf = Words(oneOf), Before = before, Jobs = Words(jobs), Roles = Words(roles), Icon = icon, LinkFrom = link, V = v, D = d, Side = side, Text = text };

        private static TreeChoice B(string id, string name, int tier, int price, string all, string oneOf, int before, string jobs, string roles, string icon, string link, float v, float d, string side, string text) =>
            Make(TreeKind.Building, id, name, tier, price, all, oneOf, before, jobs, roles, icon, link, v, d, side, text);
        private static TreeChoice J(string id, string name, int tier, int price, string all, string oneOf, int before, string jobs, string roles, string icon, string link, float v, float d, string side, string text) =>
            Make(TreeKind.Job, id, name, tier, price, all, oneOf, before, jobs, roles, icon, link, v, d, side, text);
        private static TreeChoice F(string id, string name, int tier, int price, string all, string oneOf, int before, string jobs, string roles, string icon, string link, float v, float d, string side, string text) =>
            Make(TreeKind.Feature, id, name, tier, price, all, oneOf, before, jobs, roles, icon, link, v, d, side, text);

        // id, name, tier, price, needs all of, needs one of, the tier it opened at before, jobs, building roles, icon, the one link shown, v, d, where its name goes, text
        public static readonly IList<TreeChoice> All = new List<TreeChoice>
        {
            B("house", "House", 0, 0, "", "", 0, "", "House", "", "", 0f, 0f, "below",
                "Beds and chests of their own for your people."),
            J("gatherer", "Gatherer", 0, 2, "", "", 0, "Gatherer", "", "", "", -0.8463f, 158.2f, "above",
                "Somebody picks berries and mushrooms, and brings in flint and loose stone."),
            J("hunter", "Hunter", 0, 2, "", "", 0, "Hunter", "", "", "", 0.152f, 148.6f, "above",
                "Somebody brings home meat and hides."),
            J("woodcutter", "Woodcutter", 0, 2, "", "", 0, "Woodcutter", "", "", "", 0.6195f, 152.6f, "above",
                "Somebody fells trees and carries in the wood."),
            J("cook", "Cook", 0, 2, "", "gatherer hunter", 0, "Cook", "", "", "", -0.608f, 120f, "above",
                "Somebody cooks what you've put on the list."),
            B("storehouse", "Storage site", 0, 3, "woodcutter", "", 0, "", "Storehouse", "", "", 0.8118f, 230f, "right",
                "One place where everyone stores what they bring in, with a list of what you want on hand."),
            F("quests", "Quest board", 0, 1, "hunter", "", 0, "", "", "TrophyDeer|TrophyBoar", "hunter", 0.3145f, 94f, "left",
                "Daily hunts and trophies to bring in, paid in coins."),
            F("forestry", "Forestry", 0, 1, "woodcutter", "", 0, "", "", "PineCone|FirCone|BeechSeeds", "woodcutter", 0.5014f, 267.7f, "below",
                "Mark a forest, and what's felled there gets planted again."),
            B("farm", "Farm", 1, 3, "gatherer", "", 1, "Farmer", "Farm", "", "", -0.72f, 359f, "above",
                "A Farmer plants fenced fields, harvests them and plants them again."),
            B("apothecary", "Apothecary", 1, 3, "gatherer", "", 1, "Apothecary", "Apothecary", "", "", -0.93f, 456f, "right",
                "An Apothecary heals your people, makes meads and tells you what grows or lives nearby."),
            B("tavern", "Tavern", 1, 3, "cook", "", 1, "", "Tavern", "", "", -0.5561f, 450f, "left",
                "Your Cook works from a menu and sets the tables. In the evening everyone meets there."),
            J("fisher", "Fisher", 1, 2, "", "gatherer hunter", 1, "Fisher", "", "", "", -0.0896f, 342f, "above",
                "Somebody fishes from the shore with a rod and bait."),
            B("tannery", "Tannery", 1, 3, "hunter", "", 1, "Tanner", "Tannery", "", "", 0.1136f, 450f, "below",
                "A Tanner makes and mends leather clothes, bows and arrows."),
            J("miner", "Miner", 1, 2, "woodcutter", "", 1, "Miner", "", "", "", 0.6117f, 467f, "left",
                "Somebody digs the stone and ore near your home."),
            J("herder", "Herder", 1, 2, "", "farm hunter", 1, "Keeper", "", "", "", -0.3651f, 345.2f, "right",
                "Tamed animals get fed and bred, and the extra ones become meat and hides."),
            B("dock", "Dock", 1, 3, "fisher", "", 2, "", "Dock", "", "", -0.1907f, 450f, "below",
                "A place for your ships. Somebody who lives there sails one to you, and home again."),
            B("smithy", "Blacksmith", 1, 3, "miner", "", 1, "Blacksmith Stoker", "Blacksmith Smelter", "", "", 0.4306f, 373.6f, "below",
                "A Blacksmith smelts your ore, makes tools and weapons, and mends what breaks."),
            F("newcomers", "Newcomers", 1, 1, "tavern", "", 1, "", "", "HelmetCelebration|ArmorRagsChest", "tavern", -0.3745f, 470.8f, "right",
                "Strangers hear of your settlement and ask to stay, for a third of the usual price."),
            J("brewer", "Brewer", 2, 2, "farm", "apothecary tavern", 2, "Brewer", "", "", "", -0.7844f, 635f, "right",
                "Somebody brews beer at the Tavern and meads at the Apothecary, so your people get their daily drink."),
            B("market", "Market", 2, 3, "", "dock tannery smithy", 2, "Trader", "Market", "", "", 0.0424f, 619.1f, "above",
                "Your own Trader sells the goods of one biome and buys what you have too much of."),
            B("barracks", "Barracks", 2, 3, "", "hunter smithy", 2, "Guard", "Barracks", "", "", 0.4072f, 632.1f, "left",
                "Guards patrol by day, keep watch at night and come when a worker calls."),
            B("hall", "Great Hall", 2, 3, "", "tavern market", 2, "Bailiff Spare", "GreatHall", "", "", -0.31f, 652f, "above",
                "A Bailiff pays the wages, mends walls and lets villagers post quests of their own."),
            F("bees", "Beekeeping", 2, 1, "apothecary", "", 0, "", "", "Honey", "apothecary", -0.93f, 595f, "above",
                "Your hives get emptied on time, so there's always honey for the meads."),
            F("compost", "Compost", 2, 1, "farm", "", 1, "", "", "piece:VLG_CompostBin|Turnip|Carrot", "farm", -0.702f, 536f, "below",
                "Spare crops rot in a bin, and a composted field often gives extra."),
            F("camps", "Work camps", 2, 2, "storehouse", "miner dock", 2, "", "", "piece:bed|piece:fire_pit|DeerHide", "storehouse", 0.7555f, 649f, "left",
                "Build a camp far away and send a crew there for what you lack, by cart or by ship."),
            F("mines", "Mining camps", 2, 1, "miner camps", "", 2, "", "", "IronScrap|CopperOre", "miner", 0.6105f, 673.9f, "right",
                "Miners go along to a camp by a far vein and bring back its ore."),
            F("boats", "Fishing expeditions", 2, 1, "dock", "", 2, "", "", "FishingBait|Fish1", "dock", -0.2429f, 540f, "above",
                "Your fishers take a boat to deep water, or go along to a far camp."),
            F("goods", "Goods by ship", 2, 1, "dock", "", 2, "", "", "piece:piece_chest|Coins", "dock", -0.1418f, 536f, "right",
                "Ships carry goods between two settlements of yours, ore too."),
            F("armoury", "Armoury", 2, 1, "", "smithy tannery", 1, "", "", "SwordBronze|AxeBronze", "smithy", 0.5547f, 563.7f, "above",
                "Your crafters keep a stock of gear, upgrade it and take the old apart."),
            F("patrols", "Patrol routes", 2, 1, "barracks", "", 2, "", "", "Torch", "barracks", 0.2302f, 595.9f, "above",
                "You choose each Guard's round, from light to light."),
            F("trophies", "Trophy wall", 2, 1, "barracks", "", 2, "", "", "TrophySkeleton|TrophyBoar", "barracks", 0.254f, 677f, "right",
                "Hang a creature's trophy in the Barracks, and your Guards hit that kind harder."),
            F("wilds", "Escorts to the wilds", 2, 1, "barracks camps", "", 2, "", "", "CryptKey|TrophyDraugr", "barracks", 0.2846f, 565.2f, "left",
                "Guards go along, so crews can work in the Swamp and beyond, crypts too."),
            J("bard", "Bard", 3, 2, "brewer", "", 3, "Bard", "", "", "", -0.7701f, 797.4f, "above",
                "Music every evening, and by day they carry supplies and news to people at work."),
            B("site", "Religious site", 3, 3, "", "bard hall", 3, "Priest", "ReligiousSite", "", "", -0.408f, 784.6f, "left",
                "A Priest blesses you, comforts the grieving and brings the dead back for free."),
            F("feasts", "Feasts", 3, 1, "tavern", "herder brewer", 0, "", "", "FeastMeadows|CookedMeat", "tavern", -0.567f, 721f, "left",
                "Your Cook lays a feast every week and after each boss. It cheers people up for three days."),
            F("trader2", "Second trader", 3, 1, "market", "", 3, "", "", "Coins", "market", 0.0521f, 763.5f, "above",
                "Another Trader, with the goods of another biome."),
            F("yard", "Training yard", 3, 1, "barracks", "", 3, "", "", "Club|SwordBronze", "barracks", 0.4089f, 790.1f, "below",
                "Your best Guard teaches the others to fight, one at a time."),
            F("lodges", "Lodges", 3, 1, "camps", "", 2, "", "", "piece:wood_door|FineWood", "camps", 0.7188f, 721f, "right",
                "A camp you use often grows into a lodge: bigger loads and less trouble."),
            F("hallowed", "Hallowed ground", 4, 1, "site", "", 3, "", "", "TrophyEikthyr", "site", -0.4107f, 871.2f, "right",
                "Finer sites cheer people more. Dedicate a boss trophy and its biome hurts you all less."),
            F("voyages", "Trade voyages", 4, 1, "market dock", "", 2, "", "", "piece:Karve|Coins", "dock", -0.1793f, 871f, "below",
                "Your ship sells a cargo to Haldor, Hildir or the Bog Witch and brings back the coins."),
            F("trader3", "Third trader", 4, 1, "trader2", "", 4, "", "", "Amber|Coins", "trader2", 0.0541f, 937f, "left",
                "Three biomes for sale in your own Market."),
            F("shafts", "Deep shafts", 4, 1, "mines", "", 2, "", "", "PickaxeIron|PickaxeAntler", "mines", 0.6179f, 871f, "above",
                "When a camp runs out of rock, its miners dig a shaft that keeps giving ore."),
            F("trader4", "Fourth trader", 5, 1, "trader3", "", 5, "", "", "AmberPearl|Coins", "trader3", 0.1003f, 995.8f, "below",
                "Four biomes for sale."),
            F("trader5", "Fifth trader", 6, 1, "trader4", "", 6, "", "", "Ruby|Coins", "trader4", 0.1281f, 1129.2f, "right",
                "Five biomes for sale, the most a Market holds."),
        };
    }
}
