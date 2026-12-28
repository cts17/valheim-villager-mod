using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // The Fighting tab: stance, party role with its kit, formation, paths, habits.
    internal partial class VillagerPanel
    {
        internal static readonly string[] StanceSays =
        {
            "Your attackers first, then the nearest", "Chases anything in sight",
            "Your target only, else blocks", "Backs off toward you"
        };

        internal static readonly string[] FormationSays =
        {
            "Changes with the ground", "Two lines", "Single file",
            "Ring", "Wide line"
        };

        internal static readonly string[] FormationIcons = { "Compass|Wishbone", "ArrowFlint|ArrowWood", "SpearFlint", "ShieldBronzeBuckler|ShieldWood", "piece:stake_wall|piece:piece_sharpstakes" };

        internal class Habit { public string Key, Icon, Name, Full, On, Off; }

        /// <summary>The habits a companion has unless you take them away. The keys say "off", so on is the usual.</summary>
        internal static readonly Habit[] Habits =
        {
            new Habit { Key = Orders.K_NoMeads, Icon = "MeadHealthMinor|Tankard", Name = "Meads", Full = "Auto-drink", On = "When low", Off = "Only on order" },
            new Habit { Key = Orders.K_NoThrow, Icon = "SpearFlint|SpearBronze", Name = "Spear", Full = "Spear throws", On = "At far enemies", Off = "Never" },
            new Habit { Key = Orders.K_NoCatchUp, Icon = "TrophyDeer|HardAntler", Name = "Catch up", Full = "Catch up", On = "Brought to you", Off = "On foot" },
            new Habit { Key = Orders.K_WaitForYou, Icon = "KnifeFlint|KnifeCopper", Name = "Fights", Full = "Starts fights", On = "By stance", Off = "After your first hit" },
        };

        private static string HabitAbout(Habit h) =>
            $"On: {h.On}.\nOff: {h.Off}." + (h.Key == Orders.K_WaitForYou ? "\nThey always defend the group" : "");

        private int m_path = -1;

        private void FightingTab(Page page)
        {
            Villager v = m_v;
            bool smart = VillagerConfig.SmartCombat.Value;
            var ids = new List<string> { "stance" };
            if (smart) { ids.Add("role"); ids.Add("kit"); }
            ids.Add("form");
            if (Specialisations.On) ids.Add("path");
            for (int i = 0; i < Habits.Length; i++) ids.Add("h" + i);
            Settle(ids.ToArray());

            Stances.Stance st = Stances.Of(v);
            Line(page, "stance", Stances.Icons[(int)st], "Stance", Stances.Name(st), null, "Who they fight while with you\nOnly for them");
            CombatRole.Role chosen = CombatRole.Chosen(v), eff = CombatRole.Effective(v);
            if (smart)
            {
                Line(page, "role", VillagerIcons.Role(chosen), "Party role", CombatRole.IsAuto(v) ? "Auto" : CombatRole.Name(chosen), null, "Auto follows their gear");
                bool shortOf = v.KitShort.Length > 0;
                Line(page, "kit", "ArmorLeatherChest|ArmorRagsChest", "Role gear", v.KitBusy ? "On the way" : shortOf ? "Short" : v.Kit((int)chosen) != null ? "Saved" : "None", shortOf ? KitLook.Bad : (Color?)null, "Swapped from the chests with the role\nThe rest is Auto");
            }
            int form = Orders.Form(v);
            Line(page, "form", FormationIcons[form], "Formation", Formation.Choices[form], null, "Set for the whole party");
            int open = Specialisations.On ? Specialisations.OpenSlot(v) : -1;
            if (Specialisations.On) Line(page, "path", "HelmetBronze|HelmetLeather", "Path", open >= 0 ? "1 to pick" : PathsOf(v), open >= 0 ? KitLook.Needs : (Color?)null, "Four paths, two picks. " + (Prestige.On ? "They stay until a prestige" : "Permanent"));
            page.Left.Cap("Habits");
            for (int i = 0; i < Habits.Length; i++)
            {
                bool on = !Orders.IsOff(v, Habits[i].Key);
                Line(page, "h" + i, Habits[i].Icon, Habits[i].Name, on ? "On" : "Off", null, HabitAbout(Habits[i]));
            }

            Parts b = page.Body;
            string pick = s_pick[2];
            switch (pick)
            {
                case "stance":
                    b.Head(VillagerIcons.Find(Stances.Icons[(int)st]), "Stance");
                    for (int i = 0; i < Stances.Names.Length; i++)
                    {
                        int k = i;
                        Option(b, VillagerIcons.Find(Stances.Icons[i]), Stances.Names[i], StanceSays[i], (int)st == i, () => Orders.Set(Me, v, Stances.K_Stance, k));
                    }
                    break;
                case "role":
                    b.Head(VillagerIcons.Role(chosen), "Party role", eff != chosen ? $"{CombatRole.Name(eff)}, by gear" : "");
                    if (VillagerConfig.AutoRole.Value)
                        Option(b, VillagerIcons.Find("ArmorLeatherChest|ArmorRagsChest"), "Auto", "By gear", CombatRole.IsAuto(v), () => v.RequestAutoRole(Me));
                    for (int i = 0; i < CombatRole.Count; i++)
                    {
                        var r = (CombatRole.Role)i;
                        Option(b, VillagerIcons.Role(r), CombatRole.Name(r), RoleSays[i], !CombatRole.IsAuto(v) && chosen == r, () => v.RequestRole(Me, r));
                    }
                    break;
                case "kit": KitBody(page, chosen); break;
                case "form":
                    b.Head(VillagerIcons.Find(FormationIcons[form]), "Formation", "Whole party");
                    for (int i = 0; i < Formation.Choices.Length; i++)
                    {
                        int k = i;
                        Option(b, VillagerIcons.Find(FormationIcons[i]), Formation.Choices[i], FormationSays[i], form == i, () => FormAll(k));
                    }
                    break;
                case "path": PathBody(page); break;
                default:
                    Habit h = Habits[pick[1] - '0'];
                    bool on = !Orders.IsOff(v, h.Key);
                    b.Head(VillagerIcons.Find(h.Icon), h.Name);
                    b.Check(h.Full, "", on, () => Orders.Set(Me, v, h.Key, on ? 1 : 0));
                    b.Text((on ? h.On : h.Off) + ".");
                    break;
            }
        }

        internal static readonly string[] RoleSays =
        {
            "Melee", "Shield", "Bow", "Staff", "Heals"
        };

        private void FormAll(int f)
        {
            Player p = Me;
            List<Villager> group = CompanionWheel.Companions(p).Where(x => x.CurrentMode == Villager.Mode.Follow).ToList();
            if (!group.Contains(m_v)) group.Add(m_v);
            foreach (Villager x in group) Orders.Set(p, x, Orders.K_Form, f);
        }

        /// <summary>The gear saved for their role, fetched when they take it up.</summary>
        private void KitBody(Page page, CombatRole.Role r)
        {
            Villager v = m_v;
            Parts b = page.Body;
            string name = CombatRole.Name(r);
            string[] kit = v.Kit((int)r);
            b.Head(VillagerIcons.Role(r), $"Gear as {name}", kit == null ? "None saved" : "Saved");
            if (kit != null)
            {
                bool any = false;
                for (int i = 0; i < kit.Length; i++)
                {
                    if (kit[i].Length == 0) continue;
                    any = true;
                    b.Row(UiKit.ItemIcon(kit[i]), UiKit.ItemName(kit[i]), "", GearLocks.Names[i], false, null);
                }
                if (!any) b.Text("Their choice", true);
            }
            if (v.KitBusy) b.Text("Fetching");
            else if (v.KitShort.Length > 0) b.Text(UiKit.Col(KitLook.HexBad, $"Missing: {v.KitShort}"));
            page.Foot.Big("Save\nSave worn gear", () =>
            {
                if (v.RequestSaveKit(Me, r)) Me?.Message(MessageHud.MessageType.TopLeft, $"{v.VName}: saved for {name}");
            });
        }

        // ---------- paths ----------

        private static string PathsOf(Villager v)
        {
            if (!Specialisations.ActiveRole(v, out CombatRole.Role r)) return "Pick a role";
            int n = 0;
            string last = "";
            for (int s = 0; s < Specialisations.AllSlots; s++)
            {
                int p = Specialisations.Picked(v, r, s);
                if (p < 0) continue;
                n++;
                last = Specialisations.Name((Specialisations.Path)p);
            }
            return n == 0 ? $"At level {Specialisations.SlotLevel(0)}" : n == 1 ? last : $"{n} taken";
        }

        private static int SlotOf(Villager v, CombatRole.Role r, int path)
        {
            for (int s = 0; s < Specialisations.AllSlots; s++) if (Specialisations.Picked(v, r, s) == path) return s;
            return -1;
        }

        private void PathBody(Page page)
        {
            Villager v = m_v;
            Parts b = page.Body;
            if (!Specialisations.ActiveRole(v, out CombatRole.Role r))
            {
                b.Head(VillagerIcons.Find("HelmetBronze|HelmetLeather"), "Path");
                b.Text("Needs a Party role");
                return;
            }
            int open = Specialisations.OpenSlot(v), level = Leveling.Level(v), next = -1;
            for (int s = 0; s < Specialisations.Slots; s++)
                if (Specialisations.Picked(v, r, s) < 0 && level < Specialisations.SlotLevel(s)) { next = Specialisations.SlotLevel(s); break; }
            if (m_path < 0 || Specialisations.RoleOf((Specialisations.Path)m_path) != r)
            {
                m_path = (int)Specialisations.PathOf(r, 0);
                for (int i = 0; i < Specialisations.PerRole; i++)
                    if ((SlotOf(v, r, (int)Specialisations.PathOf(r, i)) >= 0) != (open >= 0)) { m_path = (int)Specialisations.PathOf(r, i); break; }
            }
            var picked = (Specialisations.Path)m_path;
            b.Head(VillagerIcons.Role(r), $"{CombatRole.Name(r)} path", open >= 0 ? "Pick one" : next > 0 ? $"Next at level {next}" : "Both picked");
            for (int i = 0; i < Specialisations.PerRole; i++)
            {
                Specialisations.Path p = Specialisations.PathOf(r, i);
                int slot = SlotOf(v, r, (int)p);
                string tag = slot >= Specialisations.Slots ? "For good" : slot >= 0 ? "Theirs" : "";
                Row row = b.Row(slot >= 0 ? KitLook.Tick : KitLook.Star, Specialisations.Name(p), "", tag, p == picked, () => m_path = (int)p);
                row.RightColor = KitLook.Good;
                row.About = Specialisations.Does(p) + "\n" + UiKit.Col(KitLook.HexGood, Specialisations.Buff(p));
            }
            b.Space(4f);
            b.Text(UiKit.Col(KitLook.HexGood, Specialisations.Buff(picked)));
            if (SlotOf(v, r, m_path) >= 0) return;
            if (open >= 0) b.More(Prestige.On ? "A path stays until a prestige" : "Permanent");
            page.Foot.Big(open >= 0 ? "Choose" : next > 0 ? $"Opens at level {next}" : "Both picked", () =>
            {
                Specialisations.Request(v, picked);
                Me?.Message(MessageHud.MessageType.Center, $"{v.VName} takes the {Specialisations.Name(picked)} path");
            }, open >= 0, "Yes, choose it");
        }
    }
}
