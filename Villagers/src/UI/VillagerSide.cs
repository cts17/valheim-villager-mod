using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.114.0: the villager's settings, beside their pack. E on one of your villagers opens their pack in the game's
    /// inventory window; the gear view (GearView) sits on one side of it and this column on the other. It holds what the
    /// keys used to do, so the keys are gone:
    ///
    /// Top: their name and what they're doing, Follow me / Wait here / Work here, and More (the big villager panel, with
    /// gear choices, food, pay and the work they've done).
    ///
    /// In your party (following or waiting): stance, fighting role, the formation of everyone following you, three
    /// switches (drink meads on their own, throw their spear, catch up when left behind; see Orders) and Drink a healing
    /// mead, Stop attacking and Help up.
    ///
    /// Working: their job (a grid of job pictures, named on hover), second and third jobs, fighting role, bed, and for a
    /// guard their shift and patrol route; Open shop on a trader, Repair my gear on a steward and Requests on a blacksmith,
    /// cook or brewer.
    ///
    /// Every button sends the same request the panels and the wheel send. A button that needs the world (bed, route) or
    /// another window (shop, requests, More) closes the inventory first and does its part once it has gone.
    /// </summary>
    internal static class VillagerSide
    {
        private static readonly FieldInfo f_container = AccessTools.Field(typeof(InventoryGui), "m_currentContainer");

        // 0.124.2: everything on one square grid: S-sized slot buttons, Step apart, six across. In the villager window
        // the window's own edge is the padding and its name is over the whole window; alone, the column has both.
        // 0.124.4: four across and five down, each cell the pack's own slot size and spacing, so the column reads as part
        // of the inventory beside it.
        private static float S = 64f, G = 6f, Step = 70f;
        private const int Cols = 4;
        private static float W = Cols * Step - G + 28f, Pad = 14f, Inner = Cols * Step - G;
        private static float TopY = 40f, GroupY = 40f + Step + 8f;
        private const string MoverKey = "VLG_VillagerSide";

        private static GameObject s_panel;
        private static RectTransform s_rt;
        private static Transform s_parent;
        private static string s_side = "";
        private static bool s_builtOne; // 0.120.1
        internal static RectTransform Rect => s_panel != null && s_panel.activeInHierarchy ? s_rt : null;
        /// <summary>0.124.2: the villager the column is for (the villager window's name), else null.</summary>
        internal static Villager Current => s_panel != null && s_panel.activeInHierarchy ? s_v : null;
        /// <summary>0.124.2: what they're doing, for the hover on the villager window's name.</summary>
        internal static string Doing { get; private set; } = "";
        private static Transform s_party, s_work;
        private static Text s_title;
        private static Image s_titleIcon;
        private static readonly List<Action> s_refreshers = new List<Action>();

        private static VillagerPack s_pack;
        private static Villager s_v;
        private static float s_next;

        // A step that waits for the inventory to close (opening another window, or pointing at a bed or a light).
        private static Action s_after;
        private static float s_afterUntil;

        private static Player Me => Player.m_localPlayer;

        // ---------- every frame ----------

        /// <summary>From Plugin.Update on your own game, after GearView.Tick.</summary>
        public static void Tick(Player p)
        {
            try { TickInner(p); }
            catch (Exception e)
            {
                VLog.Once("villager-side", "The villager settings column stopped: " + e.Message);
                Hide();
            }
            RunAfter();
        }

        private static void TickInner(Player p)
        {
            InventoryGui gui = InventoryGui.instance;
            VillagerPack pack = null;
            if (VillagerConfig.SettingsColumn.Value && gui != null && f_container != null && InventoryGui.IsVisible())
            {
                Container c = f_container.GetValue(gui) as Container;
                if (c != null) pack = c.GetComponent<VillagerPack>();
            }
            if (pack == null || !pack.IsValid || gui.m_container == null) { Hide(); return; }

            if (pack != s_pack) { s_pack = pack; s_v = null; s_next = 0f; }
            if (s_v == null || !s_v.IsValid) s_v = Net.Find<Villager>(pack.VillagerId);
            if (s_v == null || !s_v.IsValid || !s_v.IsMine(p) || s_v.CurrentMode == Villager.Mode.Wild) { Hide(); return; }

            // Opposite the gear view (or on the left when the gear view is off).
            bool one = VillagerFrame.On; // 0.120.1: on the left, flush with the pack window
            string side = !one && VillagerConfig.GearView.Value && VillagerConfig.GearViewSide.Value == "Left" ? "Right" : "Left";
            Transform host = one ? VillagerFrame.Root : gui.m_container; // 0.120.2: in the villager's own window
            if (host == null) { Hide(); return; }
            if (s_panel == null || s_parent != host || s_side != side || s_builtOne != one) Build(host, side);
            if (s_panel == null) return;
            if (!s_panel.activeSelf) s_panel.SetActive(true);
            Place();

            if (Time.unscaledTime < s_next) return;
            s_next = Time.unscaledTime + 0.25f;
            Refresh();
        }

        private static void Hide()
        {
            ClosePicker();
            if (s_panel != null && s_panel.activeSelf) s_panel.SetActive(false);
            s_pack = null;
            s_v = null;
        }

        private static void Refresh()
        {
            foreach (Action a in s_refreshers)
            {
                try { a(); }
                catch (Exception e) { VLog.Once("villager-side-refresh", "villager settings column refresh: " + e.Message); }
            }
        }

        /// <summary>After a button: look again shortly, once the villager's PC has taken the change.</summary>
        private static void Soon() => s_next = Time.unscaledTime + 0.3f;

        /// <summary>Closes the inventory, then does the step once it has gone (a window opened at once would close with it).</summary>
        private static void AfterClosing(Action a)
        {
            s_after = a;
            s_afterUntil = Time.unscaledTime + 1.5f;
            if (InventoryGui.instance != null) InventoryGui.instance.Hide();
        }

        private static void RunAfter()
        {
            if (s_after == null) return;
            if (Time.unscaledTime > s_afterUntil) { s_after = null; return; }
            if (InventoryGui.IsVisible()) return;
            Action a = s_after;
            s_after = null;
            try { a(); }
            catch (Exception e) { Plugin.Log.LogWarning("Villagers: a villager settings button failed: " + e); }
        }

        // ---------- building ----------

        private static void Build(Transform parent, string side)
        {
            ClosePicker();
            if (s_panel != null) UnityEngine.Object.Destroy(s_panel);
            s_refreshers.Clear();
            s_parent = parent;
            s_side = side;
            s_builtOne = VillagerFrame.On;
            Pad = s_builtOne ? 0f : 14f;
            Step = GameUi.SlotStep;
            S = GameUi.SlotSize;
            G = Step - S;
            Inner = Cols * Step - G;
            W = Inner + 2f * Pad;
            TopY = s_builtOne ? 0f : 40f;
            GroupY = TopY + Step; // 0.124.4: the groups' rows continue the top row's grid

            float hParty = BuildHeightParty(), hWork = BuildHeightWork();
            float h = GroupY + Mathf.Max(hParty, hWork) + Pad;

            s_panel = UiKit.WoodPanel(parent, "VLG_VillagerSide", 0f, 0f, W, h, false);
            GameUi.DressPanel(s_panel);
            s_rt = s_panel.GetComponent<RectTransform>();
            bool left = side == "Left";
            s_rt.anchorMin = s_rt.anchorMax = new Vector2(left ? 0f : 1f, 1f);
            s_rt.pivot = new Vector2(left ? 1f : 0f, 1f);
            s_rt.sizeDelta = new Vector2(W, h);
            if (s_builtOne) VillagerFrame.Clear(s_panel); // 0.120.1: the frame draws the wood; dragging moves all of it
            else PanelMover.Attach(s_panel, MoverKey, false); // 0.117.0
            Transform t = s_panel.transform;

            BuildTop(t);
            s_party = UiKit.Group(t, 0f, GroupY, W, hParty);
            BuildParty(s_party);
            s_work = UiKit.Group(t, 0f, GroupY, W, hWork);
            BuildWork(s_work);
            s_refreshers.Add(() =>
            {
                bool working = s_v.CurrentMode == Villager.Mode.Work;
                if (s_work.gameObject.activeSelf != working) s_work.gameObject.SetActive(working);
                if (s_party.gameObject.activeSelf == working) s_party.gameObject.SetActive(!working);
            });
            Place();
        }

        private static void Place()
        {
            if (s_rt == null) return;
            bool left = s_side == "Left";
            if (s_builtOne) return; // 0.120.2: the villager window places it
            s_rt.anchoredPosition = new Vector2((left ? -8f : 8f) + VillagerConfig.SettingsColumnOffsetX.Value, VillagerConfig.SettingsColumnOffsetY.Value)
                                    + PanelMover.Offset(MoverKey); // 0.117.0: where you dragged it
        }

        private static void BuildTop(Transform t)
        {
            // 0.121.0: their job's icon by the name; what they're doing is on the name's hover.
            // 0.124.2: in the villager window the name is the window's own, over the whole of it.
            if (!s_builtOne)
            {
                s_titleIcon = UiKit.Icon(t, null, Pad, 8f, 28f);
                s_title = UiKit.Heading(t, "", Pad + 34f, 10f, Inner - 34f);
            }
            else { s_titleIcon = null; s_title = null; }
            s_refreshers.Add(() =>
            {
                Villager v = s_v;
                string what = v.CurrentMode == Villager.Mode.Work ? $"Working as {Villager.JobName(v.Job)}"
                    : v.CurrentMode == Villager.Mode.Follow ? "In your party, following you" : "In your party, waiting";
                if (v.IsDown) what = "Knocked out";
                string status = v.CurrentMode == Villager.Mode.Work ? v.Status : "";
                Doing = what + (status.Length > 0 ? "\n" + status : "");
                if (s_title == null) return;
                if (s_title.text != v.VName) s_title.text = v.VName;
                Sprite ji = VillagerIcons.For(v);
                if (s_titleIcon.sprite != ji) { s_titleIcon.sprite = ji; s_titleIcon.gameObject.SetActive(ji != null); }
                UiKit.Tip(s_title, v.VName + "\n" + Doing);
            });

            var modes = new[] { Villager.Mode.Follow, Villager.Mode.Wait, Villager.Mode.Work };
            var names = new[] { "Follow me", "Wait here", "Work here" };
            var tips = new[]
            {
                "Follow me\nThey join your party and come with you",
                "Wait here\nThey stay in your party and wait where they stand",
                "Work here\nThey leave your party and do their jobs at the settlement stone whose area they stand in"
            };
            var icons = new[] { VillagerIcons.Follow, VillagerIcons.Wait, VillagerIcons.WorkHere };
            var btns = new List<Button>();
            for (int i = 0; i < modes.Length; i++)
            {
                Villager.Mode m = modes[i];
                btns.Add(UiKit.IconTab(t, VillagerIcons.Find(icons[i]), names[i], X(i), TopY, S, S, () =>
                {
                    s_v.RequestMode(Me, m);
                    Soon();
                }, tips[i]));
            }
            s_refreshers.Add(() =>
            {
                for (int i = 0; i < modes.Length; i++) UiKit.SetTabSelected(btns[i], s_v.CurrentMode == modes[i]);
            });

            if (VillagerConfig.SmartCombat.Value) SpecButton(t, X(3), TopY, S, S); // 0.124.0 Paths; 0.124.4 on the top row
            // 0.124.4: "Their full panel" is in the gear rows' bottom corner (GearView), beside the armor.
        }

        /// <summary>0.124.4: their full villager panel, from the gear rows' corner button.</summary>
        internal static void OpenFullPanel()
        {
            Villager v = s_v;
            if (v == null) return;
            AfterClosing(() => VillagerPanel.Open(v));
        }

        /// <summary>0.124.2: the left edge of grid column c.</summary>
        private static float X(int c) => Pad + c * Step;

        /// <summary>0.124.2: the top of grid row r of a group.</summary>
        private static float Y(int r) => r * Step;

        // ---------- in your party ----------

        // 0.121.0: no captions; each row is icons named on hover. Formation is one button that steps through them,
        // and the three switches are icons drawn lit while on.
        // 0.124.4: four rows of four under the top row: stances; Auto and three roles; the other two roles, formation and
        // mead (help up while knocked out); stop attacking and the three switches.
        private static float PartyStance => Y(0);
        private static float PartyRole => Y(1);
        private static float PartyActions => Y(3);

        private static float BuildHeightParty() => 4f * Step - G;

        private static void BuildParty(Transform g)
        {
            // Stance.
            var stanceBtns = new List<Button>();
            for (int i = 0; i < Stances.Names.Length && i < 4; i++)
            {
                var st = (Stances.Stance)i;
                Button b = UiKit.IconTab(g, VillagerIcons.Find(Stances.Icons[i]), Stances.Names[i], X(i), PartyStance, S, S, () =>
                {
                    Orders.Set(Me, s_v, Stances.K_Stance, (int)st);
                    Soon();
                }, Stances.Names[i] + "\n" + Stances.Tips[i]);
                stanceBtns.Add(b);
            }
            s_refreshers.Add(() =>
            {
                Stances.Stance cur = Stances.Of(s_v);
                for (int i = 0; i < stanceBtns.Count; i++) UiKit.SetTabSelected(stanceBtns[i], (int)cur == i);
            });

            // Fighting role: Auto (when on) and the five roles.
            RoleRow(g, PartyRole);

            // Formation (for everyone following you, as on the wheel), then mead (help up while knocked out), on the
            // second role row after Mage and Healer.
            float aw = S, ah = S;
            float r2 = Y(2);
            var form = new UiKit.IconButton(g, VillagerIcons.Find("piece:stake_wall|piece:piece_sharpstakes"), "Form", X(2), r2, aw, ah,
                () => StepFormation(UiKit.Shift ? -1 : 1), "", UiKit.SizeSmall);
            s_refreshers.Add(() => form.Hint.Text = $"Formation: {Formation.Choices[Orders.Form(s_v)]}\nClick for the next one (Shift: the one before)");
            Button mead = UiKit.IconBtn(g, "MeadHealthMinor|MeadHealthMedium", "Mead", X(3), r2, aw, ah, () =>
            {
                if (Orders.Send(Me, s_v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Me.Message(MessageHud.MessageType.Center, $"{s_v.VName} reaches for a healing mead");
            }, "Drink a healing mead now, if they carry one and aren't at full health");
            Button up = UiKit.IconBtn(g, "se:Rested|piece:bed", "Help up", X(3), r2, aw, ah, () =>
            {
                PlayerHelpUp.Begin(Me, s_v); // 0.126.0
                Soon();
            }, "Help them back on their feet");
            s_refreshers.Add(() =>
            {
                if (up.gameObject.activeSelf != s_v.IsDown) up.gameObject.SetActive(s_v.IsDown);
                if (mead.gameObject.activeSelf == s_v.IsDown) mead.gameObject.SetActive(!s_v.IsDown);
            });

            // Stop attacking and the three switches.
            UiKit.IconBtn(g, VillagerIcons.Stop, "Stop", X(0), PartyActions, aw, ah, () =>
            {
                if (Orders.AttackTarget(s_v) == null) { Me.Message(MessageHud.MessageType.Center, $"{s_v.VName} isn't after anything"); return; }
                Orders.Send(Me, s_v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None);
            }, "Stop attacking: forget the creature you pointed at");
            SwitchIcon(g, X(1), PartyActions, aw, ah, "Tankard|MeadHealthMinor", Orders.K_NoMeads, "Drink meads on their own",
                "Off: they drink a mead only when you tell them to (here or on the wheel)");
            SwitchIcon(g, X(2), PartyActions, aw, ah, "SpearFlint|SpearBronze", Orders.K_NoThrow, "Throw their spear",
                "Off: they keep their spear in hand instead of throwing it at enemies out of reach");
            SwitchIcon(g, X(3), PartyActions, aw, ah, "TrophyDeer|HardAntler", Orders.K_NoCatchUp, "Catch up when left behind",
                "Off: they aren't brought to you when you get far ahead of them");
        }

        /// <summary>0.124.0: Paths: opens the paths of their role; lit while a pick is open.</summary>
        private static void SpecButton(Transform g, float x, float y, float w, float h)
        {
            var spec = new UiKit.IconButton(g, VillagerIcons.Find("HelmetBronze|HelmetLeather"), "Paths", x, y, w, h, () =>
            {
                Villager v = s_v;
                if (!Specialisations.ActiveRole(v, out CombatRole.Role _))
                {
                    Me.Message(MessageHud.MessageType.Center, $"Choose a fighting role for {v.VName} first: Auto has no paths");
                    return;
                }
                AfterClosing(() => SpecWindow.Open(v));
            }, "", UiKit.SizeSmall);
            s_refreshers.Add(() =>
            {
                bool on = Specialisations.On;
                if (spec.B.gameObject.activeSelf != on) spec.B.gameObject.SetActive(on);
                if (!on) return;
                bool open = Specialisations.OpenSlot(s_v) >= 0;
                UiKit.SetTabSelected(spec.B, open);
                spec.Hint.Text = "Paths: " + SpecHint(s_v) + (open ? "\nA pick is open: click to choose" : "");
            });
        }

        private static string SpecHint(Villager v)
        {
            if (!Specialisations.ActiveRole(v, out CombatRole.Role r)) return "choose a fighting role first (Auto has no paths)";
            string picks = "";
            for (int s = 0; s < Specialisations.Slots; s++)
            {
                int p = Specialisations.Picked(v, r, s);
                if (p >= 0) picks += (picks.Length > 0 ? ", " : "") + Specialisations.Name((Specialisations.Path)p);
            }
            return $"{CombatRole.Name(r)} paths" + (picks.Length > 0 ? $" ({picks})" : $" (picks at levels {Specialisations.SlotLevel(0)} and {Specialisations.SlotLevel(1)})");
        }

        private static void StepFormation(int dir)
        {
            int n = Formation.Choices.Length;
            int f = (Orders.Form(s_v) + dir + n) % n;
            Player p = Me;
            List<Villager> group = CompanionWheel.Companions(p).Where(v => v.CurrentMode == Villager.Mode.Follow).ToList();
            if (!group.Contains(s_v)) group.Add(s_v);
            foreach (Villager v in group) Orders.Set(p, v, Orders.K_Form, f);
            Soon();
        }

        /// <summary>0.121.0: a switch as an icon, drawn lit while on; the hover says which and whether it's on.</summary>
        private static void SwitchIcon(Transform g, float x, float y, float w, float h, string icon, string key, string label, string offHint)
        {
            UiKit.IconButton b = null;
            b = new UiKit.IconButton(g, VillagerIcons.Find(icon), label, x, y, w, h, () =>
            {
                bool nowOn = !Orders.IsOff(s_v, key);
                if (Orders.Set(Me, s_v, key, nowOn ? 1 : 0)) UiKit.SetTabSelected(b.B, !nowOn);
                Soon();
            }, label, UiKit.SizeSmall);
            s_refreshers.Add(() =>
            {
                bool on = !Orders.IsOff(s_v, key);
                UiKit.SetTabSelected(b.B, on);
                if (b.Icon != null) b.Icon.color = on ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                b.Hint.Text = $"{label}: {(on ? "on" : "off")}\n{offHint}\nClick to turn {(on ? "off" : "on")}";
            });
        }

        // ---------- working ----------

        // 0.120.1: Job, 2nd job and 3rd job are one icon button each, like Follow, Wait and Work; a click opens a small
        // 4 by 4 picker of the jobs (Esc, a click elsewhere or a pick closes it). No captions: the hover says which job.
        private static float JobBtnW => S;
        private static float JobBtnH => S;
        private static GameObject s_picker;

        private static float BuildHeightWork() => 4f * Step - G;

        private static void BuildWork(Transform g)
        {
            for (int slot = 1; slot <= 3; slot++)
            {
                int sl = slot;
                string which = slot == 1 ? "Job" : slot == 2 ? "2nd job" : "3rd job";
                float x = X(slot - 1);
                var b = new UiKit.IconButton(g, null, which, x, 0f, JobBtnW, JobBtnH, null, which, UiKit.SizeSmall);
                b.B.onClick.AddListener(() => OpenPicker(sl, b.B.transform as RectTransform));
                s_refreshers.Add(() =>
                {
                    int j = sl == 1 ? (int)s_v.Job : s_v.ExtraJob(sl);
                    b.Set(j < 0 ? null : VillagerIcons.Job((Villager.JobType)j), j < 0 ? "-" : which);
                    b.Hint.Text = which + ": " + (j < 0 ? "none" : Villager.JobName((Villager.JobType)j));
                });
            }
            // 0.124.4: Job, 2nd and 3rd job and what their job does for you on the first row; the roles on the next two
            // (as in the party); bed, and a guard's shift and route, after Mage and Healer and on the last row.
            RoleRow(g, Y(1));
            float y = Y(2);
            float aw = S, ah = S;
            UiKit.IconBtn(g, VillagerIcons.Bed, "Bed", X(2), y, aw, ah, () =>
            {
                Villager v = s_v;
                AfterClosing(() => Houses.StartMove(Me, v));
            }, "Bed: pick one for them (this closes and you press E on a bed in a House)");
            var shift = new UiKit.IconButton(g, VillagerIcons.Find("Torch"), "Shift", X(3), y, aw, ah, () => { s_v.RequestNextShift(Me); Soon(); }, "", UiKit.SizeSmall);
            Button route = UiKit.IconBtn(g, "piece:guard_stone|SpearFlint", "Route", X(0), Y(3), aw, ah, () =>
            {
                Villager v = s_v;
                AfterClosing(() => Patrol.StartOrCancel(Me, v));
            }, "Patrol route: this closes, then press E on lights in order and E on the guard to finish (Esc cancels)");
            s_refreshers.Add(() =>
            {
                bool guard = s_v.Job == Villager.JobType.Guard;
                if (shift.B.gameObject.activeSelf != guard) shift.B.gameObject.SetActive(guard);
                if (route.gameObject.activeSelf != guard) route.gameObject.SetActive(guard);
                if (guard) shift.Hint.Text = $"Guard shift: {Patrol.ShiftName(Patrol.ShiftOf(s_v))}. Click for the next one";
            });

            // What their job does for you: the shop, a repair, a blessing, the songs, the requests others make of them.
            // 0.120.1: an icon of its own, beside Role and Bed (or Shift and Route for a guard), its name on hover.
            var serve = new UiKit.IconButton(g, null, "", X(3), 0f, aw, ah, Serve, "", UiKit.SizeSmall);
            s_refreshers.Add(() =>
            {
                string label = ServeLabel(s_v);
                bool on = label.Length > 0;
                if (serve.B.gameObject.activeSelf != on) serve.B.gameObject.SetActive(on);
                if (!on) return;
                serve.Set(VillagerIcons.Find(ServeIcon(label)), label);
                serve.Hint.Text = label;
            });
        }

        /// <summary>0.120.1: the serve button's icon.</summary>
        private static string ServeIcon(string label) =>
            label == "Open shop" ? "name:Coin stack|piece:piece_coinpile|Coins"
            : label == "Repair my gear" ? "Hammer"
            : label == "Ask for a blessing" ? "TrophyEikthyr|Thunderstone"
            : label == "Songs" ? "BellFragment|Feathers|Tankard"
            : "Tankard|Coins";

        private static string ServeLabel(Villager v)
        {
            if (v.CurrentMode != Villager.Mode.Work) return "";
            if (v.Job == Villager.JobType.Trader) return "Open shop";
            if (v.Job == Villager.JobType.Steward) return "Repair my gear";
            if (v.Job == Villager.JobType.Priest) return "Ask for a blessing"; // 0.119.0
            if (v.Job == Villager.JobType.Bard) return "Songs"; // 0.120.0: pick or queue the music
            if (VillagerConfig.VillagerRequests.Value && v.FillsRequests(out _)) return "Requests";
            return "";
        }

        private static void Serve()
        {
            Villager v = s_v;
            Player p = Me;
            if (v == null || p == null) return;
            if (v.Job == Villager.JobType.Steward) { v.RepairFor(p); return; }
            if (v.Job == Villager.JobType.Priest) { Faith.Bless(p, v); return; } // 0.119.0
            if (v.Job == Villager.JobType.Bard) { Vector3 at = v.transform.position; AfterClosing(() => SongWindow.Open(BardJob.BardAt(at) ?? v, at)); return; } // 0.120.0
            if (v.Job == Villager.JobType.Trader) { AfterClosing(() => TraderShop.Open(v, p)); return; }
            AfterClosing(() =>
            {
                if (!SettlementPanel.OpenRequests(p, v)) p.Message(MessageHud.MessageType.Center, $"Nobody has asked {v.VName} for anything");
            });
        }

        private static void ClosePicker()
        {
            if (s_picker != null) UnityEngine.Object.Destroy(s_picker);
            s_picker = null;
        }

        /// <summary>The job picker under the button clicked: slot 1 every job offered, 2 and 3 None and the jobs that make things.</summary>
        private static void OpenPicker(int slot, RectTransform from)
        {
            bool again = s_picker != null && s_picker.name == "VLG_JobPicker" + slot;
            ClosePicker();
            if (again || s_v == null || s_panel == null || from == null) return;
            var jobs = new List<int>();
            if (slot == 1) { for (int i = 0; i < Villager.JobCount; i++) if (Villager.Offered(i)) jobs.Add(i); }
            else { jobs.Add(-1); foreach (Villager.JobType j in JobScheduler.Extras) jobs.Add((int)j); }
            int current = slot == 1 ? (int)s_v.Job : s_v.ExtraJob(slot);
            int tier = Tiers.Of(s_v);

            s_picker = new GameObject("VLG_JobPicker" + slot, typeof(RectTransform));
            s_picker.transform.SetParent(s_panel.transform, false);
            UiKit.Place(s_picker, 0f, 0f, W, 10f);
            s_picker.transform.SetAsLastSibling();

            // A click anywhere else closes it.
            GameObject catcher = UiKit.Box(s_picker.transform, new Color(0f, 0f, 0f, 0f));
            catcher.GetComponent<Image>().raycastTarget = true;
            UiKit.Place(catcher, -3000f, -3000f, 7000f, 7000f);
            catcher.AddComponent<Button>().onClick.AddListener(ClosePicker);

            const int cols = 4;
            const float cw = 54f, ch = 44f, gap = 4f, pad = 8f;
            int rows = (jobs.Count + cols - 1) / cols;
            float bw = cols * cw + (cols - 1) * gap + 2f * pad, bh = rows * ch + (rows - 1) * gap + 2f * pad;
            // Under the button, inside the column.
            Vector3 corner = s_panel.transform.InverseTransformPoint(from.TransformPoint(new Vector3(from.rect.xMin, from.rect.yMin, 0f)));
            RectTransform prt = s_panel.GetComponent<RectTransform>();
            float bx = Mathf.Clamp(corner.x - prt.rect.xMin, 4f, W - bw - 4f);
            float by = prt.rect.yMax - corner.y + 4f;
            GameObject box = UiKit.WoodPanel(s_picker.transform, "VLG_JobPickerBox", 0f, 0f, bw, bh, false);
            GameUi.DressPanel(box);
            UiKit.Place(box, bx, by, bw, bh);
            Image bimg = box.GetComponent<Image>();
            if (bimg != null) bimg.raycastTarget = true;
            for (int k = 0; k < jobs.Count; k++)
            {
                int job = jobs[k];
                float x = pad + (k % cols) * (cw + gap), yy = pad + (k / cols) * (ch + gap);
                string name = job < 0 ? "None" : Villager.JobName((Villager.JobType)job);
                Sprite icon = job < 0 ? null : VillagerIcons.Job((Villager.JobType)job);
                bool open = job < 0 || Tiers.JobOpen((Villager.JobType)job, tier);
                Button b = UiKit.IconTab(box.transform, icon, name, x, yy, cw, ch, () => PickJob(slot, job),
                    open ? name : $"{name}: {Tiers.OpensAt(Tiers.JobTier((Villager.JobType)job))}");
                UiKit.SetTabSelected(b, job == current);
                if (!open) UiKit.Greyed(b, true);
            }
        }

        private static void PickJob(int slot, int job)
        {
            ClosePicker();
            Villager v = s_v;
            if (v == null || Me == null) return;
            if (slot == 1) v.RequestJob(Me, (Villager.JobType)job);
            else v.RequestExtraJobTo(Me, slot, job);
            Soon();
        }

        // ---------- shared ----------

        /// <summary>Auto (when on) and the five roles, as pictures, the one chosen drawn selected.</summary>
        private static void RoleRow(Transform g, float y)
        {
            if (!VillagerConfig.SmartCombat.Value) return;
            bool auto = VillagerConfig.AutoRole.Value;
            int n = CombatRole.Count + (auto ? 1 : 0);
            float rw = S;
            var btns = new List<Button>();
            var roles = new List<int>(); // -1 = Auto
            if (auto) roles.Add(-1);
            for (int i = 0; i < CombatRole.Count; i++) roles.Add(i);
            for (int k = 0; k < roles.Count; k++)
            {
                int r = roles[k];
                Sprite icon = r < 0 ? VillagerIcons.Find("ArmorLeatherChest|ArmorRagsChest|ArmorBronzeChest") : VillagerIcons.Role((CombatRole.Role)r); // 0.124.2: Auto is the gear they wear
                string name = r < 0 ? "Auto" : CombatRole.Name((CombatRole.Role)r);
                btns.Add(UiKit.IconTab(g, icon, name, X(k % Cols), y + (k / Cols) * Step, rw, S, () => // 0.124.4: four across, wrapping
                {
                    if (r < 0) s_v.RequestAutoRole(Me);
                    else s_v.RequestRole(Me, (CombatRole.Role)r);
                    Soon();
                }, r < 0 ? "Auto: the role their gear suits" : name));
            }
            s_refreshers.Add(() =>
            {
                bool isAuto = CombatRole.IsAuto(s_v);
                CombatRole.Role chosen = CombatRole.Chosen(s_v);
                for (int k = 0; k < roles.Count; k++)
                    UiKit.SetTabSelected(btns[k], roles[k] < 0 ? isAuto : !isAuto && (int)chosen == roles[k]);
                CombatRole.Role eff = CombatRole.Effective(s_v);
                for (int k = 0; k < roles.Count; k++)
                {
                    HoverHint hh = btns[k].GetComponent<HoverHint>();
                    if (hh == null) continue;
                    string nm = roles[k] < 0 ? "Auto" : CombatRole.Name((CombatRole.Role)roles[k]);
                    bool sel = roles[k] < 0 ? isAuto : !isAuto && (int)chosen == roles[k];
                    hh.Text = (roles[k] < 0 ? "Auto\nThe role their gear suits" : nm) + (sel && eff != chosen ? $"\nAs {CombatRole.Name(eff)} for now" : "");
                }
            });
        }
    }
}
