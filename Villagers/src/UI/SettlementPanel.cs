using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Phase 8: the settlement control panel. E on the settlement banner, or the panel key (Y) inside the settlement.
    /// Four tabs: Overview (alarms and problems), Villagers (one row each, with buttons), Stock (targets against the
    /// chests) and Buildings (each sign, its beds and residents). Everything shown is read from what the villagers and
    /// buildings already keep; every button sends the same requests as the keys do, so the same rules apply
    /// (only the owner can change a villager).
    /// Only villagers loaded near you show; the panel says so when some homes point here but aren't loaded.
    /// </summary>
    internal class SettlementPanel : MonoBehaviour
    {
        private const float W = 980f, H = 660f;
        private const int RowsPerPage = 7;
        private static readonly string[] Tabs = { "Overview", "Villagers", "Stock", "Buildings" };

        private static SettlementPanel s_open;
        public static bool IsOpen => s_open != null;

        private SettlementBanner m_banner;
        private Text m_title;
        private Transform m_body;
        private int m_tab;
        private int m_page;
        private float m_refreshAt;
        private float m_rebuildAt = -1f;
        private readonly List<Action> m_refreshers = new List<Action>();
        private readonly List<Button> m_tabButtons = new List<Button>();

        // ---------- opening and closing ----------

        public static bool Open(SettlementBanner banner)
        {
            if (banner == null || !VillagerConfig.ShowSettlementPanel.Value) return false;
            if (s_open != null && s_open.m_banner == banner) return true;
            Close();
            GameObject root;
            try { root = UiKit.Window("VLG_SettlementPanel", W, H); }
            catch (Exception e) { VLog.Once("panel-open", "Couldn't open the settlement panel: " + e.Message); return false; }
            if (root == null) return false;
            SettlementPanel sp = root.AddComponent<SettlementPanel>();
            sp.m_banner = banner;
            try { sp.BuildFrame(); sp.Rebuild(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the settlement panel failed to build: " + e);
                Destroy(root);
                return false;
            }
            s_open = sp;
            UiKit.Block(true);
            return true;
        }

        public static void Close()
        {
            if (s_open == null) return;
            SettlementPanel sp = s_open;
            s_open = null;
            UiKit.Block(false);
            if (sp) Destroy(sp.gameObject);
        }

        /// <summary>The panel key: closes the panel, or opens it for the settlement you're standing in.</summary>
        public static void Toggle(Player p)
        {
            if (IsOpen) { Close(); return; }
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (b == null) { p.Message(MessageHud.MessageType.Center, "Stand inside a settlement banner's area to open its panel"); return; }
            if (!Open(b)) p.Message(MessageHud.MessageType.Center, "The settlement panel couldn't open (see the log)");
        }

        private void OnDestroy()
        {
            if (s_open == this) { s_open = null; UiKit.Block(false); }
        }

        private void Update()
        {
            Player p = Player.m_localPlayer;
            if (m_banner == null || p == null || p.IsDead() || Menu.IsVisible()
                || Vector3.Distance(p.transform.position, m_banner.transform.position) > SettlementBanner.Radius + 30f)
            {
                Close();
                return;
            }
            if (m_rebuildAt > 0f && Time.time >= m_rebuildAt) { m_rebuildAt = -1f; Rebuild(); return; }
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 1f;
            foreach (Action a in m_refreshers)
            {
                try { a(); }
                catch (Exception e) { VLog.Once("panel-refresh", "settlement panel refresh: " + e.Message); }
            }
        }

        // ---------- layout ----------

        private void BuildFrame()
        {
            Transform t = transform;
            m_title = UiKit.Label(t, "", 30f, 18f, 760f, 34f, 22);
            m_title.color = UiKit.Orange;
            UiKit.Btn(t, "Close", W - 130f, 18f, 100f, 32f, Close);
            for (int i = 0; i < Tabs.Length; i++)
            {
                int tab = i;
                m_tabButtons.Add(UiKit.Btn(t, Tabs[i], 30f + i * 150f, 60f, 140f, 34f, () => { m_tab = tab; m_page = 0; Rebuild(); }, 16));
            }
            m_body = UiKit.Group(t, 30f, 108f, W - 60f, H - 130f);
        }

        private void Rebuild()
        {
            m_refreshers.Clear();
            for (int i = m_body.childCount - 1; i >= 0; i--) Destroy(m_body.GetChild(i).gameObject);
            for (int i = 0; i < m_tabButtons.Count; i++)
                m_tabButtons[i].GetComponent<Image>().color = i == m_tab ? UiKit.ButtonHot : UiKit.ButtonColor;
            m_refreshers.Add(() => m_title.text = TitleText());
            switch (m_tab)
            {
                case 1: BuildVillagers(); break;
                case 2: BuildStock(); break;
                case 3: BuildBuildings(); break;
                default: BuildOverview(); break;
            }
            m_refreshAt = 0f;
        }

        /// <summary>After a button: give the request a moment to reach the villager, then show the result.</summary>
        private void Soon() => m_rebuildAt = Time.time + 0.7f;

        // ---------- data ----------

        private Vector3 Center => m_banner.transform.position;
        private float Radius => SettlementBanner.Radius;
        private Settlement Place => Settlement.For(Center, Radius);

        private List<Villager> People()
        {
            return Villager.Instances
                .Where(v => v && v.IsValid && v.CurrentMode != Villager.Mode.Wild && v.HasHome && Vector3.Distance(v.HomePos, Center) < 3f)
                .OrderBy(v => v.VName).ToList();
        }

        private string TitleText()
        {
            const string name = "Settlement";
            List<Villager> people = People();
            int working = people.Count(v => v.CurrentMode == Villager.Mode.Work);
            return $"{name}: {people.Count} villager{(people.Count == 1 ? "" : "s")} live here, {working} working";
        }

        private static string ModeName(Villager v)
        {
            switch (v.CurrentMode)
            {
                case Villager.Mode.Follow: return "following";
                case Villager.Mode.Wait: return "waiting";
                case Villager.Mode.Work: return "working";
                default: return "wandering";
            }
        }

        // ---------- Overview ----------

        private void BuildOverview()
        {
            Text left = UiKit.Label(m_body, "", 0f, 0f, 560f, 500f, 15);
            Text right = UiKit.Label(m_body, "", 580f, 120f, 340f, 310f, 15);
            m_refreshers.Add(() => left.text = OverviewText());
            m_refreshers.Add(() => right.text = CatchUpText());

            UiKit.Btn(m_body, "Sound the alarm", 580f, 0f, 165f, 36f, () => { m_banner.SetAlarm(true); Soon(); });
            UiKit.Btn(m_body, "Clear the alarm", 755f, 0f, 165f, 36f, () => { m_banner.SetAlarm(false); Soon(); });
            UiKit.Btn(m_body, "Forget remembered routes", 580f, 440f, 340f, 32f, () =>
            {
                RouteMemory.Clear(m_banner);
                Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "The villagers here will find their ways again");
                Soon();
            }, 13);
            UiKit.Btn(m_body, "Call everyone to the banner", 580f, 46f, 340f, 36f, () =>
            {
                Player p = Player.m_localPlayer;
                int n = 0;
                foreach (Villager v in People()) if (Orders.Send(p, v, Orders.Cmd.Gather, AroundBanner(n), ZDOID.None)) n++;
                p.Message(MessageHud.MessageType.Center, n > 0 ? $"Called {n} villager{(n == 1 ? "" : "s")} to the banner" : "None of the villagers here are yours");
                Soon();
            });
        }

        private Vector3 AroundBanner(int i)
        {
            float a = i * 2.4f;
            return Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (2.5f + 0.4f * i);
        }

        private string OverviewText()
        {
            var sb = new StringBuilder();
            List<Villager> people = People();
            bool alarm = RaidAlarm.On(Center, Radius, out Vector3 trouble);
            sb.AppendLine(alarm
                ? $"<color=#ff6060><b>Raid alarm is on</b></color>{(m_banner.ManualAlarm ? " (sounded from this panel)" : $", trouble {Vector3.Distance(trouble, Center):0} m from the banner")}"
                : "<color=#88dd88>No raid alarm</color>");
            sb.AppendLine();

            int down = 0, hungry = 0, idle = 0, asleep = 0, homeless = 0;
            var problems = new List<string>();
            foreach (Villager v in people)
            {
                if (v.IsDown) { down++; problems.Add($"<color=#ff6060>{v.VName} is knocked out, {KnockOut.SecondsLeft(v):0} s left to help them up</color>"); }
                if (v.m_food.IsHungry) { hungry++; problems.Add($"<color=#ffaa55>{v.VName} has nothing to eat</color>"); }
                if (v.IdleSince >= 0f && v.CurrentMode == Villager.Mode.Work)
                {
                    idle++;
                    float s = Time.time - v.IdleSince;
                    if (s > 60f) problems.Add($"{v.VName} has had nothing to do for {s / 60f:0} min{(v.Status.Length > 0 ? ": " + v.Status : "")}");
                }
                if (v.m_pose != null && v.m_pose.LyingDown) asleep++;
                if (v.CurrentMode == Villager.Mode.Work && Houses.BedOf(v) == null) homeless++;
                if (v.Job == Villager.JobType.Guard && Patrol.HasRoute(v))
                {
                    Patrol.Resolve(Patrol.Points(v), out int missing);
                    if (missing > 0) problems.Add($"{v.VName}'s patrol route has {missing} missing point{(missing == 1 ? "" : "s")}");
                }
            }
            sb.AppendLine($"Villagers: {people.Count}. In bed {asleep}, knocked out {down}, hungry {hungry}, idle {idle}, no bed {homeless}.");
            sb.AppendLine("<color=#bbbbbb>Only villagers loaded near you show here.</color>");

            Settlement place = Place;
            if (!place.HasRole(RoleSign.Role.Storehouse)) problems.Add("No Storehouse sign: workers store in any chest and use the config's stock targets");
            if (!place.HasRole(RoleSign.Role.Tavern)) problems.Add("No Tavern sign: cooks keep the config's meals");
            if (homeless > 0) problems.Add($"{homeless} worker{(homeless == 1 ? " has" : "s have")} no bed (put beds in a House)");
            int full = place.Chests().Count(c => c && c.GetInventory() != null && c.GetInventory().GetEmptySlots() == 0);
            if (full > 0) problems.Add($"{full} chest{(full == 1 ? " is" : "s are")} full");

            // Phase 10: where villagers keep getting stuck.
            foreach (string t in RouteMemory.TroubleLines(m_banner, 3)) problems.Add("Villagers keep getting stuck " + t);

            Dictionary<string, int> stock = place.Stock();
            stock.TryGetValue("Coins", out int coins);
            sb.AppendLine($"Coins in the settlement chests: {coins}.");
            sb.AppendLine();
            sb.AppendLine(problems.Count == 0 ? "<color=#88dd88>Nothing needs you right now.</color>" : "<b>Needs a look:</b>");
            foreach (string pr in problems.Take(14)) sb.AppendLine("- " + pr);
            if (problems.Count > 14) sb.AppendLine($"- and {problems.Count - 14} more");
            return sb.ToString();
        }

        private string CatchUpText()
        {
            string s = CatchUp.Summary(m_banner.NView);
            return "<b>While you were away</b>\n" + (s.Length > 0 ? s : "Nothing yet. This fills in after you come back from a trip of a quarter day or more.") +
                   "\n\n<b>Routes</b>\n" + (VillagerConfig.RouteMemory.Value ? RouteMemory.Describe(m_banner) : "Route memory is off");
        }

        // ---------- Villagers ----------

        private void BuildVillagers()
        {
            List<Villager> people = People();
            int pages = Mathf.Max(1, (people.Count + RowsPerPage - 1) / RowsPerPage);
            m_page = Mathf.Clamp(m_page, 0, pages - 1);
            if (people.Count == 0)
            {
                UiKit.Label(m_body, "Nobody lives here yet. Bring a villager inside the banner's area and press Shift+E on them until they work.", 0f, 0f, 900f, 60f, 16);
                return;
            }
            const float rowH = 66f;
            int row = 0;
            foreach (Villager v in people.Skip(m_page * RowsPerPage).Take(RowsPerPage))
            {
                Villager vv = v;
                float y = row * rowH;
                GameObject bg = UiKit.Box(m_body, new Color(0f, 0f, 0f, row % 2 == 0 ? 0.18f : 0.08f));
                bg.GetComponent<Image>().raycastTarget = false;
                UiKit.Place(bg, 0f, y, W - 60f, rowH - 4f);
                Text t = UiKit.Label(m_body, "", 8f, y + 4f, 520f, rowH - 8f, 14);
                m_refreshers.Add(() => t.text = vv ? RowText(vv) : "(gone)");
                ButtonsFor(vv, 540f, y + 4f);
                row++;
            }
            float by = RowsPerPage * rowH + 4f;
            if (pages > 1)
            {
                UiKit.Btn(m_body, "< Previous", 0f, by, 120f, 30f, () => { m_page = Mathf.Max(0, m_page - 1); Rebuild(); });
                UiKit.Label(m_body, $"Page {m_page + 1} of {pages}", 130f, by + 5f, 150f, 26f, 15, TextAnchor.UpperCenter);
                UiKit.Btn(m_body, "Next >", 290f, by, 120f, 30f, () => { m_page = Mathf.Min(pages - 1, m_page + 1); Rebuild(); });
            }
            UiKit.Label(m_body, "<color=#bbbbbb>Job, 2nd and 3rd step through the jobs as J, H and Shift+H do. Call brings them to the banner for 20 s.</color>",
                430f, by + 2f, 490f, 34f, 12);
        }

        private void ButtonsFor(Villager v, float x, float y)
        {
            Player p = Player.m_localPlayer;
            const float bw = 72f, bh = 27f, gap = 4f;
            UiKit.Btn(m_body, "Job", x, y, bw, bh, () => { v.RequestNextJob(p); Soon(); }, 13);
            UiKit.Btn(m_body, "2nd job", x + (bw + gap), y, bw, bh, () => { v.RequestExtraJob(p, 2); Soon(); }, 13);
            UiKit.Btn(m_body, "3rd job", x + 2 * (bw + gap), y, bw, bh, () => { v.RequestExtraJob(p, 3); Soon(); }, 13);
            UiKit.Btn(m_body, "Role", x + 3 * (bw + gap), y, bw, bh, () => { v.RequestNextRole(p); Soon(); }, 13);
            UiKit.Btn(m_body, "Call", x + 4 * (bw + gap), y, bw, bh, () =>
            {
                if (Orders.Send(p, v, Orders.Cmd.Gather, AroundBanner(0), ZDOID.None)) p.Message(MessageHud.MessageType.Center, $"{v.VName} is coming to the banner");
                else p.Message(MessageHud.MessageType.Center, $"{v.VName} works for {v.OwnerName}");
                Soon();
            }, 13);
            float y2 = y + bh + 4f;
            UiKit.Btn(m_body, v.CurrentMode == Villager.Mode.Work ? "Stop work" : "Work here", x, y2, 2 * bw + gap, bh, () =>
            {
                v.RequestMode(p, v.CurrentMode == Villager.Mode.Work ? Villager.Mode.Wait : Villager.Mode.Work);
                Soon();
            }, 13);
            if (v.Job == Villager.JobType.Guard)
            {
                UiKit.Btn(m_body, "Shift", x + 2 * (bw + gap), y2, bw, bh, () => { v.RequestNextShift(p); Soon(); }, 13);
                UiKit.Btn(m_body, "Route", x + 3 * (bw + gap), y2, bw, bh, () =>
                {
                    if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} works for {v.OwnerName}"); return; }
                    Close();
                    Patrol.StartOrCancel(p, v);
                }, 13);
            }
            UiKit.Btn(m_body, "Bed", x + 4 * (bw + gap), y2, bw, bh, () =>
            {
                Close();
                Houses.StartMove(p, v);
            }, 13);
        }

        private static string RowText(Villager v)
        {
            List<Villager.JobType> jobs = v.JobList;
            string jobText = Villager.JobName(jobs[0]);
            if (jobs.Count > 1) jobText += " (also " + string.Join(", ", jobs.Skip(1).Select(Villager.JobName)) + ")";
            if (v.CurrentMode != Villager.Mode.Work) jobText += ", " + ModeName(v);
            else if (jobs.Count > 1) jobText += ", now " + Villager.JobName(v.ActiveJob);

            string extra = CombatRole.Name(CombatRole.Chosen(v));
            if (v.Job == Villager.JobType.Guard)
                extra += $", {Patrol.ShiftName(Patrol.ShiftOf(v))} shift" + (Patrol.HasRoute(v) ? $", route of {Patrol.Points(v).Count}" : ", no route");

            float max = v.m_humanoid.GetMaxHealth();
            string hp = UiKit.Pct(v.m_humanoid.GetHealth(), max);
            var flags = new List<string>();
            if (v.IsDown) flags.Add($"<color=#ff6060>knocked out, {KnockOut.SecondsLeft(v):0} s</color>");
            if (v.m_pose != null && v.m_pose.LyingDown) flags.Add("in bed");
            if (v.m_food.IsHungry) flags.Add("<color=#ffaa55>hungry</color>");
            if (v.IdleSince >= 0f && v.CurrentMode == Villager.Mode.Work) flags.Add($"idle {Time.time - v.IdleSince:0} s");
            if (v.m_brain != null && v.m_brain.Far) flags.Add("far from players");
            if (Orders.GatherActive(v, out _)) flags.Add("called");
            Player me = Player.m_localPlayer;
            if (me != null && !v.IsMine(me)) flags.Add($"works for {v.OwnerName}");

            string status = v.Status;
            return $"<b>{v.VName}</b>  {jobText}  <color=#bbbbbb>{extra}</color>\n" +
                   $"Health {hp}, food {v.m_food.SlotCount}/3{(flags.Count > 0 ? ", " + string.Join(", ", flags) : "")}" +
                   (status.Length > 0 ? $"\n<color=#dddddd>{status}</color>" : "");
        }

        // ---------- Stock ----------

        private void BuildStock()
        {
            Text left = UiKit.Label(m_body, "", 0f, 0f, 440f, 500f, 15);
            Text right = UiKit.Label(m_body, "", 460f, 0f, 460f, 330f, 15);
            m_refreshers.Add(() =>
            {
                StockText(out string a, out string b);
                left.text = a;
                right.text = b;
            });

            Settlement place = Place;
            float y = 345f;
            foreach (RoleSign.Role role in new[] { RoleSign.Role.Storehouse, RoleSign.Role.Tavern, RoleSign.Role.Blacksmith })
            {
                RoleSign sign = place.Signs.FirstOrDefault(s => s && s.CurrentRole == role);
                string label = role == RoleSign.Role.Tavern ? "Edit the Tavern's meals" : role == RoleSign.Role.Blacksmith ? "Edit the Blacksmith's orders" : "Edit the stock targets";
                if (sign == null)
                {
                    UiKit.Label(m_body, $"<color=#bbbbbb>{label}: put up a {role} sign first</color>", 460f, y + 6f, 460f, 30f, 14);
                }
                else
                {
                    RoleSign s = sign;
                    UiKit.Btn(m_body, label, 460f, y, 300f, 32f, () =>
                    {
                        Close();
                        if (!s.EditList()) Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "You can't change that sign here (a ward keeps you out)");
                    });
                }
                y += 42f;
            }
        }

        private void StockText(out string left, out string right)
        {
            Settlement place = Place;
            Dictionary<string, int> stock = place.Stock();
            Dictionary<string, int> targets = place.Targets(out string from);
            var rows = targets.Select(kv =>
            {
                stock.TryGetValue(kv.Key, out int have);
                return new KeyValuePair<string, float>($"{kv.Key} {have}/{kv.Value}", kv.Value > 0 ? have / (float)kv.Value : 1f);
            }).OrderBy(r => r.Value).ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"<b>Stock targets</b> <color=#bbbbbb>(from {from})</color>");
            if (rows.Count == 0) sb.AppendLine("None set.");
            foreach (var r in rows.Take(20))
            {
                string col = r.Value >= 1f ? "#88dd88" : r.Value >= 0.5f ? "#ffdd66" : "#ff8060";
                sb.AppendLine($"<color={col}>{r.Key}</color>");
            }
            if (rows.Count > 20) sb.AppendLine($"and {rows.Count - 20} more");
            left = sb.ToString();

            sb.Length = 0;
            sb.AppendLine("<b>Most in the chests</b>");
            foreach (var kv in stock.Where(kv => !targets.ContainsKey(kv.Key)).OrderByDescending(kv => kv.Value).Take(10))
                sb.AppendLine($"{kv.Key} {kv.Value}");
            sb.AppendLine();
            sb.AppendLine("<b>Made per day while you're away</b>");
            sb.AppendLine(VillagerConfig.CatchUp.Value ? $"<color=#dddddd>{VillagerConfig.CatchUpOutput.Value}</color>" : "Catch-up is off");
            right = sb.ToString();
        }

        // ---------- Buildings ----------

        private void BuildBuildings()
        {
            Text left = UiKit.Label(m_body, "", 0f, 0f, 450f, 510f, 14);
            Text right = UiKit.Label(m_body, "", 470f, 0f, 450f, 510f, 14);
            m_refreshers.Add(() =>
            {
                List<string> lines = BuildingLines();
                int half = (lines.Count + 1) / 2;
                left.text = string.Join("\n", lines.Take(half));
                right.text = string.Join("\n", lines.Skip(half));
            });
        }

        private List<string> BuildingLines()
        {
            var lines = new List<string>();
            Settlement place = Place;
            if (place.Signs.Count == 0)
            {
                lines.Add("No building signs yet. Put a building sign inside each building and press E on it to pick what it is.");
                return lines;
            }
            foreach (RoleSign s in place.Signs.Where(s => s).OrderBy(s => (int)s.CurrentRole).Take(16))
            {
                string name = s.BuildingName.Length > 0 ? $" \"{s.BuildingName}\"" : "";
                string head = $"<b>{RoleSign.RoleName(s.CurrentRole)}{name}</b>, {Vector3.Distance(s.transform.position, Center):0} m from the banner";
                string body;
                try
                {
                    body = Houses.IsHomeRole(s.CurrentRole) ? Houses.Describe(s) + "\n" + Houses.Residents(s) : s.HoverText();
                }
                catch (Exception e) { body = "(couldn't read: " + e.Message + ")"; }
                body = string.Join("\n", (body ?? "").Split('\n').Where(l => l.Trim().Length > 0 && !l.Contains("$KEY")).Take(3));
                lines.Add(head + "\n<color=#dddddd>" + body + "</color>\n");
            }
            if (place.Signs.Count > 16) lines.Add($"and {place.Signs.Count - 16} more");
            return lines;
        }
    }
}
