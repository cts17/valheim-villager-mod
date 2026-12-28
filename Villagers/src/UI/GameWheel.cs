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
    /// The orders are in WheelOrders.cs. The wheel Villagers draws itself (CompanionWheel) opens only if the game's can't, or with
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
            if (aimed != null && (!aimed.IsMine(p) || aimed.CurrentMode == Villager.Mode.Wild)) aimed = null;
            if (Companions(p).Count == 0 && aimed == null && !Party.Any(p))
            {
                p.Message(MessageHud.MessageType.Center, "Nobody with you");
                return true;
            }
            s_radial = r;
            Character target = FindTarget();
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
                r.Open(aimed != null ? Page(OneOrders(aimed, target)) : Page(MainOrders(target)), aimed != null ? Page(MainOrders(target)) : null);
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

        /// <summary>A page of orders (WheelOrders) on the game's wheel, which lays out the ones there are.</summary>
        private static VlgRadial Page(OrderPage o)
        {
            VlgRadial c = ScriptableObject.CreateInstance<VlgRadial>();
            c.hideFlags = HideFlags.HideAndDontSave;
            c.Title = o.Title;
            c.Icon = o.Pic;
            c.Fill = (r, me, list) =>
            {
                foreach (Order x in o.At)
                    if (x != null) list.Add(x.Opens != null && !x.Dim ? Group(r, x, me) : Act(x));
            };
            return c;
        }

        // ---------- slices ----------

        /// <summary>
        /// An order, made from the game's emote slice as its emote page makes them (unparented; the wheel places it):
        /// its name and text in the middle when pointed at, its picture on the wheel. Dim: greyed, its text says why.
        /// </summary>
        private static RadialMenuElement Act(Order x)
        {
            EmoteElement e = UnityEngine.Object.Instantiate(RadialData.SO.EmoteElement);
            e.gameObject.name = "VLG_" + x.Name;
            e.Name = x.Name;
            e.SubTitle = x.Now ? "Now" : x.Dim ? "Not now" : "";
            e.Description = x.Tip ?? "";
            SetIcon(e, x.Pic, x.Dim);
            e.Interact = () =>
            {
                if (x.Run == null) return true;
                try { x.Run(); }
                catch (Exception ex) { Plugin.Log.LogWarning($"Villagers: the wheel's \"{x.Name}\" failed: {ex}"); }
                return true;
            };
            e.CloseOnInteract = () => true;
            return e;
        }

        /// <summary>A page inside this one, made as the game makes its group slices; the wheel adds the way back.</summary>
        private static RadialMenuElement Group(RadialBase r, Order x, VlgRadial back)
        {
            VlgRadial sub = Page(x.Opens());
            sub.Title = x.Name; // the slice shows the order's own name and picture
            sub.Icon = x.Pic;
            GroupElement g = UnityEngine.Object.Instantiate(RadialData.SO.GroupElement);
            g.gameObject.name = "VLG_" + sub.Title;
            g.Init(sub, back, r);
            g.Description = x.Tip ?? "";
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
