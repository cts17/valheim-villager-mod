using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // The Life tab: mood, pay, food, friends, traits, level, the work they've done, name, prestige.
    internal partial class VillagerPanel
    {
        private int m_keep = -1, m_drop = -1, m_take = -1; // what a prestige gives

        private bool CanPrestige => Prestige.On && m_v.IsMine(Me) && Leveling.Level(m_v) >= Leveling.MaxLevel && Prestige.Can(m_v, Me, out _);

        private void LifeTab(Page page)
        {
            Villager v = m_v;
            var ids = new List<string>();
            if (Needs.On) ids.Add("mood");
            ids.Add("pay");
            ids.Add("food");
            if (Bonds.On) ids.Add("bonds");
            if (Families.Ready) ids.Add("family");
            if (Traits.On) ids.Add("traits");
            if (Leveling.On) ids.Add("level");
            ids.Add("done");
            ids.Add("name");
            if (Prestige.On) ids.Add("prestige");
            Settle(ids.ToArray());

            float mood = Needs.Happiness(v);
            int owed = Wages.Owed(v), wage = Wages.WageOf(v), friends = 0, rivals = 0;
            if (Bonds.On) Bonds.Describe(v, out friends, out rivals);
            List<VillagerFood.FoodNow> foods = v.m_food.Current();
            Traits.T[] traits = Traits.Of(v);

            page.Left.Cap("Status");
            if (Needs.On) Line(page, "mood", "TrophyDeer|HardAntler", "Mood", $"{mood:0} %", MoodColor(mood), "Under 50: no evenings. Very low: they leave");
            Line(page, "pay", "Coins", "Pay", owed > 0 ? $"Owed {owed}" : wage > 0 ? "Paid" : "None", owed > 0 ? Wages.OnStrike(v) ? KitLook.Bad : KitLook.Needs : (Color?)null, "Paid from any chest. Unpaid, they strike");
            Line(page, "food", "CookedMeat|Raspberry", "Food", $"{foods.Count}/3", foods.Count == 0 ? KitLook.Bad : (Color?)null, "Three at once, best first\nSlots under the pack are used first");
            if (Bonds.On) Line(page, "bonds", "Tankard", "Friends", rivals > 0 ? $"{friends}, rivals {rivals}" : friends.ToString(), null, "Friends cheer each other. Keep rivals apart");
            if (Families.Ready) FamilyLine(page);
            if (Traits.On) Line(page, "traits", "Thistle|Dandelion", "Traits", traits.Length.ToString(), null, Prestige.On ? "Prestige can swap one" : null);
            page.Left.Cap("Record");
            if (Leveling.On) Line(page, "level", KitLook.Star, "Level", $"{Leveling.Level(v)}", null, $"Better at work, better in fights\nFull speed to {Leveling.SoftCap(v)}. Bosses raise it" + (Prestige.On ? $"\nPrestige at {Leveling.MaxLevel}" : ""));
            Line(page, "done", "Hammer", "Work done", "");
            page.Left.Cap("Changes");
            Line(page, "name", "piece:sign|Feathers", "Name", v.VName, null, "Owner only");
            if (Prestige.On)
            {
                bool can = CanPrestige;
                int times = Prestige.Count(v);
                Line(page, "prestige", "YmirRemains|TrophyEikthyr", "Prestige", can ? "Ready" : times > 0 ? Prestige.Roman(times) : $"Level {Leveling.MaxLevel}", can ? KitLook.Needs : (Color?)null, $"To level {Mathf.Clamp(VillagerConfig.PrestigeLevel.Value, 1, Leveling.MaxLevel - 1)}, one permanent gift");
            }

            Parts b = page.Body;
            string n = v.VName;
            switch (s_pick[4])
            {
                case "mood":
                    b.Head(VillagerIcons.Find("TrophyDeer|HardAntler"), "Mood", UiKit.Col("#" + ColorUtility.ToHtmlStringRGB(MoodColor(mood)), $"{mood:0} %"));
                    if (Leaving.Warned(v)) b.Text(UiKit.Col(KitLook.HexBad, "May leave"));
                    foreach (string line in Mood.Breakdown(v).Split('\n'))
                    {
                        // "<color=#..>+18</color>  fed": the words at the left, the number at the right
                        int cut = line.IndexOf("  ", StringComparison.Ordinal);
                        if (cut > 0) b.Fact(Sure(line.Substring(cut + 2)), line.Substring(0, cut));
                    }
                    string miss = Needs.Missing(v);
                    if (miss.Length > 0) { b.Line(); b.Text($"Misses: {miss}"); }
                    break;
                case "pay":
                    PayBody(page, wage, owed);
                    break;
                case "food":
                    b.Head(VillagerIcons.Find("CookedMeat|Raspberry"), "Food", foods.Count == 0 ? UiKit.Col(KitLook.HexBad, "Hungry") : "");
                    foreach (VillagerFood.FoodNow f in foods)
                        b.Meter(f.Display, $"{f.MinutesLeft:0} min", f.Frac, f.Frac > 0.25f ? UiKit.Green : UiKit.Yellow);
                    string stamina = v.m_food.DescribeStamina();
                    if (stamina.Length > 0) b.Text(stamina, true);
                    b.Line();
                    var first = QuickSlots.Of(v).Where(q => q.Length > 0).ToList();
                    b.Cap("Uses first");
                    if (first.Count == 0) b.Text("The best they have.");
                    else foreach (string q in first) { Cell c = b.Cell(UiKit.ItemIcon(q), v.PackReady ? QuickSlots.CountIn(v.Pack, q).ToString() : "", false, null); c.Hover = UiKit.ItemName(q); }
                    break;
                case "bonds":
                    b.Head(VillagerIcons.Find("Tankard"), "Friends", friends + rivals == 0 ? "None yet" : "");
                    foreach (string line in Bonds.Describe(v, out _, out _).Split('\n')) if (line.Length > 0) b.Text(line);
                    break;
                case "family": FamilyBody(page); break;
                case "traits":
                    b.Head(VillagerIcons.Find("Thistle|Dandelion"), "Traits");
                    foreach (Traits.T t in traits) { b.Text(KitLook.Bold(Traits.Name(t))); b.Text(Sure(Traits.Describe(t)), true); }
                    break;
                case "level": LevelBody(b); break;
                case "done": DoneBody(b); break;
                case "name":
                    b.Head(VillagerIcons.Find("piece:sign|Feathers"), v.FullName, Wages.HireText(v));
                    b.Fact("Hired by", v.OwnerName);
                    page.Foot.Big("Rename", () => RenameBox.Ask(v), v.IsMine(Me));
                    break;
                default: PrestigeBody(page); break;
            }
        }

        internal static Color MoodColor(float h) => h >= 75f ? KitLook.Good : h >= 50f ? KitLook.Soft : h >= 35f ? KitLook.Needs : KitLook.Bad;

        private void PayBody(Page page, int wage, int owed)
        {
            Villager v = m_v;
            Parts b = page.Body;
            int have = Me.GetInventory().CountItems("$item_coins"), pay = Mathf.Min(owed, have);
            b.Head(VillagerIcons.Find("Coins"), "Pay", wage > 0 ? "" : "No wage");
            if (wage > 0)
            {
                b.Fact("Wage", $"{wage} a day");
                b.Fact("Paid", Wages.Paid(v).ToString());
            }
            if (owed > 0) b.Fact("Owed", owed.ToString(), KitLook.Bad);
            if (Wages.OnStrike(v)) b.Text(UiKit.Col(KitLook.HexBad, "On strike"));
            else if (owed > 0) b.Text(UiKit.Col(KitLook.HexNeeds, "Too few coins in stock"));
            if (owed <= 0) return;
            var c = new Cost();
            c.Needs.Add(new Need { Icon = UiKit.ItemIcon("Coins"), Name = "Coins", Count = $"{have}/{owed}", Short = have < owed });
            page.Foot.Add(c);
            page.Foot.Big(have <= 0 ? "No coins" : $"Pay {pay} coins", () => Wages.PayFromPack(Me, v), have > 0 && v.IsMine(Me));
        }

        private void LevelBody(Parts b)
        {
            Villager v = m_v;
            int l = Leveling.Level(v), cap = Leveling.SoftCap(v);
            bool top = l >= Leveling.MaxLevel;
            b.Head(KitLook.LevelStar, $"Level {l}", top ? "Max" : $"Of {Leveling.MaxLevel}");
            if (!top) b.Meter("Experience", $"{Leveling.Xp(v):0}/{Leveling.XpToNext(l):0}", Leveling.Xp(v) / Mathf.Max(1f, Leveling.XpToNext(l)), UiKit.Orange);
            if (top) return;
            if (l >= cap) b.Text(UiKit.Col(KitLook.HexNeeds, $"Slow past {cap} until the next boss"));
            else b.Fact("Full speed to", $"level {cap}");
        }

        private void DoneBody(Parts b)
        {
            Villager v = m_v;
            Dictionary<string, long> d = WorkLog.Read(v);
            long sec = WorkLog.Count(d, "#worksec");
            b.Head(VillagerIcons.Find("Hammer"), "Work done", $"{sec / 3600} h {sec % 3600 / 60} min");
            void Line(string label, string key) { long n = WorkLog.Count(d, key); if (n > 0) b.Fact(label, n.ToString()); }
            Line("Kills", "#kill");
            Line("Recycled", "#recycled");
            Line("Repairs", "#fixed");
            Line("Sales", "#coins");
            Line("Wages paid", "#paid");
            long trained = WorkLog.Count(d, "#trained"); // in seconds
            if (trained > 0) b.Fact("Training", $"{Mathf.Max(1f, trained / 60f):0} min");
            Line("Fires lit", "#lit");
            Line("Visits", "#visit");
            Line("Errands", "#errand");
            void Things(string cap, string key, int max)
            {
                List<KeyValuePair<string, long>> l = WorkLog.Items(d, key, max);
                if (l.Count == 0) return;
                b.Cap(cap);
                foreach (KeyValuePair<string, long> kv in l)
                {
                    Cell c = b.Cell(UiKit.ItemIcon(kv.Key), Short(kv.Value), false, null);
                    c.Px = 52f;
                    c.Hover = $"{UiKit.ItemName(kv.Key)}\n{kv.Value}";
                }
            }
            Things("Gathered", "s:", 10);
            Things("Made", "c:", 10);
            Things("Eaten", "e:", 5);
            if (d.Count == 0) b.Text("Nothing yet.");
        }

        /// <summary>1234 as "1.2k", to fit under a picture.</summary>
        internal static string Short(long n) => n < 10000 ? n.ToString() : $"{n / 1000}k";

        // ---------- prestige ----------

        private void PrestigeBody(Page page)
        {
            Villager v = m_v;
            Parts b = page.Body;
            int times = Prestige.Count(v), back = Mathf.Clamp(VillagerConfig.PrestigeLevel.Value, 1, Leveling.MaxLevel - 1);
            bool can = Prestige.Can(v, Me, out string why);
            Sprite pic = VillagerIcons.Find("YmirRemains|TrophyEikthyr");
            if (times >= Prestige.Max)
            {
                b.Head(pic, $"Prestige {Prestige.Roman(times)}", "Max");
                return;
            }
            b.Head(pic, $"Prestige {Prestige.Roman(times + 1)}", $"To level {back}");
            if (!can) b.Text(UiKit.Col(KitLook.HexBad, why + "."));

            int most = Mathf.Max(0, VillagerConfig.MaxKeptSpecs.Value), kept = Specialisations.KeptCount(v);
            List<Specialisations.Path> paths = Specialisations.On && kept < most ? Specialisations.Keepable(v) : new List<Specialisations.Path>();
            Traits.T[] mine = Traits.On ? Traits.Of(v) : new Traits.T[0];
            if (m_keep >= 0 && !paths.Contains((Specialisations.Path)m_keep)) m_keep = -1;
            if (m_drop >= 0 && !mine.Contains((Traits.T)m_drop)) m_drop = m_take = -1;

            b.Cap($"Keep a path ({kept}/{most})");
            if (paths.Count == 0) b.Text(kept >= most ? "All kept" : "No path", true);
            foreach (Specialisations.Path p in paths)
            {
                var q = p;
                b.Row(VillagerIcons.Role(Specialisations.RoleOf(p)), Specialisations.Name(p), "", "", m_keep == (int)p, () => { m_keep = (int)q; m_drop = m_take = -1; }).About = Specialisations.Does(p) + "\n" + UiKit.Col(KitLook.HexGood, Specialisations.Buff(p));
            }
            b.Cap("Swap a trait");
            foreach (Traits.T t in mine)
            {
                var q = t;
                bool on = m_drop == (int)t;
                b.Row(VillagerIcons.Find("Thistle|Dandelion"), Traits.Name(t), on && m_take >= 0 ? "Becomes " + Traits.Name((Traits.T)m_take) : "", "", on, () => { m_drop = (int)q; m_take = -1; m_keep = -1; }).About = Sure(Traits.Describe(t));
                if (!on) continue;
                foreach (Traits.T o in Traits.Replacements(v, t))
                {
                    var r = o;
                    Choice c = b.Choice(Traits.Name(o), 2, m_take == (int)o, () => m_take = (int)r);
                    c.Hover = Traits.Name(o) + "\n" + Sure(Traits.Describe(o));
                }
            }
            b.Space(4f);
            b.Text(UiKit.Col(KitLook.HexBad, $"-{Mathf.Max(0, Leveling.Level(v) - back)} levels"));

            bool nothing = paths.Count == 0 && mine.Length == 0, chosen = m_keep >= 0 || (m_drop >= 0 && m_take >= 0) || nothing;
            page.Foot.Big(!can ? "Not yet" : chosen ? "Take prestige" : "Pick a gift", () =>
            {
                if (m_keep >= 0) Prestige.Request(v, Prestige.KeepPath, m_keep, 0);
                else if (m_take >= 0) Prestige.Request(v, Prestige.SwapTrait, m_drop, m_take);
                else Prestige.Request(v, Prestige.Nothing, 0, 0);
                m_keep = m_drop = m_take = -1;
            }, can && chosen, "Yes");
        }
    }
}
