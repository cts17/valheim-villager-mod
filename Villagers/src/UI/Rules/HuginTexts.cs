using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// What the raven says. As long as the game's own tips: a few short sentences, with the words that matter in *yellow*.
    /// {names} are filled in by Hugin with your keys and the server's settings. No key is written out here.
    /// </summary>
    internal static class HuginTexts
    {
        internal class Tip { public string Key, Topic, Text; }

        /// <summary>The longest a tip may be. The game's own longest is 429.</summary>
        internal const int Longest = 330;

        internal static readonly Tip[] All =
        {
            // ---------- wanderers, companions ----------
            new Tip { Key = "vlg_wanderer", Topic = "Wanderers", Text =
                "This one is looking for work. Press *{use}* to talk. They'll join you for *coins*. Run the errand they ask of you first, then the price drops.\n\nOnce hired, they follow you. Take them along to fight, or give them work in a settlement." },
            new Tip { Key = "vlg_stranger", Topic = "A stranger at the stone", Text =
                "Word of your settlement has spread. This stranger may ask to stay, for far less than a wanderer's price.\n\nFirst they want a *Tavern* with a free bed, a cook, and food to serve. They won't wait longer than two days." },
            new Tip { Key = "vlg_follower", Topic = "Companions", Text =
                "Press *{use}* on your companion to open their pack. Hand them better armor, weapons, and food: they wear, wield, and eat what you give them.\n\nThe window beside it holds their orders. How they fight is on its *Fighting* tab." },
            new Tip { Key = "vlg_wheel", Topic = "Giving orders", Text =
                "This wheel commands everyone with you. Look at one companion first to command only them.\n\nThere is a quicker way. Look at a creature, a tree, a chest, or a seat, then press *{point}*. They'll know what to do with it." },
            new Tip { Key = "vlg_party", Topic = "Your party", Text =
                "This villager is now one of your own companions. Press *{party}* to call all of them to your side, even from a settlement far away. Once they're here, press it again to send them home.\n\nThe *wolf's head* beside your pack lists everyone you've hired." },
            new Tip { Key = "vlg_ready", Topic = "Getting ready", Text =
                "A wise warrior prepares before a journey. Your companions mend their gear, fill their quivers, and pack food from the settlement's chests.\n\nName the *biome* you're heading for. They'll bring the meads for it too." },
            new Tip { Key = "vlg_leftbehind", Topic = "Left behind", Text =
                "Someone couldn't keep up with you. A pin on your map shows where you lost them. Press *{call}* to call them to your side.\n\nA portal won't take one who carries ore. Press it *three times* in a row to have them drop it, then come." },
            new Tip { Key = "vlg_path", Topic = "A path to choose", Text =
                "This villager has fought enough to choose a *path*, a way of fighting all their own. Open their window, then pick one under Paths on the *Fighting* tab.\n\nChoose with care. There is no turning back." },
            new Tip { Key = "vlg_prestige", Topic = "Prestige", Text =
                "Nothing is left for this villager to learn. *Prestige*, on the Life tab, starts them over at level {prestige}.\n\nIn return they keep one of their paths for good, or trade one trait for another." },

            // ---------- danger ----------
            new Tip { Key = "vlg_down", Topic = "Struck down", Text =
                "Down, but not dead yet! Hold *{use}* beside them to help them up. You have {down} seconds.\n\nDrive the beasts off first. Another blow could finish what the last one started." },
            new Tip { Key = "vlg_fallen", Topic = "Raising the fallen", Text =
                "Valhalla can wait for your villagers. Raise the fallen at a *settlement stone* for {raise} coins{tomb}. A Priest can call them back at the dusk rite.\n\nWhat they carried lies in their tombstone." },
            new Tip { Key = "vlg_alarm", Topic = "The raid alarm", Text =
                "Danger at the gates! Workers run for shelter while your *Guards* head for the trouble. The alarm ends once it's safe.\n\nYou can sound it yourself from the settlement stone." },
            new Tip { Key = "vlg_shipfight", Topic = "Fighting at sea", Text =
                "Archers or mages aboard stand at the rail to shoot at whatever comes near the ship. A tank with a shield takes the bow.\n\nThe others stay seated unless something climbs on deck." },

            // ---------- the settlement ----------
            new Tip { Key = "vlg_stone", Topic = "The settlement stone", Text =
                "This stone marks a *settlement*. Bring a villager inside its ring, press *{use}* on them, then tell them to work here.\n\nThey'll need tools, a bed, and a chest to store things in. Press *{use}* on the stone every so often: its Overview shows what your people lack." },
            new Tip { Key = "vlg_tier", Topic = "A bigger settlement", Text =
                "Your settlement has grown! New jobs are open to your people. There's room for more workers, on more land.\n\nWhat the next tier asks of you is on the stone's *Overview*." },
            new Tip { Key = "vlg_reputation", Topic = "Reputation", Text =
                "Word of your settlement is spreading! Its *reputation* grows with each quest from the board, each raid held off, each feast. Fell a boss, then it soars.\n\nThe *Tier* page of the stone shows how much the next tier asks for." },
            new Tip { Key = "vlg_shifts", Topic = "Day, evening, night", Text =
                "Each villager has a job for the day. Some will take another for the *evening*, others would rather rest by the fire.\n\nThe moon puts one on the *night watch*. They sleep by day, so everyone else sleeps soundly." },
            new Tip { Key = "vlg_stock", Topic = "What to make", Text =
                "Crafters make what you ask of them, nothing more. Pick an item, then set *Max* to how many they should make. *Keep* is how many they leave for you.\n\nToo much to think about? Turn on *Auto-craft*. They'll make their usual things without asking." },
            new Tip { Key = "vlg_requests", Topic = "Requests", Text =
                "Your villagers have wishes of their own: better gear, a warm meal, a mead for the road. Those under *To approve* wait for your word.\n\nWith *Auto-craft* on, they no longer need it." },
            new Tip { Key = "vlg_sign", Topic = "Building signs", Text =
                "A sign tells villagers what a building is for. Press *{use}* on it to choose: a *House* to sleep in, a *Tavern* to eat in, a *Blacksmith* to mend gear in.\n\nWorkers use the stations, chests, and beds inside. Some signs also hold the list of what gets made there." },
            new Tip { Key = "vlg_chest", Topic = "Settlement chests", Text =
                "Workers store what they gather in these chests, then craft from them. Open one to choose who it's for or what goes in.\n\nKeep a chest *for yourself* if you'd rather they left it alone." },
            new Tip { Key = "vlg_chestlabel", Topic = "What goes in a chest", Text =
                "Workers now bring that item here first. Nothing else goes in.\n\nOnce every chest chosen for it is *full*, they stop gathering it. Build another if you want more." },

            // ---------- food, happiness ----------
            new Tip { Key = "vlg_meals", Topic = "Hungry workers", Text =
                "This worker's belly is empty. Each eats *three foods a day* from your chests or the dining table, then likes a beer or a Tasty mead.\n\nA cook makes what's on the *Tavern's menu*. Home dishes are cheap. Proper meals cheer people up more." },
            new Tip { Key = "vlg_table", Topic = "The dining table", Text =
                "Put this in your *Tavern*. The cook sets it with food, beer, or mead for hungry workers. Finer tables hold more.\n\nA good cook sometimes lays a whole *feast* on it." },
            new Tip { Key = "vlg_feast", Topic = "A feast", Text =
                "Do you smell that? The cook has laid a *feast*! Tonight the workers eat together in the Tavern.\n\nThey'll stay cheerful for days." },
            new Tip { Key = "vlg_leaving", Topic = "An unhappy worker", Text =
                "This worker is thinking of leaving you. Everyone wants food, a drink a day, and *a bed of their own*. If you pay wages, pay them on time.\n\nThe *Life* tab of their window shows what's wrong. A feast lifts their mood as well." },
            new Tip { Key = "vlg_friends", Topic = "Friends", Text =
                "Two of your villagers have become *friends*. Working, sparring, or drinking side by side does that. Friends sit together, then stand by each other in a fight.\n\nNot everyone gets along. Some become rivals." },

            new Tip { Key = "vlg_families", Topic = "Families", Text =
                "Close friends may fall in love. They *ask your blessing*, then marry of an evening at your Religious site.\n\nGive them a *House* with a spare bed. They may be blessed with a child." },
            new Tip { Key = "vlg_child", Topic = "A child", Text =
                "Nothing in these lands will harm a child. They need a *meal a day* to grow, from a dining table or their parents' own chest.\n\nChoose the *trade* they learn. Once grown, they take up work with some of a parent's skill." },
            new Tip { Key = "vlg_winter", Topic = "Winter", Text =
                "Fields sleep under the snow. Each house your people sleep in burns *firewood* every winter morning. It needs a *hearth* or a campfire inside to be warm.\n\nThose who go cold or hungry for days fall ill, then die. Fill your chests in the fall. The *Year* page counts what you still need." },
            new Tip { Key = "vlg_tax", Topic = "The spring tax", Text =
                "The snow melts, then the king wants his due. A settlement pays for its *workers* as well as its *buildings*. Fields cost nothing.\n\nYou have all *spring* to pay it, on the stone's *Year* page. A Steward sees to it on the last day if the chests hold enough. What you don't pay waits for you next spring." },
            // ---------- work ----------
            new Tip { Key = "vlg_fieldgate", Topic = "The field gate", Text =
                "Close a fence with this gate to make a *field*. A Farmer plants it, weeds it, and brings in the harvest.\n\nPress *{alt} + {use}* on the gate to choose what grows. Using a seed on it works too." },
            new Tip { Key = "vlg_farm", Topic = "The Farm", Text =
                "Press *{use}* on a Farm's sign to see its *fields*, its *animals*, and its *compost*.\n\nBuild a compost bin in there, then choose which crops may rot. Farmers spread the compost on fields that use it, for a bigger harvest." },
            new Tip { Key = "vlg_pen", Topic = "Keeping animals", Text =
                "Lead your tamed animals in here, then shut them in. A *Herder* feeds them so they breed. With a butcher knife, the Herder turns the extra ones into meat.\n\nThey always leave you enough to breed from." },
            new Tip { Key = "vlg_forest", Topic = "A forest of your own", Text =
                "Woodcutters fell the grown trees around this marker, then plant new ones in their place.\n\nPress *{use}* on it to choose which trees grow, or how far the forest reaches." },
            new Tip { Key = "vlg_fishing", Topic = "Fishing grounds", Text =
                "This marker shows your *Fishers* where to cast their lines. Once one stands, they fish nowhere else.\n\nPlace it by the shore, where the water isn't too shallow." },
            new Tip { Key = "vlg_camp", Topic = "The work camp", Text =
                "Nobody comes here by themselves. *Send* a crew from your settlement's *Dock*: press *{use}* on its sign. They go by cart, or by a ship moored there.\n\nMiners fetch only ore you've picked up before. Wilder lands call for guards in good armor." },
            new Tip { Key = "vlg_trips", Topic = "Sending a crew", Text =
                "Pick a camp, then say what they should fetch, for how many days, with how many guards. They take *food* along from your chests, so keep those full.\n\nThe more days worked at a camp, the better it gets. A crew by ship sails there for real. Watch for her on your map." },
            new Tip { Key = "vlg_ships", Topic = "Calling a ship", Text =
                "A ship at your *Dock* can come to you. Hold the wheel key, choose Group, then *Ships*. Someone who lives by that Dock sails her over, only through water you've explored.\n\nDone with her? The same page sends her home." },
            new Tip { Key = "vlg_cargo", Topic = "Goods by sea", Text =
                "Too much here, too little there? Pick another *settlement* of yours, then the goods. One of your people sails them over. Both places need a *Dock*. Choose *Bring back* for what you want from there.\n\nA *trader* you've found is on the list too. So is the *Fishing boat*, for your fishers." },
            new Tip { Key = "vlg_campkinds", Topic = "What a camp can give", Text =
                "There's more than ore to be found here. *Woodcutters* come for the trees, *Gatherers* for what grows back, *Hunters* for the game, *Fishers* for the water. Once the rocks are gone, *Miners* dig a shaft that never runs dry. A crypt holds only so much iron.\n\nPress *{use}* on the camp to choose who may come." },
            new Tip { Key = "vlg_board", Topic = "The quest board", Text =
                "Beasts to hunt, trophies to bring in: there is always work for a warrior. *Accept* a quest before you hunt, or your kills won't count.\n\nIt pays in coins. Every quest you finish cheers up your workers too. New ones appear each day." },
            new Tip { Key = "vlg_trader", Topic = "A trader of your own", Text =
                "No need to sail to Haldor for everything. Your trader *sells* the goods of one biome, then *buys* what you have too much of.\n\nThey take only so many of each thing. Come back another day if they've had enough." },
        };

        /// <summary>A tip as the raven says it: words filled in, *yellow* coloured.</summary>
        internal static string Say(string text, IDictionary<string, string> words)
        {
            foreach (KeyValuePair<string, string> w in words) text = text.Replace("{" + w.Key + "}", w.Value);
            string[] parts = text.Split('*');
            var sb = new System.Text.StringBuilder(parts[0]);
            for (int i = 1; i < parts.Length; i++) sb.Append(i % 2 == 1 ? "<color=yellow>" : "</color>").Append(parts[i]);
            return sb.ToString();
        }
    }
}
