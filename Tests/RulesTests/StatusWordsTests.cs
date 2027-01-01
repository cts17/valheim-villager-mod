using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>What the panels make of a villager's status, and how they write a direction.</summary>
    internal static class StatusWordsTests
    {
        private static void Is(string from, string to) => T.Eq(to, StatusWords.Short(from), from);

        private static void Shorter()
        {
            Is("fighting Greyling (nearest enemy)", "Fighting Greyling");
            Is("shooting at Troll from here (can't get to it)", "Shooting at Troll");
            Is("on patrol round the settlement", "On patrol");
            Is("on patrol, heading for point 2 of 5", "On patrol");
            Is("training Leif (3 min left)", "Training Leif");
            Is("training with Astrid", "Training with Astrid");
            Is("going to the training yard", "Off to train");
            Is("waiting for Leif at the training yard", "Waiting for Leif");
            Is("evening: going to the fire for stories", "Fireside stories");
            Is("evening: listening to Astrid's stories", "Fireside stories");
            Is("evening: listening to Astrid play", "Listening to music");
            Is("evening: sitting at the tavern", "Relaxing");
            Is("evening: going to the tavern", "Off to the Tavern");
            Is("evening: going to the Tavern to play", "Off to play");
            Is("evening: playing Skald's Song at the Tavern", "Playing Skald's Song");
            Is("evening: going to spar with Leif", "Sparring with Leif");
            Is("evening", "Done for the day");
            Is("in town: resting in the Tavern while you're busy", "Resting");
            Is("needs an axe in their pack or a settlement chest", "Needs an axe");
            Is("resting (no bed of their own)", "Resting, no bed");
            Is("resting by the bed", "Resting");
            Is("going to visit Astrid", "On a visit");
            Is("visiting Astrid", "On a visit");
            Is("dedicating the shrine to the Elder", "Dedicating the shrine");
            Is("giving thanks for the fall of the Elder", "Giving thanks");
        }

        private static void Reasons()
        {
            Is("nothing left to chop (resting in the Tavern)", "Nothing left to chop (resting)");
            Is("nothing left to chop (sitting)", "Nothing left to chop (resting)");
            Is("no orders and nobody needs gear (looking over the shop)", "No orders and nobody needs gear (looking over the shop)");
            Is("nothing left to chop (going to the Tavern)", "Nothing left to chop");
            Is("no errands to run (and no Tavern to wait in) (sitting)", "No errands (resting)");
            Is("waiting at the Tavern for errands (resting in the Tavern)", "Waiting for errands (resting)");
        }

        private static void Named()
        {
            Is("fetching Iron for Iron mace", "Fetching Iron");
            Is("fetching the Iron axe for the trip from a chest", "Fetching the Iron axe");
            Is("fetching Bronze axe from a chest", "Fetching Bronze axe");
            Is("going to the Forge to mend Astrid's gear", "Mending Astrid's gear");
            Is("waiting at the Forge for Astrid (broken gear)", "Waiting for Astrid");
            Is("waiting for Astrid to come for their upgraded Iron mace", "Waiting for Astrid");
            Is("back to the Forge with Astrid's upgrade", "Upgrading for Astrid");
            Is("leaving Iron mace for Astrid in the pickup chest", "Leaving Iron mace");
            Is("collecting Iron mace from the Blacksmith", "Collecting Iron mace");
            Is("waiting at the Dock for a full crew (2 of 4) for the Karve", "Waiting for crew (2/4)");
            Is("aboard the Karve; Astrid will sail", "Aboard the Karve");
            Is("the chests are full; 30 still waiting to be carried in", "Chests full, 30 to unload");
            Is("putting Iron mace back in a chest", "Returning Iron mace");
            Is("keeping out of Greyling's reach, waiting for an opening", "Waiting for an opening");
            Is("keeping out of the fight with Greyling (passive)", "Keeping out of the fight");
            Is("working round behind Greyling", "Flanking Greyling");
            Is("throwing their spear at Greyling", "Throwing at Greyling");
            Is("knocked out (41 s left)", "Down (41 s left)");
            Is("evening: going to the church for the dusk rite", "Dusk rite");
            Is("going to the stall", "Going to the stall");
        }

        private static void Plain()
        {
            Is("off to the work camp by Karve", "Off to camp");
            Is("carrying in the load (30 still in the vehicle)", "Unloading");
            Is("packing up at the camp; sails home once you leave", "Packing up at camp");
            Is("felling timber at the camp; home in 5 min", "Felling timber");
            Is("keeping watch at the camp; home in 5 min", "On watch");
            Is("no animals to hunt within 80 m", "No animals near");
            Is("needs an axe of tier 3 or better for Oak (best in pack: tier 2; none in the chests)", "Needs a better axe");
            Is("no tamed animals in the pens", "No animals");
            Is("nothing to make is turned on (see the Stock tab, or turn on Auto-craft)", "Auto-craft is off");
            Is("evening: holding the dusk rite", "Dusk rite");
            Is("going where you pointed", "On your order");
            Is("taking what I gathered to the chest", "Storing");
            Is("a door closed to villagers is in the way", "Blocked by a door");
            Is("no Iron in the chests", "No Iron");
            Is("waiting for my pack", "Waiting");
            Is("settlement stone is gone", "No settlement");
        }

        private static void Untouched()
        {
            Is("", "");
            Is(null, "");
            Is("mining", "Mining");
            Is("nothing left to gather; back at dawn", "Nothing left to gather; back at dawn");
        }

        private static void Compass()
        {
            T.Eq("N", CompassWords.Point(0f, 5f), "north");
            T.Eq("N", CompassWords.Point(-0.1f, 5f), "just west of north");
            T.Eq("E", CompassWords.Point(5f, 0f), "east");
            T.Eq("S", CompassWords.Point(0f, -5f), "south");
            T.Eq("NW", CompassWords.Point(-5f, 5f), "north-west");
            T.Eq("389 m NW", CompassWords.Way(-275.06f, 275.06f), "how far too");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("status words: shorter", Shorter));
            to.Add(new KeyValuePair<string, Action>("status words: why they're idle stays", Reasons));
            to.Add(new KeyValuePair<string, Action>("status words: with a name", Named));
            to.Add(new KeyValuePair<string, Action>("status words: plain ones", Plain));
            to.Add(new KeyValuePair<string, Action>("status words: the rest stays", Untouched));
            to.Add(new KeyValuePair<string, Action>("compass words", Compass));
        }
    }
}
