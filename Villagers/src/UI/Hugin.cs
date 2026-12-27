using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The game's raven explains each part of Villagers the first time you meet it, once per character, the way
    /// it teaches the rest of the game (Player.ShowTutorial: a raven flies in with a topic and a text). Off with HuginTips.
    /// </summary>
    internal static class Hugin
    {
        public const string Wanderer = "vlg_wanderer", Follower = "vlg_follower", Stone = "vlg_stone", Sign = "vlg_sign",
            FieldGate = "vlg_fieldgate", Camp = "vlg_camp", Tier = "vlg_tier", Table = "vlg_table", Chest = "vlg_chest",
            ChestLabel = "vlg_chestlabel", Board = "vlg_board", Feast = "vlg_feast", Leaving = "vlg_leaving", Ready = "vlg_ready",
            ShipFight = "vlg_shipfight", CampKinds = "vlg_campkinds", Friends = "vlg_friends", Shifts = "vlg_shifts", Party = "vlg_party";

        private class T { public string Key, Topic, Text; }

        private static readonly T[] s_tips =
        {
            new T { Key = Wanderer, Topic = "Wanderers", Text =
                "A villager, looking for work. Press E on them to hire them, or to accept a quest that lowers their price. Once hired they follow you, fight at your side, and work at any settlement you mark with a settlement stone." },
            new T { Key = Follower, Topic = "Companions", Text =
                "Hold the companion key (Y) for orders: follow, wait, attack what you look at, stances and formations. Press E on a companion for their gear and paths." },
            new T { Key = Stone, Topic = "The settlement stone", Text =
                "This stone marks a settlement. Companions told to work inside its ring take up a job, use its stations, store in its chests and sleep in its beds. Use it to open the settlement panel. Crafters wait for you: on its Stock tab, turn on what they should make, or all their default crafts at once. On its Requests tab, approve the gear and meads your villagers ask for." },
            new T { Key = Sign, Topic = "Building signs", Text =
                "A sign says what a building is for: a House, a Tavern, a Blacksmith, a Storehouse. Workers use the stations, chests and beds inside it for that job." },
            new T { Key = FieldGate, Topic = "The field gate", Text =
                "A fenced field for the farmer. Use a seed on the gate to choose the crop, and the farmer plants, harvests and replants inside the fence." },
            new T { Key = Camp, Topic = "The work camp", Text =
                "A camp out in the wild. Send workers here and they mine or gather the area for days, then come home with what they found. Miners fetch only ore you've picked up yourself before. From the Swamp on, a trip takes guards in that place's armor, and sometimes the tool or ship you'd bring there yourself. The camp says which." },
            new T { Key = Tier, Topic = "A bigger settlement", Text =
                "Your settlement has grown. Each tier opens more jobs, more workers and a wider ring. The settlement panel lists what the next one needs." },
            new T { Key = Table, Topic = "The dining table", Text =
                "The Tavern wants a table. The cook sets it with food, and hungry workers eat only from it. Now and then the cook lays a whole feast on it." },
            new T { Key = Chest, Topic = "Settlement chests", Text =
                "Workers store here and take from here. Use an item on a chest to label it for that item. Shift and use keeps a chest for you alone. In the Tavern, once more sets it aside for guests who sleep there." },
            new T { Key = ChestLabel, Topic = "Chest labels", Text =
                "Workers bring that item here first, and nothing else. Once every chest labelled for it is full, they stop gathering it. A chest that holds one kind of thing only is treated as that thing's chest." },
            new T { Key = Board, Topic = "The quest board", Text =
                "Hunts and trophies for you to bring in. Each one done cheers up the settlement and teaches its workers." },
            new T { Key = Feast, Topic = "A feast", Text =
                "The cook has laid a feast. Tonight the workers eat together, and the cheer lasts for days." },
            new T { Key = Leaving, Topic = "An unhappy worker", Text =
                "A worker kept this unhappy for long will leave. Food, a mead a day, a bed of their own and their pay keep them; a feast or good news lifts them. Their panel shows why." },
            new T { Key = Ready, Topic = "Getting ready", Text =
                "Your companions mend their gear, fill their quivers and pack food and meads from the settlement before you set out." },
            new T { Key = ShipFight, Topic = "Fighting at sea", Text =
                "Archers and mages aboard stand at the rail and shoot what comes at the ship; a tank with a shield takes the bow. The rest stay seated unless something lands on the deck." },
            new T { Key = CampKinds, Topic = "What a camp can give", Text =
                "A work camp sends out more than miners: woodcutters for its trees, gatherers for what grows back, hunters for its game, fishers for its water. Use an item on the camp to keep it to that kind." },
            new T { Key = Friends, Topic = "Friends", Text =
                "Workers who work, spar and drink together become friends: they sit together and come to each other's aid. Some never get along." },
            new T { Key = Party, Topic = "Your own companions", Text =
                "You've marked a companion with the wolf's head. One key (Shift and P) brings all you've marked to your side, from any settlement. With everyone there, press it again and they go home to their work." },
            new T { Key = Shifts, Topic = "Day, evening and night", Text =
                "Each villager has a day job, an evening, and a night. Give those who are willing a job for the evening. The moon puts one on the night watch: they sleep by day, and the others rest easier. When you sleep the night through, so do they." },
        };

        private static bool s_added;
        private static float s_lookAt;

        private static bool On => VillagerConfig.HuginTips == null || VillagerConfig.HuginTips.Value;

        /// <summary>Our texts in the game's list, so its own ShowTutorial finds them.</summary>
        private static bool Ensure()
        {
            Tutorial tut = Tutorial.instance;
            if (tut == null || tut.m_texts == null) return false;
            if (s_added && tut.m_texts.Exists(x => x.m_name == Wanderer)) return true;
            foreach (T t in s_tips)
            {
                if (tut.m_texts.Exists(x => x.m_name == t.Key)) continue;
                tut.m_texts.Add(new Tutorial.TutorialText { m_name = t.Key, m_topic = t.Topic, m_label = t.Topic, m_text = t.Text });
            }
            s_added = true;
            return true;
        }

        /// <summary>Shows a tip on this PC unless this character has seen it.</summary>
        public static void Tip(string key)
        {
            if (!On) return;
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || p.HaveSeenTutorial(key)) return;
            try { if (Ensure()) p.ShowTutorial(key, false); }
            catch (System.Exception e) { VLog.Once("hugin", "Villagers: the raven's tip couldn't be shown: " + e.Message); }
        }

        /// <summary>Every 2 s: what's around you that you haven't been told about yet.</summary>
        public static void Tick()
        {
            if (!On || Time.time < s_lookAt) return;
            s_lookAt = Time.time + 2f;
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || p.InPlaceMode()) return;
            Vector3 me = p.transform.position;
            const float near = 8f;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid) continue;
                if (v.CurrentMode == Villager.Mode.Wild && Vector3.Distance(v.transform.position, me) < near) { Tip(Wanderer); break; }
                if (v.CurrentMode == Villager.Mode.Follow && v.IsMine(p)) { Tip(Follower); break; }
            }
            foreach (SettlementBanner b in SettlementBanner.All)
                if (b && Vector3.Distance(b.transform.position, me) < near) { Tip(Stone); break; }
            foreach (RoleSign s in RoleSign.All)
                if (s && Vector3.Distance(s.transform.position, me) < near) { Tip(Sign); break; }
            foreach (AreaMarker m in AreaMarker.All)
                if (m && m.m_kind == AreaMarker.Kind.Field && m.m_fenced && Vector3.Distance(m.transform.position, me) < near) { Tip(FieldGate); break; }
            foreach (DiningTable t in DiningTable.All)
                if (t && Vector3.Distance(t.transform.position, me) < near) { Tip(Table); break; }
            foreach (QuestBoard q in QuestBoard.All)
                if (q && Vector3.Distance(q.transform.position, me) < near) { Tip(Board); break; }
        }
    }
}
