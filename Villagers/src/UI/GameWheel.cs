using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using Valheim.UI;

namespace Villagers
{
    /// <summary>
    /// The companion wheel is the game's own radial menu (the T wheel), opened the way the game opens it and
    /// filled with our orders. The game draws it, animates it, reads the mouse and gamepad, shows the pointed order's
    /// name and text in the middle, and adds Back on inner pages.
    ///
    /// Opening follows the game's own steps for the T key (its OpenRadialConfig): stop any animation, load the wheel's
    /// controls, reset it, set the open animation, then open our first page. Each page makes its slices from the game's
    /// own slice prefabs, unparented, and hands them to the wheel to place, as the game's emote page does.
    ///
    /// Orders use the game's emote pictures where one says it (come here for Follow me, point for Attack my target,
    /// sit for Wait, no-no-no for Break off, wave for Call back), and item pictures elsewhere. Each companion has a
    /// page of their own. The wheel Villagers draws itself (CompanionWheel) opens only if the game's can't, or with
    /// GameWheel off.
    /// </summary>
    internal partial class CompanionWheel
    {
        // ---------- one page of the wheel ----------

        /// <summary>A page: its name and picture (shown on the slice that opens it), and what goes on it.</summary>
        internal class VlgRadial : ScriptableObject, IRadialConfig
        {
            public string Title = "";
            public Sprite Icon;
            public Action<RadialBase, VlgRadial, List<RadialMenuElement>> Fill;

            public string LocalizedName => Title;
            public Sprite Sprite => Icon;

            /// <summary>Called by the wheel when this page opens: its slices, then the wheel lays them out.</summary>
            public void InitRadialConfig(RadialBase radial)
            {
                var list = new List<RadialMenuElement>();
                try
                {
                    KeysOnWheel(radial);
                    Fill?.Invoke(radial, this, list);
                    radial.ConstructRadial(list);
                }
                catch (Exception e)
                {
                    s_gameWheelFailed = true;
                    Plugin.Log.LogWarning("Villagers: the game's wheel couldn't show our orders, so ours is used from now on: " + e);
                    foreach (RadialMenuElement el in list) if (el != null) UnityEngine.Object.Destroy(el.gameObject);
                    try { radial.InstantClose(); } catch { }
                }
            }
        }

        private static bool s_gameWheelFailed;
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

        // ---------- opening ----------

        /// <summary>Opens the game's wheel with our orders. False = use ours instead.</summary>
        private static bool TryOpenGameWheel(Player p)
        {
            if (!GameWheelOn) return false;
            RadialBase r = Hud.instance != null ? Hud.instance.m_radialMenu : null;
            RadialDataSO so = FindRadialData();
            if (r == null || so == null || so.EmoteElement == null || so.GroupElement == null)
            {
                {
                    VLog.Once("wheel-notready-" + (int)(Time.time / 60f), "Villagers: the game's radial menu isn't ready (menu " + (r != null ? "found" : "missing") + ", data "
                        + (so != null ? "found" : "missing") + "); the companion wheel is drawn by us this time");
                }
                return false;
            }
            if (Hud.InRadial()) return true; // the game's own wheel is open: leave it be

            Villager aimed = Villager.FromHover(p);
            Villager wanderer = aimed != null && aimed.OnWandererPage ? aimed : null; // hire them, or send them away
            if (aimed != null && (!aimed.IsMine(p) || aimed.CurrentMode == Villager.Mode.Wild)) aimed = null;
            if (Companions(p).Count == 0 && aimed == null && wanderer == null && !Party.Any(p))
            {
                p.Message(MessageHud.MessageType.Center, "None of your companions are with you");
                return true;
            }
            s_radial = r;
            s_wheelAimed = aimed;
            s_wheelTarget = FindTarget();
            s_openedAt = Time.time;
            try
            {
                // As the game does for the T key (OpenRadialConfig), before our first page:
                r.CanOpen = true;
                r.m_animationManager?.EndAll();
                r.LoadSettings();          // the wheel's mouse, gamepad and confirm controls
                r.ResetAllVariables();
                r.OnInteractionDelay = d => PlayerController.SetTakeInputDelay(d); // a click on a slice doesn't swing your weapon
                r.ShouldAnimateIn = true;
                r.Open(wanderer != null ? WandererPage(wanderer) : MainPage(), null);
            }
            catch (Exception e)
            {
                s_gameWheelFailed = true;
                Plugin.Log.LogWarning("Villagers: the game's wheel failed to open, so ours is used from now on: " + e);
                try { r.InstantClose(); } catch { }
                return false;
            }
            if (s_gameWheelFailed) return false;
            return true;
        }

        /// <summary>
        /// The wheel's data (its slice prefabs and emote pictures). The game hands it over when its initializer wakes,
        /// which may not have happened yet when you first press the key: then it's found and handed over the same way
        /// (RadialData.Init), as the earlier try did successfully.
        /// </summary>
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
                if (so != null)
                {
                    RadialData.Init(so);
                }
            }
            catch (Exception e) { VLog.Once("wheel-data", "Game wheel data: " + e.Message); }
            try { return RadialData.SO ?? so; } catch { return so; }
        }

        /// <summary>
        /// Our key, not the game's: hold it, point and let go to use the slice (a quick tap leaves the wheel open for a
        /// click). The game's own let-go check reads its radial and emote keys, which aren't held here.
        /// </summary>
        private static void KeysOnWheel(RadialBase radial)
        {
            radial.GetReleaseToUse = () =>
            {
                KeyboardShortcut k = VillagerConfig.WheelKey.Value;
                return Time.time - s_openedAt > TapSeconds && (k.IsUp() || BepInEx.UnityInput.Current.GetKeyUp(k.MainKey));
            };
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
            string title = group.Count == 1 ? "1 companion with you" : $"{group.Count} companions with you";
            return Page(title, Emote(global::Emotes.ComeHere), (r, me, list) =>
            {
                if (group.Count == 0) list.Add(FormSlice(p)); // nobody to order: call them first
                // first, at the top of the wheel
                Character target = s_wheelTarget;
                string targetName = target != null ? Localization.instance.Localize(target.m_name) : "";
                list.Add(Act("Attack my target", target != null ? $"Everyone with you goes after the {targetName} you're looking at"
                                                                : "Look at a creature before you open the wheel (nothing in your sights now)",
                    Emote(global::Emotes.Point) ?? Ico(IcoAttack), () =>
                    {
                        ZNetView nv = target != null ? target.GetComponent<ZNetView>() : null;
                        if (nv == null || !nv.IsValid()) { Say(p, "Nothing in your sights"); return; }
                        ZDOID id = nv.GetZDO().m_uid;
                        Report(p, group, v => Orders.Send(p, v, Orders.Cmd.Attack, Vector3.zero, id), $"attack the {targetName}");
                    }, dim: target == null));

                list.Add(Act("Follow me", "Everyone with you follows you, the waiting ones too", Emote(global::Emotes.ComeHere) ?? Ico(IcoFollow), () =>
                    Report(p, group, v => { v.RequestMode(p, Villager.Mode.Follow, true); return true; }, "follow you")));

                list.Add(Group(r, StancePage(group, null), me));

                list.Add(Group(r, FormationPage(group), me));

                list.Add(Act("Wait here", "Everyone following you waits where they stand", Emote(global::Emotes.Sit) ?? Ico(IcoWait), () =>
                    Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => { v.RequestMode(p, Villager.Mode.Wait, true); return true; }, "wait here")));

                bool inSettlement = SettlementBanner.FindCovering(p.transform.position) != null;
                list.Add(Act("Work here", inSettlement ? "Everyone with you starts work at the settlement you're in" : "Stand inside a settlement stone's area first",
                    Emote(global::Emotes.Vibe) ?? Ico(IcoWork), () =>
                    {
                        if (SettlementBanner.FindCovering(p.transform.position) == null) { Say(p, "Stand inside a settlement stone's area first"); return; }
                        Report(p, group, v => { v.RequestMode(p, Villager.Mode.Work, true); return true; }, "start work here");
                    }, dim: !inSettlement));

                if (group.Count > 0) list.Add(FormSlice(p));

                list.Add(Act("Send home", HomeTip, Ico(IcoHome), () => SendHome.Ask(p, group)));

                list.Add(Act("Summon to me", $"Everyone following you is brought to your side at once, as {VillagerConfig.RecallKey.Value} does", Emote(global::Emotes.Wave) ?? Ico(IcoCallBack), () => Villager.RecallAll(p)));

                list.Add(Act("Break off", $"Everyone with you stops fighting and comes back to you for {VillagerConfig.BreakOffSeconds.Value:0} s, unless something hits them up close",
                    Emote(global::Emotes.NoNoNo) ?? Ico(IcoBreakOff), () =>
                        Report(p, group, v => Orders.Send(p, v, Orders.Cmd.BreakOff, Vector3.zero, ZDOID.None), "break off")));

                list.Add(Group(r, MorePage(group), me));

                // Each companion's own orders, the one you looked at first.
                var each = new List<Villager>();
                if (s_wheelAimed != null) each.Add(s_wheelAimed);
                foreach (Villager v in group) if (!each.Contains(v)) each.Add(v);
                foreach (Villager v in each.Take(6)) list.Add(Group(r, OnePage(v), me));
            });
        }

        /// <summary>A wanderer you're looking at: hire them, take on their errand or tell them to leave.</summary>
        private static VlgRadial WandererPage(Villager v)
        {
            Player p = Player.m_localPlayer;
            return Page($"{v.VName}, a wanderer", Emote(global::Emotes.Wave) ?? Ico(IcoLeave), (r, me, list) =>
            {
                if (!v || !v.IsValid) return;
                if (v.IsDown) list.Add(Act("Help up", $"Helps {v.VName} back on their feet", Emote(global::Emotes.Kneel) ?? Ico(IcoHelpUp), () => PlayerHelpUp.Begin(p, v)));
                else
                {
                    list.Add(Act("Hire", $"{v.VName} joins you for {Errands.Cost(v, p)} coins", Ico(IcoHire), () => v.HireFromWheel(p)));
                    if (Errands.Of(v).Valid) list.Add(Act("Their errand", ErrandTip(v), Ico(IcoErrand), () => Errands.TakeOn(v, p)));
                    list.Add(Act("Tell them to leave", LeaveTip(v), Emote(global::Emotes.Wave) ?? Ico(IcoLeave), () => v.AskToLeave(p), dim: v.IsLeaving));
                }
                if (Companions(p).Count > 0) list.Add(Group(r, MainPage(), me));
            });
        }
        private static RadialMenuElement FormSlice(Player p) => Act("Form my party", FormTip, Ico(Party.Icon), () => Party.Form(p));

        private static VlgRadial MorePage(List<Villager> group)
        {
            Player p = Player.m_localPlayer;
            return Page("More orders", Emote(global::Emotes.Shrug) ?? Ico(IcoGather), (r, me, list) =>
            {
                list.Add(Act("Gather around me", "Everyone with you comes close for 20 s", Emote(global::Emotes.Toast) ?? Ico(IcoGather), () =>
                {
                    int n = 0;
                    foreach (Villager v in group)
                    {
                        float a = n * 2.1f;
                        if (Orders.Send(p, v, Orders.Cmd.Gather, p.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f, ZDOID.None)) n++;
                    }
                    Say(p, n > 0 ? $"{n} gather around you" : "Nobody to gather");
                }));
                // get ready before setting out
                bool here = SettlementBanner.FindCovering(p.transform.position) != null;
                for (int i = 0; i < 4; i++)
                {
                    int biome = i;
                    list.Add(Act(i == 0 ? "Get ready" : "Get ready: " + Villager.ReadyNames[i],
                        here ? (i == 0 ? "Mend gear, fill quivers, pack healing meads and food from the settlement" : $"The same, with resistance meads for {Villager.ReadyNames[i]}")
                             : "Stand inside a settlement stone's area first",
                        Ico(i == 0 ? "piece:forge|piece:piece_workbench" : i == 1 ? "MeadPoisonResist" : i == 2 ? "MeadFrostResist" : "BarleyWine|MeadFireResist"), () =>
                    {
                        if (SettlementBanner.FindCovering(p.transform.position) == null) { Say(p, "Stand inside a settlement stone's area first"); return; }
                        int n = 0;
                        foreach (Villager v in group)
                            if (v.CurrentMode == Villager.Mode.Follow && Orders.Send(p, v, Orders.Cmd.GetReady, new Vector3(biome, 0f, 0f), ZDOID.None)) n++;
                        Say(p, n > 0 ? $"{n} getting ready" : "Nobody following you to get ready");
                        Hugin.Tip(Hugin.Ready);
                    }, dim: !here));
                }
                if (VillagerConfig.MimicOrders.Value)
                    list.Add(Act(Mimic.On ? "Stop copying me" : "Do as I do",
                        Mimic.On ? "Your followers stop copying what you do" : "Chop, mine or pick something, and your followers do the same nearby",
                        Ico(IcoMimic), () => Mimic.Toggle(p), now: Mimic.On));
            });
        }

        private static VlgRadial FormationPage(List<Villager> group)
        {
            Player p = Player.m_localPlayer;
            int cur = group.Count > 0 ? Orders.Form(group[0]) : 0;
            string[] tips =
            {
                "Picks for you: single file on paths and indoors, a wedge in the open, a ring when you stop",
                "Two lines behind you, spreading out", "Single file behind you", "A ring around you",
                "A wide line behind you, 3.5 m apart"
            };
            string[] icons = { IcoFormation, "SpearBronze|SpearFlint", "piece:wood_stair|piece:wood_pole", "piece:fire_pit|Torch", "piece:wood_fence|piece:stake_wall" };
            return Page("Formation", Emote(global::Emotes.Flex) ?? Ico(IcoFormation), (r, me, list) =>
            {
                for (int i = 0; i < Formation.Choices.Length; i++)
                {
                    int f = i;
                    list.Add(Act(Formation.Choices[i], i < tips.Length ? tips[i] : "", Ico(i < icons.Length ? icons[i] : IcoFormation), () =>
                        Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => Orders.Set(p, v, Orders.K_Form, f),
                            "keep the formation: " + Formation.Choices[f].ToLower()), now: i == cur));
                }
            });
        }

        /// <summary>Stance pictures: thumbs up for Normal, the challenge for Aggressive, a shield for Defensive, relax for Passive.</summary>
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

        private static VlgRadial StancePage(List<Villager> group, Villager one)
        {
            Player p = Player.m_localPlayer;
            List<Villager> who = one != null ? new List<Villager> { one } : group;
            int curIdx = who.Count > 0 ? (int)Stances.Of(who[0]) : 0;
            return Page(one != null ? $"{one.VName}'s stance" : "Stance", StanceSprite(curIdx), (r, me, list) =>
            {
                for (int i = 0; i < Stances.Count; i++)
                {
                    Stances.Stance st = (Stances.Stance)i;
                    list.Add(Act(Stances.Names[i], Stances.Tips[i], StanceSprite(i), () =>
                    {
                        if (one != null) { if (Orders.Set(p, one, Stances.K_Stance, (int)st)) Say(p, $"{one.VName}: {Stances.Name(st).ToLowerInvariant()}"); }
                        else Report(p, who, v => Orders.Set(p, v, Stances.K_Stance, (int)st), "take the " + Stances.Name(st).ToLowerInvariant() + " stance");
                    }, now: who.Count > 0 && who.All(v => Stances.Of(v) == st)));
                }
            });
        }

        private static VlgRadial OnePage(Villager v)
        {
            Player p = Player.m_localPlayer;
            return Page(v.VName, VillagerIcons.For(v) ?? Ico(RoleIcon(CombatRole.Chosen(v))), (r, me, list) =>
            {
                list.Add(Act("Follow", $"{v.VName} follows you", Emote(global::Emotes.ComeHere) ?? Ico(IcoFollow), () => { v.RequestMode(p, Villager.Mode.Follow); Say(p, $"{v.VName} follows you"); }));
                list.Add(Group(r, StancePage(null, v), me));
                bool hunting = Orders.AttackTarget(v) != null;
                list.Add(Act("Stop attacking", hunting ? "Forget the creature you pointed at" : $"{v.VName} isn't after anything now", Emote(global::Emotes.NoNoNo) ?? Ico(IcoBreakOff), () =>
                {
                    if (Orders.AttackTarget(v) == null) { Say(p, $"{v.VName} isn't after anything"); return; }
                    Orders.Send(p, v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None);
                }, dim: !hunting));
                list.Add(Group(r, RolePage(v), me));
                list.Add(Act("Wait", $"{v.VName} waits here", Emote(global::Emotes.Sit) ?? Ico(IcoWait), () => { v.RequestMode(p, Villager.Mode.Wait); Say(p, $"{v.VName} waits here"); }));
                list.Add(Act("Work here", $"{v.VName} works at the settlement they stand in", Emote(global::Emotes.Vibe) ?? Ico(IcoWork), () => v.RequestMode(p, Villager.Mode.Work)));
                list.Add(Act("Send home", $"{v.VName} goes straight back to their settlement and works there", Ico(IcoHome), () => SendHome.Ask(p, new[] { v })));
                if (v.IsDown) list.Add(Act("Help up", $"Helps {v.VName} back on their feet", Emote(global::Emotes.Kneel) ?? Ico(IcoHelpUp), () => PlayerHelpUp.Begin(p, v)));
                else list.Add(Act("Drink a healing mead", "Drinks one now if they carry one and aren't at full health", Ico(IcoMead), () =>
                {
                    if (Orders.Send(p, v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Say(p, $"{v.VName} reaches for a healing mead");
                }));
                bool marked = Party.Marked(v); // your companion, or not
                list.Add(Act(marked ? "Unmark as companion" : "Make companion",
                    marked ? $"{VillagerConfig.FormPartyKey.Value} no longer brings {v.VName} to you" : $"{VillagerConfig.FormPartyKey.Value} then brings {v.VName} to you from anywhere",
                    Ico(Party.Icon), () => Party.Toggle(v), now: marked));
                list.Add(Act("Open pack", $"Look in {v.VName}'s pack", Ico(IcoPack), () => v.OpenPackFor(p)));
            });
        }

        private static VlgRadial RolePage(Villager v)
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
            return Page($"{v.VName}'s role", Ico(RoleIcon(cur)), (r, me, list) =>
            {
                for (int i = 0; i < CombatRole.Count; i++)
                {
                    CombatRole.Role role = (CombatRole.Role)i;
                    list.Add(Act(CombatRole.Name(role), i < tips.Length ? tips[i] : "", Ico(RoleIcon(role)),
                        () => { v.RequestRole(p, role); Say(p, $"{v.VName}: {CombatRole.Name(role)}"); }, now: role == cur && !auto));
                }
                if (VillagerConfig.AutoRole.Value)
                    list.Add(Act("Auto", $"Picks the role from what they carry (now {CombatRole.Name(CombatRole.AutoPick(v))})", Ico(RoleIcon(CombatRole.AutoPick(v))),
                        () => { v.RequestAutoRole(p); Say(p, $"{v.VName}: Auto"); }, now: auto));
            });
        }

        // ---------- slices ----------

        private static Sprite Emote(global::Emotes e)
        {
            try { return RadialData.SO?.EmoteMappings?.GetMapping(e).Sprite; }
            catch { return null; }
        }

        private static Sprite Ico(string spec) => string.IsNullOrEmpty(spec) ? null : VillagerIcons.Find(spec);

        /// <summary>
        /// An order, made from the game's emote slice as its emote page makes them (unparented; the wheel places it):
        /// its name and text in the middle when pointed at, its picture on the wheel. Dim = can't now (the picture
        /// greyed; choosing it says why). Now = the one in use (shown under its name).
        /// </summary>
        private static RadialMenuElement Act(string name, string desc, Sprite icon, Action run, bool dim = false, bool now = false)
        {
            EmoteElement e = UnityEngine.Object.Instantiate(RadialData.SO.EmoteElement);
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

        /// <summary>A page inside this one, made as the game makes its group slices; the wheel adds the way back.</summary>
        private static RadialMenuElement Group(RadialBase r, VlgRadial sub, VlgRadial back)
        {
            GroupElement g = UnityEngine.Object.Instantiate(RadialData.SO.GroupElement);
            g.gameObject.name = "VLG_" + sub.Title;
            g.Init(sub, back, r);
            return g;
        }

        private static void SetIcon(RadialMenuElement e, Sprite icon, bool dim)
        {
            UnityEngine.UI.Image img = e.m_icon;
            if (img == null) return;
            img.gameObject.SetActive(icon != null);
            img.sprite = icon;
            img.preserveAspect = true;
            img.color = dim ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        }
    }
}
