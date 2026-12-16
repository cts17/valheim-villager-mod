using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.117.0: a building sign's own window, opened with E on the sign. Everything about the building is set here:
    ///  - its role (an icon for each, the one it has lit) and its name;
    ///  - what it holds: connected pieces, chests, beds and who lives there;
    ///  - its size and its outline (trace it again from its pieces, or draw it on the Zones map);
    ///  - its list, where the role has one (the Tavern menu, the Brewery's meads, the Market's goods, the armory, the
    ///    Storehouse's stock targets);
    ///  - the Blacksmith's pickup chest;
    ///  - on a Guardhouse, the guards' patrol routes: Map route, then E on each light, then E on the Guardhouse sign
    ///    (or the guard) to finish.
    /// Anyone the ward lets in can change it.
    /// </summary>
    internal class BuildingWindow : UiWindow<BuildingWindow>
    {
        private const float W = 820f, Pad = 30f;
        private const float RowGap = 12f;

        private RoleSign m_sign;
        private float m_h;
        private Text m_title, m_sub, m_facts, m_lives, m_status;
        private Image m_icon;
        private readonly List<UiKit.IconButton> m_roles = new List<UiKit.IconButton>();
        private readonly List<Button> m_reach = new List<Button>();
        private Button m_draw, m_nearest;
        private Button m_nordic, m_church; // 0.119.0
        private Text m_faith;
        private RoleSign.Role m_builtFor;
        private float m_refreshAt, m_statusUntil;

        public static bool Open(RoleSign sign)
        {
            Player p = Player.m_localPlayer;
            if (sign == null || p == null || !sign.IsValid) return false;
            return Show("VLG_BuildingWindow", W, HeightFor(sign.CurrentRole), "building window", w => w.m_sign = sign) != null;
        }

        /// <summary>The window's height: the Guardhouse has its guards' rows, the Blacksmith its pickup chest.</summary>
        private static float HeightFor(RoleSign.Role r) =>
            450f + (r == RoleSign.Role.Guardhouse ? 190f : 0f) + (RoleSign.IsArmory(r) ? 60f : 0f)
            + (r == RoleSign.Role.ReligiousSite ? 60f : 0f) // 0.119.0: the site's style and gathering day
            + (r == RoleSign.Role.Tavern ? 56f : 0f);       // 0.120.0: the Bard's songs

        protected override bool StillWanted(Player p) =>
            m_sign != null && m_sign.IsValid && Vector3.Distance(p.transform.position, m_sign.transform.position) < 12f;

        protected override void Build()
        {
            Transform t = transform;
            m_builtFor = m_sign.CurrentRole;
            m_h = HeightFor(m_builtFor);

            // The heading: icon, role and name, distance from the stone, and its area.
            UiKit.Inset(t, Pad, 22f, 64f, 64f, 0.5f);
            m_icon = UiKit.Icon(t, null, Pad + 6f, 28f, 52f);
            m_title = UiKit.Label(t, "", Pad + 80f, 20f, W - 2f * Pad - 80f - 260f, 36f, UiKit.SizeTitle);
            m_title.color = UiKit.Orange;
            m_sub = UiKit.Label(t, "", Pad + 80f, 58f, W - 2f * Pad - 80f - 140f, 26f, UiKit.SizeSmall);
            m_sub.color = UiKit.Dim;
            UiKit.Btn(t, "Rename", W - Pad - 250f, 24f, 120f, 40f, () => { RoleSign s = m_sign; Close(); s.Rename(); });
            UiKit.Btn(t, "Close", W - Pad - 120f, 24f, 120f, 40f, Close);
            UiKit.Divider(t, Pad, 98f, W - 2f * Pad);

            // The role: one icon for each.
            float y = 110f;
            UiKit.Label(t, "Role", Pad, y + 14f, 90f, 28f, UiKit.SizeBody).color = UiKit.Dim;
            int n = RoleSign.RoleTotal;
            float bw = n > 11 ? 51f : n > 10 ? 54f : 58f, gap = n > 11 ? 4f : n > 10 ? 5f : 6f, x0 = Pad + 90f; // 0.119.0: eleven roles fit the row; 0.120.0: twelve
            for (int i = 0; i < n; i++)
            {
                var r = (RoleSign.Role)i;
                var ib = new UiKit.IconButton(t, VillagerIcons.Building(r), RoleSign.RoleName(r).Substring(0, 2), x0 + i * (bw + gap), y, bw, 56f,
                    () => Pick(r), $"{RoleSign.RoleName(r)}{(RoleSign.WhoWorks(r).Length > 0 ? ": " + RoleSign.WhoWorks(r) : "")}", UiKit.SizeSmall);
                m_roles.Add(ib);
            }
            y += 56f + RowGap + 4f;

            // What it holds.
            m_facts = UiKit.Label(t, "", Pad, y, W - 2f * Pad, 26f, UiKit.SizeBody);
            y += 28f;
            m_lives = UiKit.Label(t, "", Pad, y, W - 2f * Pad, 26f, UiKit.SizeSmall);
            m_lives.color = UiKit.Dim;
            y += 30f + RowGap;
            UiKit.Divider(t, Pad, y - 6f, W - 2f * Pad);

            // Size and outline.
            UiKit.Label(t, "Size", Pad, y + 8f, 90f, 28f, UiKit.SizeBody).color = UiKit.Dim;
            for (int k = 0; k < 3; k++)
            {
                int level = k;
                Button b = UiKit.Tab(t, Title(RoleSign.ReachName(k)), Pad + 90f + k * 104f, y + 4f, 100f, 34f, () =>
                {
                    m_sign.SetReach(Player.m_localPlayer, level);
                    Refresh();
                });
                m_reach.Add(b);
            }
            float ox = Pad + 90f + 3 * 104f + 30f;
            UiKit.Label(t, "Outline", ox, y + 8f, 80f, 28f, UiKit.SizeBody).color = UiKit.Dim;
            Button trace = UiKit.Btn(t, "Trace again", ox + 84f, y + 2f, 130f, 38f, () =>
            {
                m_sign.TraceAgain(Player.m_localPlayer);
                Refresh();
            }, UiKit.SizeSmall);
            UiKit.Hint(trace, "Find the building again from the pieces the sign is on");
            m_draw = UiKit.Tab(t, "Draw", ox + 220f, y + 4f, 90f, 34f, () =>
            {
                RoleSign s = m_sign;
                Close();
                SettlementPanel.OpenDrawing(s);
            });
            UiKit.Hint(m_draw, "Draw the building's area on the settlement's Zones map");
            y += 44f + RowGap;

            // The list, where the role has one.
            if (RoleSign.HasList(m_builtFor))
            {
                UiKit.Label(t, "List", Pad, y + 12f, 90f, 28f, UiKit.SizeBody).color = UiKit.Dim;
                Button menu = UiKit.IconBtn(t, MenuIcon(m_builtFor), RoleSign.ListAction(m_builtFor), Pad + 90f, y, 56f, 52f, OpenMenu,
                    "Open the " + RoleSign.ListAction(m_builtFor).ToLowerInvariant());
                Text what = UiKit.Label(t, RoleSign.ListAction(m_builtFor) + ": " + ListLine(m_builtFor), Pad + 156f, y + 4f, W - 2f * Pad - 156f, 46f, UiKit.SizeSmall);
                what.color = UiKit.Dim;
                y += 52f + RowGap;
            }
            else
            {
                Text none = UiKit.Label(t, RoleSign.WhoWorks(m_builtFor), Pad, y + 4f, W - 2f * Pad, 46f, UiKit.SizeSmall);
                none.color = UiKit.Dim;
                y += 52f + RowGap;
            }

            // The Blacksmith's pickup chest.
            if (Pickup.HasPickup(m_sign))
            {
                UiKit.Label(t, "Pickup chest", Pad, y + 8f, 140f, 28f, UiKit.SizeBody).color = UiKit.Dim;
                UiKit.Btn(t, "Choose", Pad + 150f, y + 2f, 110f, 38f, () =>
                {
                    RoleSign s = m_sign;
                    Close();
                    Pickup.StartChoosing(s, Player.m_localPlayer);
                }, UiKit.SizeSmall);
                m_nearest = UiKit.Tab(t, "Nearest", Pad + 266f, y + 4f, 110f, 34f, () =>
                {
                    Pickup.Reset(m_sign, Player.m_localPlayer);
                    Refresh();
                });
                y += 44f + RowGap;
            }

            // 0.119.0: a Religious site's style and when the next gathering is.
            if (m_builtFor == RoleSign.Role.ReligiousSite)
            {
                UiKit.Label(t, "Style", Pad, y + 8f, 90f, 28f, UiKit.SizeBody).color = UiKit.Dim;
                m_nordic = UiKit.Tab(t, "Nordic shrine", Pad + 90f, y + 4f, 150f, 34f, () => { m_sign.SetStyle(Player.m_localPlayer, Faith.Style.Nordic); Refresh(); });
                m_church = UiKit.Tab(t, "Church", Pad + 246f, y + 4f, 110f, 34f, () => { m_sign.SetStyle(Player.m_localPlayer, Faith.Style.Church); Refresh(); });
                UiKit.Hint(m_nordic, "A Godi, the Offering every third morning, \"Odin sees you, friend.\"");
                UiKit.Hint(m_church, "A Priest, the Service every third morning, \"Peace be with you.\"");
                m_faith = UiKit.Label(t, "", Pad + 372f, y + 2f, W - 2f * Pad - 372f, 44f, UiKit.SizeSmall);
                m_faith.color = UiKit.Dim;
                y += 44f + RowGap;
            }

            // 0.120.0: a Tavern's music, picked or queued for the Bard who plays here.
            if (m_builtFor == RoleSign.Role.Tavern)
            {
                UiKit.Label(t, "Music", Pad, y + 8f, 90f, 28f, UiKit.SizeBody).color = UiKit.Dim;
                Button songs = UiKit.Btn(t, "Songs", Pad + 90f, y + 2f, 130f, 38f, () =>
                {
                    RoleSign s = m_sign;
                    Close();
                    SongWindow.OpenAtTavern(s);
                }, UiKit.SizeSmall);
                UiKit.Hint(songs, "Pick the song the Bard plays now, or queue the next ones");
                Text what = UiKit.Label(t, "The Bard plays here in the evening. Play a song now or queue one up.", Pad + 236f, y + 8f, W - 2f * Pad - 236f, 30f, UiKit.SizeSmall);
                what.color = UiKit.Dim;
                y += 44f + RowGap;
            }

            // A Guardhouse's guards and their patrol routes.
            if (m_builtFor == RoleSign.Role.Guardhouse) BuildGuards(t, ref y);

            UiKit.Divider(t, Pad, m_h - 62f, W - 2f * Pad);
            m_status = UiKit.Label(t, "", Pad, m_h - 54f, W - 2f * Pad, 42f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
            Hint();
            Refresh();
        }

        private void BuildGuards(Transform t, ref float y)
        {
            UiKit.Divider(t, Pad, y - 6f, W - 2f * Pad);
            UiKit.Label(t, "Patrol routes", Pad, y + 2f, 300f, 28f, UiKit.SizeBody).color = UiKit.Dim;
            y += 34f;
            Player p = Player.m_localPlayer;
            List<Villager> guards = Guards(p);
            if (guards.Count == 0)
            {
                Text none = UiKit.Label(t, "No guards of yours at this settlement yet. Make a villager a Guard in their panel, then map their route here.",
                    Pad, y, W - 2f * Pad, 46f, UiKit.SizeSmall);
                none.color = UiKit.Dim;
                y += 50f;
                return;
            }
            float colW = (W - 2f * Pad - 10f) / 2f;
            for (int i = 0; i < guards.Count && i < 6; i++)
            {
                Villager v = guards[i];
                float gx = Pad + (i % 2) * (colW + 10f), gy = y + (i / 2) * 46f;
                UiKit.Inset(t, gx, gy, colW, 40f, 0.35f);
                Text name = UiKit.Label(t, v.VName, gx + 10f, gy + 8f, colW - 150f, 26f, UiKit.SizeSmall + 1);
                name.color = UiKit.Beige;
                Text info = UiKit.Label(t, RouteInfo(v), gx + colW - 250f, gy + 10f, 100f, 24f, UiKit.SizeSmall - 2, TextAnchor.UpperRight);
                info.color = UiKit.Dim;
                Button map = UiKit.Btn(t, Patrol.IsEditing(v) ? "Cancel" : "Map route", gx + colW - 140f, gy + 3f, 132f, 34f, () =>
                {
                    Close();
                    Patrol.StartOrCancel(Player.m_localPlayer, v);
                }, UiKit.SizeSmall);
                UiKit.Hint(map, $"Press E on each light {v.VName} should walk to, in order, then E on this Guardhouse sign to finish");
            }
            y += ((Mathf.Min(guards.Count, 6) + 1) / 2) * 46f;
        }

        private List<Villager> Guards(Player p)
        {
            Vector3 at = m_sign.transform.position;
            SettlementBanner banner = SettlementBanner.FindCovering(at);
            Vector3 center = banner != null ? banner.transform.position : at;
            float range = banner != null ? banner.Range + 20f : 60f;
            return Villager.Instances.Where(v => v && v.IsValid && p != null && v.IsMine(p) && v.Job == Villager.JobType.Guard
                                                 && Vector3.Distance(v.transform.position, center) <= range)
                .OrderBy(v => v.VName).ToList();
        }

        private static string RouteInfo(Villager v)
        {
            int n = Patrol.Points(v).Count;
            return n == 0 ? "no route" : $"{n} point{(n == 1 ? "" : "s")}";
        }

        protected override void Tick(Player p)
        {
            if (m_sign.CurrentRole != m_builtFor)
            {
                // A new role brings other parts (a list, the pickup chest, the guards): built again.
                RoleSign s = m_sign;
                Close();
                Open(s);
                return;
            }
            if (m_statusUntil > 0f && Time.time > m_statusUntil) { m_statusUntil = 0f; Hint(); }
            if (Time.time >= m_refreshAt) Refresh();
        }

        private void Refresh()
        {
            m_refreshAt = Time.time + 1f;
            RoleSign s = m_sign;
            if (s == null || !s.IsValid) return;
            RoleSign.Role role = s.CurrentRole;
            Sprite icon = VillagerIcons.Building(role);
            m_icon.sprite = icon;
            m_icon.gameObject.SetActive(icon != null);
            m_title.text = s.BuildingName.Length > 0 ? $"{RoleSign.RoleName(role)}  <color={UiKit.HexDim}>\"{s.BuildingName}\"</color>" : RoleSign.RoleName(role);
            SettlementBanner banner = SettlementBanner.FindCovering(s.transform.position);
            string dist = banner != null ? $"{Vector3.Distance(banner.transform.position, s.transform.position):0} m" : "outside any settlement";
            m_sub.text = dist + "   " + s.AreaLine();
            int tier = Tiers.At(s.transform.position); // 0.120.0: roles the settlement hasn't opened are greyed
            for (int i = 0; i < m_roles.Count; i++)
            {
                var ri = (RoleSign.Role)i;
                bool open = Tiers.RoleOpen(ri, tier);
                m_roles[i].Dim(i != (int)role);
                UiKit.Greyed(m_roles[i].B, !open);
                m_roles[i].Hint.Text = open ? $"{RoleSign.RoleName(ri)}{(RoleSign.WhoWorks(ri).Length > 0 ? ": " + RoleSign.WhoWorks(ri) : "")}"
                    : $"{RoleSign.RoleName(ri)}: {Tiers.OpensAt(Tiers.RoleTier(ri))}";
            }
            for (int k = 0; k < m_reach.Count; k++) UiKit.SetTabSelected(m_reach[k], s.ReachLevel == k);
            UiKit.SetTabSelected(m_draw, s.Drawn);
            if (m_nearest != null) UiKit.SetTabSelected(m_nearest, !Pickup.IsChosen(s));
            if (m_nordic != null)
            {
                Faith.Style style = s.Style;
                UiKit.SetTabSelected(m_nordic, style == Faith.Style.Nordic);
                UiKit.SetTabSelected(m_church, style == Faith.Style.Church);
                m_faith.text = Faith.SiteLine(s);
            }
            m_facts.text = $"{s.PieceCount} connected pieces    {Count(s.ChestCount, "chest")}    {Count(s.BedCount, "bed")}";
            if (s.BedCount > 0 || Houses.IsHomeRole(role))
            {
                List<string> names = Houses.ResidentNames(s);
                m_lives.text = names.Count > 0 ? "Lives here: " + string.Join(", ", names) : "Nobody lives here yet";
            }
            else m_lives.text = "";
        }

        private static string Count(int n, string one) => $"{n} {one}{(n == 1 ? "" : "s")}";

        private static string Title(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        private void Pick(RoleSign.Role r)
        {
            if (m_sign.CurrentRole == r) return;
            if (!Tiers.RoleOpen(r, Tiers.At(m_sign.transform.position))) { Say($"{RoleSign.RoleName(r)}: {Tiers.OpensAt(Tiers.RoleTier(r))}", UiKit.Red); return; } // 0.120.0
            if (!m_sign.SetRole(Player.m_localPlayer, r)) Say("You can't change that sign here (a ward keeps you out)", UiKit.Red);
        }

        private void OpenMenu()
        {
            RoleSign s = m_sign;
            Close();
            if (!s.EditList()) Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "You can't change that sign here (a ward keeps you out)");
        }

        /// <summary>The icon for a role's list button: the building's own icon.</summary>
        internal static string MenuIcon(RoleSign.Role r)
        {
            switch (r)
            {
                case RoleSign.Role.Tavern: return "Tankard|CookedMeat";
                case RoleSign.Role.Blacksmith: return "piece:forge_ext4|name:Smith's anvil|Hammer";
                case RoleSign.Role.Tannery: return "piece:piece_workbench|LeatherScraps|ArmorLeatherChest";
                case RoleSign.Role.Brewery: return "piece:fermenter|MeadHealthMinor";
                case RoleSign.Role.Market: return "Coins|piece:Cart";
                case RoleSign.Role.Storehouse: return "piece:piece_chest_warderobe|name:Wardrobe|piece:piece_chest_wood";
                default: return "";
            }
        }

        private static string ListLine(RoleSign.Role r)
        {
            switch (r)
            {
                case RoleSign.Role.Tavern: return "the food the cook keeps made";
                case RoleSign.Role.Blacksmith: return "the gear the smith keeps in stock";
                case RoleSign.Role.Tannery: return "the leather, troll and fur gear the tanner keeps in stock";
                case RoleSign.Role.Brewery: return "the meads the brewer keeps made";
                case RoleSign.Role.Market: return "what the market sells to other players, and how many to keep back";
                case RoleSign.Role.Storehouse: return "how much of each thing the settlement keeps";
                default: return "";
            }
        }

        private void Hint()
        {
            m_status.color = UiKit.Dim;
            m_status.text = RoleSign.WhoWorks(m_sign.CurrentRole);
        }

        private void Say(string s, Color c)
        {
            m_status.color = c;
            m_status.text = s;
            m_statusUntil = Time.time + 4f;
        }
    }
}
