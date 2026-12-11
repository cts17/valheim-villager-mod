using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Phase 9: the companion wheel. Hold the wheel key (T), point at a slice and let go. A slice ending in ">" opens
    /// more slices; the wheel then stays open until you click one (or press the key again). Look at one of your
    /// villagers before you open it to get slices for that villager alone.
    /// "With you" means your followers, plus your villagers waiting within WheelReach (40 m). Workers aren't on it:
    /// the settlement panel is for them.
    /// </summary>
    internal class CompanionWheel : MonoBehaviour
    {
        private class Slice
        {
            public string Label, Tip;
            public Action Run;
            public bool Sub;
        }

        private const float Radius = 210f;

        private static CompanionWheel s_open;
        public static bool IsOpen => s_open != null;

        private Villager m_aimed;
        private Character m_target;      // what you were looking at when the wheel opened
        private List<Slice> m_slices = new List<Slice>();
        private readonly List<Image> m_images = new List<Image>();
        private Transform m_ring;
        private Text m_center;
        private Text m_status;
        private string m_title = "";
        private int m_hot = -1;
        private bool m_sticky;
        private float m_refreshAt;

        // ---------- key ----------

        /// <summary>Every frame from the plugin. blocked = another window or the chat is open.</summary>
        public static void KeyTick(Player p, bool blocked)
        {
            KeyboardShortcut key = VillagerConfig.WheelKey.Value;
            if (s_open == null)
            {
                if (!blocked && VillagerConfig.CompanionWheel.Value && key.IsDown()) Open(p);
                return;
            }
            if (s_open.m_sticky) { if (key.IsDown()) Close(); return; }
            if (key.IsUp()) s_open.Release();
        }

        private static void Open(Player p)
        {
            Villager aimed = Villager.FromHover(p);
            if (aimed != null && (!aimed.IsMine(p) || aimed.CurrentMode == Villager.Mode.Wild)) aimed = null;
            if (Companions(p).Count == 0 && aimed == null)
            {
                p.Message(MessageHud.MessageType.Center, "None of your villagers are with you");
                return;
            }
            Transform root = UiKit.Root;
            if (root == null) return;
            GameObject go = new GameObject("VLG_CompanionWheel", typeof(RectTransform));
            go.transform.SetParent(root, false);
            UiKit.PlaceCentered(go, 0f, 30f, 760f, 820f);
            CompanionWheel w = go.AddComponent<CompanionWheel>();
            w.m_aimed = aimed;
            try
            {
                w.m_target = FindTarget(p);
                w.Build();
                w.ShowMain();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the companion wheel failed to build: " + e);
                Destroy(go);
                return;
            }
            s_open = w;
            UiKit.Block(true);
        }

        public static void Close()
        {
            if (s_open == null) return;
            CompanionWheel w = s_open;
            s_open = null;
            UiKit.Block(false);
            if (w) Destroy(w.gameObject);
        }

        private void OnDestroy()
        {
            if (s_open == this) { s_open = null; UiKit.Block(false); }
        }

        private void Update()
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || Menu.IsVisible() || InventoryGui.IsVisible()) { Close(); return; }
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 0.5f;
            try { m_status.text = StatusText(p); } catch { }
        }

        // ---------- who ----------

        private static List<Villager> Companions(Player p)
        {
            float reach = VillagerConfig.WheelReach.Value;
            Vector3 me = p.transform.position;
            return Villager.Instances.Where(v => v && v.IsValid && v.IsMine(p)
                    && (v.CurrentMode == Villager.Mode.Follow
                        || (v.CurrentMode == Villager.Mode.Wait && Vector3.Distance(v.transform.position, me) <= reach)))
                .OrderBy(v => v.Zdo.m_uid.ID).ToList();
        }

        /// <summary>The creature nearest the middle of your view, within reach and in plain sight.</summary>
        private static Character FindTarget(Player p)
        {
            Transform cam = GameCamera.instance != null ? GameCamera.instance.transform : null;
            if (cam == null) return null;
            float reach = VillagerConfig.WheelAttackRange.Value + 10f;
            Character best = null;
            float bestAngle = 8f;
            foreach (Character c in Character.GetAllCharacters())
            {
                if (c == null || c.IsDead() || c is Player || c.IsTamed() || c.GetComponent<Villager>() != null) continue;
                Vector3 to = c.GetCenterPoint() - cam.position;
                if (to.magnitude > reach) continue;
                float angle = Vector3.Angle(cam.forward, to);
                if (angle >= bestAngle) continue;
                if (Physics.Raycast(cam.position, to.normalized, to.magnitude - c.GetRadius() - 0.3f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                best = c;
                bestAngle = angle;
            }
            return best;
        }

        // ---------- layout ----------

        private void Build()
        {
            GameObject disc = UiKit.Box(transform, new Color(0f, 0f, 0f, 0.35f));
            disc.GetComponent<Image>().raycastTarget = false;
            UiKit.PlaceCentered(disc, 0f, 90f, 300f, 300f);
            GameObject centerGo = new GameObject("center", typeof(RectTransform));
            centerGo.transform.SetParent(transform, false);
            UiKit.PlaceCentered(centerGo, 0f, 90f, 270f, 150f);
            m_center = UiKit.Setup(centerGo, "", 16, TextAnchor.MiddleCenter);

            m_ring = new GameObject("ring", typeof(RectTransform)).transform;
            m_ring.SetParent(transform, false);
            UiKit.PlaceCentered(m_ring.gameObject, 0f, 90f, 10f, 10f);

            GameObject statusBg = UiKit.Box(transform, new Color(0f, 0f, 0f, 0.55f));
            statusBg.GetComponent<Image>().raycastTarget = false;
            UiKit.PlaceCentered(statusBg, 0f, -290f, 620f, 160f);
            GameObject statusGo = new GameObject("status", typeof(RectTransform));
            statusGo.transform.SetParent(statusBg.transform, false);
            RectTransform rt = (RectTransform)statusGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12f, 8f);
            rt.offsetMax = new Vector2(-12f, -8f);
            m_status = UiKit.Setup(statusGo, "", 14, TextAnchor.UpperLeft);
        }

        private void Show(string title, List<Slice> slices)
        {
            m_title = title;
            m_slices = slices;
            m_hot = -1;
            m_images.Clear();
            for (int i = m_ring.childCount - 1; i >= 0; i--) Destroy(m_ring.GetChild(i).gameObject);
            int n = slices.Count;
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                float a = Mathf.PI / 2f - i * (2f * Mathf.PI / n);   // from the top, clockwise
                GameObject go = UiKit.Box(m_ring, UiKit.ButtonColor);
                go.name = "slice";
                UiKit.PlaceCentered(go, Mathf.Cos(a) * Radius, Mathf.Sin(a) * Radius, 176f, 50f);
                UiKit.MakeButton(go, slices[i].Label, 15, () => Run(idx));
                UiKit.OnHover(go, () => Hot(idx), () => { if (m_hot == idx) Hot(-1); });
                m_images.Add(go.GetComponent<Image>());
            }
            Hot(-1);
            Player p = Player.m_localPlayer;
            if (p != null) m_status.text = StatusText(p);
        }

        private void Hot(int i)
        {
            m_hot = i;
            for (int k = 0; k < m_images.Count; k++) m_images[k].color = k == i ? UiKit.ButtonHot : UiKit.ButtonColor;
            string tip = i >= 0 && i < m_slices.Count ? m_slices[i].Tip : (m_sticky ? "Click a slice" : "Point at a slice and let go");
            m_center.text = $"<b>{m_title}</b>\n<color=#dddddd>{tip}</color>";
        }

        private void Release()
        {
            if (m_hot >= 0) Run(m_hot);
            else if (!m_sticky) Close();
        }

        private void Run(int i)
        {
            if (i < 0 || i >= m_slices.Count) return;
            Slice s = m_slices[i];
            try { s.Run(); }
            catch (Exception e) { Plugin.Log.LogWarning("Villagers: a wheel slice failed: " + e); }
            if (s.Sub) { m_sticky = true; Hot(-1); }
            else Close();
        }

        private static Slice Do(string label, string tip, Action run) => new Slice { Label = label, Tip = tip, Run = run };
        private Slice Sub(string label, string tip, Action show) => new Slice { Label = label + " >", Tip = tip, Run = show, Sub = true };

        // ---------- pages ----------

        private void ShowMain()
        {
            Player p = Player.m_localPlayer;
            var list = new List<Slice>();
            List<Villager> group = Companions(p);
            bool holding = group.Count > 0 && group.All(Orders.HoldBack);

            list.Add(Do("Follow me", "Everyone with you follows you, the waiting ones too", () =>
                Report(p, group, v => { v.RequestMode(p, Villager.Mode.Follow, true); return true; }, "follow you")));
            list.Add(Do("Wait here", "Everyone following you waits where they stand", () =>
                Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => { v.RequestMode(p, Villager.Mode.Wait, true); return true; }, "wait here")));
            list.Add(Do("Work here", "Everyone with you starts work at the settlement you're in", () =>
            {
                if (SettlementBanner.FindCovering(p.transform.position) == null) { p.Message(MessageHud.MessageType.Center, "Stand inside a settlement banner's area first"); return; }
                Report(p, group, v => { v.RequestMode(p, Villager.Mode.Work, true); return true; }, "start work here");
            }));
            list.Add(Do("Gather around me", "Everyone with you comes close for 20 s", () =>
            {
                int n = 0;
                foreach (Villager v in group)
                {
                    float a = n * 2.1f;
                    if (Orders.Send(p, v, Orders.Cmd.Gather, p.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f, ZDOID.None)) n++;
                }
                p.Message(MessageHud.MessageType.Center, n > 0 ? $"{n} gather around you" : "Nobody to gather");
            }));
            string targetName = m_target != null ? Localization.instance.Localize(m_target.m_name) : "";
            list.Add(Do("Attack my target", m_target != null ? $"Everyone with you goes after the {targetName} you're looking at" : "Look at a creature first (nothing in your sights now)", () =>
            {
                ZNetView nv = m_target != null ? m_target.GetComponent<ZNetView>() : null;
                if (nv == null || !nv.IsValid()) { p.Message(MessageHud.MessageType.Center, "Nothing in your sights"); return; }
                ZDOID id = nv.GetZDO().m_uid;
                Report(p, group, v => Orders.Send(p, v, Orders.Cmd.Attack, Vector3.zero, id), $"attack the {targetName}");
            }));
            list.Add(Do(holding ? "Hold back: on" : "Hold back: off",
                holding ? "Turn it off: they go after enemies again" : "They block and only fight what comes at you or them",
                () => Report(p, group, v => Orders.Set(p, v, Orders.K_HoldBack, holding ? 0 : 1), holding ? "fight freely again" : "hold back")));
            list.Add(Do("Call back", "Everyone following you comes to you (as G does)", () => Villager.RecallAll(p)));
            list.Add(Sub("Formation", $"Now: {Formation.Choices[group.Count > 0 ? Orders.Form(group[0]) : 0]}", ShowFormation));
            if (m_aimed != null)
            {
                Villager v = m_aimed;
                list.Add(Sub(v.VName, $"Orders for {v.VName} alone", () => ShowOne(v)));
            }
            Show(group.Count == 1 ? "1 villager with you" : $"{group.Count} villagers with you", list);
        }

        private void ShowFormation()
        {
            Player p = Player.m_localPlayer;
            List<Villager> group = Companions(p);
            int cur = group.Count > 0 ? Orders.Form(group[0]) : 0;
            string[] tips =
            {
                "Picks for you: single file on paths and indoors, a wedge in the open, a ring when you stop",
                "Two lines behind you, spreading out", "Single file behind you", "A ring around you",
                "A wide line just behind you, 3.5 m apart"
            };
            var list = new List<Slice>();
            for (int i = 0; i < Formation.Choices.Length; i++)
            {
                int f = i;
                list.Add(Do((i == cur ? "* " : "") + Formation.Choices[i], tips[i], () =>
                    Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => Orders.Set(p, v, Orders.K_Form, f), "keep the formation: " + Formation.Choices[f].ToLower())));
            }
            list.Add(new Slice { Label = "< Back", Tip = "Back to the main slices", Run = ShowMain, Sub = true });
            Show("Formation", list);
        }

        private void ShowOne(Villager v)
        {
            Player p = Player.m_localPlayer;
            var list = new List<Slice>
            {
                Do("Follow", $"{v.VName} follows you", () => { v.RequestMode(p, Villager.Mode.Follow); Say(p, $"{v.VName} follows you"); }),
                Do("Wait", $"{v.VName} waits here", () => { v.RequestMode(p, Villager.Mode.Wait); Say(p, $"{v.VName} waits here"); }),
                Do("Work here", $"{v.VName} works at the settlement they stand in", () => v.RequestMode(p, Villager.Mode.Work)),
                Sub("Role", $"Now: {CombatRole.Name(CombatRole.Chosen(v))}", () => ShowRoles(v)),
                Do("Open pack", $"Look in {v.VName}'s pack", () => { Close(); v.OpenPackFor(p); }),
                Do("Drink a healing mead", "Drinks one now if they carry one and aren't at full health", () =>
                {
                    if (Orders.Send(p, v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Say(p, $"{v.VName} reaches for a healing mead");
                }),
            };
            if (v.IsDown) list.Add(Do("Help up", $"Helps {v.VName} back on their feet", () => v.RequestRevive(p.GetPlayerName())));
            if (Orders.AttackTarget(v) != null) list.Add(Do("Stop attacking", "Forget the creature you pointed at", () => Orders.Send(p, v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None)));
            list.Add(new Slice { Label = "< Back", Tip = "Back to the main slices", Run = ShowMain, Sub = true });
            Show(v.VName, list);
        }

        private void ShowRoles(Villager v)
        {
            Player p = Player.m_localPlayer;
            CombatRole.Role cur = CombatRole.Chosen(v);
            string[] tips =
            {
                "Up close with the best melee weapon", "Shield up, draws enemies off you and the others",
                "Keeps its distance with a bow or crossbow", "Casts with a staff, using eitr from food",
                "Stays back, hands out healing meads and heals with a staff"
            };
            var list = new List<Slice>();
            for (int i = 0; i < CombatRole.Count; i++)
            {
                CombatRole.Role r = (CombatRole.Role)i;
                list.Add(Do((r == cur ? "* " : "") + CombatRole.Name(r), i < tips.Length ? tips[i] : "", () => { v.RequestRole(p, r); Say(p, $"{v.VName}: {CombatRole.Name(r)}"); }));
            }
            list.Add(new Slice { Label = "< Back", Tip = $"Back to {v.VName}'s slices", Run = () => ShowOne(v), Sub = true });
            Show($"{v.VName}'s role", list);
        }

        // ---------- helpers ----------

        private static void Say(Player p, string s) => p.Message(MessageHud.MessageType.Center, s);

        private static void Report(Player p, IEnumerable<Villager> who, Func<Villager, bool> act, string what)
        {
            int n = 0;
            foreach (Villager v in who.ToList())
                if (act(v)) n++;
            Say(p, n == 0 ? "Nobody with you to tell" : n == 1 ? $"1 villager will {what}" : $"{n} villagers will {what}");
        }

        private static string StatusText(Player p)
        {
            List<Villager> group = Companions(p);
            if (group.Count == 0) return "None of your villagers are with you.";
            var sb = new StringBuilder();
            foreach (Villager v in group.Take(6))
            {
                string hp = UiKit.Pct(v.m_humanoid.GetHealth(), v.m_humanoid.GetMaxHealth());
                sb.Append($"<b>{v.VName}</b> ({(v.CurrentMode == Villager.Mode.Follow ? "following" : "waiting")}, {CombatRole.Name(CombatRole.Chosen(v))}): health {hp}");
                if (VillagerConfig.Stamina.Value) sb.Append($", stamina {v.m_food.Stamina:0}/{v.m_food.MaxStamina:0}");
                if (v.m_food.MaxEitr > 0f) sb.Append($", eitr {v.m_food.Eitr:0}/{v.m_food.MaxEitr:0}");
                if (v.IsDown) sb.Append($", <color=#ff6060>knocked out, {KnockOut.SecondsLeft(v):0} s</color>");
                if (Orders.HoldBack(v)) sb.Append(", holding back");
                Character t = Orders.AttackTarget(v);
                if (t != null) sb.Append($", after the {Localization.instance.Localize(t.m_name)}");
                sb.AppendLine();
            }
            if (group.Count > 6) sb.AppendLine($"and {group.Count - 6} more");
            return sb.ToString();
        }
    }
}
