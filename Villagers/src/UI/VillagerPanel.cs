using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// One villager's panel. Opened with More in the settings column beside their pack (E on them), or
    /// from their picture in the settlement panel and the roster (the key it had is gone).
    ///
    /// Left: their job (pick one outright), their evening, night and whom they help, follow, wait or work, stance and fighting role.
    /// Middle: their gear, slot by slot: Auto (they pick the best, as before) or an item you choose (GearLocks), and their pack.
    /// Right: the food they've eaten and how long it lasts, their quick slots, their pay (hire price, wages) and what they've
    /// done since you hired them (WorkLog). Every button sends the same requests as the keys, the wheel and the
    /// settlement panel, so only the owner can change anything. The panel closes when you walk more than 40 m away.
    /// </summary>
    internal class VillagerPanel : UiWindow<VillagerPanel>
    {
        private const float W = 1120f, H = 720f;
        private const float Pad = 34f;
        private const float ColA = Pad, ColAW = 340f;
        private const float ColB = 394f, ColBW = 346f;
        private const float ColC = 762f, ColCW = 326f;
        private const float Top = 96f;

        private Villager m_v;
        private bool m_jobView;
        private float m_askAt;
        private Text m_title;
        private float m_refreshAt;
        private readonly List<Action> m_refreshers = new List<Action>();

        // ---------- opening and closing ----------

        public static bool Open(Villager v)
        {
            if (v == null || !VillagerConfig.VillagerPanel.Value) return false;
            VillagerPanel vp = Show("VLG_VillagerPanel", W, H, "villager panel", w => w.m_v = v);
            if (vp == null) return false;
            vp.Refresh();
            return true;
        }

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsValid && m_v.CurrentMode != Villager.Mode.Wild && Vector3.Distance(p.transform.position, m_v.transform.position) <= 40f;

        protected override void Tick(Player p)
        {
            Approach.WindowOpen(m_v, p); // they stay while you look
            if (Time.time < m_refreshAt) return;
            Refresh();
        }

        private void Refresh()
        {
            m_refreshAt = Time.time + 1f;
            foreach (Action a in m_refreshers)
            {
                try { a(); }
                catch (Exception e) { VLog.Once("vpanel-refresh", "villager panel refresh: " + e.Message); }
            }
        }

        /// <summary>After a button: look again shortly, once the villager's PC has taken the change.</summary>
        private void Soon() => m_refreshAt = Time.time + 0.35f;

        private Player Me => Player.m_localPlayer;

        // ---------- building ----------

        protected override void Build()
        {
            Transform t = transform;
            m_title = UiKit.Title(t, "", Pad, 20f, 760f);
            m_title.color = UiKit.Orange;
            // their looks (job look, your picks, hair, colours), in their own window
            UiKit.IconBtn(t, "HelmetHat5|ArmorTunic4|CapeLinen", "Looks", W - Pad - 56f, 26f, 52f, 48f, () => { Villager v = m_v; LooksWindow.Open(v); }, "Looks: what they show, hair and colours");
            PartyUi.Make(t, () => m_v, W - Pad - 114f, 26f, 48f, Soon, out Action mark); // your companion, or not
            m_refreshers.Add(mark);
            // their name, for whoever hired them
            Button quill = UiKit.IconBtn(t, "Feathers", "Rename", W - Pad - 230f, 26f, 52f, 48f, () => RenameBox.Ask(m_v), "Give them another name");
            m_refreshers.Add(() =>
            {
                bool mine = m_v.IsMine(Player.m_localPlayer);
                if (quill.gameObject.activeSelf != mine) quill.gameObject.SetActive(mine);
            });
            // Prestige, once they reach level 20
            Button prestige = UiKit.IconBtn(t, "YmirRemains|TrophyEikthyr", "Prestige", W - Pad - 172f, 26f, 52f, 48f, () => { Villager v = m_v; PrestigeWindow.Open(v); },
                "Prestige: start again from level 5 and keep a path for good, or swap a trait");
            m_refreshers.Add(() =>
            {
                bool show = Prestige.On && m_v.IsMine(Player.m_localPlayer) && Leveling.Level(m_v) >= Leveling.MaxLevel && Prestige.Count(m_v) < Prestige.Max;
                if (prestige.gameObject.activeSelf != show) prestige.gameObject.SetActive(show);
            });
            m_refreshers.Add(() =>
            {
                string traits = Traits.Names(m_v); // what each does is under Work
                // the name alone in the title letters (the level and traits were small Norse letters no one could
                // read); those are on the name's hover.
                if (m_title.text != m_v.FullName) m_title.text = m_v.FullName;
                string what = m_v.CurrentMode == Villager.Mode.Work ? $"Working as {Villager.JobName(m_v.ActiveJob)}"
                    : m_v.CurrentMode == Villager.Mode.Follow ? "Following you" : "Waiting";
                string status = m_v.Status;
                // what they're doing and their health are on the name's hover.
                UiKit.Tip(m_title, m_v.FullName + "\n" + Leveling.Label(m_v, true) + CapLine() + (traits.Length > 0 ? "\n" + traits : "") + "\n" + what + (status.Length > 0 ? "\n" + status : "")
                    + $"\n{m_v.m_humanoid.GetHealth():0}/{m_v.m_humanoid.GetMaxHealth():0} health");
            });

            // experience towards the next level, under the name
            var xp = new UiKit.XpBar(t, (W - 560f) / 2f, 64f, 560f, 120f);
            m_refreshers.Add(() => xp.Show(m_v));

            BuildJobs(t);
            BuildDefaults(t);
            BuildOrders(t);
            BuildGear(t);
            BuildFood(t);
            BuildPay(t);
            BuildWork(t);
        }

        // ---------- left: jobs and orders ----------

        private void BuildJobs(Transform t)
        {
            Text heading = UiKit.Heading(t, "Day job", ColA, Top, ColAW);
            // a grid of job pictures for the day, each named on hover; the heading names the current one.
            // four to a row, square; the evening, the night and whom they help are one square each beside the grid.
            const int cols = 4;
            const float bw = 58f, bh = 58f, gx = 6f, gy = 6f;
            var buttons = new List<Button>();
            var jobsShown = new List<Villager.JobType>();
            for (int j = 0; j < Villager.JobCount; j++)
            {
                if (!Villager.Offered(j)) continue; // no Healer (the Steward heals)
                int i = jobsShown.Count;
                var job = (Villager.JobType)j;
                float x = ColA + (i % cols) * (bw + gx);
                float y = Top + 34f + (i / cols) * (bh + gy);
                Button b = UiKit.IconTab(t, VillagerIcons.Job(job), Villager.JobName(job), x, y, bw, bh, () => { m_v.RequestJob(Me, job); Soon(); });
                buttons.Add(b);
                jobsShown.Add(job);
            }
            string shownJob = "";
            m_refreshers.Add(() =>
            {
                for (int i = 0; i < buttons.Count; i++)
                {
                    UiKit.SetTabSelected(buttons[i], m_v.Shifts.Day == (int)jobsShown[i]);
                    bool open = m_v.JobOpen(jobsShown[i], out string hint); // jobs no settlement has opened for them are greyed
                    UiKit.Greyed(buttons[i], !open);
                    UiKit.Hint(buttons[i], hint);
                }
                string head = m_v.Shifts.Day < 0 ? "By day: in bed" : "Day job: " + m_v.SlotText(Villager.Slot.Day);
                if (shownJob != head) { shownJob = head; heading.text = head; }
            });

            float ex = ColA + cols * (bw + gx) + 12f;
            SlotBox(t, Villager.Slot.Evening, ex, Top + 34f, bw);
            SlotBox(t, Villager.Slot.Night, ex, Top + 34f + (bh + gy), bw);
            SlotBox(t, Villager.Slot.Help, ex, Top + 34f + 2f * (bh + gy), bw);
            UiKit.Tip(heading, "By day they do this job\nBeside it: their evening, their night, and whom they help when their own job has nothing for them");
        }

        /// <summary>A crafter's switch for the usual things of their craft. It's the whole settlement's, as on its Stock tab.</summary>
        private void BuildDefaults(Transform t)
        {
            Transform g = UiKit.Group(t, ColA, 424f, ColAW, 28f);
            Button b = UiKit.Switch(g, "Default crafts", 0f, 0f, ColAW, () => { StockControl.ToggleDefaults(m_v); Soon(); }, StockControl.SwitchTip);
            m_refreshers.Add(() =>
            {
                SettlementBanner stone = StockControl.CraftsAt(m_v);
                if (g.gameObject.activeSelf != (stone != null)) g.gameObject.SetActive(stone != null);
                if (stone != null) UiKit.SetSwitch(b, StockControl.Defaults(stone));
            });
        }

        /// <summary>The evening, the night or the help as one square: click for the next choice they'd take, Shift-click for
        /// none. The moon switches between bed and the night watch.</summary>
        private void SlotBox(Transform t, Villager.Slot slot, float x, float y, float size)
        {
            UiKit.IconButton made = ShiftUi.Make(t, () => m_v, slot, x, y, size, b =>
            {
                if (UiKit.Shift) m_v.RequestSlot(Me, slot, ShiftRules.None);
                else m_v.RequestSlot(Me, slot, NextChoice(slot));
                Soon();
            }, Soon, out System.Action refresh);
            m_refreshers.Add(() =>
            {
                refresh();
                if (slot == Villager.Slot.Evening) made.Hint.Text += "\nEach click goes to the next one, Shift-click for the evening off";
                if (slot != Villager.Slot.Help) return;
                bool maker = ShiftRules.IsMaker(m_v.Shifts.Day);
                if (made.B.gameObject.activeSelf != maker) made.B.gameObject.SetActive(maker);
                made.Hint.Text += "\nEach click goes to the next one, Shift-click for nobody";
            });
        }

        /// <summary>The next choice for a slot after the one it has, passing over what isn't open or they won't do.</summary>
        private int NextChoice(Villager.Slot slot)
        {
            List<int> all = ShiftUi.Choices(slot);
            int at = Mathf.Max(0, all.IndexOf(ShiftUi.JobIn(m_v, slot)));
            for (int k = 1; k <= all.Count; k++)
            {
                int job = all[(at + k) % all.Count];
                if (ShiftUi.Why(m_v, slot, job).Length == 0) return job;
            }
            return ShiftRules.None;
        }

        private void BuildOrders(Transform t)
        {
            const float y0 = 478f;
            UiKit.Heading(t, "Orders", ColA, y0, ColAW);

            // Follow, wait or work.
            var modes = new[] { Villager.Mode.Follow, Villager.Mode.Wait, Villager.Mode.Work };
            var modeNames = new[] { "Follow me", "Wait here", "Work here" };
            var modeIcons = new[] { VillagerIcons.Follow, VillagerIcons.Wait, VillagerIcons.WorkHere };
            var modeBtns = new List<Button>();
            // the wheel's pictures for these orders. Pictures only, named on hover, with what
            // they're doing now beside them.
            const float mw = 60f;
            for (int i = 0; i < modes.Length; i++)
            {
                Villager.Mode m = modes[i];
                modeBtns.Add(UiKit.IconTab(t, VillagerIcons.Find(modeIcons[i]), modeNames[i], ColA + i * (mw + 8f), y0 + 32f, mw, 38f, () => { m_v.RequestMode(Me, m); Soon(); }));
            }
            Text modeNow = UiKit.Label(t, "", ColA + 3f * (mw + 8f) + 6f, y0 + 40f, ColAW - 3f * (mw + 8f) - 6f, 24f, UiKit.SizeSmall);
            int shownMode = -1;
            m_refreshers.Add(() =>
            {
                for (int i = 0; i < modes.Length; i++) UiKit.SetTabSelected(modeBtns[i], m_v.CurrentMode == modes[i]);
                int cm = (int)m_v.CurrentMode;
                if (shownMode == cm) return;
                shownMode = cm;
                modeNow.text = m_v.CurrentMode == Villager.Mode.Follow ? "Following you" : m_v.CurrentMode == Villager.Mode.Wait ? "Waiting"
                    : m_v.CurrentMode == Villager.Mode.Work ? "Working" : "";
            });

            // Stance.
            Text sCap = UiKit.Label(t, "Stance", ColA, y0 + 76f, ColAW, 22f, UiKit.SizeSmall);
            sCap.color = UiKit.Dim;
            var stanceBtns = new List<Button>();
            const float sw = 79f;
            for (int i = 0; i < Stances.Names.Length; i++)
            {
                var st = (Stances.Stance)i;
                // the stance's picture (as on the wheel) instead of its name, which didn't fit beside one; the
                // name shows in the "Stance:" line above and on hover.
                Button sb = UiKit.Tab(t, "", ColA + i * (sw + 8f), y0 + 98f, sw, 30f, () =>
                {
                    Orders.Set(Me, m_v, Stances.K_Stance, (int)st);
                    Soon();
                });
                Sprite si = VillagerIcons.Find(Stances.Icons[i]);
                if (si != null) UiKit.Icon(sb.transform, si, (sw - 24f) / 2f, 3f, 24f).raycastTarget = false;
                else { Text st0 = UiKit.ButtonText(sb); if (st0 != null) st0.text = Stances.Names[i]; }
                UiKit.Hint(sb, Stances.Names[i] + ": " + Stances.Tips[i]);
                stanceBtns.Add(sb);
            }
            int shownStance = -1;
            Text sTip = UiKit.Label(t, "", ColA, y0 + 132f, ColAW, 40f, UiKit.SizeSmall - 2);
            sTip.color = UiKit.Dim;
            m_refreshers.Add(() =>
            {
                Stances.Stance cur = Stances.Of(m_v);
                for (int i = 0; i < stanceBtns.Count; i++) UiKit.SetTabSelected(stanceBtns[i], (int)cur == i);
                if (shownStance != (int)cur) { shownStance = (int)cur; sCap.text = "Stance: " + UiKit.Col(UiKit.HexOrange, Stances.Name(cur)); }
                sTip.text = Stances.Applies(m_v) ? "" : "Stances apply while they follow you or wait."; // the tip itself is on hover
            });

            // Fighting role.
            if (VillagerConfig.SmartCombat.Value)
            {
                // the role's icon. The icon is the button (it was a Change role button beside the name).
                var roleBtn = new UiKit.IconButton(t, null, "Role", ColA, y0 + 172f, 42f, 42f, () => { m_v.RequestNextRole(Me); Soon(); },
                    "Fighting role: click for the next one", UiKit.SizeSmall);
                Text role = UiKit.Label(t, "", ColA + 50f, y0 + 168f, ColAW - 50f, 24f, UiKit.SizeSmall);
                // a gear kit for each role: click a role's small icon to save their gear picks as its kit
                var kits = new List<UiKit.IconButton>();
                for (int k = 0; k < CombatRole.Count; k++)
                {
                    var kr = (CombatRole.Role)k;
                    kits.Add(new UiKit.IconButton(t, VillagerIcons.Role(kr), CombatRole.Name(kr).Substring(0, 1), ColA + 50f + k * 30f, y0 + 194f, 26f, 26f,
                        () => { if (m_v.RequestSaveKit(Me, kr)) Me?.Message(MessageHud.MessageType.TopLeft, $"{m_v.VName}: gear picks saved as the {CombatRole.Name(kr)} kit"); Soon(); },
                        "", UiKit.SizeSmall));
                }
                Text kitShort = UiKit.Label(t, "", ColA + 50f + CombatRole.Count * 30f + 4f, y0 + 196f, ColAW - 54f - CombatRole.Count * 30f, 24f, UiKit.SizeSmall - 2);
                m_refreshers.Add(() =>
                {
                    for (int k = 0; k < kits.Count; k++)
                    {
                        string[] kit = m_v.Kit(k);
                        kits[k].Dim(kit == null);
                        string list = kit == null ? "none saved" : string.Join(", ", kit.Where(x => x.Length > 0).Select(UiKit.ItemName));
                        kits[k].Hint.Text = $"{CombatRole.Name((CombatRole.Role)k)} kit: {(list.Length > 0 ? list : "all Auto")}\nClick to save their gear picks now as this kit."
                            + "\nSwitching to this role then fetches the kit from the settlement's chests.";
                    }
                    string miss = m_v.KitShort;
                    kitShort.text = m_v.KitBusy ? "fetching kit..." : miss.Length > 0 ? $"<color={UiKit.HexRed}>missing {miss}</color>" : "";
                    UiKit.Tip(kitShort, miss.Length > 0 ? "Not in any settlement chest at the last role switch: worn by someone else, or gone" : "");
                });
                int shownRole = -1, shownEff = -1;
                m_refreshers.Add(() =>
                {
                    CombatRole.Role chosen = CombatRole.Chosen(m_v);
                    CombatRole.Role eff = CombatRole.Effective(m_v);
                    int key = (int)chosen + (CombatRole.IsAuto(m_v) ? 100 : 0); // Auto shows as such
                    if (shownRole == key && shownEff == (int)eff) return;
                    shownRole = key; shownEff = (int)eff;
                    roleBtn.Set(VillagerIcons.Role(chosen), "Role");
                    role.text = "Role: " + CombatRole.Label(m_v) + (eff != chosen ? $" (as {CombatRole.Name(eff)} for now)" : "");
                });
            }
        }

        // ---------- middle: gear ----------

        private void BuildGear(Transform t)
        {
            UiKit.Tip(UiKit.Heading(t, "Equipment", ColB, Top, ColBW),
                "Auto: they wear the best they carry. Pick an item and they use it whenever it's in their pack.");
            const float rowH = 44f; // ten slots now (trinket, ring, belt), so a little tighter
            for (int i = 0; i < GearLocks.Count; i++)
                GearRow(t, (GearLocks.Slot)i, Top + 76f + i * rowH);

            float yb = Top + 76f + GearLocks.Count * rowH + 6f;
            // a chest picture, named on hover, in place of the "Open their pack" button.
            UiKit.IconBtn(t, "piece:piece_chest_wood|piece:piece_chest", "Pack", ColB, yb - 2f, 46f, 40f, () =>
            {
                Villager v = m_v;
                Close();
                if (v != null && !v.OpenPackFor(Me)) Me?.Message(MessageHud.MessageType.Center, $"{v.VName}'s pack isn't ready yet");
            }, "Open their pack");
            Text armor = UiKit.Label(t, "", ColB + 58f, yb + 7f, ColBW - 58f, 26f, UiKit.SizeSmall);
            m_refreshers.Add(() => armor.text = $"Armor {VillagerArmor.BodyArmor(m_v.m_humanoid):0}");
        }

        private void GearRow(Transform t, GearLocks.Slot slot, float y)
        {
            UiKit.Inset(t, ColB, y, ColBW, 40f, 0.35f);
            Image icon = UiKit.Icon(t, null, ColB + 5f, y + 4f, 32f);
            Text cap = UiKit.Label(t, GearLocks.Names[(int)slot], ColB + 44f, y + 1f, 208f, 18f, UiKit.SizeSmall - 3);
            cap.color = UiKit.Dim;
            Text name = UiKit.Label(t, "", ColB + 44f, y + 17f, 208f, 22f, UiKit.SizeSmall - 1);
            UiKit.Btn(t, "<", ColB + 262f, y + 5f, 38f, 30f, () => StepGear(slot, -1), UiKit.SizeSmall);
            UiKit.Btn(t, ">", ColB + 304f, y + 5f, 38f, 30f, () => StepGear(slot, 1), UiKit.SizeSmall);
            m_refreshers.Add(() =>
            {
                string chosen = GearLocks.Of(m_v, slot);
                ItemDrop.ItemData worn = Worn(slot);
                string wornPrefab = worn != null ? ItemUtil.PrefabName(worn) : "";
                Sprite s = worn != null ? worn.GetIcon() : (chosen.Length > 0 ? UiKit.ItemIcon(chosen) : null);
                icon.sprite = s;
                icon.gameObject.SetActive(s != null);
                icon.color = worn != null ? Color.white : new Color(1f, 1f, 1f, 0.4f);
                string wornName = worn != null ? Localization.instance.Localize(worn.m_shared.m_name) : "nothing";
                if (chosen.Length == 0) name.text = $"Auto: {wornName}";
                else if (chosen == wornPrefab) name.text = $"<color={UiKit.HexOrange}>{UiKit.ItemName(chosen)}</color>";
                else name.text = $"<color={UiKit.HexRed}>{UiKit.ItemName(chosen)}</color> (not in pack)";
            });
        }

        private ItemDrop.ItemData Worn(GearLocks.Slot s)
        {
            Humanoid h = m_v.m_humanoid;
            switch (s)
            {
                case GearLocks.Slot.Weapon: return h.m_rightItem ?? (h.m_leftItem != null && GearLocks.Fits(s, h.m_leftItem) ? h.m_leftItem : null);
                case GearLocks.Slot.Shield: return h.m_leftItem != null && GearLocks.Fits(s, h.m_leftItem) ? h.m_leftItem : null;
                case GearLocks.Slot.Helmet: return h.m_helmetItem;
                case GearLocks.Slot.Chest: return h.m_chestItem;
                case GearLocks.Slot.Legs: return h.m_legItem;
                case GearLocks.Slot.Cape: return h.m_shoulderItem;
                case GearLocks.Slot.Utility: return h.m_utilityItem;
                case GearLocks.Slot.Trinket: return m_v.ShownIn(GearSlots.Trinket);
                case GearLocks.Slot.Ring: return m_v.ShownIn(GearSlots.Ring);
                case GearLocks.Slot.Belt: return m_v.ShownIn(GearSlots.Belt);
            }
            return null;
        }

        private void StepGear(GearLocks.Slot slot, int dir)
        {
            List<string> opts = GearLocks.Options(m_v, slot);
            int i = opts.IndexOf(GearLocks.Of(m_v, slot));
            if (i < 0) i = 0;
            string next = opts[(i + dir + opts.Count) % opts.Count];
            if (!GearLocks.Set(Me, m_v, slot, next)) return;
            if (opts.Count == 1) Me?.Message(MessageHud.MessageType.Center, $"{m_v.VName} carries nothing for that slot; put it in their pack first");
            Soon();
        }

        // ---------- right: food, pay and work ----------

        private void BuildFood(Transform t)
        {
            UiKit.Heading(t, "Food", ColC, Top, ColCW);
            var names = new Text[3];
            var bars = new UiKit.Bar[3];
            var mins = new Text[3];
            var foodIcons = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                float y = Top + 34f + i * 28f;
                foodIcons[i] = UiKit.Icon(t, null, ColC, y, 22f);
                names[i] = UiKit.Label(t, "", ColC + 26f, y, 144f, 24f, UiKit.SizeSmall);
                bars[i] = new UiKit.Bar(t, ColC + 174f, y + 5f, 90f, 13f, UiKit.Green);
                mins[i] = UiKit.Label(t, "", ColC + 268f, y, 58f, 24f, UiKit.SizeSmall - 2);
                mins[i].color = UiKit.Dim;
            }
            Text extra = UiKit.Label(t, "", ColC, Top + 120f, ColCW, 44f, UiKit.SizeSmall - 2);
            extra.color = UiKit.Dim;
            m_refreshers.Add(() =>
            {
                List<VillagerFood.FoodNow> foods = m_v.m_food.Current();
                for (int i = 0; i < 3; i++)
                {
                    bool has = i < foods.Count;
                    bars[i].Show(has);
                    Sprite fsp = has ? VillagerIcons.Item(foods[i].Item) : null;
                    if (foodIcons[i].sprite != fsp) { foodIcons[i].sprite = fsp; foodIcons[i].gameObject.SetActive(fsp != null); }
                    if (!has)
                    {
                        names[i].text = i == 0 ? $"<color={UiKit.HexRed}>Hungry: nothing eaten</color>" : "";
                        mins[i].text = "";
                        continue;
                    }
                    VillagerFood.FoodNow f = foods[i];
                    names[i].text = f.Display;
                    bars[i].Set(f.Frac, f.Frac > 0.25f ? UiKit.Green : UiKit.Yellow);
                    mins[i].text = $"{f.MinutesLeft:0} min";
                }
                var quick = QuickSlots.Of(m_v).Where(q => q.Length > 0).Select(q => UiKit.ItemName(q)).ToList();
                string stam = m_v.m_food.DescribeStamina();
                extra.text = (quick.Count > 0 ? "Quick slots: " + string.Join(", ", quick) : "No quick slots")
                    + (stam.Length > 0 ? "\n" + stam : "");
            });
        }

        private void BuildPay(Transform t)
        {
            const float y0 = Top + 172f;
            UiKit.Heading(t, "Pay and needs", ColC, y0, ColCW); // needs
            // pays their owed wages from your own coins; only there with wages on, or some still owed
            Button payBtn = UiKit.Btn(t, "Pay", ColC + ColCW - 110f, y0, 110f, 28f, () => { Wages.PayFromPack(Me, m_v); Soon(); }, UiKit.SizeSmall);
            Text payText = UiKit.ButtonText(payBtn);
            HoverHint payHint = UiKit.Hint(payBtn, "");
            m_refreshers.Add(() =>
            {
                int owed = Wages.Owed(m_v);
                bool show = m_v.IsMine(Me) && (Wages.Wage > 0 || owed > 0);
                if (payBtn.gameObject.activeSelf != show) payBtn.gameObject.SetActive(show);
                if (!show) return;
                int have = Me.GetInventory().CountItems("$item_coins");
                if (payText != null) payText.text = owed > 0 ? $"Pay {(have > 0 ? Mathf.Min(owed, have) : owed)}" : "Pay";
                UiKit.Greyed(payBtn, owed <= 0 || have <= 0);
                payHint.Text = owed <= 0 ? "They aren't owed any wages"
                    : have <= 0 ? $"They're owed {owed} coins. You have none on you"
                    : have < owed ? $"Pay {have} of the {owed} coins they're owed, all you have on you"
                    : $"Pay the {owed} coins they're owed from your own pack";
            });
            Text pay = UiKit.Label(t, "", ColC, y0 + 32f, ColCW, 72f, UiKit.SizeSmall - 2);
            HoverHint why = UiKit.Tip(pay, ""); // what the happiness is made of, on hover
            m_refreshers.Add(() =>
            {
                int friends = 0, rivals = 0;
                string bonds = Bonds.On ? Bonds.Describe(m_v, out friends, out rivals) : "";
                if (why != null) why.Text = (Needs.On ? "Happiness\n" + Mood.Breakdown(m_v) : "") + (bonds.Length > 0 ? "\n\n" + bonds : "");
                var sb = new StringBuilder(Wages.HireText(m_v));
                // friends and rivals, by name on hover
                if (friends + rivals > 0)
                    sb.Append("\n" + string.Join("  ", new[] {
                        friends > 0 ? $"<color={UiKit.HexGreen}>{friends} friend{(friends == 1 ? "" : "s")}</color>" : "",
                        rivals > 0 ? $"<color={UiKit.HexRed}>{rivals} rival{(rivals == 1 ? "" : "s")}</color>" : "" }.Where(x => x.Length > 0)));
                int wage = Wages.WageOf(m_v); // thrifty and greedy
                if (wage <= 0) sb.Append("\nNo daily wage (DailyWage is 0)");
                else
                {
                    sb.Append($"\nWage {wage} coins a day while working; paid {Wages.Paid(m_v)} so far");
                    int owed = Wages.Owed(m_v);
                    if (owed > 0) sb.Append($"\n<color={(Wages.OnStrike(m_v) ? UiKit.HexRed : UiKit.HexYellow)}>Owed {owed} coins{(Wages.OnStrike(m_v) ? ": not working until paid" : "")}</color>");
                }
                string needs = Needs.Describe(m_v);
                if (needs.Length > 0)
                {
                    float h = Needs.Happiness(m_v);
                    sb.Append($"\n<color={(h < 35f ? UiKit.HexRed : h < 75f ? UiKit.HexYellow : UiKit.HexGreen)}>{needs}</color>");
                    if (Leaving.Warned(m_v)) sb.Append($"\n<color={UiKit.HexRed}>Thinking of leaving</color>");
                }
                pay.text = sb.ToString();
            });
        }

        private void BuildWork(Transform t)
        {
            const float y0 = Top + 280f;
            // two views here: the work done, and the job right now (asked from the game that runs the villager)
            float tw = (ColCW - 8f) / 2f;
            Button workTab = UiKit.Tab(t, "Work done", ColC, y0, tw, 28f, () => { m_jobView = false; Soon(); });
            Button jobTab = UiKit.Tab(t, "Job now", ColC + tw + 8f, y0, tw, 28f, () => { m_jobView = true; m_askAt = 0f; JobReport.Ask(m_v); Soon(); });
            RectTransform content = UiKit.ScrollArea(t, ColC, y0 + 32f, ColCW, H - (y0 + 32f) - 26f, out _);
            Text log = UiKit.Label(content, "", 4f, 2f, ColCW - 24f, 1200f, UiKit.SizeSmall - 1);
            m_refreshers.Add(() =>
            {
                UiKit.SetTabSelected(workTab, !m_jobView);
                UiKit.SetTabSelected(jobTab, m_jobView);
                string text;
                if (m_jobView)
                {
                    if (Time.time >= m_askAt) { m_askAt = Time.time + 2f; JobReport.Ask(m_v); }
                    text = JobReport.LastAnswer(m_v) ?? $"Asking {m_v.RunnerLabel}'s game what {m_v.VName} is doing...";
                }
                else text = WorkText();
                log.text = text;
                UiKit.SetContentHeight(content, 22f * (text.Count(c => c == '\n') + 2) + 22f * (text.Length / 40));
            });
        }

        private string WorkText()
        {
            Dictionary<string, long> d = WorkLog.Read(m_v);
            var sb = new StringBuilder();
            long sec = WorkLog.Count(d, "#worksec");
            Traits.T[] traits = Traits.Of(m_v);
            if (traits.Length > 0) sb.Append("Traits: " + string.Join("; ", traits.Select(x => $"{Traits.Name(x)}, {Traits.Describe(x)}")) + "\n\n");
            sb.Append($"Time at work: {sec / 3600} h {sec % 3600 / 60} min");
            Line(sb, "Kills", WorkLog.Count(d, "#kill"));
            Line(sb, "Old pieces recycled", WorkLog.Count(d, "#recycled"));
            Line(sb, "Buildings repaired", WorkLog.Count(d, "#fixed"));
            Line(sb, "Coins taken in trading", WorkLog.Count(d, "#coins"));
            Line(sb, "Wages paid out as steward", WorkLog.Count(d, "#paid"));
            Line(sb, "Seconds spent training others", WorkLog.Count(d, "#trained"));
            Line(sb, "Fires lit at the Religious site", WorkLog.Count(d, "#lit"));
            Line(sb, "Errands run", WorkLog.Count(d, "#errand")); // the Bard's deliveries
            Items(sb, "Stored in chests", WorkLog.Items(d, "s:", 10));
            Items(sb, "Made", WorkLog.Items(d, "c:", 8));
            Items(sb, "Ate", WorkLog.Items(d, "e:", 6));
            if (d.Count == 0) sb.Append("\n\nNothing yet.");
            return sb.ToString();
        }

        private static void Line(StringBuilder sb, string label, long n)
        {
            if (n > 0) sb.Append($"\n{label}: {n}");
        }

        private static void Items(StringBuilder sb, string heading, List<KeyValuePair<string, long>> items)
        {
            if (items.Count == 0) return;
            sb.Append($"\n\n<color={UiKit.HexOrange}>{heading}</color>");
            foreach (var kv in items) sb.Append($"\n{UiKit.ItemName(kv.Key)} × {kv.Value}");
        }

        /// <summary>The soft cap on the name's hover: full experience up to this level.</summary>
        private string CapLine()
        {
            if (!Leveling.On || m_v == null) return "";
            int l = Leveling.Level(m_v), cap = Leveling.SoftCap(m_v);
            if (l >= Leveling.MaxLevel) return "";
            return l >= cap ? $"\nPast {cap}: learns slowly until the next boss falls" : $"\nLearns in full up to level {cap}";
        }
    }
}
