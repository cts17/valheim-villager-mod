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

        private const float W = 300f, Pad = 14f, Inner = W - Pad * 2f;
        private const float GroupY = 118f;
        private const string MoverKey = "VLG_VillagerSide";

        private static GameObject s_panel;
        private static RectTransform s_rt;
        private static Transform s_parent;
        private static string s_side = "";
        private static bool s_builtOne; // 0.120.1
        internal static RectTransform Rect => s_panel != null && s_panel.activeInHierarchy ? s_rt : null;
        private static Transform s_party, s_work;
        private static Text s_title, s_sub;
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
            if (s_panel == null || s_parent != gui.m_container || s_side != side || s_builtOne != one) Build(gui.m_container, side);
            if (s_panel == null) return;
            if (!s_panel.activeSelf) s_panel.SetActive(true);
            Place();

            if (Time.unscaledTime < s_next) return;
            s_next = Time.unscaledTime + 0.25f;
            Refresh();
        }

        private static void Hide()
        {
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
            if (s_panel != null) UnityEngine.Object.Destroy(s_panel);
            s_refreshers.Clear();
            s_parent = parent;
            s_side = side;
            s_builtOne = VillagerFrame.On;

            float hParty = BuildHeightParty(), hWork = BuildHeightWork();
            float h = GroupY + Mathf.Max(hParty, hWork) + Pad;

            s_panel = UiKit.WoodPanel(parent, "VLG_VillagerSide", 0f, 0f, W, h, false);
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
            if (s_builtOne) { s_rt.anchoredPosition = new Vector2(-VillagerFrame.Gap, 0f); return; } // 0.120.1
            s_rt.anchoredPosition = new Vector2((left ? -8f : 8f) + VillagerConfig.SettingsColumnOffsetX.Value, VillagerConfig.SettingsColumnOffsetY.Value)
                                    + PanelMover.Offset(MoverKey); // 0.117.0: where you dragged it
        }

        private static void BuildTop(Transform t)
        {
            s_title = UiKit.Heading(t, "", Pad, 10f, Inner);
            s_sub = UiKit.Label(t, "", Pad, 38f, Inner, 22f, UiKit.SizeSmall - 1);
            s_sub.color = UiKit.Dim;
            s_refreshers.Add(() =>
            {
                Villager v = s_v;
                if (s_title.text != v.VName) s_title.text = v.VName;
                string what = v.CurrentMode == Villager.Mode.Work ? $"Working as {Villager.JobName(v.Job)}"
                    : v.CurrentMode == Villager.Mode.Follow ? "In your party, following you" : "In your party, waiting";
                if (v.IsDown) what = "Knocked out";
                string status = v.CurrentMode == Villager.Mode.Work ? v.Status : "";
                s_sub.text = what + (status.Length > 0 ? " · " + status : "");
            });

            var modes = new[] { Villager.Mode.Follow, Villager.Mode.Wait, Villager.Mode.Work };
            var names = new[] { "Follow me", "Wait here", "Work here" };
            var tips = new[]
            {
                "Follow me: they join your party and come with you",
                "Wait here: they stay in your party and wait where they stand",
                "Work here: they leave your party and do their jobs at the settlement stone whose area they stand in"
            };
            var icons = new[] { VillagerIcons.Follow, VillagerIcons.Wait, VillagerIcons.WorkHere };
            var btns = new List<Button>();
            const float mw = 54f, mh = 40f;
            for (int i = 0; i < modes.Length; i++)
            {
                Villager.Mode m = modes[i];
                btns.Add(UiKit.IconTab(t, VillagerIcons.Find(icons[i]), names[i], Pad + i * (mw + 4f), 64f, mw, mh, () =>
                {
                    s_v.RequestMode(Me, m);
                    Soon();
                }, tips[i]));
            }
            s_refreshers.Add(() =>
            {
                for (int i = 0; i < modes.Length; i++) UiKit.SetTabSelected(btns[i], s_v.CurrentMode == modes[i]);
            });

            if (VillagerConfig.VillagerPanel.Value)
            {
                Button more = UiKit.Btn(t, "More", W - Pad - 62f, 64f, 62f, mh, () =>
                {
                    Villager v = s_v;
                    AfterClosing(() => VillagerPanel.Open(v));
                }, UiKit.SizeSmall);
                UiKit.Hint(more, "Their full panel: gear choices, food, pay and the work they've done");
            }
            UiKit.Divider(t, Pad, 110f, Inner);
        }

        // ---------- in your party ----------

        private const float PartyStance = 0f, PartyRole = 64f, PartyForm = 130f, PartySwitches = 174f, PartyActions = 284f;

        private static float BuildHeightParty() => PartyActions + 44f;

        private static void BuildParty(Transform g)
        {
            // Stance.
            Text sCap = Caption(g, PartyStance);
            var stanceBtns = new List<Button>();
            float sw = (Inner - 3f * 4f) / 4f;
            for (int i = 0; i < Stances.Names.Length && i < 4; i++)
            {
                var st = (Stances.Stance)i;
                Button b = UiKit.IconTab(g, VillagerIcons.Find(Stances.Icons[i]), Stances.Names[i], Pad + i * (sw + 4f), PartyStance + 22f, sw, 34f, () =>
                {
                    Orders.Set(Me, s_v, Stances.K_Stance, (int)st);
                    Soon();
                }, Stances.Names[i] + ": " + Stances.Tips[i]);
                stanceBtns.Add(b);
            }
            s_refreshers.Add(() =>
            {
                Stances.Stance cur = Stances.Of(s_v);
                for (int i = 0; i < stanceBtns.Count; i++) UiKit.SetTabSelected(stanceBtns[i], (int)cur == i);
                SetText(sCap, "Stance: " + UiKit.Col(UiKit.HexOrange, Stances.Name(cur)));
            });

            // Fighting role: Auto (when on) and the five roles.
            RoleRow(g, PartyRole);

            // Formation: for everyone following you, as on the wheel.
            Text fCap = Caption(g, PartyForm);
            Text fVal = UiKit.Label(g, "", Pad + 40f, PartyForm + 26f, Inner - 80f, 26f, UiKit.SizeSmall, TextAnchor.UpperCenter);
            UiKit.Btn(g, "<", Pad, PartyForm + 22f, 36f, 28f, () => StepFormation(-1), UiKit.SizeSmall);
            UiKit.Btn(g, ">", W - Pad - 36f, PartyForm + 22f, 36f, 28f, () => StepFormation(1), UiKit.SizeSmall);
            s_refreshers.Add(() =>
            {
                SetText(fCap, "Formation (everyone following you)");
                SetText(fVal, Formation.Choices[Orders.Form(s_v)]);
            });

            // Switches (0 or unset = on, as before this version).
            SwitchRow(g, PartySwitches, Orders.K_NoMeads, "Drink meads on their own",
                "Off: they drink a mead only when you tell them to (here or on the wheel)");
            SwitchRow(g, PartySwitches + 34f, Orders.K_NoThrow, "Throw their spear",
                "Off: they keep their spear in hand instead of throwing it at enemies out of reach");
            SwitchRow(g, PartySwitches + 68f, Orders.K_NoCatchUp, "Catch up when left behind",
                "Off: they aren't brought to you when you get far ahead of them");

            // Actions.
            const float aw = 46f, ah = 40f;
            UiKit.IconBtn(g, "MeadHealthMinor|MeadHealthMedium", "Mead", Pad, PartyActions, aw, ah, () =>
            {
                if (Orders.Send(Me, s_v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Me.Message(MessageHud.MessageType.Center, $"{s_v.VName} reaches for a healing mead");
            }, "Drink a healing mead now, if they carry one and aren't at full health");
            UiKit.IconBtn(g, "Dandelion|Thistle", "Stop", Pad + aw + 6f, PartyActions, aw, ah, () =>
            {
                if (Orders.AttackTarget(s_v) == null) { Me.Message(MessageHud.MessageType.Center, $"{s_v.VName} isn't after anything"); return; }
                Orders.Send(Me, s_v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None);
            }, "Stop attacking: forget the creature you pointed at");
            Button up = UiKit.IconBtn(g, "se:Rested|piece:bed", "Help up", Pad + 2f * (aw + 6f), PartyActions, aw, ah, () =>
            {
                s_v.RequestRevive(Me.GetPlayerName());
                Soon();
            }, "Help them back on their feet");
            s_refreshers.Add(() => { if (up.gameObject.activeSelf != s_v.IsDown) up.gameObject.SetActive(s_v.IsDown); });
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

        private static void SwitchRow(Transform g, float y, string key, string label, string hint)
        {
            Button b = null;
            b = UiKit.Switch(g, label, Pad, y, Inner, () =>
            {
                bool nowOn = !Orders.IsOff(s_v, key);
                if (Orders.Set(Me, s_v, key, nowOn ? 1 : 0)) UiKit.SetSwitch(b, !nowOn);
                Soon();
            }, hint);
            s_refreshers.Add(() => UiKit.SetSwitch(b, !Orders.IsOff(s_v, key)));
        }

        // ---------- working ----------

        private const int JobCols = 6;
        private const float JobW = 42f, JobH = 36f, JobGap = 4f;

        private static int OfferedJobs()
        {
            int n = 0;
            for (int j = 0; j < Villager.JobCount; j++) if (Villager.Offered(j)) n++;
            return n;
        }

        private static float JobRowsH() => ((OfferedJobs() + JobCols - 1) / JobCols) * (JobH + JobGap);

        private static float BuildHeightWork() => 22f + JobRowsH() + 4f + 2f * 34f + 6f + 44f + 40f;

        private static void BuildWork(Transform g)
        {
            Text jCap = Caption(g, 0f);
            float bw = (Inner - (JobCols - 1) * JobGap) / JobCols;
            var buttons = new List<Button>();
            var shown = new List<Villager.JobType>();
            for (int j = 0; j < Villager.JobCount; j++)
            {
                if (!Villager.Offered(j)) continue;
                int i = shown.Count;
                var job = (Villager.JobType)j;
                buttons.Add(UiKit.IconTab(g, VillagerIcons.Job(job), Villager.JobName(job), Pad + (i % JobCols) * (bw + JobGap), 22f + (i / JobCols) * (JobH + JobGap),
                    bw, JobH, () => { s_v.RequestJob(Me, job); Soon(); }));
                shown.Add(job);
            }
            s_refreshers.Add(() =>
            {
                int tier = Tiers.Of(s_v); // 0.120.0: jobs the settlement hasn't opened are greyed
                for (int i = 0; i < buttons.Count; i++)
                {
                    UiKit.SetTabSelected(buttons[i], s_v.Job == shown[i]);
                    bool open = Tiers.JobOpen(shown[i], tier);
                    UiKit.Greyed(buttons[i], !open);
                    UiKit.Hint(buttons[i], open ? Villager.JobName(shown[i]) : $"{Villager.JobName(shown[i])}: {Tiers.OpensAt(Tiers.JobTier(shown[i]))}");
                }
                SetText(jCap, "Job: " + UiKit.Col(UiKit.HexOrange, Villager.JobName(s_v.Job)));
            });

            float y = 22f + JobRowsH() + 4f;
            ExtraRow(g, 2, "2nd job", y);
            ExtraRow(g, 3, "3rd job", y + 34f);
            y += 2f * 34f + 6f;

            // Role, bed, and a guard's shift and route.
            const float aw = 46f, ah = 40f;
            var role = new UiKit.IconButton(g, null, "Role", Pad, y, aw, ah, () => { s_v.RequestNextRole(Me); Soon(); }, "", UiKit.SizeSmall);
            role.B.gameObject.SetActive(VillagerConfig.SmartCombat.Value);
            s_refreshers.Add(() =>
            {
                role.Set(VillagerIcons.Role(CombatRole.Chosen(s_v)), "Role");
                role.Hint.Text = $"Fighting role: {CombatRole.Label(s_v)}. Click for the next one";
            });
            UiKit.IconBtn(g, VillagerIcons.Bed, "Bed", Pad + aw + 6f, y, aw, ah, () =>
            {
                Villager v = s_v;
                AfterClosing(() => Houses.StartMove(Me, v));
            }, "Bed: pick one for them (this closes and you press E on a bed in a House)");
            var shift = new UiKit.IconButton(g, VillagerIcons.Find("Torch"), "Shift", Pad + 2f * (aw + 6f), y, aw, ah, () => { s_v.RequestNextShift(Me); Soon(); }, "", UiKit.SizeSmall);
            Button route = UiKit.IconBtn(g, "piece:guard_stone|SpearFlint", "Route", Pad + 3f * (aw + 6f), y, aw, ah, () =>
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
            y += ah + 4f;

            // What their job does for you: the shop, a repair, the requests others make of them.
            Button serve = UiKit.Btn(g, "", Pad, y, Inner, 34f, Serve, UiKit.SizeSmall);
            Text serveText = UiKit.ButtonText(serve);
            s_refreshers.Add(() =>
            {
                string label = ServeLabel(s_v);
                bool on = label.Length > 0;
                if (serve.gameObject.activeSelf != on) serve.gameObject.SetActive(on);
                if (on && serveText != null && serveText.text != label) serveText.text = label;
            });
        }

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

        private static void ExtraRow(Transform g, int slot, string label, float y)
        {
            Text cap = UiKit.Label(g, label, Pad, y + 5f, 70f, 24f, UiKit.SizeSmall);
            cap.color = UiKit.Dim;
            Text val = UiKit.Label(g, "", Pad + 112f, y + 5f, Inner - 152f, 24f, UiKit.SizeSmall, TextAnchor.UpperCenter);
            UiKit.Btn(g, "<", Pad + 74f, y, 34f, 28f, () => StepExtra(slot, -1), UiKit.SizeSmall);
            UiKit.Btn(g, ">", W - Pad - 34f, y, 34f, 28f, () => StepExtra(slot, 1), UiKit.SizeSmall);
            s_refreshers.Add(() =>
            {
                int j = s_v.ExtraJob(slot);
                SetText(val, j < 0 ? "None" : Villager.JobName((Villager.JobType)j));
            });
        }

        private static void StepExtra(int slot, int dir)
        {
            var opts = new List<int> { -1 };
            opts.AddRange(JobScheduler.Extras.Select(j => (int)j));
            int i = opts.IndexOf(s_v.ExtraJob(slot));
            if (i < 0) i = 0;
            s_v.RequestExtraJobTo(Me, slot, opts[(i + dir + opts.Count) % opts.Count]);
            Soon();
        }

        // ---------- shared ----------

        /// <summary>Auto (when on) and the five roles, as pictures, the one chosen drawn selected.</summary>
        private static void RoleRow(Transform g, float y)
        {
            Text cap = Caption(g, y);
            if (!VillagerConfig.SmartCombat.Value) { SetText(cap, ""); return; }
            bool auto = VillagerConfig.AutoRole.Value;
            int n = CombatRole.Count + (auto ? 1 : 0);
            float rw = (Inner - (n - 1) * 4f) / n;
            var btns = new List<Button>();
            var roles = new List<int>(); // -1 = Auto
            if (auto) roles.Add(-1);
            for (int i = 0; i < CombatRole.Count; i++) roles.Add(i);
            for (int k = 0; k < roles.Count; k++)
            {
                int r = roles[k];
                Sprite icon = r < 0 ? null : VillagerIcons.Role((CombatRole.Role)r);
                string name = r < 0 ? "Auto" : CombatRole.Name((CombatRole.Role)r);
                btns.Add(UiKit.IconTab(g, icon, name, Pad + k * (rw + 4f), y + 22f, rw, 38f, () =>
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
                SetText(cap, "Role: " + UiKit.Col(UiKit.HexOrange, CombatRole.Label(s_v)) + (eff != chosen ? $" (as {CombatRole.Name(eff)} for now)" : ""));
            });
        }

        private static Text Caption(Transform g, float y)
        {
            Text t = UiKit.Label(g, "", Pad, y, Inner, 22f, UiKit.SizeSmall);
            t.color = UiKit.Dim;
            return t;
        }

        private static void SetText(Text t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }
    }
}
