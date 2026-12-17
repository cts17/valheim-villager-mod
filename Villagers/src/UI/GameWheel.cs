using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using Valheim.UI;

namespace Villagers
{
    /// <summary>
    /// 0.124.4: the companion wheel drawn by the game's own radial menu (the one the emote key opens), filled with our
    /// orders. The game draws it, animates it, reads the mouse and gamepad, shows the pointed order's name and text in
    /// the middle, and gives sub-pages their Back. Orders use the game's emote pictures where one says it (come here for
    /// Follow me, point for Attack my target, no-no-no for Break off, wave for Call back), and item pictures elsewhere.
    /// Each of your companions has a page of their own on the main wheel.
    /// If any part of the game's menu can't be found or fails, the wheel we draw ourselves opens instead (GameWheel off
    /// does that always).
    /// </summary>
    internal partial class CompanionWheel
    {
        /// <summary>One page of the game's radial menu: its name, picture, and what goes on it.</summary>
        internal class VlgRadial : ScriptableObject, IRadialConfig
        {
            public string Title = "";
            public Sprite Icon;
            public Action<RadialBase, VlgRadial, List<RadialMenuElement>> Fill;

            public string LocalizedName => Title;
            public Sprite Sprite => Icon;

            public void InitRadialConfig(RadialBase radial)
            {
                try { GameWheelInit(this, radial); }
                catch (Exception e)
                {
                    s_gameWheelFailed = true;
                    Plugin.Log.LogWarning("Villagers: the game's wheel couldn't show our orders, so ours is used from now on: " + e);
                }
            }
        }

        private static bool s_gameWheelFailed, s_gameWheelLogged;
        private static RadialBase s_radial;
        private static Character s_wheelTarget;
        private static Villager s_wheelAimed;
        private static float s_openedAt;

        private static bool GameWheelOn => VillagerConfig.GameWheel != null && VillagerConfig.GameWheel.Value && !s_gameWheelFailed;

        /// <summary>The game's wheel is open with our orders on it.</summary>
        internal static bool GameWheelShown
        {
            get
            {
                try { return s_radial != null && s_radial.Active && s_radial.CurrentConfig is VlgRadial; }
                catch { return false; }
            }
        }

        internal static void CloseGameWheel()
        {
            try { if (s_radial != null) s_radial.QueuedClose(); } catch { }
        }

        /// <summary>0.124.4: the game's radial menu: the HUD's, or any the game has made.</summary>
        private static RadialBase FindRadial()
        {
            if (s_radial != null) return s_radial;
            RadialBase r = Hud.instance != null ? Hud.instance.m_radialMenu : null;
            if (r == null)
                foreach (RadialBase b in Resources.FindObjectsOfTypeAll<RadialBase>())
                    if (b != null && b.gameObject.scene.IsValid()) { r = b; break; }
            return r;
        }

        /// <summary>0.124.4: the radial menu's data (its slice prefabs and emote pictures). The game hands it over when
        /// its initializer wakes; if that hasn't happened yet, found and handed over here.</summary>
        private static RadialDataSO FindRadialData()
        {
            RadialDataSO so = null;
            try { so = RadialData.SO; } catch { }
            if (so != null) return so;
            try
            {
                foreach (RadialDataInitializer i in Resources.FindObjectsOfTypeAll<RadialDataInitializer>())
                    if (i != null && i._dataObject != null) { so = i._dataObject; break; }
                if (so == null)
                    foreach (RadialDataSO d in Resources.FindObjectsOfTypeAll<RadialDataSO>())
                        if (d != null) { so = d; break; }
                if (so != null && RadialData.SO == null) RadialData.Init(so);
            }
            catch (Exception e) { VLog.Once("wheel-data", "Game wheel data: " + e.Message); }
            try { return RadialData.SO ?? so; } catch { return so; }
        }

        /// <summary>Opens the game's wheel with our orders. False = use ours.</summary>
        private static bool TryOpenGameWheel(Player p)
        {
            if (!GameWheelOn) return false;
            RadialBase r = FindRadial();
            RadialDataSO so = FindRadialData();
            if (r == null || so == null || so.EmoteElement == null || so.GroupElement == null)
            {
                if (!s_gameWheelLogged)
                {
                    s_gameWheelLogged = true;
                    Plugin.Log.LogInfo("Villagers: the game's radial menu wasn't found (menu " + (r != null ? "found" : "MISSING") + ", its data "
                        + (so != null ? "found" : "MISSING") + ", its slice prefabs " + (so != null && so.EmoteElement != null && so.GroupElement != null ? "found" : "MISSING")
                        + "); the companion wheel is drawn by us this time");
                }
                return false;
            }
            Villager aimed = Villager.FromHover(p);
            if (aimed != null && (!aimed.IsMine(p) || aimed.CurrentMode == Villager.Mode.Wild)) aimed = null;
            List<Villager> group = Companions(p);
            if (group.Count == 0 && aimed == null)
            {
                p.Message(MessageHud.MessageType.Center, "None of your villagers are with you");
                return true;
            }
            s_radial = r;
            s_openedAt = Time.time;
            s_wheelAimed = aimed;
            s_wheelTarget = FindTarget(p);
            try
            {
                r.Open(MainPage(), null);
                if (!s_gameWheelLogged) { s_gameWheelLogged = true; Plugin.Log.LogInfo("Villagers: the companion wheel uses the game's radial menu"); }
                return !s_gameWheelFailed;
            }
            catch (Exception e)
            {
                s_gameWheelFailed = true;
                Plugin.Log.LogWarning("Villagers: the game's wheel failed to open, so ours is used from now on: " + e);
                try { r.InstantClose(); } catch { }
                return false;
            }
        }

        private static void GameWheelInit(VlgRadial page, RadialBase radial)
        {
            // What the mouse and keys do, as on the game's own first page.
            try { RadialConfigHelper.SetXYControls(radial); } catch (Exception e) { VLog.Once("wheel-xy", "Game wheel: " + e.Message); }
            try { RadialConfigHelper.SetItemInteractionControls(radial); } catch (Exception e) { VLog.Once("wheel-items", "Game wheel: " + e.Message); }
            try { radial.CanThrow = false; } catch { }
            // Our key, not the emote key: hold it, point and let go to use (as our wheel did); a quick tap leaves the
            // wheel open for a click. Without this a key the game thinks is "up" could use a slice the moment it opens.
            try
            {
                Func<bool> close = radial.GetClose;
                radial.GetReleaseToUse = () =>
                {
                    KeyboardShortcut k = VillagerConfig.WheelKey.Value;
                    return Time.time - s_openedAt > TapSeconds && (k.IsUp() || BepInEx.UnityInput.Current.GetKeyUp(k.MainKey));
                };
                radial.GetClose = () =>
                {
                    if (Time.time - s_openedAt < 0.15f) return false;
                    try { return close != null && close(); } catch { return false; }
                };
            }
            catch (Exception e) { VLog.Once("wheel-keys", "Game wheel keys: " + e.Message); }
            var list = new List<RadialMenuElement>();
            page.Fill?.Invoke(radial, page, list);
            radial.ConstructRadial(list);
        }

        // ---------- pages ----------

        private static VlgRadial Page(string title, Sprite icon, Action<RadialBase, VlgRadial, List<RadialMenuElement>> fill)
        {
            VlgRadial c = ScriptableObject.CreateInstance<VlgRadial>();
            c.hideFlags = HideFlags.HideAndDontSave;
            c.Title = title;
            c.Icon = icon;
            c.Fill = fill;
            return c;
        }

        private static VlgRadial MainPage()
        {
            Player p = Player.m_localPlayer;
            List<Villager> group = Companions(p);
            string title = group.Count == 1 ? "1 villager with you" : $"{group.Count} villagers with you";
            return Page(title, Emote(global::Emotes.ComeHere), (r, me, list) =>
            {
                list.Add(Act(r, "Follow me", "Everyone with you follows you, the waiting ones too", Emote(global::Emotes.ComeHere) ?? Ico(IcoFollow), () =>
                    Report(p, group, v => { v.RequestMode(p, Villager.Mode.Follow, true); return true; }, "follow you")));

                list.Add(Group(r, StancePage(group, null, me), me));

                string targetName = s_wheelTarget != null ? Localization.instance.Localize(s_wheelTarget.m_name) : "";
                Character target = s_wheelTarget;
                list.Add(Act(r, "Attack my target", target != null ? $"Everyone with you goes after the {targetName} you're looking at"
                                                                   : "Look at a creature before you open the wheel (nothing in your sights now)",
                    Emote(global::Emotes.Point) ?? Ico(IcoAttack), () =>
                    {
                        ZNetView nv = target != null ? target.GetComponent<ZNetView>() : null;
                        if (nv == null || !nv.IsValid()) { Say(p, "Nothing in your sights"); return; }
                        ZDOID id = nv.GetZDO().m_uid;
                        Report(p, group, v => Orders.Send(p, v, Orders.Cmd.Attack, Vector3.zero, id), $"attack the {targetName}");
                    }, dim: target == null));

                list.Add(Group(r, FormationPage(group, me), me));

                list.Add(Act(r, "Wait here", "Everyone following you waits where they stand", Emote(global::Emotes.Sit) ?? Ico(IcoWait), () =>
                    Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => { v.RequestMode(p, Villager.Mode.Wait, true); return true; }, "wait here")));

                bool inSettlement = SettlementBanner.FindCovering(p.transform.position) != null;
                list.Add(Act(r, "Work here", inSettlement ? "Everyone with you starts work at the settlement you're in" : "Stand inside a settlement stone's area first",
                    Ico(IcoWork), () =>
                    {
                        if (SettlementBanner.FindCovering(p.transform.position) == null) { Say(p, "Stand inside a settlement stone's area first"); return; }
                        Report(p, group, v => { v.RequestMode(p, Villager.Mode.Work, true); return true; }, "start work here");
                    }, dim: !inSettlement));

                list.Add(Act(r, "Break off", $"Everyone with you stops fighting and comes back to you for {VillagerConfig.BreakOffSeconds.Value:0} s, unless something hits them up close",
                    Emote(global::Emotes.NoNoNo) ?? Ico(IcoBreakOff), () =>
                        Report(p, group, v => Orders.Send(p, v, Orders.Cmd.BreakOff, Vector3.zero, ZDOID.None), "break off")));

                list.Add(Group(r, MorePage(group, me), me));

                // Each companion's own orders; the one you looked at first.
                var each = new List<Villager>();
                if (s_wheelAimed != null) each.Add(s_wheelAimed);
                foreach (Villager v in group) if (!each.Contains(v)) each.Add(v);
                foreach (Villager v in each.Take(6)) list.Add(Group(r, OnePage(v, me), me));
            });
        }

        private static VlgRadial MorePage(List<Villager> group, VlgRadial back)
        {
            Player p = Player.m_localPlayer;
            return Page("More orders", Emote(global::Emotes.Shrug) ?? Ico(IcoGather), (r, me, list) =>
            {
                list.Add(Act(r, "Gather around me", "Everyone with you comes close for 20 s", Emote(global::Emotes.Toast) ?? Ico(IcoGather), () =>
                {
                    int n = 0;
                    foreach (Villager v in group)
                    {
                        float a = n * 2.1f;
                        if (Orders.Send(p, v, Orders.Cmd.Gather, p.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f, ZDOID.None)) n++;
                    }
                    Say(p, n > 0 ? $"{n} gather around you" : "Nobody to gather");
                }));
                list.Add(Act(r, "Call back", $"Everyone following you comes to you, as {VillagerConfig.RecallKey.Value} does", Emote(global::Emotes.Wave) ?? Ico(IcoCallBack), () => Villager.RecallAll(p)));
                if (VillagerConfig.MimicOrders.Value)
                    list.Add(Act(r, Mimic.On ? "Stop copying me" : "Do as I do",
                        Mimic.On ? "Your followers stop copying what you do" : "Chop, mine or pick something, and your followers do the same nearby",
                        Emote(global::Emotes.Flex) ?? Ico(IcoMimic), () => Mimic.Toggle(p), now: Mimic.On));
            });
        }

        private static VlgRadial FormationPage(List<Villager> group, VlgRadial back)
        {
            Player p = Player.m_localPlayer;
            int cur = group.Count > 0 ? Orders.Form(group[0]) : 0;
            string[] tips =
            {
                "Picks for you: single file on paths and indoors, a wedge in the open, a ring when you stop",
                "Two lines behind you, spreading out", "Single file behind you", "A ring around you",
                "A wide line just behind you, 3.5 m apart"
            };
            string[] icons = { "piece:stake_wall|piece:piece_sharpstakes", "SpearBronze|SpearFlint", "piece:wood_stair|piece:wood_pole", "piece:fire_pit|Torch", "piece:wood_fence|piece:stake_wall" };
            return Page("Formation", Ico(IcoFormation), (r, me, list) =>
            {
                for (int i = 0; i < Formation.Choices.Length; i++)
                {
                    int f = i;
                    list.Add(Act(r, Formation.Choices[i], i < tips.Length ? tips[i] : "", Ico(i < icons.Length ? icons[i] : IcoFormation), () =>
                        Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => Orders.Set(p, v, Orders.K_Form, f),
                            "keep the formation: " + Formation.Choices[f].ToLower()), now: i == cur));
                }
            });
        }

        /// <summary>Stance pictures: thumbs up for Normal, the challenge for Aggressive, a shield for Defensive, at ease for Passive.</summary>
        private static Sprite StanceSprite(int i)
        {
            switch (i)
            {
                case 0: return Emote(global::Emotes.ThumbsUp) ?? Ico(Stances.Icons[0]);
                case 1: return Emote(global::Emotes.Challenge) ?? Ico(Stances.Icons[1]);
                case 3: return Emote(global::Emotes.Relax) ?? Ico(Stances.Icons[3]);
                default: return Ico(Stances.Icons[i]);
            }
        }

        private static VlgRadial StancePage(List<Villager> group, Villager one, VlgRadial back)
        {
            Player p = Player.m_localPlayer;
            List<Villager> who = one != null ? new List<Villager> { one } : group;
            int curIdx = who.Count > 0 ? (int)Stances.Of(who[0]) : 0;
            string title = one != null ? $"{one.VName}'s stance" : "Stance";
            return Page(title, StanceSprite(curIdx), (r, me, list) =>
            {
                for (int i = 0; i < Stances.Count; i++)
                {
                    Stances.Stance st = (Stances.Stance)i;
                    list.Add(Act(r, Stances.Names[i], Stances.Tips[i], StanceSprite(i), () =>
                    {
                        if (one != null) { if (Orders.Set(p, one, Stances.K_Stance, (int)st)) Say(p, $"{one.VName}: {Stances.Name(st).ToLowerInvariant()}"); }
                        else Report(p, who, v => Orders.Set(p, v, Stances.K_Stance, (int)st), "take the " + Stances.Name(st).ToLowerInvariant() + " stance");
                    }, now: who.Count > 0 && who.All(v => Stances.Of(v) == st)));
                }
            });
        }

        private static VlgRadial OnePage(Villager v, VlgRadial back)
        {
            Player p = Player.m_localPlayer;
            return Page(v.VName, Ico(RoleIcon(CombatRole.Effective(v))), (r, me, list) =>
            {
                list.Add(Act(r, "Follow", $"{v.VName} follows you", Emote(global::Emotes.ComeHere) ?? Ico(IcoFollow), () => { v.RequestMode(p, Villager.Mode.Follow); Say(p, $"{v.VName} follows you"); }));
                list.Add(Group(r, StancePage(null, v, me), me));
                bool hunting = Orders.AttackTarget(v) != null;
                list.Add(Act(r, "Stop attacking", hunting ? "Forget the creature you pointed at" : $"{v.VName} isn't after anything now", Emote(global::Emotes.NoNoNo) ?? Ico(IcoBreakOff), () =>
                {
                    if (Orders.AttackTarget(v) == null) { Say(p, $"{v.VName} isn't after anything"); return; }
                    Orders.Send(p, v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None);
                }, dim: !hunting));
                list.Add(Group(r, RolePage(v, me), me));
                list.Add(Act(r, "Wait", $"{v.VName} waits here", Emote(global::Emotes.Sit) ?? Ico(IcoWait), () => { v.RequestMode(p, Villager.Mode.Wait); Say(p, $"{v.VName} waits here"); }));
                list.Add(Act(r, "Work here", $"{v.VName} works at the settlement they stand in", Ico(IcoWork), () => v.RequestMode(p, Villager.Mode.Work)));
                if (v.IsDown) list.Add(Act(r, "Help up", $"Helps {v.VName} back on their feet", Emote(global::Emotes.Kneel) ?? Ico(IcoHelpUp), () => v.RequestRevive(p.GetPlayerName())));
                else list.Add(Act(r, "Drink a healing mead", "Drinks one now if they carry one and aren't at full health", Ico(IcoMead), () =>
                {
                    if (Orders.Send(p, v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Say(p, $"{v.VName} reaches for a healing mead");
                }));
                list.Add(Act(r, "Open pack", $"Look in {v.VName}'s pack", Ico(IcoPack), () => v.OpenPackFor(p)));
            });
        }

        private static VlgRadial RolePage(Villager v, VlgRadial back)
        {
            Player p = Player.m_localPlayer;
            CombatRole.Role cur = CombatRole.Chosen(v);
            bool auto = CombatRole.IsAuto(v);
            string[] tips =
            {
                "Up close with the best melee weapon", "Shield up, draws enemies off you and the others",
                "Keeps its distance with a bow or crossbow", "Casts with a staff, using eitr from food",
                "Stays back, hands out healing meads and heals with a staff"
            };
            return Page($"{v.VName}'s role", Ico(RoleIcon(CombatRole.Effective(v))), (r, me, list) =>
            {
                for (int i = 0; i < CombatRole.Count; i++)
                {
                    CombatRole.Role role = (CombatRole.Role)i;
                    list.Add(Act(r, CombatRole.Name(role), i < tips.Length ? tips[i] : "", Ico(RoleIcon(role)), () => { v.RequestRole(p, role); Say(p, $"{v.VName}: {CombatRole.Name(role)}"); },
                        now: role == cur && !auto));
                }
                if (VillagerConfig.AutoRole.Value)
                    list.Add(Act(r, "Auto", $"Picks the role from what they carry (now {CombatRole.Name(CombatRole.AutoPick(v))})", Ico(RoleIcon(CombatRole.AutoPick(v))),
                        () => { v.RequestAutoRole(p); Say(p, $"{v.VName}: Auto"); }, now: auto));
            });
        }

        // ---------- elements ----------

        private static Sprite Emote(global::Emotes e)
        {
            try { return FindRadialData()?.EmoteMappings?.GetMapping(e).Sprite; }
            catch { return null; }
        }

        private static Sprite Ico(string spec) => string.IsNullOrEmpty(spec) ? null : VillagerIcons.Find(spec);

        /// <summary>An order: its name and text in the middle when pointed at, its picture on the wheel. Dim = can't now
        /// (the picture greyed; choosing it says why). Now = the one in use (shown under its name).</summary>
        private static RadialMenuElement Act(RadialBase r, string name, string desc, Sprite icon, Action run, bool dim = false, bool now = false)
        {
            EmoteElement e = UnityEngine.Object.Instantiate(FindRadialData().EmoteElement, r.m_elementContainer, false);
            e.gameObject.name = "VLG_" + name;
            e.Name = name;
            e.SubTitle = now ? "Now" : dim ? "Not now" : "";
            e.Description = desc ?? "";
            SetIcon(e, icon, dim);
            e.Interact = () =>
            {
                try { run?.Invoke(); }
                catch (Exception ex) { Plugin.Log.LogWarning($"Villagers: the wheel's \"{name}\" failed: {ex}"); }
                return true;
            };
            e.CloseOnInteract = () => true;
            return e;
        }

        /// <summary>A page inside this one; the game adds the way back.</summary>
        private static RadialMenuElement Group(RadialBase r, VlgRadial sub, VlgRadial back)
        {
            GroupElement g = UnityEngine.Object.Instantiate(FindRadialData().GroupElement, r.m_elementContainer, false);
            g.gameObject.name = "VLG_" + sub.Title;
            g.Init(sub, back, r);
            if (string.IsNullOrEmpty(g.Name)) g.Name = sub.Title;
            if (g.m_icon != null && g.m_icon.sprite == null) SetIcon(g, sub.Icon, false);
            return g;
        }

        private static void SetIcon(RadialMenuElement e, Sprite icon, bool dim)
        {
            UnityEngine.UI.Image img = e.m_icon;
            if (img == null) return;
            img.sprite = icon;
            img.enabled = icon != null;
            img.preserveAspect = true;
            img.color = dim ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        }
    }
}
