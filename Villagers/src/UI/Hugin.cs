using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The game's raven explains each part of Villagers the first time you meet it, once per character, the way
    /// it teaches the rest of the game (Player.ShowTutorial: a raven flies in with a topic and a text). Off with HuginTips.
    /// What he says is in HuginTexts.
    /// </summary>
    internal static class Hugin
    {
        public const string Wanderer = "vlg_wanderer", Stranger = "vlg_stranger", Follower = "vlg_follower", Wheel = "vlg_wheel", Party = "vlg_party",
            Ready = "vlg_ready", LeftBehind = "vlg_leftbehind", Path = "vlg_path", Prestige = "vlg_prestige",
            Down = "vlg_down", Fallen = "vlg_fallen", Alarm = "vlg_alarm", ShipFight = "vlg_shipfight",
            Stone = "vlg_stone", Tier = "vlg_tier", Reputation = "vlg_reputation", Families = "vlg_families", Child = "vlg_child", Winter = "vlg_winter", Tax = "vlg_tax", Shifts = "vlg_shifts", Stock = "vlg_stock", Requests = "vlg_requests", Sign = "vlg_sign",
            Chest = "vlg_chest", ChestLabel = "vlg_chestlabel", Meals = "vlg_meals", Table = "vlg_table", Feast = "vlg_feast",
            Leaving = "vlg_leaving", Friends = "vlg_friends", FieldGate = "vlg_fieldgate", Pen = "vlg_pen", Forest = "vlg_forest",
            Fishing = "vlg_fishing", Camp = "vlg_camp", CampKinds = "vlg_campkinds", Trips = "vlg_trips", Ships = "vlg_ships", Cargo = "vlg_cargo", Board = "vlg_board", Trader = "vlg_trader", Farm = "vlg_farm";

        private static float s_lookAt, s_fillAt;

        private static bool On => VillagerConfig.HuginTips == null || VillagerConfig.HuginTips.Value;

        /// <summary>Your keys and this server's settings, for the {names} in the texts.</summary>
        private static Dictionary<string, string> Words() => new Dictionary<string, string>
        {
            { "use", "$KEY_Use" }, { "alt", "$KEY_AltPlace" },
            { "point", Key(VillagerConfig.PointKey) }, { "party", Key(VillagerConfig.FormPartyKey) }, { "call", Key(VillagerConfig.RecallKey) },
            { "down", $"{VillagerConfig.DownSeconds.Value:0}" }, { "prestige", VillagerConfig.PrestigeLevel.Value.ToString() },
            { "raise", Respawner.Cost.ToString() },
            { "tomb", VillagerConfig.RaiseAtTombstone.Value ? $", or where they fell for {Respawner.TombCost}" : "" },
        };

        private static string Key(BepInEx.Configuration.ConfigEntry<BepInEx.Configuration.KeyboardShortcut> k)
        {
            string s = Villagers.LeftBehind.KeyText(k.Value);
            return s.Length > 0 ? s : "(no key set)";
        }

        /// <summary>Our texts in the game's list, so its own ShowTutorial finds them. Filled in anew now and then: a key may have changed.</summary>
        private static bool Ensure()
        {
            Tutorial tut = Tutorial.instance;
            if (tut == null || tut.m_texts == null) return false;
            if (Time.time < s_fillAt && tut.m_texts.Exists(x => x.m_name == Wanderer)) return true; // a hover asks every frame
            s_fillAt = Time.time + 5f;
            Dictionary<string, string> words = Words();
            foreach (HuginTexts.Tip t in HuginTexts.All)
            {
                string text = Localization.instance.Localize(HuginTexts.Say(t.Text, words));
                Tutorial.TutorialText had = tut.m_texts.Find(x => x.m_name == t.Key);
                if (had != null) had.m_text = text;
                else tut.m_texts.Add(new Tutorial.TutorialText { m_name = t.Key, m_topic = t.Topic, m_label = t.Topic, m_text = text });
            }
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
                bool close = Vector3.Distance(v.transform.position, me) < near;
                if (v.CurrentMode == Villager.Mode.Wild) { if (close && !v.IsResident && !v.IsChild) Tip(Petition.Visiting(v) ? Stranger : Wanderer); continue; }
                if (!v.IsMine(p)) continue;
                if (v.CurrentMode == Villager.Mode.Follow) Tip(Follower);
                if (!close) continue;
                if (v.IsDown) { Tip(Down); continue; }
                if (v.CurrentMode == Villager.Mode.Work && v.m_food.IsHungry) Tip(Meals);
                if (Specialisations.OpenSlot(v) >= 0) Tip(Path);
                if (Villagers.Prestige.On && Leveling.Level(v) >= Leveling.MaxLevel) Tip(Prestige);
            }
            if (VillagerConfig.PaidRaising.Value)
                foreach (Roster.Entry e in Roster.List)
                    if (e.Fallen) { Tip(Fallen); break; }
            foreach (SettlementBanner b in SettlementBanner.All)
                if (b && Vector3.Distance(b.transform.position, me) < near) { Tip(Stone); break; }
            foreach (RoleSign s in RoleSign.All)
                if (s && Vector3.Distance(s.transform.position, me) < near)
                {
                    Tip(Sign);
                    if (s.CurrentRole == RoleSign.Role.Farm) Tip(Farm);
                    break;
                }
            foreach (AreaMarker m in AreaMarker.All)
                if (m && Vector3.Distance(m.transform.position, me) < near)
                    Tip(m.m_kind == AreaMarker.Kind.Pen ? Pen : m.m_kind == AreaMarker.Kind.Forest ? Forest : m.m_kind == AreaMarker.Kind.Fishing ? Fishing : FieldGate);
            foreach (DiningTable t in DiningTable.All)
                if (t && Vector3.Distance(t.transform.position, me) < near) { Tip(Table); break; }
            foreach (QuestBoard q in QuestBoard.All)
                if (q && Vector3.Distance(q.transform.position, me) < near) { Tip(Board); break; }
        }
    }
}
