// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>
    /// What a villager is doing, in as few words as a list needs. The status itself stays as it is (other code reads it,
    /// and "Doing now" in their own window shows it whole).
    /// </summary>
    internal static class StatusWords
    {
        /// <summary>When of the day or why they're about, which the list doesn't need.</summary>
        private static readonly string[] s_leads = { "evening: ", "in town: ", "getting ready: " };

        /// <summary>What someone with nothing to do passes the time with, written after the reason.</summary>
        private static readonly string[] s_pastimes =
        {
            " (resting in the Tavern)", " (resting)",
            " (sitting)", " (resting)",
            " (tidying up)", " (tidying up)",
            " (looking over the shop)", " (looking over the shop)",
            " (going to the Tavern)", "",
        };

        /// <summary>How a status starts, then what the whole of it becomes. The first that fits counts.</summary>
        private static readonly string[] s_starts =
        {
            "on patrol", "On patrol",
            "guarding", "Guarding",
            "keeping watch at the camp", "On watch",
            "going to the fire for stories", "Fireside stories",
            "telling stories", "Fireside stories",
            "going to the fire for a drink", "Fireside drink",
            "toasting at the fire", "Fireside drink",
            "at the fire, listening to the music", "Listening to music",
            "going to hear ", "Listening to music",
            "off to the training dummy", "Training",
            "going to the training yard", "Off to train",
            "at the training yard", "At the training yard",
            "practising on the training dummy", "Training",
            "sitting at the tavern", "Relaxing",
            "at the tavern", "Relaxing",
            "going to the tavern to play", "Off to play",
            "going to the tavern", "Off to the Tavern",
            "going to the settlement stone", "Off to the stone",
            "resting in the tavern", "Resting",
            "waiting in the tavern", "Waiting",
            "waiting by the settlement stone", "Waiting",
            "waiting at the tavern for errands", "Waiting for errands",
            "waiting while you look in my pack", "Waiting",
            "waiting for my pack", "Waiting",
            "waiting for you on the main floor", "Waiting for you",
            "came when called", "Called over",
            "coming, i was called", "Called over",
            "going to the feast", "Off to the feast",
            "ate at the feast", "At the feast",
            "going indoors out of the rain", "Out of the rain",
            "sheltering from the rain", "Out of the rain",
            "asleep in bed", "Asleep",
            "resting near the bed", "Resting",
            "resting by the bed", "Resting",
            "resting (no bed", "Resting, no bed",
            "no bed, going home", "Resting, no bed",
            "hungry, ", "Hungry",
            "not working until i'm paid", "On strike, unpaid",
            "can't pay ", "No coins for wages",
            "no religious site", "No Religious site",
            "mending gear", "Mending gear",
            "putting away what a portal won't take", "Storing goods",
            "getting its breath", "Catching their breath",
            "getting their breath", "Catching their breath",
            "catching their breath", "Catching their breath",
            "keeping out of the fight", "Keeping out of the fight",
            "holding back as you said", "Holding back",
            "going to my tombstone", "Fetching their things",
            "taking my things back", "Fetching their things",
            "waiting, someone has my tombstone", "Waiting at their tombstone",
            "getting ready for the trip", "Getting ready",
            "off to the work camp", "Off to camp",
            "carrying in the load", "Unloading",
            "unloading the ship", "Unloading",
            "sailing with goods", "Sailing with goods",
            "sailing out to fish", "Sailing out to fish",
            "fishing from the boat", "Fishing from the boat",
            "sailing to a trader", "Sailing to a trader",
            "trading ashore", "Trading",
            "pulling the cart home from the work camp", "Pulling the cart home",
            "pulling the cart to the work camp", "Pulling the cart to camp",
            "walking with the cart", "Walking with the cart",
            "carrying in the ore", "Unloading",
            "going to unload", "Unloading",
            "packing up at the camp", "Packing up at camp",
            "sorting the crypt's iron", "Sorting iron",
            "no animals to hunt", "No animals near",
            "no water by the fishing markers", "No water by the markers",
            "no water within", "No water near",
            "the fish table has nothing", "No fish here",
            "needs an axe of tier", "Needs a better axe",
            "needs a pickaxe of tier", "Needs a better pickaxe",
            "no tamed animals", "No animals",
            "the animals are fed", "Animals fed",
            "no smelter or kiln", "No smelter",
            "needs a cooking station", "No cooking station",
            "needs a forge or workbench", "No forge or workbench",
            "nothing to cook has been asked for", "Nothing on the menu",
            "nothing to make is turned on", "Auto-craft is off",
            "everyone's well", "All well",
            "nobody to tend", "All well",
            "everything's mended", "All mended",
            "scouting nearby", "Scouting nearby",
            "crops are growing", "Crops growing",
            "going to say the morning prayers", "Morning prayers",
            "saying the morning prayers", "Morning prayers",
            "said the morning prayers", "Morning prayers",
            "holding the dusk rite", "Dusk rite",
            "going to the trophy of ", "Off to the trophy",
            "dedicating the shrine", "Dedicating the shrine",
            "giving thanks for ", "Giving thanks",
            "going to visit ", "On a visit",
            "visiting ", "On a visit",
            "going where you pointed", "On your order",
            "waiting where you pointed", "Waiting there",
            "sitting where you pointed", "Sitting",
            "going to sit where you pointed", "Going to sit",
            "chopping what you pointed at", "Chopping",
            "going to chop what you pointed at", "Going to chop",
            "breaking what you pointed at", "Mining",
            "going to break what you pointed at", "Going to mine",
            "picking up what dropped", "Picking up",
            "taking what i gathered", "Storing",
            "done with what you pointed at", "Done",
            "the chest you pointed at is gone", "Chest gone",
            "the seat you pointed at is gone", "Seat gone",
            "somebody else sits there", "Seat taken",
            "couldn't get where you pointed", "Can't get there",
            "couldn't use the chest", "Chest in use or private",
            "couldn't get into bed", "Can't reach bed",
            "a door closed to villagers", "Blocked by a door",
            "something is in the way of the swing", "Swing blocked",
            "can't get to a chest with room", "No chest in reach",
            "bringing news to the tavern", "Bringing news",
            "emptying the drop-off chest", "Sorting the drop-off",
            "no errands", "No errands",
            "settlement stone is gone", "No settlement",
            "swimming", "Swimming",
            "running to the ship", "Boarding",
            "going to a seat aboard", "Boarding",
            "jumping aboard", "Boarding",
            "taking it easy", "Idling",
            "tidying the shop", "Tidying the shop",
            "taking stock", "Taking stock",
            "doing the accounts", "Doing the accounts",
        };

        /// <summary>
        /// Those with a name in them, four to a line: how it starts, what comes right before the name ("" for the start
        /// itself), what comes right after it ("" for the end of the status), then what it becomes. They go first.
        /// </summary>
        private static readonly string[] s_named =
        {
            "waiting at the dock for a full crew", " (", ")", "Waiting for crew ({0})",
            "waiting at the ", " for ", " (broken gear)", "Waiting for {0}",
            "waiting for ", "", " to come for ", "Waiting for {0}",
            "waiting for ", "", " at the training yard", "Waiting for {0}",
            "going to the ", " to mend ", "", "Mending {0}",
            "going to the ", "", " for the dusk rite", "Dusk rite",
            "back to the ", " with ", "'s upgrade", "Upgrading for {0}",
            "fetching ", "", " for ", "Fetching {0}",
            "putting back ", "", " for the new role", "Returning {0}",
            "putting ", "", " back in a chest", "Returning {0}",
            "leaving ", "", " for ", "Leaving {0}",
            "collecting ", "", " from the blacksmith", "Collecting {0}",
            "aboard the ", "", ";", "Aboard the {0}",
            "the chests are full; ", "", " ", "Chests full, {0} to unload",
            "keeping out of ", "", "'s reach, waiting for an opening", "Waiting for an opening",
            "working round behind ", "", "", "Flanking {0}",
            "throwing their spear at ", "", "", "Throwing at {0}",
            "no chest with room for ", "", "", "No room for {0}",
            "knocked out", " (", ")", "Down ({0})",
        };

        /// <summary>Endings that say where something is, which the list doesn't need.</summary>
        private static readonly string[] s_ends =
        {
            " in their pack or a settlement chest", " in their pack or a chest", " in their pack",
            " for the trip from a chest", " from a chest", " in the chests", " at the camp", " from the deck", " from here", " at the tavern",
        };

        public static string Short(string status)
        {
            string s = (status ?? "").Trim();
            foreach (string lead in s_leads) if (Starts(s, lead)) { s = s.Substring(lead.Length); break; }
            string pastime = "";
            for (int i = 0; i < s_pastimes.Length; i += 2)
                if (Ends(s, s_pastimes[i])) { s = s.Substring(0, s.Length - s_pastimes[i].Length); pastime = s_pastimes[i + 1]; break; }
            return Upper(Core(s)) + pastime;
        }

        private static string Core(string s)
        {
            if (string.Equals(s, "evening", StringComparison.OrdinalIgnoreCase)) return "Done for the day";
            for (int i = 0; i < s_named.Length; i += 4)
            {
                string name = Named(s, s_named[i], s_named[i + 1], s_named[i + 2]);
                if (name != null) return string.Format(s_named[i + 3], name);
            }
            for (int i = 0; i < s_starts.Length; i += 2) if (Starts(s, s_starts[i])) return s_starts[i + 1];
            if (Starts(s, "listening to ")) return Ends(s, "'s stories") ? "Fireside stories" : "Listening to music";
            if (Starts(s, "going to spar with ")) return "Sparring with " + s.Substring("going to spar with ".Length);
            // "felling timber at the camp; home in about 5 min": when goes
            int camp = s.IndexOf(" at the camp; ", StringComparison.Ordinal);
            if (camp > 0) return s.Substring(0, camp);
            // "fighting Greyling (nearest enemy)": the reason goes
            int at = s.IndexOf(" (", StringComparison.Ordinal);
            if (at > 0 && Ends(s, ")")) s = s.Substring(0, at);
            foreach (string end in s_ends) if (Ends(s, end)) return s.Substring(0, s.Length - end.Length);
            return s;
        }

        /// <summary>The name in a status that fits, or null.</summary>
        private static string Named(string s, string start, string before, string after)
        {
            if (!Starts(s, start)) return null;
            int from = start.Length;
            if (before.Length > 0)
            {
                from = s.IndexOf(before, Math.Max(0, from - 1), StringComparison.OrdinalIgnoreCase);
                if (from < 0) return null;
                from += before.Length;
            }
            int to = after.Length > 0 ? s.IndexOf(after, from, StringComparison.OrdinalIgnoreCase) : s.Length;
            return to <= from ? null : s.Substring(from, to - from).Replace(" of ", "/");
        }

        private static bool Starts(string s, string with) => s.StartsWith(with, StringComparison.OrdinalIgnoreCase);
        private static bool Ends(string s, string with) => s.Length > with.Length && s.EndsWith(with, StringComparison.OrdinalIgnoreCase);
        private static string Upper(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
